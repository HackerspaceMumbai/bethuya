using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polly;

namespace Bethuya.Hybrid.Web.Auth;

/// <summary>
/// Attaches a valid (automatically refreshed via Duende) Keycloak access token to outgoing
/// Refit Backend requests during both SSR prerendering and established <c>InteractiveServer</c>
/// circuits.
/// </summary>
/// <remarks>
/// <para>
/// Pooled <see cref="IHttpClientFactory"/> handlers run in their own DI scope, so this handler
/// captures no circuit-scoped services. Inside an established circuit it resolves the caller's
/// <see cref="AuthenticationStateProvider"/> via <see cref="BethuyaCircuitServicesAccessor"/>
/// (flowing across <see cref="ExecutionContext"/>) and never touches <see cref="IHttpContextAccessor"/>.
/// <see cref="IHttpContextAccessor"/> is read only when no circuit is active (SSR prerender).
/// </para>
/// <para>
/// On terminal refresh failure it fails the request closed with <c>401 Unauthorized</c>, invalidates the
/// session record in <see cref="KeycloakServerSideTokenStore"/>, and notifies the circuit's
/// <see cref="CircuitSessionNotifier"/> without fabricating an <see cref="HttpContext"/>,
/// substituting an identity, or attempting navigation from inside the handler. On timeout or transient
/// refresh failure it returns <c>424 Failed Dependency</c> (non-retried by the standard resilience handler)
/// while preserving the session.
/// </para>
/// </remarks>
internal sealed class KeycloakBackendAccessTokenHandler(
    IUserTokenManager tokenManager,
    KeycloakServerSideTokenStore tokenStore,
    BethuyaCircuitServicesAccessor circuitServicesAccessor,
    IHttpContextAccessor httpContextAccessor,
    ILogger<KeycloakBackendAccessTokenHandler> logger) : DelegatingHandler
{
    private static readonly TimeSpan TokenRetrievalTimeout = TimeSpan.FromSeconds(5);

    private static readonly Action<ILogger, string, Exception?> s_tokenRefreshUnavailable =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId(3202, "KeycloakTokenRefreshUnavailable"),
            "Keycloak token refresh unavailable ({ExceptionType}); returning 424 and keeping session.");

    private static readonly HashSet<string> TerminalRefreshErrors = new(StringComparer.OrdinalIgnoreCase)
    {
        "invalid_grant",
        "invalid_client",
        "invalid_token",
        "unauthorized_client",
        "unsupported_grant_type",
        "session_invalidated",
        "token_not_found"
    };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        // Never forward a caller-supplied Authorization header unchanged.
        request.Headers.Authorization = null;

        cancellationToken.ThrowIfCancellationRequested();

        var (user, circuitNotifier) = await ResolveCurrentUserAsync().ConfigureAwait(false);
        if (user?.Identity?.IsAuthenticated is not true)
        {
            // Forward genuinely anonymous requests without credentials so public Backend
            // endpoints (e.g., GET /api/events) keep working and Backend enforces authz.
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var sessionId = KeycloakSessionConstants.GetSessionId(user);
        if (!tokenStore.IsSessionActive(sessionId))
        {
            tokenStore.InvalidateSession(sessionId);
            if (circuitNotifier is not null)
            {
                await circuitNotifier.NotifySessionInvalidatedAsync().ConfigureAwait(false);
            }

            return CreateResponse(HttpStatusCode.Unauthorized, request);
        }

        cancellationToken.ThrowIfCancellationRequested();

        TokenResult<UserToken> tokenResult;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TokenRetrievalTimeout);
        try
        {
            tokenResult = await tokenManager.GetAccessTokenAsync(user, ct: timeoutCts.Token)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (
            ex is HttpRequestException or ExecutionRejectedException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // Log exception type only (never message, URL, token, or identity claims).
            s_tokenRefreshUnavailable(logger, ex.GetType().Name, null);
            return CreateResponse(HttpStatusCode.FailedDependency, request);
        }

        // Request cancellation is not a refresh-token failure; propagate without invalidating the session.
        cancellationToken.ThrowIfCancellationRequested();

        if (!tokenResult.Succeeded || tokenResult.Token?.AccessToken is not { } accessToken)
        {
            if (IsTerminalRefreshFailure(tokenResult.FailedResult?.Error))
            {
                // Terminal auth failure or missing token record: fail closed and invalidate this session only.
                tokenStore.InvalidateSession(sessionId);
                if (circuitNotifier is not null)
                {
                    await circuitNotifier.NotifySessionInvalidatedAsync().ConfigureAwait(false);
                }

                return CreateResponse(HttpStatusCode.Unauthorized, request);
            }

            // If our own 5s timeout caused Duende to return a canceled/transient failure while the
            // caller is still active, return 424 (non-retried) and preserve the session for retry.
            return CreateResponse(HttpStatusCode.FailedDependency, request);
        }

        // Recheck session activity after async token retrieval so a concurrent sign-out or
        // terminal refresh failure cannot forward a just-returned access token.
        if (!tokenStore.IsSessionActive(sessionId))
        {
            if (circuitNotifier is not null)
            {
                await circuitNotifier.NotifySessionInvalidatedAsync().ConfigureAwait(false);
            }

            return CreateResponse(HttpStatusCode.Unauthorized, request);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.ToString());
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsTerminalRefreshFailure(string? error)
        => !string.IsNullOrWhiteSpace(error) && TerminalRefreshErrors.Contains(error);

    private async Task<(ClaimsPrincipal? User, CircuitSessionNotifier? Notifier)> ResolveCurrentUserAsync()
    {
        var circuitServices = circuitServicesAccessor.Services;
        if (circuitServices is not null)
        {
            // Inside an established InteractiveServer circuit: never touch IHttpContextAccessor.
            var authStateProvider = circuitServices.GetService<AuthenticationStateProvider>();
            var notifier = circuitServices.GetService<CircuitSessionNotifier>();
            if (authStateProvider is null)
            {
                return (null, notifier);
            }

            var authState = await authStateProvider.GetAuthenticationStateAsync().ConfigureAwait(false);
            return (authState.User, notifier);
        }

        // No circuit active (SSR prerender / direct HTTP request): safe to read HttpContext.User.
        return (httpContextAccessor.HttpContext?.User, null);
    }

    private static HttpResponseMessage CreateResponse(HttpStatusCode statusCode, HttpRequestMessage request)
        => new(statusCode) { RequestMessage = request };
}

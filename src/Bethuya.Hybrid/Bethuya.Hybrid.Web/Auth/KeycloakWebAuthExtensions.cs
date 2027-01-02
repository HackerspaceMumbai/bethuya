using System.Net.Http;
using System.Security.Claims;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bethuya.Hybrid.Web.Auth;

/// <summary>
/// Wires Web-only Duende 4.3.0 token management, cookie hygiene (ID token only in cookie),
/// per-sign-in session isolation, refresh-token revocation on sign-out, and fail-closed
/// session invalidation strictly for <see cref="AuthProviderType.Keycloak"/>.
/// </summary>
internal static class KeycloakWebAuthExtensions
{
    public const string RefreshBeforeExpirationSecondsKey = "Authentication:Keycloak:RefreshBeforeExpirationSeconds";

    private static readonly Action<ILogger, string, Exception?> s_revocationFailed =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId(3201, "KeycloakRevocationFailed"),
            "Keycloak refresh-token revocation failed ({ErrorKind}); local session invalidated.");

    public static WebApplicationBuilder AddBethuyaKeycloakWebTokenManagement(this WebApplicationBuilder builder)
    {
        // Fail closed outside Development: never silently run an in-memory session token store
        // in Staging/Production where restarts or multiple replicas break session continuity.
        if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "The in-memory Keycloak server-side token store is only permitted in the Development environment. " +
                "Configure a distributed/persistent IUserTokenStore before running Authentication:Provider=Keycloak outside Development.");
        }

        var refreshBeforeSeconds = builder.Configuration.GetValue<int?>(RefreshBeforeExpirationSecondsKey) ?? 30;
        if (refreshBeforeSeconds is < 1 or > 300)
        {
            throw new InvalidOperationException(
                $"'{RefreshBeforeExpirationSecondsKey}' must be between 1 and 300 seconds.");
        }

        var services = builder.Services;
        services.AddSingleton<IKeycloakSessionFeature, KeycloakSessionFeature>();
        services.AddSingleton<KeycloakServerSideTokenStore>();
        services.AddSingleton<BethuyaCircuitServicesAccessor>();
        services.AddScoped<CircuitHandler, BethuyaSessionCircuitHandler>();
        services.AddScoped<CircuitSessionNotifier>();
        services.AddScoped<AuthenticationStateProvider, KeycloakRevalidatingAuthenticationStateProvider>();
        services.AddTransient<KeycloakBackendAccessTokenHandler>();

        services.AddOpenIdConnectAccessTokenManagement(options =>
        {
            options.ChallengeScheme = Scheme.Parse(OpenIdConnectDefaults.AuthenticationScheme);
            options.RefreshBeforeExpiration = TimeSpan.FromSeconds(refreshBeforeSeconds);
        });

        services.AddBlazorServerAccessTokenManagement<KeycloakServerSideTokenStore>();

        // Guarantee Duende resolves the exact same Singleton store instance used by cookie
        // validation, circuit revalidation, and session invalidation.
        services.Replace(ServiceDescriptor.Singleton<IUserTokenStore>(sp =>
            sp.GetRequiredService<KeycloakServerSideTokenStore>()));

        // Chain Keycloak OIDC events on top of ServiceDefaults role-projection events without
        // modifying ServiceDefaults (keeps Entra, Auth0, and Provider=None unchanged).
        services.PostConfigure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, oidc =>
        {
            // Store ONLY the id_token in the auth cookie (for id_token_hint on sign-out);
            // keep access and refresh tokens strictly in the server-side store.
            oidc.SaveTokens = false;

            oidc.Events ??= new OpenIdConnectEvents();
            var existingOnTokenValidated = oidc.Events.OnTokenValidated;
            oidc.Events.OnTokenValidated = async context =>
            {
                if (existingOnTokenValidated is not null)
                {
                    await existingOnTokenValidated(context).ConfigureAwait(false);
                }

                await CaptureKeycloakSessionTokensAsync(context).ConfigureAwait(false);
            };
        });

        services.PostConfigure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, cookie =>
        {
            cookie.Events ??= new CookieAuthenticationEvents();

            var existingValidatePrincipal = cookie.Events.OnValidatePrincipal;
            cookie.Events.OnValidatePrincipal = async context =>
            {
                if (existingValidatePrincipal is not null)
                {
                    await existingValidatePrincipal(context).ConfigureAwait(false);
                }

                if (context.Principal?.Identity?.IsAuthenticated is not true)
                {
                    return;
                }

                var tokenStore = context.HttpContext.RequestServices.GetRequiredService<KeycloakServerSideTokenStore>();
                var sessionId = KeycloakSessionConstants.GetSessionId(context.Principal);
                if (!tokenStore.IsSessionActive(sessionId))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)
                        .ConfigureAwait(false);
                }
            };

            var existingSigningOut = cookie.Events.OnSigningOut;
            cookie.Events.OnSigningOut = async context =>
            {
                if (existingSigningOut is not null)
                {
                    await existingSigningOut(context).ConfigureAwait(false);
                }

                await RevokeAndClearCurrentSessionAsync(context.HttpContext).ConfigureAwait(false);
            };
        });

        return builder;
    }

    public static IEndpointRouteBuilder MapKeycloakSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(KeycloakSessionConstants.SessionExpiredPath)
            .AllowAnonymous();

        group.MapGet("/", (string? returnUrl, HttpContext context) =>
            HandleSessionExpiredAsync(context, returnUrl));

        return endpoints;
    }

    internal static async Task HandleSessionExpiredAsync(HttpContext context, string? returnUrl)
    {
        var safeReturnUrl = IsSafeLocalUrl(returnUrl) ? returnUrl! : "/";

        // Never allow a GET to /authentication/session-expired (including cross-site requests)
        // to sign out or revoke a healthy authenticated session whose token record is active.
        if (context.User.Identity?.IsAuthenticated is true)
        {
            var tokenStore = context.RequestServices.GetRequiredService<KeycloakServerSideTokenStore>();
            var sessionId = KeycloakSessionConstants.GetSessionId(context.User);
            if (tokenStore.IsSessionActive(sessionId))
            {
                await Results.LocalRedirect(safeReturnUrl).ExecuteAsync(context).ConfigureAwait(false);
                return;
            }
        }

        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)
            .ConfigureAwait(false);

        await context.ChallengeAsync(
            OpenIdConnectDefaults.AuthenticationScheme,
            new AuthenticationProperties { RedirectUri = safeReturnUrl })
            .ConfigureAwait(false);
    }

    private static Task CaptureKeycloakSessionTokensAsync(TokenValidatedContext context)
    {
        if (context.Principal?.Identity is not ClaimsIdentity identity)
        {
            throw new InvalidOperationException("Keycloak login did not produce a ClaimsIdentity.");
        }

        var response = context.TokenEndpointResponse
            ?? throw new InvalidOperationException("Keycloak token endpoint response is missing.");

        if (string.IsNullOrWhiteSpace(response.AccessToken))
        {
            throw new InvalidOperationException("Keycloak token endpoint response did not include an access token.");
        }

        var sessionId = Guid.NewGuid().ToString("N");
        identity.AddClaim(new Claim(KeycloakSessionConstants.SessionIdClaimType, sessionId));

        // Keep ONLY id_token in the authentication cookie so sign-out sends id_token_hint
        // without exposing access or refresh tokens in the cookie payload.
        if (context.Properties is not null && !string.IsNullOrWhiteSpace(response.IdToken))
        {
            context.Properties.StoreTokens(
            [
                new AuthenticationToken { Name = "id_token", Value = response.IdToken }
            ]);
        }

        var timeProvider = context.HttpContext.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System;
        var expiresInSeconds = double.TryParse(response.ExpiresIn, out var parsedSeconds) && parsedSeconds > 0
            ? parsedSeconds
            : 300;

        var accessToken = AccessToken.Parse(response.AccessToken);
        var refreshToken = !string.IsNullOrWhiteSpace(response.RefreshToken)
            ? RefreshToken.Parse(response.RefreshToken)
            : (RefreshToken?)null;

        var userToken = new UserToken
        {
            AccessToken = accessToken,
            AccessTokenType = AccessTokenType.Parse("Bearer"),
            RefreshToken = refreshToken,
            Expiration = timeProvider.GetUtcNow().AddSeconds(expiresInSeconds),
            Scope = Scope.ParseOrDefault(response.Scope),
            ClientId = ClientId.Parse(context.Options.ClientId ?? string.Empty)
        };

        var tokenStore = context.HttpContext.RequestServices.GetRequiredService<KeycloakServerSideTokenStore>();
        if (!tokenStore.TryStoreInitialSession(sessionId, userToken))
        {
            throw new InvalidOperationException("Failed to initialize Keycloak server-side session token store.");
        }

        return Task.CompletedTask;
    }

    private static async Task RevokeAndClearCurrentSessionAsync(HttpContext httpContext)
    {
        var user = httpContext.User;
        if (user.Identity?.IsAuthenticated is not true)
        {
            return;
        }

        var sessionId = KeycloakSessionConstants.GetSessionId(user);
        var tokenStore = httpContext.RequestServices.GetRequiredService<KeycloakServerSideTokenStore>();
        if (!tokenStore.IsSessionActive(sessionId))
        {
            return;
        }

        var tokenManager = httpContext.RequestServices.GetRequiredService<IUserTokenManager>();
        var logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Bethuya.Hybrid.Web.Auth.KeycloakWebAuth");
        try
        {
            // Explicit operation (c): revoke the refresh token at Keycloak before clearing locally.
            await tokenManager.RevokeRefreshTokenAsync(user, ct: httpContext.RequestAborted)
                .ConfigureAwait(false);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is { } statusCode)
        {
            // Privacy-safe static warning: exception type + HTTP status code only (never tokens/IDs).
            s_revocationFailed(logger, $"HttpRequestException:{(int)statusCode}", null);
        }
        catch (Exception ex)
        {
            // Privacy-safe static warning: exception type name only (no message/inner exception that could carry URLs/tokens).
            s_revocationFailed(logger, ex.GetType().Name, null);
        }
        finally
        {
            // Explicit operation (a): clear only this session's server-side store entry.
            tokenStore.InvalidateSession(sessionId);
        }
    }

    internal static bool IsSafeLocalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        if (url[0] != '/')
        {
            return false;
        }

        if (url.Length > 1 && (url[1] == '/' || url[1] == '\\'))
        {
            return false;
        }

        if (url.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var ch in url)
        {
            if (char.IsControl(ch))
            {
                return false;
            }
        }

        var pathEnd = url.IndexOfAny(['?', '#']);
        var path = pathEnd >= 0 ? url[..pathEnd] : url;

        if (path.Equals("/authentication", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/authentication/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}

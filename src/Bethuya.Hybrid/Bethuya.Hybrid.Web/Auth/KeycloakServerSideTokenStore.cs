using System.Collections.Concurrent;
using System.Security.Claims;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;

namespace Bethuya.Hybrid.Web.Auth;

/// <summary>Non-secret snapshot of a stored session entry (safe for tests and assertions).</summary>
internal sealed record KeycloakSessionMetadata(
    int RotationCount,
    DateTimeOffset Expiration,
    bool HasRefreshToken,
    bool IsInvalidated);

/// <summary>
/// Development-only in-memory <see cref="IUserTokenStore"/> for Keycloak sessions.
/// </summary>
/// <remarks>
/// <para>
/// Keyed strictly by the opaque per-sign-in <c>bethuya:sid</c> claim (never by <c>sub</c> alone)
/// so concurrent sessions belonging to the same user remain completely independent.
/// </para>
/// <para>
/// Clearing or invalidating a record here does <em>not</em> by itself clear the browser's auth
/// cookie or terminate an open SignalR circuit; <c>CookieAuthenticationEvents.OnValidatePrincipal</c>,
/// <see cref="KeycloakRevalidatingAuthenticationStateProvider"/>, and <see cref="CircuitSessionNotifier"/>
/// enforce those separate layers. Revoking the refresh token at Keycloak is also a separate
/// explicit step performed during sign-out.
/// </para>
/// <para>
/// Never writes tokens, <c>sub</c>, <c>aud</c>, or <c>roles</c> to logs.
/// </para>
/// </remarks>
internal sealed class KeycloakServerSideTokenStore(TimeProvider timeProvider) : IUserTokenStore
{
    private readonly ConcurrentDictionary<string, SessionEntry> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _invalidated = new(StringComparer.Ordinal);

    /// <summary>Stores the initial token set captured during the OIDC callback.</summary>
    public bool TryStoreInitialSession(string sessionId, UserToken token)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || _invalidated.ContainsKey(sessionId))
        {
            return false;
        }

        _sessions[sessionId] = new SessionEntry(token, RotationCount: 0);
        return true;
    }

    /// <inheritdoc />
    public Task<TokenResult<TokenForParameters>> GetTokenAsync(
        ClaimsPrincipal user,
        UserTokenRequestParameters? parameters = null,
        CancellationToken ct = default)
    {
        var sessionId = KeycloakSessionConstants.GetSessionId(user);
        if (string.IsNullOrWhiteSpace(sessionId) || _invalidated.ContainsKey(sessionId))
        {
            return Task.FromResult<TokenResult<TokenForParameters>>(
                TokenResult.Failure("session_invalidated", "Keycloak session is missing or invalidated."));
        }

        if (!_sessions.TryGetValue(sessionId, out var entry))
        {
            return Task.FromResult<TokenResult<TokenForParameters>>(
                TokenResult.Failure("token_not_found", "No server-side token record exists for this session."));
        }

        var refreshToken = entry.Token.RefreshToken is { } rt
            ? new UserRefreshToken(rt, entry.Token.DPoPJsonWebKey)
            : null;

        var result = refreshToken is not null
            ? new TokenForParameters(entry.Token, refreshToken)
            : new TokenForParameters(entry.Token, null!);

        return Task.FromResult(TokenResult.Success(result));
    }

    /// <inheritdoc />
    public Task StoreTokenAsync(
        ClaimsPrincipal user,
        UserToken token,
        UserTokenRequestParameters? parameters = null,
        CancellationToken ct = default)
    {
        var sessionId = KeycloakSessionConstants.GetSessionId(user);
        if (string.IsNullOrWhiteSpace(sessionId) || _invalidated.ContainsKey(sessionId))
        {
            // Fail closed: never resurrect an invalidated session or store without a session ID.
            return Task.CompletedTask;
        }

        _sessions.AddOrUpdate(
            sessionId,
            _ => new SessionEntry(token, RotationCount: 1),
            (_, existing) =>
            {
                // Re-check invalidation under race conditions.
                if (_invalidated.ContainsKey(sessionId))
                {
                    return existing;
                }

                var changed = existing.Token.AccessToken != token.AccessToken
                    || existing.Token.RefreshToken != token.RefreshToken;
                return new SessionEntry(
                    token,
                    changed ? existing.RotationCount + 1 : existing.RotationCount);
            });

        // If invalidation raced with AddOrUpdate, ensure the entry is removed.
        if (_invalidated.ContainsKey(sessionId))
        {
            _sessions.TryRemove(sessionId, out _);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ClearTokenAsync(
        ClaimsPrincipal user,
        UserTokenRequestParameters? parameters = null,
        CancellationToken ct = default)
    {
        var sessionId = KeycloakSessionConstants.GetSessionId(user);
        InvalidateSession(sessionId);
        return Task.CompletedTask;
    }

    /// <summary>Returns <c>true</c> only when the session exists and has not been invalidated.</summary>
    public bool IsSessionActive(string? sessionId)
        => !string.IsNullOrWhiteSpace(sessionId)
            && !_invalidated.ContainsKey(sessionId)
            && _sessions.ContainsKey(sessionId);

    /// <summary>
    /// Removes the session's server-side token record and marks it invalidated so racing refreshes
    /// or subsequent cookie validations cannot reuse it.
    /// </summary>
    public void InvalidateSession(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return;
        }

        _invalidated[sessionId] = timeProvider.GetUtcNow();
        _sessions.TryRemove(sessionId, out _);
    }

    /// <summary>Returns non-secret metadata for a session (for deterministic testing).</summary>
    public KeycloakSessionMetadata? GetMetadata(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        var invalidated = _invalidated.ContainsKey(sessionId);
        if (_sessions.TryGetValue(sessionId, out var entry))
        {
            return new KeycloakSessionMetadata(
                entry.RotationCount,
                entry.Token.Expiration,
                entry.Token.RefreshToken is not null,
                invalidated);
        }

        return invalidated
            ? new KeycloakSessionMetadata(0, DateTimeOffset.MinValue, HasRefreshToken: false, IsInvalidated: true)
            : null;
    }

    private sealed record SessionEntry(
        UserToken Token,
        int RotationCount);
}

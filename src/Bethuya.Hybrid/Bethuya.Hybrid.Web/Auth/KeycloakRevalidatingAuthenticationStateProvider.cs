using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;

namespace Bethuya.Hybrid.Web.Auth;

/// <summary>
/// Keycloak-specific <see cref="RevalidatingServerAuthenticationStateProvider"/> that verifies
/// the circuit's per-sign-in session still exists in <see cref="KeycloakServerSideTokenStore"/>
/// and has not been invalidated (e.g. after Web restart, sign-out, or failed refresh).
/// </summary>
internal sealed class KeycloakRevalidatingAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    KeycloakServerSideTokenStore tokenStore,
    CircuitSessionNotifier sessionNotifier)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromSeconds(30);

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState,
        CancellationToken cancellationToken)
    {
        var user = authenticationState.User;
        if (user.Identity?.IsAuthenticated is not true)
        {
            return false;
        }

        var sessionId = KeycloakSessionConstants.GetSessionId(user);
        if (tokenStore.IsSessionActive(sessionId))
        {
            return true;
        }

        await sessionNotifier.NotifySessionInvalidatedAsync().ConfigureAwait(false);
        return false;
    }
}

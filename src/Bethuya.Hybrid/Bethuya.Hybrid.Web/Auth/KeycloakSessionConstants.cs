using System.Security.Claims;

namespace Bethuya.Hybrid.Web.Auth;

/// <summary>Constants and helpers for per-sign-in Keycloak Web sessions.</summary>
internal static class KeycloakSessionConstants
{
    /// <summary>
    /// Claim type holding the opaque per-sign-in session identifier minted during the OIDC
    /// callback. Token storage is keyed by this claim (never by <c>sub</c> alone) so concurrent
    /// sessions of the same user remain completely isolated.
    /// </summary>
    public const string SessionIdClaimType = "bethuya:sid";

    /// <summary>Static SSR endpoint that clears a stale cookie and starts a fresh OIDC challenge.</summary>
    public const string SessionExpiredPath = "/authentication/session-expired";

    /// <summary>Extracts the opaque per-sign-in session identifier from a principal.</summary>
    public static string? GetSessionId(ClaimsPrincipal? principal)
        => principal?.FindFirst(SessionIdClaimType)?.Value;
}

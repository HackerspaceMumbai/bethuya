using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using ServiceDefaults.Auth;

namespace Microsoft.Extensions.Hosting;

/// <summary>Extension methods for configuring Bethuya authentication on the Web (cookie + OIDC) and Backend (JWT Bearer) projects.</summary>
public static class BethuyaAuthenticationExtensions
{
    /// <summary>
    /// Configuration key (relative to the <c>Authentication</c> section) that explicitly opts in to the
    /// insecure development authentication handler outside the Development environment.
    /// </summary>
    public const string AllowInsecureDevAuthKey = $"{BethuyaAuthOptions.SectionName}:AllowInsecureDevAuth";

    /// <summary>
    /// Adds Bethuya authentication for the Blazor Web App (cookie + OIDC).
    /// Reads the <c>Authentication</c> configuration section to select the provider.
    /// </summary>
    public static TBuilder AddBethuyaWebAuthentication<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.Configure<BethuyaAuthOptions>(
            builder.Configuration.GetSection(BethuyaAuthOptions.SectionName));

        var authOptions = new BethuyaAuthOptions();
        builder.Configuration.GetSection(BethuyaAuthOptions.SectionName).Bind(authOptions);

        if (authOptions.Provider == AuthProviderType.None)
        {
            EnsureInsecureDevAuthAllowed(builder);

            builder.Services.AddAuthentication(DevelopmentAuthenticationDefaults.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, DevelopmentAuthenticationHandler>(
                    DevelopmentAuthenticationDefaults.SchemeName,
                    _ => { });
            builder.Services.AddCascadingAuthenticationState();
            return builder;
        }

        var isDevelopment = builder.Environment.IsDevelopment();
        var services = builder.Services;
        services.AddAuthentication(options =>
            {
                options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
                options.DefaultSignOutScheme = OpenIdConnectDefaults.AuthenticationScheme;
            })
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, oidc =>
            {
                ConfigureOidc(oidc, authOptions, isDevelopment);
            });

        services.AddCascadingAuthenticationState();

        return builder;
    }

    /// <summary>
    /// Adds Bethuya authentication for the Backend API (JWT Bearer).
    /// Reads the <c>Authentication</c> configuration section to determine the issuer.
    /// </summary>
    public static TBuilder AddBethuyaApiAuthentication<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.Configure<BethuyaAuthOptions>(
            builder.Configuration.GetSection(BethuyaAuthOptions.SectionName));

        var authOptions = new BethuyaAuthOptions();
        builder.Configuration.GetSection(BethuyaAuthOptions.SectionName).Bind(authOptions);

        if (authOptions.Provider == AuthProviderType.None)
        {
            EnsureInsecureDevAuthAllowed(builder);

            builder.Services.AddAuthentication(DevelopmentAuthenticationDefaults.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, DevelopmentAuthenticationHandler>(
                    DevelopmentAuthenticationDefaults.SchemeName,
                    _ => { });
            return builder;
        }

        if (authOptions.Provider == AuthProviderType.Keycloak
            && string.IsNullOrWhiteSpace(authOptions.Keycloak.Audience))
        {
            throw new InvalidOperationException(
                "Authentication:Keycloak:Audience must be configured when Authentication:Provider is set to Keycloak.");
        }

        var isDevelopment = builder.Environment.IsDevelopment();
        var services = builder.Services;
        services.AddAuthentication()
            .AddJwtBearer(jwt =>
            {
                jwt.Authority = GetAuthority(authOptions);
                jwt.Audience = GetAudience(authOptions);
                jwt.RequireHttpsMetadata = !isDevelopment;
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters.NameClaimType = "name";
                jwt.TokenValidationParameters.RoleClaimType = GetRoleClaim(authOptions);
                jwt.TokenValidationParameters.ValidateIssuer = true;
                jwt.TokenValidationParameters.ValidateAudience = true;
                jwt.TokenValidationParameters.ValidateLifetime = true;
                jwt.TokenValidationParameters.ValidateIssuerSigningKey = true;
                jwt.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);

                if (authOptions.Provider == AuthProviderType.Keycloak)
                {
                    var roleClaimType = jwt.TokenValidationParameters.RoleClaimType;
                    jwt.Events ??= new JwtBearerEvents();
                    var existingOnTokenValidated = jwt.Events.OnTokenValidated;
                    jwt.Events.OnTokenValidated = async context =>
                    {
                        if (existingOnTokenValidated is not null)
                        {
                            await existingOnTokenValidated(context);
                        }

                        ProjectKeycloakRoles(context.Principal, roleClaimType);
                    };
                }
            });

        return builder;
    }

    /// <summary>
    /// Fails closed when the insecure development authentication handler (Provider=None) is selected
    /// outside the Development environment without an explicit opt-in. This prevents a misconfigured
    /// production deploy from authenticating every anonymous request as a full administrator.
    /// </summary>
    private static void EnsureInsecureDevAuthAllowed<TBuilder>(TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        if (builder.Environment.IsDevelopment())
        {
            return;
        }

        if (builder.Configuration.GetValue<bool>(AllowInsecureDevAuthKey))
        {
            return;
        }

        throw new InvalidOperationException(
            $"Insecure development authentication (Authentication:Provider=None) is only permitted in the " +
            $"Development environment. The current environment is '{builder.Environment.EnvironmentName}'. " +
            $"Configure a real authentication provider, or explicitly set '{AllowInsecureDevAuthKey}=true' " +
            $"to opt in to the insecure development handler.");
    }

    /// <summary>
    /// Adds authentication and authorization middleware to the pipeline.
    /// Call after <see cref="Extensions.UseSecurityDefaults"/> and before <c>UseAntiforgery</c>.
    /// </summary>
    public static WebApplication UseBethuyaAuthentication(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }

    /// <summary>Maps login and logout endpoints for the OIDC flow.</summary>
    public static IEndpointRouteBuilder MapBethuyaAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var authOptions = new BethuyaAuthOptions();
        endpoints.ServiceProvider.GetRequiredService<IConfiguration>()
            .GetSection(BethuyaAuthOptions.SectionName)
            .Bind(authOptions);

        var group = endpoints.MapGroup("/authentication");

        // Login/logout must be reachable by unauthenticated users. Without this, enabling the
        // authenticated fallback policy (Authorization:EnforceAuthenticatedFallback=true) would
        // require authentication to reach the login route and deadlock the sign-in flow.
        group.AllowAnonymous();

        if (authOptions.Provider == AuthProviderType.None)
        {
            group.MapGet("/login", (string? returnUrl) =>
                Results.Redirect(string.IsNullOrWhiteSpace(returnUrl) ? "/" : returnUrl));

            group.MapPost("/logout", () => Results.Redirect("/"));

            return endpoints;
        }

        group.MapGet("/login", async (string? returnUrl, HttpContext context) =>
        {
            await context.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme,
                new AuthenticationProperties { RedirectUri = returnUrl ?? "/" });
        });

        group.MapPost("/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            await context.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme,
                new AuthenticationProperties { RedirectUri = "/" });
        });

        return endpoints;
    }

    private static void ConfigureOidc(OpenIdConnectOptions oidc, BethuyaAuthOptions authOptions, bool isDevelopment)
    {
        oidc.ResponseType = OpenIdConnectResponseType.Code;
        oidc.SaveTokens = true;
        oidc.GetClaimsFromUserInfoEndpoint = true;
        oidc.MapInboundClaims = false;

        oidc.Scope.Clear();
        oidc.Scope.Add("openid");
        oidc.Scope.Add("profile");
        oidc.Scope.Add("email");

        oidc.TokenValidationParameters.NameClaimType = "name";
        oidc.TokenValidationParameters.RoleClaimType = GetRoleClaim(authOptions);

        switch (authOptions.Provider)
        {
            case AuthProviderType.Entra:
                ConfigureEntra(oidc, authOptions.Entra);
                break;
            case AuthProviderType.Auth0:
                ConfigureAuth0(oidc, authOptions.Auth0);
                break;
            case AuthProviderType.Keycloak:
                ConfigureKeycloak(oidc, authOptions.Keycloak, isDevelopment);
                break;
        }
    }

    private static void ConfigureEntra(OpenIdConnectOptions oidc, EntraOptions entra)
    {
        var authority = string.IsNullOrEmpty(entra.Domain)
            ? $"{entra.Instance.TrimEnd('/')}/{entra.TenantId}/v2.0"
            : $"https://{entra.Domain}/{entra.TenantId}/v2.0";

        oidc.Authority = authority;
        oidc.ClientId = entra.ClientId;
        oidc.ClientSecret = entra.ClientSecret;
        oidc.CallbackPath = entra.CallbackPath;
    }

    private static void ConfigureAuth0(OpenIdConnectOptions oidc, Auth0Options auth0)
    {
        oidc.Authority = $"https://{auth0.Domain}";
        oidc.ClientId = auth0.ClientId;
        oidc.ClientSecret = auth0.ClientSecret;
        oidc.CallbackPath = auth0.CallbackPath;

        if (!string.IsNullOrEmpty(auth0.Audience))
        {
            oidc.Resource = auth0.Audience;
        }
    }

    private static void ConfigureKeycloak(OpenIdConnectOptions oidc, KeycloakOptions keycloak, bool isDevelopment)
    {
        oidc.Authority = keycloak.Authority;
        oidc.ClientId = keycloak.ClientId;
        oidc.ClientSecret = keycloak.ClientSecret;
        oidc.CallbackPath = keycloak.CallbackPath;

        if (isDevelopment && IsHttpAuthority(keycloak.Authority))
        {
            oidc.RequireHttpsMetadata = false;
        }

        var roleClaimType = oidc.TokenValidationParameters.RoleClaimType;
        oidc.Events ??= new OpenIdConnectEvents();

        var existingOnTokenValidated = oidc.Events.OnTokenValidated;
        oidc.Events.OnTokenValidated = async context =>
        {
            if (existingOnTokenValidated is not null)
            {
                await existingOnTokenValidated(context);
            }

            ProjectKeycloakRoles(context.Principal, roleClaimType);
        };

        var existingOnUserInfoReceived = oidc.Events.OnUserInformationReceived;
        oidc.Events.OnUserInformationReceived = async context =>
        {
            if (existingOnUserInfoReceived is not null)
            {
                await existingOnUserInfoReceived(context);
            }

            ProjectKeycloakRolesFromUserInfo(context.Principal, context.User.RootElement, roleClaimType);
        };
    }

    private static bool IsHttpAuthority(string? authority)
        => Uri.TryCreate(authority, UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

    private static void ProjectKeycloakRoles(ClaimsPrincipal? principal, string roleClaimType)
    {
        if (principal?.Identity is not ClaimsIdentity identity)
        {
            return;
        }

        var realmAccessValues = identity.FindAll("realm_access")
            .Select(claim => claim.Value)
            .ToArray();

        foreach (var rawJson in realmAccessValues)
        {
            AddDistinctRoleClaims(identity, roleClaimType, ExtractRolesFromRealmAccess(rawJson));
        }

        DeduplicateClaims(identity, roleClaimType);
    }

    private static void ProjectKeycloakRolesFromUserInfo(
        ClaimsPrincipal? principal,
        JsonElement userInfo,
        string roleClaimType)
    {
        if (principal?.Identity is not ClaimsIdentity identity)
        {
            return;
        }

        if (userInfo.ValueKind == JsonValueKind.Object)
        {
            if (userInfo.TryGetProperty("roles", out var rolesElement))
            {
                AddDistinctRoleClaims(identity, roleClaimType, ExtractStringValues(rolesElement));
            }

            if (userInfo.TryGetProperty("realm_access", out var realmAccessElement)
                && realmAccessElement.ValueKind == JsonValueKind.Object
                && realmAccessElement.TryGetProperty("roles", out var realmRolesElement))
            {
                AddDistinctRoleClaims(identity, roleClaimType, ExtractStringValues(realmRolesElement));
            }
        }

        DeduplicateClaims(identity, roleClaimType);
    }

    private static void AddDistinctRoleClaims(
        ClaimsIdentity identity,
        string roleClaimType,
        IEnumerable<string> roles)
    {
        var existing = identity.FindAll(roleClaimType)
            .Select(claim => claim.Value)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var role in roles)
        {
            if (!string.IsNullOrWhiteSpace(role) && existing.Add(role))
            {
                identity.AddClaim(new Claim(roleClaimType, role));
            }
        }
    }

    private static void DeduplicateClaims(ClaimsIdentity identity, string claimType)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in identity.FindAll(claimType).ToArray())
        {
            if (!seen.Add(claim.Value))
            {
                identity.RemoveClaim(claim);
            }
        }
    }

    private static List<string> ExtractRolesFromRealmAccess(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("roles", out var rolesElement))
            {
                return ExtractStringValues(rolesElement);
            }
        }
        catch (JsonException)
        {
            // Malformed realm_access claim yields no role projections (fail closed).
        }

        return [];
    }

    private static List<string> ExtractStringValues(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var single = element.GetString();
            return string.IsNullOrWhiteSpace(single) ? [] : [single];
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            var values = new List<string>();
            foreach (var item in element.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        values.Add(value);
                    }
                }
            }

            return values;
        }

        return [];
    }

    private static string GetAuthority(BethuyaAuthOptions options) => options.Provider switch
    {
        AuthProviderType.Entra => string.IsNullOrEmpty(options.Entra.Domain)
            ? $"{options.Entra.Instance.TrimEnd('/')}/{options.Entra.TenantId}/v2.0"
            : $"https://{options.Entra.Domain}/{options.Entra.TenantId}/v2.0",
        AuthProviderType.Auth0 => $"https://{options.Auth0.Domain}",
        AuthProviderType.Keycloak => options.Keycloak.Authority,
        _ => ""
    };

    private static string GetAudience(BethuyaAuthOptions options) => options.Provider switch
    {
        AuthProviderType.Entra => options.Entra.ClientId,
        AuthProviderType.Auth0 => options.Auth0.Audience,
        AuthProviderType.Keycloak => options.Keycloak.Audience,
        _ => ""
    };

    private static string GetRoleClaim(BethuyaAuthOptions options) => options.Provider switch
    {
        AuthProviderType.Entra => "roles",
        AuthProviderType.Auth0 => "https://bethuya.dev/roles",
        AuthProviderType.Keycloak => "roles",
        _ => "role"
    };
}

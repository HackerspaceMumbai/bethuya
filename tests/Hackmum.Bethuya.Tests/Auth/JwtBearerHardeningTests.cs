using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using ServiceDefaults.Auth;

namespace Hackmum.Bethuya.Tests.Auth;

/// <summary>
/// Verifies Backend JWT Bearer hardening, Keycloak explicit API audience and role resolution,
/// Web OIDC HTTPS metadata behavior, Entra/Auth0 preservation, ignoring dev persona headers
/// under Keycloak, and committed Keycloak dev realm JSON invariants.
/// </summary>
public class JwtBearerHardeningTests : IAsyncDisposable
{
    private const string TestAuthority = "http://keycloak.local.test/realms/bethuya";
    private const string ApiAudience = "bethuya-api";
    private const string WebClientId = "bethuya-web";
    private static readonly RSA SigningRsa = RSA.Create(2048);
    private static readonly RsaSecurityKey SigningKey = new(SigningRsa) { KeyId = "bethuya-test-key" };

    private readonly List<WebApplication> _apps = [];
    private readonly List<HttpClient> _clients = [];

    [Test]
    public async Task ApiAuthentication_RealProvider_Production_HardensTokenValidation()
    {
        var options = BuildJwtBearerOptions(Environments.Production);

        await Assert.That(options.RequireHttpsMetadata).IsTrue();
        await Assert.That(options.Audience).IsEqualTo(ApiAudience);
        await Assert.That(options.TokenValidationParameters.ValidateIssuer).IsTrue();
        await Assert.That(options.TokenValidationParameters.ValidateAudience).IsTrue();
        await Assert.That(options.TokenValidationParameters.ValidateLifetime).IsTrue();
        await Assert.That(options.TokenValidationParameters.ValidateIssuerSigningKey).IsTrue();
        await Assert.That(options.TokenValidationParameters.RoleClaimType).IsEqualTo("roles");
        await Assert.That(options.TokenValidationParameters.NameClaimType).IsEqualTo("name");
        await Assert.That(options.TokenValidationParameters.ClockSkew).IsEqualTo(TimeSpan.FromSeconds(30));
    }

    [Test]
    public async Task ApiAuthentication_RealProvider_Development_AllowsHttpMetadata()
    {
        var options = BuildJwtBearerOptions(Environments.Development);

        await Assert.That(options.RequireHttpsMetadata).IsFalse();
        await Assert.That(options.Audience).IsEqualTo(ApiAudience);
        await Assert.That(options.TokenValidationParameters.ValidateIssuer).IsTrue();
        await Assert.That(options.TokenValidationParameters.ValidateAudience).IsTrue();
    }

    [Test]
    public async Task ApiAuthentication_Keycloak_MissingAudience_ThrowsInvalidOperationException()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development
        });

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "Keycloak",
            ["Authentication:Keycloak:Authority"] = "http://localhost:8081/realms/bethuya",
            ["Authentication:Keycloak:ClientId"] = WebClientId,
            ["Authentication:Keycloak:Audience"] = ""
        });

        await Assert.That(() => builder.AddBethuyaApiAuthentication())
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ApiAuthentication_EntraAndAuth0_RemainUnchanged()
    {
        var entraOptions = BuildJwtBearerOptions(
            Environments.Production,
            new Dictionary<string, string?>
            {
                ["Authentication:Provider"] = "Entra",
                ["Authentication:Entra:TenantId"] = "11111111-1111-1111-1111-111111111111",
                ["Authentication:Entra:ClientId"] = "entra-client-id"
            });

        await Assert.That(entraOptions.Audience).IsEqualTo("entra-client-id");
        await Assert.That(entraOptions.TokenValidationParameters.RoleClaimType).IsEqualTo("roles");

        var auth0Options = BuildJwtBearerOptions(
            Environments.Production,
            new Dictionary<string, string?>
            {
                ["Authentication:Provider"] = "Auth0",
                ["Authentication:Auth0:Domain"] = "bethuya.example.auth0.com",
                ["Authentication:Auth0:Audience"] = "https://api.bethuya.dev"
            });

        await Assert.That(auth0Options.Audience).IsEqualTo("https://api.bethuya.dev");
        await Assert.That(auth0Options.TokenValidationParameters.RoleClaimType).IsEqualTo("https://bethuya.dev/roles");
    }

    [Test]
    [Arguments("Development", "http://localhost:8081/realms/bethuya", false)]
    [Arguments("Development", "https://keycloak.example.com/realms/bethuya", true)]
    [Arguments("Production", "http://localhost:8081/realms/bethuya", true)]
    [Arguments("Production", "https://keycloak.example.com/realms/bethuya", true)]
    public async Task WebOidc_Keycloak_RequireHttpsMetadata_OnlyRelaxedForHttpInDevelopment(
        string environment,
        string authority,
        bool expectedRequireHttpsMetadata)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment
        });

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "Keycloak",
            ["Authentication:Keycloak:Authority"] = authority,
            ["Authentication:Keycloak:ClientId"] = WebClientId,
            ["Authentication:Keycloak:Audience"] = ApiAudience,
            ["Authentication:Keycloak:ClientSecret"] = "DummySecret"
        });

        builder.AddBethuyaWebAuthentication();

        using var provider = builder.Services.BuildServiceProvider();
        var monitor = provider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>();

        if (environment == Environments.Production && authority.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            await Assert.That(() => monitor.Get(OpenIdConnectDefaults.AuthenticationScheme))
                .Throws<InvalidOperationException>();
            return;
        }

        var options = monitor.Get(OpenIdConnectDefaults.AuthenticationScheme);

        await Assert.That(options.RequireHttpsMetadata).IsEqualTo(expectedRequireHttpsMetadata);
        await Assert.That(options.TokenValidationParameters.RoleClaimType).IsEqualTo("roles");
    }

    [Test]
    public async Task ApiAuthentication_Keycloak_AcceptsExplicitApiAudience_AndRejectsWrongOrClientIdAudience()
    {
        var client = await CreateKeycloakTestServerAsync();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(audience: ApiAudience, realmRoles: [BethuyaRoleNames.Attendee]));
        var okResponse = await client.GetAsync("/whoami");
        await Assert.That(okResponse.StatusCode).IsEqualTo(HttpStatusCode.OK);

        // Web client ID must NOT satisfy Backend API audience validation.
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(audience: WebClientId, realmRoles: [BethuyaRoleNames.Attendee]));
        var webAudResponse = await client.GetAsync("/whoami");
        await Assert.That(webAudResponse.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(audience: "wrong-api", realmRoles: [BethuyaRoleNames.Attendee]));
        var wrongAudResponse = await client.GetAsync("/whoami");
        await Assert.That(wrongAudResponse.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(audience: null, realmRoles: [BethuyaRoleNames.Attendee]));
        var missingAudResponse = await client.GetAsync("/whoami");
        await Assert.That(missingAudResponse.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    [Arguments(BethuyaRoleNames.Admin, "/admin-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Organizer, "/organizer-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Curator, "/curator-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Attendee, "/attendee-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Attendee, "/organizer-only", HttpStatusCode.Forbidden)]
    [Arguments(BethuyaRoleNames.Organizer, "/admin-only", HttpStatusCode.Forbidden)]
    [Arguments(BethuyaRoleNames.Curator, "/organizer-only", HttpStatusCode.Forbidden)]
    public async Task ApiAuthentication_Keycloak_MapsRealmAccessOnlyRoles_AndEnforcesPolicies(
        string role,
        string path,
        HttpStatusCode expectedStatus)
    {
        var client = await CreateKeycloakTestServerAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateSignedJwt(audience: ApiAudience, realmRoles: [role], flatRoles: null));

        var response = await client.GetAsync(path);
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);

        var whoAmI = await client.GetFromJsonAsync<WhoAmIResponse>("/whoami");
        await Assert.That(whoAmI).IsNotNull();
        await Assert.That(whoAmI!.Roles.Count(r => string.Equals(r, role, StringComparison.Ordinal))).IsEqualTo(1);
    }

    [Test]
    [Arguments(BethuyaRoleNames.Admin, "/admin-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Organizer, "/organizer-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Curator, "/curator-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Attendee, "/attendee-only", HttpStatusCode.OK)]
    [Arguments(BethuyaRoleNames.Attendee, "/organizer-only", HttpStatusCode.Forbidden)]
    [Arguments(BethuyaRoleNames.Organizer, "/admin-only", HttpStatusCode.Forbidden)]
    [Arguments(BethuyaRoleNames.Curator, "/organizer-only", HttpStatusCode.Forbidden)]
    public async Task ApiAuthentication_Keycloak_MapsRealmAccessRolesWithoutDuplicates_AndEnforcesPolicies(
        string role,
        string path,
        HttpStatusCode expectedStatus)
    {
        var client = await CreateKeycloakTestServerAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateSignedJwt(audience: ApiAudience, realmRoles: [role], flatRoles: [role]));

        var response = await client.GetAsync(path);
        await Assert.That(response.StatusCode).IsEqualTo(expectedStatus);

        var whoAmI = await client.GetFromJsonAsync<WhoAmIResponse>("/whoami");
        await Assert.That(whoAmI).IsNotNull();
        await Assert.That(whoAmI!.Roles.Count(r => string.Equals(r, role, StringComparison.Ordinal))).IsEqualTo(1);
    }

    [Test]
    public async Task ApiAuthentication_Keycloak_MissingRoles_DeniedWithForbidden()
    {
        var client = await CreateKeycloakTestServerAsync();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateSignedJwt(audience: ApiAudience));

        var response = await client.GetAsync("/attendee-only");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ApiAuthentication_Keycloak_IgnoresDevPersonaHeader()
    {
        var client = await CreateKeycloakTestServerAsync();
        var personaKey = DevelopmentPersonaCatalog.All.First(p => p.Roles.Contains(BethuyaRoleNames.Admin)).Key;

        // Without Bearer token, persona header must NOT authenticate the caller.
        using (var unauthRequest = new HttpRequestMessage(HttpMethod.Get, "/admin-only"))
        {
            unauthRequest.Headers.Add(DevelopmentPersonaCatalog.PersonaHeaderName, personaKey);
            var unauthResponse = await client.SendAsync(unauthRequest);
            await Assert.That(unauthResponse.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        }

        // With an Attendee Bearer token, persona header must NOT escalate privileges to Admin/Organizer.
        using (var attendeeRequest = new HttpRequestMessage(HttpMethod.Get, "/organizer-only"))
        {
            attendeeRequest.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateSignedJwt(audience: ApiAudience, realmRoles: [BethuyaRoleNames.Attendee]));
            attendeeRequest.Headers.Add(DevelopmentPersonaCatalog.PersonaHeaderName, personaKey);

            var response = await client.SendAsync(attendeeRequest);
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task KeycloakRealmJson_MeetsFoundationInvariants()
    {
        var repoRoot = FindRepoRoot();
        var realmPath = Path.Combine(repoRoot, "AppHost", "AppHost", "Realms", "bethuya-realm.json");
        await Assert.That(File.Exists(realmPath)).IsTrue();

        var json = await File.ReadAllTextAsync(realmPath);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        await Assert.That(root.GetProperty("realm").GetString()).IsEqualTo("bethuya");

        var realmRoles = root.GetProperty("roles").GetProperty("realm")
            .EnumerateArray()
            .Select(r => r.GetProperty("name").GetString() ?? string.Empty)
            .ToArray();

        await Assert.That(realmRoles).IsEquivalentTo(
            [BethuyaRoleNames.Admin, BethuyaRoleNames.Organizer, BethuyaRoleNames.Curator, BethuyaRoleNames.Attendee]);
        await Assert.That(realmRoles.Contains("Member")).IsFalse();
        await Assert.That(realmRoles.Contains("Moderator")).IsFalse();

        var clients = root.GetProperty("clients").EnumerateArray().ToArray();
        foreach (var client in clients)
        {
            await Assert.That(client.GetProperty("directAccessGrantsEnabled").GetBoolean()).IsFalse();
        }

        var webClient = clients.Single(c => c.GetProperty("clientId").GetString() == WebClientId);
        var secretValue = webClient.GetProperty("secret").GetString();
        await Assert.That(secretValue).IsEqualTo("${BETHUYA_KEYCLOAK_WEB_CLIENT_SECRET}");
        await Assert.That(webClient.GetProperty("standardFlowEnabled").GetBoolean()).IsTrue();
        await Assert.That(webClient.GetProperty("publicClient").GetBoolean()).IsFalse();
        var defaultScopes = webClient.GetProperty("defaultClientScopes")
            .EnumerateArray()
            .Select(s => s.GetString() ?? string.Empty)
            .ToArray();
        await Assert.That(defaultScopes.Contains("basic")).IsTrue();

        var mappers = webClient.GetProperty("protocolMappers").EnumerateArray().ToArray();
        var audienceMapper = mappers.Single(m => m.GetProperty("protocolMapper").GetString() == "oidc-audience-mapper");
        await Assert.That(audienceMapper.GetProperty("config").GetProperty("included.client.audience").GetString())
            .IsEqualTo(ApiAudience);
        await Assert.That(audienceMapper.GetProperty("config").GetProperty("access.token.claim").GetString())
            .IsEqualTo("true");

        var roleMapper = mappers.Single(m => m.GetProperty("protocolMapper").GetString() == "oidc-usermodel-realm-role-mapper");
        await Assert.That(roleMapper.GetProperty("config").GetProperty("claim.name").GetString()).IsEqualTo("roles");
        await Assert.That(roleMapper.GetProperty("config").GetProperty("id.token.claim").GetString()).IsEqualTo("true");
        await Assert.That(roleMapper.GetProperty("config").GetProperty("access.token.claim").GetString()).IsEqualTo("true");
        await Assert.That(roleMapper.GetProperty("config").GetProperty("userinfo.token.claim").GetString()).IsEqualTo("true");

        await Assert.That(clients.Any(c => c.GetProperty("clientId").GetString() == ApiAudience)).IsTrue();

        var users = root.GetProperty("users").EnumerateArray().ToArray();
        var userRoles = users
            .SelectMany(u => u.GetProperty("realmRoles").EnumerateArray().Select(r => r.GetString()))
            .ToHashSet(StringComparer.Ordinal);
        await Assert.That(userRoles.Contains(BethuyaRoleNames.Attendee)).IsTrue();
        await Assert.That(userRoles.Contains(BethuyaRoleNames.Organizer)).IsTrue();
        await Assert.That(userRoles.Contains(BethuyaRoleNames.Curator)).IsTrue();
        await Assert.That(userRoles.Contains(BethuyaRoleNames.Admin)).IsTrue();

        foreach (var user in users)
        {
            foreach (var credential in user.GetProperty("credentials").EnumerateArray())
            {
                await Assert.That(credential.GetProperty("value").GetString()).IsEqualTo("${BETHUYA_KEYCLOAK_DEV_USER_PASSWORD}");
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }

        foreach (var app in _apps)
        {
            await app.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    private async Task<HttpClient> CreateKeycloakTestServerAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "Keycloak",
            ["Authentication:Keycloak:Authority"] = TestAuthority,
            ["Authentication:Keycloak:ClientId"] = string.Empty,
            ["Authentication:Keycloak:Audience"] = ApiAudience
        });

        builder.AddBethuyaApiAuthentication();
        builder.AddBethuyaAuthorization();

        // Supply local signing metadata without modifying production auth configuration.
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var oidcConfig = new OpenIdConnectConfiguration { Issuer = TestAuthority };
            oidcConfig.SigningKeys.Add(SigningKey);
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(oidcConfig);
        });

        var app = builder.Build();
        app.UseBethuyaAuthentication();
        app.MapGet("/whoami", (HttpContext context) => Results.Ok(new WhoAmIResponse(
            context.User.FindFirst("sub")?.Value,
            context.User.FindAll("roles").Select(c => c.Value).ToArray())))
            .RequireAuthorization();
        app.MapGet("/admin-only", () => Results.Ok("admin")).RequireAuthorization(BethuyaPolicyNames.RequireAdmin);
        app.MapGet("/organizer-only", () => Results.Ok("organizer")).RequireAuthorization(BethuyaPolicyNames.RequireOrganizer);
        app.MapGet("/curator-only", () => Results.Ok("curator")).RequireAuthorization(BethuyaPolicyNames.RequireCurator);
        app.MapGet("/attendee-only", () => Results.Ok("attendee")).RequireAuthorization(BethuyaPolicyNames.RequireAttendee);

        await app.StartAsync();
        _apps.Add(app);

        var client = app.GetTestClient();
        _clients.Add(client);
        return client;
    }

    private static string CreateSignedJwt(
        string? audience,
        string[]? realmRoles = null,
        string[]? flatRoles = null)
    {
        var claims = new List<Claim>
        {
            new("sub", "user-test-001"),
            new("name", "Test User"),
            new("email", "test@bethuya.local")
        };

        if (realmRoles is { Length: > 0 })
        {
            claims.Add(new Claim(
                "realm_access",
                JsonSerializer.Serialize(new { roles = realmRoles }),
                JsonClaimValueTypes.Json));
        }

        if (flatRoles is { Length: > 0 })
        {
            foreach (var role in flatRoles)
            {
                claims.Add(new Claim("roles", role));
            }
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = TestAuthority,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256)
        };

        var handler = new JwtSecurityTokenHandler();
        return handler.WriteToken(handler.CreateToken(descriptor));
    }

    private static JwtBearerOptions BuildJwtBearerOptions(
        string environment,
        Dictionary<string, string?>? overrides = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment
        });

        builder.Configuration.AddInMemoryCollection(overrides ?? new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "Keycloak",
            ["Authentication:Keycloak:Authority"] = "https://keycloak.example.com/realms/bethuya",
            ["Authentication:Keycloak:ClientId"] = WebClientId,
            ["Authentication:Keycloak:Audience"] = ApiAudience
        });

        builder.AddBethuyaApiAuthentication();

        using var provider = builder.Services.BuildServiceProvider();
        var monitor = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>();
        return monitor.Get(JwtBearerDefaults.AuthenticationScheme);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Bethuya.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root (Bethuya.slnx).");
    }

    private sealed record WhoAmIResponse(string? Sub, string[] Roles);
}

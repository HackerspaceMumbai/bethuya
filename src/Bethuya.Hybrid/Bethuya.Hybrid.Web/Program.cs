using System.Text.Json;
using System.Text.Json.Serialization;
using Bethuya.Hybrid.Web.Components;
using Bethuya.Hybrid.Shared.Services;
using Bethuya.Hybrid.Web.Auth;
using Bethuya.Hybrid.Web.Services;
using BlazorBlueprint.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Http.Resilience;
using Refit;

var builder = WebApplication.CreateBuilder(args);

builder.AddBethuyaKeyVaultConfiguration();

builder.Services.ExcludeAIUnavailableFromResilience();

if (!builder.Environment.IsDevelopment())
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders =
            ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        var configuredForwardLimit = builder.Configuration.GetValue<int?>("ForwardedHeaders:ForwardLimit");

        options.ForwardLimit = configuredForwardLimit is > 0
            ? configuredForwardLimit
            : 1;

        options.RequireHeaderSymmetry = true;

        var knownProxies =
            builder.Configuration
                .GetSection("ForwardedHeaders:KnownProxies")
                .Get<string[]>()
            ?? [];

        foreach (var knownProxy in knownProxies)
        {
            if (System.Net.IPAddress.TryParse(knownProxy, out var proxyAddress))
            {
                options.KnownProxies.Add(proxyAddress);
            }
        }

        var knownNetworks =
            builder.Configuration
                .GetSection("ForwardedHeaders:KnownNetworks")
                .Get<string[]>()
            ?? [];

        foreach (var knownNetwork in knownNetworks)
        {
            if (System.Net.IPNetwork.TryParse(knownNetwork, out var network))
            {
                options.KnownIPNetworks.Add(network);
            }
        }
    });
}


builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

builder.Services.AddBlazorBlueprintComponents();
builder.AddSocialProfileConnectionAuthentication();

// Add device-specific services used by the Bethuya.Hybrid.Shared project
builder.Services.AddSingleton<IFormFactor, FormFactor>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ICommunityCommandCenterService, DeterministicCommunityCommandCenterService>();
builder.Services.AddSingleton<ICommunityParticipationService, DeterministicCommunityParticipationService>();
builder.Services.AddSingleton<IOpportunityEngineService, DeterministicOpportunityEngineService>();
builder.Services.AddSingleton<ICommandCenterAudienceResolver, ClaimsCommandCenterAudienceResolver>();

// Authentication — provider selected via appsettings "Authentication:Provider"
builder.AddBethuyaWebAuthentication();
builder.AddBethuyaAuthorization();

// Resolve auth options to determine provider mode
var authOptions = new BethuyaAuthOptions();
builder.Configuration.GetSection(BethuyaAuthOptions.SectionName).Bind(authOptions);

if (authOptions.Provider == AuthProviderType.None)
{
    // Dev mode: persona-aware auth state + claims-based user service.
    builder.Services.AddScoped<AuthenticationStateProvider, DevelopmentAuthenticationStateProvider>();
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUserService, ClaimsCurrentUserService>();

    // Belt-and-suspenders: only register persona propagation handler in Development.
    // The handler forwards the selected persona cookie key as a header to all Backend Refit calls
    // so the Backend DevelopmentAuthenticationHandler constructs the matching persona principal.
    if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddTransient<DevPersonaPropagationHandler>();

        // Marker service that gates DevPersonaToolbar availability. Registered under the
        // exact same condition as the persona endpoints (see MapDevPersonaEndpoints below) so
        // the toolbar can never render when the endpoints it depends on are not mapped.
        builder.Services.AddSingleton<IDevPersonaToolbarFeature, DevPersonaToolbarFeature>();
    }
}
else if (authOptions.Provider == AuthProviderType.Keycloak)
{
    // Keycloak: Web-only Duende 4.3.0 server-side token store (ID token only in cookie),
    // per-sign-in session isolation, circuit-safe token forwarding, and revocation on sign-out.
    builder.Services.AddScoped<ICurrentUserService, ClaimsCurrentUserService>();
    builder.Services.AddHttpContextAccessor();
    builder.AddBethuyaKeycloakWebTokenManagement();
}
else
{
    // Entra / Auth0: unchanged existing OIDC auth state + cookie token forwarding.
    builder.Services.AddScoped<AuthenticationStateProvider, PersistingRevalidatingAuthenticationStateProvider>();
    builder.Services.AddScoped<ICurrentUserService, ClaimsCurrentUserService>();
    builder.Services.AddHttpContextAccessor();

    // Forward the signed-in user's access token to the Backend API so it can enforce authorization.
    builder.Services.AddScoped<IBackendAccessTokenProvider, HttpContextBackendAccessTokenProvider>();
    builder.Services.AddTransient<BackendAccessTokenHandler>();
}

// Attaches the backend access-token handler (real providers) or persona propagation handler
// (Provider=None + Development) to a Refit client. In dev mode the selected persona cookie key
// is forwarded as X-Bethuya-Dev-Persona so the Backend constructs the matching persona principal.
IHttpClientBuilder ConfigureBackendAuth(IHttpClientBuilder clientBuilder)
{
    if (authOptions.Provider == AuthProviderType.Keycloak)
    {
        clientBuilder.AddHttpMessageHandler<KeycloakBackendAccessTokenHandler>();
    }
    else if (authOptions.Provider != AuthProviderType.None)
    {
        clientBuilder.AddHttpMessageHandler<BackendAccessTokenHandler>();
    }
    else if (builder.Environment.IsDevelopment())
    {
        // DevPersonaPropagationHandler forwards the persona cookie key to the Backend as a header.
        // No-op when no persona cookie is set (legacy default behavior is preserved).
        clientBuilder.AddHttpMessageHandler<DevPersonaPropagationHandler>();
    }

    return clientBuilder;
}

// When a real provider is configured the user's access token is forwarded to the backend; force
// HTTPS for those clients so the bearer token can never travel over a plaintext HTTP
// service-discovery fallback. In dev (Provider=None) no token is attached, so the flexible
// "https+http" scheme is retained.
var backendBaseAddress = new Uri(
    authOptions.Provider == AuthProviderType.None ? "https+http://backend" : "https://backend");

// Refit typed client for Backend Events API (Aspire service discovery)
ConfigureBackendAuth(builder.Services
    .AddRefitClient<IEventApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler(options =>
    {
        // File uploads can exceed the default 30s timeout
        options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(2);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(3);
        // Circuit breaker sampling must be ≥ 2× attempt timeout
        options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(5);
        options.Retry.DisableForUnsafeHttpMethods();
    });

ConfigureBackendAuth(builder.Services
    .AddRefitClient<IImageUploadApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient(c =>
    {
        c.BaseAddress = backendBaseAddress;
        c.Timeout = TimeSpan.FromSeconds(15);
    }));

// Refit typed client for Backend Planning Cycle API (Aspire service discovery)
ConfigureBackendAuth(builder.Services
    .AddRefitClient<IPlanningCycleApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler(options => options.Retry.DisableForUnsafeHttpMethods());

// Refit typed client for Backend Profile API (Aspire service discovery)
ConfigureBackendAuth(builder.Services
    .AddRefitClient<IProfileApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler();

ConfigureBackendAuth(builder.Services
    .AddRefitClient<ICommunityPassportApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler();

// Refit typed client for Backend Registrations API (Aspire service discovery)
ConfigureBackendAuth(builder.Services
    .AddRefitClient<IRegistrationApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler();

ConfigureBackendAuth(builder.Services
    .AddRefitClient<IImportApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler(options =>
    {
        options.AttemptTimeout.Timeout = TimeSpan.FromMinutes(2);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(3);
        options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(5);
        options.Retry.DisableForUnsafeHttpMethods();
    });

// Refit typed client for Backend Curation API (Aspire service discovery)
ConfigureBackendAuth(builder.Services
    .AddRefitClient<ICurationApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient(c => c.BaseAddress = backendBaseAddress))
    .AddStandardResilienceHandler();

// CORS — origins from appsettings.json "Cors:AllowedOrigins" (empty by default in production)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy("BethuyaMobileClients", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials()));


/*builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
});*/


var app = builder.Build();



if (!app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders();
}



if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
    app.UseHttpsRedirection(); // ✅ only dev
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // HSTS optional → since HTTPS termination happens at the edge, not in the app, HSTS headers from the app won't have any effect.
    // Ensure HSTS is configured at the edge (e.g., Azure Front Door) if desired. 
}


// Security headers (CSP, X-Frame-Options, etc.) + rate limiting — from ServiceDefaults

if (!app.Environment.IsDevelopment())
{
    app.UseSecurityDefaults();
}

app.UseCors("BethuyaMobileClients");

// Authentication + Authorization middleware (no-op when provider is None)
app.UseBethuyaAuthentication();

app.UseAntiforgery();

app.MapStaticAssets();

// Auth endpoints (login/logout/user-info) — only functional when a provider is configured
app.MapBethuyaAuthEndpoints();
if (authOptions.Provider == AuthProviderType.Keycloak)
{
    app.MapKeycloakSessionEndpoints();
}
app.MapSocialProfileConnectionEndpoints();

// Dev-only persona selection endpoints (Provider=None + Development only).
if (authOptions.Provider == AuthProviderType.None && app.Environment.IsDevelopment())
{
    app.MapDevPersonaEndpoints();
}

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(
        typeof(Bethuya.Hybrid.Shared._Imports).Assembly,
        typeof(Bethuya.Hybrid.Web.Client._Imports).Assembly);

app.MapDefaultEndpoints();

app.Run();

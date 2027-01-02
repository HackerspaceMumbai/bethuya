using AppHost.Commands;
using AppHost.Extensions;
using AppHost.Infrastructure;
using AppHost.Security;
using Azure.Provisioning.KeyVault;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Foundry;
using Scalar.Aspire;

var builder = DistributedApplication.CreateBuilder(args);
var foundryEnabled = builder.EnableExternalService("Foundry");
var cloudinaryEnabled = builder.EnableExternalService("Cloudinary");
var githubOAuthEnabled = builder.EnableExternalService("GitHubOAuth");
var linkedInOAuthEnabled = builder.EnableExternalService("LinkedInOAuth");
var azureOpenAiEnabled = builder.EnableExternalService("AzureOpenAI");
var openAiEnabled = builder.EnableExternalService("OpenAI");
var copilotSdkEnabled = builder.EnableExternalService("CopilotSdk");
var plannerSampleEnabled = builder.EnablePlannerDevelopmentSample(foundryEnabled);
var externalPlannerEnabled = builder.ResolveBoolean("PlannerInvoker:Enabled");
var externalPlannerBaseUrl = builder.Configuration["PlannerInvoker:BaseUrl"];
if (externalPlannerEnabled && !foundryEnabled && !plannerSampleEnabled
    && string.IsNullOrWhiteSpace(externalPlannerBaseUrl))
{
    throw new InvalidOperationException("PlannerInvoker:Enabled requires PlannerInvoker:BaseUrl when no hosted planner is selected.");
}

var acaEnv = builder.EnableCloudInfrastructure()
    ? builder.AddAzureContainerAppEnvironment("bethuya-env")
    : null;

var enableOnboardingFlowInDevelopment = string.Equals(
    Environment.GetEnvironmentVariable("ONBOARDING_ENABLE_FLOW_IN_DEVELOPMENT")
        ?? builder.ResolveOptional(
            "false",
            "Onboarding:EnableFlowInDevelopment",
            "Parameters:onboarding-enable-flow-in-development",
            "onboarding-enable-flow-in-development"),
    "true",
    StringComparison.OrdinalIgnoreCase);




// TODO:
// Migrate Azure SQL authentication to
// Entra ID + Managed Identity.
// Eliminate SQL passwords in production.

var sql = builder.ConfigureDatabase(acaEnv);


var cloudinaryCloudName = cloudinaryEnabled ? builder.AddParameter("cloudinary-cloud-name") : null;
var cloudinaryApiKey = cloudinaryEnabled ? builder.AddParameter("cloudinary-api-key", secret: true) : null;
var cloudinaryApiSecret = cloudinaryEnabled ? builder.AddParameter("cloudinary-api-secret", secret: true) : null;
var socialGithubClientId = githubOAuthEnabled ? builder.AddParameter("oauth-github-clientid", secret: true) : null;
var socialGithubClientSecret = githubOAuthEnabled ? builder.AddParameter("oauth-github-clientsecret", secret: true) : null;
var socialLinkedInClientId = linkedInOAuthEnabled ? builder.AddParameter("oauth-linkedin-clientid", secret: true) : null;
var socialLinkedInClientSecret = linkedInOAuthEnabled ? builder.AddParameter("oauth-linkedin-clientsecret", secret: true) : null;


// Key Vault - provisioned in Azure only; no local emulator exists.
// Only wire it in publish mode (azd up) so local dev starts without Azure credentials.
var keyVault = builder.ConfigureKeyVault();

if (keyVault is not null)
{
    // PRODUCTION: Seed AppHost parameters into canonical Key Vault secret names.
    // Use AddBridgedSecret to avoid resource-name collisions between ParameterResource
    // and AzureKeyVaultSecretResource while preserving canonical `--` secret names.
    keyVault.AddBridgedSecret("Cloudinary--CloudName", cloudinaryCloudName!);
    keyVault.AddBridgedSecret("Cloudinary--ApiKey", cloudinaryApiKey!);
    keyVault.AddBridgedSecret("Cloudinary--ApiSecret", cloudinaryApiSecret!);
    keyVault.AddBridgedSecret("SocialConnections--GitHub--ClientId", socialGithubClientId!);
    keyVault.AddBridgedSecret("SocialConnections--GitHub--ClientSecret", socialGithubClientSecret!);
    keyVault.AddBridgedSecret("SocialConnections--LinkedIn--ClientId", socialLinkedInClientId!);
    keyVault.AddBridgedSecret("SocialConnections--LinkedIn--ClientSecret", socialLinkedInClientSecret!);
}




// Keycloak - local dev only; not published to Azure.
// The preview Keycloak package sets KC_HEALTH_ENABLED=true (boolean literal) in its container
// env vars. ACA's BaseContainerAppContext.ProcessValue cannot handle booleans, causing
// "Unsupported value type System.Boolean" during aspire deploy. In production, use Entra ID.
var keycloakAuthEnabled = builder.ResolveBoolean("Keycloak:Enabled");
if (keycloakAuthEnabled && builder.ExecutionContext.IsPublishMode)
{
    throw new InvalidOperationException(
        "Keycloak:Enabled is local-development only; configure Entra ID for publish mode.");
}

var keycloakDisableDataVolume = builder.ResolveBoolean("Keycloak:DisableDataVolume");
var keycloakDataVolumeName = builder.Configuration["Keycloak:DataVolumeName"];
var keycloakRealmImportPath = builder.Configuration["Keycloak:RealmImportPath"];
var keycloakRealm = string.IsNullOrWhiteSpace(builder.Configuration["Keycloak:Realm"])
    ? "bethuya"
    : builder.Configuration["Keycloak:Realm"]!;
var keycloakWebClientId = string.IsNullOrWhiteSpace(builder.Configuration["Keycloak:WebClientId"])
    ? "bethuya-web"
    : builder.Configuration["Keycloak:WebClientId"]!;
var keycloakApiAudience = string.IsNullOrWhiteSpace(builder.Configuration["Keycloak:ApiAudience"])
    ? "bethuya-api"
    : builder.Configuration["Keycloak:ApiAudience"]!;

if (keycloakAuthEnabled
    && string.IsNullOrWhiteSpace(keycloakRealmImportPath)
    && (!string.Equals(keycloakRealm, "bethuya", StringComparison.Ordinal)
        || !string.Equals(keycloakWebClientId, "bethuya-web", StringComparison.Ordinal)
        || !string.Equals(keycloakApiAudience, "bethuya-api", StringComparison.Ordinal)))
{
    throw new InvalidOperationException(
        "Non-default Keycloak:Realm, Keycloak:WebClientId, or Keycloak:ApiAudience requires Keycloak:RealmImportPath pointing to a matching realm import directory.");
}

IResourceBuilder<ParameterResource>? keycloakWebClientSecret = null;
IResourceBuilder<ParameterResource>? keycloakDevUserPassword = null;
IResourceBuilder<KeycloakResource>? keycloak = null;
if (builder.IsLocalDevelopment())
{
    keycloak = builder.AddKeycloak("keycloak", 8081);

    if (!keycloakDisableDataVolume)
    {
        if (!string.IsNullOrWhiteSpace(keycloakDataVolumeName))
        {
            keycloak.WithDataVolume(keycloakDataVolumeName);
        }
        else
        {
            keycloak.WithDataVolume();
        }
    }

    if (keycloakAuthEnabled)
    {
        keycloakWebClientSecret = builder.AddParameter("keycloak-web-client-secret", secret: true);
        keycloakDevUserPassword = builder.AddParameter("keycloak-dev-user-password", secret: true);

        var realmDir = Path.GetFullPath(string.IsNullOrWhiteSpace(keycloakRealmImportPath)
            ? Path.Combine(builder.AppHostDirectory, "Realms")
            : keycloakRealmImportPath);

        // Keycloak 26 --import-realm natively substitutes ${VAR_NAME} placeholders from container
        // environment variables (without the "env." prefix).
        keycloak
            .WithRealmImport(realmDir)
            .WithEnvironment("BETHUYA_KEYCLOAK_WEB_CLIENT_SECRET", keycloakWebClientSecret)
            .WithEnvironment("BETHUYA_KEYCLOAK_DEV_USER_PASSWORD", keycloakDevUserPassword);
    }
}

IResourceBuilder<DotnetProjectResource>? plannerHosted = null;

if (foundryEnabled)
{
    var foundry = builder.AddFoundry("bethuya-foundry");
#pragma warning disable ASPIRECOMPUTE003
    var foundryProject = foundry.AddProject("bethuyaProject");
#pragma warning restore

    var plannerChatModel =
        foundryProject.AddModelDeployment(
            "plannerChat",
            FoundryModel.OpenAI.Gpt41);

    plannerHosted = builder
        .AddDotnetProject(
            "planner-hosted",
            Path.Combine("..", "..", "src", "Hackmum.Bethuya.Agents.Planner.Hosted", "Hackmum.Bethuya.Agents.Planner.Hosted.csproj"),
            options => options.ExcludeLaunchProfile = true)
        .WithReference(foundryProject)
        .WithReference(plannerChatModel)
        .WaitFor(plannerChatModel)
        .WithEnvironment("Planner__EnableDevelopmentSample", "false");

    if (builder.ExecutionContext.IsPublishMode)
    {
        plannerHosted.AsHostedAgent(foundryProject);
    }
    else
    {
        plannerHosted.WithHttpEndpoint(targetPort: 8088);
    }
}
else if (plannerSampleEnabled)
{
    plannerHosted = builder.AddDotnetProject(
        "planner-hosted",
        Path.Combine("..", "..", "src", "Hackmum.Bethuya.Agents.Planner.Hosted", "Hackmum.Bethuya.Agents.Planner.Hosted.csproj"),
        options => options.ExcludeLaunchProfile = true)
        .WithHttpEndpoint(targetPort: 8088)
        .WithEnvironment("Planner__EnableDevelopmentSample", "true");
}

// Migration service - runs EF Core migrations then exits.
// Deployed as a Container App Job (not a long-running Container App) so ACA doesn't restart it.
// The job is triggered automatically via the azure.yaml postdeploy hook after each deploy.
// IMPORTANT: run `dotnet ef migrations add <Name> --project src/Hackmum.Bethuya.Infrastructure --startup-project src/Bethuya.MigrationService`
// for any DbContext schema changes before deploying.
   var migrationService = builder.AddDotnetProject(
            "migration-service",
            Path.Combine("..", "..", "src", "Bethuya.MigrationService", "Bethuya.MigrationService.csproj"))
         .WithReference(sql)
         .WaitFor(sql);

if (acaEnv is not null)
{
    migrationService.PublishAsAzureContainerAppJob().WithComputeEnvironment(acaEnv);
}


var shouldBypassOnboardingInCurrentEnvironment =
    builder.ShouldEnableOnboardingBypass(
        enableOnboardingFlowInDevelopment);

var onboardingBypassSocialConnections = shouldBypassOnboardingInCurrentEnvironment ? "true" : "false";
var onboardingBypassMandatoryProfile = shouldBypassOnboardingInCurrentEnvironment ? "true" : "false";

builder.EnforceProductionSecurityPolicies(
    shouldBypassOnboardingInCurrentEnvironment);


var backend = builder.AddDotnetProject(
    "backend",
    Path.Combine("..", "..", "src", "Hackmum.Bethuya.Backend", "Hackmum.Bethuya.Backend.csproj"),
    options => options.ExcludeLaunchProfile = true)
    .WithHttpEndpoint(port: 8080, targetPort: 8080, isProxied: false).WithReference(sql)
    .WithEnvironment("ASPNETCORE_PREVENTHOSTINGSTARTUP", "true")
    .WaitFor(sql)
    .WaitForCompletion(migrationService)
    .WithEnvironment("Onboarding__BypassMandatoryProfile", onboardingBypassMandatoryProfile)
    .WithHttpHealthCheck("/health")
    .ConfigureOptionalAiProviders(builder, foundryEnabled, azureOpenAiEnabled, openAiEnabled, copilotSdkEnabled)
    .WithEnvironment("PlannerInvoker__Enabled",
        foundryEnabled || plannerSampleEnabled || externalPlannerEnabled ? "true" : "false")
    .WithEnvironment("PlannerInvoker__DevelopmentSample", plannerSampleEnabled ? "true" : "false");
//  .WithEnvironment("ASPNETCORE_URLS", "http://0.0.0.0:8080")

if (acaEnv is not null)
{
    backend.PublishAsAzureContainerApp((infra, app) =>
    {
        app.Template.Scale.MinReplicas = 1;
        app.Template.Scale.MaxReplicas = 5;
    })
    .WithComputeEnvironment(acaEnv);
}

if (plannerHosted is not null)
{
    backend
        .WithReference(plannerHosted)
        .WithEnvironment("PlannerInvoker__BaseUrl", "https+http://planner-hosted");
}

if (externalPlannerEnabled && !string.IsNullOrWhiteSpace(externalPlannerBaseUrl))
{
    backend.WithEnvironment("PlannerInvoker__BaseUrl", externalPlannerBaseUrl);
}

var backendHttpEndpoint = backend.GetEndpoint("http");

if (builder.IsLocalDevelopment())
{
    backend.WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development");
    if (cloudinaryEnabled)
    {
        backend
            .WithEnvironment("Cloudinary__CloudName", cloudinaryCloudName!)
            .WithEnvironment("Cloudinary__ApiKey", cloudinaryApiKey!)
            .WithEnvironment("Cloudinary__ApiSecret", cloudinaryApiSecret!);
    }
    else
    {
        // Empty environment overrides prevent disabled integrations from reusing backend secrets.
        backend
            .WithEnvironment("Cloudinary__CloudName", string.Empty)
            .WithEnvironment("Cloudinary__ApiKey", string.Empty)
            .WithEnvironment("Cloudinary__ApiSecret", string.Empty);
    }

    backend.ConfigureSeedCommands(backendHttpEndpoint);
}


if (keyVault is not null)
{
    backend
        .WithReference(keyVault)
        .WithRoleAssignments(keyVault, KeyVaultBuiltInRole.KeyVaultSecretsUser);
}

var webStaticAssetsManifest = Path.GetFullPath(Path.Combine(
    AppContext.BaseDirectory,
    "..",
    "..",
    "..",
    "..",
    "..",
    "src",
    "Bethuya.Hybrid",
    "Bethuya.Hybrid.Web",
    "obj",
    "Debug",
    "net10.0",
    "staticwebassets.development.json"));

var web = builder.AddDotnetProject(
    "web",
    Path.Combine("..", "..", "src", "Bethuya.Hybrid", "Bethuya.Hybrid.Web", "Bethuya.Hybrid.Web.csproj"),
    options => options.ExcludeLaunchProfile = true)
    .WithReference(backend)
    .WaitFor(backend)
    .WithEnvironment("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "true")
    .WithEnvironment("Onboarding__BypassSocialConnections", onboardingBypassSocialConnections)
    .WithEnvironment("Onboarding__BypassMandatoryProfile", onboardingBypassMandatoryProfile)
    .WithEnvironment("ASPNETCORE_ALLOWEDHOSTS", "*");

if (acaEnv is not null)
{
    web.WithComputeEnvironment(acaEnv)
        .PublishAsAzureContainerApp((infra, app) =>
    {
        app.Template.Scale.MinReplicas = 1;
        app.Template.Scale.MaxReplicas = 5;
    });
}

if (builder.IsLocalDevelopment())
{
    web
        // Keep local callback URLs stable for OAuth providers across Aspire restarts.
        .WithHttpEndpoint(name: "http", port: 5095)
        .WithHttpsEndpoint(name: "https", port: 7112)
        .WithHttpHealthCheck("/health")
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        .WithEnvironment("ASPNETCORE_STATICWEBASSETS", webStaticAssetsManifest);
    if (githubOAuthEnabled)
    {
        web.WithEnvironment("SocialConnections__GitHub__ClientId", socialGithubClientId!)
            .WithEnvironment("SocialConnections__GitHub__ClientSecret", socialGithubClientSecret!);
    }
    else
    {
        // Empty environment overrides prevent disabled OAuth from reusing web secrets.
        web.WithEnvironment("SocialConnections__GitHub__ClientId", string.Empty)
            .WithEnvironment("SocialConnections__GitHub__ClientSecret", string.Empty);
    }

    if (linkedInOAuthEnabled)
    {
        web.WithEnvironment("SocialConnections__LinkedIn__ClientId", socialLinkedInClientId!)
            .WithEnvironment("SocialConnections__LinkedIn__ClientSecret", socialLinkedInClientSecret!);
    }
    else
    {
        web.WithEnvironment("SocialConnections__LinkedIn__ClientId", string.Empty)
            .WithEnvironment("SocialConnections__LinkedIn__ClientSecret", string.Empty);
    }
}
else
{
    web
        .WithHttpEndpoint()
        .WithExternalHttpEndpoints()
        .WithHttpHealthCheck("/health");
}

if (keyVault is not null)
{
    web
        .WithReference(keyVault)
        .WithRoleAssignments(keyVault, KeyVaultBuiltInRole.KeyVaultSecretsUser);
}

if (keycloak is not null)
{
    backend.WithReference(keycloak);
    web.WithReference(keycloak);

    if (keycloakAuthEnabled)
    {
        var keycloakHttpEndpoint = keycloak.GetEndpoint("http");
        var keycloakAuthority = ReferenceExpression.Create($"{keycloakHttpEndpoint}/realms/{keycloakRealm}");

        // Web forces https://backend whenever Authentication:Provider != None so bearer tokens
        // never traverse plaintext HTTP service discovery.
        backend
            .WithHttpsEndpoint(name: "https")
            .WaitFor(keycloak)
            .WithEnvironment("Authentication__Provider", "Keycloak")
            .WithEnvironment("Authentication__Keycloak__Authority", keycloakAuthority)
            .WithEnvironment("Authentication__Keycloak__Audience", keycloakApiAudience)
            .WithEnvironment("Authentication__Keycloak__ClientId", string.Empty);

        web
            .WaitFor(keycloak)
            .WithEnvironment("Authentication__Provider", "Keycloak")
            .WithEnvironment("Authentication__Keycloak__Authority", keycloakAuthority)
            .WithEnvironment("Authentication__Keycloak__ClientId", keycloakWebClientId)
            .WithEnvironment("Authentication__Keycloak__ClientSecret", keycloakWebClientSecret!)
            .WithEnvironment("Authentication__Keycloak__Audience", keycloakApiAudience);

        var refreshBeforeSeconds = builder.Configuration["Authentication:Keycloak:RefreshBeforeExpirationSeconds"];
        if (!string.IsNullOrWhiteSpace(refreshBeforeSeconds))
        {
            web.WithEnvironment("Authentication__Keycloak__RefreshBeforeExpirationSeconds", refreshBeforeSeconds);
        }
    }
}

// Scalar API reference - dev only; no Scalar container in Azure.
// AddScalarApiReference() registers a container with boolean env vars that cause
// "Unsupported value type System.Boolean" in ACA's BaseContainerAppContext.ProcessValue.
if (builder.IsLocalDevelopment())
{
    builder.AddScalarApiReference()
        .WithApiReference(backend);
}

builder.Build().Run();

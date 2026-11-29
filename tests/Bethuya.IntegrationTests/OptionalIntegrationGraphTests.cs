using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Aspire.Hosting.Azure;

namespace Bethuya.IntegrationTests;

/// <summary>Checks optional integration composition without starting or provisioning resources.</summary>
[NotInParallel]
public sealed class OptionalIntegrationGraphTests
{
    private static readonly string[] Integrations =
        ["Foundry", "Cloudinary", "GitHubOAuth", "LinkedInOAuth", "AzureOpenAI", "OpenAI", "CopilotSdk"];

    /// <summary>Local startup has no cloud parameters, resources, or AI waits by default.</summary>
    [Test]
    public async Task Compose_DefaultLocalGraph_ExcludesCloudAndPreservesCoreDependencies()
    {
        await using var builder = await CreateBuilderAsync();
        var names = builder.Resources.Select(resource => resource.Name).ToArray();
        await Assert.That(names.Contains("bethuya-foundry")).IsFalse();
        await Assert.That(names.Contains("planner-hosted")).IsFalse();
        await Assert.That(names.Contains("bethuya-env")).IsFalse();
        await Assert.That(names.Contains("vault")).IsFalse();
        await Assert.That(names.Any(name => name.StartsWith("cloudinary-", StringComparison.Ordinal)
            || name.StartsWith("oauth-", StringComparison.Ordinal))).IsFalse();
        await Assert.That(names.Contains("keycloak")).IsTrue();
        var backend = builder.Resources.Single(resource => resource.Name == "backend");
        await Assert.That(string.Join(",", backend.Annotations.OfType<WaitAnnotation>()
            .Select(wait => wait.Resource.Name).Where(name => !name.StartsWith("__", StringComparison.Ordinal))
            .Distinct().Order()))
            .IsEqualTo("BethuyaDb,migration-service,postgres");
        var web = builder.Resources.Single(resource => resource.Name == "web");
        await Assert.That(string.Join(",", web.Annotations.OfType<WaitAnnotation>()
            .Select(wait => wait.Resource.Name).Where(name => !name.StartsWith("__", StringComparison.Ordinal))
            .Distinct().Order()))
            .IsEqualTo("backend");
        var environment = await GetEnvironmentAsync(builder, "backend");
        foreach (var name in new[] { "Foundry", "AzureOpenAI", "OpenAI" })
        {
            await Assert.That(environment[$"AI__Providers__{name}__Enabled"]).IsEqualTo("false");
        }

        await Assert.That(environment["CopilotSdk__Enabled"]).IsEqualTo("false");
        await Assert.That(environment["PlannerInvoker__Enabled"]).IsEqualTo("false");
    }

    /// <summary>An opt-in only activates that integration and cannot block the core graph.</summary>
    [Test]
    [Arguments("Foundry")]
    [Arguments("Cloudinary")]
    [Arguments("GitHubOAuth")]
    [Arguments("LinkedInOAuth")]
    [Arguments("AzureOpenAI")]
    [Arguments("OpenAI")]
    [Arguments("CopilotSdk")]
    public async Task Compose_IndividualOptIn_EnablesOnlySelectedIntegration(string integration)
    {
        await using var builder = await CreateBuilderAsync($"ExternalServices:{integration}:Enabled=true");
        var names = builder.Resources.Select(resource => resource.Name).ToArray();
        await Assert.That(names.Contains("bethuya-foundry")).IsEqualTo(integration == "Foundry");
        await Assert.That(names.Contains("bethuyaProject")).IsEqualTo(integration == "Foundry");
        await Assert.That(names.Contains("plannerChat")).IsEqualTo(integration == "Foundry");
        await Assert.That(names.Contains("planner-hosted")).IsEqualTo(integration == "Foundry");
        await Assert.That(names.Contains("cloudinary-api-key")).IsEqualTo(integration == "Cloudinary");
        await Assert.That(names.Contains("oauth-github-clientid")).IsEqualTo(integration == "GitHubOAuth");
        await Assert.That(names.Contains("oauth-linkedin-clientid")).IsEqualTo(integration == "LinkedInOAuth");
        var backend = builder.Resources.Single(resource => resource.Name == "backend");
        await Assert.That(backend.Annotations.OfType<WaitAnnotation>()
            .Any(wait => wait.Resource.Name is "planner-hosted" or "plannerChat" or "bethuya-foundry")).IsFalse();
        var environment = await GetEnvironmentAsync(builder, "backend");
        foreach (var name in new[] { "Foundry", "AzureOpenAI", "OpenAI" })
        {
            await Assert.That(environment[$"AI__Providers__{name}__Enabled"])
                .IsEqualTo(integration == name ? "true" : "false");
        }

        await Assert.That(environment["CopilotSdk__Enabled"])
            .IsEqualTo(integration == "CopilotSdk" ? "true" : "false");
        if (integration == "Foundry")
        {
            await Assert.That(environment["PlannerInvoker__BaseUrl"]).IsEqualTo("https+http://planner-hosted");
            var plannerEnvironment = await GetEnvironmentAsync(builder, "planner-hosted");
            await Assert.That(plannerEnvironment["Planner__EnableDevelopmentSample"]).IsEqualTo("false");
        }
    }

    /// <summary>Disabled local storage and OAuth cannot reuse credentials inherited by their consumers.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Compose_ResidualStorageAndOAuthCredentials_OverridesDisabledAndPreservesEnabled(bool enabled)
    {
        await using var builder = await CreateBuilderAsync(
            $"ExternalServices:Cloudinary:Enabled={enabled}",
            $"ExternalServices:GitHubOAuth:Enabled={enabled}",
            $"ExternalServices:LinkedInOAuth:Enabled={enabled}",
            "Parameters:cloudinary-cloud-name=unused-test-cloud",
            "Parameters:cloudinary-api-key=unused-test-value",
            "Parameters:cloudinary-api-secret=unused-test-value",
            "Parameters:oauth-github-clientid=unused-test-value",
            "Parameters:oauth-github-clientsecret=unused-test-value",
            "Parameters:oauth-linkedin-clientid=unused-test-value",
            "Parameters:oauth-linkedin-clientsecret=unused-test-value",
            "Cloudinary:CloudName=unused-test-cloud",
            "Cloudinary:ApiKey=unused-test-value",
            "Cloudinary:ApiSecret=unused-test-value",
            "SocialConnections:GitHub:ClientId=unused-test-value",
            "SocialConnections:GitHub:ClientSecret=unused-test-value",
            "SocialConnections:LinkedIn:ClientId=unused-test-value",
            "SocialConnections:LinkedIn:ClientSecret=unused-test-value");
        var backendEnvironment = await GetEnvironmentAsync(builder, "backend");
        var webEnvironment = await GetEnvironmentAsync(builder, "web");
        foreach (var (environment, key) in new[]
        {
            (backendEnvironment, "Cloudinary__CloudName"),
            (backendEnvironment, "Cloudinary__ApiKey"),
            (backendEnvironment, "Cloudinary__ApiSecret"),
            (webEnvironment, "SocialConnections__GitHub__ClientId"),
            (webEnvironment, "SocialConnections__GitHub__ClientSecret"),
            (webEnvironment, "SocialConnections__LinkedIn__ClientId"),
            (webEnvironment, "SocialConnections__LinkedIn__ClientSecret")
        })
        {
            if (enabled)
            {
                await Assert.That(environment[key] is ParameterResource).IsTrue();
            }
            else
            {
                await Assert.That(environment[key]).IsEqualTo(string.Empty);
            }
        }
    }

    /// <summary>The deterministic sample is explicit and independent of Foundry.</summary>
    [Test]
    public async Task Compose_DevelopmentSample_EnablesPlannerWithoutFoundryOrWait()
    {
        await using var builder = await CreateBuilderAsync("Planner:EnableDevelopmentSample=true");
        await Assert.That(builder.Resources.Any(resource => resource.Name == "planner-hosted")).IsTrue();
        await Assert.That(builder.Resources.Any(resource => resource.Name == "bethuya-foundry")).IsFalse();
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment["PlannerInvoker__Enabled"]).IsEqualTo("true");
        await Assert.That(environment["PlannerInvoker__DevelopmentSample"]).IsEqualTo("true");
        await Assert.That(environment["PlannerInvoker__BaseUrl"]).IsEqualTo("https+http://planner-hosted");
        var plannerEnvironment = await GetEnvironmentAsync(builder, "planner-hosted");
        await Assert.That(plannerEnvironment["Planner__EnableDevelopmentSample"]).IsEqualTo("true");
        await Assert.That(builder.Resources.Single(resource => resource.Name == "backend")
            .Annotations.OfType<WaitAnnotation>().Any(wait => wait.Resource.Name == "planner-hosted")).IsFalse();
    }

    /// <summary>Existing local providers propagate only explicit configuration, without credentials.</summary>
    [Test]
    public async Task Compose_ExplicitLocalProvider_PropagatesEndpointModelAndEnablement()
    {
        await using var builder = await CreateBuilderAsync(
            "AI:Providers:FoundryLocal:Enabled=true",
            "AI:Providers:FoundryLocal:Endpoint=http://localhost:9123",
            "AI:Providers:FoundryLocal:ModelId=local-model",
            "AI:Providers:Ollama:Enabled=false",
            "AI:Providers:Ollama:Endpoint=http://localhost:11434");
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment["AI__Providers__FoundryLocal__Enabled"]).IsEqualTo("true");
        await Assert.That(environment["AI__Providers__FoundryLocal__Endpoint"]).IsEqualTo("http://localhost:9123");
        await Assert.That(environment["AI__Providers__FoundryLocal__ModelId"]).IsEqualTo("local-model");
        await Assert.That(environment["AI__Providers__Ollama__Enabled"]).IsEqualTo("false");
        await Assert.That(environment["PlannerInvoker__Enabled"]).IsEqualTo("false");
    }

    /// <summary>A separately configured Responses endpoint requires explicit enablement.</summary>
    [Test]
    public async Task Compose_ExternalPlannerEndpoint_RequiresExplicitEnablement()
    {
        await using var builder = await CreateBuilderAsync(
            "PlannerInvoker:Enabled=true", "PlannerInvoker:BaseUrl=https://planner.example.test");
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment["PlannerInvoker__Enabled"]).IsEqualTo("true");
        await Assert.That(environment["PlannerInvoker__BaseUrl"]).IsEqualTo("https://planner.example.test");
        await Assert.That(builder.Resources.Any(resource => resource.Name == "planner-hosted")).IsFalse();
    }

    /// <summary>An explicitly configured external endpoint takes precedence over the bundled planner.</summary>
    [Test]
    public async Task Compose_ExternalPlannerAndFoundry_UsesExplicitEndpoint()
    {
        await using var builder = await CreateBuilderAsync(
            "ExternalServices:Foundry:Enabled=true",
            "PlannerInvoker:Enabled=true",
            "PlannerInvoker:BaseUrl=https://planner.example.test");
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment["PlannerInvoker__BaseUrl"]).IsEqualTo("https://planner.example.test");
        await Assert.That(environment["PlannerInvoker__DevelopmentSample"]).IsEqualTo("false");
    }

    /// <summary>Residual cloud credentials and provider enablement cannot bypass integration switches.</summary>
    [Test]
    public async Task Compose_ResidualCloudConfiguration_DoesNotEnableProvidersOrPlanner()
    {
        await using var builder = await CreateBuilderAsync(
            "AI:Providers:Foundry:Enabled=true",
            "AI:Providers:AzureOpenAI:Enabled=true",
            "AI:Providers:AzureOpenAI:ApiKey=unused-test-value",
            "AI:Providers:OpenAI:Enabled=true",
            "AI:Providers:OpenAI:ApiKey=unused-test-value",
            "CopilotSdk:Enabled=true",
            "PlannerInvoker:BaseUrl=https://unused.example.test");
        var environment = await GetEnvironmentAsync(builder, "backend");
        foreach (var name in new[] { "Foundry", "AzureOpenAI", "OpenAI" })
        {
            await Assert.That(environment[$"AI__Providers__{name}__Enabled"]).IsEqualTo("false");
            await Assert.That(environment.ContainsKey($"AI__Providers__{name}__ApiKey")).IsFalse();
        }

        await Assert.That(environment["CopilotSdk__Enabled"]).IsEqualTo("false");
        await Assert.That(environment["PlannerInvoker__Enabled"]).IsEqualTo("false");
        await Assert.That(environment.ContainsKey("PlannerInvoker__BaseUrl")).IsFalse();
    }

    /// <summary>Enabled cloud providers receive configured values with credentials kept as secret parameters.</summary>
    [Test]
    [Arguments("AzureOpenAI")]
    [Arguments("OpenAI")]
    public async Task Compose_ConfiguredCloudProvider_PropagatesOptionalSettingsAsSecretReferences(string name)
    {
        await using var builder = await CreateBuilderAsync(
            $"ExternalServices:{name}:Enabled=true",
            $"AI:Providers:{name}:Endpoint=https://provider.example.test",
            $"AI:Providers:{name}:ModelId=configured-model",
            $"AI:Providers:{name}:ApiKey=unused-test-value");
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment[$"AI__Providers__{name}__Endpoint"]).IsEqualTo("https://provider.example.test");
        await Assert.That(environment[$"AI__Providers__{name}__ModelId"]).IsEqualTo("configured-model");
        await Assert.That(environment[$"AI__Providers__{name}__ApiKey"] is ParameterResource).IsTrue();
    }

    /// <summary>Provider locality cannot be misclassified by incoming configuration.</summary>
    [Test]
    public async Task Compose_ConflictingLocality_EnforcesKnownProviderClassification()
    {
        await using var builder = await CreateBuilderAsync(
            "AI:Providers:FoundryLocal:IsLocal=false",
            "AI:Providers:Ollama:IsLocal=false",
            "AI:Providers:Foundry:IsLocal=true",
            "AI:Providers:AzureOpenAI:IsLocal=true",
            "AI:Providers:OpenAI:IsLocal=true");
        var environment = await GetEnvironmentAsync(builder, "backend");
        foreach (var name in new[] { "FoundryLocal", "Ollama" })
        {
            await Assert.That(environment[$"AI__Providers__{name}__IsLocal"]).IsEqualTo("true");
        }

        foreach (var name in new[] { "Foundry", "AzureOpenAI", "OpenAI" })
        {
            await Assert.That(environment[$"AI__Providers__{name}__IsLocal"]).IsEqualTo("false");
        }
    }

    /// <summary>Explicit routing choices reach the backend without enabling providers implicitly.</summary>
    [Test]
    public async Task Compose_ExplicitRoutingSelections_PropagatesAllSelections()
    {
        await using var builder = await CreateBuilderAsync(
            "AI:SensitiveProvider=FoundryLocal",
            "AI:NonSensitiveProvider=Ollama",
            "AI:PublicProvider=OpenAI",
            "AI:FallbackProvider=FoundryLocal");
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment["AI__SensitiveProvider"]).IsEqualTo("FoundryLocal");
        await Assert.That(environment["AI__NonSensitiveProvider"]).IsEqualTo("Ollama");
        await Assert.That(environment["AI__PublicProvider"]).IsEqualTo("OpenAI");
        await Assert.That(environment["AI__FallbackProvider"]).IsEqualTo("FoundryLocal");
        await Assert.That(environment["AI__Providers__OpenAI__Enabled"]).IsEqualTo("false");
    }

    /// <summary>Copilot configuration is forwarded only when opted in, with its token kept secret.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Compose_ConfiguredCopilot_PropagatesTokenAndModelOnlyWhenEnabled(bool enabled)
    {
        await using var builder = await CreateBuilderAsync(
            $"ExternalServices:CopilotSdk:Enabled={enabled}",
            "CopilotSdk:GitHubToken=unused-test-value",
            "CopilotSdk:Model=configured-copilot-model");
        var environment = await GetEnvironmentAsync(builder, "backend");
        await Assert.That(environment.ContainsKey("CopilotSdk__GitHubToken")).IsEqualTo(enabled);
        await Assert.That(environment.ContainsKey("CopilotSdk__Model")).IsEqualTo(enabled);
        if (enabled)
        {
            await Assert.That(environment["CopilotSdk__GitHubToken"] is ParameterResource).IsTrue();
            await Assert.That(environment["CopilotSdk__Model"]).IsEqualTo("configured-copilot-model");
        }
        else
        {
            await Assert.That(builder.Resources.Any(resource => resource.Name == "copilot-sdk-github-token")).IsFalse();
        }
    }

    /// <summary>Invalid and contradictory selections fail before resources are provisioned.</summary>
    [Test]
    [Arguments("ExternalServices:Foundry:Enabled=invalid", "")]
    [Arguments("ExternalServices:Cloudinary:Enabled=invalid", "")]
    [Arguments("ExternalServices:GitHubOAuth:Enabled=invalid", "")]
    [Arguments("ExternalServices:LinkedInOAuth:Enabled=invalid", "")]
    [Arguments("ExternalServices:AzureOpenAI:Enabled=invalid", "")]
    [Arguments("ExternalServices:OpenAI:Enabled=invalid", "")]
    [Arguments("ExternalServices:CopilotSdk:Enabled=invalid", "")]
    [Arguments("Planner:EnableDevelopmentSample=invalid", "")]
    [Arguments("PlannerInvoker:Enabled=invalid", "")]
    [Arguments("PlannerInvoker:Enabled=true", "")]
    [Arguments("AI:Providers:FoundryLocal:Enabled=invalid", "")]
    [Arguments("AI:Providers:Ollama:Enabled=invalid", "")]
    [Arguments("Planner:EnableDevelopmentSample=true", "ExternalServices:Foundry:Enabled=true")]
    [Arguments("Planner:EnableDevelopmentSample=true", "PlannerInvoker:BaseUrl=https://planner.example.test")]
    [Arguments("Planner:EnableDevelopmentSample=true", "Publishing:Publisher=manifest")]
    public async Task Compose_InvalidConfiguration_ReportsActionableError(string first, string second)
    {
        await Assert.That(async () =>
        {
            await using var builder = await CreateBuilderAsync(first, second);
        }).Throws<InvalidOperationException>();
    }

    /// <summary>Azure publish retains its compute environment, resources, secrets and AI policy.</summary>
    [Test]
    public async Task Compose_PublishGraph_PreservesCloudResourcesAndSecretNames()
    {
        await using var builder = await CreateBuilderAsync("Publishing:Publisher=manifest");
        var names = builder.Resources.Select(resource => resource.Name).ToArray();
        foreach (var name in new[] { "bethuya-env", "vault", "bethuya-foundry", "bethuyaProject", "plannerChat",
            "planner-hosted", "cloudinary-cloud-name", "cloudinary-api-key", "cloudinary-api-secret",
            "oauth-github-clientid", "oauth-github-clientsecret", "oauth-linkedin-clientid", "oauth-linkedin-clientsecret" })
        {
            await Assert.That(names.Contains(name)).IsTrue();
        }

        await Assert.That(names.Contains("keycloak")).IsFalse();
        await Assert.That(builder.Resources.OfType<AzureKeyVaultSecretResource>()
            .Select(secret => secret.SecretName).ToArray()).IsEquivalentTo(
            ["Cloudinary--CloudName", "Cloudinary--ApiKey", "Cloudinary--ApiSecret",
                "SocialConnections--GitHub--ClientId", "SocialConnections--GitHub--ClientSecret",
                "SocialConnections--LinkedIn--ClientId", "SocialConnections--LinkedIn--ClientSecret"]);
        var environment = await GetEnvironmentAsync(builder, "backend");
        foreach (var name in new[] { "Foundry", "AzureOpenAI", "OpenAI" })
        {
            await Assert.That(environment[$"AI__Providers__{name}__Enabled"]).IsEqualTo("true");
        }

        await Assert.That(environment["CopilotSdk__Enabled"]).IsEqualTo("true");
    }

    private static Task<IDistributedApplicationTestingBuilder> CreateBuilderAsync(params string[] overrides)
    {
        // Command-line defaults override residual user secrets without mutating shared process state.
        string[] defaults =
        [
            .. Integrations.Select(name => $"ExternalServices:{name}:Enabled=false"),
            "Planner:EnableDevelopmentSample=false", "PlannerInvoker:Enabled=false", "PlannerInvoker:BaseUrl=",
            "AI:Providers:FoundryLocal:Enabled=false", "AI:Providers:Ollama:Enabled=false"
        ];
        return DistributedApplicationTestingBuilder.CreateAsync<Projects.AppHost>(
            [.. defaults, .. overrides.Where(value => value.Length > 0)]);
    }

    private static async Task<Dictionary<string, object>> GetEnvironmentAsync(
        IDistributedApplicationTestingBuilder builder, string resourceName)
    {
        var resource = builder.Resources.Single(resource => resource.Name == resourceName);
        var environment = new Dictionary<string, object>();
        var context = new EnvironmentCallbackContext(builder.ExecutionContext, resource, environment);
        foreach (var callback in resource.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(context);
        }

        return environment;
    }
}

using Aspire.Hosting.ApplicationModel;
using AppHost.Infrastructure;

namespace AppHost.Extensions;

public sealed record AiProviderSettings(
    IResourceBuilder<ParameterResource> FoundryLocalEndpoint,
    IResourceBuilder<ParameterResource> OllamaEndpoint,
    IResourceBuilder<ParameterResource> AzureOpenAiEndpoint,
    IResourceBuilder<ParameterResource> AzureOpenAiKey,
    IResourceBuilder<ParameterResource> AzureOpenAiModel,
    IResourceBuilder<ParameterResource> OpenAiKey,
    IResourceBuilder<ParameterResource> OpenAiModel);

public static class AiProviderExtensions
{
    /// <summary>Propagates explicit provider configuration without requiring optional credentials.</summary>
    public static IResourceBuilder<T> ConfigureOptionalAiProviders<T>(
        this IResourceBuilder<T> project, IDistributedApplicationBuilder builder,
        bool foundryEnabled, bool azureOpenAiEnabled, bool openAiEnabled, bool copilotSdkEnabled)
        where T : IResourceWithEnvironment
    {
        foreach (var (name, enabled) in new[]
        {
            ("Foundry", foundryEnabled), ("AzureOpenAI", azureOpenAiEnabled), ("OpenAI", openAiEnabled)
        })
        {
            // ExternalServices is authoritative even if old provider secrets contain Enabled=true.
            project.WithEnvironment($"AI__Providers__{name}__Enabled", enabled ? "true" : "false")
                .WithEnvironment($"AI__Providers__{name}__IsLocal", "false");
            if (enabled)
            {
                CopyProviderConfiguration(project, builder, name);
            }
        }

        foreach (var name in new[] { "FoundryLocal", "Ollama" })
        {
            var enabled = builder.ResolveBoolean($"AI:Providers:{name}:Enabled");
            project.WithEnvironment($"AI__Providers__{name}__Enabled", enabled ? "true" : "false")
                .WithEnvironment($"AI__Providers__{name}__IsLocal", "true");
            CopyProviderConfiguration(project, builder, name);
        }

        foreach (var selection in new[] { "SensitiveProvider", "NonSensitiveProvider", "PublicProvider", "FallbackProvider" })
        {
            var value = builder.Configuration[$"AI:{selection}"];
            if (!string.IsNullOrWhiteSpace(value))
            {
                project.WithEnvironment($"AI__{selection}", value);
            }
        }

        project.WithEnvironment("CopilotSdk__Enabled", copilotSdkEnabled ? "true" : "false");
        if (copilotSdkEnabled)
        {
            var token = builder.Configuration["CopilotSdk:GitHubToken"];
            if (!string.IsNullOrWhiteSpace(token))
            {
                var parameter = builder.AddParameter("copilot-sdk-github-token", () => token, secret: true);
                project.WithEnvironment("CopilotSdk__GitHubToken", parameter);
            }

            var model = builder.Configuration["CopilotSdk:Model"];
            if (!string.IsNullOrWhiteSpace(model))
            {
                project.WithEnvironment("CopilotSdk__Model", model);
            }
        }

        return project;
    }

    private static void CopyProviderConfiguration<T>(
        IResourceBuilder<T> project, IDistributedApplicationBuilder builder, string name)
        where T : IResourceWithEnvironment
    {
        foreach (var setting in new[] { "Endpoint", "ModelId", "ApiKey" })
        {
            var value = builder.Configuration[$"AI:Providers:{name}:{setting}"];
            if (!string.IsNullOrWhiteSpace(value))
            {
                if (setting == "ApiKey")
                {
                    var parameter = builder.AddParameter(
                        $"ai-{name.ToLowerInvariant()}-api-key", () => value, secret: true);
                    project.WithEnvironment($"AI__Providers__{name}__{setting}", parameter);
                }
                else
                {
                    project.WithEnvironment($"AI__Providers__{name}__{setting}", value);
                }
            }
        }
    }

    public static IResourceBuilder<T> ConfigureAiProviders<T>(
        this IResourceBuilder<T> project,
        AiProviderSettings settings)
        where T : ProjectResource
    {
        project
            .WithEnvironment(
                "AI__Providers__FoundryLocal__Endpoint",
                settings.FoundryLocalEndpoint)

            .WithEnvironment(
                "AI__Providers__Ollama__Endpoint",
                settings.OllamaEndpoint)

            .WithEnvironment(
                "AI__Providers__AzureOpenAI__Endpoint",
                settings.AzureOpenAiEndpoint)

            .WithEnvironment(
                "AI__Providers__AzureOpenAI__ApiKey",
                settings.AzureOpenAiKey)

            .WithEnvironment(
                "AI__Providers__AzureOpenAI__ModelId",
                settings.AzureOpenAiModel)

            .WithEnvironment(
                "AI__Providers__OpenAI__ApiKey",
                settings.OpenAiKey)

            .WithEnvironment(
                "AI__Providers__OpenAI__ModelId",
                settings.OpenAiModel);

        return project;
    }
}

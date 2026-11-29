namespace AppHost.Infrastructure;

public static class FeatureFlags
{
    /// <summary>Resolves an individual cloud integration: opt-in locally, enabled when publishing.</summary>
    public static bool EnableExternalService(this IDistributedApplicationBuilder builder, string name)
    {
        var enabled = builder.ResolveBoolean($"ExternalServices:{name}:Enabled");
        return builder.ExecutionContext.IsPublishMode || enabled;
    }

    /// <summary>Reads an explicit switch and rejects misspelled boolean values.</summary>
    public static bool ResolveBoolean(this IDistributedApplicationBuilder builder, string key)
    {
        var value = builder.Configuration[key];
        if (value is null)
        {
            return false;
        }

        if (bool.TryParse(value, out var enabled))
        {
            return enabled;
        }

        throw new InvalidOperationException($"Configuration '{key}' must be 'true' or 'false'.");
    }

    /// <summary>Prevents deterministic development output from being selected as cloud inference.</summary>
    public static bool EnablePlannerDevelopmentSample(
        this IDistributedApplicationBuilder builder, bool foundryEnabled)
    {
        var enabled = builder.ResolveBoolean("Planner:EnableDevelopmentSample");
        if (enabled && (foundryEnabled || builder.ExecutionContext.IsPublishMode
            || !string.IsNullOrWhiteSpace(builder.Configuration["PlannerInvoker:BaseUrl"])))
        {
            throw new InvalidOperationException(
                "Planner:EnableDevelopmentSample is local-only and cannot be combined with Foundry or PlannerInvoker:BaseUrl.");
        }

        return enabled;
    }

    public static bool EnableAgents(
        this IDistributedApplicationBuilder builder)
    {
        // Agents enabled ONLY in local/dev for now
        return builder.ExecutionContext.IsRunMode;
    }

    public static bool EnableCloudInfrastructure(
        this IDistributedApplicationBuilder builder)
    {
        return builder.ExecutionContext.IsPublishMode;
    }
}
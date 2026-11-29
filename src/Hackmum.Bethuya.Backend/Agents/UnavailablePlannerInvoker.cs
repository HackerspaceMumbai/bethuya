using Hackmum.Bethuya.AI.Routing;

namespace Hackmum.Bethuya.Backend.Agents;

/// <summary>Keeps planning-cycle services resolvable without an optional hosted planner.</summary>
public sealed class UnavailablePlannerInvoker : IAgentInvoker
{
    /// <inheritdoc />
    public Task<PlannerInvocationResult> InvokePlannerAsync(
        PlannerInvocationInput input,
        string conversationId,
        string workItemId,
        string? traceParent,
        string? correlationId,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        throw new AIProviderUnavailableException(
            "The hosted planner is disabled. Configure an enabled PlannerInvoker endpoint or opt in to Microsoft Foundry. For deterministic development samples only, enable Planner:EnableDevelopmentSample. Manual event operations remain available.");
    }
}

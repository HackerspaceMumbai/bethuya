namespace Hackmum.Bethuya.Backend.Agents;

/// <summary>
/// Planner invoker settings.
/// </summary>
public sealed class PlannerInvokerOptions
{
    public const string SectionName = "PlannerInvoker";
    /// <summary>Explicit opt-in to the hosted Responses endpoint.</summary>
    public bool Enabled { get; set; }
    /// <summary>Identifies the explicitly selected deterministic development sample.</summary>
    public bool DevelopmentSample { get; set; }
    public string BaseUrl { get; set; } = "https+http://planner-hosted";
    public string AgentName { get; set; } = "planner-hosted";
    public string AgentVersionTag { get; set; } = "v1";
    public string Model { get; set; } = "planner-chat";
}


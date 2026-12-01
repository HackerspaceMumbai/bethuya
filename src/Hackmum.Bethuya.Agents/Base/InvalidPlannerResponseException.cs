namespace Hackmum.Bethuya.Agents.Base;

/// <summary>The planner returned content that cannot be used as a valid schedule.</summary>
public sealed class InvalidPlannerResponseException(string message, Exception? innerException = null)
    : Exception(message, innerException);

namespace Hackmum.Bethuya.AI.Routing;

/// <summary>An optional AI integration is disabled, unconfigured, or temporarily unavailable.</summary>
public sealed class AIProviderUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

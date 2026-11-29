namespace Hackmum.Bethuya.AI.Configuration;

/// <summary>
/// Configuration for a single AI provider endpoint.
/// </summary>
public sealed class AIProviderOptions
{
    /// <summary>Explicitly enables this provider; retained credentials alone never enable it.</summary>
    public bool Enabled { get; set; }

    public required string Name { get; set; }
    public required string Endpoint { get; set; }
    public string? ApiKey { get; set; }
    public string? ModelId { get; set; }
    public bool IsLocal { get; set; }
}

using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Hackmum.Bethuya.Core.Models;

/// <summary>A session-local speaker value, not a shared identity entity.</summary>
public sealed partial record SessionSpeaker
{
    /// <summary>Gets the required display name.</summary>
    public required string Name { get; init; }
    /// <summary>Gets the optional GitHub username without an @ prefix.</summary>
    [JsonPropertyName("github")]
    public string? GitHubHandle { get; init; }
    /// <summary>Gets retained imported social metadata.</summary>
    public string? TwitterHandle { get; init; }
    /// <summary>Gets the retained imported avatar URL.</summary>
    public string? AvatarUrl { get; init; }
    /// <summary>Gets the optional role carried with this speaker's editable row.</summary>
    public string? Role { get; init; }

    /// <summary>Validates names, GitHub usernames and per-session handle uniqueness.</summary>
    public static void Validate(IEnumerable<SessionSpeaker> speakers)
    {
        ArgumentNullException.ThrowIfNull(speakers);
        var handles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var speaker in speakers)
        {
            if (speaker is null || GetNameError(speaker.Name) is { })
            {
                throw new ArgumentException("Each speaker needs a name of 1 to 200 characters.", nameof(speakers));
            }

            if (speaker.GitHubHandle is { } handle)
            {
                if (GetHandleError(handle) is { })
                {
                    throw new ArgumentException("GitHub handles must be 1 to 39 alphanumeric characters or single internal hyphens, without @.", nameof(speakers));
                }

                if (!handles.Add(handle))
                {
                    throw new ArgumentException("A GitHub handle may appear only once within a session.", nameof(speakers));
                }
            }
        }
    }

    /// <summary>Returns a useful validation error for an invalid speaker name.</summary>
    public static string? GetNameError(string? name)
        => string.IsNullOrWhiteSpace(name) ? "Enter this speaker's name."
            : name.Length > 200 ? "Use 200 characters or fewer for this speaker's name." : null;

    /// <summary>Returns a useful validation error for an invalid optional GitHub handle.</summary>
    public static string? GetHandleError(string? handle)
        => handle is not null && (handle.Length > 39 || !GitHubHandleRegex().IsMatch(handle))
            ? "Enter a GitHub username of 1 to 39 alphanumeric characters or single internal hyphens, without @ or a URL."
            : null;

    [GeneratedRegex(@"\A[a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*\z")]
    private static partial Regex GitHubHandleRegex();
}

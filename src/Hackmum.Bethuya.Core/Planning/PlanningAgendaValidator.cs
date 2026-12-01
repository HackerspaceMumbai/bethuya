using System.Globalization;
using System.Text.RegularExpressions;
using Hackmum.Bethuya.Core.Models;

namespace Hackmum.Bethuya.Core.Planning;

/// <summary>
/// Validates and reconciles planner hybrid outputs.
/// </summary>
public static partial class PlanningAgendaValidator
{
    private static readonly HashSet<string> AllowedFormats =
    [
        "talk",
        "panel",
        "workshop",
        "networking",
        "break",
        "other"
    ];

    public static IReadOnlyList<string> Validate(PlanningAgendaJson? agenda)
    {
        var errors = new List<string>();
        if (agenda is null)
        {
            errors.Add("agenda_json is required.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(agenda.AgendaVersion))
        {
            errors.Add("agenda_json.agendaVersion is required.");
        }

        if (agenda.Event is null)
        {
            errors.Add("agenda_json.event is required.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(agenda.Event.EventId))
        {
            errors.Add("agenda_json.event.eventId is required.");
        }

        if (string.IsNullOrWhiteSpace(agenda.Event.Title))
        {
            errors.Add("agenda_json.event.title is required.");
        }

        if (!DateOnly.TryParseExact(agenda.Event.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            errors.Add("agenda_json.event.date must be ISO yyyy-MM-dd.");
        }

        if (string.IsNullOrWhiteSpace(agenda.Event.Timezone))
        {
            errors.Add("agenda_json.event.timezone is required.");
        }

        if (agenda.Agenda is null)
        {
            errors.Add("agenda_json.agenda is required.");
            return errors;
        }

        if (agenda.Agenda.Blocks.Count == 0)
        {
            errors.Add("agenda_json.agenda.blocks must contain at least one block.");
            return errors;
        }

        var computedDuration = 0.0;
        var blockIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var block in agenda.Agenda.Blocks)
        {
            if (block is null)
            {
                errors.Add("agenda_json cannot contain a null block.");
                continue;
            }
            if (string.IsNullOrWhiteSpace(block.BlockId))
            {
                errors.Add("agenda_json blockId is required.");
            }
            else if (!blockIds.Add(block.BlockId))
            {
                errors.Add($"agenda_json contains duplicate blockId '{block.BlockId}'.");
            }

            try
            {
                if (block.Speakers is null || block.Speakers.Any(s => s is null))
                {
                    throw new ArgumentException("Each speaker needs a name.");
                }

                SessionSpeaker.Validate(block.Speakers.Select(s => new SessionSpeaker { Name = s.Name, GitHubHandle = s.GitHubHandle }));
            }
            catch (ArgumentException ex)
            {
                errors.Add($"agenda_json block '{block.BlockId}': {ex.Message}");
            }
            if (!TryParseTime(block.Start, out var start))
            {
                errors.Add($"agenda_json block '{block.BlockId}' has invalid start '{block.Start}'.");
            }

            if (!TryParseTime(block.End, out var end))
            {
                errors.Add($"agenda_json block '{block.BlockId}' has invalid end '{block.End}'.");
            }

            if (string.IsNullOrWhiteSpace(block.Title))
            {
                errors.Add($"agenda_json block '{block.BlockId}' title is required.");
            }

            if (string.IsNullOrWhiteSpace(block.Description))
            {
                errors.Add($"agenda_json block '{block.BlockId}' description is required.");
            }

            if (!AllowedFormats.Contains(block.Format))
            {
                errors.Add($"agenda_json block '{block.BlockId}' format '{block.Format}' is invalid.");
            }

            if (TryParseTime(block.Start, out start) && TryParseTime(block.End, out end))
            {
                var duration = (end - start).TotalMinutes;
                if (duration <= 0)
                {
                    errors.Add($"agenda_json block '{block.BlockId}' must have end after start.");
                }
                else
                {
                    computedDuration += duration;
                }
            }
        }

        if (Math.Abs(computedDuration - agenda.Agenda.TotalDurationMinutes) > 0.5)
        {
            errors.Add("agenda_json.agenda.totalDurationMinutes must equal sum of block durations.");
        }

        return errors;
    }

    public static PlanningAgendaJson ReconcileFromMarkdown(PlanningAgendaJson agenda, string markdownAgenda)
    {
        var lines = markdownAgenda.Split('\n', StringSplitOptions.TrimEntries);
        var timeline = new List<(string Start, string End, string Title)>();
        foreach (var line in lines)
        {
            var match = TimelineLineRegex().Match(line);
            if (!match.Success)
            {
                continue;
            }

            timeline.Add((match.Groups["start"].Value, match.Groups["end"].Value,
                EscapedTableCharacterRegex().Replace(match.Groups["title"].Value.Trim(), "$1")));
        }

        if (timeline.Count == 0)
        {
            return agenda;
        }

        for (var i = 0; i < agenda.Agenda.Blocks.Count && i < timeline.Count; i++)
        {
            agenda.Agenda.Blocks[i].Start = timeline[i].Start;
            agenda.Agenda.Blocks[i].End = timeline[i].End;
            agenda.Agenda.Blocks[i].Title = timeline[i].Title;
        }

        agenda.Agenda.TotalDurationMinutes = agenda.Agenda.Blocks
            .Where(b => TryParseTime(b.Start, out _) && TryParseTime(b.End, out _))
            .Sum(b => (TimeOnly.ParseExact(b.End, "HH:mm", CultureInfo.InvariantCulture)
                - TimeOnly.ParseExact(b.Start, "HH:mm", CultureInfo.InvariantCulture)).TotalMinutes);

        return agenda;
    }

    /// <summary>Replaces supported timeline table rows while retaining surrounding human-authored text.</summary>
    public static string ReplaceMarkdownTimeline(PlanningAgendaJson agenda, string markdown)
    {
        var lines = markdown.Split('\n');
        var firstRow = Array.FindIndex(lines, line => TimelineLineRegex().IsMatch(line.Trim()));
        if (firstRow < 0)
        {
            throw new InvalidOperationException("Timeline changes require a Markdown table with | HH:mm | HH:mm | Title | rows. Update the draft text before approving.");
        }
        if (lines.Any(line => TimelineLineRegex().Match(line.Trim()) is { Success: true } match
            && !string.IsNullOrWhiteSpace(match.Groups["extra"].Value)))
        {
            throw new InvalidOperationException("Timeline changes cannot replace a Markdown table with additional columns. Move speaker, room or resource details outside the timeline table before approving.");
        }

        var result = new List<string>();
        for (var index = 0; index < lines.Length; index++)
        {
            if (index == firstRow)
            {
                result.AddRange(agenda.Agenda.Blocks.Select(block => $"| {block.Start} | {block.End} | {EscapeTableTitle(block.Title)} |"));
            }
            if (!TimelineLineRegex().IsMatch(lines[index].Trim()))
            {
                result.Add(lines[index].TrimEnd('\r'));
            }
        }
        return string.Join("\n", result);
    }

    /// <summary>Rejects speaker edits when the human-readable draft still describes a previous lineup.</summary>
    public static void ValidateSpeakerEditsInMarkdown(IEnumerable<PlanningAgendaBlock> previousBlocks, PlanningAgendaJson edited, string markdown)
    {
        foreach (var previous in previousBlocks)
        {
            var current = edited.Agenda.Blocks.FirstOrDefault(block => block.BlockId == previous.BlockId);
            if (current is null)
            {
                continue;
            }
            var oldSpeakers = previous.Speakers;
            var newSpeakers = current.Speakers;
            if (oldSpeakers.Select(s => (s.Name, s.GitHubHandle)).SequenceEqual(newSpeakers.Select(s => (s.Name, s.GitHubHandle))))
            {
                continue;
            }
            var referencesLineup = oldSpeakers.Any(s => markdown.Contains(s.Name, StringComparison.OrdinalIgnoreCase));
            // Old names or handles contained in a current one (Alice -> Alice Smith) must not count as stale references.
            var markdownWithoutCurrent = RemoveCurrentSpeakerReferences(markdown, newSpeakers);
            if (oldSpeakers.Any(old => !newSpeakers.Any(s => string.Equals(s.Name, old.Name, StringComparison.OrdinalIgnoreCase))
                    && markdownWithoutCurrent.Contains(old.Name, StringComparison.OrdinalIgnoreCase))
                || oldSpeakers.Any(old => old.GitHubHandle is { } handle
                    && !newSpeakers.Any(s => string.Equals(s.GitHubHandle, handle, StringComparison.OrdinalIgnoreCase))
                    && markdownWithoutCurrent.Contains($"@{handle}", StringComparison.OrdinalIgnoreCase))
                || (referencesLineup && newSpeakers.Any(s => !markdown.Contains(s.Name, StringComparison.OrdinalIgnoreCase))))
            {
                throw new InvalidOperationException($"Markdown for session '{current.Title}' describes a different speaker lineup. Update the speaker names and handles in the draft text before approving.");
            }
        }
    }

    private static string RemoveCurrentSpeakerReferences(string markdown, IEnumerable<PlanningAgendaSpeaker> speakers)
    {
        var references = speakers
            .SelectMany(s => s.GitHubHandle is { } handle ? new[] { s.Name, $"@{handle}" } : [s.Name])
            .Where(reference => !string.IsNullOrWhiteSpace(reference))
            .OrderByDescending(reference => reference.Length);
        foreach (var reference in references)
        {
            markdown = markdown.Replace(reference, " ", StringComparison.OrdinalIgnoreCase);
        }
        return markdown;
    }

    public static IReadOnlyList<string> ValidateMarkdownConsistency(PlanningAgendaJson agenda, string markdownAgenda)
    {
        var errors = new List<string>();
        foreach (var block in agenda.Agenda.Blocks)
        {
            if (!markdownAgenda.Contains(block.Title, StringComparison.OrdinalIgnoreCase)
                && !markdownAgenda.Contains(EscapeTableTitle(block.Title), StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Markdown is missing block title '{block.Title}'.");
            }

            var hasRangeFormat = markdownAgenda.Contains($"{block.Start} - {block.End}", StringComparison.OrdinalIgnoreCase);
            var hasTableFormat = markdownAgenda.Contains($"| {block.Start} | {block.End} |", StringComparison.OrdinalIgnoreCase);
            if (!hasRangeFormat && !hasTableFormat)
            {
                errors.Add($"Markdown is missing block time '{block.Start} - {block.End}'.");
            }
        }

        return errors;
    }

    private static bool TryParseTime(string value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static string EscapeTableTitle(string title) =>
        title.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal);

    [GeneratedRegex(@"\\([\\|])")]
    private static partial Regex EscapedTableCharacterRegex();

    [GeneratedRegex(@"^\|\s*(?<start>\d{2}:\d{2})\s*\|\s*(?<end>\d{2}:\d{2})\s*\|\s*(?<title>(?:\\.|[^|\\])+?)\s*(?:\|(?<extra>.*))?$", RegexOptions.Compiled)]
    private static partial Regex TimelineLineRegex();
}


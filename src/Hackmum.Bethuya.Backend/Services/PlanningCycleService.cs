using System.Diagnostics;
using System.Text.Json;
using Hackmum.Bethuya.Backend.Agents;
using Hackmum.Bethuya.Backend.Contracts;
using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Core.Planning;
using Hackmum.Bethuya.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Hackmum.Bethuya.Backend.Services;

/// <summary>
/// Coordinates planning-cycle lifecycle, planner invocations, approvals, and publishing.
/// </summary>
public sealed class PlanningCycleService(BethuyaDbContext db, IAgentInvoker plannerInvoker)
{
    private const int MaxWorkItemIdLength = 100;

    public async Task<PlanningCycleResponse?> GetActiveCycleAsync(Guid eventId, CancellationToken ct = default)
    {
        var cycle = await db.PlanningCycles
            .Where(c => c.EventId == eventId)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (cycle is null)
        {
            return null;
        }

        PlannerDraft? draft = null;
        if (cycle.ActiveDraftId.HasValue)
        {
            draft = await db.PlannerDrafts.FirstOrDefaultAsync(d => d.Id == cycle.ActiveDraftId.Value, ct);
        }

        return ToCycleResponse(cycle, draft);
    }

    public async Task<PlanningCycleResponse> StartCycleAsync(Guid eventId, StartPlanningCycleRequest request, CancellationToken ct = default)
    {
        var evt = await db.Events.FirstOrDefaultAsync(e => e.Id == eventId, ct)
            ?? throw new KeyNotFoundException("Event not found.");

        var latestCycle = await db.PlanningCycles
            .Where(c => c.EventId == eventId)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (latestCycle is not null && latestCycle.Status != PlanningCycleStatus.Published)
        {
            if (request.ForceNewCycle)
            {
                throw new InvalidOperationException("Cannot create a new cycle while an active cycle is still open. Publish the current cycle first.");
            }

            PlannerDraft? currentDraft = null;
            if (latestCycle.ActiveDraftId.HasValue)
            {
                currentDraft = await db.PlannerDrafts.FirstOrDefaultAsync(d => d.Id == latestCycle.ActiveDraftId.Value, ct);
            }

            return ToCycleResponse(latestCycle, currentDraft);
        }

        var cycle = new PlanningCycle
        {
            EventId = evt.Id,
            ConversationId = $"pc_{Guid.CreateVersion7():N}",
            Status = PlanningCycleStatus.Drafting
        };

        db.PlanningCycles.Add(cycle);
        await db.SaveChangesAsync(ct);

        return ToCycleResponse(cycle, draft: null);
    }

    public async Task<PlanningCycleResponse> GenerateDraftAsync(Guid cycleId, GeneratePlannerDraftRequest request, CancellationToken ct = default)
    {
        ValidateWorkItemId(request.WorkItemId);

        var cycle = await db.PlanningCycles.FirstOrDefaultAsync(c => c.Id == cycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        if (cycle.Status == PlanningCycleStatus.Published)
        {
            throw new InvalidOperationException("This cycle is already published and locked. Start a new cycle to make changes.");
        }

        var evt = await db.Events.FirstOrDefaultAsync(e => e.Id == cycle.EventId, ct)
            ?? throw new KeyNotFoundException("Event not found for planning cycle.");

        var existingDraft = await db.PlannerDrafts
            .Where(d => d.PlanningCycleId == cycleId && d.WorkItemId == request.WorkItemId)
            .OrderByDescending(d => d.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (existingDraft is not null)
        {
            return ToCycleResponse(cycle, existingDraft);
        }

        var invocationInput = new PlannerInvocationInput(
            EventId: evt.Id,
            Title: evt.Title,
            Date: evt.StartDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            Timezone: "Asia/Kolkata",
            Location: evt.Location,
            Capacity: evt.Capacity,
            Constraints: request.Constraints,
            PriorEventsContext: request.PriorEventsContext,
            HumanEditedMarkdown: request.HumanEditedMarkdown);

        var inputHash = AiAuditMetadata.ComputeInputHash(invocationInput);
        var traceParent = AiAuditMetadata.NormalizeOptionalTraceMetadata(Activity.Current?.Id);
        var correlationId = AiAuditMetadata.NormalizeRequiredTraceMetadata(Activity.Current?.TraceId.ToString() ?? Guid.CreateVersion7().ToString("N"));
        var invocation = await plannerInvoker.InvokePlannerAsync(
            invocationInput,
            cycle.ConversationId,
            request.WorkItemId,
            traceParent,
            correlationId,
            ct);
        var serializedAgendaJson = JsonSerializer.Serialize(invocation.AgendaJson);

        var draft = new PlannerDraft
        {
            PlanningCycleId = cycle.Id,
            WorkItemId = request.WorkItemId,
            InputHash = inputHash,
            MarkdownAgenda = invocation.MarkdownAgenda,
            AgendaJson = serializedAgendaJson,
            ResponseId = AiAuditMetadata.NormalizeOptionalPersistedProviderMetadata(invocation.ResponseId),
            AgentName = AiAuditMetadata.NormalizeOptionalPersistedProviderMetadata(invocation.AgentName),
            AgentVersionTag = AiAuditMetadata.NormalizeOptionalPersistedProviderMetadata(invocation.AgentVersionTag),
            TraceParent = traceParent,
            CorrelationId = correlationId
        };

        var audit = new PlannerInvocationAudit
        {
            PlanningCycleId = cycle.Id,
            EventId = cycle.EventId,
            WorkItemId = request.WorkItemId,
            ConversationId = cycle.ConversationId,
            CycleState = cycle.Status,
            InputHash = inputHash,
            ResponseId = AiAuditMetadata.NormalizeRequiredPersistedProviderMetadata(invocation.ResponseId, "unavailable"),
            AgentName = AiAuditMetadata.NormalizeOptionalPersistedProviderMetadata(invocation.AgentName),
            AgentVersionTag = AiAuditMetadata.NormalizeRequiredPersistedProviderMetadata(invocation.AgentVersionTag, "unknown"),
            MarkdownAgenda = invocation.MarkdownAgenda,
            AgendaJson = serializedAgendaJson,
            TraceParent = AiAuditMetadata.BuildAuditTraceParent(traceParent, correlationId),
            CorrelationId = correlationId
        };

        db.PlannerDrafts.Add(draft);
        db.PlannerInvocationAudits.Add(audit);

        cycle.ActiveDraftId = draft.Id;
        cycle.Status = PlanningCycleStatus.Drafting;
        cycle.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        return ToCycleResponse(cycle, draft);
    }

    public async Task<PlanningCycleResponse> ApproveDraftAsync(Guid cycleId, ApprovePlannerDraftRequest request, CancellationToken ct = default)
    {
        var cycle = await db.PlanningCycles.FirstOrDefaultAsync(c => c.Id == cycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        if (cycle.Status == PlanningCycleStatus.Published)
        {
            throw new InvalidOperationException("This cycle is already published and locked. Start a new cycle to make changes.");
        }

        var draft = await db.PlannerDrafts.FirstOrDefaultAsync(d => d.Id == request.DraftId && d.PlanningCycleId == cycleId, ct)
            ?? throw new KeyNotFoundException("Planner draft not found.");

        var agendaJson = JsonSerializer.Deserialize<PlanningAgendaJson>(draft.AgendaJson)
            ?? throw new InvalidOperationException("Stored agenda_json is invalid and cannot be approved.");

        var previousBlocks = JsonSerializer.Deserialize<PlanningAgendaJson>(draft.AgendaJson)!.Agenda.Blocks;
        var editedMarkdown = request.EditedMarkdown;
        if (request.Blocks is not null)
        {
            agendaJson.Agenda.Blocks = request.Blocks;
            agendaJson.Agenda.TotalDurationMinutes = request.Blocks.Sum(block =>
                block is not null
                && TimeOnly.TryParseExact(block.Start, "HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var start)
                && TimeOnly.TryParseExact(block.End, "HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var end) ? (end - start).TotalMinutes : 0);
            var blockErrors = PlanningAgendaValidator.Validate(agendaJson);
            if (blockErrors.Count > 0)
            {
                throw new InvalidOperationException($"Edited timeline is invalid: {string.Join("; ", blockErrors)}");
            }
        }
        var timelineChanges = request.Blocks is not null &&
            !previousBlocks.Select(b => new { b.BlockId, b.Start, b.End, b.Title, b.Description, b.Format })
                .SequenceEqual(request.Blocks.Select(b => new { b.BlockId, b.Start, b.End, b.Title, b.Description, b.Format }));
        if (timelineChanges)
        {
            if (!string.Equals(editedMarkdown, draft.MarkdownAgenda, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The timeline and Markdown were both edited. Approve one set of edits before editing the other.");
            }
            editedMarkdown = PlanningAgendaValidator.ReplaceMarkdownTimeline(agendaJson, editedMarkdown);
        }
        var reconciled = PlanningAgendaValidator.ReconcileFromMarkdown(agendaJson, editedMarkdown);
        var speakerChanges = new List<string>();
        if (request.SessionSpeakers is not null)
        {
            foreach (var (blockId, speakers) in request.SessionSpeakers)
            {
                var block = reconciled.Agenda.Blocks.SingleOrDefault(b => b.BlockId == blockId)
                    ?? throw new InvalidOperationException($"Unknown agenda block '{blockId}'.");
                SessionSpeaker.Validate(speakers);
                var previousBlock = previousBlocks.FirstOrDefault(b => b.BlockId == blockId);
                static bool SameSpeaker(string? handle, string name, string? otherHandle, string otherName) =>
                    !string.IsNullOrEmpty(handle)
                        ? string.Equals(otherHandle, handle, StringComparison.OrdinalIgnoreCase)
                        : string.IsNullOrEmpty(otherHandle) && otherName == name;
                // Inherit a role only when the speaker identity matches exactly one row on each side.
                var editedSpeakerRows = speakers.Select(s =>
                {
                    var matches = previousBlock?.Speakers.Where(previous =>
                        SameSpeaker(s.GitHubHandle, s.Name, previous.GitHubHandle, previous.Name)).Take(2).ToList();
                    var editedMatches = speakers.Count(other => SameSpeaker(s.GitHubHandle, s.Name, other.GitHubHandle, other.Name));
                    return s.Role is null && matches is { Count: 1 } && editedMatches == 1 ? s with { Role = matches[0].Role } : s;
                }).ToList();
                var previousSpeakers = JsonSerializer.Serialize(previousBlock?.Speakers.Select(s => new { s.Name, s.GitHubHandle, s.TwitterHandle, s.AvatarUrl, s.Role }));
                var editedSpeakers = JsonSerializer.Serialize(editedSpeakerRows.Select(s => new { s.Name, s.GitHubHandle, s.TwitterHandle, s.AvatarUrl, s.Role }));
                if (!string.Equals(previousSpeakers, editedSpeakers, StringComparison.Ordinal))
                {
                    speakerChanges.Add($"Block '{blockId}' speakers: {previousSpeakers} -> {editedSpeakers}");
                }
                block.Speakers = editedSpeakerRows.Select(s => new PlanningAgendaSpeaker
                {
                    Name = s.Name,
                    GitHubHandle = s.GitHubHandle,
                    TwitterHandle = s.TwitterHandle,
                    AvatarUrl = s.AvatarUrl,
                    Role = s.Role
                }).ToList();
            }
        }
        var validationErrors = PlanningAgendaValidator.Validate(reconciled);
        if (validationErrors.Count > 0)
        {
            throw new InvalidOperationException($"Edited markdown could not be reconciled to valid agenda_json: {string.Join("; ", validationErrors)}");
        }

        PlanningAgendaValidator.ValidateSpeakerEditsInMarkdown(previousBlocks, reconciled, editedMarkdown);
        var consistencyErrors = PlanningAgendaValidator.ValidateMarkdownConsistency(reconciled, editedMarkdown);
        if (consistencyErrors.Count > 0)
        {
            throw new InvalidOperationException($"Edited markdown is inconsistent with agenda_json: {string.Join("; ", consistencyErrors)}");
        }

        var previousMarkdown = draft.MarkdownAgenda;
        draft.MarkdownAgenda = editedMarkdown;
        draft.AgendaJson = JsonSerializer.Serialize(reconciled);
        draft.HumanEditedMarkdown = editedMarkdown;
        if (request.Blocks is not null
            && !string.Equals(JsonSerializer.Serialize(previousBlocks), JsonSerializer.Serialize(reconciled.Agenda.Blocks), StringComparison.Ordinal))
        {
            speakerChanges.Add($"Timeline blocks: {JsonSerializer.Serialize(previousBlocks)} -> {JsonSerializer.Serialize(reconciled.Agenda.Blocks)}");
        }
        var currentDiff = string.Join(Environment.NewLine,
            new[] { $"Approved by {request.ApprovedBy}", BuildLineDiffSummary(previousMarkdown, editedMarkdown) }.Concat(speakerChanges));
        var previousDiff = draft.HumanDiff;
        if (!string.IsNullOrEmpty(previousDiff)
            && !previousDiff.StartsWith("Approved by ", StringComparison.Ordinal)
            && !string.IsNullOrWhiteSpace(draft.ApprovalDecision))
        {
            previousDiff = string.Join(Environment.NewLine, draft.ApprovalDecision, previousDiff);
        }
        if (string.IsNullOrEmpty(previousDiff))
        {
            draft.HumanDiff = currentDiff;
        }
        else if (!string.Equals(previousMarkdown, editedMarkdown, StringComparison.Ordinal)
            || speakerChanges.Count > 0
            || !string.Equals(draft.ApprovalDecision, $"Approved by {request.ApprovedBy}", StringComparison.Ordinal))
        {
            draft.HumanDiff = string.Join(Environment.NewLine, previousDiff, currentDiff);
        }
        else
        {
            draft.HumanDiff = previousDiff;
        }
        draft.IsApproved = true;
        draft.ApprovalDecision = $"Approved by {request.ApprovedBy}";
        draft.UpdatedAt = DateTimeOffset.UtcNow;

        cycle.ActiveDraftId = draft.Id;
        cycle.Status = PlanningCycleStatus.ReadyToPublish;
        cycle.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        return ToCycleResponse(cycle, draft);
    }

    public async Task<PublishedScheduleResponse> PublishAsync(Guid cycleId, PublishPlanningCycleRequest request, CancellationToken ct = default)
    {
        var cycle = await db.PlanningCycles.FirstOrDefaultAsync(c => c.Id == cycleId, ct)
            ?? throw new KeyNotFoundException("Planning cycle not found.");

        if (cycle.Status == PlanningCycleStatus.Published)
        {
            throw new InvalidOperationException("Planning cycle is already published.");
        }

        var draft = await db.PlannerDrafts.FirstOrDefaultAsync(d => d.Id == request.DraftId && d.PlanningCycleId == cycleId, ct)
            ?? throw new KeyNotFoundException("Planner draft not found.");

        if (!draft.IsApproved || cycle.Status != PlanningCycleStatus.ReadyToPublish)
        {
            throw new InvalidOperationException("Only approved drafts in ReadyToPublish cycles can be published.");
        }

        var snapshot = new PublishedScheduleSnapshot
        {
            EventId = cycle.EventId,
            PlanningCycleId = cycle.Id,
            PlannerDraftId = draft.Id,
            MarkdownAgenda = draft.MarkdownAgenda,
            AgendaJson = draft.AgendaJson,
            PublishedBy = request.PublishedBy,
            AgentVersionTag = draft.AgentVersionTag
        };

        db.PublishedScheduleSnapshots.Add(snapshot);

        cycle.Status = PlanningCycleStatus.Published;
        cycle.PublishedAt = DateTimeOffset.UtcNow;
        cycle.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        return new PublishedScheduleResponse(
            SnapshotId: snapshot.Id,
            EventId: snapshot.EventId,
            CycleId: snapshot.PlanningCycleId,
            DraftId: snapshot.PlannerDraftId,
            MarkdownAgenda: snapshot.MarkdownAgenda,
            AgendaJson: JsonSerializer.Deserialize<PlanningAgendaJson>(snapshot.AgendaJson)!,
            PublishedAt: snapshot.PublishedAt,
            PublishedBy: snapshot.PublishedBy);
    }

    private static void ValidateWorkItemId(string workItemId)
    {
        if (string.IsNullOrWhiteSpace(workItemId))
        {
            throw new InvalidOperationException("workItemId is required for idempotency.");
        }

        if (workItemId.Length > MaxWorkItemIdLength)
        {
            throw new InvalidOperationException($"workItemId must be {MaxWorkItemIdLength} characters or fewer.");
        }
    }

    private static PlanningCycleResponse ToCycleResponse(PlanningCycle cycle, PlannerDraft? draft) =>
        new(
            CycleId: cycle.Id,
            EventId: cycle.EventId,
            ConversationId: cycle.ConversationId,
            Status: cycle.Status,
            CreatedAt: cycle.CreatedAt,
            UpdatedAt: cycle.UpdatedAt,
            PublishedAt: cycle.PublishedAt,
            ActiveDraft: draft is null
                ? null
                : new PlannerDraftResponse(
                    DraftId: draft.Id,
                    WorkItemId: draft.WorkItemId,
                    MarkdownAgenda: draft.MarkdownAgenda,
                    AgendaJson: JsonSerializer.Deserialize<PlanningAgendaJson>(draft.AgendaJson)!,
                    IsApproved: draft.IsApproved,
                    HumanEditedMarkdown: draft.HumanEditedMarkdown,
                    HumanDiff: draft.HumanDiff,
                    CreatedAt: draft.CreatedAt,
                    AgentVersionTag: draft.AgentVersionTag));

    private static string BuildLineDiffSummary(string beforeMarkdown, string afterMarkdown)
    {
        var beforeLines = beforeMarkdown.Split('\n', StringSplitOptions.TrimEntries);
        var afterLines = afterMarkdown.Split('\n', StringSplitOptions.TrimEntries);

        var removed = beforeLines.Except(afterLines, StringComparer.Ordinal).Count();
        var added = afterLines.Except(beforeLines, StringComparer.Ordinal).Count();
        return $"Markdown changes: +{added} / -{removed} lines.";
    }
}

using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Core.Models;

namespace Hackmum.Bethuya.Backend.Contracts;

public sealed record StartPlanningCycleRequest(
    bool ForceNewCycle = false,
    string? RequestedBy = null);

public sealed record GeneratePlannerDraftRequest(
    string WorkItemId,
    string? Constraints = null,
    string? PriorEventsContext = null,
    string? HumanEditedMarkdown = null,
    string? RequestedBy = null);

/// <summary>
/// Approves a draft. Null <c>SessionSpeakers</c> leave lineups unchanged; supplied entries replace their block's complete lineup, including an empty list.
/// When <c>Blocks</c> is supplied, each block's <c>Speakers</c> is its complete lineup: an omitted list deserializes as empty and clears that lineup,
/// unless <c>SessionSpeakers</c> also has an entry for the block, which takes precedence.
/// A <c>SessionSpeakers</c> entry with a null <c>Role</c> keeps the existing role when its identity (GitHub handle, or name when no handle)
/// matches exactly one previous and one submitted speaker in that block; otherwise the role stays null.
/// To clear an existing role through <c>SessionSpeakers</c>, remove that speaker or change its identity; a null <c>Role</c> alone is not a clear signal.
/// Speakers supplied only through <c>Blocks</c> do not inherit roles; include each role to preserve it.
/// </summary>
public sealed record ApprovePlannerDraftRequest(
    Guid DraftId,
    string EditedMarkdown,
    string ApprovedBy,
    Dictionary<string, List<SessionSpeaker>>? SessionSpeakers = null,
    List<PlanningAgendaBlock>? Blocks = null);

public sealed record PublishPlanningCycleRequest(
    Guid DraftId,
    string PublishedBy);

public sealed record PlanningCycleResponse(
    Guid CycleId,
    Guid EventId,
    string ConversationId,
    PlanningCycleStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? PublishedAt,
    PlannerDraftResponse? ActiveDraft);

public sealed record PlannerDraftResponse(
    Guid DraftId,
    string WorkItemId,
    string MarkdownAgenda,
    PlanningAgendaJson AgendaJson,
    bool IsApproved,
    string? HumanEditedMarkdown,
    string? HumanDiff,
    DateTimeOffset CreatedAt,
    string? AgentVersionTag);

public sealed record PublishedScheduleResponse(
    Guid SnapshotId,
    Guid EventId,
    Guid CycleId,
    Guid DraftId,
    string MarkdownAgenda,
    PlanningAgendaJson AgendaJson,
    DateTimeOffset PublishedAt,
    string PublishedBy);


using System.Text.Json;
using System.Diagnostics;
using Hackmum.Bethuya.Backend.Agents;
using Hackmum.Bethuya.Backend.Contracts;
using Hackmum.Bethuya.Backend.Services;
using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Hackmum.Bethuya.Tests.Workflows;

public sealed class PlanningCycleWorkflowTests
{
    [Test]
    public async Task ApproveDraftAsync_ManualBlocks_PersistsTimelineAndSpeakers()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("manual"));
        var draft = cycle.ActiveDraft!;
        var blocks = draft.AgendaJson.Agenda.Blocks;
        blocks.RemoveAt(1);
        blocks.Reverse();
        blocks.Add(new() { BlockId = "manual", Title = "New panel", Description = "Panel", Format = "panel",
            Start = "12:00", End = "12:30", Speakers = [new() { Name = "One" }, new() { Name = "Two" }] });

        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(
            draft.DraftId, draft.MarkdownAgenda, "tester", Blocks: blocks));
        var published = await service.PublishAsync(cycle.CycleId, new PublishPlanningCycleRequest(draft.DraftId, "tester"));

        await Assert.That(published.AgendaJson.Agenda.Blocks[^1].Speakers.Count).IsEqualTo(2);
        await Assert.That(published.AgendaJson.Agenda.Blocks[0].BlockId).IsEqualTo(blocks[0].BlockId);
        await Assert.That(published.MarkdownAgenda).Contains("New panel");
        await Assert.That(published.MarkdownAgenda).DoesNotContain("Keynote");
        await Assert.That(cycle.ActiveDraft!.HumanDiff!).Contains("manual");
    }

    [Test]
    public async Task ApproveDraftAsync_ContradictorySpeakerMarkdown_RejectsApproval()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("contradiction"));
        var draft = cycle.ActiveDraft!;
        await Assert.That(async () => await service.ApproveDraftAsync(cycle.CycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda + "\nHost presents the opening.",
                "tester", new() { ["b1"] = [new() { Name = "Replacement" }] })))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ApproveDraftAsync_SpeakerNameExtendedInMarkdown_Approves()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("rename"));
        var draft = cycle.ActiveDraft!;
        cycle = await service.ApproveDraftAsync(cycle.CycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda + "\nHost Smith presents the opening.",
                "tester", new() { ["b1"] = [new() { Name = "Host Smith" }] }));
        await Assert.That(cycle.ActiveDraft!.AgendaJson.Agenda.Blocks[0].Speakers[0].Name).IsEqualTo("Host Smith");
    }

    [Test]
    public async Task ApproveDraftAsync_SpeakerNameShortenedButMarkdownStale_RejectsApproval()
    {
        var (service, cycleId, draft) = await StartDraftAsync("shorten");
        var markdown = draft.MarkdownAgenda + "\nHost Smith presents the opening.";
        await service.ApproveDraftAsync(cycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, markdown, "tester", new() { ["b1"] = [new() { Name = "Host Smith" }] }));

        await Assert.That(async () => await service.ApproveDraftAsync(cycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, markdown, "tester", new() { ["b1"] = [new() { Name = "Host" }] })))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ApproveDraftAsync_SpeakerRemovedFromOneOfTwoSessions_Approves()
    {
        var (service, cycleId, draft) = await StartDraftAsync("two-sessions");
        var markdown = draft.MarkdownAgenda + "\nSpeaker 1 gives the keynote. Facilitator runs the workshop.";
        await service.ApproveDraftAsync(cycleId, new ApprovePlannerDraftRequest(draft.DraftId, markdown, "tester",
            new() { ["b3"] = [new() { Name = "Facilitator" }, new() { Name = "Speaker 1" }] }));

        var cycle = await service.ApproveDraftAsync(cycleId, new ApprovePlannerDraftRequest(draft.DraftId, markdown, "tester",
            new() { ["b3"] = [new() { Name = "Facilitator" }] }));

        await Assert.That(cycle.ActiveDraft!.AgendaJson.Agenda.Blocks[2].Speakers.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ApproveDraftAsync_EndBeforeStart_RejectsApproval()
    {
        var (service, cycleId, draft) = await StartDraftAsync("reversed");
        var blocks = draft.AgendaJson.Agenda.Blocks;
        blocks[0].End = "09:00";

        await Assert.That(async () => await service.ApproveDraftAsync(cycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda, "tester", Blocks: blocks)))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ApproveDraftAsync_MarkdownRowRemovedWithoutBlocks_RejectsApproval()
    {
        var (service, cycleId, draft) = await StartDraftAsync("row-removed");
        var markdown = draft.MarkdownAgenda.Replace("| 10:00 | 11:00 | Keynote |\n", "", StringComparison.Ordinal);

        await Assert.That(async () => await service.ApproveDraftAsync(cycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, markdown, "tester")))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ApproveDraftAsync_BlocksWithOmittedSpeakers_ClearsLineup()
    {
        var (service, cycleId, draft) = await StartDraftAsync("omitted-speakers");
        var blocks = draft.AgendaJson.Agenda.Blocks;
        blocks[1].Speakers = [];

        var cycle = await service.ApproveDraftAsync(cycleId,
            new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda, "tester", Blocks: blocks));

        await Assert.That(cycle.ActiveDraft!.AgendaJson.Agenda.Blocks[1].Speakers).IsEmpty();
    }

    [Test]
    public async Task ApproveDraftAsync_DuplicateEditedIdentity_DoesNotInheritRole()
    {
        var (service, cycleId, draft) = await StartDraftAsync("ambiguous-role");

        var cycle = await service.ApproveDraftAsync(cycleId, new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda, "tester",
            new() { ["b1"] = [new() { Name = "Host" }, new() { Name = "Host" }] }));

        await Assert.That(cycle.ActiveDraft!.AgendaJson.Agenda.Blocks[0].Speakers.All(s => s.Role is null)).IsTrue();
    }

    private static async Task<(PlanningCycleService Service, Guid CycleId, PlannerDraftResponse Draft)> StartDraftAsync(string workItemId)
    {
        var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(workItemId));
        return (service, cycle.CycleId, cycle.ActiveDraft!);
    }

    [Test]
    public async Task ApproveDraftAsync_SameNamedSpeakers_PreservesRolesWithRows()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("roles"));
        var draft = cycle.ActiveDraft!;
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(
            draft.DraftId, draft.MarkdownAgenda, "tester", new()
            {
                ["b1"] = [new() { Name = "Same", GitHubHandle = "one", Role = "Host" },
                    new() { Name = "Corrected name", GitHubHandle = "two", Role = "Panelist" }]
            }));
        await Assert.That(cycle.ActiveDraft!.AgendaJson.Agenda.Blocks[0].Speakers[0].Role).IsEqualTo("Host");
        await Assert.That(cycle.ActiveDraft.AgendaJson.Agenda.Blocks[0].Speakers[1].Role).IsEqualTo("Panelist");
    }

    [Test]
    public async Task ApproveDraftAsync_LegacySpeakerPayload_PreservesRole()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("legacy-role"));
        var draft = cycle.ActiveDraft!;
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(
            draft.DraftId, draft.MarkdownAgenda, "tester", new() { ["b1"] = [new() { Name = "Host" }] }));

        await Assert.That(cycle.ActiveDraft!.AgendaJson.Agenda.Blocks[0].Speakers[0].Role).IsEqualTo("host");
    }

    [Test]
    public async Task ApproveDraftAsync_LegacyApproval_PreservesPreviousApprover()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("legacy-audit"));
        var draft = cycle.ActiveDraft!;
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda, "first"));
        var storedDraft = await db.PlannerDrafts.SingleAsync(d => d.Id == draft.DraftId);
        storedDraft.HumanDiff = "Markdown changes: +1 / -0 lines.";
        storedDraft.ApprovalDecision = "Approved by first";
        await db.SaveChangesAsync();

        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda, "second"));

        await Assert.That(cycle.ActiveDraft!.HumanDiff!).Contains("Approved by first");
        await Assert.That(cycle.ActiveDraft.HumanDiff!).Contains("Approved by second");
    }

    [Test]
    public async Task ApproveDraftAsync_DuplicateHandles_RejectsWithoutPersisting()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("duplicates"));
        var draft = cycle.ActiveDraft!;
        var blockId = draft.AgendaJson.Agenda.Blocks[0].BlockId;
        var request = new ApprovePlannerDraftRequest(draft.DraftId, draft.MarkdownAgenda, "tester",
            new() { [blockId] = [new() { Name = "One", GitHubHandle = "same" }, new() { Name = "Two", GitHubHandle = "Same" }] });
        await Assert.That(async () => { _ = await service.ApproveDraftAsync(cycle.CycleId, request); }).Throws<ArgumentException>();
        db.ChangeTracker.Clear();
        await Assert.That((await service.GetActiveCycleAsync(evt.Id))!.Status).IsEqualTo(PlanningCycleStatus.Drafting);
    }

    [Test]
    public async Task ApproveDraftAsync_CoSpeakers_PersistsAllThroughPublication()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest("co-speakers"));
        var draft = cycle.ActiveDraft!;
        var blockId = draft.AgendaJson.Agenda.Blocks[0].BlockId;
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(
            draft.DraftId, draft.MarkdownAgenda, "tester",
            new() { [blockId] = [new() { Name = "One", GitHubHandle = "one", TwitterHandle = "one-social", AvatarUrl = "https://example.test/one.png" }, new() { Name = "Two", GitHubHandle = "two" }] }));
        await Assert.That(cycle.ActiveDraft!.HumanDiff!).Contains("Host");
        await Assert.That(cycle.ActiveDraft.HumanDiff!).Contains("One");
        await Assert.That(cycle.ActiveDraft.HumanDiff!).Contains("two");
        await Assert.That(cycle.ActiveDraft.HumanDiff!).Contains("tester");
        var firstApprovalDiff = cycle.ActiveDraft.HumanDiff;
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(
            draft.DraftId, draft.MarkdownAgenda, "tester",
            new() { [blockId] = [new() { Name = "One", GitHubHandle = "one", TwitterHandle = "one-social", AvatarUrl = "https://example.test/one.png" }, new() { Name = "Two", GitHubHandle = "two" }] }));
        await Assert.That(cycle.ActiveDraft!.HumanDiff!).Contains(firstApprovalDiff!);
        var published = await service.PublishAsync(cycle.CycleId, new PublishPlanningCycleRequest(draft.DraftId, "tester"));
        string?[] expectedHandles = ["one", "two"];
        await Assert.That(published.AgendaJson.Agenda.Blocks[0].Speakers.Select(s => s.GitHubHandle)).IsEquivalentTo(expectedHandles);
        var firstSpeaker = published.AgendaJson.Agenda.Blocks[0].Speakers[0];
        await Assert.That(firstSpeaker.TwitterHandle).IsEqualTo("one-social");
        await Assert.That(firstSpeaker.AvatarUrl).IsEqualTo("https://example.test/one.png");
    }

    [Test]
    public async Task PlanningCycleCreation_PersistsConversationId()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());

        await Assert.That(cycle.ConversationId).IsNotNull();
        await Assert.That(cycle.ConversationId).StartsWith("pc_");
    }

    [Test]
    public async Task TwoCyclesForSameEvent_UseDifferentConversationIds()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var first = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        first = await service.GenerateDraftAsync(first.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-1"));
        _ = await service.ApproveDraftAsync(first.CycleId, new ApprovePlannerDraftRequest(first.ActiveDraft!.DraftId, first.ActiveDraft.MarkdownAgenda, "tester"));
        _ = await service.PublishAsync(first.CycleId, new PublishPlanningCycleRequest(first.ActiveDraft.DraftId, "tester"));

        var second = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest(ForceNewCycle: true));

        await Assert.That(first.ConversationId).IsNotEqualTo(second.ConversationId);
    }

    [Test]
    public async Task PlannerInvocation_ProducesHybridConsistentOutput()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-hybrid"));

        await Assert.That(cycle.ActiveDraft).IsNotNull();
        await Assert.That(string.IsNullOrWhiteSpace(cycle.ActiveDraft!.MarkdownAgenda)).IsFalse();
        await Assert.That(cycle.ActiveDraft.AgendaJson.Event.Title).IsEqualTo(evt.Title);
        await Assert.That(cycle.ActiveDraft.AgendaJson.Event.Date).IsEqualTo(evt.StartDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        await Assert.That(cycle.ActiveDraft.AgendaJson.Event.Timezone).IsEqualTo("Asia/Kolkata");
        await Assert.That(cycle.ActiveDraft.AgendaJson.Agenda.Blocks.Count).IsEqualTo(3);
        await Assert.That(cycle.ActiveDraft.AgendaJson.Agenda.Blocks[0].Title).IsEqualTo("Welcome");
        await Assert.That(cycle.ActiveDraft.MarkdownAgenda).Contains("| 09:30 | 10:00 |");
        await Assert.That(cycle.ActiveDraft.MarkdownAgenda).Contains("Welcome");
    }

    [Test]
    public async Task PublishingFinalSchedule_ClosesCycleAndBlocksFurtherPlannerInvocations()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-publish"));
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(cycle.ActiveDraft!.DraftId, cycle.ActiveDraft.MarkdownAgenda, "tester"));
        _ = await service.PublishAsync(cycle.CycleId, new PublishPlanningCycleRequest(cycle.ActiveDraft!.DraftId, "tester"));

        var refreshed = await service.GetActiveCycleAsync(evt.Id);
        await Assert.That(refreshed!.Status).IsEqualTo(PlanningCycleStatus.Published);

        Assert.Throws<InvalidOperationException>(() =>
            service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-after-publish"))
                .GetAwaiter()
                .GetResult());
    }

    [Test]
    public async Task PostPublishChange_CreatesNewCycleWithNewConversationId()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());
        cycle = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-before-new"));
        cycle = await service.ApproveDraftAsync(cycle.CycleId, new ApprovePlannerDraftRequest(cycle.ActiveDraft!.DraftId, cycle.ActiveDraft.MarkdownAgenda, "tester"));
        _ = await service.PublishAsync(cycle.CycleId, new PublishPlanningCycleRequest(cycle.ActiveDraft!.DraftId, "tester"));

        var newCycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest(ForceNewCycle: true));
        await Assert.That(newCycle.CycleId).IsNotEqualTo(cycle.CycleId);
        await Assert.That(newCycle.ConversationId).IsNotEqualTo(cycle.ConversationId);
    }

    [Test]
    public async Task GenerateDraftAsync_MissingTraceParent_PersistsBoundedAuditPlaceholder()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());

        var previousActivity = Activity.Current;
        Activity.Current = null;

        try
        {
            _ = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-missing-trace"));
        }
        finally
        {
            Activity.Current = previousActivity;
        }

        var audit = await db.PlannerInvocationAudits.SingleAsync(a => a.WorkItemId == "work-missing-trace");
        await Assert.That(audit.TraceParent).StartsWith("missing-traceparent:");
        await Assert.That(audit.TraceParent.Length).IsLessThanOrEqualTo(200);
        await Assert.That(audit.CorrelationId).IsNotNull();
        await Assert.That(audit.CorrelationId!.Length).IsLessThanOrEqualTo(200);
    }

    [Test]
    public async Task GenerateDraftAsync_LongTraceParent_TruncatesPersistedTraceMetadata()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(db, new FakeAgentInvoker());

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());

        using var activity = new Activity("planning-cycle-test");
        activity.SetIdFormat(ActivityIdFormat.Hierarchical);
        activity.SetParentId(new string('p', 240));
        activity.Start();

        _ = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-long-trace"));

        var draft = await db.PlannerDrafts.SingleAsync(d => d.WorkItemId == "work-long-trace");
        var audit = await db.PlannerInvocationAudits.SingleAsync(a => a.WorkItemId == "work-long-trace");

        await Assert.That(draft.TraceParent).IsNotNull();
        await Assert.That(draft.TraceParent!.Length).IsLessThanOrEqualTo(200);
        await Assert.That(audit.TraceParent.Length).IsLessThanOrEqualTo(200);
    }

    [Test]
    public async Task GenerateDraftAsync_LongInvokerMetadata_TruncatesPersistedProviderFields()
    {
        await using var db = CreateDbContext();
        var evt = await SeedEventAsync(db);
        var service = new PlanningCycleService(
            db,
            new FakeAgentInvoker(
                responseId: new string('r', 260),
                agentName: new string('n', 260),
                agentVersionTag: new string('v', 260)));

        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());

        _ = await service.GenerateDraftAsync(cycle.CycleId, new GeneratePlannerDraftRequest(WorkItemId: "work-long-provider-metadata"));

        var draft = await db.PlannerDrafts.SingleAsync(d => d.WorkItemId == "work-long-provider-metadata");
        var audit = await db.PlannerInvocationAudits.SingleAsync(a => a.WorkItemId == "work-long-provider-metadata");

        await Assert.That(draft.ResponseId).IsNotNull();
        await Assert.That(draft.ResponseId!.Length).IsLessThanOrEqualTo(200);
        await Assert.That(draft.AgentName).IsNotNull();
        await Assert.That(draft.AgentName!.Length).IsLessThanOrEqualTo(200);
        await Assert.That(draft.AgentVersionTag).IsNotNull();
        await Assert.That(draft.AgentVersionTag!.Length).IsLessThanOrEqualTo(200);
        await Assert.That(audit.ResponseId.Length).IsLessThanOrEqualTo(200);
        await Assert.That(audit.AgentName).IsNotNull();
        await Assert.That(audit.AgentName!.Length).IsLessThanOrEqualTo(200);
        await Assert.That(audit.AgentVersionTag.Length).IsLessThanOrEqualTo(200);
    }

    private static BethuyaDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<BethuyaDbContext>()
            .UseInMemoryDatabase($"planning-cycle-tests-{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new BethuyaDbContext(options);
    }

    private static async Task<Event> SeedEventAsync(BethuyaDbContext db)
    {
        var evt = new Event
        {
            Title = "Planner Workflow Test Event",
            Description = "Test fixture event",
            Type = EventType.Meetup,
            Capacity = 120,
            StartDate = new DateTimeOffset(2026, 6, 30, 9, 30, 0, TimeSpan.Zero),
            EndDate = new DateTimeOffset(2026, 6, 30, 13, 0, 0, TimeSpan.Zero),
            Location = "Mumbai",
            CreatedBy = "tester"
        };

        db.Events.Add(evt);
        await db.SaveChangesAsync();
        return evt;
    }

    private sealed class FakeAgentInvoker(
        string? responseId = null,
        string? agentName = null,
        string? agentVersionTag = null) : IAgentInvoker
    {
        public Task<PlannerInvocationResult> InvokePlannerAsync(
            PlannerInvocationInput input,
            string conversationId,
            string workItemId,
            string? traceParent,
            string? correlationId,
            CancellationToken ct = default)
        {
            var agenda = new PlanningAgendaJson
            {
                AgendaVersion = "1.0",
                Event = new PlanningAgendaEvent
                {
                    EventId = input.EventId.ToString(),
                    Title = input.Title,
                    Date = input.Date,
                    Timezone = input.Timezone,
                    Location = input.Location
                },
                Objectives = ["Objective 1"],
                Constraints = input.Constraints is null ? [] : [input.Constraints],
                Agenda = new PlanningAgendaBody
                {
                    TotalDurationMinutes = 180,
                    Blocks =
                    [
                        new()
                        {
                            BlockId = "b1",
                            Start = "09:30",
                            End = "10:00",
                            Title = "Welcome",
                            Description = "Kickoff",
                            Format = "other",
                            Speakers = [new() { Name = "Host", Role = "host" }],
                            Tags = ["opening"]
                        },
                        new()
                        {
                            BlockId = "b2",
                            Start = "10:00",
                            End = "11:00",
                            Title = "Keynote",
                            Description = "Theme keynote",
                            Format = "talk",
                            Speakers = [new() { Name = "Speaker 1", Role = "speaker" }],
                            Tags = ["keynote"]
                        },
                        new()
                        {
                            BlockId = "b3",
                            Start = "11:00",
                            End = "12:30",
                            Title = "Workshop",
                            Description = "Hands-on",
                            Format = "workshop",
                            Speakers = [new() { Name = "Facilitator", Role = "facilitator" }],
                            Tags = ["workshop"]
                        }
                    ]
                },
                Rationale = new PlanningAgendaRationale
                {
                    KeyTradeoffs = ["Depth vs breadth"],
                    InclusionNotes = ["No sensitive trait inference"]
                },
                Risks = new PlanningAgendaRisks
                {
                    Items = [new() { Risk = "Overrun", Mitigation = "Timeboxes" }]
                },
                NextActions = new PlanningAgendaNextActions
                {
                    Items = [new() { Owner = "human", Action = "Review draft" }]
                }
            };

            var markdown = """
                # Planner Workflow Test Event — 2026-06-30 (Asia/Kolkata)

                ## Timeline
                | Start | End | Title |
                | --- | --- | --- |
                | 09:30 | 10:00 | Welcome |
                | 10:00 | 11:00 | Keynote |
                | 11:00 | 12:30 | Workshop |
                """;

            return Task.FromResult(new PlannerInvocationResult(
                MarkdownAgenda: markdown,
                AgendaJson: agenda,
                ResponseId: responseId ?? $"resp-{workItemId}",
                AgentName: agentName ?? "planner-hosted",
                AgentVersionTag: agentVersionTag ?? "test-v1"));
        }
    }
}


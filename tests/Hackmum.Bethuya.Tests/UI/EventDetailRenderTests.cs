using Bethuya.Hybrid.Shared.Pages;
using Bethuya.Hybrid.Shared.Components;
using Hackmum.Bethuya.Core.Models;
using Bethuya.Hybrid.Shared.Services;
using BlazorBlueprint.Components;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hackmum.Bethuya.Tests.UI;

public sealed class EventDetailRenderTests
{
    [Test]
    public async Task DraftWithAiAsync_EditedSpeaker_PreservesLineupOnMatchingBlock()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        var cycle = new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "Drafting",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>()).Returns(cycle);
        planning.GenerateDraftAsync(cycle.CycleId, Arg.Any<GeneratePlannerDraftDto>(), Arg.Any<CancellationToken>()).Returns(cycle);
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));
        await cut.Find("[data-test=session-card] button").ClickAsync();
        var editor = cut.FindComponent<SessionSpeakerEditor>();
        await cut.InvokeAsync(() => editor.FindComponents<BbInputField<string>>()[0].Instance.ValueChanged.InvokeAsync("Human edited"));
        await cut.FindAll("[data-test=session-card] button").First(b => b.TextContent.Trim() == "Save").ClickAsync();

        await cut.Find("[data-test=ai-draft-btn] button").ClickAsync();

        await Assert.That(cut.Find("[data-test=session-card]").TextContent).Contains("Human edited");
    }

    [Test]
    public async Task ApproveScheduleAsync_AddedSession_SendsStableBlockAndAllSpeakers()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        var cycle = new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "Drafting",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>()).Returns(cycle);
        planning.ApproveDraftAsync(cycle.CycleId, Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>()).Returns(cycle);
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));
        await cut.Find("[data-test=add-session-btn] button").ClickAsync();
        await cut.InvokeAsync(() => cut.FindComponents<BbInput>()[0].Instance.ValueChanged.InvokeAsync("Manual panel"));
        await cut.FindAll("input[type=time]")[0].ChangeAsync("10:00:00");
        await cut.FindAll("input[type=time]")[1].ChangeAsync("10:30:00");
        var editor = cut.FindComponent<SessionSpeakerEditor>();
        await editor.Find("[data-test=add-session-speaker] button").ClickAsync();
        await cut.InvokeAsync(() => editor.FindComponents<BbInputField<string>>()[0].Instance.ValueChanged.InvokeAsync("First"));
        await editor.Find("[data-test=add-session-speaker] button").ClickAsync();
        await cut.InvokeAsync(() => editor.FindComponents<BbInputField<string>>()[2].Instance.ValueChanged.InvokeAsync("Second"));
        await cut.FindAll("button").First(b => b.TextContent.Trim() == "Add").ClickAsync();
        await cut.Find("[data-test=approve-btn] button").ClickAsync();

        await planning.Received(1).ApproveDraftAsync(cycle.CycleId,
            Arg.Is<ApprovePlannerDraftDto>(request => request.Blocks != null &&
                request.Blocks.Count == 2 && request.Blocks[1].BlockId.StartsWith("manual-") &&
                request.Blocks[1].Speakers.Count == 2 && request.Blocks[1].Title == "Manual panel" &&
                request.Blocks[1].Start == "10:00" && request.Blocks[1].End == "10:30"),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task ApproveScheduleAsync_EditsDuringRequest_ArePreserved()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        var cycle = new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "ReadyToPublish",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>()).Returns(cycle);
        var response = new TaskCompletionSource<PlanningCycleDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        planning.ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>())
            .Returns(_ => response.Task);
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));

        var approval = cut.Find("[data-test=approve-btn] button").ClickAsync();
        await Assert.That(cut.Find("[data-test=schedule-editor]").HasAttribute("inert")).IsTrue();
        await Assert.That(cut.Find("[data-test=publish-btn] button").HasAttribute("disabled")).IsTrue();
        await cut.Find("[data-test=session-card] button").ClickAsync();
        await cut.InvokeAsync(() => cut.FindComponents<BbInput>()[0].Instance.ValueChanged.InvokeAsync("Changed while approving"));
        response.SetResult(cycle);
        await approval;

        await Assert.That(cut.Find("[data-test=schedule-editor]").HasAttribute("inert")).IsFalse();
        await Assert.That(cut.Find("input[placeholder='Session title']").GetAttribute("value")).IsEqualTo("Changed while approving");
        await Assert.That(cut.Markup).Contains("not included");
    }

    [Test]
    public async Task ApproveScheduleAsync_ReconciledTitleAndNewSpeakerEdit_KeepBoth()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        var cycle = new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "ReadyToPublish",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>()).Returns(cycle);
        var response = new TaskCompletionSource<PlanningCycleDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        planning.ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>())
            .Returns(_ => response.Task);
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));
        const string editedMarkdown = "| 09:00 | 10:00 | Updated |";
        await cut.InvokeAsync(() => cut.FindComponents<BbTextarea>()[1].Instance.ValueChanged.InvokeAsync(editedMarkdown));
        var approval = cut.Find("[data-test=approve-btn] button").ClickAsync();
        await cut.Find("[data-test=session-card] button").ClickAsync();
        var editor = cut.FindComponent<SessionSpeakerEditor>();
        await cut.InvokeAsync(() => editor.FindComponents<BbInputField<string>>()[0].Instance.ValueChanged.InvokeAsync("New speaker"));
        var approvedDraft = CreateDraft(eventId) with
        {
            DraftId = draft.DraftId,
            MarkdownAgenda = editedMarkdown,
            HumanEditedMarkdown = editedMarkdown
        };
        approvedDraft.AgendaJson.Agenda.Blocks[0].Title = "Updated";
        response.SetResult(cycle with { ActiveDraft = approvedDraft });
        await approval;

        await Assert.That(cut.Find("input[placeholder='Session title']").GetAttribute("value")).IsEqualTo("Updated");
        await Assert.That(cut.FindComponent<SessionSpeakerEditor>().Find("input").GetAttribute("value")).IsEqualTo("New speaker");
        await cut.FindAll("[data-test=session-card] button").First(b => b.TextContent.Trim() == "Save").ClickAsync();
        await cut.Find("[data-test=approve-btn] button").ClickAsync();
        await planning.Received(2).ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>());
        var secondApproval = (ApprovePlannerDraftDto)planning.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(IPlanningCycleApi.ApproveDraftAsync))
            .ElementAt(1)
            .GetArguments()[1]!;
        await Assert.That(secondApproval.Blocks).IsNotNull();
        await Assert.That(secondApproval.Blocks!.Single().Title).IsEqualTo("Updated");
        await Assert.That(secondApproval.Blocks!.Single().Speakers.Single().Name).IsEqualTo("New speaker");
    }

    [Test]
    public async Task ApproveScheduleAsync_CancelQueuedEdit_RestoresReconciledTimeline()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        var cycle = new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "ReadyToPublish",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>()).Returns(cycle);
        var response = new TaskCompletionSource<PlanningCycleDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        planning.ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>())
            .Returns(_ => response.Task);
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));
        const string editedMarkdown = "| 09:00 | 10:00 | Updated |";
        await cut.InvokeAsync(() => cut.FindComponents<BbTextarea>()[1].Instance.ValueChanged.InvokeAsync(editedMarkdown));
        var approval = cut.Find("[data-test=approve-btn] button").ClickAsync();
        await cut.Find("[data-test=session-card] button").ClickAsync();
        await cut.InvokeAsync(() => cut.FindComponents<BbTextarea>()[1].Instance.ValueChanged.InvokeAsync("Changed description"));
        var approvedDraft = CreateDraft(eventId) with
        {
            DraftId = draft.DraftId,
            MarkdownAgenda = editedMarkdown,
            HumanEditedMarkdown = editedMarkdown
        };
        approvedDraft.AgendaJson.Agenda.Blocks[0].Title = "Updated";
        response.SetResult(cycle with { ActiveDraft = approvedDraft });
        await approval;

        await cut.FindAll("[data-test=session-card] button").First(b => b.TextContent.Trim() == "Cancel").ClickAsync();
        await Assert.That(cut.Find("[data-test=session-card]").TextContent).Contains("Updated");
        await cut.Find("[data-test=approve-btn] button").ClickAsync();
        await planning.Received(2).ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>());
    }

    [Test]
    [Arguments("open")]
    [Arguments("adding")]
    public async Task ApproveScheduleAsync_UnsavedTimelineChanges_AreNotDiscarded(string editState)
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>())
            .Returns(new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "ReadyToPublish",
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft));
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));
        if (editState is "open" or "title")
        {
            await cut.Find("[data-test=session-card] button").ClickAsync();
            if (editState == "title")
            {
                await cut.InvokeAsync(() => cut.FindComponents<BbInput>()[0].Instance.ValueChanged.InvokeAsync("Changed session"));
                await cut.FindAll("[data-test=session-card] button").First(b => b.TextContent.Trim() == "Save").ClickAsync();
            }
        }
        else if (editState == "deleted")
        {
            await cut.FindAll("[data-test=session-card] button")[^1].ClickAsync();
        }
        else
        {
            await cut.Find("[data-test=add-session-btn] button").ClickAsync();
        }

        await cut.Find("[data-test=approve-btn] button").ClickAsync();

        await planning.DidNotReceive().ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>());
        await Assert.That(cut.Markup).Contains("timeline");
    }

    [Test]
    [Arguments("open")]
    [Arguments("saved")]
    [Arguments("unchanged")]
    public async Task PublishScheduleAsync_OnlyPublishesApprovedSchedule(string editState)
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>())
            .Returns(new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "ReadyToPublish",
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft));
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));
        if (editState != "unchanged")
        {
            await cut.Find("[data-test=session-card] button").ClickAsync();
            var editor = cut.FindComponent<SessionSpeakerEditor>();
            await cut.InvokeAsync(() => editor.FindComponents<BbInputField<string>>()[0].Instance.ValueChanged.InvokeAsync("Changed"));
            if (editState == "saved")
            {
                await cut.FindAll("[data-test=session-card] button").First(b => b.TextContent.Trim() == "Save").ClickAsync();
            }
        }

        await cut.Find("[data-test=publish-btn] button").ClickAsync();
        if (editState == "unchanged")
        {
            await planning.Received(1).PublishAsync(Arg.Any<Guid>(), Arg.Any<PublishPlanningCycleDto>(), Arg.Any<CancellationToken>());
        }
        else
        {
            await planning.DidNotReceive().PublishAsync(Arg.Any<Guid>(), Arg.Any<PublishPlanningCycleDto>(), Arg.Any<CancellationToken>());
            await Assert.That(cut.Markup).Contains("approve it again");
        }
    }

    [Test]
    public async Task ApproveScheduleAsync_DuplicateStoredBlockIds_ShowsError()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        var planning = Substitute.For<IPlanningCycleApi>();
        ctx.Services.AddSingleton(planning);
        var eventId = Guid.NewGuid();
        var draft = CreateDraft(eventId);
        draft.AgendaJson.Agenda.Blocks.Add(draft.AgendaJson.Agenda.Blocks[0]);
        planning.GetActiveCycleAsync(eventId, Arg.Any<CancellationToken>())
            .Returns(new PlanningCycleDto(Guid.NewGuid(), eventId, "conversation", "Drafting",
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, draft));
        var cut = ctx.Render<EventDetail>(p => p.Add(c => c.EventId, eventId));

        await cut.Find("[data-test=approve-btn] button").ClickAsync();

        await planning.DidNotReceive().ApproveDraftAsync(Arg.Any<Guid>(), Arg.Any<ApprovePlannerDraftDto>(), Arg.Any<CancellationToken>());
        await Assert.That(cut.Markup).Contains("duplicate");
    }

    private static PlannerDraftDto CreateDraft(Guid eventId) =>
        new(Guid.NewGuid(), "work", "| 09:00 | 10:00 | Panel |",
            new PlanningAgendaJsonDto
            {
                AgendaVersion = "1.0",
                Event = new() { EventId = eventId.ToString(), Title = "Event", Date = "2026-06-30", Timezone = "Asia/Kolkata" },
                Agenda = new()
                {
                    TotalDurationMinutes = 60,
                    Blocks = [new() { BlockId = "b1", Title = "Panel", Start = "09:00", End = "10:00",
                        Description = "Panel", Format = "talk", Speakers = [new() { Name = "One" }] }]
                },
                Rationale = new(), Risks = new(), NextActions = new()
            }, true, null, null, DateTimeOffset.UtcNow, null);

    [Test]
    public async Task SpeakerEditor_AddEditRemove_PreservesOtherSpeakers()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        List<SessionSpeaker> speakers = [new() { Name = "One", GitHubHandle = "one", Role = "Host" }];
        var cut = ctx.Render<SessionSpeakerEditor>(p => p.Add(c => c.Speakers, speakers));
        await cut.Find("[data-test=add-session-speaker] button").ClickAsync();
        await cut.InvokeAsync(() => cut.FindComponents<BbInputField<string>>()[2].Instance.ValueChanged.InvokeAsync("Two"));
        await cut.InvokeAsync(() => cut.FindComponents<BbInputField<string>>()[3].Instance.ValueChanged.InvokeAsync("two"));
        await Assert.That(speakers[1].Name).IsEqualTo("Two");
        await Assert.That(speakers[1].GitHubHandle).IsEqualTo("two");
        await cut.InvokeAsync(() => cut.FindComponents<BbInputField<string>>()[0].Instance.ValueChanged.InvokeAsync("Renamed host"));
        await Assert.That(speakers[0].Role).IsEqualTo("Host");
        await cut.FindAll("[data-test=remove-session-speaker] button")[0].ClickAsync();
        await Assert.That(speakers.Single().Name).IsEqualTo("Two");
        await Assert.That(cut.Find("label").GetAttribute("for")).IsEqualTo(cut.Find("input").Id);
    }

    [Test]
    [Arguments("", null, 0)]
    [Arguments("Presenter", "bad_handle", 1)]
    public async Task SpeakerEditor_InvalidField_AssociatesErrorAndRequestsFocus(string name, string? handle, int field)
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        List<SessionSpeaker> speakers = [new() { Name = name, GitHubHandle = handle }];
        var cut = ctx.Render<SessionSpeakerEditor>(p => p.Add(c => c.Speakers, speakers));
        await cut.InvokeAsync(async () => { _ = await cut.Instance.ValidateAsync(); });
        var input = cut.FindAll("input")[field];
        await Assert.That(input.GetAttribute("aria-invalid")).IsEqualTo("true");
        var errorId = input.GetAttribute("aria-describedby");
        await Assert.That(cut.Find($"#{errorId}").TextContent).Contains("Enter");
        await Assert.That(ctx.JSInterop.Invocations["bethuyaEvidenceDrawer.focusSelector"][^1].Arguments[0])
            .IsEqualTo($"#{input.Id}");
    }

    [Test]
    public async Task Render_UnresolvedEvent_DoesNotThrow()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.Services.AddLogging();
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        ctx.Services.AddSingleton(Substitute.For<IPlanningCycleApi>());

        var cut = ctx.Render<EventDetail>();

        await Assert.That(cut.Markup).Contains("schedule-editor");
    }
}

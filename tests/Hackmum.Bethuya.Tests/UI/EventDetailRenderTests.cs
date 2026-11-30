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
    public async Task SpeakerEditor_AddEditRemove_PreservesOtherSpeakers()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddBlazorBlueprintComponents();
        List<SessionSpeaker> speakers = [new() { Name = "One", GitHubHandle = "one" }];
        var cut = ctx.Render<SessionSpeakerEditor>(p => p.Add(c => c.Speakers, speakers));
        cut.Find("[data-test=add-session-speaker] button").Click();
        await cut.InvokeAsync(() => cut.FindComponents<BbInputField<string>>()[2].Instance.ValueChanged.InvokeAsync("Two"));
        await cut.InvokeAsync(() => cut.FindComponents<BbInputField<string>>()[3].Instance.ValueChanged.InvokeAsync("two"));
        await Assert.That(speakers[1].Name).IsEqualTo("Two");
        await Assert.That(speakers[1].GitHubHandle).IsEqualTo("two");
        cut.FindAll("[data-test=remove-session-speaker] button")[0].Click();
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

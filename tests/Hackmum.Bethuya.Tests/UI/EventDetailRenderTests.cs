using Bethuya.Hybrid.Shared.Pages;
using Bethuya.Hybrid.Shared.Services;
using BlazorBlueprint.Components;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hackmum.Bethuya.Tests.UI;

public sealed class EventDetailRenderTests
{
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

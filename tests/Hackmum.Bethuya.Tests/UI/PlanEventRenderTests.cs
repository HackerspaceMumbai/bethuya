using Bethuya.Hybrid.Shared.Pages;
using Bethuya.Hybrid.Shared.Services;
using BlazorBlueprint.Components;
using Bunit.TestDoubles;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

using BunitCtx = Bunit.BunitContext;

namespace Hackmum.Bethuya.Tests.UI;

/// <summary>
/// bUnit rendering tests for <see cref="PlanEvent"/>.
///
/// These tests catch the class of runtime error:
///   InvalidOperationException: Object of type 'BbTimePicker' does not have a property matching the name 'data-test'
/// which only surfaces when the component actually renders — TUnit unit tests alone cannot catch it.
/// </summary>
public class PlanEventRenderTests
{
    [Test]
    public async Task Render_DoesNotThrow_WhenDataTestAttributesAreOnWrapperDivs()
    {
        // Arrange
        await using var ctx = new BunitCtx();

        // BlazorBlueprint components call JS module imports — use Loose mode to auto-satisfy them.
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        RegisterPlanEventServices(ctx);

        // BlazorBlueprint components (BbDatePicker, BbTimePicker) require IBbLocalizer.
        ctx.Services.AddBlazorBlueprintComponents();

        // Provide fake auth state so any AuthorizeView/[Authorize] cascades resolve.
        ctx.AddAuthorization();

        // Act ─ if data-test were placed directly on BbTimePicker or BbDatePicker
        // (which have no CaptureUnmatchedValues), Blazor would throw an
        // InvalidOperationException here before any assertion is reached.
        var cut = ctx.Render<PlanEvent>();

        var markup = cut.Markup;

        // Assert ─ wrapper divs with data-test attributes are present
        await Assert.That(markup).Contains("start-date-picker");
        await Assert.That(markup).Contains("start-time-picker");
        await Assert.That(markup).Contains("end-date-picker");
        await Assert.That(markup).Contains("end-time-picker");
        await Assert.That(markup).Contains("fairness-targets-section");
        await Assert.That(markup).Contains("plan-event-form");
    }

    [Test]
    public async Task Render_SuggestDatesButton_IsPresent()
    {
        await using var ctx = new BunitCtx();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        RegisterPlanEventServices(ctx);
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.AddAuthorization();

        var cut = ctx.Render<PlanEvent>();

        await Assert.That(cut.Markup).Contains("suggest-dates-btn");
        await Assert.That(cut.Markup).Contains("Suggest Dates");
    }

    [Test]
    public async Task Render_SuggestDatesSection_HasDataTestAttribute()
    {
        await using var ctx = new BunitCtx();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        RegisterPlanEventServices(ctx);
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.AddAuthorization();

        var cut = ctx.Render<PlanEvent>();

        await Assert.That(cut.Markup).Contains("suggest-dates-section");
    }

    [Test]
    public async Task Render_StatusBadge_ShowsDraftByDefault()
    {
        await using var ctx = new BunitCtx();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        RegisterPlanEventServices(ctx);
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.AddAuthorization();

        var cut = ctx.Render<PlanEvent>();

        await Assert.That(cut.Markup).Contains("event-status-badge");
        await Assert.That(cut.Markup).Contains("Draft");
    }

    [Test]
    public async Task Render_DualButtons_SaveDraftAndPublishPresent()
    {
        await using var ctx = new BunitCtx();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        RegisterPlanEventServices(ctx);
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.AddAuthorization();

        var cut = ctx.Render<PlanEvent>();

        await Assert.That(cut.Markup).Contains("save-draft-btn");
        await Assert.That(cut.Markup).Contains("publish-event-btn");
        await Assert.That(cut.Markup).Contains("Save Draft");
        await Assert.That(cut.Markup).Contains("Publish Event");
    }

    private static void RegisterPlanEventServices(BunitCtx ctx)
    {
        ctx.Services.AddSingleton(Substitute.For<IEventApi>());
        ctx.Services.AddSingleton(Substitute.For<IImageUploadApi>());
    }

    [Test]
    public async Task SuggestDates_Unavailable_PreservesManualForm()
    {
        await using var ctx = new BunitCtx();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var eventApi = Substitute.For<IEventApi>();
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.invalid/api/agents/recommend-dates");
        using var response = new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"title":"AI unavailable","detail":"Configure Copilot."}""")
        };
        var error = await Refit.ApiException.Create(request, HttpMethod.Post, response, new Refit.RefitSettings());
        eventApi.RecommendDatesAsync(Arg.Any<RecommendDatesRequest>())
            .Returns(Task.FromException<RecommendDatesResponse>(error));
        ctx.Services.AddSingleton(eventApi);
        ctx.Services.AddSingleton(Substitute.For<IImageUploadApi>());
        ctx.Services.AddBlazorBlueprintComponents();
        ctx.AddAuthorization();
        var cut = ctx.Render<PlanEvent>();

        await cut.InvokeAsync(() => cut.FindComponent<BbFormFieldInput<string>>()
            .Instance.ValueChanged.InvokeAsync("Offline meetup"));
        await cut.Find("[data-test='suggest-dates-btn'] button").ClickAsync(new());

        await Assert.That(cut.Markup).Contains("AI unavailable");
        await Assert.That(cut.Markup).Contains("pick dates manually");
        await Assert.That(cut.Find("[data-test='publish-event-btn'] button").HasAttribute("disabled")).IsFalse();
    }
}

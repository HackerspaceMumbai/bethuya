using Microsoft.Playwright;
namespace Hackmum.Bethuya.E2E.Tests;

[TestClass]
public class EventFlowTests : BethuyaE2ETest
{
    /// <summary>Verifies co-speaker editing, validation and keyboard-operated removal without an AI provider.</summary>
    [TestMethod]
    public async Task EventDetail_CoSpeakers_ShouldAddValidateAndRemove()
    {
        await GotoWithBudgetAsync("/events/00000000-0000-0000-0000-000000000000");
        await Page.WaitForFunctionAsync("""
            () => {
                const button = document.querySelector("[data-test='add-session-btn'] button");
                return button && Array.from(button.attributes).some(attribute => attribute.name.startsWith("_bl_"));
            }
            """);
        await Page.Locator("[data-test='add-session-btn'] button").ClickAsync();
        await Page.Locator("[data-test='new-session-title'] input").FillAsync("Co-presented workshop");
        var addSpeaker = Page.Locator("[data-test='add-session-speaker'] button");
        var addSession = Page.Locator("[data-test='new-session-add'] button");
        ILocator SpeakerName(int index) => Page.Locator("[data-test='session-speaker-name'] input").Nth(index);
        ILocator SpeakerHandle(int index) => Page.Locator("[data-test='session-speaker-handle'] input").Nth(index);
        await addSpeaker.ClickAsync();
        await addSession.ClickAsync();
        var firstName = SpeakerName(0);
        await Assertions.Expect(firstName).ToHaveAccessibleNameAsync("Speaker 1 name (required)");
        await Assertions.Expect(firstName).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(firstName).ToBeFocusedAsync();
        await Assertions.Expect(Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("Enter this speaker");
        await SpeakerName(0).FillAsync("Presenter One");
        await SpeakerHandle(0).FillAsync("presenter-one");
        await addSpeaker.ClickAsync();
        await SpeakerName(1).FillAsync("Presenter Two");
        await SpeakerHandle(1).FillAsync("Presenter-One");
        await addSession.ClickAsync();
        await Assertions.Expect(Page.GetByRole(AriaRole.Alert)).ToContainTextAsync("already used");
        var secondHandle = SpeakerHandle(1);
        await Assertions.Expect(secondHandle).ToHaveAccessibleNameAsync("Speaker 2 GitHub handle");
        await Assertions.Expect(secondHandle).ToHaveAttributeAsync("aria-invalid", "true");
        await Assertions.Expect(secondHandle).ToBeFocusedAsync();
        await SpeakerHandle(1).FillAsync("presenter-two");
        var remove = Page.Locator("[data-test='remove-session-speaker'] button").Last;
        await remove.FocusAsync();
        await remove.PressAsync("Enter");
        await Assertions.Expect(Page.Locator("[data-test='session-speaker-row']")).ToHaveCountAsync(1);
        await addSpeaker.ClickAsync();
        await SpeakerName(1).FillAsync("Presenter Two");
        await SpeakerHandle(1).FillAsync("presenter-two");
        await addSession.ClickAsync();
        await Assertions.Expect(Page.Locator("[data-test='session-speakers']")).ToContainTextAsync("Presenter One");
        await Assertions.Expect(Page.Locator("[data-test='session-speakers']")).ToContainTextAsync("Presenter Two");
        var personaToggle = Page.Locator("[data-test='dev-persona-toggle'] button");
        if (await personaToggle.IsVisibleAsync() && (await personaToggle.InnerTextAsync()).Contains("Hide", StringComparison.Ordinal))
        {
            await personaToggle.ClickAsync();
        }
        var output = Environment.GetEnvironmentVariable("BETHUYA_SCREENSHOT_DIR") ?? Path.Join(Environment.CurrentDirectory, "artifacts");
        Directory.CreateDirectory(output);
        await Page.ScreenshotAsync(new() { Path = Path.Join(output, "session-co-speakers.png"), FullPage = true });
    }

    /// <summary>Verifies manual event operations and actionable AI errors with cloud integrations disabled.</summary>
    [TestMethod]
    [TestCategory("CloudOff")]
    public async Task CloudOff_ShouldAllowManualEventAndReportUnavailableAI()
    {
        var output = Path.Combine(Environment.CurrentDirectory, "artifacts", "cloud-off");
        Directory.CreateDirectory(output);
        await GotoWithBudgetAsync("/events/plan");
        await PreparePlanFormAsync();
        var title = $"Cloud-off Meetup {Guid.CreateVersion7():N}";
        await Page.GetByPlaceholder("Event title").PressSequentiallyAsync(title);
        await Page.GetByPlaceholder("Event description").FillAsync("Manual planning without external services");
        var suggest = Page.Locator("[data-test='suggest-dates-btn'] button");
        await Assertions.Expect(suggest).ToBeEnabledAsync();
        await suggest.ClickAsync();
        await Assertions.Expect(Page.GetByText("AI unavailable.", new() { Exact = false })).ToBeVisibleAsync();
        await Page.ScreenshotAsync(new() { Path = Path.Combine(output, "manual-dates.png"), FullPage = true });

        await Page.Locator("[data-test='publish-event-btn'] button").ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events$", Page.Locator("[data-test='events-page']"), PerformanceBudgets.FormSubmitMs);
        var row = Page.Locator("[data-test='event-row']").Filter(new() { HasText = title });
        await row.Locator("[data-test='view-event-btn'] button").ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events/[0-9a-fA-F-]{36}$", Page.Locator("[data-test='schedule-editor']"), PerformanceBudgets.NavigationMs);
        var draft = Page.Locator("[data-test='ai-draft-btn'] button");
        await draft.ClickAsync();
        await Assertions.Expect(Page.Locator("[data-test='planner-status']")).ToContainTextAsync(
            "AI unavailable. Enable and configure a planner integration");
        await Assertions.Expect(draft).ToBeEnabledAsync();
        await Page.ScreenshotAsync(new() { Path = Path.Combine(output, "planner-unavailable.png"), FullPage = true });
    }

    /// <summary>
    /// Verifies the "Plan New Event" button on the Home dashboard navigates
    /// to the dedicated /events/plan page within the navigation budget.
    /// </summary>
    [TestMethod]
    public async Task HomePlanButton_ShouldNavigateToPlanPage()
    {
        var backendUrl = Environment.GetEnvironmentVariable("BETHUYA_BACKEND_URL")
            ?? Environment.GetEnvironmentVariable("ASPIRE_BACKEND_URL")
            ?? "http://localhost:8080";
        var profileResponse = await Page.APIRequest.PostAsync($"{backendUrl}/api/profile", new()
        {
            Headers = new Dictionary<string, string> { ["X-Bethuya-Dev-Persona"] = "Vikram" },
            DataObject = new
            {
                firstName = "Vikram",
                lastName = "Organizer",
                email = "vikram@bethuya.dev",
                occupationStatus = "Independent / Freelancer",
                companyName = "HackerspaceMumbai"
            }
        });
        Assert.IsTrue(profileResponse.Ok, $"Expected Vikram mandatory profile setup to succeed, got {(int)profileResponse.Status}.");

        await GotoWithBudgetAsync("/dev/persona/Vikram?returnUrl=/member/home");

        // Wait for Blazor interactive rendering within budget
        var createBtn = Page.Locator("[data-test='plan-event-cta'] button").First;
        await WithBudgetAsync("Blazor interactive ready", PerformanceBudgets.InteractiveReadyMs, async () =>
        {
            await Assertions.Expect(createBtn).ToBeVisibleAsync();
            await Assertions.Expect(createBtn).ToBeEnabledAsync();
        });

        // Click and assert navigation to /events/plan
        await createBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events/plan$",
            Page.Locator("[data-test='plan-event-page']"),
            PerformanceBudgets.NavigationMs);
    }

    [TestMethod]
    public async Task PlanEvent_OnEventsPage_ShouldShowInList()
    {
        await GotoWithBudgetAsync("/events");

        // Click the plan event button - navigates to /events/plan
        var planEventBtn = Page.Locator("[data-test='plan-event-btn'] button");
        await WithBudgetAsync("Blazor interactive ready", PerformanceBudgets.InteractiveReadyMs, async () =>
        {
            await Assertions.Expect(planEventBtn).ToBeVisibleAsync();
            await Assertions.Expect(planEventBtn).ToBeEnabledAsync();
        });
        await planEventBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events/plan$",
            Page.Locator("[data-test='plan-event-page']"),
            PerformanceBudgets.NavigationMs);

        await PreparePlanFormAsync();

        // Wait for the plan form to be interactive (Blazor Server circuit)
        var submitBtn = Page.Locator("[data-test='publish-event-btn'] button");
        await Assertions.Expect(submitBtn).ToBeEnabledAsync(new() { Timeout = PerformanceBudgets.InteractiveReadyMs });

        // Use unique title to avoid strict mode violations from previous test runs
        var uniqueTitle = $"E2E Meetup {Guid.NewGuid().ToString("N")[..8]}";
        await Page.GetByPlaceholder("Event title").FillAsync(uniqueTitle);
        await Page.GetByPlaceholder("Event description").FillAsync("A test event for E2E testing");

        // Publish and assert client-side redirect within budget
        await submitBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events$",
            Page.Locator("[data-test='events-page']"),
            PerformanceBudgets.FormSubmitMs);

        // Verify events page loaded with event (use .First to avoid strict mode if multiple matches)
        var eventRow = Page.Locator("[data-test='event-row']").Filter(new() { HasText = uniqueTitle }).First;
        await Assertions.Expect(eventRow).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task EventDetail_ShouldShowScheduleEditor()
    {
        // Create a deterministic published event first so the list renders a view button
        await GotoWithBudgetAsync("/events/plan");
        await PreparePlanFormAsync();
        var submitBtn = Page.Locator("[data-test='publish-event-btn'] button");
        await Assertions.Expect(submitBtn).ToBeEnabledAsync(new() { Timeout = PerformanceBudgets.InteractiveReadyMs });

        var uniqueTitle = $"E2E Detail {Guid.NewGuid().ToString("N")[..8]}";
        await Page.GetByPlaceholder("Event title").FillAsync(uniqueTitle);
        await Page.GetByPlaceholder("Event description").FillAsync("Seeded for detail page test");
        await submitBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events$",
            Page.Locator("[data-test='events-page']"),
            PerformanceBudgets.FormSubmitMs);

        // Now navigate to the created event's detail page
        var viewBtn = Page.Locator("[data-test='event-row']")
            .Filter(new() { HasText = uniqueTitle })
            .Locator("[data-test='view-event-btn'] button");
        await Assertions.Expect(viewBtn).ToBeVisibleAsync(new() { Timeout = PerformanceBudgets.InteractiveReadyMs });
        await viewBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events/[0-9a-fA-F-]{36}$",
            Page.Locator("[data-test='schedule-editor']"),
            PerformanceBudgets.NavigationMs);

        // Verify event detail page has the schedule editor
        await Assertions.Expect(Page.Locator("[data-test='schedule-editor']"))
            .ToBeVisibleAsync(new() { Timeout = PerformanceBudgets.InteractiveReadyMs });
    }

    [TestMethod]
    public async Task EventDetail_PlannerInsights_ShouldRenderReasoningWithoutRawJson()
    {
        // Create event and generate planner draft
        await GotoWithBudgetAsync("/events/plan");
        await PreparePlanFormAsync();
        var submitBtn = Page.Locator("[data-test='publish-event-btn'] button");
        await Assertions.Expect(submitBtn).ToBeEnabledAsync(new() { Timeout = PerformanceBudgets.InteractiveReadyMs });

        var uniqueTitle = $"E2E Insights {Guid.NewGuid().ToString("N")[..8]}";
        await Page.GetByPlaceholder("Event title").PressSequentiallyAsync(uniqueTitle);
        await Page.GetByPlaceholder("Event description").FillAsync("Planner reasoning E2E coverage");
        await submitBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events$",
            Page.Locator("[data-test='events-page']"),
            PerformanceBudgets.FormSubmitMs);

        var viewBtn = Page.Locator("[data-test='event-row']")
            .Filter(new() { HasText = uniqueTitle })
            .Locator("[data-test='view-event-btn'] button");
        await Assertions.Expect(viewBtn).ToBeVisibleAsync(new() { Timeout = PerformanceBudgets.InteractiveReadyMs });
        await viewBtn.ClickAsync();
        await WaitForClientSideNavigationAsync(
            "/events/[0-9a-fA-F-]{36}$",
            Page.Locator("[data-test='schedule-editor']"),
            PerformanceBudgets.NavigationMs);

        // Draft with AI
        var draftBtn = Page.Locator("[data-test='ai-draft-btn'] button");
        await Assertions.Expect(draftBtn).ToBeEnabledAsync();
        await draftBtn.ClickAsync();

        // Wait for markdown editor and readable reasoning panels to appear.
        var markdownEditor = Page.Locator("[data-test='planner-markdown-editor'] textarea");
        await Assertions.Expect(markdownEditor).ToBeVisibleAsync(new() { Timeout = PerformanceBudgets.FormSubmitMs });
        await Assertions.Expect(Page.GetByText("Planner Insights")).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Constraints", Level = 3, Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Rationale", Level = 3, Exact = true })).ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Risks & Mitigations", Level = 3, Exact = true })).ToBeVisibleAsync();

        // Raw schema tabs/viewers are intentionally removed from the UI.
        await Assertions.Expect(Page.Locator("[data-test='planner-json-viewer']")).ToHaveCountAsync(0);
        await Assertions.Expect(Page.Locator("[data-test='planner-tab-schema']")).ToHaveCountAsync(0);
    }

    private async Task PreparePlanFormAsync()
    {
        await Page.WaitForFunctionAsync("""
            () => {
                const input = document.querySelector("[data-test='plan-event-page'] input[placeholder='Event title']");
                return input && Array.from(input.attributes).some(attribute => attribute.name.startsWith("_bl_"));
            }
            """);
        var personaToggle = Page.Locator("[data-test='dev-persona-toggle'] button");
        if (await personaToggle.IsVisibleAsync())
        {
            await Page.WaitForFunctionAsync("""
                () => {
                    const button = document.querySelector("[data-test='dev-persona-toggle'] button");
                    return button && Array.from(button.attributes).some(attribute => attribute.name.startsWith("_bl_"));
                }
                """);
            if ((await personaToggle.InnerTextAsync()).Contains("Hide dev personas", StringComparison.Ordinal))
            {
                await personaToggle.ClickAsync();
                await Assertions.Expect(Page.Locator("[data-test='persona-selector']")).ToBeHiddenAsync();
            }
        }
    }
}

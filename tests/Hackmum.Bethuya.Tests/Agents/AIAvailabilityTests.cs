using System.Net;
using Hackmum.Bethuya.AI.Configuration;
using Hackmum.Bethuya.AI.CopilotSdk;
using Hackmum.Bethuya.AI.Routing;
using Hackmum.Bethuya.Backend.Agents;
using Hackmum.Bethuya.Backend.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Hackmum.Bethuya.Tests.Agents;

public sealed class AIAvailabilityTests
{
    [Test]
    public void GetChatClient_DisabledProviderWithCredentials_ThrowsUnavailable()
    {
        var router = CreateRouter(new AIRoutingOptions
        {
            Providers = new()
            {
                ["Foundry"] = new()
                {
                    Name = "Foundry",
                    Endpoint = "https://example.invalid",
                    ApiKey = "test-only"
                }
            }
        });

        Assert.Throws<AIProviderUnavailableException>(() => router.GetChatClient(DataSensitivity.Public));
    }

    [Test]
    public void GetChatClient_ExplicitLocalProvider_CreatesClientWithoutCloud()
    {
        var router = CreateRouter(new AIRoutingOptions
        {
            PublicProvider = "Ollama",
            Providers = new()
            {
                ["Ollama"] = new()
                {
                    Name = "Ollama",
                    Endpoint = "http://localhost:11434/v1",
                    ModelId = "llama3.2",
                    IsLocal = true,
                    Enabled = true
                }
            }
        });

        using var client = router.GetChatClient(DataSensitivity.Public);
    }

    [Test]
    public void GetChatClient_SensitiveRequestWithEnabledCloud_ThrowsUnavailable()
    {
        var router = CreateRouter(new AIRoutingOptions
        {
            SensitiveProvider = "Foundry",
            FallbackProvider = "Foundry",
            Providers = new()
            {
                ["Foundry"] = new()
                {
                    Name = "Foundry",
                    Endpoint = "https://example.invalid",
                    ApiKey = "test-only",
                    Enabled = true
                }
            }
        });

        Assert.Throws<AIProviderUnavailableException>(() => router.GetChatClient(DataSensitivity.Sensitive));
    }

    [Test]
    public async Task RecommendAsync_DisabledCopilot_DoesNotStartClient()
    {
        await using var service = new DateRecommendationService(
            Options.Create(new CopilotSdkOptions { GitHubToken = "test-only" }),
            NullLogger<DateRecommendationService>.Instance);

        await Assert.That(async () => await service.RecommendAsync(
            new DateRecommendationContext("Meetup", null, null, null, null)))
            .Throws<AIProviderUnavailableException>();
    }

    [Test]
    public async Task AIEndpoint_Unavailable_ReturnsActionableServiceUnavailable()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();
        var group = app.MapGroup("/ai").AddEndpointFilter<AIAvailabilityFilter>();
        group.MapGet("/draft", () => ThrowUnavailable());
        app.MapGet("/events", () => new { title = "Manual event" });
        await app.StartAsync();
        using var client = app.GetTestClient();

        var response = await client.GetAsync("/ai/draft");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("AI unavailable");
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("Configure");
        await Assert.That((await client.GetAsync("/events")).StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task DisabledPlanner_Invocation_ThrowsWithoutNetwork()
    {
        var invoker = new UnavailablePlannerInvoker();
        await Assert.That(async () => await invoker.InvokePlannerAsync(
            new PlannerInvocationInput(Guid.CreateVersion7(), "Meetup", "2026-12-01", "Asia/Kolkata", null, 20, null, null, null),
            "pc_test", "work_test", null, null))
            .Throws<AIProviderUnavailableException>();
    }

    [Test]
    public async Task EnabledPlanner_ConnectionFailure_ThrowsUnavailable()
    {
        var api = Substitute.For<IPlannerResponsesApi>();
        api.CreateResponseAsync(Arg.Any<PlannerResponsesApiRequest>(), null, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<PlannerResponsesApiResponse>(new HttpRequestException("connection refused")));
        var invoker = new FoundryResponsesInvoker(api, Options.Create(new PlannerInvokerOptions { Enabled = true }));

        await Assert.That(async () => await invoker.InvokePlannerAsync(
            new PlannerInvocationInput(Guid.CreateVersion7(), "Meetup", "2026-12-01", "Asia/Kolkata", null, 20, null, null, null),
            "pc_test", "work_test", null, null))
            .Throws<AIProviderUnavailableException>();
    }

    [Test]
    public async Task DisabledPlanner_CanceledRequest_PreservesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var invoker = new UnavailablePlannerInvoker();

        await Assert.That(async () => await invoker.InvokePlannerAsync(
            new PlannerInvocationInput(Guid.CreateVersion7(), "Meetup", "2026-12-01", "Asia/Kolkata", null, 20, null, null, null),
            "pc_test", "work_test", null, null, cancellation.Token))
            .Throws<OperationCanceledException>();
    }

    private static string ThrowUnavailable() =>
        throw new AIProviderUnavailableException("Configure a local provider or explicitly enable a cloud integration.");

    private static AIRouter CreateRouter(AIRoutingOptions options) =>
        new(Options.Create(options), NullLogger<AIRouter>.Instance);
}

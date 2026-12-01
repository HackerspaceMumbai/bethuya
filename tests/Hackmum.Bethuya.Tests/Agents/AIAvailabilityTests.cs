using System.Net;
using System.Net.Http.Json;
using Hackmum.Bethuya.Agents.Base;
using Hackmum.Bethuya.Agents.Contracts;
using Hackmum.Bethuya.Agents.Implementations;
using Hackmum.Bethuya.AI.Configuration;
using Hackmum.Bethuya.AI.CopilotSdk;
using Hackmum.Bethuya.AI.Routing;
using Hackmum.Bethuya.Backend.Agents;
using Hackmum.Bethuya.Backend.Endpoints;
using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Core.Repositories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Hackmum.Bethuya.Tests.Agents;

public sealed class AIAvailabilityTests
{
    [Test]
    public async Task PlannerEndpoint_MalformedModelOutput_ReturnsActionableProblem()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddRateLimiter(options => options.AddConcurrencyLimiter("ai",
            policy => { policy.PermitLimit = 10; policy.QueueLimit = 0; }));
        var chat = Substitute.For<IChatClient>();
        chat.GetResponseAsync(Arg.Any<IEnumerable<ChatMessage>>(), Arg.Any<ChatOptions?>(), Arg.Any<CancellationToken>())
            .Returns(new ChatResponse(new ChatMessage(ChatRole.Assistant, "{}")));
        var router = Substitute.For<IAIRouter>();
        router.GetChatClient(Arg.Any<DataSensitivity>()).Returns(chat);
        builder.Services.AddSingleton<IAgent<PlannerRequest, PlannerResponse>>(new PlannerAgent(router, NullLogger<PlannerAgent>.Instance));
        builder.Services.AddSingleton(Substitute.For<IAgent<CuratorRequest, CuratorResponse>>());
        builder.Services.AddSingleton(Substitute.For<IAgent<FacilitatorRequest, FacilitatorResponse>>());
        builder.Services.AddSingleton(Substitute.For<IAgent<ReporterRequest, ReporterResponse>>());
        builder.Services.AddSingleton(Substitute.For<IRegistrationRepository>());
        builder.Services.AddSingleton(Substitute.For<IDateRecommendationService>());
        var repository = Substitute.For<IEventRepository>();
        var evt = new Event { Title = "Meetup", CreatedBy = "organizer" };
        repository.GetByIdAsync(evt.Id, Arg.Any<CancellationToken>()).Returns(evt);
        builder.Services.AddSingleton(repository);
        await using var app = builder.Build();
        app.UseRateLimiter();
        app.MapAgentEndpoints();
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.PostAsJsonAsync($"/api/agents/planner/{evt.Id}", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadGateway);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("Retry drafting");
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
    }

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
    [Arguments("")]
    [Arguments("/openai/v1/")]
    public async Task GetChatClient_OnlyAzureOpenAIEnabled_UsesAzureOpenAIPath(string configuredPath)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        string? requestPath = null;
        app.MapPost("/{**path}", (HttpContext context) =>
        {
            requestPath = context.Request.Path.Value;
            return Results.Json(new
            {
                id = "test-response",
                @object = "chat.completion",
                created = 0,
                model = "test-model",
                choices = new[]
                {
                    new { index = 0, message = new { role = "assistant", content = "ok" }, finish_reason = "stop" }
                }
            });
        });
        await app.StartAsync();
        var router = CreateRouter(new AIRoutingOptions
        {
            Providers = new()
            {
                ["AzureOpenAI"] = new()
                {
                    Name = "AzureOpenAI",
                    Endpoint = $"{app.Urls.Single().TrimEnd('/')}{configuredPath}",
                    ModelId = "test-model",
                    ApiKey = "test-only",
                    Enabled = true
                }
            }
        });

        using var client = router.GetChatClient(DataSensitivity.Public);
        await client.GetResponseAsync("Hello");
        await Assert.That(requestPath).IsEqualTo("/openai/v1/chat/completions");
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
    [Arguments("Copilot runtime not found at '/missing'. Ensure the SDK NuGet package was restored correctly or provide an explicit RuntimeConnection.", true)]
    [Arguments("SDK protocol version mismatch", false)]
    [Arguments("Copilot runtime not found at '/missing'", false)]
    public async Task CopilotStartupFailure_MatchesOnlyMissingRuntime(string message, bool expected)
    {
        await Assert.That(DateRecommendationService.IsMissingCopilotRuntime(new InvalidOperationException(message))).IsEqualTo(expected);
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
    public async Task AIUnavailable_MarkedResponses_DoNotRetryOrBlockManualRequests()
    {
        var handler = new AvailabilityHandler();
        var services = new ServiceCollection();
        services.AddLogging();
        services.ExcludeAIUnavailableFromResilience();
        services.ConfigureHttpClientDefaults(client => client.AddStandardResilienceHandler());
        var clientBuilder = services.AddHttpClient("backend")
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        clientBuilder.AddStandardResilienceHandler();
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("backend");

        for (var i = 0; i < 101; i++)
        {
            using var response = await client.GetAsync("http://localhost/ai");
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        }

        using var manualResponse = await client.GetAsync("http://localhost/events");
        await Assert.That(manualResponse.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(handler.RequestCount).IsEqualTo(102);
    }

    [Test]
    public async Task AIUnavailable_UnmarkedServerFailure_StillRetries()
    {
        var handler = new AvailabilityHandler();
        var services = new ServiceCollection();
        services.AddLogging();
        services.ExcludeAIUnavailableFromResilience();
        services.AddHttpClient("backend")
            .ConfigurePrimaryHttpMessageHandler(() => handler)
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.Delay = TimeSpan.FromMilliseconds(10);
            });
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("backend");

        using var response = await client.GetAsync("http://localhost/transient");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(handler.RequestCount).IsEqualTo(2);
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
    public async Task EnabledPlanner_UnimplementedResponse_ReportsConfigurationLimitation()
    {
        var handler = new AvailabilityHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost") };
        var api = Refit.RestService.For<IPlannerResponsesApi>(client);
        var invoker = new FoundryResponsesInvoker(api, Options.Create(new PlannerInvokerOptions { Enabled = true }));

        try
        {
            await invoker.InvokePlannerAsync(
                new PlannerInvocationInput(Guid.CreateVersion7(), "Meetup", "2026-12-01", "Asia/Kolkata", null, 20, null, null, null),
                "pc_test", "work_test", null, null);
            Assert.Fail("Expected an unavailable planner error.");
        }
        catch (AIProviderUnavailableException ex)
        {
            await Assert.That(ex.Message).Contains("not implemented");
            await Assert.That(ex.Message).Contains("Responses endpoint");
        }
    }

    [Test]
    public async Task EnabledPlanner_ResilienceTimeout_ThrowsUnavailable()
    {
        await AssertPlannerFailureIsUnavailableAsync(new TimeoutRejectedException());
    }

    [Test]
    public async Task EnabledPlanner_OpenCircuit_ThrowsUnavailable()
    {
        await AssertPlannerFailureIsUnavailableAsync(new BrokenCircuitException());
    }

    [Test]
    public async Task EnabledPlanner_CallerCancellation_PreservesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var api = Substitute.For<IPlannerResponsesApi>();
        api.CreateResponseAsync(Arg.Any<PlannerResponsesApiRequest>(), null, null, cancellation.Token)
            .Returns(Task.FromCanceled<PlannerResponsesApiResponse>(cancellation.Token));
        var invoker = new FoundryResponsesInvoker(api, Options.Create(new PlannerInvokerOptions { Enabled = true }));

        await Assert.That(async () => await invoker.InvokePlannerAsync(
            new PlannerInvocationInput(Guid.CreateVersion7(), "Meetup", "2026-12-01", "Asia/Kolkata", null, 20, null, null, null),
            "pc_test", "work_test", null, null, cancellation.Token))
            .Throws<OperationCanceledException>();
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

    private static async Task AssertPlannerFailureIsUnavailableAsync(Exception failure)
    {
        var api = Substitute.For<IPlannerResponsesApi>();
        api.CreateResponseAsync(Arg.Any<PlannerResponsesApiRequest>(), null, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<PlannerResponsesApiResponse>(failure));
        var invoker = new FoundryResponsesInvoker(api, Options.Create(new PlannerInvokerOptions { Enabled = true }));

        await Assert.That(async () => await invoker.InvokePlannerAsync(
            new PlannerInvocationInput(Guid.CreateVersion7(), "Meetup", "2026-12-01", "Asia/Kolkata", null, 20, null, null, null),
            "pc_test", "work_test", null, null))
            .Throws<AIProviderUnavailableException>();
    }

    private static AIRouter CreateRouter(AIRoutingOptions options) =>
        new(Options.Create(options), NullLogger<AIRouter>.Instance);

    private sealed class AvailabilityHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            var path = request.RequestUri!.AbsolutePath;
            var response = new HttpResponseMessage(
                path is "/ai" or "/responses" || (path == "/transient" && RequestCount == 1)
                    ? HttpStatusCode.ServiceUnavailable
                    : HttpStatusCode.OK)
            {
                RequestMessage = request
            };
            if (path is "/ai" or "/responses")
            {
                response.Headers.Add(AIAvailabilityHttpExtensions.UnavailableHeader, "true");
                if (path == "/responses")
                {
                    response.Headers.Add("X-Bethuya-Planner-Unimplemented", "true");
                }
            }

            return Task.FromResult(response);
        }
    }
}

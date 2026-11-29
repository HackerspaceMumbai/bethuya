using System.Net;
using System.Net.Http.Json;
using Hackmum.Bethuya.Backend.Agents;
using Hackmum.Bethuya.Backend.Contracts;
using Hackmum.Bethuya.Backend.Endpoints;
using Hackmum.Bethuya.Backend.Services;
using Hackmum.Bethuya.AI.Routing;
using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Core.Planning;
using Hackmum.Bethuya.Infrastructure.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Hackmum.Bethuya.Tests.Endpoints;

public sealed class PlanningCycleEndpointValidationTests
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [Before(Test)]
    public async Task Setup()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var databaseName = $"planning-cycle-endpoint-tests-{Guid.NewGuid():N}";
        builder.Services.AddDbContext<BethuyaDbContext>(options =>
            options
                .UseInMemoryDatabase(databaseName)
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        builder.Services.AddScoped<PlanningCycleService>();
        builder.Services.AddSingleton<IAgentInvoker, FakeAgentInvoker>();

        _app = builder.Build();
        _app.MapPlanningCycleEndpoints();
        await _app.StartAsync();

        _client = _app.GetTestClient();
    }

    [After(Test)]
    public async Task Teardown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task StartCycle_ReturnsDomainNotFound_ForUnknownEvent()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/planning-cycles/events/{Guid.CreateVersion7()}/start",
            new StartPlanningCycleRequest(RequestedBy: "tester"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("Event not found.");
    }

    [Test]
    public async Task Draft_ReturnsValidationProblem_ForOversizedWorkItemId()
    {
        var response = await _client.PostAsJsonAsync(
            $"/api/planning-cycles/{Guid.CreateVersion7()}/draft",
            new GeneratePlannerDraftRequest(new string('w', 101)));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("workItemId must be 100 characters or fewer.");
    }

    [Test]
    public async Task Draft_DisabledPlanner_Returns503WithoutPersistingDraft()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BethuyaDbContext>();
        var evt = new Event
        {
            Title = "Offline planning",
            Description = "Manual event",
            Capacity = 20,
            StartDate = DateTimeOffset.UtcNow,
            EndDate = DateTimeOffset.UtcNow.AddHours(2),
            CreatedBy = "tester"
        };
        db.Events.Add(evt);
        await db.SaveChangesAsync();
        var service = scope.ServiceProvider.GetRequiredService<PlanningCycleService>();
        var cycle = await service.StartCycleAsync(evt.Id, new StartPlanningCycleRequest());

        var response = await _client.PostAsJsonAsync(
            $"/api/planning-cycles/{cycle.CycleId}/draft",
            new GeneratePlannerDraftRequest("offline-work"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("AI unavailable");
        await Assert.That(await db.PlannerDrafts.CountAsync()).IsEqualTo(0);
        await Assert.That(await db.PlannerInvocationAudits.CountAsync()).IsEqualTo(0);
        await Assert.That((await service.GetActiveCycleAsync(evt.Id))!.CycleId).IsEqualTo(cycle.CycleId);
    }

    private sealed class FakeAgentInvoker : IAgentInvoker
    {
        public Task<PlannerInvocationResult> InvokePlannerAsync(
            PlannerInvocationInput input,
            string conversationId,
            string workItemId,
            string? traceParent,
            string? correlationId,
            CancellationToken ct = default)
        {
            throw new AIProviderUnavailableException("Configure an enabled planner integration.");
        }
    }
}

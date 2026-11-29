using System.Text.Json;
using Hackmum.Bethuya.Agents.Extensions;
using Hackmum.Bethuya.AI.Extensions;
using Hackmum.Bethuya.Backend.Agents;
using Hackmum.Bethuya.Backend;
using Hackmum.Bethuya.Backend.Endpoints;
using Hackmum.Bethuya.Backend.Services;
using Hackmum.Bethuya.Core.Repositories;
using Hackmum.Bethuya.Core.Services;
using Hackmum.Bethuya.Infrastructure.Data;
using Hackmum.Bethuya.Infrastructure.Extensions;
using Hackmum.Bethuya.Infrastructure.Repositories;
using Hackmum.Bethuya.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Refit;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddBethuyaKeyVaultConfiguration();

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

builder.Services.AddDataProtection();

builder.AddServiceDefaults();
builder.Services.ExcludeAIUnavailableFromResilience();
builder.AddBethuyaApiAuthentication();
builder.AddBethuyaAuthorization();
builder.AddBethuyaInfrastructure();
builder.AddBethuyaAI();
builder.AddBethuyaAgents();
builder.Services.Configure<PlannerInvokerOptions>(
    builder.Configuration.GetSection(PlannerInvokerOptions.SectionName));
builder.Services
    .AddRefitClient<IPlannerResponsesApi>(new RefitSettings
    {
        ContentSerializer = new SystemTextJsonContentSerializer(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    })
    .ConfigureHttpClient((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<IOptions<PlannerInvokerOptions>>().Value;
        client.BaseAddress = new Uri(options.BaseUrl);
    })
    .AddStandardResilienceHandler();
if (builder.Configuration.GetValue<bool>("PlannerInvoker:Enabled"))
{
    builder.Services.AddScoped<IAgentInvoker, FoundryResponsesInvoker>();
}
else
{
    builder.Services.AddScoped<IAgentInvoker, UnavailablePlannerInvoker>();
}
builder.Services.AddScoped<InclusionSignalsNormalizer>();
builder.Services.AddScoped<CurationFairnessService>();
builder.Services.AddScoped<CurationSampleSeeder>();
builder.Services.AddScoped<EmptyImportEventSeeder>();
builder.Services.AddScoped<CommunitySimulationSeeder>();
builder.Services.AddScoped<PlanningCycleService>();
builder.Services.AddScoped<CommunityPassportService>();
builder.Services.AddScoped<CommunityGraphService>();
if (builder.Environment.IsDevelopment()) builder.Services.AddScoped<CommunityGraphDevelopmentSeeder>();
builder.Services.AddScoped<CommunityPassportAccessPolicy>();
builder.Services.AddScoped<ICommunityStoryGenerator, DeterministicCommunityStoryGenerator>();
builder.Services.AddScoped<CommunityPassportReadModelService>();
builder.Services.AddScoped<CommunityPortfolioService>();
builder.Services.AddScoped<CommunitySignalAwardService>();
builder.Services.AddSingleton<CommunityPassportExportService>();
builder.Services.AddScoped<ParticipationLedgerService>();
builder.Services.AddScoped<CommunityJourneyReadModelService>();
builder.Services.AddScoped<CommunityRecommendationService>();
builder.Services.AddScoped<ISessionIngestionService, SessionIngestionService>();
builder.Services.AddScoped<IEventLifecycleOrchestrator, EventLifecycleOrchestrator>();
builder.Services.AddScoped<IMentorProfileRepository, MentorProfileRepository>();
builder.Services.AddScoped<MentorshipService>();
builder.Services.AddSingleton<IImportFileParser, CsvImportFileParser>();
builder.Services.AddSingleton<IImportFileParser, XlsxImportFileParser>();
builder.Services.AddSingleton<ImportFileParserResolver>();
var importArtifactRoot = builder.Configuration["ImportArtifacts:RootDirectory"];
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(importArtifactRoot))
{
    throw new InvalidOperationException(
        "ImportArtifacts:RootDirectory must reference durable shared storage outside Development.");
}

builder.Services.AddSingleton<IImportArtifactStore>(
    new LocalDiskImportArtifactStore(importArtifactRoot));
builder.Services.AddScoped<ImportDryRunService>();
builder.Services.AddScoped<ImportCommitService>();
builder.Services.AddScoped<ImportTemplateService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var executionStrategy = scope.ServiceProvider
        .GetRequiredService<BethuyaDbContext>()
        .Database
        .CreateExecutionStrategy();

    await executionStrategy.ExecuteAsync(async () =>
    {
        await using var retryScope = app.Services.CreateAsyncScope();
        var dbContext = retryScope.ServiceProvider.GetRequiredService<BethuyaDbContext>();

        await dbContext.Database.MigrateAsync();
        await dbContext.EnsurePendingImageUploadSchemaAsync();
    });

    app.MapScalarApiReference();
    app.MapDevelopmentEndpoints();
}

app.UseSecurityDefaults();
app.UseBethuyaAuthentication();

app.MapEventEndpoints();
app.MapImageEndpoints();
app.MapRegistrationEndpoints();
app.MapAgentEndpoints();
app.MapCurationEndpoints();
app.MapApprovalEndpoints();
app.MapProfileEndpoints();
app.MapCommunityPassportEndpoints();
app.MapCommunityGraphEndpoints();
app.MapPlanningCycleEndpoints();
app.MapMentorshipEndpoints();
app.MapImportEndpoints();

app.MapDefaultEndpoints();

app.Run();

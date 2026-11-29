using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using Hackmum.Bethuya.Backend.Endpoints;
using Hackmum.Bethuya.Backend.Services;
using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Core.Repositories;
using Hackmum.Bethuya.Infrastructure.Data;
using Hackmum.Bethuya.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ServiceDefaults.Auth;

namespace Hackmum.Bethuya.Tests.Endpoints;

/// <summary>
/// Endpoint tests for input validation on <c>POST /api/community/mentorship/opt-in</c> (#104).
/// </summary>
public sealed class MentorshipOptInValidationTests
{
    private const string OptInPath = "/api/community/mentorship/opt-in";
    private const int IntroductionBioMaxLength = 500;

    // 999 is not a defined MentorExpertiseArea; the backend's JsonStringEnumConverter still binds it.
    private static readonly int[] UndefinedExpertiseAreas = [999];

    [Test]
    public async Task OptIn_WithUndefinedExpertiseArea_Returns400AndPersistsNothing()
    {
        await using var app = await StartAppAsync();
        using var client = CreateAttendeeClient(app);

        using var response = await client.PostAsJsonAsync(OptInPath, new { expertiseAreas = UndefinedExpertiseAreas });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        await Assert.That(problem!.Errors.ContainsKey("expertiseAreas")).IsTrue();
        await Assert.That(await CountMentorProfilesAsync(app)).IsEqualTo(0);
    }

    [Test]
    public async Task OptIn_WithIntroductionBioOver500Chars_Returns400AndPersistsNothing()
    {
        await using var app = await StartAppAsync();
        using var client = CreateAttendeeClient(app);

        using var response = await client.PostAsJsonAsync(OptInPath, new
        {
            expertiseAreas = new[] { nameof(MentorExpertiseArea.SoftwareEngineering) },
            introductionBio = new string('a', IntroductionBioMaxLength + 1),
        });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>();
        await Assert.That(problem!.Errors.ContainsKey("introductionBio")).IsTrue();
        await Assert.That(await CountMentorProfilesAsync(app)).IsEqualTo(0);
    }

    [Test]
    public async Task OptIn_WithValidAreaAndBioAtLimit_Returns200AndPersistsProfile()
    {
        await using var app = await StartAppAsync();
        using var client = CreateAttendeeClient(app);

        using var response = await client.PostAsJsonAsync(OptInPath, new
        {
            expertiseAreas = new[] { nameof(MentorExpertiseArea.SoftwareEngineering) },
            introductionBio = new string('a', IntroductionBioMaxLength),
        });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await CountMentorProfilesAsync(app)).IsEqualTo(1);

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BethuyaDbContext>();
        var saved = await db.MentorProfiles.SingleAsync();
        await Assert.That(saved.ExpertiseAreas).Contains(MentorExpertiseArea.SoftwareEngineering);
        await Assert.That(saved.IntroductionBio!.Length).IsEqualTo(IntroductionBioMaxLength);
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static async Task<WebApplication> StartAppAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();

        // Mirror the backend's JSON binding (Program.cs) so enum values bind the same way as in production.
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        var databaseName = $"mentorship-opt-in-{Guid.NewGuid():N}";
        builder.Services.AddDbContext<BethuyaDbContext>(options => options
            .UseInMemoryDatabase(databaseName)
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        builder.Services.AddScoped<CommunityPassportService>();
        builder.Services.AddScoped<CommunityJourneyReadModelService>();
        builder.Services.AddScoped<IMentorProfileRepository, MentorProfileRepository>();
        builder.Services.AddScoped<IDecisionRepository, DecisionRepository>();
        builder.Services.AddScoped<MentorshipService>();

        builder.Services.AddAuthentication(TestAuthHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        builder.Configuration["Authorization:EnforceAuthenticatedFallback"] = "false";
        builder.AddBethuyaAuthorization();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapMentorshipEndpoints();
        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateAttendeeClient(WebApplication app)
    {
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, BethuyaRoleNames.Attendee);
        return client;
    }

    private static async Task<int> CountMentorProfilesAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BethuyaDbContext>();
        return await db.MentorProfiles.CountAsync();
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "MentorshipTest";
        public const string RoleHeader = "X-Test-Role";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers[RoleHeader].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(role))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [
                    new Claim("sub", "mentor-opt-in-user"),
                    new Claim("name", "Mentor Candidate"),
                    new Claim("email", "mentor@example.com"),
                    new Claim(ClaimTypes.Role, role),
                ],
                Scheme.Name,
                "name",
                ClaimTypes.Role);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}

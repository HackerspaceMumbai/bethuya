using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Core.Repositories;
using Hackmum.Bethuya.Core.Services;
using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Core.Planning;
using Hackmum.Bethuya.Backend.Services;
using Hackmum.Bethuya.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hackmum.Bethuya.Tests.Domain;

public sealed class SessionSpeakerTests
{
    [Test]
    public async Task Validate_NullPlanningSpeaker_ReturnsBlockError()
    {
        var agenda = CreatePlanningAgenda();
        agenda.Agenda.Blocks[0].Speakers = [null!];

        var errors = PlanningAgendaValidator.Validate(agenda);
        await Assert.That(errors.Any(error => error.Contains("block 'b1'", StringComparison.Ordinal)
            && error.Contains("speaker", StringComparison.OrdinalIgnoreCase))).IsTrue();
    }

    [Test]
    public async Task Validate_DuplicateOrEmptyBlockIds_ReturnsErrors()
    {
        var agenda = CreatePlanningAgenda();
        agenda.Agenda.Blocks.Add(new()
        {
            BlockId = "b1", Title = "Second", Start = "10:00", End = "11:00",
            Description = "Session", Format = "talk"
        });
        agenda.Agenda.Blocks.Add(new()
        {
            BlockId = "", Title = "Third", Start = "11:00", End = "12:00",
            Description = "Session", Format = "talk"
        });
        agenda.Agenda.TotalDurationMinutes = 180;

        var errors = PlanningAgendaValidator.Validate(agenda);
        await Assert.That(errors.Any(error => error.Contains("duplicate", StringComparison.OrdinalIgnoreCase))).IsTrue();
        await Assert.That(errors.Any(error => error.Contains("blockId", StringComparison.OrdinalIgnoreCase)
            && error.Contains("required", StringComparison.OrdinalIgnoreCase))).IsTrue();
    }

    [Test]
    public async Task ReplaceMarkdownTimeline_EscapedTitle_RoundTripsWithoutExtraColumns()
    {
        var agenda = CreatePlanningAgenda();
        agenda.Agenda.Blocks[0].Title = @"Tools | C:\demos";

        var markdown = PlanningAgendaValidator.ReplaceMarkdownTimeline(agenda, "| 09:00 | 10:00 | Panel |");
        await Assert.That(PlanningAgendaValidator.ValidateMarkdownConsistency(agenda, markdown)).IsEmpty();
        agenda.Agenda.Blocks[0].Title = "Reset";
        var exception = Assert.Throws<InvalidOperationException>(() =>
            PlanningAgendaValidator.ReconcileFromMarkdown(agenda, markdown.TrimEnd() + " Presenter |"));

        await Assert.That(exception!.Message).Contains("additional columns");
        await Assert.That(agenda.Agenda.Blocks[0].Title).IsEqualTo("Reset");
        PlanningAgendaValidator.ReconcileFromMarkdown(agenda, markdown);
        await Assert.That(agenda.Agenda.Blocks[0].Title).IsEqualTo(@"Tools | C:\demos");
    }

    [Test]
    public async Task ReplaceMarkdownTimeline_AdditionalColumns_RejectsRatherThanDiscardingContent()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            PlanningAgendaValidator.ReplaceMarkdownTimeline(CreatePlanningAgenda(), "| 09:00 | 10:00 | Panel | Alice |"));
        await Assert.That(exception!.Message).Contains("additional columns");
    }

    [Test]
    public async Task ReconcileFromMarkdown_LongMalformedTimelineLine_FailsFastWithGuidance()
    {
        var agenda = CreatePlanningAgenda();
        var markdown = "| 09:00 | 10:00 | a" + new string(' ', 200_000) + @"b\";
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            PlanningAgendaValidator.ReconcileFromMarkdown(agenda, markdown);
        }
        catch (InvalidOperationException ex)
        {
            await Assert.That(ex.Message).Contains("too long or malformed");
        }

        await Assert.That(stopwatch.Elapsed).IsLessThan(TimeSpan.FromSeconds(10));
        await Assert.That(agenda.Agenda.Blocks[0].Title).IsEqualTo(CreatePlanningAgenda().Agenda.Blocks[0].Title);
    }

    [Test]
    public async Task Validate_TitleWithLineBreak_IsRejected()
    {
        var agenda = CreatePlanningAgenda();
        agenda.Agenda.Blocks[0].Title = "Intro\nAdvanced";

        var errors = PlanningAgendaValidator.Validate(agenda);

        await Assert.That(errors.Any(e => e.Contains("line breaks", StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Normalize_DuplicateHandles_ReportsSessionIdentity()
    {
        var session = new NormalizedSession("Panel", null,
            [new("One", "same"), new("Two", "Same")], SessionSource.Sessionize, "source-123", null, null);

        var exception = Assert.Throws<ArgumentException>(() => SessionNormalizationEngine.Normalize(session));
        await Assert.That(exception!.Message).Contains("Panel");
        await Assert.That(exception.Message).Contains("source-123");
    }

    private static PlanningAgendaJson CreatePlanningAgenda() => new()
    {
        AgendaVersion = "1.0",
        Event = new() { EventId = "event", Title = "Meetup", Date = "2026-06-30", Timezone = "Asia/Kolkata" },
        Agenda = new()
        {
            TotalDurationMinutes = 60,
            Blocks = [new() { BlockId = "b1", Title = "Panel", Start = "09:00", End = "10:00", Description = "Session", Format = "talk" }]
        },
        Rationale = new(),
        Risks = new(),
        NextActions = new()
    };

    [Test]
    public async Task ImportSessionizeAsync_CoPresenters_PersistsEverySpeaker()
    {
        await using var db = new BethuyaDbContext(new DbContextOptionsBuilder<BethuyaDbContext>()
            .UseSqlite("Data Source=:memory:").Options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var evt = new Event { Title = "Import", CreatedBy = "organizer", SessionizeEventId = "import-event" };
        db.Events.Add(evt);
        await db.SaveChangesAsync();
        var events = Substitute.For<IEventRepository>();
        events.GetByIdAsync(evt.Id, Arg.Any<CancellationToken>()).Returns(evt);
        var sessionize = Substitute.For<ISessionizeService>();
        sessionize.GetSessionsAsync("import-event", Arg.Any<CancellationToken>()).Returns(
            new NormalizedSession[]
            {
                new("Workshop", null, [new("One", "one"), new("Two", "two")], SessionSource.Sessionize, "session-1", null, null)
            });
        var service = new SessionIngestionService(events, sessionize, db, NullLogger<SessionIngestionService>.Instance);
        await service.ImportSessionizeAsync(evt.Id);
        db.ChangeTracker.Clear();
        await Assert.That((await db.AgendaSessions.SingleAsync()).Speakers.Select(s => s.Name)).IsEquivalentTo(["One", "Two"]);
    }

    [Test]
    [Arguments("")]
    [Arguments("   ")]
    public async Task ValidateSpeakers_EmptyName_Throws(string name)
    {
        var session = new AgendaSession { Title = "Panel", Speakers = [new() { Name = name }] };
        await Assert.That(session.ValidateSpeakers).Throws<ArgumentException>();
    }

    [Test]
    [Arguments("-invalid")]
    [Arguments("invalid-")]
    [Arguments("two--hyphens")]
    [Arguments("name_with_underscore")]
    [Arguments("https://github.com/name")]
    public async Task ValidateSpeakers_InvalidHandle_Throws(string handle)
    {
        var session = new AgendaSession
        {
            Title = "Panel", Speakers = [new() { Name = "Presenter", GitHubHandle = handle }]
        };
        await Assert.That(session.ValidateSpeakers).Throws<ArgumentException>();
    }

    [Test]
    public async Task ValidateSpeakers_DuplicateHandleIgnoringCase_Throws()
    {
        var session = new AgendaSession
        {
            Title = "Panel",
            Speakers = [new() { Name = "One", GitHubHandle = "presenter" }, new() { Name = "Two", GitHubHandle = "Presenter" }]
        };
        await Assert.That(session.ValidateSpeakers).Throws<ArgumentException>();
    }

    [Test]
    public async Task SaveChanges_Speakers_RoundTripsAndTracksRemoval()
    {
        await using var db = new BethuyaDbContext(new DbContextOptionsBuilder<BethuyaDbContext>()
            .UseSqlite("Data Source=:memory:").Options);
        await db.Database.OpenConnectionAsync();
        await db.Database.EnsureCreatedAsync();
        var evt = new Event { Title = "Panel event", CreatedBy = "organizer" };
        evt.Agenda = new Agenda
        {
            EventId = evt.Id,
            Sessions = [new()
            {
                Title = "Panel",
                Speakers = [new() { Name = "One", GitHubHandle = "one", Role = "Host" }, new() { Name = "Two" }]
            }]
        };
        db.Events.Add(evt);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var session = await db.AgendaSessions.SingleAsync();
        await Assert.That(session.Speakers.Select(s => s.Name)).IsEquivalentTo(["One", "Two"]);
        await Assert.That(session.Speakers[0].Role).IsEqualTo("Host");
        session.Speakers.RemoveAt(0);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await Assert.That((await db.AgendaSessions.SingleAsync()).Speakers.Single().Name).IsEqualTo("Two");
    }
}

using Hackmum.Bethuya.Core.Models;
using Hackmum.Bethuya.Core.Repositories;
using Hackmum.Bethuya.Core.Services;
using Hackmum.Bethuya.Core.Enums;
using Hackmum.Bethuya.Backend.Services;
using Hackmum.Bethuya.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hackmum.Bethuya.Tests.Domain;

public sealed class SessionSpeakerTests
{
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
                Speakers = [new() { Name = "One", GitHubHandle = "one" }, new() { Name = "Two" }]
            }]
        };
        db.Events.Add(evt);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var session = await db.AgendaSessions.SingleAsync();
        await Assert.That(session.Speakers.Select(s => s.Name)).IsEquivalentTo(["One", "Two"]);
        session.Speakers.RemoveAt(0);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await Assert.That((await db.AgendaSessions.SingleAsync()).Speakers.Single().Name).IsEqualTo("Two");
    }
}

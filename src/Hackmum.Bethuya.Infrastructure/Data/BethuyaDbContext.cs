using Hackmum.Bethuya.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Hackmum.Bethuya.Infrastructure.Data;

public sealed class BethuyaDbContext(DbContextOptions<BethuyaDbContext> options) : DbContext(options)
{
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<Agenda> Agendas => Set<Agenda>();
    public DbSet<AgendaSession> AgendaSessions => Set<AgendaSession>();
    public DbSet<AttendanceProposal> AttendanceProposals => Set<AttendanceProposal>();
    public DbSet<WaitlistProposal> WaitlistProposals => Set<WaitlistProposal>();
    public DbSet<CurationInsights> CurationInsights => Set<CurationInsights>();
    public DbSet<FairnessBudget> FairnessBudgets => Set<FairnessBudget>();
    public DbSet<Decision> Decisions => Set<Decision>();
    public DbSet<EventReport> EventReports => Set<EventReport>();
    public DbSet<AttendeeProfile> AttendeeProfiles => Set<AttendeeProfile>();
    public DbSet<CommunityMember> CommunityMembers => Set<CommunityMember>();
    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();
    public DbSet<ParticipationLedgerEntry> ParticipationLedgerEntries => Set<ParticipationLedgerEntry>();
    public DbSet<CommunityPortfolioEntry> CommunityPortfolioEntries => Set<CommunityPortfolioEntry>();
    public DbSet<MemberOpportunity> MemberOpportunities => Set<MemberOpportunity>();
    public DbSet<CommunityRelationship> CommunityRelationships => Set<CommunityRelationship>();
    public DbSet<CommunitySignalAward> CommunitySignalAwards => Set<CommunitySignalAward>();
    public DbSet<PlanningCycle> PlanningCycles => Set<PlanningCycle>();
    public DbSet<PlannerDraft> PlannerDrafts => Set<PlannerDraft>();
    public DbSet<PlannerInvocationAudit> PlannerInvocationAudits => Set<PlannerInvocationAudit>();
    public DbSet<PublishedScheduleSnapshot> PublishedScheduleSnapshots => Set<PublishedScheduleSnapshot>();
    public DbSet<PendingImageUpload> PendingImageUploads => Set<PendingImageUpload>();
    /// <summary>Gets durable event archive projections awaiting or undergoing publication.</summary>
    public DbSet<EventArchiveOutboxMessage> EventArchiveOutboxMessages => Set<EventArchiveOutboxMessage>();
    /// <summary>Mentor opt-in profiles; one record per community member who has opted into the mentorship programme.</summary>
    public DbSet<MentorProfile> MentorProfiles => Set<MentorProfile>();
    public DbSet<ImportTemplate> ImportTemplates => Set<ImportTemplate>();
    public DbSet<ImportColumnMapping> ImportColumnMappings => Set<ImportColumnMapping>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<ImportArtifact> ImportArtifacts => Set<ImportArtifact>();
    public DbSet<ImportRawRow> ImportRawRows => Set<ImportRawRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BethuyaDbContext).Assembly);
    }

    /// <inheritdoc />
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateSpeakers();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc />
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateSpeakers();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateSpeakers()
    {
        foreach (var entry in ChangeTracker.Entries<AgendaSession>().Where(e => e.State != EntityState.Deleted))
        {
            entry.Entity.ValidateSpeakers();
        }
    }
}

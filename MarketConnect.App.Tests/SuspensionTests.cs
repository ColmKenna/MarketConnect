using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0060")]
public sealed class SuspensionTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 6, 1, 23, 30, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.test";
    private readonly Recorder recorder = new();

    private sealed class Recorder : ICounterpartySuspensionNotifier
    {
        public List<(Guid Member, Guid Suspension)> Calls { get; } = [];

        public Task NotifyAsync(Guid memberId, Guid suspensionId, CancellationToken ct)
        {
            Calls.Add((memberId, suspensionId));
            return Task.CompletedTask;
        }
    }

    private SharingProfile Member(string subject) => new() { Issuer = issuer, Subject = subject, ProfileName = subject };

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-9"), Trait("AC", "AC-10")]
    public async Task DirectSuspensionPreservesIndependentRestrictionsAndRejectsStaleReinstatement()
    {
        await using var db = database.Open();
        var member = Member("Dara");
        var other = Member("Una");
        var flow = new ModerationWorkflow(db, clock, Options.Create(new ModerationOptions { SuspensionRetentionYears = 9 }));
        var discovery = new Discovery(db, clock);
        var today = discovery.Today;
        var active = new Listing { Owner = member, Title = "Drill" };
        var perishable = new Listing { Owner = member, SpoilBy = today };
        var paused = new Listing { Owner = member, Paused = true };
        var expired = new Listing { Owner = member, SpoilBy = today.AddDays(-1) };
        var removed = new Listing { Owner = member, ModerationStatus = ListingModerationStatus.ModerationRemoved };
        var soft = new Listing { Owner = member, ModerationStatus = ListingModerationStatus.SoftRemoved };
        var unrelated = new Listing { Owner = other };
        db.AddRange(active, perishable, paused, expired, removed, soft, unrelated);
        await db.SaveChangesAsync();

        Task<bool> Suspend(string actor, string? reason) =>
            flow.SuspendMemberAsync(actor, issuer, member.Id, null, reason, recorder);
        Assert.False(await Suspend("Dara", "Self"));
        Assert.False(await Suspend("", "Missing identity"));
        Assert.False(await flow.SuspendMemberAsync("admin", "https://other.test", member.Id, null, "Wrong issuer", recorder));
        Assert.False(await Suspend("", "Missing identity"));
        Assert.False(await flow.SuspendMemberAsync("admin", "https://other.test", member.Id, null, "Wrong issuer", recorder));
        Assert.False(await Suspend("admin", "   "));
        Assert.False(await Suspend("admin", new string('x', 501)));
        Assert.Empty(recorder.Calls);
        Assert.True(await Suspend("admin", "  Repeated harassment  "));
        Assert.False(await Suspend("admin", "Duplicate"));
        var entry = await db.MemberSuspensions.AsNoTracking().SingleAsync(s => s.MemberProfileId == member.Id);
        Assert.Null(entry.CaseId);
        Assert.Equal("Repeated harassment", entry.Reason);
        Assert.Equal(clock.GetUtcNow().AddYears(9), entry.RetainUntilUtc);
        Assert.Equal((member.Id, entry.Id), Assert.Single(recorder.Calls));
        var hidden = await db.Listings.Where(l => l.SuspensionHidden).Select(l => l.Id).ToListAsync();
        Assert.Equivalent(new[] { active.Id, perishable.Id }, hidden);
        Assert.False(await discovery.Current.AnyAsync(l => l.OwnerId == member.Id));
        Assert.True(await discovery.Current.AnyAsync(l => l.Id == unrelated.Id));

        clock.Advance(TimeSpan.FromDays(1));
        Assert.False(await flow.ReinstateMemberAsync("Dara", issuer, member.Id, entry.Id, null));
        Assert.False(await flow.ReinstateMemberAsync("admin", issuer, member.Id, entry.Id, new string('x', 501)));
        Assert.True(await flow.ReinstateMemberAsync("admin", issuer, member.Id, entry.Id, "Resolved"));
        var restored = await db.Profiles.AsNoTracking().SingleAsync(m => m.Id == member.Id);
        Assert.False(restored.Suspended);
        Assert.Null(restored.SuspensionReason);
        Assert.Null(restored.SuspendedAt);
        var offers = await db.Listings.AsNoTracking().Where(l => l.OwnerId == member.Id).ToDictionaryAsync(l => l.Id);
        Assert.All(offers.Values, l => Assert.False(l.SuspensionHidden));
        Assert.True(offers[paused.Id].Paused);
        Assert.Equal(ListingModerationStatus.ModerationRemoved, offers[removed.Id].ModerationStatus);
        Assert.Equal(ListingModerationStatus.SoftRemoved, offers[soft.Id].ModerationStatus);
        Assert.Equal(active.Id, Assert.Single(offers.Values, l => l.IsPubliclyVisible(discovery.Today)).Id);
        var history = await db.MemberSuspensions.AsNoTracking().SingleAsync(x => x.Id == entry.Id);
        Assert.Equal("Resolved", history.ReinstatementNote);
        Assert.Equal(clock.GetUtcNow().AddYears(9), history.RetainUntilUtc);
        Assert.Equal("admin", history.ReinstatedBy);
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == member.Id &&
            a.Target == ActivityTarget.Reinstatement && !a.Seen));
        Assert.True(await Suspend("admin", "New incident"));
        Assert.False(await flow.ReinstateMemberAsync("admin", issuer, member.Id, entry.Id, null));
        Assert.True(await db.Profiles.AnyAsync(p => p.Id == member.Id && p.Suspended));
    }

    [Fact, Trait("AC", "AC-9"), Trait("AC", "AC-12")]
    public async Task ConcurrentAdministratorsCreateOneSuspensionAndOneNotification()
    {
        await using var first = database.Open();
        await using var second = database.Open();
        var member = Member("contested");
        first.Add(member);
        await first.SaveChangesAsync();
        var decisions = await Task.WhenAll(
            new ModerationWorkflow(first, clock).SuspendMemberAsync("one", issuer, member.Id, null, "Incident", recorder),
            new ModerationWorkflow(second, clock).SuspendMemberAsync("two", issuer, member.Id, null, "Incident", recorder));
        Assert.Single(decisions, accepted => accepted);
        var entry = await first.MemberSuspensions.SingleAsync(s => s.MemberProfileId == member.Id);
        Assert.Equal((member.Id, entry.Id), Assert.Single(recorder.Calls));
    }

    private async Task<(Guid Member, Guid Case)> EscalateAsync(MarketConnectDbContext db, ModerationWorkflow flow)
    {
        var member = Member("reported");
        var first = Member("first");
        var second = Member("second");
        db.AddRange(new Listing { Owner = member }, first, second);
        await db.SaveChangesAsync();
        await flow.PermissionAsync("admin", "mod", true);
        var report = await flow.SubmitReportAsync(first.Id, ReportSubjectKind.Profile, member.Id, ReportReason.HarassmentOrAbuse, null);
        var id = report.CaseId!.Value;
        var claim = await flow.ClaimCaseAsync("mod", issuer, id);
        Assert.True(await flow.EscalateCaseAsync("mod", issuer, id, claim!.ClaimToken, "Restricted staff note"));
        await flow.SubmitReportAsync(second.Id, ReportSubjectKind.Profile, member.Id, ReportReason.SpamOrScam, null);
        return (member.Id, id);
    }

    [Fact, Trait("AC", "AC-7"), Trait("AC", "AC-8"), Trait("AC", "AC-9"), Trait("AC", "AC-12")]
    public async Task EscalationBindsTargetAndRollsBackListingsCaseAndAlertsIfAuditFails()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        var (member, id) = await EscalateAsync(db, flow);
        Task<bool> Suspend(string actor, Guid target) => flow.SuspendMemberAsync(actor, issuer, target, id, "Private reason", recorder);
        Assert.False(await Suspend("first", member));
        Assert.False(await Suspend("admin", Guid.NewGuid()));
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailSuspensionAudit ON ModerationAudits AFTER INSERT AS
            THROW 51003, 'Synthetic audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => Suspend("admin", member));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailSuspensionAudit");
        }

        Assert.Empty(recorder.Calls);
        Assert.False(await db.Profiles.AnyAsync(x => x.Id == member && x.Suspended));
        Assert.False(await db.Listings.AnyAsync(x => x.OwnerId == member && x.SuspensionHidden));
        Assert.False(await db.MemberSuspensions.AnyAsync(x => x.MemberProfileId == member));
        Assert.True(await db.ModerationCases.AnyAsync(x => x.Id == id && x.State == ModerationCaseState.Escalated));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.TargetId == id));
        Assert.True(await Suspend("admin", member));
        Assert.False(await Suspend("admin", member));
        Assert.Single(recorder.Calls);
        var saved = await db.ModerationCases.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(ModerationCaseState.UpheldSuspended, saved.State);
        Assert.Equal(clock.GetUtcNow().AddYears(7), saved.RetainUntilUtc);
        var entry = await db.MemberSuspensions.SingleAsync(s => s.CaseId == id);
        Assert.Equal(saved.RetainUntilUtc, entry.RetainUntilUtc);
        Assert.True(await db.ModerationAudits.AnyAsync(a => a.CaseId == id && a.Actor == "admin" && a.TargetProfileId == member));
        await AssertPrivateOutcomesAsync(db, id);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailReinstatementAudit ON ModerationAudits AFTER INSERT AS
            THROW 51004, 'Synthetic audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => flow.ReinstateMemberAsync("admin", issuer, member, entry.Id, null));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailReinstatementAudit");
        }
        Assert.True(await db.Profiles.AnyAsync(x => x.Id == member && x.Suspended));
        Assert.True(await db.Listings.AnyAsync(x => x.OwnerId == member && x.SuspensionHidden));
        Assert.True(await db.MemberSuspensions.AnyAsync(x => x.Id == entry.Id && x.ReinstatedAt == null));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.Target == ActivityTarget.Reinstatement && a.OwnerId == member));

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailReinstatementAudit ON ModerationAudits AFTER INSERT AS
            THROW 51004, 'Synthetic audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => flow.ReinstateMemberAsync("admin", issuer, member, entry.Id, null));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailReinstatementAudit");
        }
        Assert.True(await db.Profiles.AnyAsync(x => x.Id == member && x.Suspended));
        Assert.True(await db.Listings.AnyAsync(x => x.OwnerId == member && x.SuspensionHidden));
        Assert.True(await db.MemberSuspensions.AnyAsync(x => x.Id == entry.Id && x.ReinstatedAt == null));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.Target == ActivityTarget.Reinstatement && a.OwnerId == member));
    }

    [Fact, Trait("AC", "AC-7"), Trait("AC", "AC-12")]
    public async Task ReturnedCaseCanBeClaimedAgainAndOnlyFinalWarningAlertsReporters()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        var (member, id) = await EscalateAsync(db, flow);
        Assert.False(await flow.ResolveEscalationAsync("admin", issuer, member, id, EscalationDecision.Warn, " "));
        Assert.True(await flow.ResolveEscalationAsync("admin", issuer, member, id, EscalationDecision.Return, "Check details"));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.TargetId == id));
        Assert.False(await flow.ResolveEscalationAsync("admin", issuer, member, id, EscalationDecision.Warn, "Stale"));
        var claim = await flow.ClaimCaseAsync("mod", issuer, id);
        Assert.Equal("Check details", claim!.SubjectDescription);
        Assert.True(await flow.EscalateCaseAsync("mod", issuer, id, claim.ClaimToken, "Reviewed"));
        Assert.True(await flow.ResolveEscalationAsync("admin", issuer, member, id, EscalationDecision.Warn, "Private warning"));
        Assert.True(await db.ModerationWarnings.AnyAsync(w => w.CaseId == id && w.IssuedBy == "admin"));
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == member && a.Target == ActivityTarget.Warning && !a.Seen));
        Assert.False(await db.Profiles.AnyAsync(p => p.Id == member && p.Suspended));
        await AssertPrivateOutcomesAsync(db, id);
    }

    private static async Task AssertPrivateOutcomesAsync(MarketConnectDbContext db, Guid id)
    {
        var alerts = await db.Set<ActivityEntry>().Where(a => a.Target == ActivityTarget.ReportOutcome && a.TargetId == id).ToListAsync();
        Assert.Equal(2, alerts.Count);
        Assert.Equal(2, alerts.Select(a => a.OwnerId).Distinct().Count());
        Assert.All(alerts, a =>
        {
            Assert.False(a.Seen);
            Assert.Equal("Your report was upheld and action was taken.", a.Summary);
        });
    }
}

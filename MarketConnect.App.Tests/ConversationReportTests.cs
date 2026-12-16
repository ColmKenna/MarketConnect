using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Reporting a private conversation, and the audited Moderator access to it.
// Uses the request site's database, so the suite starts no extra SQL Server container.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062"), Trait("AC", "AC-9")]
public sealed class ConversationReportTests(RequestSite site)
{
    private readonly ProfileDatabase database = site.Database;
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";
    // Staff ids are unique per test, so audit and claim assertions only see this test's Moderators.
    private readonly string aoife = $"aoife-{Guid.NewGuid():N}";
    private readonly string brian = $"brian-{Guid.NewGuid():N}";

    private sealed record Parties(SharingProfile Dara, SharingProfile Niamh, SharingProfile Ciara, Guid ExchangeId);

    private ModerationWorkflow Moderation(MarketConnectDbContext db) => new(db, clock);

    private SharingProfile Member(string name, string? subject = null) =>
        new() { Issuer = issuer, Subject = subject ?? $"{name}-{Guid.NewGuid():N}", ProfileName = name };

    // Niamh is negotiating to borrow Dara's ladder. They have exchanged two messages and one proposal.
    // Ciara is a Member with no part in it. Aoife and Brian are Moderators.
    private async Task<Parties> ConversationAsync(MarketConnectDbContext db)
    {
        var (dara, niamh, ciara) = (Member("Dara"), Member("Niamh"), Member("Ciara"));
        db.Profiles.AddRange(dara, niamh, ciara);
        await db.SaveChangesAsync();
        var exchangeId = await ExchangeAsync(db, dara, niamh, "Ladder");
        var exchanges = new ExchangeWorkflow(db, clock);
        await exchanges.SendMessageAsync(niamh.Id, exchangeId, "Can I collect on Saturday?");
        clock.Advance(TimeSpan.FromMinutes(1));
        await exchanges.SendMessageAsync(dara.Id, exchangeId, "Saturday works. Ring 087 123 4567.");
        clock.Advance(TimeSpan.FromMinutes(1));
        var version = await db.Exchanges.Where(e => e.Id == exchangeId).Select(e => e.Version).SingleAsync();
        await exchanges.ProposeAsync(niamh.Id, exchangeId, version, new TermsInput(Today.AddDays(3), Today.AddDays(4), null, "Apple tart"));
        clock.Advance(TimeSpan.FromMinutes(1));
        foreach (var staff in new[] { aoife, brian }) await Moderation(db).PermissionAsync("sysadmin", staff, true);
        return new Parties(dara, niamh, ciara, exchangeId);
    }

    private async Task<Guid> ExchangeAsync(MarketConnectDbContext db, SharingProfile sharer, SharingProfile seeker, string title)
    {
        var listing = new Listing { Id = Guid.NewGuid(), OwnerId = sharer.Id, Kind = OfferKind.Item, Title = title,
            Description = "Shared with neighbours", PickupId = Maynooth.Id };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var requests = new RequestWorkflow(db, clock);
        var submitted = await requests.SubmitAsync(seeker.Id, listing.Id, listing.Version,
            new RequestInput("Clearing gutters on a bungalow", Today.AddDays(1), Today.AddDays(2), 7));
        var version = await db.ListingRequests.Where(r => r.Id == submitted.RequestId).Select(r => r.Version).SingleAsync();
        return (await requests.AcceptAsync(sharer.Id, submitted.RequestId!.Value, version)).ExchangeId!.Value;
    }

    private async Task<Guid> ReportAsync(MarketConnectDbContext db, SharingProfile reporter, Guid exchangeId)
    {
        var result = await Moderation(db).SubmitReportAsync(reporter.Id, ReportSubjectKind.Conversation, exchangeId,
            ReportReason.HarassmentOrAbuse, "He keeps phoning me late at night");
        Assert.True(result.Accepted, result.Error);
        return result.CaseId!.Value;
    }

    private async Task<Guid> ClaimAsync(MarketConnectDbContext db, string moderator, Guid caseId) =>
        (await Moderation(db).ClaimCaseAsync(moderator, issuer, caseId))!.ClaimToken;

    private static Task<List<(string Actor, string Action)>> ConversationAuditAsync(MarketConnectDbContext db, Guid caseId) =>
        db.ModerationAudits.AsNoTracking()
            .Where(a => a.CaseId == caseId && (a.Action == ModerationWorkflow.ConversationOpened ||
                                               a.Action == ModerationWorkflow.ConversationViewed))
            .OrderBy(a => a.Id)
            .Select(a => ValueTuple.Create(a.Actor, a.Action))
            .ToListAsync();

    [Fact]
    public async Task OnlyPartiesCanReportConversation()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);

        var outsider = await Moderation(db).SubmitReportAsync(p.Ciara.Id, ReportSubjectKind.Conversation, p.ExchangeId,
            ReportReason.HarassmentOrAbuse, null);
        var unknown = await Moderation(db).SubmitReportAsync(p.Niamh.Id, ReportSubjectKind.Conversation, Guid.NewGuid(),
            ReportReason.HarassmentOrAbuse, null);

        Assert.Equal((false, "This conversation could not be found."), (outsider.Accepted, outsider.Error));
        Assert.Equal((false, "This conversation could not be found."), (unknown.Accepted, unknown.Error));
        Assert.False(await db.ModerationCases.AnyAsync(c => c.SubjectId == p.ExchangeId));
        Assert.True((await Moderation(db).SubmitReportAsync(p.Niamh.Id, ReportSubjectKind.Conversation, p.ExchangeId,
            ReportReason.SpamOrScam, null)).Accepted);
    }

    [Fact]
    public async Task ReportsGroupByExchangeWithCounterpartyAsSubject()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);
        var drill = await ExchangeAsync(db, p.Dara, p.Niamh, "Drill");
        // An ended exchange can still be reported.
        var ended = await ExchangeAsync(db, p.Niamh, p.Dara, "Rake");
        var endVersion = await db.Exchanges.Where(e => e.Id == ended).Select(e => e.Version).SingleAsync();
        await new ExchangeWorkflow(db, clock).EndAsync(p.Dara.Id, ended, endVersion, null, null);

        var first = await ReportAsync(db, p.Niamh, p.ExchangeId);
        var again = await ReportAsync(db, p.Niamh, p.ExchangeId);
        var counter = await ReportAsync(db, p.Dara, p.ExchangeId);
        var other = await ReportAsync(db, p.Niamh, drill);
        var afterEnd = await ReportAsync(db, p.Niamh, ended);

        Assert.Equal(first, again);
        Assert.NotEqual(first, counter);
        Assert.Equal(4, new HashSet<Guid> { first, counter, other, afterEnd }.Count);
        var cases = await db.ModerationCases.AsNoTracking().Include(c => c.Reports)
            .Where(c => c.Id == first || c.Id == counter || c.Id == other || c.Id == afterEnd).ToDictionaryAsync(c => c.Id);
        Assert.Equal(p.Niamh.Id, cases[counter].SubjectOwnerId);
        Assert.Equal(p.Dara.Id, Assert.Single(cases[counter].Reports).ReporterProfileId);
        Assert.Equal((ReportSubjectKind.Conversation, p.ExchangeId, p.Dara.Id, 2),
            (cases[first].SubjectKind, cases[first].SubjectId, cases[first].SubjectOwnerId, cases[first].Reports.Count));
        Assert.Equal((drill, p.Dara.Id), (cases[other].SubjectId, cases[other].SubjectOwnerId));
        // Niamh lent the rake, so the reported Member is again the other party.
        Assert.Equal((ended, p.Dara.Id), (cases[afterEnd].SubjectId, cases[afterEnd].SubjectOwnerId));

        var queued = Assert.Single(await Moderation(db).GetQueueAsync(aoife, issuer) ?? [], q => q.CaseId == first);
        Assert.Equal(("Conversation about “Ladder”", "Dara"), (queued.SubjectTitle, queued.SubjectOwnerName));

        Assert.True(await Moderation(db).IssueWarningAsync(aoife, issuer, first,
            await ClaimAsync(db, aoife, first), "Harassment"));
        Assert.Equal(p.Dara.Id, (await db.ModerationWarnings.SingleAsync(w => w.CaseId == first)).MemberProfileId);
        Assert.Equal(p.Niamh.Id, (await db.Set<ActivityEntry>().SingleAsync(a =>
            a.TargetId == first && a.Target == ActivityTarget.ReportOutcome)).OwnerId);
        Assert.Equal(ModerationCaseState.Open, (await db.ModerationCases.AsNoTracking().SingleAsync(c => c.Id == counter)).State);
    }

    [Fact]
    public async Task ContentHiddenUntilOpened()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);
        var caseId = await ReportAsync(db, p.Niamh, p.ExchangeId);

        var claimed = await Moderation(db).ClaimCaseAsync(aoife, issuer, caseId);
        var viewed = await Moderation(db).GetCaseDetailAsync(aoife, issuer, caseId, claimed!.ClaimToken);

        Assert.Null(claimed.Conversation);
        Assert.Null(viewed!.Conversation);
        Assert.Empty(viewed.ConversationAccess);
        Assert.Equal("He keeps phoning me late at night", Assert.Single(viewed.Reports).Detail);
        Assert.Empty(await ConversationAuditAsync(db, caseId));
    }

    [Fact]
    public async Task OpeningRequiresCurrentClaimAndUninvolvedModerator()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);
        var caseId = await ReportAsync(db, p.Niamh, p.ExchangeId);
        // Dara also works as a Moderator, under the same identity as his Member profile.
        await Moderation(db).PermissionAsync("sysadmin", p.Dara.Subject, true);
        var profileCase = (await Moderation(db).SubmitReportAsync(p.Niamh.Id, ReportSubjectKind.Profile, p.Ciara.Id,
            ReportReason.SpamOrScam, null)).CaseId!.Value;
        var profileToken = await ClaimAsync(db, aoife, profileCase);

        Assert.Null(await Moderation(db).ClaimCaseAsync(p.Dara.Subject, issuer, caseId));
        Assert.False(await Moderation(db).OpenConversationAsync(aoife, issuer, caseId, Guid.NewGuid()));
        var token = await ClaimAsync(db, aoife, caseId);
        Assert.False(await Moderation(db).OpenConversationAsync(brian, issuer, caseId, token));
        Assert.False(await Moderation(db).OpenConversationAsync(p.Dara.Subject, issuer, caseId, token));
        Assert.False(await Moderation(db).OpenConversationAsync("not-a-moderator", issuer, caseId, token));
        Assert.False(await Moderation(db).OpenConversationAsync(aoife, issuer, caseId, Guid.NewGuid()));
        Assert.False(await Moderation(db).OpenConversationAsync(aoife, issuer, profileCase, profileToken));
        clock.Advance(TimeSpan.FromMinutes(16));
        Assert.False(await Moderation(db).OpenConversationAsync(aoife, issuer, caseId, token));

        Assert.Empty(await ConversationAuditAsync(db, caseId));
        Assert.Empty(await ConversationAuditAsync(db, profileCase));
    }

    [Fact]
    public async Task OpenAndEachViewWriteAudit()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);
        var caseId = await ReportAsync(db, p.Niamh, p.ExchangeId);
        var alertsBefore = await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == p.Dara.Id || a.OwnerId == p.Niamh.Id);
        var token = await ClaimAsync(db, aoife, caseId);

        Assert.True(await Moderation(db).OpenConversationAsync(aoife, issuer, caseId, token));
        Assert.True(await Moderation(db).OpenConversationAsync(aoife, issuer, caseId, token));
        var first = await Moderation(db).GetCaseDetailAsync(aoife, issuer, caseId, token);
        var second = await Moderation(db).GetCaseDetailAsync(aoife, issuer, caseId, token);

        var opened = await db.ModerationAudits.AsNoTracking()
            .SingleAsync(a => a.CaseId == caseId && a.Action == ModerationWorkflow.ConversationOpened);
        Assert.Equal((aoife, p.Dara.Id, p.ExchangeId.ToString(), clock.GetUtcNow()),
            (opened.Actor, opened.TargetProfileId, opened.Detail, opened.At));
        Assert.Equal([(aoife, ModerationWorkflow.ConversationOpened), (aoife, ModerationWorkflow.ConversationViewed),
            (aoife, ModerationWorkflow.ConversationViewed)], await ConversationAuditAsync(db, caseId));
        var transcript = second!.Conversation!;
        Assert.Equal(("Ladder", "Niamh", "Dara", ExchangeState.Negotiating),
            (transcript.ListingTitle, transcript.SeekerName, transcript.SharerName, transcript.State));
        Assert.Equal(["Niamh: Can I collect on Saturday?", "Dara: Saturday works. Ring 087 123 4567."],
            transcript.Messages.Select(m => $"{m.Author}: {m.Body}"));
        var proposal = Assert.Single(transcript.Proposals);
        Assert.Equal(("Niamh", ProposalState.Pending, Today.AddDays(3), (DateOnly?)Today.AddDays(4), "Apple tart"),
            (proposal.ProposedBy, proposal.State, proposal.HandoverOn, proposal.ReturnBy, proposal.InReturn));
        // The access list on the second view shows the open and the first view; the second view is recorded after.
        Assert.Equal([true, false], second.ConversationAccess.Select(a => a.Opened));
        Assert.NotNull(first!.Conversation);
        Assert.Equal(alertsBefore,
            await db.Set<ActivityEntry>().CountAsync(a => a.OwnerId == p.Dara.Id || a.OwnerId == p.Niamh.Id));
    }

    [Fact]
    public async Task AccessIsPerModeratorAndSurvivesReclaim()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);
        var caseId = await ReportAsync(db, p.Niamh, p.ExchangeId);
        var token = await ClaimAsync(db, aoife, caseId);
        await Moderation(db).OpenConversationAsync(aoife, issuer, caseId, token);
        await Moderation(db).ReleaseClaimAsync(aoife, issuer, caseId, token);

        var brianToken = await ClaimAsync(db, brian, caseId);
        var brianView = await Moderation(db).GetCaseDetailAsync(brian, issuer, caseId, brianToken);
        await Moderation(db).ReleaseClaimAsync(brian, issuer, caseId, brianToken);
        var reclaimed = await ClaimAsync(db, aoife, caseId);
        var aoifeView = await Moderation(db).GetCaseDetailAsync(aoife, issuer, caseId, reclaimed);
        // Aoife's earlier token no longer grants a view.
        var stale = await Moderation(db).GetCaseDetailAsync(aoife, issuer, caseId, token);

        Assert.Null(brianView!.Conversation);
        Assert.Equal(aoife, Assert.Single(brianView.ConversationAccess).Actor);
        Assert.NotNull(aoifeView!.Conversation);
        Assert.Null(stale);
        Assert.Equal([(aoife, ModerationWorkflow.ConversationOpened), (aoife, ModerationWorkflow.ConversationViewed)],
            await ConversationAuditAsync(db, caseId));
    }

    [Fact]
    public async Task ConversationCaseSupportsDismissWarnAndEscalate()
    {
        await using var db = database.Open();
        var p = await ConversationAsync(db);
        var dismissCase = await ReportAsync(db, p.Niamh, p.ExchangeId);
        var warnCase = await ReportAsync(db, p.Niamh, await ExchangeAsync(db, p.Dara, p.Niamh, "Drill"));
        var escalateCase = await ReportAsync(db, p.Niamh, await ExchangeAsync(db, p.Dara, p.Niamh, "Rake"));

        Assert.True(await Moderation(db).DismissCaseAsync(aoife, issuer, dismissCase, await ClaimAsync(db, aoife, dismissCase), "Friendly arrangement"));
        Assert.True(await Moderation(db).IssueWarningAsync(aoife, issuer, warnCase, await ClaimAsync(db, aoife, warnCase), "Late-night calls"));
        Assert.True(await Moderation(db).EscalateCaseAsync(aoife, issuer, escalateCase, await ClaimAsync(db, aoife, escalateCase), "Repeated harassment"));
        Assert.True(await Moderation(db).SuspendMemberAsync("admin", issuer, p.Dara.Id, escalateCase, "Harassment of a Member",
            new NoCounterparties()));

        var states = await db.ModerationCases.AsNoTracking()
            .Where(c => c.Id == dismissCase || c.Id == warnCase || c.Id == escalateCase).ToDictionaryAsync(c => c.Id, c => c.State);
        Assert.Equal(ModerationCaseState.Dismissed, states[dismissCase]);
        Assert.Equal(ModerationCaseState.UpheldWarned, states[warnCase]);
        Assert.Equal(ModerationCaseState.UpheldSuspended, states[escalateCase]);
        Assert.Equal(warnCase, (await db.ModerationWarnings.AsNoTracking().SingleAsync(w => w.MemberProfileId == p.Dara.Id)).CaseId);
        Assert.True((await db.Profiles.AsNoTracking().SingleAsync(x => x.Id == p.Dara.Id)).Suspended);
        Assert.Equal(["Your report was reviewed and dismissed.", "Your report was upheld and action was taken.",
                "Your report was upheld and action was taken."],
            await db.Set<ActivityEntry>().AsNoTracking()
                .Where(a => a.OwnerId == p.Niamh.Id && a.Target == ActivityTarget.ReportOutcome)
                .OrderBy(a => a.Id).Select(a => a.Summary!).ToListAsync());
    }
}

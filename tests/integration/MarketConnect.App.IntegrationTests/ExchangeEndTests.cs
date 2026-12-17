using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Abandoning and cancelling exchanges, and the hold they release. Uses the request site's database, so the suite
// starts no extra SQL Server container. Every test seeds its own Members.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062")]
public sealed class ExchangeEndTests(RequestSite site)
{
    private readonly ProfileDatabase database = site.Database;
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // 11:00 UTC on 16 Dec 2026 is 16 Dec in Ireland. Requests ask for 20 to 21 Dec.
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly TermsInput Terms = new(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 21), null, null);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, Listing Ladder, Guid ExchangeId,
        ListingRequest CiarasRequest);

    // Niamh and Ciara both request Dara's ladder, and Dara accepts Niamh's, so Ciara's request waits on the hold.
    private async Task<Seeded> SeedAsync(MarketConnectDbContext db)
    {
        SharingProfile Member(string name) =>
            new() { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var ciara = Member("Ciara");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        db.Profiles.AddRange(dara, niamh, ciara);
        db.Listings.Add(ladder);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var requests = Requests(db);
        async Task<ListingRequest> Request(SharingProfile seeker)
        {
            var submitted = await requests.SubmitAsync(seeker.Id, ladder.Id, ladder.Version,
                new RequestInput("Clearing gutters on a bungalow", Terms.HandoverOn, Terms.ReturnBy, 7));
            return await db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == submitted.RequestId);
        }
        var niamhs = await Request(niamh);
        var ciaras = await Request(ciara);
        var accepted = await requests.AcceptAsync(dara.Id, niamhs.Id, niamhs.Version);
        Assert.Equal(RequestActionOutcome.Done, accepted.Outcome);
        return new Seeded(dara, niamh, ladder, accepted.ExchangeId!.Value, ciaras);
    }

    private RequestWorkflow Requests(MarketConnectDbContext db) => new(db, clock);
    private ExchangeWorkflow Exchanges(MarketConnectDbContext db) => new(db, clock);

    private static Task<Exchange> ExchangeAsync(MarketConnectDbContext db, Guid id) =>
        db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == id);

    private async Task<Guid> VersionAsync(MarketConnectDbContext db, Guid id) => (await ExchangeAsync(db, id)).Version;

    private async Task<TermsProposal> ProposeAsync(MarketConnectDbContext db, SharingProfile by, Guid exchangeId)
    {
        var result = await Exchanges(db).ProposeAsync(by.Id, exchangeId, await VersionAsync(db, exchangeId), Terms);
        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        return await db.TermsProposals.AsNoTracking().SingleAsync(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending);
    }

    private async Task AgreeAsync(MarketConnectDbContext db, Seeded s)
    {
        var proposal = await ProposeAsync(db, s.Niamh, s.ExchangeId);
        Assert.Equal(ExchangeActionOutcome.Done, (await Exchanges(db).RespondAsync(s.Dara.Id, proposal.Id, accept: true)).Outcome);
    }

    private Task<bool> RequestableAsync(MarketConnectDbContext db, Guid listingId) =>
        db.Listings.AsNoTracking().WhereRequestable(Today, db.Exchanges).AnyAsync(l => l.Id == listingId);

    private static Task<List<string?>> EndAlertsAsync(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.OwnerId == owner && a.Target == ActivityTarget.Exchange &&
                        (a.Summary!.Contains(" ended the ") || a.Summary.Contains(" cancelled the ")))
            .Select(a => a.Summary).ToListAsync();

    [Fact, Trait("AC", "AC-5")]
    public async Task AbandonWhileNegotiatingReleasesHoldAndAlerts()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var pending = await ProposeAsync(db, s.Dara, s.ExchangeId);
        Assert.False(await RequestableAsync(db, s.Ladder.Id));
        clock.Advance(TimeSpan.FromHours(1));

        var result = await Exchanges(db).EndAsync(s.Niamh.Id, s.ExchangeId, await VersionAsync(db, s.ExchangeId), null, null);

        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        var exchange = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal((ExchangeState.Abandoned, (DateTimeOffset?)clock.GetUtcNow(), (Guid?)s.Niamh.Id, (ExchangeEndReason?)null, (string?)null),
            (exchange.State, exchange.EndedAt, exchange.EndedById, exchange.EndReason, exchange.EndDetail));
        var withdrawn = await db.TermsProposals.AsNoTracking().SingleAsync(p => p.Id == pending.Id);
        Assert.Equal((ProposalState.Withdrawn, exchange.EndedAt), (withdrawn.State, withdrawn.RespondedAt));
        Assert.Equal(["Niamh ended the negotiation for “Ladder”"], await EndAlertsAsync(db, s.Dara.Id));
        Assert.Empty(await EndAlertsAsync(db, s.Niamh.Id));
        Assert.Null(await Exchanges(db).HoldAsync(s.Ladder.Id));
        Assert.True(await RequestableAsync(db, s.Ladder.Id));
        Assert.False(ExchangeRules.ReviewsPermitted(exchange.State));
    }

    [Theory, Trait("AC", "AC-6")]
    [InlineData(null, null, "Choose a reason for cancelling.")]
    [InlineData((ExchangeEndReason)99, null, "Choose a reason from the list.")]
    [InlineData(ExchangeEndReason.Other, 301, "Keep the detail to 300 characters or fewer.")]
    public async Task CancelRequiresReasonOnceAgreed(ExchangeEndReason? reason, int? detailLength, string error)
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        await AgreeAsync(db, s);
        var before = await ExchangeAsync(db, s.ExchangeId);

        var result = await Exchanges(db).EndAsync(s.Niamh.Id, s.ExchangeId, before.Version, reason,
            detailLength is { } length ? new string('a', length) : null);

        Assert.Equal(ExchangeActionOutcome.Invalid, result.Outcome);
        Assert.Equal([error], result.Errors);
        Assert.Equivalent(before, await ExchangeAsync(db, s.ExchangeId), strict: true);
        Assert.Empty(await EndAlertsAsync(db, s.Dara.Id));
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task CancelReleasesHoldAndAlertsWithReason()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        await AgreeAsync(db, s);
        Assert.NotNull(await Exchanges(db).HoldAsync(s.Ladder.Id));

        var result = await Exchanges(db).EndAsync(s.Niamh.Id, s.ExchangeId, await VersionAsync(db, s.ExchangeId),
            ExchangeEndReason.PlansChanged, "  Job postponed  ");

        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        var exchange = await ExchangeAsync(db, s.ExchangeId);
        Assert.Equal((ExchangeState.Cancelled, (ExchangeEndReason?)ExchangeEndReason.PlansChanged, "Job postponed"),
            (exchange.State, exchange.EndReason, exchange.EndDetail));
        Assert.Equal(["Niamh cancelled the exchange for “Ladder”: Plans changed"], await EndAlertsAsync(db, s.Dara.Id));
        Assert.Null(await Exchanges(db).HoldAsync(s.Ladder.Id));
        Assert.True(await RequestableAsync(db, s.Ladder.Id));
        Assert.Equal(ProposalState.Accepted, (await db.TermsProposals.AsNoTracking().SingleAsync(p => p.ExchangeId == s.ExchangeId)).State);
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-6")]
    public async Task AbandonOnlyBeforeAgreementCancelOnlyAfter()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        // Niamh opens "Abandon negotiation", then Dara agrees terms before she confirms.
        var seenWhileNegotiating = await VersionAsync(db, s.ExchangeId);
        await AgreeAsync(db, s);

        var stale = await Exchanges(db).EndAsync(s.Niamh.Id, s.ExchangeId, seenWhileNegotiating, null, null);

        Assert.Equal(ExchangeActionOutcome.Changed, stale.Outcome);
        Assert.Equal(ExchangeState.Agreed, (await ExchangeAsync(db, s.ExchangeId)).State);

        // A negotiation may be abandoned with a reason, which is kept.
        await using var other = database.Open();
        var t = await SeedAsync(other);
        Assert.Equal(ExchangeActionOutcome.Done, (await Exchanges(other).EndAsync(t.Dara.Id, t.ExchangeId,
            await VersionAsync(other, t.ExchangeId), ExchangeEndReason.CouldNotAgree, null)).Outcome);
        var abandoned = await ExchangeAsync(other, t.ExchangeId);
        Assert.Equal((ExchangeState.Abandoned, (ExchangeEndReason?)ExchangeEndReason.CouldNotAgree),
            (abandoned.State, abandoned.EndReason));
        Assert.Equal(["Dara ended the negotiation for “Ladder”"], await EndAlertsAsync(other, t.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task EndedExchangeRefusesActions()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var exchanges = Exchanges(db);
        await exchanges.EndAsync(s.Niamh.Id, s.ExchangeId, await VersionAsync(db, s.ExchangeId), null, null);
        var version = await VersionAsync(db, s.ExchangeId);

        Assert.All(new[]
        {
            (await exchanges.EndAsync(s.Dara.Id, s.ExchangeId, version, ExchangeEndReason.Other, null)).Outcome,
            (await exchanges.SendMessageAsync(s.Dara.Id, s.ExchangeId, "Still on?")).Outcome,
            (await exchanges.ProposeAsync(s.Dara.Id, s.ExchangeId, version, Terms)).Outcome
        }, o => Assert.Equal(ExchangeActionOutcome.Ended, o));
        Assert.Single(await EndAlertsAsync(db, s.Dara.Id));
        Assert.Empty(await EndAlertsAsync(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task ReleasedListingAllowsAcceptingAnotherRequest()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var requests = Requests(db);
        Assert.Equal(RequestActionOutcome.Held,
            (await requests.AcceptAsync(s.Dara.Id, s.CiarasRequest.Id, s.CiarasRequest.Version)).Outcome);

        await Exchanges(db).EndAsync(s.Dara.Id, s.ExchangeId, await VersionAsync(db, s.ExchangeId), null, null);
        var accepted = await requests.AcceptAsync(s.Dara.Id, s.CiarasRequest.Id, s.CiarasRequest.Version);

        Assert.Equal(RequestActionOutcome.Done, accepted.Outcome);
        var exchanges = await db.Exchanges.AsNoTracking().Where(e => e.ListingId == s.Ladder.Id).ToListAsync();
        Assert.Equal(2, exchanges.Count);
        Assert.Equal(ExchangeState.Negotiating, exchanges.Single(e => e.Id == accepted.ExchangeId).State);
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task PausedListingStaysPausedAfterRelease()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        await AgreeAsync(db, s);
        await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Paused, true));

        await Exchanges(db).EndAsync(s.Niamh.Id, s.ExchangeId, await VersionAsync(db, s.ExchangeId),
            ExchangeEndReason.NoLongerAvailable, null);

        Assert.True(await db.Listings.Where(l => l.Id == s.Ladder.Id).Select(l => l.Paused).SingleAsync());
        Assert.Null(await Exchanges(db).HoldAsync(s.Ladder.Id));
        Assert.False(await RequestableAsync(db, s.Ladder.Id));
    }
}

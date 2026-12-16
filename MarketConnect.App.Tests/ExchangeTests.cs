using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Uses the request site's database rather than its own fixture, so the suite starts no extra SQL Server container.
// Every test seeds its own Members and listing.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062")]
public sealed class ExchangeTests(RequestSite site)
{
    private readonly ProfileDatabase database = site.Database;
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // 11:00 UTC on 16 Dec 2026 is 16 Dec in Ireland.
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Ciara, SharingProfile Eoin,
        Listing Ladder);

    private async Task<Seeded> SeedAsync(MarketConnectDbContext db)
    {
        SharingProfile Member(string name) =>
            new() { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var ciara = Member("Ciara");
        var eoin = Member("Eoin");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        db.Profiles.AddRange(dara, niamh, ciara, eoin);
        db.Listings.Add(ladder);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new Seeded(dara, niamh, ciara, eoin, ladder);
    }

    private RequestWorkflow Requests(MarketConnectDbContext db) => new(db, clock);

    private async Task<ListingRequest> OpenRequestAsync(MarketConnectDbContext db, Seeded s, SharingProfile seeker)
    {
        var result = await Requests(db).SubmitAsync(seeker.Id, s.Ladder.Id, s.Ladder.Version,
            new RequestInput("Clearing gutters on a bungalow", Today.AddDays(4), Today.AddDays(5), 7));
        Assert.Equal(SubmitOutcome.Created, result.Outcome);
        return await RequestAsync(db, result.RequestId!.Value);
    }

    private static Task<ListingRequest> RequestAsync(MarketConnectDbContext db, Guid id) =>
        db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == id);

    private static Task<List<Exchange>> ExchangesFor(MarketConnectDbContext db, Guid listingId) =>
        db.Exchanges.AsNoTracking().Where(e => e.ListingId == listingId).ToListAsync();

    private static Task<List<ActivityEntry>> ExchangeAlertsFor(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.OwnerId == owner && a.Target == ActivityTarget.Exchange).ToListAsync();

    [Fact, Trait("AC", "AC-1")]
    public async Task AcceptOpensNegotiatingExchangeHoldsListingAndAlertsSeeker()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);

        var result = await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version);

        Assert.Equal(RequestActionOutcome.Done, result.Outcome);
        var accepted = await RequestAsync(db, request.Id);
        Assert.Equal(RequestState.Accepted, accepted.State);
        Assert.Equal(clock.GetUtcNow(), accepted.ResolvedAt);
        Assert.NotEqual(request.Version, accepted.Version);

        var exchange = Assert.Single(await ExchangesFor(db, s.Ladder.Id));
        Assert.Equal(result.ExchangeId, exchange.Id);
        Assert.Equal(ExchangeState.Negotiating, exchange.State);
        Assert.Equal((request.Id, s.Niamh.Id, s.Dara.Id), (exchange.RequestId, exchange.SeekerId, exchange.SharerId));
        Assert.Equal(clock.GetUtcNow(), exchange.OpenedAt);

        var seekerAlert = Assert.Single(await ExchangeAlertsFor(db, s.Niamh.Id));
        Assert.False(seekerAlert.Seen);
        Assert.Equal(exchange.Id, seekerAlert.TargetId);
        Assert.Equal("Dara accepted your request for “Ladder”", seekerAlert.Summary);
        var receipt = Assert.Single(await ExchangeAlertsFor(db, s.Dara.Id));
        Assert.True(receipt.Seen);
        Assert.Equal(exchange.Id, receipt.TargetId);
        Assert.Equal("You accepted Niamh’s request for “Ladder”", receipt.Summary);
    }

    [Theory, Trait("AC", "AC-11")]
    [InlineData("declined", RequestActionOutcome.NoLongerActive)]
    [InlineData("closed", RequestActionOutcome.NoLongerActive)]
    [InlineData("accepted", RequestActionOutcome.NoLongerActive)]
    [InlineData("expired", RequestActionOutcome.Expired)]
    public async Task AcceptRefusesResolvedRequests(string condition, RequestActionOutcome expected)
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);
        switch (condition)
        {
            case "declined": await Requests(db).DeclineAsync(s.Dara.Id, request.Id, request.Version); break;
            case "closed":
                await db.ListingRequests.Where(r => r.Id == request.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Closed));
                break;
            case "accepted": await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version); break;
            case "expired": clock.SetUtcNow(request.ExpiresAt); break;
        }
        var current = await RequestAsync(db, request.Id);

        var result = await Requests(db).AcceptAsync(s.Dara.Id, request.Id, current.Version);

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.ExchangeId);
        Assert.Equal(condition == "accepted" ? 1 : 0, (await ExchangesFor(db, s.Ladder.Id)).Count);
        Assert.Equal(condition == "accepted" ? 1 : 0, (await ExchangeAlertsFor(db, s.Niamh.Id)).Count);
    }

    [Theory, Trait("AC", "AC-11")]
    [InlineData("removed")]
    [InlineData("seeker-suspended")]
    [InlineData("sharer-suspended")]
    public async Task AcceptRefusedWhenListingOrPartyGone(string condition)
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);
        if (condition == "removed")
            await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set =>
                set.SetProperty(l => l.ModerationStatus, ListingModerationStatus.ModerationRemoved));
        else
        {
            var suspended = condition == "seeker-suspended" ? s.Niamh.Id : s.Dara.Id;
            await db.Profiles.Where(p => p.Id == suspended).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
        }

        var result = await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version);

        Assert.Equal(RequestActionOutcome.NoLongerActive, result.Outcome);
        Assert.Equal(RequestState.Open, (await RequestAsync(db, request.Id)).State);
        Assert.Empty(await ExchangesFor(db, s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task AcceptAllowedOnPausedListing()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);
        await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Paused, true));

        var result = await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version);

        Assert.Equal(RequestActionOutcome.Done, result.Outcome);
        Assert.Single(await ExchangesFor(db, s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task AcceptRefusedWhileListingHeld()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var niamhs = await OpenRequestAsync(db, s, s.Niamh);
        var ciaras = await OpenRequestAsync(db, s, s.Ciara);
        Assert.Equal(RequestActionOutcome.Done, (await Requests(db).AcceptAsync(s.Dara.Id, niamhs.Id, niamhs.Version)).Outcome);

        var result = await Requests(db).AcceptAsync(s.Dara.Id, ciaras.Id, ciaras.Version);

        Assert.Equal(RequestActionOutcome.Held, result.Outcome);
        Assert.Equal(RequestState.Open, (await RequestAsync(db, ciaras.Id)).State);
        Assert.Single(await ExchangesFor(db, s.Ladder.Id));
        Assert.Empty(await ExchangeAlertsFor(db, s.Ciara.Id));
        Assert.Single(await ExchangeAlertsFor(db, s.Dara.Id));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ConcurrentAcceptancesOpenOneExchange()
    {
        await using var seedDb = database.Open();
        var s = await SeedAsync(seedDb);
        var niamhs = await OpenRequestAsync(seedDb, s, s.Niamh);
        var ciaras = await OpenRequestAsync(seedDb, s, s.Ciara);
        await using var a = database.Open();
        await using var b = database.Open();

        var results = await Task.WhenAll(
            Requests(a).AcceptAsync(s.Dara.Id, niamhs.Id, niamhs.Version),
            Requests(b).AcceptAsync(s.Dara.Id, ciaras.Id, ciaras.Version));

        var done = Assert.Single(results, r => r.Outcome == RequestActionOutcome.Done);
        Assert.Single(results, r => r.Outcome == RequestActionOutcome.Held);
        var exchange = Assert.Single(await ExchangesFor(seedDb, s.Ladder.Id));
        Assert.Equal(done.ExchangeId, exchange.Id);
        Assert.Single(await ExchangeAlertsFor(seedDb, s.Dara.Id));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task OnlySharerCanAccept()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);
        var flow = Requests(db);

        Assert.Equal(RequestActionOutcome.NotFound, (await flow.AcceptAsync(s.Niamh.Id, request.Id, request.Version)).Outcome);
        Assert.Equal(RequestActionOutcome.NotFound, (await flow.AcceptAsync(s.Eoin.Id, request.Id, request.Version)).Outcome);
        Assert.Equal(RequestActionOutcome.NotFound, (await flow.AcceptAsync(s.Dara.Id, Guid.NewGuid(), request.Version)).Outcome);
        Assert.Equal(RequestActionOutcome.Changed, (await flow.AcceptAsync(s.Dara.Id, request.Id, Guid.NewGuid())).Outcome);

        Assert.Equal(RequestState.Open, (await RequestAsync(db, request.Id)).State);
        Assert.Empty(await ExchangesFor(db, s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HeldListingExcludedFromDiscoveryAndNewRequests()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);
        var discovery = new Discovery(db, clock);
        Assert.Contains(await discovery.Nearby(Maynooth, 10, null, "Ladder").Select(x => x.Id).ToListAsync(), id => id == s.Ladder.Id);

        await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version);

        Assert.DoesNotContain(await discovery.Nearby(Maynooth, 10, null, "Ladder").Select(x => x.Id).ToListAsync(),
            id => id == s.Ladder.Id);
        var submit = await Requests(db).SubmitAsync(s.Eoin.Id, s.Ladder.Id, s.Ladder.Version,
            new RequestInput("Painting the back of the house", Today.AddDays(4), Today.AddDays(5), 7));
        Assert.Equal(SubmitOutcome.Unavailable, submit.Outcome);
        Assert.Contains(await discovery.ProfileOffersAsync(s.Dara.Id, default), x => x.Id == s.Ladder.Id);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HeldListingKeepsOtherRequestsOpenThroughSweep()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var niamhs = await OpenRequestAsync(db, s, s.Niamh);
        var ciaras = await OpenRequestAsync(db, s, s.Ciara);
        await Requests(db).AcceptAsync(s.Dara.Id, niamhs.Id, niamhs.Version);

        await Requests(db).SweepAsync();
        Assert.Equal(RequestState.Open, (await RequestAsync(db, ciaras.Id)).State);

        clock.SetUtcNow(ciaras.ExpiresAt.AddHours(-23));
        await Requests(db).SweepAsync();

        var nudged = await RequestAsync(db, ciaras.Id);
        Assert.Equal(RequestState.Open, nudged.State);
        Assert.NotNull(nudged.NudgedAt);
    }

    [Fact]
    public async Task AcceptanceInvalidatesPendingEditAndPreservesUnitAfterRelease()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set
            .SetProperty(l => l.Kind, OfferKind.Produce).SetProperty(l => l.Unit, "kg")
            .SetProperty(l => l.Quantity, 5m).SetProperty(l => l.SpoilBy, Today.AddDays(7)));
        var request = await OpenRequestAsync(db, s, s.Niamh);
        await using var editor = database.Open();
        var stale = await editor.Listings.SingleAsync(l => l.Id == s.Ladder.Id);
        var id = (await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version)).ExchangeId!.Value;
        stale.Unit = "litres";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => editor.SaveChangesAsync());

        var workflow = new ExchangeWorkflow(db, clock);
        var exchange = await workflow.LoadForPartyAsync(s.Dara.Id, id);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ProposeAsync(s.Dara.Id, id, exchange!.Version,
            new TermsInput(Today, null, 3m, null))).Outcome);
        var proposal = Assert.Single((await workflow.HistoryAsync(id)).Proposals);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.RespondAsync(s.Niamh.Id, proposal.Id, true)).Outcome);
        var agreed = await workflow.LoadForPartyAsync(s.Dara.Id, id);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.EndAsync(s.Dara.Id, id, agreed!.Version,
            ExchangeEndReason.PlansChanged, null)).Outcome);
        await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Unit, "litres"));
        Assert.Equal("kg", (await workflow.LoadForPartyAsync(s.Niamh.Id, id))!.ListingUnit);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HoldReportsAgreedReturnDateOnlyWhileActive()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await OpenRequestAsync(db, s, s.Niamh);
        var exchanges = new ExchangeWorkflow(db, clock);
        Assert.Null(await exchanges.HoldAsync(s.Ladder.Id));

        var exchangeId = (await Requests(db).AcceptAsync(s.Dara.Id, request.Id, request.Version)).ExchangeId!.Value;
        Assert.Equal(new ListingHold(null), await exchanges.HoldAsync(s.Ladder.Id));

        var terms = new TermsProposal { ExchangeId = exchangeId, ProposedById = s.Niamh.Id, HandoverOn = Today.AddDays(4),
            ReturnBy = Today.AddDays(5), State = ProposalState.Accepted, CreatedAt = clock.GetUtcNow() };
        db.TermsProposals.Add(terms);
        await db.SaveChangesAsync();
        await db.Exchanges.Where(e => e.Id == exchangeId).ExecuteUpdateAsync(set => set
            .SetProperty(e => e.State, ExchangeState.Agreed).SetProperty(e => e.AgreedProposalId, terms.Id));
        Assert.Equal(new ListingHold(Today.AddDays(5)), await exchanges.HoldAsync(s.Ladder.Id));

        await db.Exchanges.Where(e => e.Id == exchangeId)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.State, ExchangeState.Cancelled));
        Assert.Null(await exchanges.HoldAsync(s.Ladder.Id));
    }
}

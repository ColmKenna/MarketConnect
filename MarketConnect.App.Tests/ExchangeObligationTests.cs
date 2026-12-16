using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Active exchanges as the obligations M2's account deletion must refuse on.
// Uses the request site's database, so the suite starts no extra SQL Server container.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062"), Trait("AC", "AC-8")]
public sealed class ExchangeObligationTests(RequestSite site)
{
    private readonly ProfileDatabase database = site.Database;
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private async Task<SharingProfile[]> MembersAsync(MarketConnectDbContext db, params string[] names)
    {
        var members = names.Select(name => new SharingProfile
            { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name }).ToArray();
        db.Profiles.AddRange(members);
        await db.SaveChangesAsync();
        return members;
    }

    private async Task<Guid> RequestAsync(MarketConnectDbContext db, SharingProfile sharer, SharingProfile seeker, string title)
    {
        var listing = new Listing { Id = Guid.NewGuid(), OwnerId = sharer.Id, Kind = OfferKind.Item, Title = title,
            Description = "Shared with neighbours", PickupId = Maynooth.Id };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var submitted = await new RequestWorkflow(db, clock).SubmitAsync(seeker.Id, listing.Id, listing.Version,
            new RequestInput("Clearing gutters on a bungalow", Today.AddDays(1), Today.AddDays(2), 7));
        return submitted.RequestId!.Value;
    }

    // Each exchange opens a minute after the last, so the expected order is the order they were opened.
    private async Task<Guid> ExchangeAsync(MarketConnectDbContext db, SharingProfile sharer, SharingProfile seeker, string title,
        ExchangeState state = ExchangeState.Negotiating)
    {
        var requestId = await RequestAsync(db, sharer, seeker, title);
        var version = await db.ListingRequests.Where(r => r.Id == requestId).Select(r => r.Version).SingleAsync();
        var exchangeId = (await new RequestWorkflow(db, clock).AcceptAsync(sharer.Id, requestId, version)).ExchangeId!.Value;
        if (state != ExchangeState.Negotiating)
            await db.Exchanges.Where(e => e.Id == exchangeId).ExecuteUpdateAsync(set => set.SetProperty(e => e.State, state));
        clock.Advance(TimeSpan.FromMinutes(1));
        return exchangeId;
    }

    [Fact]
    public async Task ActiveExchangesAreBlockersForBothParties()
    {
        await using var db = database.Open();
        var m = await MembersAsync(db, "Dara", "Niamh");
        var (dara, niamh) = (m[0], m[1]);
        var lending = await ExchangeAsync(db, dara, niamh, "Ladder");
        var borrowing = await ExchangeAsync(db, niamh, dara, "Drill", ExchangeState.Agreed);
        var exchanges = new ExchangeWorkflow(db, clock);

        Assert.Equal([lending, borrowing], (await exchanges.ObligationsForMemberAsync(dara.Id)).Select(o => o.Id));
        Assert.Equal([lending, borrowing], (await exchanges.ObligationsForMemberAsync(niamh.Id)).Select(o => o.Id));
    }

    [Fact]
    public async Task EndedExchangesAndOpenRequestsAreNotBlockers()
    {
        await using var db = database.Open();
        var m = await MembersAsync(db, "Dara", "Niamh", "Ciara");
        var (dara, niamh, ciara) = (m[0], m[1], m[2]);
        await ExchangeAsync(db, dara, niamh, "Ladder", ExchangeState.Abandoned);
        await ExchangeAsync(db, dara, niamh, "Drill", ExchangeState.Cancelled);
        await ExchangeAsync(db, niamh, dara, "Rake", ExchangeState.Closed);
        await RequestAsync(db, dara, ciara, "Wheelbarrow");
        var exchanges = new ExchangeWorkflow(db, clock);

        Assert.Empty(await exchanges.ObligationsForMemberAsync(dara.Id));
        Assert.Empty(await exchanges.ObligationsForMemberAsync(niamh.Id));
        Assert.Empty(await exchanges.ObligationsForMemberAsync(ciara.Id));
        Assert.Empty(await exchanges.ObligationsForMemberAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task BlockerCarriesTitleCounterpartyAndLink()
    {
        await using var db = database.Open();
        var m = await MembersAsync(db, "Dara", "Niamh");
        var (dara, niamh) = (m[0], m[1]);
        var exchangeId = await ExchangeAsync(db, dara, niamh, "Ladder");
        var exchanges = new ExchangeWorkflow(db, clock);

        Assert.Equal(new MemberObligation(ObligationKind.Exchange, exchangeId, "Ladder", "Niamh", $"/Exchanges/Details/{exchangeId}"),
            Assert.Single(await exchanges.ObligationsForMemberAsync(dara.Id)));
        Assert.Equal("Dara", Assert.Single(await exchanges.ObligationsForMemberAsync(niamh.Id)).Counterparty);
    }
}

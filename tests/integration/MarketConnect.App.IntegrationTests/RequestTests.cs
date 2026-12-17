using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0061")]
public sealed class RequestTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // 11:00 UTC on 16 Dec 2026 is 16 Dec in Ireland.
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private static RequestInput Valid(int window = 7) =>
        new("Clearing gutters on a bungalow", Today.AddDays(4), Today.AddDays(5), window);

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, Listing Ladder);

    private async Task<Seeded> SeedAsync(MarketConnectDbContext db, Action<Listing>? configure = null,
        bool ownerSuspended = false, bool seekerSuspended = false)
    {
        var dara = new SharingProfile { Issuer = issuer, Subject = $"dara-{Guid.NewGuid():N}", ProfileName = "Dara",
            Suspended = ownerSuspended };
        var niamh = new SharingProfile { Issuer = issuer, Subject = $"niamh-{Guid.NewGuid():N}", ProfileName = "Niamh",
            Suspended = seekerSuspended };
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        configure?.Invoke(ladder);
        db.Profiles.AddRange(dara, niamh);
        db.Listings.Add(ladder);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new Seeded(dara, niamh, ladder);
    }

    private RequestWorkflow Flow(MarketConnectDbContext db) => new(db, clock);

    private static Task<List<ActivityEntry>> AlertsFor(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking().Where(a => a.OwnerId == owner).ToListAsync();

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-4")]
    public async Task SubmitCreatesOpenRequestAndBothAlerts()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);

        var result = await Flow(db).SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid(window: 14));

        Assert.Equal(SubmitOutcome.Created, result.Outcome);
        var request = await db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == result.RequestId);
        Assert.Equal(RequestState.Open, request.State);
        Assert.Equal(s.Dara.Id, request.SharerId);
        Assert.Equal(clock.GetUtcNow().AddDays(14), request.ExpiresAt);
        Assert.Equal(s.Ladder.Version, request.ListingVersion);
        Assert.Equal("Clearing gutters on a bungalow", request.Purpose);

        var sharerAlert = Assert.Single(await AlertsFor(db, s.Dara.Id));
        Assert.False(sharerAlert.Seen);
        Assert.Equal(ActivityTarget.Request, sharerAlert.Target);
        Assert.Equal(request.Id, sharerAlert.TargetId);
        Assert.Equal("New request for “Ladder” from Niamh", sharerAlert.Summary);

        var seekerAlert = Assert.Single(await AlertsFor(db, s.Niamh.Id));
        Assert.True(seekerAlert.Seen);
        Assert.Equal(request.Id, seekerAlert.TargetId);
        Assert.Equal("Request sent for “Ladder”", seekerAlert.Summary);
    }

    [Theory, Trait("AC", "AC-11")]
    [InlineData("paused")]
    [InlineData("expired")]
    [InlineData("removed")]
    [InlineData("soft-removed")]
    [InlineData("suspension-hidden")]
    [InlineData("owner-suspended")]
    [InlineData("unknown")]
    public async Task SubmitRejectsUnrequestableListings(string condition)
    {
        await using var db = database.Open();
        var s = await SeedAsync(db, listing =>
        {
            switch (condition)
            {
                case "paused": listing.Paused = true; break;
                case "expired": listing.Kind = OfferKind.Produce; listing.SpoilBy = Today.AddDays(-1); break;
                case "removed": listing.ModerationStatus = ListingModerationStatus.ModerationRemoved; break;
                case "soft-removed": listing.ModerationStatus = ListingModerationStatus.SoftRemoved; break;
                case "suspension-hidden": listing.SuspensionHidden = true; break;
            }
        }, ownerSuspended: condition == "owner-suspended");
        var listingId = condition == "unknown" ? Guid.NewGuid() : s.Ladder.Id;

        var result = await Flow(db).SubmitAsync(s.Niamh.Id, listingId, s.Ladder.Version, Valid());

        Assert.Equal(SubmitOutcome.Unavailable, result.Outcome);
        Assert.False(await db.ListingRequests.AnyAsync(r => r.SeekerId == s.Niamh.Id));
        Assert.Empty(await AlertsFor(db, s.Dara.Id));
        Assert.Empty(await AlertsFor(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task SubmitRejectsChangedVersion()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var composedAgainst = s.Ladder.Version;
        await db.Listings.Where(l => l.Id == s.Ladder.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(l => l.Description, "Now with a stabiliser bar")
                .SetProperty(l => l.Version, Guid.NewGuid()));

        var result = await Flow(db).SubmitAsync(s.Niamh.Id, s.Ladder.Id, composedAgainst, Valid());

        Assert.Equal(SubmitOutcome.Changed, result.Outcome);
        Assert.False(await db.ListingRequests.AnyAsync(r => r.SeekerId == s.Niamh.Id));
        Assert.Empty(await AlertsFor(db, s.Dara.Id));
    }

    public static TheoryData<string, RequestInput, string?> ValidationCases => new()
    {
        { "purpose too short", Valid() with { Purpose = "  Gutters " }, "at least 10 characters" },
        { "purpose too long", Valid() with { Purpose = new string('a', 501) }, "500 characters or fewer" },
        { "purpose has email", Valid() with { Purpose = "Mail me at niamh@example.com please" }, "Remove email addresses" },
        { "purpose has phone", Valid() with { Purpose = "Ring me on 087 123 4567 any time" }, "Remove email addresses" },
        { "no start", Valid() with { From = null }, "Choose a start date." },
        { "start yesterday", Valid() with { From = Today.AddDays(-1), Until = null }, "today or a later" },
        { "start beyond 90 days", Valid() with { From = Today.AddDays(91), Until = null }, "within the next 90 days" },
        { "end before start", Valid() with { Until = Today.AddDays(3) }, "on or after the start date" },
        { "window not offered", Valid(window: 5), "3, 7, 14, 30 days" },
        { "purpose exactly 10", Valid() with { Purpose = new string('a', 10) }, null },
        { "purpose exactly 500", Valid() with { Purpose = new string('a', 500) }, null },
        { "start today", Valid() with { From = Today, Until = null }, null },
        { "start at 90 days", Valid() with { From = Today.AddDays(90), Until = null }, null },
        { "end equals start", Valid() with { Until = Today.AddDays(4) }, null },
        { "window 30", Valid(window: 30), null },
    };

    [Theory, Trait("AC", "AC-3"), Trait("AC", "AC-4")]
    [MemberData(nameof(ValidationCases))]
    public void SubmitValidatesPurposeTimingAndWindow(string scenario, RequestInput input, string? expectedError)
    {
        var errors = RequestWorkflow.Validate(input, Today);

        if (expectedError == null) Assert.True(errors.Count == 0, $"{scenario}: {string.Join(" ", errors)}");
        else Assert.Contains(errors, e => e.Contains(expectedError, StringComparison.Ordinal));
    }

    [Fact, Trait("AC", "AC-3")]
    public async Task InvalidSubmissionCreatesNothing()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);

        var result = await Flow(db).SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid(window: 5));

        Assert.Equal(SubmitOutcome.Invalid, result.Outcome);
        Assert.NotEmpty(result.Errors);
        Assert.False(await db.ListingRequests.AnyAsync(r => r.SeekerId == s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task SubmitRejectsOwnerAndSuspendedSeeker()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db, seekerSuspended: true);
        var flow = Flow(db);

        Assert.Equal(SubmitOutcome.Ineligible,
            (await flow.SubmitAsync(s.Dara.Id, s.Ladder.Id, s.Ladder.Version, Valid())).Outcome);
        Assert.Equal(SubmitOutcome.Ineligible,
            (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).Outcome);
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task DuplicateOpenRequestReturnsExisting()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var flow = Flow(db);
        var first = await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid());

        var second = await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid());
        Assert.Equal(SubmitOutcome.Duplicate, second.Outcome);
        Assert.Equal(first.RequestId, second.RequestId);

        // Once the first request is resolved, the Seeker may ask again.
        await db.ListingRequests.Where(r => r.Id == first.RequestId)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Declined));
        var third = await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid());
        Assert.Equal(SubmitOutcome.Created, third.Outcome);
        Assert.NotEqual(first.RequestId, third.RequestId);
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task ConcurrentSubmissionsCreateOneOpenRequest()
    {
        await using var seedDb = database.Open();
        var s = await SeedAsync(seedDb);
        await using var a = database.Open();
        await using var b = database.Open();

        var results = await Task.WhenAll(
            Flow(a).SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid()),
            Flow(b).SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid()));

        Assert.Single(results, r => r.Outcome == SubmitOutcome.Created);
        var duplicate = Assert.Single(results, r => r.Outcome == SubmitOutcome.Duplicate);
        var request = await seedDb.ListingRequests.AsNoTracking().SingleAsync(r => r.ListingId == s.Ladder.Id);
        Assert.Equal(request.Id, duplicate.RequestId);
        Assert.Single(await AlertsFor(seedDb, s.Dara.Id));
        Assert.Single(await AlertsFor(seedDb, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task LoadForPartyReturnsOnlyToParties()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var outsider = new SharingProfile { Issuer = issuer, Subject = $"eoin-{Guid.NewGuid():N}", ProfileName = "Eoin" };
        db.Profiles.Add(outsider);
        await db.SaveChangesAsync();
        var flow = Flow(db);
        var id = (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId!.Value;

        var forSeeker = await flow.LoadForPartyAsync(s.Niamh.Id, id);
        var forSharer = await flow.LoadForPartyAsync(s.Dara.Id, id);

        Assert.NotNull(forSeeker);
        Assert.Equal("Ladder", forSeeker.ListingTitle);
        Assert.Equal("Niamh", forSeeker.SeekerName);
        Assert.Equal("Dara", forSeeker.SharerName);
        Assert.Equal(forSeeker, forSharer);
        Assert.Null(await flow.LoadForPartyAsync(outsider.Id, id));
    }

    [Fact, Trait("AC", "AC-3")]
    public async Task ListForMemberSplitsReceivedAndSent()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var flow = Flow(db);
        var declined = (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId;
        await db.ListingRequests.Where(r => r.Id == declined)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Declined));
        clock.Advance(TimeSpan.FromMinutes(5));
        var open = (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId;

        var dara = await flow.ListForMemberAsync(s.Dara.Id);
        var niamh = await flow.ListForMemberAsync(s.Niamh.Id);

        Assert.Equal([open, declined], dara.Received.Select(r => (Guid?)r.Id));
        Assert.Empty(dara.Sent);
        Assert.Equal([open, declined], niamh.Sent.Select(r => (Guid?)r.Id));
        Assert.Empty(niamh.Received);
    }

    private async Task<SharingProfile> MemberAsync(MarketConnectDbContext db, string name)
    {
        var member = new SharingProfile { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        db.Profiles.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private static Task<ListingRequest> RequestAsync(MarketConnectDbContext db, Guid? id) =>
        db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == id);

    [Fact, Trait("AC", "AC-7")]
    public async Task DeclineBySharerAlertsSeekerAndKeepsListingDiscoverable()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var flow = Flow(db);
        var submitted = await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid());
        var open = await RequestAsync(db, submitted.RequestId);
        clock.Advance(TimeSpan.FromHours(2));

        var outcome = await flow.DeclineAsync(s.Dara.Id, open.Id, open.Version);

        Assert.Equal(RequestActionOutcome.Done, outcome);
        var declined = await RequestAsync(db, open.Id);
        Assert.Equal(RequestState.Declined, declined.State);
        Assert.Equal(clock.GetUtcNow(), declined.ResolvedAt);
        Assert.NotEqual(open.Version, declined.Version);

        var alert = Assert.Single(await AlertsFor(db, s.Niamh.Id), a => !a.Seen);
        Assert.Equal(ActivityTarget.Request, alert.Target);
        Assert.Equal(open.Id, alert.TargetId);
        Assert.Equal("Your request for “Ladder” was declined", alert.Summary);
        // Only the receipt and the new-request alert from submission: declining sends the Sharer nothing.
        Assert.Single(await AlertsFor(db, s.Dara.Id));

        var listing = await db.Listings.AsNoTracking().WhereCurrent(Today).SingleAsync(l => l.Id == s.Ladder.Id);
        Assert.False(listing.Paused);
        Assert.Equal(s.Ladder.Version, listing.Version);
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task OnlySharerCanDecline()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var outsider = await MemberAsync(db, "Eoin");
        var flow = Flow(db);
        var open = await RequestAsync(db, (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId);

        Assert.Equal(RequestActionOutcome.NotFound, await flow.DeclineAsync(s.Niamh.Id, open.Id, open.Version));
        Assert.Equal(RequestActionOutcome.NotFound, await flow.DeclineAsync(outsider.Id, open.Id, open.Version));
        Assert.Equal(RequestActionOutcome.NotFound, await flow.DeclineAsync(s.Dara.Id, Guid.NewGuid(), open.Version));

        Assert.Equivalent(open, await RequestAsync(db, open.Id), strict: true);
        Assert.DoesNotContain(await AlertsFor(db, s.Niamh.Id), a => !a.Seen);
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task DeclineLeavesOtherRequestsOpen()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var ciara = await MemberAsync(db, "Ciara");
        var flow = Flow(db);
        var niamhs = await RequestAsync(db, (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId);
        var ciaras = await RequestAsync(db, (await flow.SubmitAsync(ciara.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId);

        Assert.Equal(RequestActionOutcome.Done, await flow.DeclineAsync(s.Dara.Id, niamhs.Id, niamhs.Version));

        Assert.Equivalent(ciaras, await RequestAsync(db, ciaras.Id), strict: true);
        Assert.DoesNotContain(await AlertsFor(db, ciara.Id), a => !a.Seen);
    }

    public static TheoryData<string, RequestActionOutcome> UnresolvableDeclines => new()
    {
        { "expiry time passed before the clock ran", RequestActionOutcome.Expired },
        { "expired", RequestActionOutcome.Expired },
        { "declined", RequestActionOutcome.NoLongerActive },
        { "closed", RequestActionOutcome.NoLongerActive },
        { "changed since the Sharer opened it", RequestActionOutcome.Changed },
    };

    [Theory, Trait("AC", "AC-7"), Trait("AC", "AC-8")]
    [MemberData(nameof(UnresolvableDeclines))]
    public async Task DeclineRejectsResolvedOrChangedRequests(string scenario, RequestActionOutcome expected)
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var flow = Flow(db);
        var open = await RequestAsync(db, (await flow.SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid(window: 3))).RequestId);
        var reviewed = open.Version;
        switch (scenario)
        {
            case "expiry time passed before the clock ran": clock.Advance(TimeSpan.FromDays(3)); break;
            case "changed since the Sharer opened it": reviewed = Guid.NewGuid(); break;
            default:
                var state = scenario switch
                {
                    "expired" => RequestState.Expired,
                    "declined" => RequestState.Declined,
                    _ => RequestState.Closed
                };
                await db.ListingRequests.Where(r => r.Id == open.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, state));
                break;
        }
        var before = await RequestAsync(db, open.Id);

        Assert.Equal(expected, await flow.DeclineAsync(s.Dara.Id, open.Id, reviewed));

        Assert.Equivalent(before, await RequestAsync(db, open.Id), strict: true);
        Assert.DoesNotContain(await AlertsFor(db, s.Niamh.Id), a => !a.Seen);
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task ConcurrentDeclinesSendOneAlert()
    {
        await using var seedDb = database.Open();
        var s = await SeedAsync(seedDb);
        var open = await RequestAsync(seedDb,
            (await Flow(seedDb).SubmitAsync(s.Niamh.Id, s.Ladder.Id, s.Ladder.Version, Valid())).RequestId);
        await using var a = database.Open();
        await using var b = database.Open();

        var outcomes = await Task.WhenAll(
            Flow(a).DeclineAsync(s.Dara.Id, open.Id, open.Version),
            Flow(b).DeclineAsync(s.Dara.Id, open.Id, open.Version));

        Assert.Single(outcomes, o => o == RequestActionOutcome.Done);
        Assert.Single(outcomes, o => o == RequestActionOutcome.NoLongerActive);
        Assert.Single(await AlertsFor(seedDb, s.Niamh.Id), x => !x.Seen);
    }
}

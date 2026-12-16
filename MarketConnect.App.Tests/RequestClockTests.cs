using System.Collections.Concurrent;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Irish time is UTC in December, so these timestamps read the same in both.
[Trait("Story", "US-0061")]
public sealed class RequestClockTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private const string Nudge = "Your request for “Ladder” expires within 24 hours. Keep it open?";
    private const string Expiry = "Your request for “Ladder” expired without a response";
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    private readonly FakeTimeProvider clock = new(At(20, 9, 0));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private static DateTimeOffset At(int day, int hour, int minute, int month = 12, int year = 2026) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Eoin, Listing Ladder);

    private async Task<Seeded> SeedAsync(MarketConnectDbContext db)
    {
        SharingProfile Member(string name) =>
            new() { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var eoin = Member("Eoin");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        db.Profiles.AddRange(dara, niamh, eoin);
        db.Listings.Add(ladder);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new Seeded(dara, niamh, eoin, ladder);
    }

    private RequestWorkflow Flow(MarketConnectDbContext db) => new(db, clock);

    private async Task<ListingRequest> SubmitAsync(MarketConnectDbContext db, Seeded s, SharingProfile seeker, int window = 7)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var result = await Flow(db).SubmitAsync(seeker.Id, s.Ladder.Id, s.Ladder.Version,
            new RequestInput("Clearing gutters on a bungalow", today.AddDays(1), null, window));
        Assert.Equal(SubmitOutcome.Created, result.Outcome);
        return await RequestAsync(db, result.RequestId!.Value);
    }

    private static Task<ListingRequest> RequestAsync(MarketConnectDbContext db, Guid id) =>
        db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == id);

    // The receipt from submitting is seen, so unseen alerts are the ones the clock and the Sharer send.
    private static Task<List<string?>> UnseenFor(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking().Where(a => a.OwnerId == owner && !a.Seen)
            .OrderBy(a => a.Id).Select(a => a.Summary).ToListAsync();

    private async Task SweepAtAsync(MarketConnectDbContext db, DateTimeOffset at)
    {
        clock.SetUtcNow(at);
        await Flow(db).SweepAsync();
    }

    [Fact, Trait("AC", "AC-5")]
    public async Task NudgeOnceAt24HoursLeft()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        Assert.Equal(At(27, 9, 0), request.ExpiresAt);

        await SweepAtAsync(db, At(26, 8, 59));
        Assert.Empty(await UnseenFor(db, s.Niamh.Id));

        await SweepAtAsync(db, At(26, 9, 0));
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
        var nudged = await RequestAsync(db, request.Id);
        Assert.Equal(At(26, 9, 0), nudged.NudgedAt);
        Assert.Equal(request.Version, nudged.Version);

        await SweepAtAsync(db, At(26, 9, 1));
        await SweepAtAsync(db, At(26, 15, 0));
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(RequestState.Open, (await RequestAsync(db, request.Id)).State);
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-12")]
    public async Task KeepOpenExtendsSevenDaysOnlyWithinWindowAndOnlyBySeeker()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        var flow = Flow(db);

        clock.SetUtcNow(At(26, 8, 59));
        Assert.Equal(RequestActionOutcome.TooEarly, await flow.KeepOpenAsync(s.Niamh.Id, request.Id, request.Version));
        Assert.Equivalent(request, await RequestAsync(db, request.Id), strict: true);

        await SweepAtAsync(db, At(26, 9, 0));
        Assert.Equal(RequestActionOutcome.NotFound, await flow.KeepOpenAsync(s.Dara.Id, request.Id, request.Version));
        Assert.Equal(RequestActionOutcome.NotFound, await flow.KeepOpenAsync(s.Eoin.Id, request.Id, request.Version));
        Assert.Equal(RequestActionOutcome.Done, await flow.KeepOpenAsync(s.Niamh.Id, request.Id, request.Version));

        var kept = await RequestAsync(db, request.Id);
        Assert.Equal(At(3, 9, 0, month: 1, year: 2027), kept.ExpiresAt);
        Assert.Null(kept.NudgedAt);
        Assert.Equal(1, kept.Extensions);
        Assert.Equal(RequestState.Open, kept.State);
        Assert.NotEqual(request.Version, kept.Version);
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(["New request for “Ladder” from Niamh"], await UnseenFor(db, s.Dara.Id));

        // The page the Seeker kept open from is now stale, so a second click changes nothing.
        Assert.Equal(RequestActionOutcome.TooEarly, await flow.KeepOpenAsync(s.Niamh.Id, request.Id, request.Version));
    }

    [Fact, Trait("AC", "AC-5")]
    public async Task NudgeRepeatsNextCycle()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        await SweepAtAsync(db, At(26, 9, 0));
        Assert.Equal(RequestActionOutcome.Done, await Flow(db).KeepOpenAsync(s.Niamh.Id, request.Id, request.Version));

        await SweepAtAsync(db, At(2, 8, 59, month: 1, year: 2027));
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));

        await SweepAtAsync(db, At(2, 9, 0, month: 1, year: 2027));
        Assert.Equal([Nudge, Nudge], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(At(2, 9, 0, month: 1, year: 2027), (await RequestAsync(db, request.Id)).NudgedAt);
    }

    [Fact, Trait("AC", "AC-8")]
    public async Task ExpireOnceAfterWindow()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        await SweepAtAsync(db, At(26, 9, 0));

        await SweepAtAsync(db, At(27, 8, 59));
        Assert.Equal(RequestState.Open, (await RequestAsync(db, request.Id)).State);

        await SweepAtAsync(db, At(27, 9, 0));
        var expired = await RequestAsync(db, request.Id);
        Assert.Equal(RequestState.Expired, expired.State);
        Assert.Equal(At(27, 9, 0), expired.ResolvedAt);
        Assert.NotEqual(request.Version, expired.Version);
        Assert.Equal([Nudge, Expiry], await UnseenFor(db, s.Niamh.Id));

        await SweepAtAsync(db, At(27, 9, 1));
        Assert.Equal([Nudge, Expiry], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(["New request for “Ladder” from Niamh"], await UnseenFor(db, s.Dara.Id));
    }

    [Fact, Trait("AC", "AC-8")]
    public async Task DeclineAndKeepOpenAfterExpiryRejected()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        var flow = Flow(db);

        // At the expiry time, before the clock has run.
        clock.SetUtcNow(At(27, 9, 0));
        Assert.Equal(RequestActionOutcome.Expired, await flow.DeclineAsync(s.Dara.Id, request.Id, request.Version));
        Assert.Equal(RequestActionOutcome.Expired, await flow.KeepOpenAsync(s.Niamh.Id, request.Id, request.Version));
        Assert.Equal(RequestState.Open, (await RequestAsync(db, request.Id)).State);

        await SweepAtAsync(db, At(27, 9, 0));
        var expired = await RequestAsync(db, request.Id);
        Assert.Equal(RequestActionOutcome.Expired, await flow.DeclineAsync(s.Dara.Id, request.Id, expired.Version));
        Assert.Equal(RequestActionOutcome.Expired, await flow.KeepOpenAsync(s.Niamh.Id, request.Id, expired.Version));
        Assert.Equal(RequestState.Expired, (await RequestAsync(db, request.Id)).State);
    }

    [Fact, Trait("AC", "AC-8")]
    public async Task LateSweepExpiresWithoutNudging()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);

        await SweepAtAsync(db, At(27, 10, 0));

        var expired = await RequestAsync(db, request.Id);
        Assert.Equal(RequestState.Expired, expired.State);
        Assert.Null(expired.NudgedAt);
        Assert.Equal([Expiry], await UnseenFor(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-8"), Trait("AC", "AC-14")]
    public async Task ConcurrentSweepsSendNoDuplicateAlerts()
    {
        await using var seedDb = database.Open();
        var s = await SeedAsync(seedDb);
        await SubmitAsync(seedDb, s, s.Niamh);
        await using var a = database.Open();
        await using var b = database.Open();

        clock.SetUtcNow(At(26, 9, 0));
        await Task.WhenAll(Flow(a).SweepAsync(), Flow(b).SweepAsync());
        Assert.Equal([Nudge], await UnseenFor(seedDb, s.Niamh.Id));

        clock.SetUtcNow(At(27, 9, 0));
        await Task.WhenAll(Flow(a).SweepAsync(), Flow(b).SweepAsync());
        Assert.Equal([Nudge, Expiry], await UnseenFor(seedDb, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-4"), Trait("AC", "AC-5")]
    public async Task CustomWindowSetsExpiryAndNudge()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh, window: 3);
        Assert.Equal(At(23, 9, 0), request.ExpiresAt);

        await SweepAtAsync(db, At(22, 8, 59));
        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
        await SweepAtAsync(db, At(22, 9, 0));
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-8")]
    public async Task SweepLeavesResolvedRequestsAlone()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var declined = await SubmitAsync(db, s, s.Niamh);
        var closed = await SubmitAsync(db, s, s.Eoin);
        await db.ListingRequests.Where(r => r.Id == declined.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Declined));
        await db.ListingRequests.Where(r => r.Id == closed.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Closed));
        var before = await db.ListingRequests.AsNoTracking().Where(r => r.ListingId == s.Ladder.Id).OrderBy(r => r.Id).ToListAsync();

        await SweepAtAsync(db, At(26, 9, 0));
        await SweepAtAsync(db, At(28, 9, 0));

        Assert.Equivalent(before, await db.ListingRequests.AsNoTracking().Where(r => r.ListingId == s.Ladder.Id)
            .OrderBy(r => r.Id).ToListAsync(), strict: true);
        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
        Assert.Empty(await UnseenFor(db, s.Eoin.Id));
    }

    // Fails the save that touches one request, once, as a storage outage part-way through a run would.
    private sealed class FailOnce(Guid requestId) : SaveChangesInterceptor
    {
        public bool Armed { get; set; } = true;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<ListingRequest>().Any(e => e.Entity.Id == requestId))
            {
                Armed = false;
                throw new DbUpdateException("Injected failure");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task FailedSweepIsRetriedWithoutDuplicates()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var niamhs = await SubmitAsync(db, s, s.Niamh);
        clock.Advance(TimeSpan.FromMinutes(1));
        var eoins = await SubmitAsync(db, s, s.Eoin);
        var failure = new FailOnce(eoins.Id);
        await using var failing = new MarketConnectDbContext(new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(failure).Options);
        clock.SetUtcNow(At(26, 9, 1));

        await Assert.ThrowsAsync<DbUpdateException>(() => Flow(failing).SweepAsync());
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
        Assert.Empty(await UnseenFor(db, s.Eoin.Id));
        Assert.Null((await RequestAsync(db, eoins.Id)).NudgedAt);

        await Flow(failing).SweepAsync();
        Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal([Nudge], await UnseenFor(db, s.Eoin.Id));
        Assert.Equal(At(26, 9, 1), (await RequestAsync(db, niamhs.Id)).NudgedAt);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public ConcurrentQueue<(LogLevel Level, Exception? Error)> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Enqueue((logLevel, exception));
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("The request clock did not reach the expected state.");
            await Task.Delay(50);
        }
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task ClockLogsAFailedRunAndRecoversNextMinute()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        clock.SetUtcNow(At(26, 9, 0));
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailOnce(request.Id)).Options;
        await using var services = new ServiceCollection()
            .AddScoped(_ => new MarketConnectDbContext(options))
            .AddScoped(provider => new RequestWorkflow(provider.GetRequiredService<MarketConnectDbContext>(), clock))
            .BuildServiceProvider();
        var log = new CapturingLogger<RequestClock>();
        using var requestClock = new RequestClock(services.GetRequiredService<IServiceScopeFactory>(), clock, log);

        await requestClock.StartAsync(CancellationToken.None);
        try
        {
            // The first run starts at once and fails on the injected save.
            await EventuallyAsync(() => Task.FromResult(!log.Entries.IsEmpty));
            var (level, error) = Assert.Single(log.Entries);
            Assert.Equal(LogLevel.Error, level);
            Assert.IsType<DbUpdateException>(error);
            Assert.Empty(await UnseenFor(db, s.Niamh.Id));

            clock.Advance(TimeSpan.FromMinutes(1));
            await EventuallyAsync(async () => (await UnseenFor(db, s.Niamh.Id)).Count > 0);
            Assert.Equal([Nudge], await UnseenFor(db, s.Niamh.Id));
            Assert.Single(log.Entries);
        }
        finally
        {
            await requestClock.StopAsync(CancellationToken.None);
        }
    }

    private const string Inactive = "Your request for “Ladder” is no longer active";

    [Theory, Trait("AC", "AC-13")]
    [InlineData("removed")]
    [InlineData("soft-removed")]
    [InlineData("suspension-hidden")]
    [InlineData("expired")]
    [InlineData("sharer suspended")]
    public async Task SweepClosesRequestsForUnrequestableListings(string condition)
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        var listing = db.Listings.Where(l => l.Id == s.Ladder.Id);
        switch (condition)
        {
            case "removed":
                await listing.ExecuteUpdateAsync(set => set.SetProperty(l => l.ModerationStatus, ListingModerationStatus.ModerationRemoved));
                break;
            case "soft-removed":
                await listing.ExecuteUpdateAsync(set => set.SetProperty(l => l.ModerationStatus, ListingModerationStatus.SoftRemoved));
                break;
            case "suspension-hidden":
                await listing.ExecuteUpdateAsync(set => set.SetProperty(l => l.SuspensionHidden, true));
                break;
            case "expired":
                await listing.ExecuteUpdateAsync(set => set.SetProperty(l => l.Kind, OfferKind.Produce)
                    .SetProperty(l => l.SpoilBy, new DateOnly(2026, 12, 20)));
                clock.SetUtcNow(At(21, 0, 30));
                break;
            default:
                await db.Profiles.Where(p => p.Id == s.Dara.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
                break;
        }

        await Flow(db).SweepAsync();
        await Flow(db).SweepAsync();

        var closed = await RequestAsync(db, request.Id);
        Assert.Equal(RequestState.Closed, closed.State);
        Assert.Equal(condition == "sharer suspended" ? RequestCloseCause.SharerSuspended : RequestCloseCause.ListingUnavailable,
            closed.CloseCause);
        Assert.Equal(clock.GetUtcNow(), closed.ResolvedAt);
        Assert.NotEqual(request.Version, closed.Version);
        Assert.Equal([Inactive], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(["New request for “Ladder” from Niamh"], await UnseenFor(db, s.Dara.Id));
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task PausedListingKeepsRequestsOpen()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Paused, true));

        await SweepAtAsync(db, At(21, 9, 0));

        Assert.Equivalent(request, await RequestAsync(db, request.Id), strict: true);
        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task SweepClosesASuspendedSeekersRequestAndTellsOnlyTheSharer()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        await db.Profiles.Where(p => p.Id == s.Niamh.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));

        await Flow(db).SweepAsync();

        var closed = await RequestAsync(db, request.Id);
        Assert.Equal(RequestState.Closed, closed.State);
        Assert.Equal(RequestCloseCause.SeekerSuspended, closed.CloseCause);
        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(["New request for “Ladder” from Niamh", "A request for “Ladder” is no longer active"],
            await UnseenFor(db, s.Dara.Id));
    }

    private async Task<Listing> MowerOwnedByAsync(MarketConnectDbContext db, SharingProfile owner)
    {
        var mower = new Listing { Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Item, Title = "Mower",
            Description = "Petrol lawnmower", PickupId = Maynooth.Id };
        db.Listings.Add(mower);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return mower;
    }

    private async Task<bool> SuspendAsync(MarketConnectDbContext db, SharingProfile member, ICounterpartySuspensionNotifier notifier) =>
        await new ModerationWorkflow(db, clock).SuspendMemberAsync("staff-admin", issuer, member.Id, null, "Repeated harassment",
            notifier);

    private RequestSuspensionNotifier Notifier(MarketConnectDbContext db, CapturingLogger<RequestSuspensionNotifier>? log = null) =>
        new(Flow(db), log ?? new CapturingLogger<RequestSuspensionNotifier>());

    [Fact, Trait("AC", "AC-13")]
    public async Task SuspensionNotifierClosesSeekerAndSharerRequests()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var asSeeker = await SubmitAsync(db, s, s.Niamh);
        var mower = await MowerOwnedByAsync(db, s.Niamh);
        var asSharer = await RequestAsync(db, (await Flow(db).SubmitAsync(s.Eoin.Id, mower.Id, mower.Version,
            new RequestInput("Cutting the back lawn", new DateOnly(2026, 12, 21), null, 7))).RequestId!.Value);
        var unrelated = await SubmitAsync(db, s, s.Eoin);

        Assert.True(await SuspendAsync(db, s.Niamh, Notifier(db)));

        Assert.Equal(RequestCloseCause.SeekerSuspended, (await RequestAsync(db, asSeeker.Id)).CloseCause);
        Assert.Equal(RequestCloseCause.SharerSuspended, (await RequestAsync(db, asSharer.Id)).CloseCause);
        Assert.Equal(RequestState.Open, (await RequestAsync(db, unrelated.Id)).State);
        Assert.Equal(["New request for “Ladder” from Niamh", "New request for “Ladder” from Eoin",
            "A request for “Ladder” is no longer active"], await UnseenFor(db, s.Dara.Id));
        Assert.Equal(["Your request for “Mower” is no longer active"], await UnseenFor(db, s.Eoin.Id));
        Assert.DoesNotContain(await UnseenFor(db, s.Niamh.Id), a => a!.Contains("no longer active", StringComparison.Ordinal));
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task NotifierAndSweepCloseOnce()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        Assert.True(await SuspendAsync(db, s.Dara, Notifier(db)));
        var closed = await RequestAsync(db, request.Id);

        await Flow(db).SweepAsync();
        await Notifier(db).NotifyAsync(s.Dara.Id, Guid.NewGuid(), CancellationToken.None);

        Assert.Equivalent(closed, await RequestAsync(db, request.Id), strict: true);
        Assert.Equal([Inactive], await UnseenFor(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task NotifierClosesNothingForAMemberWhoIsNotSuspended()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);

        await Notifier(db).NotifyAsync(s.Niamh.Id, Guid.NewGuid(), CancellationToken.None);

        Assert.Equivalent(request, await RequestAsync(db, request.Id), strict: true);
    }

    [Fact, Trait("AC", "AC-13"), Trait("AC", "AC-14")]
    public async Task NotifierFailureIsLoggedAndTheSweepClosesTheRequest()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await SubmitAsync(db, s, s.Niamh);
        await using var failing = new MarketConnectDbContext(new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailOnce(request.Id)).Options);
        var log = new CapturingLogger<RequestSuspensionNotifier>();

        Assert.True(await SuspendAsync(db, s.Niamh, Notifier(failing, log)));
        Assert.Equal(LogLevel.Warning, Assert.Single(log.Entries).Level);
        Assert.Equal(RequestState.Open, (await RequestAsync(db, request.Id)).State);

        await Flow(db).SweepAsync();
        Assert.Equal(RequestCloseCause.SeekerSuspended, (await RequestAsync(db, request.Id)).CloseCause);
        Assert.Equal(["New request for “Ladder” from Niamh", "A request for “Ladder” is no longer active"],
            await UnseenFor(db, s.Dara.Id));
    }
}

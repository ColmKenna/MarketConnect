using System.Collections.Concurrent;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Closing active exchanges when a party is suspended or the listing is removed, by the notifier or the clock.
// Uses the request site's database, so the suite starts no extra SQL Server container.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062")]
public sealed class ExchangeClockTests(RequestSite site)
{
    private readonly ProfileDatabase database = site.Database;
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // 11:00 UTC on 16 Dec 2026 is 16 Dec in Ireland.
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private SharingProfile Member(string name) =>
        new() { Issuer = issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };

    private ExchangeWorkflow Exchanges(MarketConnectDbContext db) => new(db, clock);

    // An exchange on a new listing of the Sharer's, opened by accepting the Seeker's request.
    private async Task<(Listing Listing, Guid ExchangeId)> OpenAsync(MarketConnectDbContext db, SharingProfile sharer,
        SharingProfile seeker, string title, OfferKind kind = OfferKind.Item)
    {
        var listing = new Listing { Id = Guid.NewGuid(), OwnerId = sharer.Id, Kind = kind, Title = title,
            Description = "Shared with neighbours", PickupId = Maynooth.Id };
        if (kind == OfferKind.Produce) (listing.Quantity, listing.Unit, listing.SpoilBy) = (5, "kg", Today.AddDays(2));
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var requests = new RequestWorkflow(db, clock);
        var submitted = await requests.SubmitAsync(seeker.Id, listing.Id, listing.Version,
            new RequestInput("Clearing gutters on a bungalow", Today.AddDays(1), kind == OfferKind.Item ? Today.AddDays(2) : null, 7));
        var version = await db.ListingRequests.Where(r => r.Id == submitted.RequestId).Select(r => r.Version).SingleAsync();
        var accepted = await requests.AcceptAsync(sharer.Id, submitted.RequestId!.Value, version);
        Assert.Equal(RequestActionOutcome.Done, accepted.Outcome);
        return (listing, accepted.ExchangeId!.Value);
    }

    private async Task<(SharingProfile Dara, SharingProfile Niamh)> MembersAsync(MarketConnectDbContext db)
    {
        var (dara, niamh) = (Member("Dara"), Member("Niamh"));
        db.Profiles.AddRange(dara, niamh);
        await db.SaveChangesAsync();
        return (dara, niamh);
    }

    private async Task AgreeAsync(MarketConnectDbContext db, Guid exchangeId, SharingProfile proposer, SharingProfile responder,
        TermsInput terms)
    {
        var exchanges = Exchanges(db);
        var version = await db.Exchanges.Where(e => e.Id == exchangeId).Select(e => e.Version).SingleAsync();
        Assert.Equal(ExchangeActionOutcome.Done, (await exchanges.ProposeAsync(proposer.Id, exchangeId, version, terms)).Outcome);
        var proposal = await db.TermsProposals.SingleAsync(p => p.ExchangeId == exchangeId && p.State == ProposalState.Pending);
        Assert.Equal(ExchangeActionOutcome.Done, (await exchanges.RespondAsync(responder.Id, proposal.Id, accept: true)).Outcome);
    }

    private static Task SuspendAsync(MarketConnectDbContext db, SharingProfile member) =>
        db.Profiles.Where(p => p.Id == member.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));

    private static Task<Exchange> ExchangeAsync(MarketConnectDbContext db, Guid id) =>
        db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == id);

    private static Task<List<string?>> ClosureAlertsAsync(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => a.OwnerId == owner && a.Target == ActivityTarget.Exchange && a.Summary!.EndsWith("is no longer active"))
            .Select(a => a.Summary).ToListAsync();

    private ExchangeSuspensionNotifier Notifier(MarketConnectDbContext db) =>
        new(Exchanges(db), NullLogger<ExchangeSuspensionNotifier>.Instance);

    [Fact, Trait("AC", "AC-12")]
    public async Task SuspensionClosesActiveExchangesInBothRoles()
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var ciara = Member("Ciara");
        db.Profiles.Add(ciara);
        await db.SaveChangesAsync();
        // Niamh borrows Dara's ladder and lends her own drill to Ciara.
        var (ladder, borrowing) = await OpenAsync(db, dara, niamh, "Ladder");
        var (drill, lending) = await OpenAsync(db, niamh, ciara, "Drill");
        await AgreeAsync(db, lending, ciara, niamh, new TermsInput(Today.AddDays(1), Today.AddDays(2), null, null));
        var version = await db.Exchanges.Where(e => e.Id == borrowing).Select(e => e.Version).SingleAsync();
        await Exchanges(db).ProposeAsync(dara.Id, borrowing, version, new TermsInput(Today.AddDays(1), Today.AddDays(2), null, null));
        var (rake, ended) = await OpenAsync(db, dara, niamh, "Rake");
        await Exchanges(db).EndAsync(niamh.Id, ended, (await ExchangeAsync(db, ended)).Version, null, null);
        clock.Advance(TimeSpan.FromMinutes(5));
        await SuspendAsync(db, niamh);

        await Notifier(db).NotifyAsync(niamh.Id, Guid.NewGuid(), CancellationToken.None);

        var asSeeker = await ExchangeAsync(db, borrowing);
        Assert.Equal((ExchangeState.Closed, (ExchangeCloseCause?)ExchangeCloseCause.SeekerSuspended, (DateTimeOffset?)clock.GetUtcNow(), (Guid?)null),
            (asSeeker.State, asSeeker.CloseCause, asSeeker.EndedAt, asSeeker.EndedById));
        var asSharer = await ExchangeAsync(db, lending);
        Assert.Equal((ExchangeState.Closed, (ExchangeCloseCause?)ExchangeCloseCause.SharerSuspended), (asSharer.State, asSharer.CloseCause));
        Assert.Equal(ExchangeState.Abandoned, (await ExchangeAsync(db, ended)).State);
        Assert.Equal(ProposalState.Withdrawn,
            (await db.TermsProposals.AsNoTracking().SingleAsync(p => p.ExchangeId == borrowing)).State);
        Assert.Equal(["Your exchange for “Ladder” is no longer active"], await ClosureAlertsAsync(db, dara.Id));
        Assert.Equal(["Your exchange for “Drill” is no longer active"], await ClosureAlertsAsync(db, ciara.Id));
        Assert.Empty(await ClosureAlertsAsync(db, niamh.Id));
        Assert.Null(await Exchanges(db).HoldAsync(ladder.Id));
        Assert.Null(await Exchanges(db).HoldAsync(drill.Id));
        Assert.Null(await Exchanges(db).HoldAsync(rake.Id));
    }

    [Theory, Trait("AC", "AC-12")]
    [InlineData(ListingModerationStatus.ModerationRemoved, false)]
    [InlineData(ListingModerationStatus.SoftRemoved, false)]
    [InlineData(ListingModerationStatus.None, true)]
    public async Task ListingRemovalClosesExchange(ListingModerationStatus status, bool suspensionHidden)
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var (ladder, exchangeId) = await OpenAsync(db, dara, niamh, "Ladder");
        await db.Listings.Where(l => l.Id == ladder.Id).ExecuteUpdateAsync(set => set
            .SetProperty(l => l.ModerationStatus, status).SetProperty(l => l.SuspensionHidden, suspensionHidden));

        await Exchanges(db).SweepAsync();

        var exchange = await ExchangeAsync(db, exchangeId);
        Assert.Equal((ExchangeState.Closed, (ExchangeCloseCause?)ExchangeCloseCause.ListingUnavailable), (exchange.State, exchange.CloseCause));
        Assert.Equal(["Your exchange for “Ladder” is no longer active"], await ClosureAlertsAsync(db, dara.Id));
        Assert.Equal(["Your exchange for “Ladder” is no longer active"], await ClosureAlertsAsync(db, niamh.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task SpoilByDoesNotCloseAgreedExchange()
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var (potatoes, exchangeId) = await OpenAsync(db, dara, niamh, "Potatoes", OfferKind.Produce);
        await AgreeAsync(db, exchangeId, niamh, dara, new TermsInput(Today.AddDays(1), null, 2, null));
        await db.Listings.Where(l => l.Id == potatoes.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Paused, true));
        clock.Advance(TimeSpan.FromDays(5));
        var before = await ExchangeAsync(db, exchangeId);

        await Exchanges(db).SweepAsync();

        Assert.Equivalent(before, await ExchangeAsync(db, exchangeId), strict: true);
        Assert.Empty(await ClosureAlertsAsync(db, dara.Id));
        Assert.Empty(await ClosureAlertsAsync(db, niamh.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task NotifierAndSweepCloseOnce()
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var (_, exchangeId) = await OpenAsync(db, dara, niamh, "Ladder");
        await SuspendAsync(db, dara);

        await Exchanges(db).SweepAsync();
        var closed = await ExchangeAsync(db, exchangeId);
        await Notifier(db).NotifyAsync(dara.Id, Guid.NewGuid(), CancellationToken.None);
        clock.Advance(TimeSpan.FromMinutes(1));
        await Exchanges(db).SweepAsync();

        Assert.Equivalent(closed, await ExchangeAsync(db, exchangeId), strict: true);
        Assert.Equal(ExchangeCloseCause.SharerSuspended, closed.CloseCause);
        Assert.Single(await ClosureAlertsAsync(db, niamh.Id));
        Assert.Empty(await ClosureAlertsAsync(db, dara.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task ClosureAlertsAreNeutral()
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var (_, suspension) = await OpenAsync(db, dara, niamh, "Ladder");
        var (drill, removal) = await OpenAsync(db, dara, niamh, "Drill");
        await db.Listings.Where(l => l.Id == drill.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(l => l.ModerationStatus, ListingModerationStatus.ModerationRemoved));
        await Exchanges(db).SweepAsync();
        await SuspendAsync(db, niamh);
        await Notifier(db).NotifyAsync(niamh.Id, Guid.NewGuid(), CancellationToken.None);

        var alerts = await db.Set<ActivityEntry>().AsNoTracking()
            .Where(a => (a.TargetId == suspension || a.TargetId == removal) && a.Summary!.Contains("no longer active"))
            .Select(a => a.Summary!).ToListAsync();

        Assert.Equal(3, alerts.Count);
        Assert.All(alerts, a => Assert.Matches("^Your exchange for “(Ladder|Drill)” is no longer active$", a));
        Assert.All(alerts, a => Assert.DoesNotMatch("(?i)suspen|moderat|remov|report|reason", a));
    }

    // Fails the save that closes one exchange, once, as a storage outage part-way through a run would.
    private sealed class FailOnce(Guid exchangeId) : SaveChangesInterceptor
    {
        private bool armed = true;

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (armed && eventData.Context!.ChangeTracker.Entries<Exchange>()
                    .Any(e => e.Entity.Id == exchangeId && e.State == EntityState.Modified))
            {
                armed = false;
                throw new DbUpdateException("Injected failure");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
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
            if (DateTime.UtcNow > deadline) throw new TimeoutException("The exchange clock did not reach the expected state.");
            await Task.Delay(50);
        }
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task NotifierFailureIsLoggedAndLeavesTheExchangeForTheClock()
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var (_, exchangeId) = await OpenAsync(db, dara, niamh, "Ladder");
        await SuspendAsync(db, niamh);
        await using var failing = new MarketConnectDbContext(new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailOnce(exchangeId)).Options);
        var log = new CapturingLogger<ExchangeSuspensionNotifier>();

        // The suspension is already saved, so the notifier must not throw back into the staff decision.
        await new ExchangeSuspensionNotifier(Exchanges(failing), log).NotifyAsync(niamh.Id, Guid.NewGuid(), CancellationToken.None);

        var (level, error) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, level);
        Assert.IsType<DbUpdateException>(error);
        Assert.Equal(ExchangeState.Negotiating, (await ExchangeAsync(db, exchangeId)).State);
        await Exchanges(db).SweepAsync();
        Assert.Equal(ExchangeState.Closed, (await ExchangeAsync(db, exchangeId)).State);
        Assert.Single(await ClosureAlertsAsync(db, dara.Id));
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task SweepFailureIsLoggedAndSendsNoDuplicates()
    {
        await using var db = database.Open();
        var (dara, niamh) = await MembersAsync(db);
        var (_, exchangeId) = await OpenAsync(db, dara, niamh, "Ladder");
        await SuspendAsync(db, niamh);
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailOnce(exchangeId)).Options;
        await using var services = new ServiceCollection()
            .AddScoped(_ => new MarketConnectDbContext(options))
            .AddScoped(provider => new ExchangeWorkflow(provider.GetRequiredService<MarketConnectDbContext>(), clock))
            .BuildServiceProvider();
        var log = new CapturingLogger<ExchangeClock>();
        using var exchangeClock = new ExchangeClock(services.GetRequiredService<IServiceScopeFactory>(), clock, log);

        await exchangeClock.StartAsync(CancellationToken.None);
        try
        {
            // The first run starts at once and fails on the injected save.
            await EventuallyAsync(() => Task.FromResult(!log.Entries.IsEmpty));
            var (level, error) = Assert.Single(log.Entries);
            Assert.Equal(LogLevel.Error, level);
            Assert.IsType<DbUpdateException>(error);
            Assert.Equal(ExchangeState.Negotiating, (await ExchangeAsync(db, exchangeId)).State);
            Assert.Empty(await ClosureAlertsAsync(db, dara.Id));

            clock.Advance(TimeSpan.FromMinutes(1));
            await EventuallyAsync(async () => (await ExchangeAsync(db, exchangeId)).State == ExchangeState.Closed);
            clock.Advance(TimeSpan.FromMinutes(1));
            await Task.Delay(200);
            Assert.Single(await ClosureAlertsAsync(db, dara.Id));
            Assert.Single(log.Entries);
        }
        finally
        {
            await exchangeClock.StopAsync(CancellationToken.None);
        }
    }
}

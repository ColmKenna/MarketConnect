using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class CollectionCompletionTests(RequestSite site)
{
    private readonly FakeTimeProvider clock = new(DateTimeOffset.UtcNow);

    private async Task<Exchange> PendingAsync(bool sharerFirst = true)
    {
        var e = (await HandoverCase.CreateAsync(site, clock)).Exchange;
        await using var db = site.Database.Open();
        var result = await new ExchangeWorkflow(db, clock).ConfirmHandoverAsync(
            sharerFirst ? e.SharerId : e.SeekerId, e.Id, e.Version);
        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        clock.Advance(TimeSpan.FromMinutes(3));
        return await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
    }

    private static IQueryable<ActivityEntry> Alerts(MarketConnectDbContext db, Guid id) =>
        db.Set<ActivityEntry>().Where(a => a.Target == ActivityTarget.Exchange && a.TargetId == id);

    [Theory, Trait("AC", "AC-5"), Trait("AC", "AC-6"), Trait("AC", "AC-19")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SecondPartyCompletesOnceAndReleasesBothObligations(bool sharerFirst)
    {
        var e = await PendingAsync(sharerFirst);
        var second = sharerFirst ? e.SeekerId : e.SharerId;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, clock);
        var before = await Alerts(db, e.Id).CountAsync();
        var at = clock.GetUtcNow();
        Assert.Single(await workflow.ObligationsForMemberAsync(second));
        await workflow.ConfirmHandoverAsync(e.FirstConfirmedById!.Value, e.Id, e.Version);
        Assert.NotNull(await workflow.HoldAsync(e.ListingId));
        Assert.Equal(ExchangeActionOutcome.Changed,
            (await workflow.ConfirmHandoverAsync(second, e.Id, Guid.NewGuid())).Outcome);
        Assert.Equal(ExchangeActionOutcome.Done,
            (await workflow.ConfirmHandoverAsync(second, e.Id, e.Version)).Outcome);
        clock.Advance(TimeSpan.FromDays(2));
        await workflow.ConfirmHandoverAsync(second, e.Id, e.Version);
        await workflow.SweepAsync();

        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(ExchangeState.Completed, saved.State);
        Assert.Equal(e.AgreedProposalId, saved.AgreedProposalId);
        Assert.Equal(e.FirstConfirmedAt, saved.FirstConfirmedAt);
        Assert.Equal(at, saved.EndedAt);
        Assert.Equal(at, await db.Listings.Where(x => x.Id == e.ListingId).Select(x => x.CollectedAt).SingleAsync());
        Assert.Null(await workflow.HoldAsync(e.ListingId));
        foreach (var member in new[] { e.SeekerId, e.SharerId })
        {
            Assert.Empty(await workflow.ObligationsForMemberAsync(member));
            Assert.Equal(ExchangeState.Completed, (await workflow.LoadForPartyAsync(member, e.Id))!.State);
        }
        Assert.Equal(before + 1, await Alerts(db, e.Id).CountAsync());
        var alert = await Alerts(db, e.Id).SingleAsync(a => a.At == at);
        Assert.Equal(e.FirstConfirmedById, alert.OwnerId);
        Assert.Contains("completed", alert.Summary);
    }

    [Theory, Trait("AC", "AC-4"), Trait("AC", "AC-19")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EitherMemberCanStillCancelBeforeCompletion(bool sharer)
    {
        var e = await PendingAsync();
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, clock);
        var result = await workflow.EndAsync(sharer ? e.SharerId : e.SeekerId, e.Id, e.Version,
            ExchangeEndReason.PlansChanged, null);
        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        Assert.Equal(ExchangeActionOutcome.Ended, (await workflow.ConfirmHandoverAsync(e.SeekerId, e.Id, e.Version)).Outcome);
        Assert.Equal(ExchangeState.Cancelled, (await workflow.LoadForPartyAsync(e.SharerId, e.Id))!.State);
        Assert.Equal(sharer ? e.SeekerId : e.SharerId, (await Alerts(db, e.Id).SingleAsync(a => a.At == clock.GetUtcNow())).OwnerId);
        Assert.True(await db.Listings.WhereRequestable(workflow.Today, db.Exchanges).AnyAsync(l => l.Id == e.ListingId));
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task OnlyTheOutstandingActiveMemberCanComplete()
    {
        var e = await PendingAsync();
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, clock);
        Assert.Equal(ExchangeActionOutcome.NotFound,
            (await workflow.ConfirmHandoverAsync(Guid.NewGuid(), e.Id, e.Version)).Outcome);
        await db.Profiles.Where(p => p.Id == e.SeekerId).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
        Assert.Equal(ExchangeActionOutcome.NoLongerActive,
            (await workflow.ConfirmHandoverAsync(e.SeekerId, e.Id, e.Version)).Outcome);
        Assert.Null((await db.Listings.SingleAsync(l => l.Id == e.ListingId)).CollectedAt);
        Assert.Equal(ExchangeState.Agreed, (await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id)).State);
    }

    [Fact, Trait("AC", "AC-5")]
    public async Task CollectionRejectsNewAndWaitingRequestsEvenBeforeTheRequestSweep()
    {
        var e = await PendingAsync();
        await using var db = site.Database.Open();
        var listing = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == e.ListingId);
        var neighbour = new SharingProfile { Issuer = site.Issuer, Subject = Guid.NewGuid().ToString(), ProfileName = "Jo" };
        var day = ListingVisibility.Today(clock).AddDays(1);
        var waiting = new ListingRequest
        {
            ListingId = e.ListingId, ListingVersion = listing.Version, SeekerId = neighbour.Id, SharerId = e.SharerId,
            Purpose = "For the community garden", From = day, CreatedAt = e.OpenedAt.AddMinutes(-1),
            WindowDays = 7, ExpiresAt = clock.GetUtcNow().AddDays(7)
        };
        db.Add(neighbour);
        db.Add(waiting);
        await db.SaveChangesAsync();
        await new ExchangeWorkflow(db, clock).ConfirmHandoverAsync(e.SeekerId, e.Id, e.Version);
        var requests = new RequestWorkflow(db, clock);
        Assert.Equal(RequestState.Closed, (await requests.LoadForPartyAsync(e.SharerId, waiting.Id))!.State);
        Assert.False(await db.Listings.WhereCurrent(day).AnyAsync(l => l.Id == listing.Id));
        Assert.Equal(RequestActionOutcome.NoLongerActive,
            (await requests.AcceptAsync(e.SharerId, waiting.Id, waiting.Version)).Outcome);
        Assert.Equal(SubmitOutcome.Unavailable, (await requests.SubmitAsync(e.SeekerId, listing.Id,
            listing.Version, new RequestInput("For the garden", day, null, 7))).Outcome);
        await requests.SweepAsync();
        Assert.Equal(RequestState.Closed, (await db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == waiting.Id)).State);
        Assert.Equal(1, await db.Exchanges.CountAsync(x => x.ListingId == listing.Id));
    }

    // Stop the winner just before saving, while it holds its update locks.
    private sealed class SaveGate : SaveChangesInterceptor
    {
        public TaskCompletionSource Locked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Locked.TrySetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
            return result;
        }
    }

    [Theory, Trait("AC", "AC-6")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task CompetingWritesCommitOneOutcome(bool cancelFirst, bool cancelSecond)
    {
        var e = await PendingAsync();
        var gate = new SaveGate();
        await using var first = new MarketConnectDbContext(new DbContextOptionsBuilder<MarketConnectDbContext>(
            site.Database.Options()).AddInterceptors(gate).Options);
        await using var second = site.Database.Open();
        await using var observer = site.Database.Open();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct = limit.Token;
        await second.Database.OpenConnectionAsync(ct);
        var session = await second.Database.SqlQueryRaw<short>("SELECT @@SPID AS [Value]").SingleAsync(ct);
        var before = await Alerts(observer, e.Id).CountAsync(ct);
        Task<ExchangeActionResult> Act(MarketConnectDbContext db, bool cancel)
        {
            var workflow = new ExchangeWorkflow(db, clock);
            return cancel ? workflow.EndAsync(e.SharerId, e.Id, e.Version, ExchangeEndReason.PlansChanged, null, ct)
                : workflow.ConfirmHandoverAsync(e.SeekerId, e.Id, e.Version, ct);
        }

        var winner = Act(first, cancelFirst);
        Task<ExchangeActionResult> contender;
        try
        {
            await gate.Locked.Task.WaitAsync(ct);
            contender = Act(second, cancelSecond);
            while (!await observer.Database.SqlQuery<int>(
                $"SELECT 1 AS [Value] FROM sys.dm_tran_locks WHERE request_session_id = {session} AND request_status = 'WAIT'")
                .AnyAsync(ct))
                await Task.Delay(20, ct);
        }
        finally { gate.Release.TrySetResult(); }

        Assert.Equal(ExchangeActionOutcome.Done, (await winner).Outcome);
        Assert.Equal(ExchangeActionOutcome.Ended, (await contender).Outcome);
        var saved = await observer.Exchanges.SingleAsync(x => x.Id == e.Id, ct);
        Assert.Equal(cancelFirst ? ExchangeState.Cancelled : ExchangeState.Completed, saved.State);
        Assert.Equal(!cancelFirst, (await observer.Listings.SingleAsync(l => l.Id == e.ListingId, ct)).CollectedAt.HasValue);
        Assert.Equal(before + 1, await Alerts(observer, e.Id).CountAsync(ct));
    }
}

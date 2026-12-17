using System.Data.Common;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

internal sealed record HandoverCase(SharingProfile Sharer, SharingProfile Seeker, Exchange Exchange, DateOnly Day)
{
    public static async Task<HandoverCase> CreateAsync(RequestSite site, TimeProvider time,
        OfferKind kind = OfferKind.Produce, bool agree = true)
    {
        await using var db = site.Database.Open();
        SharingProfile Member(string name) => new()
            { Issuer = site.Issuer, Subject = Guid.NewGuid().ToString(), ProfileName = name };
        var sarah = Member("Sarah");
        var james = Member("James");
        var day = ListingVisibility.Today(time).AddDays(2);
        DateOnly? until = kind == OfferKind.Item ? day.AddDays(1) : null;
        var listing = new Listing
        {
            Id = Guid.NewGuid(), OwnerId = sarah.Id, Owner = sarah, Kind = kind, Title = "Garden share",
            Description = "Available for collection", PickupId = Localities.Find("Maynooth")!.Id,
            Quantity = until == null ? 5 : null, Unit = until == null ? "kg" : null,
            SpoilBy = until == null ? day.AddDays(5) : null
        };
        db.Profiles.AddRange(sarah, james);
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var requests = new RequestWorkflow(db, time);
        var request = await requests.SubmitAsync(james.Id, listing.Id, listing.Version,
            new RequestInput("For our garden gathering", day, until, 7));
        var version = await db.ListingRequests.Where(r => r.Id == request.RequestId).Select(r => r.Version).SingleAsync();
        var accepted = await requests.AcceptAsync(sarah.Id, request.RequestId!.Value, version);
        var id = accepted.ExchangeId!.Value;
        var workflow = new ExchangeWorkflow(db, time);
        if (agree)
        {
            var current = await workflow.LoadForPartyAsync(james.Id, id);
            var proposed = await workflow.ProposeAsync(james.Id, id, current!.Version,
                new TermsInput(day, until, until == null ? 2 : null, null));
            Assert.Equal(ExchangeActionOutcome.Done, proposed.Outcome);
            var proposal = await db.TermsProposals.SingleAsync(p => p.ExchangeId == id);
            await workflow.RespondAsync(sarah.Id, proposal.Id, true);
        }
        return new(sarah, james, await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == id), day);
    }
}

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class HandoverTests(RequestSite site)
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);

    private static IQueryable<ActivityEntry> Alerts(MarketConnectDbContext db, Guid id) =>
        db.Set<ActivityEntry>().Where(a => a.TargetId == id && a.Target == ActivityTarget.Exchange &&
            a.Summary != null && a.Summary.Contains("confirm collection"));

    [Theory, Trait("AC", "AC-2")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FirstConfirmationKeepsExchangeAgreedAndAlertsCounterparty(bool sharerFirst)
    {
        var c = await HandoverCase.CreateAsync(site, time);
        var e = c.Exchange;
        var first = sharerFirst ? e.SharerId : e.SeekerId;
        var other = sharerFirst ? e.SeekerId : e.SharerId;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        var now = time.GetUtcNow();
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmHandoverAsync(first, e.Id, e.Version)).Outcome);
        time.Advance(TimeSpan.FromMinutes(5));
        await workflow.ConfirmHandoverAsync(first, e.Id, e.Version);
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(first, saved.FirstConfirmedById);
        Assert.Equal(now, saved.FirstConfirmedAt);
        Assert.Equal(ExchangeState.Agreed, saved.State);
        Assert.NotNull(await workflow.HoldAsync(e.ListingId));
        Assert.Equal(other, (await Alerts(db, e.Id).SingleAsync()).OwnerId);
        Assert.Equal(first, (await workflow.LoadForPartyAsync(other, e.Id))!.FirstConfirmedById);
    }

    [Theory, Trait("AC", "AC-3")]
    [InlineData("waiting")]
    [InlineData("cancelled")]
    [InlineData("suspended")]
    public async Task OutstandingConfirmationRemindsOnceAfter24Hours(string state)
    {
        var e = (await HandoverCase.CreateAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.ConfirmHandoverAsync(e.SharerId, e.Id, e.Version);
        time.Advance(TimeSpan.FromHours(24) - TimeSpan.FromTicks(1));
        await workflow.SweepAsync();
        Assert.Equal(1, await Alerts(db, e.Id).CountAsync());
        if (state == "cancelled")
        {
            var current = await workflow.LoadForPartyAsync(e.SeekerId, e.Id);
            await workflow.EndAsync(e.SeekerId, e.Id, current!.Version, ExchangeEndReason.PlansChanged, null);
        }
        if (state == "suspended")
            await db.Profiles.Where(p => p.Id == e.SeekerId).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
        time.Advance(TimeSpan.FromTicks(1));
        await using var other = site.Database.Open();
        await Task.WhenAll(workflow.SweepAsync(), new ExchangeWorkflow(other, time).SweepAsync());
        await workflow.SweepAsync();
        var alerts = await Alerts(db, e.Id).ToListAsync();
        Assert.Equal(state == "waiting" ? 2 : 1, alerts.Count);
        Assert.All(alerts, a => Assert.Equal(e.SeekerId, a.OwnerId));
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(state switch { "waiting" => ExchangeState.Agreed, "cancelled" => ExchangeState.Cancelled,
            _ => ExchangeState.Closed }, saved.State);
    }

    // Interleave a separate transaction after the due list has been read, before this exchange is locked.
    private sealed class BeforeReminderLock(Guid id, Func<CancellationToken, Task> intervene) : DbCommandInterceptor
    {
        public bool Ran { get; private set; }

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!Ran && command.CommandText.Contains("Exchanges WITH (UPDLOCK)", StringComparison.Ordinal) &&
                command.Parameters.Cast<DbParameter>().Any(p => Equals(p.Value, id)))
            {
                Ran = true;
                await intervene(cancellationToken);
            }
            return result;
        }
    }

    [Theory, Trait("AC", "AC-3")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReminderRechecksCancellationAndConcurrentDeliveryAfterSelectingDueExchange(bool cancel)
    {
        var e = (await HandoverCase.CreateAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        var other = new ExchangeWorkflow(db, time);
        await other.ConfirmHandoverAsync(e.SeekerId, e.Id, e.Version);
        var confirmed = await other.LoadForPartyAsync(e.SharerId, e.Id);
        time.Advance(TimeSpan.FromHours(24));
        var race = new BeforeReminderLock(e.Id, async ct =>
        {
            if (cancel)
            {
                var result = await other.EndAsync(e.SharerId, e.Id, confirmed!.Version,
                    ExchangeEndReason.PlansChanged, null, ct);
                Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
            }
            else
                await other.SweepAsync(ct);
        });
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(site.Database.Options())
            .AddInterceptors(race).Options;
        await using var worker = new MarketConnectDbContext(options);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await new ExchangeWorkflow(worker, time).SweepAsync(limit.Token);

        Assert.True(race.Ran);
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(cancel ? ExchangeState.Cancelled : ExchangeState.Agreed, saved.State);
        Assert.Equal(cancel ? null : time.GetUtcNow(), saved.HandoverReminderAt);
        var alerts = await Alerts(db, e.Id).ToListAsync();
        Assert.Equal(cancel ? 1 : 2, alerts.Count);
        Assert.All(alerts, a => Assert.Equal(e.SharerId, a.OwnerId));
    }

    [Theory, Trait("AC", "AC-3"), Trait("AC", "AC-7")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReminderSkipsUnattributedConfirmationWithoutBlockingOtherMembers(bool unknownParty)
    {
        var damaged = (await HandoverCase.CreateAsync(site, time)).Exchange;
        var valid = (await HandoverCase.CreateAsync(site, time)).Exchange;
        await using var db = site.Database.Open();
        // A timestamp alone must never authorise an alert to either neighbour.
        var row = await db.Exchanges.SingleAsync(x => x.Id == damaged.Id);
        row.FirstConfirmedAt = time.GetUtcNow().AddMinutes(-1);
        row.FirstConfirmedById = unknownParty ? valid.SeekerId : null;
        await db.SaveChangesAsync();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.ConfirmHandoverAsync(valid.SharerId, valid.Id, valid.Version);
        time.Advance(TimeSpan.FromHours(24));
        await workflow.SweepAsync();

        Assert.False(await Alerts(db, damaged.Id).AnyAsync());
        Assert.Null(await db.Exchanges.Where(x => x.Id == damaged.Id).Select(x => x.HandoverReminderAt).SingleAsync());
        Assert.Equal(2, await Alerts(db, valid.Id).CountAsync());
    }

    [Fact, Trait("AC", "AC-19")]
    public async Task FirstConfirmationFreezesTermsAndWithdrawsPendingProposal()
    {
        var c = await HandoverCase.CreateAsync(site, time);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        var change = new TermsInput(c.Day, null, 3, null);
        await workflow.ProposeAsync(e.SeekerId, e.Id, e.Version, change);
        var current = await workflow.LoadForPartyAsync(e.SharerId, e.Id);
        await workflow.ConfirmHandoverAsync(e.SharerId, e.Id, current!.Version);
        var saved = await workflow.LoadForPartyAsync(e.SeekerId, e.Id);
        Assert.Equal(e.AgreedProposalId, saved!.AgreedProposalId);
        var pending = await db.TermsProposals.AsNoTracking().SingleAsync(p => p.ExchangeId == e.Id && p.IsChange);
        Assert.Equal(ProposalState.Withdrawn, pending.State);
        Assert.Equal(ExchangeActionOutcome.Replaced, (await workflow.RespondAsync(e.SharerId, pending.Id, true)).Outcome);
        Assert.Equal(ExchangeActionOutcome.Changed, (await workflow.ProposeAsync(e.SeekerId, e.Id, saved.Version, change)).Outcome);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.EndAsync(e.SeekerId, e.Id, saved.Version,
            ExchangeEndReason.PlansChanged, null)).Outcome);
    }

    [Theory, Trait("AC", "AC-19"), Trait("AC", "AC-2")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmationRacePreservesAgreementAndSingleAlert(bool acceptChange)
    {
        var c = await HandoverCase.CreateAsync(site, time);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        await using var second = site.Database.Open();
        var one = new ExchangeWorkflow(db, time);
        var two = new ExchangeWorkflow(second, time);
        await one.ProposeAsync(e.SeekerId, e.Id, e.Version, new TermsInput(c.Day, null, 3, null));
        var proposal = await db.TermsProposals.AsNoTracking().SingleAsync(p => p.ExchangeId == e.Id && p.IsChange);
        var version = (await one.LoadForPartyAsync(e.SharerId, e.Id))!.Version;
        await Task.WhenAll(acceptChange ? one.RespondAsync(e.SharerId, proposal.Id, true)
            : one.ConfirmHandoverAsync(e.SharerId, e.Id, version),
            two.ConfirmHandoverAsync(e.SharerId, e.Id, version));
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        if (acceptChange && saved.AgreedProposalId == proposal.Id)
        {
            Assert.Null(saved.FirstConfirmedById);
            Assert.Equal(ExchangeActionOutcome.Changed, (await one.ConfirmHandoverAsync(e.SharerId, e.Id, version)).Outcome);
            Assert.False(await Alerts(db, e.Id).AnyAsync());
        }
        else
        {
            Assert.Equal(e.AgreedProposalId, saved.AgreedProposalId);
            Assert.Equal(e.SharerId, saved.FirstConfirmedById);
            Assert.Equal(1, await Alerts(db, e.Id).CountAsync());
        }
    }
}

using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// An agreed item exchange: handover on Day, return by DueOn, the day after. Start puts it on loan.
internal sealed record LoanCase(SharingProfile Sharer, SharingProfile Seeker, Exchange Exchange, DateOnly Day)
{
    public DateOnly DueOn => Day.AddDays(1);

    public static async Task<LoanCase> AgreeAsync(RequestSite site, TimeProvider time)
    {
        var c = await HandoverCase.CreateAsync(site, time, OfferKind.Item);
        return new(c.Sharer, c.Seeker, c.Exchange, c.Day);
    }

    public static async Task<LoanCase> StartAsync(RequestSite site, TimeProvider time)
    {
        var c = await AgreeAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmHandoverAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version)).Outcome);
        var pending = await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == c.Exchange.Id);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmHandoverAsync(c.Seeker.Id, pending.Id, pending.Version)).Outcome);
        return c with { Exchange = await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == c.Exchange.Id) };
    }

    public static IQueryable<ActivityEntry> Alerts(MarketConnectDbContext db, Guid exchangeId, string text) =>
        db.Set<ActivityEntry>().Where(a => a.TargetId == exchangeId && a.Target == ActivityTarget.Exchange &&
            a.Summary != null && a.Summary.Contains(text));
}

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0064")]
public sealed class LoanTests(RequestSite site)
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);

    [Theory, Trait("AC", "AC-1"), Trait("AC", "AC-2")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SecondItemConfirmationStartsTheLoanFromTheFrozenReturnByDate(bool sharerFirst)
    {
        var c = await LoanCase.AgreeAsync(site, time);
        var e = c.Exchange;
        var (first, second) = sharerFirst ? (e.SharerId, e.SeekerId) : (e.SeekerId, e.SharerId);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);

        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmHandoverAsync(first, e.Id, e.Version)).Outcome);
        var pending = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(ExchangeState.Agreed, pending.State);
        Assert.Null(pending.DueOn);
        Assert.Equal(second, (await LoanCase.Alerts(db, e.Id, "Please confirm handover").SingleAsync()).OwnerId);

        time.Advance(TimeSpan.FromMinutes(3));
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmHandoverAsync(second, e.Id, pending.Version)).Outcome);
        var loan = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(ExchangeState.OnLoan, loan.State);
        Assert.Equal(c.DueOn, loan.DueOn);
        Assert.Equal(time.GetUtcNow(), loan.LoanStartedAt);
        Assert.Null(loan.EndedAt);
        Assert.Null(loan.DueReminderAt);
        Assert.Null(await db.Listings.Where(l => l.Id == e.ListingId).Select(l => l.CollectedAt).SingleAsync());
        Assert.Equal(new ListingHold(c.DueOn, OnLoan: true), await workflow.HoldAsync(e.ListingId));

        var started = await LoanCase.Alerts(db, e.Id, "has started").ToListAsync();
        Assert.Equal(new[] { e.SeekerId, e.SharerId }.Order(), started.Select(a => a.OwnerId).Order());
        Assert.All(started, a => Assert.Contains(c.DueOn.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture), a.Summary));
        Assert.False(started.Single(a => a.OwnerId == first).Seen);
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task LoanCannotBeCancelledOrRenegotiated()
    {
        var c = await LoanCase.StartAsync(site, time);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        foreach (var party in new[] { e.SharerId, e.SeekerId })
        {
            Assert.Equal(ExchangeActionOutcome.OnLoan,
                (await workflow.EndAsync(party, e.Id, e.Version, ExchangeEndReason.PlansChanged, null)).Outcome);
            Assert.Equal(ExchangeActionOutcome.Changed,
                (await workflow.ProposeAsync(party, e.Id, e.Version, new TermsInput(c.Day, c.DueOn.AddDays(3), null, null))).Outcome);
            Assert.Equal(ExchangeActionOutcome.NotFound, (await workflow.ConfirmHandoverAsync(party, e.Id, e.Version)).Outcome);
        }
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.SendMessageAsync(e.SeekerId, e.Id, "Thanks, it works well")).Outcome);
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(ExchangeState.OnLoan, saved.State);
        Assert.Equal(e.Version, saved.Version);
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task LoanStartingAfterItsDueDateStartsOverdueWithoutASeparateReminder()
    {
        var c = await LoanCase.AgreeAsync(site, time);
        time.Advance(TimeSpan.FromDays(5));
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.ConfirmHandoverAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version);
        var pending = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == c.Exchange.Id);
        await workflow.ConfirmHandoverAsync(c.Seeker.Id, pending.Id, pending.Version);
        var loan = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == c.Exchange.Id);
        Assert.Equal(ExchangeState.OnLoan, loan.State);
        Assert.True(ExchangeRules.Overdue(loan.State, loan.DueOn, workflow.Today));
        Assert.Equal(time.GetUtcNow(), loan.DueReminderAt);
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task ConcurrentSecondConfirmationsStartOneLoan()
    {
        var c = await LoanCase.AgreeAsync(site, time);
        await using var db = site.Database.Open();
        var e = c.Exchange;
        await new ExchangeWorkflow(db, time).ConfirmHandoverAsync(e.SharerId, e.Id, e.Version);
        var version = await db.Exchanges.Where(x => x.Id == e.Id).Select(x => x.Version).SingleAsync();
        await using var one = site.Database.Open();
        await using var two = site.Database.Open();
        await Task.WhenAll(new ExchangeWorkflow(one, time).ConfirmHandoverAsync(e.SeekerId, e.Id, version),
            new ExchangeWorkflow(two, time).ConfirmHandoverAsync(e.SeekerId, e.Id, version));
        Assert.Equal(ExchangeState.OnLoan, await db.Exchanges.Where(x => x.Id == e.Id).Select(x => x.State).SingleAsync());
        Assert.Equal(2, await LoanCase.Alerts(db, e.Id, "has started").CountAsync());
    }

    [Theory, Trait("AC", "AC-15"), Trait("AC", "AC-16"), Trait("AC", "AC-17")]
    [InlineData("seeker", true)]
    [InlineData("sharer", true)]
    [InlineData("seeker", false)]
    [InlineData("sharer", false)]
    public async Task SuspensionDoesNotCloseAnItemThatMayHaveChangedHands(string suspended, bool onLoan)
    {
        var c = onLoan ? await LoanCase.StartAsync(site, time) : await LoanCase.AgreeAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        if (!onLoan) await workflow.ConfirmHandoverAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version);
        var memberId = suspended == "seeker" ? c.Seeker.Id : c.Sharer.Id;
        await db.Profiles.Where(p => p.Id == memberId).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));

        await workflow.CloseForMemberAsync(memberId);
        await workflow.SweepAsync();

        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == c.Exchange.Id);
        Assert.Equal(onLoan ? ExchangeState.OnLoan : ExchangeState.Agreed, saved.State);
        Assert.Null(saved.EndedAt);
        Assert.False(await LoanCase.Alerts(db, c.Exchange.Id, "no longer active").AnyAsync());
    }

    [Fact, Trait("AC", "AC-17")]
    public async Task SuspensionStillClosesUnconfirmedItemsAndPendingProduce()
    {
        var item = await LoanCase.AgreeAsync(site, time);
        var produce = await HandoverCase.CreateAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.ConfirmHandoverAsync(produce.Sharer.Id, produce.Exchange.Id, produce.Exchange.Version);
        await db.Profiles.Where(p => p.Id == item.Seeker.Id || p.Id == produce.Seeker.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));

        await workflow.CloseForMemberAsync(item.Seeker.Id);
        await workflow.SweepAsync();

        foreach (var id in new[] { item.Exchange.Id, produce.Exchange.Id })
            Assert.Equal(ExchangeState.Closed, await db.Exchanges.Where(x => x.Id == id).Select(x => x.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-16")]
    public async Task ListingRemovalDuringALoanLeavesTheLoanOpen()
    {
        var c = await LoanCase.StartAsync(site, time);
        await using var db = site.Database.Open();
        await db.Listings.Where(l => l.Id == c.Exchange.ListingId)
            .ExecuteUpdateAsync(set => set.SetProperty(l => l.SuspensionHidden, true));
        await new ExchangeWorkflow(db, time).SweepAsync();
        Assert.Equal(ExchangeState.OnLoan, await db.Exchanges.Where(x => x.Id == c.Exchange.Id).Select(x => x.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-18")]
    public async Task LoanIsAnOutstandingObligationForBothParties()
    {
        var c = await LoanCase.StartAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        foreach (var party in new[] { c.Sharer.Id, c.Seeker.Id })
        {
            var obligation = Assert.Single(await workflow.ObligationsForMemberAsync(party));
            Assert.Equal($"/Exchanges/Details/{c.Exchange.Id}", obligation.Path);
        }
    }

    [Fact, Trait("AC", "AC-20")]
    public async Task OnlyThePartiesCanConfirmAnItemHandover()
    {
        var c = await LoanCase.AgreeAsync(site, time);
        await using var db = site.Database.Open();
        Assert.Equal(ExchangeActionOutcome.NotFound,
            (await new ExchangeWorkflow(db, time).ConfirmHandoverAsync(Guid.NewGuid(), c.Exchange.Id, c.Exchange.Version)).Outcome);
        Assert.Null(await db.Exchanges.Where(x => x.Id == c.Exchange.Id).Select(x => x.FirstConfirmedById).SingleAsync());
    }
}

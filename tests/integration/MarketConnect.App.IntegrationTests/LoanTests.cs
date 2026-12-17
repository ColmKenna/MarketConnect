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

    // A loan the Sharer has confirmed returned, so the exchange is Completed.
    public static async Task<LoanCase> ReturnAsync(RequestSite site, TimeProvider time)
    {
        var c = await StartAsync(site, time);
        await using var db = site.Database.Open();
        Assert.Equal(ExchangeActionOutcome.Done,
            (await new ExchangeWorkflow(db, time).ConfirmReturnAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version)).Outcome);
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

    private async Task<Guid> VersionAsync(MarketConnectDbContext db, Guid id) =>
        await db.Exchanges.Where(x => x.Id == id).Select(x => x.Version).SingleAsync();

    [Fact, Trait("AC", "AC-11")]
    public async Task SharerExtendsWithinBoundsAndTheSeekerIsTold()
    {
        var c = await LoanCase.StartAsync(site, time);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        var today = workflow.Today;
        foreach (var bad in new DateOnly?[] { null, c.DueOn, c.DueOn.AddDays(-1), today.AddDays(ExchangeRules.HandoverLatestDays + 1) })
        {
            var refused = await workflow.ExtendLoanAsync(e.SharerId, e.Id, e.Version, bad);
            Assert.Equal(ExchangeActionOutcome.Invalid, refused.Outcome);
            Assert.Single(refused.Errors);
        }
        Assert.Equal(ExchangeActionOutcome.NotFound,
            (await workflow.ExtendLoanAsync(e.SeekerId, e.Id, e.Version, c.DueOn.AddDays(7))).Outcome);
        Assert.Equal(c.DueOn, await db.Exchanges.Where(x => x.Id == e.Id).Select(x => x.DueOn).SingleAsync());

        var extended = await workflow.ExtendLoanAsync(e.SharerId, e.Id, e.Version, c.DueOn.AddDays(7));
        Assert.Equal(ExchangeActionOutcome.Done, extended.Outcome);
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(c.DueOn.AddDays(7), saved.DueOn);
        Assert.NotEqual(e.Version, saved.Version);
        Assert.Equal(e.SeekerId, (await LoanCase.Alerts(db, e.Id, "extended the loan").SingleAsync()).OwnerId);
        Assert.Equal(new ListingHold(c.DueOn.AddDays(7), OnLoan: true), await workflow.HoldAsync(e.ListingId));
    }

    [Fact, Trait("AC", "AC-11"), Trait("AC", "AC-19")]
    public async Task ExtendingAnOverdueLoanClearsTheFlagAndRearmsTheClock()
    {
        var c = await LoanCase.StartAsync(site, time);
        var e = c.Exchange;
        time.Advance(TimeSpan.FromDays(6));
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.SweepAsync();
        Assert.NotNull(await db.Exchanges.Where(x => x.Id == e.Id).Select(x => x.OverdueAt).SingleAsync());

        // Later than the due date but before today is still in the past.
        var past = await workflow.ExtendLoanAsync(e.SharerId, e.Id, await VersionAsync(db, e.Id), workflow.Today.AddDays(-1));
        Assert.Equal(ExchangeActionOutcome.Invalid, past.Outcome);

        var newDue = workflow.Today.AddDays(2);
        Assert.Equal(ExchangeActionOutcome.Done,
            (await workflow.ExtendLoanAsync(e.SharerId, e.Id, await VersionAsync(db, e.Id), newDue)).Outcome);
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Null(saved.OverdueAt);
        Assert.Null(saved.DueReminderAt);
        Assert.Empty(await workflow.OverdueForMemberAsync(e.SeekerId));

        await workflow.SweepAsync();
        Assert.Equal(2, await LoanCase.Alerts(db, e.Id, "is overdue").CountAsync());
        time.Advance(TimeSpan.FromDays(2));
        await workflow.SweepAsync();
        Assert.Equal(1, await LoanCase.Alerts(db, e.Id, "is due back today").CountAsync());
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task SeekerReportsAReturnOnceWithoutClosingTheLoan()
    {
        var c = await LoanCase.StartAsync(site, time);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        Assert.Equal(ExchangeActionOutcome.NotFound, (await workflow.ReportReturnAsync(e.SharerId, e.Id)).Outcome);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ReportReturnAsync(e.SeekerId, e.Id)).Outcome);
        var reportedAt = time.GetUtcNow();
        time.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ReportReturnAsync(e.SeekerId, e.Id)).Outcome);

        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(ExchangeState.OnLoan, saved.State);
        Assert.Equal(reportedAt, saved.ReturnReportedAt);
        Assert.Equal(e.Version, saved.Version);
        Assert.Equal(e.SharerId, (await LoanCase.Alerts(db, e.Id, "has been given back").SingleAsync()).OwnerId);

        time.Advance(TimeSpan.FromDays(6));
        await workflow.SweepAsync();
        Assert.Single(await workflow.OverdueForMemberAsync(e.SeekerId), l => l.ExchangeId == e.Id);
    }

    [Fact, Trait("AC", "AC-12"), Trait("AC", "AC-18")]
    public async Task SharerConfirmsTheReturnAndTheItemCanBeLentAgain()
    {
        var c = await LoanCase.StartAsync(site, time);
        var e = c.Exchange;
        time.Advance(TimeSpan.FromDays(6));
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await workflow.SweepAsync();
        Assert.Equal(ExchangeActionOutcome.NotFound, (await workflow.ConfirmReturnAsync(e.SeekerId, e.Id, e.Version)).Outcome);

        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmReturnAsync(e.SharerId, e.Id, e.Version)).Outcome);
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Equal(ExchangeState.Completed, saved.State);
        Assert.Equal(time.GetUtcNow(), saved.EndedAt);
        Assert.Null(await workflow.HoldAsync(e.ListingId));
        Assert.Null(await db.Listings.Where(l => l.Id == e.ListingId).Select(l => l.CollectedAt).SingleAsync());
        Assert.Empty(await workflow.ObligationsForMemberAsync(e.SharerId));
        Assert.Empty(await workflow.OverdueForMemberAsync(e.SeekerId));
        Assert.Equal(e.SeekerId, (await LoanCase.Alerts(db, e.Id, "confirmed the return").SingleAsync()).OwnerId);
        Assert.Equal(ExchangeActionOutcome.Ended, (await workflow.ExtendLoanAsync(e.SharerId, e.Id, saved.Version,
            workflow.Today.AddDays(3))).Outcome);

        // A later sweep can't mark the returned loan overdue, and the item can be requested and lent again.
        await workflow.SweepAsync();
        Assert.Equal(ExchangeState.Completed, await db.Exchanges.Where(x => x.Id == e.Id).Select(x => x.State).SingleAsync());
        var listing = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == e.ListingId);
        var requests = new RequestWorkflow(db, time);
        var again = await requests.SubmitAsync(e.SeekerId, listing.Id, listing.Version,
            new RequestInput("Another weekend project", workflow.Today, workflow.Today.AddDays(2), 7));
        Assert.Equal(SubmitOutcome.Created, again.Outcome);
        var version = await db.ListingRequests.Where(r => r.Id == again.RequestId).Select(r => r.Version).SingleAsync();
        Assert.Equal(RequestActionOutcome.Done, (await requests.AcceptAsync(e.SharerId, again.RequestId!.Value, version)).Outcome);
    }

    [Fact, Trait("AC", "AC-19")]
    public async Task ExtendAndReturnFromTwoTabsCommitOnce()
    {
        var c = await LoanCase.StartAsync(site, time);
        var e = c.Exchange;
        await using var one = site.Database.Open();
        await using var two = site.Database.Open();
        var results = await Task.WhenAll(
            new ExchangeWorkflow(one, time).ExtendLoanAsync(e.SharerId, e.Id, e.Version, c.DueOn.AddDays(3)),
            new ExchangeWorkflow(two, time).ConfirmReturnAsync(e.SharerId, e.Id, e.Version));
        Assert.Single(results, r => r.Outcome == ExchangeActionOutcome.Done);
        Assert.Single(results, r => r.Outcome is ExchangeActionOutcome.Changed or ExchangeActionOutcome.Ended);
        await using var db = site.Database.Open();
        Assert.Equal(1, await db.Set<ActivityEntry>().CountAsync(a => a.TargetId == e.Id &&
            a.Summary != null && (a.Summary.Contains("extended the loan") || a.Summary.Contains("confirmed the return"))));
    }
}


using System.Net;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// The loan clock against Irish calendar days. Sweeps see every loan in the shared database, so each assertion is
// about this test's exchange only.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0064")]
public sealed class LoanClockTests(RequestSite site)
{
    // 11:00 UTC on 7 Jan 2027 is 7 Jan in Ireland (GMT). The loan is then due on 10 Jan.
    private readonly FakeTimeProvider time = new(new DateTimeOffset(2027, 1, 7, 11, 0, 0, TimeSpan.Zero));

    private static IQueryable<ActivityEntry> Reminders(MarketConnectDbContext db, Guid id) =>
        LoanCase.Alerts(db, id, "is due back today");

    private static IQueryable<ActivityEntry> OverdueAlerts(MarketConnectDbContext db, Guid id) =>
        LoanCase.Alerts(db, id, "is overdue");

    private void At(int day, int hour, int minute, int month = 1, int offsetHours = 0) =>
        time.SetUtcNow(new DateTimeOffset(2027, month, day, hour, minute, 0, TimeSpan.FromHours(offsetHours)));

    private async Task SweepAsync() { await using var db = site.Database.Open(); await new ExchangeWorkflow(db, time).SweepAsync(); }

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-9")]
    public async Task RemindsOnTheDueDateAndFlagsOverdueAtMidnightOnce()
    {
        var c = await LoanCase.StartAsync(site, time);
        Assert.Equal(new DateOnly(2027, 1, 10), c.DueOn);
        await using var db = site.Database.Open();
        var e = c.Exchange.Id;

        At(9, 23, 59);
        await SweepAsync();
        Assert.Equal(0, await Reminders(db, e).CountAsync());

        At(10, 0, 0);
        await SweepAsync();
        await SweepAsync();
        var reminder = await Reminders(db, e).SingleAsync();
        Assert.Equal(c.Seeker.Id, reminder.OwnerId);

        At(10, 23, 59);
        await SweepAsync();
        Assert.Equal(0, await OverdueAlerts(db, e).CountAsync());

        At(11, 0, 0);
        await using (var one = site.Database.Open())
        await using (var two = site.Database.Open())
            await Task.WhenAll(new ExchangeWorkflow(one, time).SweepAsync(), new ExchangeWorkflow(two, time).SweepAsync());
        await SweepAsync();
        var alerts = await OverdueAlerts(db, e).ToListAsync();
        Assert.Equal(new[] { c.Seeker.Id, c.Sharer.Id }.Order(), alerts.Select(a => a.OwnerId).Order());
        Assert.Contains("can't send new requests", alerts.Single(a => a.OwnerId == c.Seeker.Id).Summary);
        Assert.Equal(1, await Reminders(db, e).CountAsync());
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e);
        Assert.Equal(time.GetUtcNow(), saved.OverdueAt);
    }

    [Fact, Trait("AC", "AC-9")]
    public async Task OverdueStartsAtIrishMidnightAcrossTheSpringClockChange()
    {
        // 28 Mar 2027 is the first day of Irish summer time, so midnight after it is 23:00 UTC.
        At(25, 11, 0, month: 3);
        var c = await LoanCase.StartAsync(site, time);
        Assert.Equal(new DateOnly(2027, 3, 28), c.DueOn);
        await using var db = site.Database.Open();

        At(28, 22, 59, month: 3);
        await SweepAsync();
        Assert.Equal(0, await OverdueAlerts(db, c.Exchange.Id).CountAsync());

        At(28, 23, 0, month: 3);
        await SweepAsync();
        Assert.Equal(2, await OverdueAlerts(db, c.Exchange.Id).CountAsync());
    }

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-9")]
    public async Task AfterDowntimeTheStaleReminderIsSkippedAndOverdueFlagsOnce()
    {
        var c = await LoanCase.StartAsync(site, time);
        At(14, 9, 0);
        await SweepAsync();
        await SweepAsync();
        await using var db = site.Database.Open();
        Assert.Equal(0, await Reminders(db, c.Exchange.Id).CountAsync());
        Assert.Equal(2, await OverdueAlerts(db, c.Exchange.Id).CountAsync());
        Assert.NotNull(await db.Exchanges.Where(x => x.Id == c.Exchange.Id).Select(x => x.DueReminderAt).SingleAsync());
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task OverdueLoanNeverEscalates()
    {
        var c = await LoanCase.StartAsync(site, time);
        At(11, 0, 0);
        await SweepAsync();
        await using var db = site.Database.Open();
        var before = await db.Set<ActivityEntry>().CountAsync(a => a.TargetId == c.Exchange.Id);
        for (var day = 1; day <= 30; day++)
        {
            time.Advance(TimeSpan.FromDays(1));
            await SweepAsync();
        }
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == c.Exchange.Id);
        Assert.Equal(ExchangeState.OnLoan, saved.State);
        Assert.Null(saved.EndedAt);
        Assert.Equal(before, await db.Set<ActivityEntry>().CountAsync(a => a.TargetId == c.Exchange.Id));
        Assert.False(await db.ModerationCases.AnyAsync(m => m.SubjectId == c.Exchange.Id || m.SubjectId == c.Exchange.ListingId));
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task OverdueSeekerCannotRequestUntilTheLoanIsResolved()
    {
        var c = await LoanCase.StartAsync(site, time);
        await using var db = site.Database.Open();
        var other = new Listing
        {
            Id = Guid.NewGuid(), OwnerId = c.Sharer.Id, Kind = OfferKind.Item, Title = "Ladder",
            Description = "Six rungs", PickupId = Localities.Find("Maynooth")!.Id
        };
        db.Listings.Add(other);
        await db.SaveChangesAsync();
        var requests = new RequestWorkflow(db, time);
        RequestInput Input() => new("Painting the back wall", ListingVisibility.Today(time), null, 7);

        At(11, 0, 0);
        var refused = await requests.SubmitAsync(c.Seeker.Id, other.Id, other.Version, Input());
        Assert.Equal(SubmitOutcome.Overdue, refused.Outcome);
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == other.Id));
        var overdue = Assert.Single(await new ExchangeWorkflow(db, time).OverdueForMemberAsync(c.Seeker.Id),
            l => l.ExchangeId == c.Exchange.Id);
        Assert.True(overdue.Borrowed);

        // The Sharer may still request, and an extension lifts the Seeker's block.
        await db.Exchanges.Where(x => x.Id == c.Exchange.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.DueOn, new DateOnly(2027, 1, 20)));
        Assert.Equal(SubmitOutcome.Created, (await requests.SubmitAsync(c.Seeker.Id, other.Id, other.Version, Input())).Outcome);
    }

    [Fact, Trait("AC", "AC-9"), Trait("AC", "AC-10")]
    public async Task RequestFormAndActivityExplainTheOverdueLoan()
    {
        // Started in the past so it is overdue on the site's real clock.
        var past = new FakeTimeProvider(DateTimeOffset.UtcNow.AddDays(-10));
        var c = await LoanCase.StartAsync(site, past);
        Guid listingId;
        await using (var db = site.Database.Open())
        {
            var other = new Listing
            {
                Id = Guid.NewGuid(), OwnerId = c.Sharer.Id, Kind = OfferKind.Item, Title = "Ladder",
                Description = "Six rungs", PickupId = Localities.Find("Maynooth")!.Id
            };
            db.Listings.Add(other);
            await db.SaveChangesAsync();
            listingId = other.Id;
            await db.Set<ActivityEntry>().Where(a => a.OwnerId == c.Seeker.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(a => a.Seen, true));
        }
        using var james = site.Client(c.Seeker.Subject);
        var form = WebUtility.HtmlDecode(await james.GetStringAsync($"/Listings/Request/{listingId}"));
        Assert.Contains("Resolve your overdue loan", form);
        Assert.Contains($"/Exchanges/Details/{c.Exchange.Id}#loan", form);
        Assert.DoesNotContain("Send request", form);

        var activity = WebUtility.HtmlDecode(await james.GetStringAsync("/Activity"));
        Assert.Contains("Needs attention", activity);
        Assert.Contains("Overdue", activity);
        Assert.Contains("can't send new requests", activity);
        using var sarah = site.Client(c.Sharer.Subject);
        Assert.Contains("Lent out", await sarah.GetStringAsync("/Activity"));
        Assert.Contains("Overdue", WebUtility.HtmlDecode(await sarah.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}")));
    }
}

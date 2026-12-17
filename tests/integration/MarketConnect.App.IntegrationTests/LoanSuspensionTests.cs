using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Wind-down access: a suspended party keeps only their own items tracked to the return.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0064")]
public sealed class LoanSuspensionTests(RequestSite site)
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);

    private async Task SuspendAsync(Guid memberId, bool suspended = true)
    {
        await using var db = site.Database.Open();
        await db.Profiles.Where(p => p.Id == memberId).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.Suspended, suspended)
            .SetProperty(p => p.SuspendedAt, suspended ? time.GetUtcNow() : null));
    }

    private async Task NotifyAsync(Guid memberId)
    {
        await using var db = site.Database.Open();
        await new ExchangeSuspensionNotifier(new ExchangeWorkflow(db, time), NullLogger<ExchangeSuspensionNotifier>.Instance)
            .NotifyAsync(memberId, Guid.NewGuid(), default);
    }

    private static string Token(string html)
    {
        using var document = new HtmlParser().ParseDocument(html);
        return document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, Guid id, string handler, string html,
        Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = Token(html);
        return client.PostAsync($"/Exchanges/Details/{id}?handler={handler}", new FormUrlEncodedContent(fields));
    }

    [Fact, Trait("AC", "AC-15"), Trait("AC", "AC-20")]
    public async Task SuspendedBorrowerReachesOnlyTheirOwnLoan()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var other = await HandoverCase.CreateAsync(site, TimeProvider.System, OfferKind.Item);
        // James's other exchange, before handover, closes on suspension as in M7.
        await using (var db = site.Database.Open())
            await db.Exchanges.Where(e => e.Id == other.Exchange.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.SeekerId, c.Seeker.Id));
        using var james = site.Client(c.Seeker.Subject, session: true);
        var loanPage = await james.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}");
        await SuspendAsync(c.Seeker.Id);
        await NotifyAsync(c.Seeker.Id);

        using var own = await james.GetAsync($"/Exchanges/Details/{c.Exchange.Id}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        var html = WebUtility.HtmlDecode(await own.Content.ReadAsStringAsync());
        Assert.Contains("Back to your account", html);
        Assert.DoesNotContain("href=\"/Discover\"", html);
        Assert.Contains("I've given it back", html);

        foreach (var path in new[] { $"/Exchanges/Details/{other.Exchange.Id}", $"/Exchanges/Details/{Guid.NewGuid()}",
                     "/Exchanges", "/Activity", "/Requests", "/Discover", $"/Listings/Details/{c.Exchange.ListingId}",
                     $"/Exchanges/Review/{c.Exchange.Id}", $"/profiles/{c.Sharer.Id}" })
        {
            using var blocked = await james.GetAsync(path);
            Assert.Equal((HttpStatusCode.Redirect, "/Suspended"), (blocked.StatusCode, blocked.Headers.Location?.OriginalString));
        }
        using var forged = await PostAsync(james, other.Exchange.Id, "Message", loanPage, new() { ["Body"] = "Still there?" });
        Assert.Equal("/Suspended", forged.Headers.Location?.OriginalString);

        var suspended = WebUtility.HtmlDecode(await james.GetStringAsync("/Suspended"));
        Assert.Contains($"href=\"/Exchanges/Details/{c.Exchange.Id}\">Borrowed: Garden share</a>", suspended);
        Assert.Contains($"due back by {RequestDisplay.Date(c.DueOn)}", suspended);
        Assert.DoesNotContain(other.Exchange.Id.ToString(), suspended);

        using var message = await PostAsync(james, c.Exchange.Id, "Message", html, new() { ["Body"] = "I'll drop it back Friday" });
        Assert.Equal(HttpStatusCode.Redirect, message.StatusCode);
        using var report = await PostAsync(james, c.Exchange.Id, "ReportReturn", html, new() { ["ReportReturn"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, report.StatusCode);
        await using var check = site.Database.Open();
        Assert.True(await check.ExchangeMessages.AnyAsync(m => m.ExchangeId == c.Exchange.Id && m.AuthorId == c.Seeker.Id));
        var loan = await check.Exchanges.AsNoTracking().SingleAsync(e => e.Id == c.Exchange.Id);
        Assert.Equal(ExchangeState.OnLoan, loan.State);
        Assert.NotNull(loan.ReturnReportedAt);
    }

    [Fact, Trait("AC", "AC-15")]
    public async Task LenderIsToldTheLoanContinuesAndCanStillExtendAndConfirmReturn()
    {
        var c = await LoanCase.StartAsync(site, time);
        await SuspendAsync(c.Seeker.Id);
        await NotifyAsync(c.Seeker.Id);
        await NotifyAsync(c.Seeker.Id);

        await using var db = site.Database.Open();
        var alerts = await LoanCase.Alerts(db, c.Exchange.Id, "continues").ToListAsync();
        var alert = Assert.Single(alerts);
        Assert.Equal(c.Sharer.Id, alert.OwnerId);
        Assert.Equal("The loan of “Garden share” continues. You can still message James, extend the loan or confirm its return.",
            alert.Summary);
        Assert.Equal(ExchangeState.OnLoan, await db.Exchanges.Where(e => e.Id == c.Exchange.Id).Select(e => e.State).SingleAsync());

        var workflow = new ExchangeWorkflow(db, time);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.SendMessageAsync(c.Sharer.Id, c.Exchange.Id, "Any news?")).Outcome);
        var extended = await workflow.ExtendLoanAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version, c.DueOn.AddDays(3));
        Assert.Equal(ExchangeActionOutcome.Done, extended.Outcome);
        var version = await db.Exchanges.Where(e => e.Id == c.Exchange.Id).Select(e => e.Version).SingleAsync();
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmReturnAsync(c.Sharer.Id, c.Exchange.Id, version)).Outcome);
    }

    [Fact, Trait("AC", "AC-16")]
    public async Task SuspendedLenderKeepsTheirLoanAndTheListingStaysHiddenAfterReturn()
    {
        var c = await LoanCase.StartAsync(site, time);
        await using var db = site.Database.Open();
        await db.Listings.Where(l => l.Id == c.Exchange.ListingId).ExecuteUpdateAsync(set => set.SetProperty(l => l.SuspensionHidden, true));
        await SuspendAsync(c.Sharer.Id);
        await NotifyAsync(c.Sharer.Id);

        var alert = await LoanCase.Alerts(db, c.Exchange.Id, "continues").SingleAsync();
        Assert.Equal(c.Seeker.Id, alert.OwnerId);
        Assert.Equal("The loan of “Garden share” continues. Arrange its return with Sarah in the exchange conversation, then report it returned.",
            alert.Summary);
        Assert.DoesNotContain("suspend", alert.Summary!, StringComparison.OrdinalIgnoreCase);
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.TargetId == c.Exchange.Id && a.OwnerId == c.Sharer.Id &&
            a.Summary!.Contains("continues")));

        var workflow = new ExchangeWorkflow(db, time);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.SendMessageAsync(c.Seeker.Id, c.Exchange.Id, "When suits?")).Outcome);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ReportReturnAsync(c.Seeker.Id, c.Exchange.Id)).Outcome);
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.SendMessageAsync(c.Sharer.Id, c.Exchange.Id, "Got it")).Outcome);
        Assert.Equal(ExchangeActionOutcome.Done,
            (await workflow.ExtendLoanAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version, c.DueOn.AddDays(1))).Outcome);
        var version = await db.Exchanges.Where(e => e.Id == c.Exchange.Id).Select(e => e.Version).SingleAsync();
        Assert.Equal(ExchangeActionOutcome.Done, (await workflow.ConfirmReturnAsync(c.Sharer.Id, c.Exchange.Id, version)).Outcome);

        Assert.False(await db.Listings.WhereCurrent(ListingVisibility.Today(time)).AnyAsync(l => l.Id == c.Exchange.ListingId));
        // Wind-down access ends with the loan.
        Assert.False(await workflow.HasWindDownAccessAsync(c.Sharer.Id, c.Exchange.Id));
    }

    [Theory, Trait("AC", "AC-17")]
    [InlineData("seeker", "confirm")]
    [InlineData("sharer", "confirm")]
    [InlineData("seeker", "cancel")]
    [InlineData("sharer", "cancel")]
    public async Task PendingItemHandoverContinuesThroughSuspension(string suspended, string finish)
    {
        var c = await LoanCase.AgreeAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        Assert.Equal(ExchangeActionOutcome.Done,
            (await workflow.ConfirmHandoverAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version)).Outcome);
        var memberId = suspended == "seeker" ? c.Seeker.Id : c.Sharer.Id;
        var activeId = suspended == "seeker" ? c.Sharer.Id : c.Seeker.Id;
        await SuspendAsync(memberId);
        await NotifyAsync(memberId);
        await workflow.SweepAsync();

        var alert = await LoanCase.Alerts(db, c.Exchange.Id, "continues").SingleAsync();
        Assert.Equal(activeId, alert.OwnerId);
        Assert.StartsWith("The exchange for “Garden share” continues. You can still confirm the handover, cancel it or message", alert.Summary);
        Assert.True(await workflow.HasWindDownAccessAsync(memberId, c.Exchange.Id));
        foreach (var party in new[] { memberId, activeId })
            Assert.Equal(ExchangeActionOutcome.Done, (await workflow.SendMessageAsync(party, c.Exchange.Id, "Still on?")).Outcome);

        var pending = await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == c.Exchange.Id);
        Assert.Equal(ExchangeState.Agreed, pending.State);
        var result = finish == "confirm"
            ? await workflow.ConfirmHandoverAsync(c.Seeker.Id, c.Exchange.Id, pending.Version)
            : await workflow.EndAsync(memberId, c.Exchange.Id, pending.Version, ExchangeEndReason.PlansChanged, null);
        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        Assert.Equal(finish == "confirm" ? ExchangeState.OnLoan : ExchangeState.Cancelled,
            await db.Exchanges.Where(e => e.Id == c.Exchange.Id).Select(e => e.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-17")]
    public async Task SuspendedPartyGetsNoTermsActionsOrRemindersAndUnconfirmedItemsStillClose()
    {
        var c = await LoanCase.AgreeAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        await SuspendAsync(c.Seeker.Id);
        await NotifyAsync(c.Seeker.Id);

        Assert.False(await workflow.HasWindDownAccessAsync(c.Seeker.Id, c.Exchange.Id));
        Assert.Equal(ExchangeState.Closed, await db.Exchanges.Where(e => e.Id == c.Exchange.Id).Select(e => e.State).SingleAsync());
        Assert.False(await LoanCase.Alerts(db, c.Exchange.Id, "continues").AnyAsync());
        Assert.Equal(ExchangeActionOutcome.Ended,
            (await workflow.SendMessageAsync(c.Seeker.Id, c.Exchange.Id, "Hello?")).Outcome);
    }

    [Fact, Trait("AC", "AC-15")]
    public async Task HandoverReminderSkipsAPendingItemWithASuspendedParty()
    {
        var c = await LoanCase.AgreeAsync(site, time);
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, time);
        Assert.Equal(ExchangeActionOutcome.Done,
            (await workflow.ConfirmHandoverAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version)).Outcome);
        await SuspendAsync(c.Seeker.Id);

        time.Advance(TimeSpan.FromHours(25));
        await workflow.SweepAsync();

        Assert.False(await LoanCase.Alerts(db, c.Exchange.Id, "Reminder to confirm").AnyAsync());
        Assert.Equal(ExchangeState.Agreed, await db.Exchanges.Where(e => e.Id == c.Exchange.Id).Select(e => e.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-15")]
    public async Task ReinstatementRestoresNormalAccess()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        using var james = site.Client(c.Seeker.Subject, session: true);
        await SuspendAsync(c.Seeker.Id);
        using (var blocked = await james.GetAsync("/Exchanges"))
            Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);

        await SuspendAsync(c.Seeker.Id, suspended: false);

        using var list = await james.GetAsync("/Exchanges");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var page = WebUtility.HtmlDecode(await james.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}"));
        Assert.Contains("All exchanges", page);
        Assert.DoesNotContain("Back to your account", page);
        using var suspended = await james.GetAsync("/Suspended");
        Assert.Equal("/", suspended.Headers.Location?.OriginalString);
    }
}

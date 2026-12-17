using System.Data.Common;
using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class HandoverPageTests(RequestSite site)
{
    private static async Task<HttpResponseMessage> Confirm(HttpClient client, Exchange e, string html)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var token = document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var version = document.QuerySelector("form[action*='handler=Handover'] input[name=Version]")?.GetAttribute("value")
            ?? e.Version.ToString();
        return await client.PostAsync($"/Exchanges/Details/{e.Id}?handler=Handover",
            new FormUrlEncodedContent(new Dictionary<string, string>
                { ["__RequestVerificationToken"] = token, ["Version"] = version }));
    }

    [Theory, Trait("AC", "AC-1"), Trait("AC", "AC-18")]
    [InlineData(true, "I've handed over the produce")]
    [InlineData(false, "I've collected the produce")]
    public async Task ConfirmationRequiresExplicitSecondStep(bool sharer, string label)
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        using var client = site.Client(sharer ? c.Sharer.Subject : c.Seeker.Subject);
        var initial = await client.GetStringAsync(path);
        Assert.Contains(label, WebUtility.HtmlDecode(initial));
        Assert.DoesNotContain("handler=Handover", initial);
        var warning = await client.GetStringAsync(path + "?confirmHandover=true");
        Assert.Contains("cannot be cancelled", warning);
        Assert.Contains("Go back", warning);
        Assert.Contains("handler=Handover", warning);
        await using var db = site.Database.Open();
        Assert.Null((await db.Exchanges.SingleAsync(x => x.Id == c.Exchange.Id)).FirstConfirmedById);
        using var response = await Confirm(client, c.Exchange, warning);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var other = site.Client(sharer ? c.Seeker.Subject : c.Sharer.Subject);
        foreach (var reader in new[] { client, other })
        {
            var html = await reader.GetStringAsync(path + "?proposeOpen=true");
            Assert.Contains(sharer ? "Sarah has confirmed" : "James has confirmed", html);
            Assert.Contains(sharer ? "Waiting for James" : "Waiting for Sarah", html);
            Assert.DoesNotContain("Propose a change", html);
            Assert.Contains("Cancel exchange", html);
        }
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task DisabledPreviewHidesConfirmationAndRejectsDirectSubmission()
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
        var e = c.Exchange;
        await using var host = site.WithSetting("Features:Handover", "false");
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Sharer.Subject);
        var html = await client.GetStringAsync($"/Exchanges/Details/{e.Id}?confirmHandover=true");
        Assert.DoesNotContain("handler=Handover", html);
        Assert.DoesNotContain("handover-action", html);
        Assert.Contains("Cancel exchange", html);
        using var result = await Confirm(client, e, html);
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        await using var db = site.Database.Open();
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == e.Id);
        Assert.Null(saved.FirstConfirmedById);
        Assert.Equal(e.Version, saved.Version);
    }

    private sealed class HandoverOutage(bool failReload) : DbCommandInterceptor
    {
        public bool Offline { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Offline && command.CommandText.Contains("Exchanges", StringComparison.Ordinal))
            {
                Offline = failReload;
                throw new DbUpdateException("Exchange unavailable");
            }
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Theory, Trait("AC", "AC-1"), Trait("AC", "AC-2"), Trait("AC", "AC-18")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedConfirmationLetsMemberRetryWithoutDuplicatingTheAlert(bool failReload)
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
        var e = c.Exchange;
        var outage = new HandoverOutage(failReload);
        await using var host = site.WithInterceptor(outage);
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Sharer.Subject);
        var path = $"/Exchanges/Details/{e.Id}";
        var warning = await client.GetStringAsync(path + "?confirmHandover=true");
        await using var db = site.Database.Open();
        var alerts = db.Set<ActivityEntry>().Where(a => a.TargetId == e.Id);
        var before = await alerts.CountAsync();

        outage.Offline = true;
        using var failed = await Confirm(client, e, warning);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        var html = await failed.Content.ReadAsStringAsync();
        Assert.Contains("role=\"alert\"", html);
        Assert.Null(await db.Exchanges.Where(x => x.Id == e.Id).Select(x => x.FirstConfirmedById).SingleAsync());
        Assert.Equal(before, await alerts.CountAsync());

        outage.Offline = false;
        if (failReload)
        {
            Assert.Contains("Retry confirming collection", html);
            Assert.Contains("Reload the exchange", html);
            using var document = new HtmlParser().ParseDocument(html);
            var form = document.QuerySelector("form[action*='handler=Handover']")!;
            Assert.Equal(e.Version.ToString(), form.QuerySelector("input[name=Version]")!.GetAttribute("value"));
        }
        else
        {
            Assert.Contains("Check the latest terms", html);
            Assert.Contains("handover-action", html);
            html = await client.GetStringAsync(path + "?confirmHandover=true");
        }
        using var retry = await Confirm(client, e, html);
        Assert.Equal(HttpStatusCode.Redirect, retry.StatusCode);
        Assert.Contains("Waiting for James", await client.GetStringAsync(retry.Headers.Location));
        Assert.Equal(before + 1, await alerts.CountAsync());
    }

    [Fact, Trait("AC", "AC-19")]
    public async Task ChangedTermsRequireFreshConfirmationFromAnOlderTab()
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
        var e = c.Exchange;
        using var client = site.Client(c.Sharer.Subject);
        var path = $"/Exchanges/Details/{e.Id}";
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, TimeProvider.System);
        await workflow.ProposeAsync(e.SeekerId, e.Id, e.Version, new TermsInput(c.Day, null, 3, null));
        var pending = await db.TermsProposals.SingleAsync(p => p.ExchangeId == e.Id && p.IsChange);
        var warning = await client.GetStringAsync(path + "?confirmHandover=true");
        Assert.Contains("handler=Handover", warning);

        var accepted = await workflow.RespondAsync(e.SharerId, pending.Id, true);
        Assert.Equal(ExchangeActionOutcome.Done, accepted.Outcome);
        var before = await db.Set<ActivityEntry>().CountAsync(a => a.TargetId == e.Id);
        using var result = await Confirm(client, e, warning);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Contains("Check the current agreement", await client.GetStringAsync(result.Headers.Location));
        var saved = await workflow.LoadForPartyAsync(e.SharerId, e.Id);
        Assert.Equal(pending.Id, saved!.AgreedProposalId);
        Assert.Null(saved.FirstConfirmedById);
        Assert.Equal(before, await db.Set<ActivityEntry>().CountAsync(a => a.TargetId == e.Id));
    }

    [Theory, Trait("AC", "AC-7")]
    [InlineData("visitor")]
    [InlineData("unrelated")]
    [InlineData("suspended")]
    [InlineData("negotiating")]
    // Items were ineligible until US-0064 made their handover start a loan (LoanTests, LoanPageTests).
    public async Task IneligibleConfirmationIsRejected(string reason)
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System, OfferKind.Produce, reason != "negotiating");
        await using var db = site.Database.Open();
        using var client = site.Client(c.Sharer.Subject);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        var html = await client.GetStringAsync(path);
        if (reason == "visitor")
        {
            using var visitor = site.Client(null);
            using var result = await visitor.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode);
            using var post = await visitor.PostAsync(path + "?handler=Handover", null);
            Assert.Equal(HttpStatusCode.Unauthorized, post.StatusCode);
        }
        else if (reason == "unrelated")
        {
            var other = await HandoverCase.CreateAsync(site, TimeProvider.System);
            using var outsider = site.Client(other.Seeker.Subject);
            using var result = await outsider.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
            var own = await outsider.GetStringAsync($"/Exchanges/Details/{other.Exchange.Id}");
            using var post = await Confirm(outsider, c.Exchange, own);
            Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        }
        else
        {
            if (reason == "suspended")
                await db.Profiles.Where(p => p.Id == c.Sharer.Id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Suspended, true));
            else
                Assert.DoesNotContain("confirmHandover", html);
            using var response = await Confirm(client, c.Exchange, html);
            Assert.Equal(reason == "suspended" ? HttpStatusCode.Redirect : HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Null((await db.Exchanges.SingleAsync(x => x.Id == c.Exchange.Id)).FirstConfirmedById);
    }
}

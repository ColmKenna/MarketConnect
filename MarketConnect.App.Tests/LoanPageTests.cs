using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0064")]
public sealed class LoanPageTests(RequestSite site)
{
    private static string Token(string html)
    {
        using var document = new HtmlParser().ParseDocument(html);
        return document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
    }

    private static Task<HttpResponseMessage> Post(HttpClient client, Guid id, string handler, string html,
        Dictionary<string, string>? fields = null)
    {
        var form = new Dictionary<string, string>(fields ?? []) { ["__RequestVerificationToken"] = Token(html) };
        return client.PostAsync($"/Exchanges/Details/{id}?handler={handler}", new FormUrlEncodedContent(form));
    }

    [Theory, Trait("AC", "AC-1")]
    [InlineData(true, "I've handed over the item")]
    [InlineData(false, "I've received the item")]
    public async Task ItemHandoverUsesRoleWordingAndShowsTheReturnByDate(bool sharer, string label)
    {
        var c = await LoanCase.AgreeAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        using var client = site.Client(sharer ? c.Sharer.Subject : c.Seeker.Subject);
        var initial = WebUtility.HtmlDecode(await client.GetStringAsync(path));
        Assert.Contains(label, initial);
        Assert.Contains("Handover", initial);
        Assert.DoesNotContain("produce", initial);
        var warning = WebUtility.HtmlDecode(await client.GetStringAsync(path + "?confirmHandover=true"));
        Assert.Contains($"return by {RequestDisplay.Date(c.DueOn)}", warning);
        Assert.Contains("the loan starts and the exchange cannot be cancelled", warning);
        Assert.Contains("Go back", warning);
        await using var db = site.Database.Open();
        Assert.Null(await db.Exchanges.Where(x => x.Id == c.Exchange.Id).Select(x => x.FirstConfirmedById).SingleAsync());
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task LoanPageShowsTheDueDateAndOffersNoCancellation()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        foreach (var subject in new[] { c.Sharer.Subject, c.Seeker.Subject })
        {
            using var client = site.Client(subject);
            var html = WebUtility.HtmlDecode(await client.GetStringAsync(path + "?confirmEnd=true"));
            Assert.Contains("On loan", html);
            Assert.Contains($"due back by {RequestDisplay.Date(c.DueOn)}", html);
            Assert.Contains("This loan can't be cancelled", html);
            Assert.DoesNotContain("handler=End", html);
            Assert.DoesNotContain("handover-action", html);
            Assert.Contains("handler=Message", html);

            using var refused = await Post(client, c.Exchange.Id, "End", html, new()
                { ["Version"] = c.Exchange.Version.ToString(), ["EndReason"] = nameof(ExchangeEndReason.PlansChanged) });
            Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
            var after = WebUtility.HtmlDecode(await client.GetStringAsync(path));
            Assert.Contains("the exchange can't be cancelled", after);
        }
        await using var db = site.Database.Open();
        Assert.Equal(ExchangeState.OnLoan, await db.Exchanges.Where(x => x.Id == c.Exchange.Id).Select(x => x.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task SwitchOffHidesItemHandoverAndRejectsDirectSubmission()
    {
        var c = await LoanCase.AgreeAsync(site, TimeProvider.System);
        await using var host = site.WithSetting("Features:Handover", "false");
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Sharer.Subject);
        var html = await client.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}?confirmHandover=true");
        Assert.DoesNotContain("handler=Handover", html);
        using var result = await Post(client, c.Exchange.Id, "Handover", html, new() { ["Version"] = c.Exchange.Version.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
    }

    [Fact, Trait("AC", "AC-20")]
    public async Task OthersCannotSeeTheLoan()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        await using (var db = site.Database.Open())
        {
            db.Profiles.Add(new SharingProfile { Issuer = site.Issuer, Subject = "stranger-" + Guid.NewGuid(), ProfileName = "Aoife" });
            await db.SaveChangesAsync();
        }
        await using var read = site.Database.Open();
        var stranger = await read.Profiles.Where(p => p.ProfileName == "Aoife" && p.Issuer == site.Issuer)
            .Select(p => p.Subject).FirstAsync();
        using var member = site.Client(stranger);
        using var visitor = site.Client(null);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/Exchanges/Details/{c.Exchange.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync($"/Exchanges/Details/{c.Exchange.Id}")).StatusCode);
    }

    [Fact, Trait("AC", "AC-11"), Trait("AC", "AC-12"), Trait("AC", "AC-13"), Trait("AC", "AC-20")]
    public async Task EachPartySeesOnlyTheirLoanActions()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        using var sarah = site.Client(c.Sharer.Subject);
        using var james = site.Client(c.Seeker.Subject);
        var lender = WebUtility.HtmlDecode(await sarah.GetStringAsync(path));
        Assert.Contains("Confirm return", lender);
        Assert.Contains("handler=Extend", lender);
        Assert.DoesNotContain("I've given it back", lender);
        var borrower = WebUtility.HtmlDecode(await james.GetStringAsync(path));
        Assert.Contains("I've given it back", borrower);
        Assert.Contains("To change the due date, ask Sarah in the conversation", borrower);
        Assert.DoesNotContain("handler=Extend", borrower);
        Assert.DoesNotContain("handler=ConfirmReturn", borrower);

        var version = new Dictionary<string, string> { ["Version"] = c.Exchange.Version.ToString() };
        using (var forged = await Post(james, c.Exchange.Id, "ConfirmReturn", borrower, version))
            Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        using (var forged = await Post(james, c.Exchange.Id, "Extend", borrower,
                   new(version) { ["NewDueOn"] = c.DueOn.AddDays(5).ToString("yyyy-MM-dd") }))
            Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        using (var forged = await Post(sarah, c.Exchange.Id, "ReportReturn", lender))
            Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);
        await using var db = site.Database.Open();
        var saved = await db.Exchanges.AsNoTracking().SingleAsync(x => x.Id == c.Exchange.Id);
        Assert.Equal((ExchangeState.OnLoan, c.DueOn, (DateTimeOffset?)null), (saved.State, saved.DueOn!.Value, saved.ReturnReportedAt));
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ExtensionShowsRejectedDatesAndThenTheNewDueDate()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        using var sarah = site.Client(c.Sharer.Subject);
        var html = await sarah.GetStringAsync(path);
        Dictionary<string, string> Fields(DateOnly due) => new()
            { ["Version"] = c.Exchange.Version.ToString(), ["NewDueOn"] = due.ToString("yyyy-MM-dd") };

        using var rejected = await Post(sarah, c.Exchange.Id, "Extend", html, Fields(c.DueOn));
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Contains("Choose a date later than the current due date", WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync()));

        using var extended = await Post(sarah, c.Exchange.Id, "Extend", html, Fields(c.DueOn.AddDays(4)));
        Assert.Equal(HttpStatusCode.Redirect, extended.StatusCode);
        Assert.EndsWith("#loan", extended.Headers.Location!.ToString());
        var after = WebUtility.HtmlDecode(await sarah.GetStringAsync(path));
        Assert.Contains("Loan extended.", after);
        Assert.Contains($"due back by {RequestDisplay.Date(c.DueOn.AddDays(4))}", after);
    }

    [Fact, Trait("AC", "AC-12"), Trait("AC", "AC-13"), Trait("AC", "AC-21")]
    public async Task ReportThenConfirmReturnThroughInlineSteps()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var path = $"/Exchanges/Details/{c.Exchange.Id}";
        using var james = site.Client(c.Seeker.Subject);
        var step = WebUtility.HtmlDecode(await james.GetStringAsync(path + "?reportReturn=true"));
        Assert.Contains("Only Sarah can close the", step);
        Assert.Contains("Go back", step);
        using (var reported = await Post(james, c.Exchange.Id, "ReportReturn", step))
            Assert.Equal(HttpStatusCode.Redirect, reported.StatusCode);
        var waiting = WebUtility.HtmlDecode(await james.GetStringAsync(path));
        Assert.Contains("Return reported", waiting);
        Assert.Contains("Waiting for Sarah to confirm the return", waiting);
        Assert.DoesNotContain("I've given it back", waiting);

        using var sarah = site.Client(c.Sharer.Subject);
        var confirm = WebUtility.HtmlDecode(await sarah.GetStringAsync(path + "?confirmReturn=true"));
        Assert.Contains("came back in acceptable condition", confirm);
        Assert.Contains("leave the loan open and talk to James", confirm);
        Assert.Contains("Return reported", confirm);
        using (var returned = await Post(sarah, c.Exchange.Id, "ConfirmReturn", confirm,
                   new() { ["Version"] = c.Exchange.Version.ToString() }))
            Assert.Equal(HttpStatusCode.Redirect, returned.StatusCode);
        foreach (var client in new[] { sarah, james })
        {
            var done = WebUtility.HtmlDecode(await client.GetStringAsync(path));
            Assert.Contains("Returned", done);
            Assert.Contains("Sarah confirmed the return", done);
            Assert.DoesNotContain("handler=Extend", done);
            Assert.DoesNotContain("handler=Message", done);
        }
    }

    [Fact, Trait("AC", "AC-20")]
    public async Task SwitchOffRejectsLoanActions()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        await using var host = site.WithSetting("Features:Handover", "false");
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Sharer.Subject);
        var html = await client.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}");
        Assert.DoesNotContain("handler=Extend", html);
        using var result = await Post(client, c.Exchange.Id, "ConfirmReturn", html, new() { ["Version"] = c.Exchange.Version.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
    }
}


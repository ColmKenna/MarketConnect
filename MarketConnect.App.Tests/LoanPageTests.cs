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
}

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

    // Gives the loan's listing a unique title, so search finds it among other tests' listings.
    private async Task<string> RetitleAsync(Guid listingId)
    {
        var title = $"Drill {Guid.NewGuid():N}";
        await using var db = site.Database.Open();
        await db.Listings.Where(l => l.Id == listingId).ExecuteUpdateAsync(set => set.SetProperty(l => l.Title, title));
        return title;
    }

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-20")]
    public async Task ListingProfileAndMyListingsShowOnlyTheDueDate()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var marker = $"On loan · back by {RequestDisplay.Date(c.DueOn)}";
        using var visitor = site.Client(null);
        using var sarah = site.Client(c.Sharer.Subject);
        var other = await LoanCase.AgreeAsync(site, TimeProvider.System);
        using var aoife = site.Client(other.Seeker.Subject);
        foreach (var client in new[] { visitor, aoife, sarah })
        {
            var details = WebUtility.HtmlDecode(await client.GetStringAsync($"/Listings/Details/{c.Exchange.ListingId}"));
            Assert.Contains(marker, details);
            Assert.DoesNotContain("Request this listing", details);
            Assert.DoesNotContain("James", details);
        }
        var profile = WebUtility.HtmlDecode(await aoife.GetStringAsync($"/profiles/{c.Sharer.Id}"));
        Assert.Contains(marker, profile);
        Assert.DoesNotContain("James", profile);
        Assert.Contains(marker, WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine")));
    }

    [Fact, Trait("AC", "AC-4")]
    public async Task SearchMarksOnLoanItemsAndAvailableNowLeavesThemOut()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var title = await RetitleAsync(c.Exchange.ListingId);
        var pending = await LoanCase.AgreeAsync(site, TimeProvider.System);
        var pendingTitle = await RetitleAsync(pending.Exchange.ListingId);
        using var visitor = site.Client(null);

        var all = WebUtility.HtmlDecode(await visitor.GetStringAsync($"/Discover?AreaName=Maynooth&Keyword={title}"));
        Assert.Contains(title, all);
        Assert.Contains($"On loan · back by {RequestDisplay.Date(c.DueOn)}", all);
        Assert.Contains("Available now only", all);
        var now = WebUtility.HtmlDecode(await visitor.GetStringAsync($"/Discover?AreaName=Maynooth&Keyword={title}&AvailableNow=true"));
        Assert.DoesNotContain(title, now.Replace($"value=\"{title}\"", ""));
        var held = WebUtility.HtmlDecode(await visitor.GetStringAsync($"/Discover?AreaName=Maynooth&Keyword={pendingTitle}"));
        Assert.Contains("It’s quiet here", held);
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task ExchangesListBorrowedAndLentOutLoansSoonestDueFirst()
    {
        var drill = await LoanCase.StartAsync(site, TimeProvider.System);
        var ladder = await LoanCase.StartAsync(site, TimeProvider.System);
        await using (var db = site.Database.Open())
            await db.Exchanges.Where(e => e.Id == ladder.Exchange.Id).ExecuteUpdateAsync(set => set
                .SetProperty(e => e.SeekerId, drill.Seeker.Id).SetProperty(e => e.DueOn, drill.DueOn.AddDays(-1)));
        var drillTitle = await RetitleAsync(drill.Exchange.ListingId);
        var ladderTitle = await RetitleAsync(ladder.Exchange.ListingId);

        using var james = site.Client(drill.Seeker.Subject);
        var html = WebUtility.HtmlDecode(await james.GetStringAsync("/Exchanges"));
        var borrowed = html[html.IndexOf("id=\"borrowed-heading\"", StringComparison.Ordinal)..html.IndexOf("id=\"lent-out-heading\"", StringComparison.Ordinal)];
        Assert.True(borrowed.IndexOf(ladderTitle, StringComparison.Ordinal) < borrowed.IndexOf(drillTitle, StringComparison.Ordinal));
        Assert.Contains($"due back by {RequestDisplay.Date(drill.DueOn)}", borrowed);
        Assert.Contains("from Sarah", borrowed);
        Assert.Contains("Items appear here once both of you confirm the handover", html[html.IndexOf("id=\"lent-out-heading\"", StringComparison.Ordinal)..]);

        using var sarah = site.Client(drill.Sharer.Subject);
        var lent = WebUtility.HtmlDecode(await sarah.GetStringAsync("/Exchanges"));
        Assert.Contains(drillTitle, lent[lent.IndexOf("id=\"lent-out-heading\"", StringComparison.Ordinal)..]);
        Assert.Contains("with James", lent);
    }

    private static Dictionary<string, string> FormFields(string html)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var form = document.QuerySelector("form[enctype]")!;
        return form.QuerySelectorAll("input[name], textarea[name]")
            .Where(x => x.GetAttribute("type") is not ("checkbox" or "file"))
            .GroupBy(x => x.GetAttribute("name")!)
            .ToDictionary(g => g.Key, g => g.First() is AngleSharp.Html.Dom.IHtmlTextAreaElement area
                ? area.Value : g.First().GetAttribute("value") ?? "");
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task SharerEditsTheDescriptionDuringALoanWhileTitleAndAvailabilityStayLocked()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var edit = $"/Listings/Edit/{c.Exchange.ListingId}";
        await using (var seed = site.Database.Open())
        {
            // Item listings need a photograph to save.
            seed.ListingPhotos.Add(new ListingPhoto { OwnerId = c.Sharer.Id, Jpeg = [1], ListingId = c.Exchange.ListingId });
            await seed.SaveChangesAsync();
        }
        using var sarah = site.Client(c.Sharer.Subject);
        var mine = WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine"));
        Assert.Contains(edit, mine);
        Assert.DoesNotContain("Mark unavailable", mine);

        var form = WebUtility.HtmlDecode(await sarah.GetStringAsync(edit));
        Assert.Contains("Managed by the loan. Change the due date from the exchange.", form);
        Assert.Contains($"On loan · back by {RequestDisplay.Date(c.DueOn)}", form);

        var fields = FormFields(form);
        fields["Input.Description"] = "Cordless, with two batteries";
        fields["action"] = "save";
        using var preview = await sarah.PostAsync(edit, new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var confirm = FormFields(await preview.Content.ReadAsStringAsync());
        confirm["action"] = "confirm";
        using var saved = await sarah.PostAsync(edit, new FormUrlEncodedContent(confirm));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using var db = site.Database.Open();
        var listing = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == c.Exchange.ListingId);
        Assert.Equal("Cordless, with two batteries", listing.Description);

        var forged = FormFields(await sarah.GetStringAsync(edit));
        forged["Input.Title"] = "Renamed drill";
        forged["action"] = "save";
        using var refused = await sarah.PostAsync(edit, new FormUrlEncodedContent(forged));
        Assert.Contains("The title can't change while the item is on loan.", WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync()));

        using var pause = await sarah.PostAsync("/Listings/Mine", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(mine), ["id"] = listing.Id.ToString(), ["version"] = listing.Version.ToString()
        }));
        Assert.Equal(HttpStatusCode.Redirect, pause.StatusCode);
        Assert.Contains("the loan manages its availability", WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine")));
        var after = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == listing.Id);
        Assert.Equal((listing.Title, false, listing.Version), (after.Title, after.Paused, after.Version));
    }
}


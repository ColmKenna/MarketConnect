using System.Net;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0063")]
public sealed class CollectionCompletionPageTests(RequestSite site)
{
    private static Task<HttpResponseMessage> Post(HttpClient client, string path, string html, Guid version,
        params (string Key, string Value)[] extra)
    {
        using var document = new HtmlParser().ParseDocument(html);
        var token = document.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;
        var fields = extra.ToDictionary(pair => pair.Key, pair => pair.Value);
        fields["__RequestVerificationToken"] = token;
        fields["Version"] = version.ToString();
        return client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-6")]
    public async Task CompletedCollectionIsReadOnlyEvenFromStaleListingAndCancellationForms()
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, TimeProvider.System);
        await workflow.ConfirmHandoverAsync(e.SharerId, e.Id, e.Version);
        var version = (await workflow.LoadForPartyAsync(e.SharerId, e.Id))!.Version;
        using var sharer = site.Client(c.Sharer.Subject);
        using var seeker = site.Client(c.Seeker.Subject);
        var path = $"/Exchanges/Details/{e.Id}";
        var end = await sharer.GetStringAsync(path + "?confirmEnd=true");
        var mine = await sharer.GetStringAsync("/Listings/Mine");
        var listing = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == e.ListingId);
        var warning = await seeker.GetStringAsync(path + "?confirmHandover=true");
        Assert.Contains("handler=Handover", warning);
        Assert.Contains("cannot be cancelled", warning);
        using var confirmed = await Post(seeker, path + "?handler=Handover", warning, version);
        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
        using var cancelled = await Post(sharer, path + "?handler=End", end, version, ("EndReason", "PlansChanged"));
        Assert.Equal(HttpStatusCode.Redirect, cancelled.StatusCode);
        foreach (var reader in new[] { sharer, seeker })
        {
            var html = await reader.GetStringAsync(path);
            Assert.Contains("Completed", html);
            Assert.Contains("cannot be cancelled", html);
            Assert.DoesNotContain("Cancel exchange", html);
            Assert.DoesNotContain("ended the negotiation", html);
            Assert.DoesNotContain("no longer active", html);
            Assert.DoesNotContain("Return by", html);
            Assert.DoesNotContain("No review can be left", html);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await seeker.GetAsync($"/Listings/Details/{listing.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await seeker.GetAsync($"/Listings/Request/{listing.Id}")).StatusCode);
        var current = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == listing.Id);
        Assert.NotEqual(listing.Version, current.Version);
        var edit = $"/Listings/Edit/{listing.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await sharer.GetAsync(edit)).StatusCode);
        foreach (var token in new[] { listing.Version, current.Version })
        {
            using var resume = await Post(sharer, "/Listings/Mine", mine, token, ("id", listing.Id.ToString()));
            Assert.Equal(HttpStatusCode.Redirect, resume.StatusCode);
            using var change = await Post(sharer, edit, mine, token,
                ("PublicationId", listing.Id.ToString()), ("Kind", "Produce"));
            Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        }
        var offers = await sharer.GetStringAsync("/Listings/Mine");
        Assert.Contains("Collected", offers);
        Assert.DoesNotContain("Make available", offers);
        Assert.DoesNotContain("Mark unavailable", offers);
        Assert.DoesNotContain(edit, offers);
        Assert.Equal(current.Version, await db.Listings.Where(l => l.Id == listing.Id).Select(l => l.Version).SingleAsync());
    }

    // Fail after SQL has executed, before the enclosing workflow transaction commits.
    private sealed class FailCompletionOnce : SaveChangesInterceptor
    {
        private bool failed;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result,
            CancellationToken cancellationToken = default)
        {
            if (!failed && data.Context!.ChangeTracker.Entries<Exchange>().Any(e => e.Entity.State == ExchangeState.Completed))
            {
                failed = true;
                throw new DbUpdateException("Injected failure before commit");
            }
            return base.SavedChangesAsync(data, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task FailedCompletionRollsBackBothRowsAndAlertAndAllowsRetry()
    {
        var c = await HandoverCase.CreateAsync(site, TimeProvider.System);
        var e = c.Exchange;
        await using var db = site.Database.Open();
        var workflow = new ExchangeWorkflow(db, TimeProvider.System);
        await workflow.ConfirmHandoverAsync(e.SharerId, e.Id, e.Version);
        var version = (await workflow.LoadForPartyAsync(e.SeekerId, e.Id))!.Version;
        var alerts = db.Set<ActivityEntry>().Where(a => a.TargetId == e.Id);
        var before = await alerts.CountAsync();
        await using var host = site.WithInterceptor(new FailCompletionOnce());
        using var client = host.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(RequestSite.SubjectHeader, c.Seeker.Subject);
        var path = $"/Exchanges/Details/{e.Id}";
        var html = await client.GetStringAsync(path + "?confirmHandover=true");
        using var failed = await Post(client, path + "?handler=Handover", html, version);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        var retry = await failed.Content.ReadAsStringAsync();
        Assert.Contains("handover-action", retry);
        Assert.Equal(version, (await workflow.LoadForPartyAsync(e.SharerId, e.Id))!.Version);
        Assert.Null(await db.Listings.Where(l => l.Id == e.ListingId).Select(l => l.CollectedAt).SingleAsync());
        Assert.Equal(before, await alerts.CountAsync());
        html = await client.GetStringAsync(path + "?confirmHandover=true");
        using var success = await Post(client, path + "?handler=Handover", html, version);
        Assert.Equal(HttpStatusCode.Redirect, success.StatusCode);
        Assert.Contains("Completed", await client.GetStringAsync(path));
        Assert.Equal(before + 1, await alerts.CountAsync());
    }
}

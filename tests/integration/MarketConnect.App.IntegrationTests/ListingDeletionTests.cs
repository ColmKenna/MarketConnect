using System.Net;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name), Trait("Story", "US-0064")]
public sealed class ListingDeletionTests(RequestSite site)
{
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);

    private Task<LoanCase> ReturnedAsync() => LoanCase.ReturnAsync(site, time);

    private async Task<LoanCase> NegotiatingAsync()
    {
        var c = await HandoverCase.CreateAsync(site, time, OfferKind.Item, agree: false);
        return new LoanCase(c.Sharer, c.Seeker, c.Exchange, c.Day);
    }

    private async Task<SharingProfile> MemberAsync(string name)
    {
        await using var db = site.Database.Open();
        var member = new SharingProfile { Issuer = site.Issuer, Subject = Guid.NewGuid().ToString(), ProfileName = name };
        db.Profiles.Add(member);
        await db.SaveChangesAsync();
        return member;
    }

    private async Task<Guid> RequestAsync(SharingProfile seeker, Guid listingId)
    {
        await using var db = site.Database.Open();
        var version = await db.Listings.Where(l => l.Id == listingId).Select(l => l.Version).SingleAsync();
        var day = ListingVisibility.Today(time).AddDays(3);
        var result = await new RequestWorkflow(db, time).SubmitAsync(seeker.Id, listingId, version,
            new RequestInput("For a weekend job", day, day.AddDays(1), 7));
        Assert.Equal(SubmitOutcome.Created, result.Outcome);
        return result.RequestId!.Value;
    }

    private static Task<Listing> ListingAsync(MarketConnectDbContext db, Guid id) =>
        db.Listings.AsNoTracking().SingleAsync(l => l.Id == id);

    [Theory, Trait("AC", "AC-5")]
    [InlineData("negotiating")]
    [InlineData("agreed")]
    [InlineData("on loan")]
    public async Task HeldListingIsNotDeletedAndSaysWhy(string hold)
    {
        var c = hold switch
        {
            "negotiating" => await NegotiatingAsync(),
            "agreed" => await LoanCase.AgreeAsync(site, time),
            _ => await LoanCase.StartAsync(site, time)
        };
        await using var db = site.Database.Open();
        var before = await ListingAsync(db, c.Exchange.ListingId);

        var result = await new ListingWorkflow(db, time).DeleteAsync(c.Sharer.Id, before.Id, before.Version);

        Assert.Equal(DeleteListingOutcome.Held, result.Outcome);
        Assert.Equal(hold == "on loan" ? c.DueOn : null, result.DueBack);
        var after = await ListingAsync(db, before.Id);
        Assert.Equal((null, before.Version), (after.DeletedAt, after.Version));
    }

    [Fact, Trait("AC", "AC-5")]
    public async Task ReturnedItemIsDeletedAndLeavesSearchAndRequestsWhileHistoryKeepsTheTitle()
    {
        var c = await ReturnedAsync();
        var niamh = await MemberAsync("Niamh");
        var requestId = await RequestAsync(niamh, c.Exchange.ListingId);
        await using var db = site.Database.Open();
        var listing = await ListingAsync(db, c.Exchange.ListingId);

        var result = await new ListingWorkflow(db, time).DeleteAsync(c.Sharer.Id, listing.Id, listing.Version);

        Assert.Equal(DeleteListingOutcome.Deleted, result.Outcome);
        var deleted = await ListingAsync(db, listing.Id);
        Assert.Equal(time.GetUtcNow(), deleted.DeletedAt);
        Assert.Equal("Deleted", deleted.Status(ListingVisibility.Today(time)));
        var today = ListingVisibility.Today(time);
        Assert.False(await db.Listings.WhereCurrent(today).AnyAsync(l => l.Id == listing.Id));
        Assert.Empty(await new Discovery(db, time).ProfileOffersAsync(c.Sharer.Id, default));

        var requests = new RequestWorkflow(db, time);
        // The request view hides acceptance before the clock records the closure.
        Assert.Equal(RequestState.Closed, (await requests.LoadForPartyAsync(c.Sharer.Id, requestId))!.State);
        var other = await MemberAsync("Aoife");
        Assert.Equal(SubmitOutcome.Unavailable, (await requests.SubmitAsync(other.Id, listing.Id, deleted.Version,
            new RequestInput("For a weekend job", today.AddDays(3), today.AddDays(4), 7))).Outcome);

        await requests.SweepAsync();
        var closed = await db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal((RequestState.Closed, RequestCloseCause.ListingUnavailable), (closed.State, closed.CloseCause));
        var alert = await db.Set<ActivityEntry>().SingleAsync(a => a.TargetId == requestId && a.OwnerId == niamh.Id &&
            a.Summary!.Contains("no longer active"));
        Assert.Equal("Your request for “Garden share” is no longer active", alert.Summary);

        var history = await new ExchangeWorkflow(db, time).LoadForPartyAsync(c.Seeker.Id, c.Exchange.Id);
        Assert.Equal("Garden share", history!.ListingTitle);
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-19")]
    public async Task DeletionAndAcceptanceRaceLeavesOneWinner()
    {
        var c = await ReturnedAsync();
        var niamh = await MemberAsync("Niamh");
        var requestId = await RequestAsync(niamh, c.Exchange.ListingId);
        Guid listingVersion, requestVersion;
        await using (var db = site.Database.Open())
        {
            listingVersion = (await ListingAsync(db, c.Exchange.ListingId)).Version;
            requestVersion = await db.ListingRequests.Where(r => r.Id == requestId).Select(r => r.Version).SingleAsync();
        }

        await using var deleteDb = site.Database.Open();
        await using var acceptDb = site.Database.Open();
        var deleting = new ListingWorkflow(deleteDb, time).DeleteAsync(c.Sharer.Id, c.Exchange.ListingId, listingVersion);
        var accepting = new RequestWorkflow(acceptDb, time).AcceptAsync(c.Sharer.Id, requestId, requestVersion);
        await Task.WhenAll(deleting, accepting);

        await using var check = site.Database.Open();
        var listing = await ListingAsync(check, c.Exchange.ListingId);
        var opened = await check.Exchanges.AnyAsync(e => e.RequestId == requestId);
        if ((await deleting).Outcome == DeleteListingOutcome.Deleted)
        {
            Assert.NotEqual(RequestActionOutcome.Done, (await accepting).Outcome);
            Assert.False(opened);
        }
        else
        {
            Assert.Equal(DeleteListingOutcome.Held, (await deleting).Outcome);
            Assert.Equal(RequestActionOutcome.Done, (await accepting).Outcome);
            Assert.True(opened);
            Assert.Null(listing.DeletedAt);
        }
    }

    [Fact, Trait("AC", "AC-5")]
    public async Task StaleOtherOwnersAndClosedListingsAreRefused()
    {
        var c = await ReturnedAsync();
        await using var db = site.Database.Open();
        var workflow = new ListingWorkflow(db, time);
        var listing = await ListingAsync(db, c.Exchange.ListingId);

        Assert.Equal(DeleteListingOutcome.Changed, (await workflow.DeleteAsync(c.Sharer.Id, listing.Id, Guid.NewGuid())).Outcome);
        Assert.Equal(DeleteListingOutcome.NotOwner, (await workflow.DeleteAsync(c.Seeker.Id, listing.Id, listing.Version)).Outcome);
        Assert.Equal(DeleteListingOutcome.NotFound, (await workflow.DeleteAsync(c.Sharer.Id, Guid.NewGuid(), listing.Version)).Outcome);
        Assert.Null((await ListingAsync(db, listing.Id)).DeletedAt);

        Assert.Equal(DeleteListingOutcome.Deleted, (await workflow.DeleteAsync(c.Sharer.Id, listing.Id, listing.Version)).Outcome);
        var deleted = await ListingAsync(db, listing.Id);
        Assert.Equal(DeleteListingOutcome.Closed, (await workflow.DeleteAsync(c.Sharer.Id, listing.Id, deleted.Version)).Outcome);
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-20")]
    public async Task MyListingsShowsTheReasonDuringALoanThenDeletesAfterAConfirmStep()
    {
        var c = await LoanCase.StartAsync(site, TimeProvider.System);
        var id = c.Exchange.ListingId;
        using var sarah = site.Client(c.Sharer.Subject);
        var reason = $"You can delete this after “Garden share” is returned (due {RequestDisplay.Date(c.DueOn)}).";

        var mine = WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine"));
        Assert.Contains($"<button type=\"button\" disabled aria-describedby=\"delete-reason-{id}\" aria-label=\"Delete listing Garden share\">Delete listing</button>", mine);
        Assert.Contains(reason, mine);
        Assert.DoesNotContain($"confirmDelete={id}", mine);

        await using var db = site.Database.Open();
        var listing = await ListingAsync(db, id);
        using var refused = await PostDeleteAsync(sarah, mine, id, listing.Version);
        Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
        Assert.Contains(reason, WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine")));
        Assert.Null((await ListingAsync(db, id)).DeletedAt);

        Assert.Equal(ExchangeActionOutcome.Done, (await new ExchangeWorkflow(db, TimeProvider.System)
            .ConfirmReturnAsync(c.Sharer.Id, c.Exchange.Id, c.Exchange.Version)).Outcome);
        mine = WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine"));
        Assert.Contains($"href=\"/Listings/Mine?confirmDelete={id}#delete-{id}\">Delete listing</a>", mine);
        Assert.DoesNotContain("You can't undo this.", mine);

        var confirm = WebUtility.HtmlDecode(await sarah.GetStringAsync($"/Listings/Mine?confirmDelete={id}"));
        Assert.Contains("Delete “Garden share”? It leaves search and your profile, and its open requests close. You can't undo this.", confirm);
        using var deleted = await PostDeleteAsync(sarah, confirm, id, listing.Version);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        var after = WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine"));
        Assert.Contains("“Garden share” deleted.", after);
        Assert.DoesNotContain($"delete-{id}", after);

        using var details = await sarah.GetAsync($"/Listings/Details/{id}");
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        using var edit = await sarah.GetAsync($"/Listings/Edit/{id}");
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        using var james = site.Client(c.Seeker.Subject);
        Assert.Contains("Garden share", await james.GetStringAsync($"/Exchanges/Details/{c.Exchange.Id}"));
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-20")]
    public async Task ForgedAndStaleDeletePostsChangeNothing()
    {
        var c = await LoanCase.ReturnAsync(site, TimeProvider.System);
        var id = c.Exchange.ListingId;
        await using var db = site.Database.Open();
        var listing = await ListingAsync(db, id);

        using var james = site.Client(c.Seeker.Subject);
        var jamesPage = await james.GetStringAsync("/Listings/Mine");
        using var forged = await PostDeleteAsync(james, jamesPage, id, listing.Version);
        Assert.Equal(HttpStatusCode.Forbidden, forged.StatusCode);
        using var missing = await PostDeleteAsync(james, jamesPage, Guid.NewGuid(), listing.Version);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var sarah = site.Client(c.Sharer.Subject);
        var mine = await sarah.GetStringAsync("/Listings/Mine");
        using var stale = await PostDeleteAsync(sarah, mine, id, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Redirect, stale.StatusCode);
        Assert.Contains("This offer changed. Check it and try again.",
            WebUtility.HtmlDecode(await sarah.GetStringAsync("/Listings/Mine")));
        Assert.Null((await ListingAsync(db, id)).DeletedAt);
    }

    private static Task<HttpResponseMessage> PostDeleteAsync(HttpClient client, string html, Guid id, Guid version) =>
        client.PostAsync("/Listings/Mine?handler=Delete", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = System.Text.RegularExpressions.Regex
                .Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value,
            ["id"] = id.ToString(), ["version"] = version.ToString()
        }));
}

using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using MarketConnect.App.Pages.Requests;
using RequestDetailsModel = MarketConnect.App.Pages.Requests.DetailsModel;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace MarketConnect.App.Tests;

// Shares the request site's host and database, so the suite starts no extra SQL Server container.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0062")]
public sealed partial class ExchangePageTests(RequestSite site)
{
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    // The host runs on its own clock, so seeded times come from the same TimeProvider.
    private TimeProvider Clock => site.Services.GetRequiredService<TimeProvider>();

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Eoin, Listing Ladder,
        Exchange Exchange);

    // A listing held by Dara and Niamh's exchange, written directly: these tests are about what the page shows.
    private async Task<Seeded> SeedHeldAsync(OfferKind kind = OfferKind.Item, DateOnly? agreedReturnBy = null,
        bool paused = false)
    {
        await using var db = site.Database.Open();
        var now = Clock.GetUtcNow();
        var today = ListingVisibility.Today(Clock);
        SharingProfile Member(string name) =>
            new() { Issuer = site.Issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var eoin = Member("Eoin");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = kind,
            Title = $"Ladder {Guid.NewGuid():N}"[..14], Description = "Aluminium extension ladder", PickupId = Maynooth.Id,
            Paused = paused };
        var request = new ListingRequest { ListingId = ladder.Id, SeekerId = niamh.Id, SharerId = dara.Id,
            Purpose = "Clearing gutters on a bungalow", From = today.AddDays(4), WindowDays = 7,
            CreatedAt = now, ExpiresAt = now.AddDays(7), State = RequestState.Accepted,
            ListingVersion = ladder.Version };
        var exchange = new Exchange { RequestId = request.Id, ListingId = ladder.Id, SeekerId = niamh.Id,
            SharerId = dara.Id, State = ExchangeState.Negotiating, OpenedAt = now };
        db.Profiles.AddRange(dara, niamh, eoin);
        db.Listings.Add(ladder);
        db.ListingRequests.Add(request);
        db.Exchanges.Add(exchange);
        await db.SaveChangesAsync();
        if (agreedReturnBy is { } returnBy)
        {
            var terms = new TermsProposal { ExchangeId = exchange.Id, ProposedById = niamh.Id,
                HandoverOn = today.AddDays(4), ReturnBy = returnBy, State = ProposalState.Accepted,
                CreatedAt = now };
            db.TermsProposals.Add(terms);
            await db.SaveChangesAsync();
            exchange.State = ExchangeState.Agreed;
            exchange.AgreedProposalId = terms.Id;
            await db.SaveChangesAsync();
        }
        return new Seeded(dara, niamh, eoin, ladder, exchange);
    }

    private sealed record OpenSeed(SharingProfile Dara, SharingProfile Niamh, Listing Ladder, ListingRequest Request);

    // Niamh's open request for Dara's unheld ladder.
    private async Task<OpenSeed> SeedOpenAsync()
    {
        await using var db = site.Database.Open();
        var now = Clock.GetUtcNow();
        var today = ListingVisibility.Today(Clock);
        SharingProfile Member(string name) =>
            new() { Issuer = site.Issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = $"Ladder {Guid.NewGuid():N}"[..14], Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        var request = OpenRequest(ladder, niamh, now, today);
        db.Profiles.AddRange(dara, niamh);
        db.Listings.Add(ladder);
        db.ListingRequests.Add(request);
        await db.SaveChangesAsync();
        return new OpenSeed(dara, niamh, ladder, request);
    }

    [Fact]
    public async Task OwnerCanReadRemovalReasonAndResubmitLink()
    {
        var seed = await SeedOpenAsync();
        await using var db = site.Database.Open();
        var listing = await db.Listings.SingleAsync(x => x.Id == seed.Ladder.Id);
        listing.ModerationStatus = ListingModerationStatus.SoftRemoved;
        listing.ModerationReason = "Clarify collection details";
        await db.SaveChangesAsync();

        using var client = site.Client(seed.Dara.Subject);
        var mine = await client.GetStringAsync("/Listings/Mine");
        Assert.Contains("Revision needed: Clarify collection details", mine);
        Assert.Contains("Edit and resubmit", mine);
        var page = await client.GetStringAsync($"/Listings/Removed/{listing.Id}");
        Assert.Contains("Clarify collection details", page);
        Assert.Contains("Edit and resubmit for review", page);

        listing.ModerationStatus = ListingModerationStatus.ModerationRemoved;
        await db.SaveChangesAsync();
        var removed = await client.GetStringAsync("/Listings/Mine");
        Assert.Contains("View removal notice", removed);
        Assert.DoesNotContain("Edit and resubmit", removed);
    }

    [Fact]
    public async Task ResidenceRequiresARecognisedPlaceAndUploadRequiresEvidence()
    {
        var seed = await SeedOpenAsync();
        using var client = site.Client(seed.Dara.Subject, session: true);
        var page = await client.GetStringAsync("/Verification");
        var token = AntiforgeryToken().Match(page).Groups[1].Value;
        foreach (var locality in new[] { "Newtown", Maynooth.Name })
        {
            using var form = new FormUrlEncodedContent([
                new("__RequestVerificationToken", token), new("locality", locality)
            ]);
            using var result = await client.PostAsync("/Verification?handler=Residence", form);
            Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
            var html = await client.GetStringAsync("/Verification");
            Assert.Contains(locality == "Newtown" ? "Choose a residential town" : "Residential locality saved", html);
        }

        using var upload = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("Identity"), "kind" }
        };
        using var response = await client.PostAsync("/Verification?handler=Submit", upload);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Choose one to three files", await client.GetStringAsync("/Verification"));
    }

    private static ListingRequest OpenRequest(Listing listing, SharingProfile seeker, DateTimeOffset now, DateOnly today) =>
        new() { ListingId = listing.Id, SeekerId = seeker.Id, SharerId = listing.OwnerId,
            Purpose = "Clearing gutters on a bungalow", From = today.AddDays(4), WindowDays = 7,
            CreatedAt = now, ExpiresAt = now.AddDays(7), State = RequestState.Open, ListingVersion = listing.Version };

    // Eoin's open request for the held listing, waiting for the exchange to end.
    private async Task<ListingRequest> WaitingRequestAsync(Seeded s)
    {
        await using var db = site.Database.Open();
        var request = OpenRequest(s.Ladder, s.Eoin, Clock.GetUtcNow(), ListingVisibility.Today(Clock));
        db.ListingRequests.Add(request);
        await db.SaveChangesAsync();
        return request;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("name=\"Version\" value=\"([^\"]+)\"")]
    private static partial Regex VersionField();

    // Posts Accept with the page's antiforgery token, and the version its form carries unless one is given.
    private static Task<HttpResponseMessage> PostAcceptAsync(HttpClient client, Guid requestId, string page,
        Guid? version = null) =>
        client.PostAsync($"/Requests/Details/{requestId}?handler=Accept", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", AntiforgeryToken().Match(page).Groups[1].Value),
            new("Version", version?.ToString() ?? VersionField().Match(page).Groups[1].Value)
        ]));

    private PageContext MemberContext(string subject) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("iss", site.Issuer), new Claim("sub", subject),
                new Claim("member", "true"), new Claim("email_verified", "true")
            ], "test"))
        }
    };

    private async Task<(HttpStatusCode Status, string Html)> DetailsAsync(Seeded s, string? subject)
    {
        using var client = site.Client(subject);
        using var response = await client.GetAsync($"/Listings/Details/{s.Ladder.Id}");
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory, Trait("AC", "AC-10")]
    [InlineData("visitor")]
    [InlineData("seeker")]
    [InlineData("sharer")]
    [InlineData("other member")]
    public async Task HeldListingDetailsShowNoticeWithoutRequestAction(string viewer)
    {
        var s = await SeedHeldAsync();
        var subject = viewer switch
        {
            "seeker" => s.Niamh.Subject,
            "sharer" => s.Dara.Subject,
            "other member" => s.Eoin.Subject,
            _ => null
        };

        var (status, html) = await DetailsAsync(s, subject);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains(s.Ladder.Title, html);
        Assert.Contains("Held for an exchange.", html);
        Assert.Contains("It can&#x27;t be requested at the moment.", html);
        Assert.DoesNotContain("Request this listing", html);
        Assert.DoesNotContain("Expected back by", html);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HeldItemDetailsShowAgreedReturnDate()
    {
        var s = await SeedHeldAsync(agreedReturnBy: new DateOnly(2026, 12, 21));

        var (status, html) = await DetailsAsync(s, s.Eoin.Subject);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("Held for an exchange.", html);
        Assert.Contains("Expected back by 21 Dec 2026.", html);
        Assert.DoesNotContain("Request this listing", html);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task PausedListingDetailsStayUnavailableEvenWhenHeld()
    {
        var s = await SeedHeldAsync(paused: true);

        var (status, html) = await DetailsAsync(s, s.Niamh.Subject);

        Assert.Equal(HttpStatusCode.NotFound, status);
        Assert.Contains("This offer is no longer available.", html);
        Assert.DoesNotContain("Held for an exchange", html);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task HeldListingRequestFormSaysNoLongerAvailable()
    {
        var s = await SeedHeldAsync();
        using var client = site.Client(s.Eoin.Subject);

        using var response = await client.GetAsync($"/Listings/Request/{s.Ladder.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HeldListingBlocksEditsUntilReleased(bool agreed)
    {
        var s = await SeedHeldAsync(agreedReturnBy: agreed ? ListingVisibility.Today(Clock).AddDays(7) : null);
        using var client = site.Client(s.Dara.Subject);
        var edit = $"/Listings/Edit/{s.Ladder.Id}";
        var mine = await client.GetStringAsync("/Listings/Mine");
        Assert.DoesNotContain(edit, mine);
        Assert.DoesNotContain("Item · Available", WebUtility.HtmlDecode(mine));
        using var viewer = site.Client(s.Niamh.Subject);
        foreach (var url in new[] { $"/profiles/{s.Dara.Id}", $"/Listings/Details/{s.Ladder.Id}" })
        {
            var html = await PageAsync(viewer, url);
            Assert.Contains("Item · Held for an exchange", html);
            Assert.DoesNotContain("Item · Available", html);
        }
        Assert.Contains("Mark unavailable", mine);
        using var get = await client.GetAsync(edit);
        Assert.Equal(HttpStatusCode.Redirect, get.StatusCode);
        using var post = await client.PostAsync(edit, new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", AntiforgeryToken().Match(mine).Groups[1].Value),
            new("PublicationId", s.Ladder.Id.ToString()), new("Version", s.Ladder.Version.ToString()),
            new("Kind", "Item"), new("Input.Title", "Changed")
        ]));
        Assert.Equal("/Listings/Mine", post.Headers.Location?.OriginalString);
        Assert.Contains("You can edit this listing when the exchange ends.", await client.GetStringAsync("/Listings/Mine"));
        await using var db = site.Database.Open();
        Assert.Equal(s.Ladder.Title, (await db.Listings.SingleAsync(l => l.Id == s.Ladder.Id)).Title);
        var result = await new ExchangeWorkflow(db, Clock).EndAsync(s.Dara.Id, s.Exchange.Id, s.Exchange.Version,
            ExchangeEndReason.PlansChanged, null);
        Assert.Equal(ExchangeActionOutcome.Done, result.Outcome);
        Assert.Contains(edit, await client.GetStringAsync("/Listings/Mine"));
        using var released = await client.GetAsync(edit);
        Assert.Equal(HttpStatusCode.OK, released.StatusCode);
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task SharerAcceptsThroughConfirmStepAndLandsOnExchange()
    {
        var s = await SeedOpenAsync();
        var request = s.Request;
        using var dara = site.Client(s.Dara.Subject);
        using var niamh = site.Client(s.Niamh.Subject);

        var review = await dara.GetStringAsync($"/Requests/Details/{request.Id}");
        Assert.Contains($"href=\"/Requests/Details/{request.Id}?confirmAccept=true#accept\">Accept this request</a>", review);
        Assert.DoesNotContain("<button type=\"submit\">Accept request</button>", review);
        Assert.DoesNotContain("Accept this request", await niamh.GetStringAsync($"/Requests/Details/{request.Id}?confirmAccept=true"));

        var confirm = await dara.GetStringAsync($"/Requests/Details/{request.Id}?confirmAccept=true");
        Assert.Contains("Accept this request?", confirm);
        Assert.Contains("<button type=\"submit\">Accept request</button>", confirm);
        var accepted = await PostAcceptAsync(dara, request.Id, confirm);

        await using var db = site.Database.Open();
        var exchange = await db.Exchanges.AsNoTracking().SingleAsync(e => e.RequestId == request.Id);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.Equal($"/Exchanges/Details/{exchange.Id}", accepted.Headers.Location!.OriginalString);
        var landed = await dara.GetStringAsync(accepted.Headers.Location.OriginalString);
        Assert.Contains("Request accepted. Agree the terms in your exchange.", landed);
        Assert.Contains($"Exchange for {s.Ladder.Title}", landed);
        Assert.Contains("<strong>Agreeing terms</strong>", landed);
        Assert.Contains($"href=\"/profiles/{s.Niamh.Id}\">Niamh</a>", landed);

        var exchangeLink = $"href=\"/Exchanges/Details/{exchange.Id}\">Go to the exchange</a>";
        Assert.Contains(exchangeLink, await dara.GetStringAsync($"/Requests/Details/{request.Id}"));
        Assert.Contains(exchangeLink, await niamh.GetStringAsync($"/Requests/Details/{request.Id}"));
        Assert.Contains($"href=\"/profiles/{s.Dara.Id}\">Dara</a>",
            await niamh.GetStringAsync($"/Exchanges/Details/{exchange.Id}"));
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task AcceptAlertOpensExchange()
    {
        var s = await SeedOpenAsync();
        var request = s.Request;
        using var dara = site.Client(s.Dara.Subject);
        using var niamh = site.Client(s.Niamh.Subject);
        await PostAcceptAsync(dara, request.Id, await dara.GetStringAsync($"/Requests/Details/{request.Id}?confirmAccept=true"));

        await using var db = site.Database.Open();
        var exchangeId = await db.Exchanges.Where(e => e.RequestId == request.Id).Select(e => e.Id).SingleAsync();
        foreach (var (client, owner) in new[] { (niamh, s.Niamh.Id), (dara, s.Dara.Id) })
        {
            var alert = await db.Set<ActivityEntry>().AsNoTracking()
                .SingleAsync(a => a.OwnerId == owner && a.Target == ActivityTarget.Exchange);
            using var opened = await client.GetAsync($"/ActivityDetail/{alert.Id}");
            Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
            Assert.Equal($"/Exchanges/Details/{exchangeId}", opened.Headers.Location!.OriginalString);
        }
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task NonPartyGets404ForExchange()
    {
        var s = await SeedHeldAsync();
        using var eoin = site.Client(s.Eoin.Subject);
        using var niamh = site.Client(s.Niamh.Subject);

        using var other = await eoin.GetAsync($"/Exchanges/Details/{s.Exchange.Id}");
        using var missing = await niamh.GetAsync($"/Exchanges/Details/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.DoesNotContain(s.Ladder.Title, await eoin.GetStringAsync("/Exchanges"));
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task ExchangesIndexListsActiveFirst()
    {
        var s = await SeedHeldAsync();
        await using (var db = site.Database.Open())
        {
            // An ended exchange opened later still sorts after the active one.
            var drill = new Listing { Id = Guid.NewGuid(), OwnerId = s.Dara.Id, Kind = OfferKind.Item,
                Title = $"Drill {Guid.NewGuid():N}"[..13], Description = "Cordless drill", PickupId = Maynooth.Id };
            var request = OpenRequest(drill, s.Niamh, Clock.GetUtcNow(), ListingVisibility.Today(Clock));
            request.State = RequestState.Accepted;
            db.Listings.Add(drill);
            db.ListingRequests.Add(request);
            db.Exchanges.Add(new Exchange { RequestId = request.Id, ListingId = drill.Id, SeekerId = s.Niamh.Id,
                SharerId = s.Dara.Id, State = ExchangeState.Abandoned, OpenedAt = Clock.GetUtcNow().AddMinutes(5),
                EndedAt = Clock.GetUtcNow().AddMinutes(6), EndedById = s.Dara.Id });
            await db.SaveChangesAsync();
        }
        using var dara = site.Client(s.Dara.Subject);
        using var niamh = site.Client(s.Niamh.Subject);

        var sharerList = await dara.GetStringAsync("/Exchanges");
        var seekerList = await niamh.GetStringAsync("/Exchanges");

        Assert.Contains($"{s.Ladder.Title} · with Niamh", sharerList);
        Assert.Contains($"{s.Ladder.Title} · with Dara", seekerList);
        Assert.True(sharerList.IndexOf("Agreeing terms", StringComparison.Ordinal)
            < sharerList.IndexOf("Abandoned", StringComparison.Ordinal));
        Assert.Contains("href=\"/Exchanges\">Exchanges</a>", sharerList);
        using var eoin = site.Client(s.Eoin.Subject);
        Assert.Contains("When you accept a request", await eoin.GetStringAsync("/Exchanges"));
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task MineShowsHeldStatus()
    {
        var s = await SeedHeldAsync();
        using var dara = site.Client(s.Dara.Subject);

        var mine = await dara.GetStringAsync("/Listings/Mine");

        var article = mine[mine.IndexOf(s.Ladder.Title, StringComparison.Ordinal)..];
        Assert.Contains("<strong>Held for an exchange</strong>", article[..article.IndexOf("</article>", StringComparison.Ordinal)]);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task WaitingSeekerSeesOnHoldNote()
    {
        var s = await SeedHeldAsync();
        var waiting = await WaitingRequestAsync(s);
        using var eoin = site.Client(s.Eoin.Subject);

        var page = await eoin.GetStringAsync($"/Requests/Details/{waiting.Id}");

        Assert.Contains("<strong>Open</strong>", page);
        Assert.Contains("On hold: the Sharer is arranging this listing with someone else.", page);
        Assert.DoesNotContain("Go to the exchange", page);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task SharerSeesHeldMessageInsteadOfAccept()
    {
        var s = await SeedHeldAsync();
        var waiting = await WaitingRequestAsync(s);
        using var dara = site.Client(s.Dara.Subject);

        var page = await dara.GetStringAsync($"/Requests/Details/{waiting.Id}?confirmAccept=true");
        Assert.Contains($"{s.Ladder.Title} is held for another exchange.", page);
        Assert.DoesNotContain("Accept this request", page);
        Assert.Contains("Decline this request", page);

        // A tab opened before the hold still gets a clear answer, and nothing changes.
        var posted = await PostAcceptAsync(dara, waiting.Id, page, waiting.Version);
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Contains("This listing is held for another exchange.",
            WebUtility.HtmlDecode(await dara.GetStringAsync(posted.Headers.Location!.OriginalString)));
        await using var db = site.Database.Open();
        Assert.Equal(RequestState.Open, await db.ListingRequests.Where(r => r.Id == waiting.Id).Select(r => r.State).SingleAsync());
    }

    [Theory, Trait("AC", "AC-11")]
    [InlineData("expired", "This request has already expired.")]
    [InlineData("listing removed", "This request is no longer active.")]
    [InlineData("changed", "This request changed. Check it before accepting.")]
    public async Task StaleAcceptExplainsWhyNothingChanged(string staleBecause, string message)
    {
        var s = await SeedOpenAsync();
        using var dara = site.Client(s.Dara.Subject);
        var confirm = await dara.GetStringAsync($"/Requests/Details/{s.Request.Id}?confirmAccept=true");
        await using var db = site.Database.Open();
        var requests = db.ListingRequests.Where(r => r.Id == s.Request.Id);
        await (staleBecause switch
        {
            "expired" => requests.ExecuteUpdateAsync(set => set.SetProperty(r => r.ExpiresAt, Clock.GetUtcNow().AddMinutes(-1))),
            "listing removed" => db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set =>
                set.SetProperty(l => l.ModerationStatus, ListingModerationStatus.ModerationRemoved)),
            _ => requests.ExecuteUpdateAsync(set => set.SetProperty(r => r.Version, Guid.NewGuid()))
        });

        var posted = await PostAcceptAsync(dara, s.Request.Id, confirm);

        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Equal($"/Requests/Details/{s.Request.Id}", posted.Headers.Location!.OriginalString);
        Assert.Contains(message, await dara.GetStringAsync(posted.Headers.Location.OriginalString));
        Assert.False(await db.Exchanges.AnyAsync(e => e.RequestId == s.Request.Id));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == s.Niamh.Id));
    }

    private sealed class FailExchangeSaves : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Exchange>().Any())
                throw new DbUpdateException("Injected failure");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task AcceptShowsRetryWhenStorageFails()
    {
        var s = await SeedOpenAsync();
        var request = s.Request;
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(site.Database.Options())
            .AddInterceptors(new FailExchangeSaves()).Options;
        await using var failing = new MarketConnectDbContext(options);
        var page = new RequestDetailsModel(new SharingProfiles(failing), new RequestWorkflow(failing, Clock),
            new ReviewWorkflow(failing, Clock, NullLogger<ReviewWorkflow>.Instance), NullLogger<RequestDetailsModel>.Instance)
        {
            PageContext = MemberContext(s.Dara.Subject),
            Version = request.Version
        };

        Assert.IsType<PageResult>(await page.OnPostAcceptAsync(request.Id, CancellationToken.None));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, page.Response.StatusCode);
        Assert.Equal(RequestAction.Accept, page.FailedAction);
        Assert.True(page.ConfirmAccept);
        Assert.False(page.ConfirmDecline);
        Assert.Equal(request.Version, page.Version);
        Assert.NotNull(page.Summary);
        await using var db = site.Database.Open();
        Assert.Equal(RequestState.Open, await db.ListingRequests.Where(r => r.Id == request.Id).Select(r => r.State).SingleAsync());
        Assert.False(await db.Exchanges.AnyAsync(e => e.RequestId == request.Id));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == s.Niamh.Id || a.OwnerId == s.Dara.Id));
    }

    [Fact, Trait("AC", "AC-1")]
    public void PartyNameFallsBackToFormerMember()
    {
        var exchange = new ExchangeSummary { ListingTitle = "Ladder", SeekerId = Guid.NewGuid(), SeekerName = null,
            SharerId = Guid.NewGuid(), SharerName = "Dara" };

        var seen = ExchangeDisplay.Counterparty(exchange, exchange.SharerId);

        Assert.Equal("Former member", seen.Name);
        Assert.True(seen.IsFormerMember);
        Assert.Equal("Dara", ExchangeDisplay.Counterparty(exchange, exchange.SeekerId).Name);
    }
}

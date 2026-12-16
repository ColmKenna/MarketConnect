using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using MarketConnect.App.Pages.Listings;
using RequestDetailsModel = MarketConnect.App.Pages.Requests.DetailsModel;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MarketConnect.App.Tests;

// One database and one host for the class. Each test seeds its own Members and listing.
public sealed class RequestSite : IAsyncLifetime
{
    public const string SubjectHeader = "X-Request-Test-Subject";
    public ProfileDatabase Database { get; } = new();
    public string Issuer { get; } = $"https://{Guid.NewGuid():N}.example.test";
    private WebApplicationFactory<Program>? factory;

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        await using var db = Database.Open();
        var connection = db.Database.GetConnectionString();
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", connection);
            builder.UseSetting("Identity:Authority", Issuer);
            builder.UseSetting("Identity:ClientSecret", "request-test");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new RequestTestIdentity(Issuer));
                // The test scheme also answers challenges, so a Visitor gets 401 instead of an OIDC round trip.
                services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = RequestTestAuthentication.SchemeName;
                        options.DefaultChallengeScheme = RequestTestAuthentication.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, RequestTestAuthentication>(RequestTestAuthentication.SchemeName, _ => { });
            });
        });
    }

    public HttpClient Client(string? subject)
    {
        var client = factory!.CreateClient(new WebApplicationFactoryClientOptions
            { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        if (subject != null) client.DefaultRequestHeaders.Add(SubjectHeader, subject);
        return client;
    }

    public async Task DisposeAsync()
    {
        if (factory != null) await factory.DisposeAsync();
        await Database.DisposeAsync();
    }
}

public sealed record RequestTestIdentity(string Issuer);

public sealed class RequestTestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, RequestTestIdentity identity) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "RequestTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var subject = Request.Headers[RequestSite.SubjectHeader].ToString();
        if (subject.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim("iss", identity.Issuer), new Claim("sub", subject),
            new Claim("member", "true"), new Claim("email_verified", "true")
        ], SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}

[Trait("Story", "US-0061")]
public sealed partial class RequestPageTests(RequestSite site) : IClassFixture<RequestSite>
{
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Eoin, Listing Ladder);

    private async Task<Seeded> SeedAsync(Action<Listing>? configure = null)
    {
        await using var db = site.Database.Open();
        SharingProfile Member(string name) =>
            new() { Issuer = site.Issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var eoin = Member("Eoin");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = $"Ladder {Guid.NewGuid():N}"[..14], Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        configure?.Invoke(ladder);
        db.Profiles.AddRange(dara, niamh, eoin);
        db.Listings.Add(ladder);
        await db.SaveChangesAsync();
        return new Seeded(dara, niamh, eoin, ladder);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    [GeneratedRegex("name=\"ListingVersion\" value=\"([^\"]+)\"")]
    private static partial Regex ListingVersionField();

    // The antiforgery token and listing version a rendered form carries, so a test can submit it later, like a stale tab.
    private sealed record OpenedForm(string Token, string ListingVersion);

    private static async Task<OpenedForm> OpenFormAsync(HttpClient client, Guid listingId)
    {
        var form = await client.GetStringAsync($"/Listings/Request/{listingId}");
        return new OpenedForm(AntiforgeryToken().Match(form).Groups[1].Value, ListingVersionField().Match(form).Groups[1].Value);
    }

    private static Task<HttpResponseMessage> SubmitFormAsync(HttpClient client, Guid listingId, OpenedForm form,
        string purpose, Guid? version = null)
    {
        // The host runs on the system clock, so two days ahead is inside the allowed start range in any time zone.
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);
        return client.PostAsync($"/Listings/Request/{listingId}", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", form.Token),
            new("ListingVersion", version?.ToString() ?? form.ListingVersion),
            new("Purpose", purpose),
            new("From", start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new("Until", start.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            new("WindowDays", "14")
        ]));
    }

    private static async Task<HttpResponseMessage> PostRequestAsync(HttpClient client, Guid listingId,
        string purpose, Guid? version = null) =>
        await SubmitFormAsync(client, listingId, await OpenFormAsync(client, listingId), purpose, version);

    [Fact, Trait("AC", "AC-12")]
    public async Task VisitorIsChallengedOnRequestForm()
    {
        var s = await SeedAsync();
        using var visitor = site.Client(subject: null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync($"/Listings/Request/{s.Ladder.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PostAsync($"/Listings/Request/{s.Ladder.Id}",
            new FormUrlEncodedContent([new("Purpose", "Clearing gutters on a bungalow")]))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/Requests")).StatusCode);
        await using var db = site.Database.Open();
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-12")]
    public async Task MemberSubmitsThroughFormAndBothPartiesSeeTheRequest()
    {
        var s = await SeedAsync();
        using var niamh = site.Client(s.Niamh.Subject);
        using var dara = site.Client(s.Dara.Subject);
        using var eoin = site.Client(s.Eoin.Subject);

        var listingPage = await niamh.GetStringAsync($"/Listings/Details/{s.Ladder.Id}");
        Assert.Contains($"href=\"/Listings/Request/{s.Ladder.Id}\"", listingPage);
        Assert.DoesNotContain("/Listings/Request/", await dara.GetStringAsync($"/Listings/Details/{s.Ladder.Id}"));

        var posted = await PostRequestAsync(niamh, s.Ladder.Id, "Clearing gutters on a bungalow");
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        var detailPath = posted.Headers.Location!.OriginalString;
        Assert.StartsWith("/Requests/Details/", detailPath);

        var seekerView = await niamh.GetStringAsync(detailPath);
        Assert.Contains("Request sent.", seekerView);
        Assert.Contains("Clearing gutters on a bungalow", seekerView);
        Assert.Contains("Open", seekerView);
        Assert.Contains("<dt>Return by</dt>", seekerView);
        var sharerView = await dara.GetStringAsync(detailPath);
        Assert.Contains("Niamh", sharerView);
        Assert.Equal(HttpStatusCode.NotFound, (await eoin.GetAsync(detailPath)).StatusCode);

        Assert.Contains($"{s.Ladder.Title} · from Niamh", await dara.GetStringAsync("/Requests"));
        Assert.Contains($"{s.Ladder.Title} · to Dara", await niamh.GetStringAsync("/Requests"));
        Assert.Contains("1 open request<", await dara.GetStringAsync("/Listings/Mine"));

        await using var db = site.Database.Open();
        var requestId = Guid.Parse(detailPath["/Requests/Details/".Length..]);
        var alert = await db.Set<ActivityEntry>().AsNoTracking().SingleAsync(a => a.OwnerId == s.Dara.Id);
        var opened = await dara.GetAsync($"/ActivityDetail/{alert.Id}");
        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        Assert.Equal($"/Requests/Details/{requestId}", opened.Headers.Location!.OriginalString);

        var again = await niamh.GetStringAsync($"/Listings/Request/{s.Ladder.Id}");
        Assert.Contains("You already have an open request for this listing.", again);
        Assert.DoesNotContain("Send request", again);
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ChangedListingKeepsInputAndUnavailableListingShowsMessage()
    {
        var s = await SeedAsync();
        using var niamh = site.Client(s.Niamh.Subject);

        var changed = await PostRequestAsync(niamh, s.Ladder.Id, "Painting the gable end", version: Guid.NewGuid());
        var html = await changed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Contains("This listing was updated. Check the details and submit again.", html);
        Assert.Contains("Painting the gable end", html);
        Assert.Contains($"value=\"{s.Ladder.Version}\"", html);

        await using (var db = site.Database.Open())
            await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Paused, true));
        var gone = await niamh.GetAsync($"/Listings/Request/{s.Ladder.Id}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        var goneHtml = await gone.Content.ReadAsStringAsync();
        Assert.Contains("This listing is no longer available.", goneHtml);
        Assert.DoesNotContain("Send request", goneHtml);
    }

    [Fact, Trait("AC", "AC-11")]
    public async Task ListingPausedWhileComposingShowsUnavailableAndCreatesNothing()
    {
        var s = await SeedAsync();
        using var niamh = site.Client(s.Niamh.Subject);
        var form = await OpenFormAsync(niamh, s.Ladder.Id);
        await using var db = site.Database.Open();
        await db.Listings.Where(l => l.Id == s.Ladder.Id).ExecuteUpdateAsync(set => set.SetProperty(l => l.Paused, true));

        var posted = await SubmitFormAsync(niamh, s.Ladder.Id, form, "Clearing gutters on a bungalow");

        Assert.Equal(HttpStatusCode.NotFound, posted.StatusCode);
        var html = await posted.Content.ReadAsStringAsync();
        Assert.Contains("This listing is no longer available.", html);
        Assert.DoesNotContain("Send request", html);
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-3")]
    public async Task InvalidSubmissionShowsErrorsAndKeepsInput()
    {
        var s = await SeedAsync();
        using var niamh = site.Client(s.Niamh.Subject);

        var posted = await PostRequestAsync(niamh, s.Ladder.Id, "Ring 087 123 4567");

        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        var html = WebUtility.HtmlDecode(await posted.Content.ReadAsStringAsync());
        Assert.Contains("Remove email addresses and telephone numbers.", html);
        Assert.Contains("Ring 087 123 4567", html);
        Assert.Contains("Send request", html);
        await using var db = site.Database.Open();
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task SecondTabSubmissionOpensTheExistingRequest()
    {
        var s = await SeedAsync();
        using var niamh = site.Client(s.Niamh.Subject);
        var firstTab = await OpenFormAsync(niamh, s.Ladder.Id);
        var secondTab = await OpenFormAsync(niamh, s.Ladder.Id);

        var first = await SubmitFormAsync(niamh, s.Ladder.Id, firstTab, "Clearing gutters on a bungalow");
        var second = await SubmitFormAsync(niamh, s.Ladder.Id, secondTab, "Painting the gable end");

        Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
        Assert.Equal(first.Headers.Location, second.Headers.Location);
        var html = await niamh.GetStringAsync(second.Headers.Location!.OriginalString);
        Assert.Contains("You already have an open request for this listing.", html);
        Assert.Contains("Clearing gutters on a bungalow", html);
        await using var db = site.Database.Open();
        Assert.Equal(1, await db.ListingRequests.CountAsync(r => r.ListingId == s.Ladder.Id));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task OwnerIsToldTheyCannotRequestTheirOwnListing()
    {
        var s = await SeedAsync();
        using var dara = site.Client(s.Dara.Subject);

        // Razor encodes the apostrophe in the model message, so compare against decoded text.
        var html = WebUtility.HtmlDecode(await dara.GetStringAsync($"/Listings/Request/{s.Ladder.Id}"));

        Assert.Contains("This is your listing, so you can't request it.", html);
        Assert.DoesNotContain("Send request", html);

        // A crafted POST is refused too. The owner's page has no request form, but the layout's sign-out form
        // carries a valid antiforgery token.
        var crafted = new OpenedForm(AntiforgeryToken().Match(html).Groups[1].Value, s.Ladder.Version.ToString());
        var posted = await SubmitFormAsync(dara, s.Ladder.Id, crafted, "Clearing gutters on a bungalow");
        Assert.Equal(HttpStatusCode.OK, posted.StatusCode);
        Assert.Contains("This is your listing, so you can't request it.",
            WebUtility.HtmlDecode(await posted.Content.ReadAsStringAsync()));
        await using var db = site.Database.Open();
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == s.Ladder.Id));
    }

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

    private sealed class FailRequestSaves : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ListingRequest>().Any())
                throw new DbUpdateException("Injected failure");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task SubmitShowsRetryAndKeepsInputWhenStorageFails()
    {
        var s = await SeedAsync();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(site.Database.Options())
            .AddInterceptors(new FailRequestSaves()).Options;
        await using var failing = new MarketConnectDbContext(options);
        var clock = TimeProvider.System;
        var page = new RequestModel(new SharingProfiles(failing), new Discovery(failing, clock),
            new RequestWorkflow(failing, clock), failing, NullLogger<RequestModel>.Instance)
        {
            PageContext = MemberContext(s.Niamh.Subject),
            Purpose = "Clearing gutters on a bungalow",
            From = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2),
            WindowDays = 14,
            ListingVersion = s.Ladder.Version
        };

        Assert.IsType<PageResult>(await page.OnPostAsync(s.Ladder.Id, default));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, page.Response.StatusCode);
        Assert.True(page.SaveFailed);
        Assert.True(page.ShowForm);
        Assert.Equal("Clearing gutters on a bungalow", page.Purpose);
        Assert.Equal(14, page.WindowDays);
        await using var db = site.Database.Open();
        Assert.False(await db.ListingRequests.AnyAsync(r => r.ListingId == s.Ladder.Id));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == s.Dara.Id || a.OwnerId == s.Niamh.Id));
    }

    [GeneratedRegex("name=\"Version\" value=\"([^\"]+)\"")]
    private static partial Regex RequestVersionField();

    private async Task<Guid> SubmittedRequestAsync(Seeded s)
    {
        using var niamh = site.Client(s.Niamh.Subject);
        var posted = await PostRequestAsync(niamh, s.Ladder.Id, "Clearing gutters on a bungalow");
        return Guid.Parse(posted.Headers.Location!.OriginalString["/Requests/Details/".Length..]);
    }

    private async Task SetProfileAsync(Guid id, DateTimeOffset? identityApproved, int? residence)
    {
        await using var db = site.Database.Open();
        await db.Profiles.Where(p => p.Id == id).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.IdentityApproved, identityApproved)
            .SetProperty(p => p.ResidentialLocalityId, residence));
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task SharerSeesTrustSummaryWithoutPrivateFields()
    {
        var s = await SeedAsync();
        var ballina = Localities.All.First(x => x.Name.StartsWith("Ballina", StringComparison.Ordinal));
        await SetProfileAsync(s.Niamh.Id, new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero), ballina.Id);
        await SetProfileAsync(s.Dara.Id, null, Maynooth.Id);
        var id = await SubmittedRequestAsync(s);
        using var dara = site.Client(s.Dara.Subject);
        using var niamh = site.Client(s.Niamh.Subject);

        var html = WebUtility.HtmlDecode(await dara.GetStringAsync($"/Requests/Details/{id}"));

        var summary = html[html.IndexOf("<h2>Requested by</h2>", StringComparison.Ordinal)..html.IndexOf("<dl>", StringComparison.Ordinal)];
        Assert.Contains($"href=\"/profiles/{s.Niamh.Id}\">Niamh</a>", summary);
        Assert.Contains("Identity verified · 3 Dec 2026 · No vouches yet", summary);
        Assert.Contains($"Member distance · {ballina.From(Maynooth)}", summary);
        Assert.Contains("No ratings yet", summary);
        Assert.Contains("Clearing gutters on a bungalow", html);
        Assert.Contains("<dt>Expires</dt>", html);
        Assert.Contains("Decline this request", html);
        Assert.DoesNotContain(s.Niamh.Subject, html);
        Assert.DoesNotContain("Email address", html);
        Assert.DoesNotContain("Full name", html);

        var seekerView = await niamh.GetStringAsync($"/Requests/Details/{id}");
        Assert.DoesNotContain("Requested by", seekerView);
        Assert.DoesNotContain("Decline", seekerView);
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task DistanceUnavailableWithoutResidences()
    {
        var s = await SeedAsync();
        await SetProfileAsync(s.Dara.Id, null, Maynooth.Id);
        var id = await SubmittedRequestAsync(s);
        using var dara = site.Client(s.Dara.Subject);

        var html = WebUtility.HtmlDecode(await dara.GetStringAsync($"/Requests/Details/{id}"));

        Assert.Contains("Not yet verified · No vouches yet", html);
        Assert.Contains("Distance unavailable", html);
        Assert.DoesNotContain("Member distance", html);
    }

    [Fact, Trait("AC", "AC-7")]
    public async Task SharerConfirmsDeclineAndListingStaysAvailable()
    {
        var s = await SeedAsync();
        var id = await SubmittedRequestAsync(s);
        using var dara = site.Client(s.Dara.Subject);
        using var niamh = site.Client(s.Niamh.Subject);
        using var eoin = site.Client(s.Eoin.Subject);

        var review = await dara.GetStringAsync($"/Requests/Details/{id}");
        Assert.Contains($"href=\"/Requests/Details/{id}?confirmDecline=true#decline\">Decline this request</a>", review);
        Assert.DoesNotContain("<button type=\"submit\">Decline request</button>", review);

        var confirm = await dara.GetStringAsync($"/Requests/Details/{id}?confirmDecline=true");
        Assert.Contains("Decline this request?", confirm);
        Assert.Contains("Niamh will be told the request was declined.", confirm);
        var declined = await dara.PostAsync($"/Requests/Details/{id}?handler=Decline", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", AntiforgeryToken().Match(confirm).Groups[1].Value),
            new("Version", RequestVersionField().Match(confirm).Groups[1].Value)
        ]));

        Assert.Equal(HttpStatusCode.Redirect, declined.StatusCode);
        var after = await dara.GetStringAsync(declined.Headers.Location!.OriginalString);
        Assert.Contains("Request declined.", after);
        Assert.Contains("<strong>Declined</strong>", after);
        Assert.DoesNotContain("Decline this request", after);
        Assert.Contains("<strong>Declined</strong>", await niamh.GetStringAsync($"/Requests/Details/{id}"));
        Assert.Equal(HttpStatusCode.OK, (await eoin.GetAsync($"/Listings/Details/{s.Ladder.Id}")).StatusCode);
        Assert.Contains("Send request", await eoin.GetStringAsync($"/Listings/Request/{s.Ladder.Id}"));
    }

    [Fact, Trait("AC", "AC-12")]
    public async Task SeekerCannotDeclineTheirOwnRequest()
    {
        var s = await SeedAsync();
        var id = await SubmittedRequestAsync(s);
        using var niamh = site.Client(s.Niamh.Subject);
        await using var db = site.Database.Open();
        var version = await db.ListingRequests.Where(r => r.Id == id).Select(r => r.Version).SingleAsync();

        var page = await niamh.GetStringAsync($"/Requests/Details/{id}?confirmDecline=true");
        Assert.DoesNotContain("Decline", page);
        var posted = await niamh.PostAsync($"/Requests/Details/{id}?handler=Decline", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", AntiforgeryToken().Match(page).Groups[1].Value),
            new("Version", version.ToString())
        ]));

        Assert.Equal(HttpStatusCode.NotFound, posted.StatusCode);
        Assert.Equal(RequestState.Open, await db.ListingRequests.Where(r => r.Id == id).Select(r => r.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-14")]
    public async Task DeclineShowsRetryWhenStorageFails()
    {
        var s = await SeedAsync();
        var id = await SubmittedRequestAsync(s);
        await using var db = site.Database.Open();
        var version = await db.ListingRequests.Where(r => r.Id == id).Select(r => r.Version).SingleAsync();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(site.Database.Options())
            .AddInterceptors(new FailRequestSaves()).Options;
        await using var failing = new MarketConnectDbContext(options);
        var page = new RequestDetailsModel(new SharingProfiles(failing), new RequestWorkflow(failing, TimeProvider.System),
            NullLogger<RequestDetailsModel>.Instance)
        {
            PageContext = MemberContext(s.Dara.Subject),
            Version = version
        };

        Assert.IsType<PageResult>(await page.OnPostDeclineAsync(id, CancellationToken.None));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, page.Response.StatusCode);
        Assert.True(page.SaveFailed);
        Assert.True(page.ConfirmDecline);
        Assert.Equal(version, page.Version);
        Assert.NotNull(page.Summary);
        Assert.Equal(RequestState.Open, await db.ListingRequests.Where(r => r.Id == id).Select(r => r.State).SingleAsync());
        Assert.DoesNotContain(await db.Set<ActivityEntry>().Where(a => a.OwnerId == s.Niamh.Id).ToListAsync(), a => !a.Seen);
    }

    [Theory, Trait("AC", "AC-7"), Trait("AC", "AC-8")]
    [InlineData("expired", "This request has already expired.")]
    [InlineData("declined", "This request is no longer active.")]
    [InlineData("changed", "This request changed. Check it before declining.")]
    public async Task StaleDeclineExplainsWhyNothingChanged(string staleBecause, string message)
    {
        var s = await SeedAsync();
        var id = await SubmittedRequestAsync(s);
        using var dara = site.Client(s.Dara.Subject);
        var confirm = await dara.GetStringAsync($"/Requests/Details/{id}?confirmDecline=true");
        await using var db = site.Database.Open();
        var requests = db.ListingRequests.Where(r => r.Id == id);
        await (staleBecause switch
        {
            "expired" => requests.ExecuteUpdateAsync(set => set.SetProperty(r => r.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1))),
            "declined" => requests.ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Declined)),
            _ => requests.ExecuteUpdateAsync(set => set.SetProperty(r => r.Version, Guid.NewGuid()))
        });
        var before = await requests.AsNoTracking().SingleAsync();

        var posted = await dara.PostAsync($"/Requests/Details/{id}?handler=Decline", new FormUrlEncodedContent(
        [
            new("__RequestVerificationToken", AntiforgeryToken().Match(confirm).Groups[1].Value),
            new("Version", RequestVersionField().Match(confirm).Groups[1].Value)
        ]));

        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        Assert.Contains(message, await dara.GetStringAsync(posted.Headers.Location!.OriginalString));
        Assert.Equivalent(before, await requests.AsNoTracking().SingleAsync(), strict: true);
        Assert.DoesNotContain(await db.Set<ActivityEntry>().Where(a => a.OwnerId == s.Niamh.Id).ToListAsync(), a => !a.Seen);
    }
}

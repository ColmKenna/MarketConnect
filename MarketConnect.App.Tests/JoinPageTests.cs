using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Net.Http.Headers;

namespace MarketConnect.App.Tests;

// The Visitor's way into a request: the join prompt, the protected return cookie and the sign-in hook that reads it.
[Collection(RequestSiteCollection.Name), Trait("Story", "US-0061")]
public sealed class JoinPageTests(RequestSite site)
{
    private const string Search = "/Discover?AreaName=Celbridge&Distance=10";
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;

    public static TheoryData<string> ForeignUrls =>
        ["https://evil.example/phish", "//evil.example/phish", "/\\evil.example/phish", "javascript:alert(1)", "/Discover\r\nSet-Cookie: x=1"];

    private async Task<Listing> ListingAsync(bool paused = false)
    {
        await using var db = site.Database.Open();
        var dara = new SharingProfile { Issuer = site.Issuer, Subject = $"dara-{Guid.NewGuid():N}", ProfileName = "Dara" };
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = Maynooth.Id, Paused = paused };
        db.AddRange(dara, ladder);
        await db.SaveChangesAsync();
        return ladder;
    }

    private static string Query(Guid listing, string back) => $"listing={listing}&back={Uri.EscapeDataString(back)}";

    private static SetCookieHeaderValue? ReturnCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? SetCookieHeaderValue.ParseList(values.ToList()).SingleOrDefault(c => c.Name == JoinReturn.CookieName)
            : null;

    private JoinReturn.Target? Decode(string value)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{JoinReturn.CookieName}={value}";
        return site.Services.GetRequiredService<JoinReturn>().Read(http.Request);
    }

    private static async Task<AngleSharp.Html.Dom.IHtmlDocument> PageAsync(HttpResponseMessage response) =>
        await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());

    [Fact, Trait("AC", "AC-1")]
    public async Task VisitorSeesExplanationAndThreeChoices()
    {
        var ladder = await ListingAsync();
        using var visitor = site.Client(null);

        using var response = await visitor.GetAsync($"/Join?{Query(ladder.Id, Search)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(ReturnCookie(response));
        var page = await PageAsync(response);
        Assert.Equal("Request “Ladder”", page.QuerySelector("h1")!.TextContent);
        Assert.Contains("An account lets you request listings, receive Activity alerts and see Member distance and verification details.",
            page.Body!.TextContent);
        var links = page.QuerySelectorAll("main a").Where(a => a.TextContent is "Create an account" or "Sign in" or "Not now")
            .ToDictionary(a => a.TextContent, a => a.GetAttribute("href"));
        Assert.Equal($"/Join?listing={ladder.Id}&back={Uri.EscapeDataString(Search)}&handler=Register", links["Create an account"]);
        Assert.Equal($"/Join?listing={ladder.Id}&back={Uri.EscapeDataString(Search)}&handler=SignIn", links["Sign in"]);
        Assert.Equal(Search, links["Not now"]);
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task ListingDetailsSendsVisitorsToJoinAndMembersToTheForm()
    {
        var ladder = await ListingAsync();
        var niamh = new SharingProfile { Issuer = site.Issuer, Subject = $"niamh-{Guid.NewGuid():N}", ProfileName = "Niamh" };
        await using (var db = site.Database.Open())
        {
            db.Add(niamh);
            await db.SaveChangesAsync();
        }
        using var visitor = site.Client(null);
        using var member = site.Client(niamh.Subject);
        var details = $"/Listings/Details/{ladder.Id}?back={Uri.EscapeDataString(Search)}";

        var asVisitor = await PageAsync(await visitor.GetAsync(details));
        var asMember = await PageAsync(await member.GetAsync(details));

        Assert.Equal($"/Join?listing={ladder.Id}&back={Uri.EscapeDataString(Search)}",
            asVisitor.QuerySelectorAll("a").Single(a => a.TextContent == "Request this listing").GetAttribute("href"));
        Assert.Equal($"/Listings/Request/{ladder.Id}",
            asMember.QuerySelectorAll("a").Single(a => a.TextContent == "Request this listing").GetAttribute("href"));
    }

    [Theory, Trait("AC", "AC-1")]
    [InlineData("")]
    [InlineData("&handler=SignIn")]
    [InlineData("&handler=Register")]
    public async Task MemberIsRedirectedToRequestForm(string handler)
    {
        var ladder = await ListingAsync();
        using var member = site.Client($"niamh-{Guid.NewGuid():N}");

        using var response = await member.GetAsync($"/Join?{Query(ladder.Id, Search)}{handler}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var expected = handler.EndsWith("Register") ? $"{site.Issuer}/Account/Register" : $"/Listings/Request/{ladder.Id}";
        Assert.Equal(expected, response.Headers.Location!.OriginalString);
    }

    [Fact, Trait("AC", "AC-1"), Trait("AC", "AC-2")]
    public async Task RegisterSetsProtectedCookieAndRedirectsToAuthority()
    {
        var ladder = await ListingAsync();
        using var visitor = site.Client(null);

        using var response = await visitor.GetAsync($"/Join?{Query(ladder.Id, Search)}&handler=Register");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"{site.Issuer}/Account/Register", response.Headers.Location!.OriginalString);
        var cookie = Assert.IsType<SetCookieHeaderValue>(ReturnCookie(response));
        Assert.True(cookie.Secure);
        Assert.True(cookie.HttpOnly);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Lax, cookie.SameSite);
        Assert.Equal("/", cookie.Path.Value);
        Assert.Null(cookie.Domain.Value);
        Assert.Equal(TimeSpan.FromHours(24), cookie.MaxAge);
        Assert.DoesNotContain(ladder.Id.ToString(), cookie.Value.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(new JoinReturn.Target(ladder.Id, Search), Decode(cookie.Value.Value!));
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task SignInSetsTheCookieAndGoesToTheRequestForm()
    {
        var ladder = await ListingAsync();
        using var visitor = site.Client(null);

        using var response = await visitor.GetAsync($"/Join?{Query(ladder.Id, Search)}&handler=SignIn");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Listings/Request/{ladder.Id}", response.Headers.Location!.OriginalString);
        Assert.Equal(new JoinReturn.Target(ladder.Id, Search), Decode(ReturnCookie(response)!.Value.Value!));
    }

    [Theory, Trait("AC", "AC-1")]
    [InlineData(true, "")]
    [InlineData(true, "&handler=Register")]
    [InlineData(false, "&handler=SignIn")]
    public async Task UnavailableListingShowsNoChoicesAndSetsNoCookie(bool paused, string handler)
    {
        var id = paused ? (await ListingAsync(paused: true)).Id : Guid.NewGuid();
        using var visitor = site.Client(null);

        using var response = await visitor.GetAsync($"/Join?{Query(id, Search)}{handler}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(ReturnCookie(response));
        var page = await PageAsync(response);
        Assert.Equal("This listing is no longer available.", page.QuerySelector("[role=status]")!.TextContent);
        Assert.Equal(Search, page.QuerySelectorAll("a").Single(a => a.TextContent == "Back to browsing").GetAttribute("href"));
        Assert.DoesNotContain(page.QuerySelectorAll("main a"), a => a.TextContent is "Create an account" or "Sign in");
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task CancelReturnsToLocalBackOrDiscoverAndClearsTheCookie()
    {
        var ladder = await ListingAsync();
        using var visitor = site.Client(null);
        using var register = await visitor.GetAsync($"/Join?{Query(ladder.Id, Search)}&handler=Register");
        var value = ReturnCookie(register)!.Value.Value!;

        async Task<HttpResponseMessage> CancelAsync(string? cookie)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/Join?handler=Cancel");
            if (cookie != null) request.Headers.Add("Cookie", $"{JoinReturn.CookieName}={cookie}");
            return await visitor.SendAsync(request);
        }

        using var withCookie = await CancelAsync(value);
        using var without = await CancelAsync(null);
        using var tampered = await CancelAsync(value[..^4] + (value.EndsWith("AAAA") ? "BBBB" : "AAAA"));

        Assert.Equal(Search, withCookie.Headers.Location!.OriginalString);
        Assert.Equal("/Discover", without.Headers.Location!.OriginalString);
        Assert.Equal("/Discover", tampered.Headers.Location!.OriginalString);
        var cleared = ReturnCookie(withCookie)!;
        Assert.True(cleared.Expires < DateTimeOffset.UtcNow);
        Assert.True(cleared.Secure);
        Assert.Equal("/", cleared.Path.Value);
    }

    [Theory, Trait("AC", "AC-2")]
    [MemberData(nameof(ForeignUrls))]
    public async Task NonLocalBackIsIgnored(string back)
    {
        var ladder = await ListingAsync();
        using var visitor = site.Client(null);

        var page = await PageAsync(await visitor.GetAsync($"/Join?{Query(ladder.Id, back)}"));
        using var register = await visitor.GetAsync($"/Join?{Query(ladder.Id, back)}&handler=Register");

        Assert.Equal("/Discover", page.QuerySelectorAll("a").Single(a => a.TextContent == "Not now").GetAttribute("href"));
        Assert.Equal(new JoinReturn.Target(ladder.Id, null), Decode(ReturnCookie(register)!.Value.Value!));
    }

    // The member app's own OIDC options, resolved from the real host, carry the sign-in hook.
    [Fact, Trait("AC", "AC-2")]
    public async Task SignInCompletionOnTheRealHostUsesTheReturnCookie()
    {
        var ladder = await ListingAsync();
        using var visitor = site.Client(null);
        using var register = await visitor.GetAsync($"/Join?{Query(ladder.Id, Search)}&handler=Register");
        var options = site.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var context = JoinReturnTests.Completion("/", ReturnCookie(register)!.Value.Value, site.Services, options);

        await options.Events.TicketReceived(context);

        Assert.Equal($"/Listings/Request/{ladder.Id}", context.ReturnUri);
        Assert.Contains($"{JoinReturn.CookieName}=;", context.Response.Headers.SetCookie.ToString());
    }
}

[Trait("Story", "US-0061")]
public sealed class JoinReturnTests
{
    private static readonly Guid Listing = Guid.Parse("6f0d7c1e-2b7a-4c8e-9f51-0a1b2c3d4e5f");
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly EphemeralDataProtectionProvider keys = new();
    private readonly IServiceProvider services;

    public JoinReturnTests() =>
        services = new ServiceCollection().AddSingleton<IDataProtectionProvider>(keys).AddSingleton<TimeProvider>(clock)
            .AddSingleton<JoinReturn>().BuildServiceProvider();

    private JoinReturn Join => services.GetRequiredService<JoinReturn>();

    private string Issue(string? back = "/Discover?AreaName=Celbridge")
    {
        var http = new DefaultHttpContext();
        Join.Set(http.Response, Listing, back);
        var header = SetCookieHeaderValue.Parse(http.Response.Headers.SetCookie.ToString());
        return header.Value.Value!;
    }

    private JoinReturn.Target? Read(string value)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.Cookie = $"{JoinReturn.CookieName}={value}";
        return Join.Read(http.Request);
    }

    internal static TicketReceivedContext Completion(string returnUri, string? cookie, IServiceProvider services,
        RemoteAuthenticationOptions? options = null)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        if (cookie != null) http.Request.Headers.Cookie = $"{JoinReturn.CookieName}={cookie}";
        var ticket = new AuthenticationTicket(new System.Security.Claims.ClaimsPrincipal(),
            new AuthenticationProperties { RedirectUri = returnUri }, OpenIdConnectDefaults.AuthenticationScheme);
        // As RemoteAuthenticationHandler builds it: the return address starts as the challenge's RedirectUri.
        return new TicketReceivedContext(http,
            new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler)),
            options ?? new OpenIdConnectOptions(), ticket) { ReturnUri = ticket.Properties.RedirectUri };
    }

    private TicketReceivedContext Complete(string returnUri, string? cookie)
    {
        var context = Completion(returnUri, cookie, services);
        JoinReturn.OnTicketReceived(context).GetAwaiter().GetResult();
        return context;
    }

    private static bool Cleared(TicketReceivedContext context) =>
        Regex.IsMatch(context.Response.Headers.SetCookie.ToString(),
            $"^{Regex.Escape(JoinReturn.CookieName)}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/; secure; samesite=lax; httponly$");

    [Fact, Trait("AC", "AC-2")]
    public void CookieRoundTripsAndExpiresAfterADay()
    {
        var value = Issue();
        clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(new JoinReturn.Target(Listing, "/Discover?AreaName=Celbridge"), Read(value));
        Assert.Equal($"/Listings/Request/{Listing}", Read(value)!.RequestPath);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(Read(value));
    }

    [Fact, Trait("AC", "AC-2")]
    public void TamperedForeignOrMalformedCookiesAreIgnored()
    {
        var value = Issue();
        var other = keys.CreateProtector("Listing.VisitorPreview.v1")
            .Protect($$"""{"L":"{{Listing}}","B":"/Discover","T":{{clock.GetUtcNow().ToUnixTimeSeconds()}}}""");
        var empty = keys.CreateProtector(JoinReturn.Purpose)
            .Protect($$"""{"L":"{{Guid.Empty}}","B":"/Discover","T":{{clock.GetUtcNow().ToUnixTimeSeconds()}}}""");
        var future = keys.CreateProtector(JoinReturn.Purpose)
            .Protect($$"""{"L":"{{Listing}}","B":"/Discover","T":{{clock.GetUtcNow().AddHours(1).ToUnixTimeSeconds()}}}""");

        Assert.Null(Read(value[..^4] + (value.EndsWith("AAAA") ? "BBBB" : "AAAA")));
        Assert.Null(Read(other));
        Assert.Null(Read(empty));
        Assert.Null(Read(future));
        Assert.Null(Read(keys.CreateProtector(JoinReturn.Purpose).Protect("not json")));
        Assert.Null(Read("not-protected"));
        Assert.Null(Read(""));
    }

    [Theory, Trait("AC", "AC-2")]
    [MemberData(nameof(JoinPageTests.ForeignUrls), MemberType = typeof(JoinPageTests))]
    public void NonLocalBackIsNeverStoredOrReturned(string back)
    {
        Assert.Equal(new JoinReturn.Target(Listing, null), Read(Issue(back)));
        // A back URL that only a forged payload could carry is dropped on the way out too.
        var forged = keys.CreateProtector(JoinReturn.Purpose).Protect(System.Text.Json.JsonSerializer.Serialize(
            new { L = Listing, B = back, T = clock.GetUtcNow().ToUnixTimeSeconds() }));
        Assert.Equal(new JoinReturn.Target(Listing, null), Read(forged));
    }

    [Fact, Trait("AC", "AC-1"), Trait("AC", "AC-2")]
    public void DefaultSignInGoesToTheStoredFormAndClearsTheCookie()
    {
        var context = Complete("/", Issue());

        Assert.Equal($"/Listings/Request/{Listing}", context.ReturnUri);
        Assert.True(Cleared(context));
    }

    [Theory, Trait("AC", "AC-2")]
    [InlineData("/Listings/Request/0b1c2d3e-4f50-6172-8394-a5b6c7d8e9f0")]
    [InlineData("/Requests")]
    [InlineData("/?x=1")]
    public void SignInHeadedElsewhereKeepsItsDestinationAndClearsTheCookie(string returnUri)
    {
        var context = Complete(returnUri, Issue());

        Assert.Equal(returnUri, context.ReturnUri);
        Assert.True(Cleared(context));
    }

    [Fact, Trait("AC", "AC-2")]
    public void StaleOrTamperedCookieIsClearedWithoutRedirecting()
    {
        var value = Issue();
        clock.Advance(TimeSpan.FromHours(25));

        var expired = Complete("/", value);
        var tampered = Complete("/", "garbage");

        Assert.Equal("/", expired.ReturnUri);
        Assert.True(Cleared(expired));
        Assert.Equal("/", tampered.ReturnUri);
        Assert.True(Cleared(tampered));
    }

    [Fact, Trait("AC", "AC-2")]
    public void SignInWithoutTheCookieIsUntouched()
    {
        var context = Complete("/", null);

        Assert.Equal("/", context.ReturnUri);
        Assert.Equal(0, context.Response.Headers.SetCookie.Count);
    }
}

using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name)]
public sealed class LiveRegionAndValidationAlertTests(RequestSite site)
{
    private static async Task AssertLayoutLiveRegionsAsync(IDocument doc, HttpClient client)
    {
        IElement? stylesheet = doc.QuerySelector("head link[rel='stylesheet'][href^='/css/site.css']");
        Assert.NotNull(stylesheet);
        string siteCssHref = stylesheet.GetAttribute("href")!;
        Assert.Contains("?v=", siteCssHref);

        IElement? siteScript = doc.QuerySelector("script[src^='/js/site.js']");
        Assert.NotNull(siteScript);
        string siteJsSrc = siteScript.GetAttribute("src")!;
        Assert.Contains("?v=", siteJsSrc);

        using HttpResponseMessage cssResponse = await client.GetAsync(siteCssHref);
        Assert.Equal(HttpStatusCode.OK, cssResponse.StatusCode);
        Assert.False(cssResponse.Headers.CacheControl?.NoStore ?? false);
        Assert.Contains(".visually-hidden", await cssResponse.Content.ReadAsStringAsync());

        using HttpResponseMessage jsResponse = await client.GetAsync(siteJsSrc);
        Assert.Equal(HttpStatusCode.OK, jsResponse.StatusCode);
        Assert.False(jsResponse.Headers.CacheControl?.NoStore ?? false);
        Assert.Contains("window.announceStatus", await jsResponse.Content.ReadAsStringAsync());

        IElement? polite = doc.QuerySelector("#live-status-polite");
        Assert.NotNull(polite);
        Assert.Equal("status", polite.GetAttribute("role"));
        Assert.Equal("polite", polite.GetAttribute("aria-live"));
        Assert.Equal("true", polite.GetAttribute("aria-atomic"));
        Assert.Contains("visually-hidden", polite.ClassList);

        IElement? assertive = doc.QuerySelector("#live-status-assertive");
        Assert.NotNull(assertive);
        Assert.Equal("alert", assertive.GetAttribute("role"));
        Assert.Equal("assertive", assertive.GetAttribute("aria-live"));
        Assert.Equal("true", assertive.GetAttribute("aria-atomic"));
        Assert.Contains("visually-hidden", assertive.ClassList);
    }

    private static IElement[] EmptyValidationAlerts(IDocument doc) =>
        doc.QuerySelectorAll("div[role='alert']")
            .Where(el => el.Id != "live-status-assertive" && string.IsNullOrWhiteSpace(el.TextContent))
            .ToArray();

    [Fact]
    public async Task ReviewPage_InitialGet_HasLiveRegions_NoEmptyValidationAlert_AndAnnouncesSaving()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var author = site.Client(c.Sharer.Subject);

        using HttpResponseMessage response = await author.GetAsync($"/Exchanges/Review/{c.Exchange.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore ?? false);

        string html = await response.Content.ReadAsStringAsync();
        using var doc = new HtmlParser().ParseDocument(html);

        await AssertLayoutLiveRegionsAsync(doc, author);
        Assert.Empty(EmptyValidationAlerts(doc));
        Assert.Null(doc.QuerySelector("main style"));

        IElement? reviewStylesheet = doc.QuerySelector("head link[rel='stylesheet'][href^='/css/review.css']");
        Assert.NotNull(reviewStylesheet);
        string reviewCssHref = reviewStylesheet.GetAttribute("href")!;
        Assert.Contains("?v=", reviewCssHref);
        using HttpResponseMessage reviewCssResponse = await author.GetAsync(reviewCssHref);
        Assert.Equal(HttpStatusCode.OK, reviewCssResponse.StatusCode);
        Assert.Contains(".review-fieldset", await reviewCssResponse.Content.ReadAsStringAsync());

        IElement? reviewScript = doc.QuerySelector("script[src^='/js/review.js']");
        Assert.NotNull(reviewScript);
        string reviewJsSrc = reviewScript.GetAttribute("src")!;
        Assert.Contains("?v=", reviewJsSrc);
        using HttpResponseMessage reviewJsResponse = await author.GetAsync(reviewJsSrc);
        Assert.Equal(HttpStatusCode.OK, reviewJsResponse.StatusCode);
        Assert.Contains("window.announceStatus?.('Saving review...', 'polite')", await reviewJsResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ReviewPage_InvalidPost_RendersValidationAlertWithErrors()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var author = site.Client(c.Sharer.Subject);

        string initial = await author.GetStringAsync($"/Exchanges/Review/{c.Exchange.Id}");
        using var initialDoc = new HtmlParser().ParseDocument(initial);
        string token = initialDoc.QuerySelector("input[name=__RequestVerificationToken]")!.GetAttribute("value")!;

        using var response = await author.PostAsync($"/Exchanges/Review/{c.Exchange.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Input.Feedback"] = ""
            }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string html = await response.Content.ReadAsStringAsync();
        using var doc = new HtmlParser().ParseDocument(html);

        IElement? alert = doc.QuerySelector("div.validation-summary-errors[role='alert']");
        Assert.NotNull(alert);
        Assert.False(string.IsNullOrWhiteSpace(alert.TextContent));
    }

    [Fact]
    public async Task ListingsEdit_InitialGet_HasNoEmptyValidationAlert_AndLocalityUsesAlertForErrors()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var member = site.Client(c.Sharer.Subject);

        string html = await member.GetStringAsync("/Listings/Edit?kind=Produce");
        using var doc = new HtmlParser().ParseDocument(html);

        await AssertLayoutLiveRegionsAsync(doc, member);
        Assert.Empty(EmptyValidationAlerts(doc));

        IElement? townError = doc.QuerySelector("#town-error");
        Assert.NotNull(townError);
        Assert.Null(townError.GetAttribute("role"));
        Assert.True(townError.HasAttribute("hidden"));

        IElement? localityScript = doc.QuerySelector("script[src^='/js/locality.js']");
        Assert.NotNull(localityScript);
        string localityJsSrc = localityScript.GetAttribute("src")!;
        Assert.Contains("?v=", localityJsSrc);
        using HttpResponseMessage localityJsResponse = await member.GetAsync(localityJsSrc);
        Assert.Equal(HttpStatusCode.OK, localityJsResponse.StatusCode);
        string script = await localityJsResponse.Content.ReadAsStringAsync();
        Assert.Contains("errorEl.setAttribute('role', 'alert')", script);
        Assert.Contains("town suggestions available.", script);
    }

    [Fact]
    public async Task ListingsRequest_InitialGet_HasNoEmptyValidationAlert()
    {
        var maynooth = Localities.Find("Maynooth")!;
        await using var db = site.Database.Open();
        var owner = new SharingProfile { Issuer = site.Issuer, Subject = $"owner-{Guid.NewGuid():N}", ProfileName = "Owner" };
        var seeker = new SharingProfile { Issuer = site.Issuer, Subject = $"seeker-{Guid.NewGuid():N}", ProfileName = "Seeker" };
        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            OwnerId = owner.Id,
            Owner = owner,
            Kind = OfferKind.Item,
            Title = "Extension ladder",
            Description = "Aluminium extension ladder",
            PickupId = maynooth.Id
        };
        db.Profiles.AddRange(owner, seeker);
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        using var client = site.Client(seeker.Subject);
        string html = await client.GetStringAsync($"/Listings/Request/{listing.Id}");
        using var doc = new HtmlParser().ParseDocument(html);

        await AssertLayoutLiveRegionsAsync(doc, client);
        Assert.NotNull(doc.QuerySelector("form[method='post']"));
        Assert.Empty(EmptyValidationAlerts(doc));
    }
}

using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name)]
public sealed class LiveRegionAndValidationAlertTests(RequestSite site)
{
    private static void AssertLayoutLiveRegions(IDocument doc, string html)
    {
        Assert.Contains(".visually-hidden", html);
        Assert.Contains("window.announceStatus", html);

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

        string html = await author.GetStringAsync($"/Exchanges/Review/{c.Exchange.Id}");
        using var doc = new HtmlParser().ParseDocument(html);

        AssertLayoutLiveRegions(doc, html);
        Assert.Empty(EmptyValidationAlerts(doc));
        Assert.Contains("window.announceStatus?.('Saving review...', 'polite')", html);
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

        AssertLayoutLiveRegions(doc, html);
        Assert.Empty(EmptyValidationAlerts(doc));

        IElement? townError = doc.QuerySelector("#town-error");
        Assert.NotNull(townError);
        Assert.Null(townError.GetAttribute("role"));
        Assert.True(townError.HasAttribute("hidden"));
        Assert.Contains("townError.setAttribute('role', 'alert')", html);
        Assert.Contains("town suggestions available.", html);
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

        AssertLayoutLiveRegions(doc, html);
        Assert.NotNull(doc.QuerySelector("form[method='post']"));
        Assert.Empty(EmptyValidationAlerts(doc));
    }
}

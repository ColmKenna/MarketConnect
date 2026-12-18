using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name)]
public sealed class AccessibilityAndConfirmationTests(RequestSite site)
{
    private static readonly HtmlParser Parser = new();

    private static string ExtractToken(string html)
    {
        var match = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        Assert.True(match.Success, "Expected antiforgery token in rendered HTML.");
        return match.Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string path, string html,
        params (string Key, string Value)[] fields)
    {
        var values = fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)).ToList();
        values.Add(new("__RequestVerificationToken", ExtractToken(html)));
        using var content = new FormUrlEncodedContent(values);
        return await client.PostAsync(path, content);
    }

    private async Task<(SharingProfile Owner, Listing MultiPhotoListing, Listing SinglePhotoListing)> SeedListingsAsync()
    {
        await using var db = site.Database.Open();
        var subject = $"a11y-{Guid.NewGuid():N}";
        var maynooth = Localities.Find("Maynooth")!;
        var owner = new SharingProfile
        {
            Issuer = site.Issuer,
            Subject = subject,
            ProfileName = $"Neighbour {Guid.NewGuid():N}"[..20],
            LocalityId = maynooth.Id,
            ResidentialLocalityId = maynooth.Id
        };
        var multi = new Listing
        {
            Owner = owner,
            Title = "Cordless Drill Set",
            Description = "Includes charger, carry case, and spare battery.",
            PickupId = maynooth.Id,
            Kind = OfferKind.Item,
            Photos =
            [
                new ListingPhoto { OwnerId = owner.Id, Position = 0, Jpeg = [0xFF, 0xD8, 0xFF, 0xD9] },
                new ListingPhoto { OwnerId = owner.Id, Position = 1, Jpeg = [0xFF, 0xD8, 0xFF, 0xD9] },
                new ListingPhoto { OwnerId = owner.Id, Position = 2, Jpeg = [0xFF, 0xD8, 0xFF, 0xD9] }
            ]
        };
        var single = new Listing
        {
            Owner = owner,
            Title = "Garden Spade",
            Description = "Sturdy steel spade for digging.",
            PickupId = maynooth.Id,
            Kind = OfferKind.Item,
            Photos =
            [
                new ListingPhoto { OwnerId = owner.Id, Position = 0, Jpeg = [0xFF, 0xD8, 0xFF, 0xD9] }
            ]
        };
        db.Profiles.Add(owner);
        db.Listings.AddRange(multi, single);
        await db.SaveChangesAsync();
        return (owner, multi, single);
    }

    [Fact]
    public async Task DetailsPageRendersOneH1InBothBranchesAndNumberedAltTextForMultiplePhotos()
    {
        var (_, multi, single) = await SeedListingsAsync();
        using var client = site.Client(null);

        var detailHtml = await client.GetStringAsync($"/Listings/Details/{multi.Id}");
        var detailDoc = await Parser.ParseDocumentAsync(detailHtml);
        var h1s = detailDoc.QuerySelectorAll("h1");
        Assert.Single(h1s);
        Assert.Equal("Cordless Drill Set", h1s[0].TextContent.Trim());
        Assert.Empty(detailDoc.QuerySelectorAll("article h2"));
        var alts = detailDoc.QuerySelectorAll("article img").Select(i => i.GetAttribute("alt") ?? "").ToArray();
        Assert.Equal([
            "Photo 1 of 3 for Cordless Drill Set",
            "Photo 2 of 3 for Cordless Drill Set",
            "Photo 3 of 3 for Cordless Drill Set"
        ], alts);

        var singleHtml = await client.GetStringAsync($"/Listings/Details/{single.Id}");
        var singleDoc = await Parser.ParseDocumentAsync(singleHtml);
        var singleAlts = singleDoc.QuerySelectorAll("article img").Select(i => i.GetAttribute("alt") ?? "").ToArray();
        Assert.Equal(["Garden Spade"], singleAlts);

        var missingResponse = await client.GetAsync($"/Listings/Details/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        var missingDoc = await Parser.ParseDocumentAsync(await missingResponse.Content.ReadAsStringAsync());
        var missingH1s = missingDoc.QuerySelectorAll("h1");
        Assert.Single(missingH1s);
        Assert.Equal("Listing unavailable", missingH1s[0].TextContent.Trim());
    }

    [Fact]
    public async Task DiscoverAndProfileNestOfferTitlesAsH3UnderH2()
    {
        var (owner, multi, _) = await SeedListingsAsync();
        using var client = site.Client(owner.Subject);

        var discoverHtml = await client.GetStringAsync("/Discover?AreaName=Maynooth&Keyword=Cordless+Drill+Set");
        var discoverDoc = await Parser.ParseDocumentAsync(discoverHtml);
        Assert.Single(discoverDoc.QuerySelectorAll("h1"));
        Assert.NotEmpty(discoverDoc.QuerySelectorAll("h2"));
        var discoverOfferHeading = discoverDoc.QuerySelector("article h3");
        Assert.NotNull(discoverOfferHeading);
        Assert.Equal("Cordless Drill Set", discoverOfferHeading.TextContent.Trim());
        Assert.Empty(discoverDoc.QuerySelectorAll("article h2"));
        var cardImg = discoverDoc.QuerySelector("article img");
        Assert.Equal("Photo 1 of 3 for Cordless Drill Set", cardImg?.GetAttribute("alt"));

        var profileHtml = await client.GetStringAsync($"/profiles/{owner.Id}");
        var profileDoc = await Parser.ParseDocumentAsync(profileHtml);
        Assert.Single(profileDoc.QuerySelectorAll("h1"));
        Assert.Contains(profileDoc.QuerySelectorAll("h2"), h => h.TextContent.Trim() == "Listings");
        var profileOfferHeadings = profileDoc.QuerySelectorAll("article h3").Select(h => h.TextContent.Trim()).ToList();
        Assert.Contains(multi.Title, profileOfferHeadings);
        Assert.Empty(profileDoc.QuerySelectorAll("article h2"));
    }

    [Fact]
    public async Task EditPageGroupsPhotoRemovalCheckboxesWithUniqueLabelsAndPreviewUsesH3()
    {
        var (owner, multi, _) = await SeedListingsAsync();
        using var client = site.Client(owner.Subject);

        var editHtml = await client.GetStringAsync($"/Listings/Edit/{multi.Id}");
        var editDoc = await Parser.ParseDocumentAsync(editHtml);
        var fieldset = editDoc.QuerySelector("fieldset");
        Assert.NotNull(fieldset);
        var legend = fieldset.QuerySelector("legend");
        Assert.NotNull(legend);
        Assert.False(string.IsNullOrWhiteSpace(legend.TextContent));

        var labels = fieldset.QuerySelectorAll("label").Select(l => l.TextContent.Trim()).ToArray();
        Assert.Equal(["Remove photograph 1", "Remove photograph 2", "Remove photograph 3"], labels);
        var imgs = fieldset.QuerySelectorAll("img");
        Assert.Equal(3, imgs.Length);
        Assert.All(imgs, img => Assert.Equal("", img.GetAttribute("alt")));

        var fields = new List<(string, string)>
        {
            ("Kind", multi.Kind.ToString()),
            ("PublicationId", multi.Id.ToString()),
            ("Version", multi.Version.ToString()),
            ("Input.Title", "Cordless Drill Set Updated"),
            ("Input.Description", multi.Description),
            ("Input.Pickup", "Maynooth, Kildare"),
            ("action", "save")
        };
        foreach (var photo in multi.Photos.OrderBy(p => p.Position))
            fields.Add(("Input.PhotoIds", photo.Id.ToString()));

        var previewResponse = await PostFormAsync(client, $"/Listings/Edit/{multi.Id}", editHtml, fields.ToArray());
        Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
        var previewDoc = await Parser.ParseDocumentAsync(await previewResponse.Content.ReadAsStringAsync());
        Assert.Single(previewDoc.QuerySelectorAll("h1"));
        var h2Texts = previewDoc.QuerySelectorAll("h2").Select(h => h.TextContent.Trim()).ToArray();
        Assert.Equal(["Search card", "Listing detail"], h2Texts);
        var offerH3s = previewDoc.QuerySelectorAll("article h3").Select(h => h.TextContent.Trim()).ToArray();
        Assert.Equal(["Cordless Drill Set Updated", "Cordless Drill Set Updated"], offerH3s);
        Assert.Empty(previewDoc.QuerySelectorAll("article h2"));
    }

    [Fact]
    public async Task VerificationWithdrawalRequiresDisclosureAndConfirmationBeforeDeletingEvidence()
    {
        var (owner, _, _) = await SeedListingsAsync();
        Guid caseId;
        await using (var db = site.Database.Open())
        {
            var workflow = new VerificationWorkflow(db, TimeProvider.System);
            var error = await workflow.Submit(owner.Id, CheckType.Identity, owner.ResidentialLocalityId,
                [[1, 2, 3]], () => Task.FromResult(true));
            Assert.Null(error);
            caseId = await workflow.Cases.Where(x => x.OwnerId == owner.Id && x.State == Outcome.Pending)
                .Select(x => x.Id).SingleAsync();
        }

        using var client = site.Client(owner.Subject);
        var html = await client.GetStringAsync("/Verification");
        var doc = await Parser.ParseDocumentAsync(html);
        var caseArticle = doc.QuerySelector($"#case-{caseId}");
        Assert.NotNull(caseArticle);

        var details = caseArticle.QuerySelector("details");
        Assert.NotNull(details);
        Assert.False(details.HasAttribute("open"));
        Assert.Equal("Withdraw Identity", details.QuerySelector("summary")?.TextContent.Trim());

        var confirmCheckbox = details.QuerySelector("input[type='checkbox'][name='confirm']") as IHtmlInputElement;
        Assert.NotNull(confirmCheckbox);
        Assert.True(confirmCheckbox.IsRequired);

        // Unconfirmed POST must be rejected without deleting evidence or changing case state.
        var unconfirmed = await PostFormAsync(client, "/Verification?handler=Withdraw", html,
            ("id", caseId.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, unconfirmed.StatusCode);
        await using (var db = site.Database.Open())
        {
            var pendingCase = await db.Set<VerificationCase>().SingleAsync(x => x.Id == caseId);
            Assert.Equal(Outcome.Pending, pendingCase.State);
            Assert.True(await db.Set<EvidencePage>().AnyAsync(x => x.CaseId == caseId));
        }

        // Confirmed POST must withdraw the case and delete evidence.
        var freshHtml = await client.GetStringAsync("/Verification");
        var confirmed = await PostFormAsync(client, "/Verification?handler=Withdraw", freshHtml,
            ("id", caseId.ToString()), ("confirm", "true"));
        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
        await using (var db = site.Database.Open())
        {
            var withdrawnCase = await db.Set<VerificationCase>().SingleAsync(x => x.Id == caseId);
            Assert.Equal(Outcome.Withdrawn, withdrawnCase.State);
            Assert.False(await db.Set<EvidencePage>().AnyAsync(x => x.CaseId == caseId));
        }
    }
}

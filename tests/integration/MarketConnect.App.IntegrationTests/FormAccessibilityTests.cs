using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using MarketConnect.Domain;

namespace MarketConnect.App.Tests;

[Collection(RequestSiteCollection.Name)]
public sealed class FormAccessibilityTests(RequestSite site)
{
    [Fact]
    public async Task ReviewForm_RendersRequiredAttributesAndAriaValidationOnInvalidPost()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var client = site.Client(c.Sharer.Subject);
        string path = $"/Exchanges/Review/{c.Exchange.Id}";

        string getHtml = await client.GetStringAsync(path);
        using var getDoc = new HtmlParser().ParseDocument(getHtml);

        IElement[] overallRadios = getDoc.QuerySelectorAll("input[name='Input.Overall']").ToArray();
        Assert.NotEmpty(overallRadios);
        Assert.All(overallRadios, radio => Assert.True(radio.HasAttribute("required")));

        IElement feedback = getDoc.QuerySelector("textarea[name='Input.Feedback']")!;
        Assert.True(feedback.HasAttribute("required"));
        Assert.NotNull(getDoc.GetElementById("Input_Overall-error"));
        Assert.NotNull(getDoc.GetElementById("Input_Feedback-error"));

        string token = getDoc.QuerySelector("input[name='__RequestVerificationToken']")!.GetAttribute("value")!;
        using var post = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.Overall"] = "",
            ["Input.Feedback"] = "   "
        }));
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);

        using var postDoc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());

        IElement[] invalidRadios = postDoc.QuerySelectorAll("input[name='Input.Overall']").ToArray();
        Assert.NotEmpty(invalidRadios);
        Assert.All(invalidRadios, radio =>
        {
            Assert.Equal("true", radio.GetAttribute("aria-invalid"));
            Assert.Contains("Input_Overall-error", radio.GetAttribute("aria-describedby") ?? "");
        });
        IElement overallError = postDoc.GetElementById("Input_Overall-error")!;
        Assert.False(string.IsNullOrWhiteSpace(overallError.TextContent));

        IElement invalidFeedback = postDoc.QuerySelector("textarea[name='Input.Feedback']")!;
        Assert.Equal("true", invalidFeedback.GetAttribute("aria-invalid"));
        Assert.Contains("Input_Feedback-error", invalidFeedback.GetAttribute("aria-describedby") ?? "");
        IElement feedbackError = postDoc.GetElementById("Input_Feedback-error")!;
        Assert.False(string.IsNullOrWhiteSpace(feedbackError.TextContent));
    }

    [Fact]
    public async Task ReportForm_RendersRequiredAttributesAndAriaValidationOnInvalidPost()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var client = site.Client(c.Seeker.Subject);
        string path = $"/report/profile/{c.Sharer.Id}";

        string getHtml = await client.GetStringAsync(path);
        using var getDoc = new HtmlParser().ParseDocument(getHtml);

        IElement[] reasonRadios = getDoc.QuerySelectorAll("input[name='Reason']").ToArray();
        Assert.NotEmpty(reasonRadios);
        Assert.All(reasonRadios, radio => Assert.True(radio.HasAttribute("required")));
        Assert.NotNull(getDoc.QuerySelector("legend .required"));
        Assert.NotNull(getDoc.GetElementById("Reason-error"));
        Assert.NotNull(getDoc.GetElementById("Detail-error"));

        string token = getDoc.QuerySelector("input[name='__RequestVerificationToken']")!.GetAttribute("value")!;
        using var post = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.OK, post.StatusCode);

        using var postDoc = new HtmlParser().ParseDocument(await post.Content.ReadAsStringAsync());
        IElement[] invalidRadios = postDoc.QuerySelectorAll("input[name='Reason']").ToArray();
        Assert.All(invalidRadios, radio =>
        {
            Assert.Equal("true", radio.GetAttribute("aria-invalid"));
            Assert.Contains("Reason-error", radio.GetAttribute("aria-describedby") ?? "");
        });
        IElement reasonError = postDoc.GetElementById("Reason-error")!;
        Assert.False(string.IsNullOrWhiteSpace(reasonError.TextContent));
    }

    [Fact]
    public async Task VerificationPage_UsesAddressLevel2AutocompleteAndPersistentAlertRegion()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var client = site.Client(c.Sharer.Subject);

        string html = await client.GetStringAsync("/Verification");
        Assert.DoesNotContain("setCustomValidity", html);
        Assert.DoesNotContain("reportValidity", html);

        using var doc = new HtmlParser().ParseDocument(html);
        IElement locality = doc.QuerySelector("input[name='locality']")!;
        Assert.Equal("address-level2", locality.GetAttribute("autocomplete"));

        IElement fileInput = doc.QuerySelector("input[type='file'][name='files']")!;
        string? errorTarget = fileInput.GetAttribute("data-error-target");
        Assert.False(string.IsNullOrWhiteSpace(errorTarget));
        IElement? alertRegion = doc.GetElementById(errorTarget!);
        Assert.NotNull(alertRegion);
        Assert.True(alertRegion!.HasAttribute("hidden"));
        Assert.Null(alertRegion.GetAttribute("role"));
        var script = Assert.Single(doc.QuerySelectorAll("script[src^='/js/verification.js']"));
        string source = await client.GetStringAsync(script.GetAttribute("src")!);
        Assert.DoesNotContain("setCustomValidity", source);
        Assert.DoesNotContain("reportValidity", source);
        Assert.Contains("errorEl.setAttribute('role', 'alert')", source);
        Assert.Contains("errorEl.hidden = false", source);
        Assert.Contains("errorEl.removeAttribute('role')", source);
        Assert.Contains("errorEl.hidden = true", source);
        Assert.NotEmpty(doc.QuerySelectorAll("label .required"));
    }

    [Fact]
    public async Task DiscoverAndListingEditPages_RenderVisibleRequiredMarkersAndValidationSpans()
    {
        var c = await ReviewCase.CompleteAsync(site, TimeProvider.System);
        using var client = site.Client(c.Sharer.Subject);

        using var discoverDoc = new HtmlParser().ParseDocument(await client.GetStringAsync("/Discover"));
        Assert.NotNull(discoverDoc.QuerySelector("label .required"));
        Assert.NotNull(discoverDoc.GetElementById("AreaName-error"));

        using var editDoc = new HtmlParser().ParseDocument(await client.GetStringAsync($"/Listings/Edit?kind={OfferKind.Produce}"));
        Assert.True(editDoc.QuerySelectorAll("label .required").Length >= 6);
        Assert.NotNull(editDoc.GetElementById("Input_Title-error"));
        Assert.NotNull(editDoc.GetElementById("Input_Description-error"));
        Assert.NotNull(editDoc.GetElementById("Input_Pickup-error"));
        Assert.NotNull(editDoc.GetElementById("Input_Quantity-error"));
        Assert.NotNull(editDoc.GetElementById("Input_Unit-error"));
        Assert.NotNull(editDoc.GetElementById("Input_SpoilBy-error"));
    }
}

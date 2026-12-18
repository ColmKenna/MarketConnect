using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Duende.IdentityServer.Models;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Shared;

public class LiveRegionAccessibilityIntegrationTests : IDisposable
{
    private readonly HttpClient _client;
    private readonly AdminWebFactory _factory;

    public LiveRegionAccessibilityIntegrationTests()
    {
        _factory = new AdminWebFactory();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static async Task<IDocument> GetDocumentAsync(HttpResponseMessage response)
    {
        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext context = BrowsingContext.New(AngleSharp.Configuration.Default);
        return await context.OpenAsync(m => m.Content(html));
    }

    private static void AssertSharedLiveRegions(IDocument doc)
    {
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

    [Fact]
    public async Task AdminLayout_RendersSharedPoliteAndAssertiveLiveRegions()
    {
        HttpResponseMessage response = await _client.GetAsync("/Admin/Clients/Create");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        IDocument doc = await GetDocumentAsync(response);
        AssertSharedLiveRegions(doc);
    }

    [Fact]
    public async Task PublicLayout_RendersSharedPoliteAndAssertiveLiveRegions()
    {
        HttpResponseMessage response = await _client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        IDocument doc = await GetDocumentAsync(response);
        AssertSharedLiveRegions(doc);
    }

    [Fact]
    public async Task SecretRevealBanner_ExposesStatusRole_HidesDecorativeEmojis_AndUsesSingleCopyBinding()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext db = sp.GetRequiredService<ConfigurationDbContext>();
            if (!await db.IdentityResources.AnyAsync(r => r.Name == "openid"))
            {
                db.IdentityResources.Add(new Duende.IdentityServer.Models.IdentityResources.OpenId().ToEntity());
                await db.SaveChangesAsync();
            }
        });

        HttpResponseMessage initial = await _client.GetAsync("/Admin/Clients/Create");
        initial.EnsureSuccessStatusCode();
        IDocument initialDoc = await GetDocumentAsync(initial);
        var tokenInput = initialDoc.QuerySelector("input[name='__RequestVerificationToken']") as IHtmlInputElement;
        string cookie = string.Join("; ", initial.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));

        string clientId = $"live-region-client-{Guid.NewGuid():N}";
        var postRequest = new HttpRequestMessage(HttpMethod.Post, "/Admin/Clients/Create");
        postRequest.Headers.Add("Cookie", cookie);
        postRequest.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenInput!.Value,
            ["Input.ClientId"] = clientId,
            ["Input.ClientName"] = "Live Region Test Client",
            ["Input.SelectedPreset"] = "web",
            ["Input.RequirePkce"] = "true",
            ["Input.RequireClientSecret"] = "true",
            ["Input.GrantTypes"] = "authorization_code",
            ["Input.RedirectUris"] = "https://localhost:5001/signin-oidc",
            ["Input.AllowedScopes"] = "openid"
        });

        HttpResponseMessage postResponse = await _client.SendAsync(postRequest);
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);

        var getRequest = new HttpRequestMessage(HttpMethod.Get, postResponse.Headers.Location);
        string responseCookies = postResponse.Headers.Contains("Set-Cookie")
            ? string.Join("; ", postResponse.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]))
            : cookie;
        getRequest.Headers.Add("Cookie", responseCookies);

        HttpResponseMessage getResponse = await _client.SendAsync(getRequest);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        IDocument doc = await GetDocumentAsync(getResponse);
        IElement? banner = doc.QuerySelector("#secret-reveal-banner");
        Assert.NotNull(banner);
        Assert.Equal("status", banner.GetAttribute("role"));

        IElement[] hiddenEmojis = banner.QuerySelectorAll("[aria-hidden='true']").ToArray();
        Assert.Contains(hiddenEmojis, el => el.TextContent.Contains("🔑"));
        Assert.Contains(hiddenEmojis, el => el.TextContent.Contains("⚠"));

        IElement? copyButton = banner.QuerySelector("#copy-secret-btn");
        Assert.NotNull(copyButton);
        Assert.Equal("generated-secret-input", copyButton.GetAttribute("data-copy-target"));
        Assert.Null(copyButton.GetAttribute("onclick"));
    }
}

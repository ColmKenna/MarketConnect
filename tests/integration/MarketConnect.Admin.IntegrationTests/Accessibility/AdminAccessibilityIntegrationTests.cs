using System.Net;
using AngleSharp;
using AngleSharp.Dom;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Entities;
using MarketConnect.Admin.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Accessibility;

public sealed class AdminAccessibilityIntegrationTests : IDisposable
{
    private readonly AdminWebFactory _factory;
    private readonly HttpClient _client;

    public AdminAccessibilityIntegrationTests()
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

    private static async Task<IDocument> ParseAsync(HttpResponseMessage response)
    {
        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext context = BrowsingContext.New(AngleSharp.Configuration.Default);
        return await context.OpenAsync(m => m.Content(html));
    }

    private static void AssertNoSkippedHeadingLevels(IDocument doc)
    {
        var levels = doc.QuerySelectorAll("h1, h2, h3, h4, h5, h6")
            .Select(h => int.Parse(h.TagName[1..]))
            .ToList();
        Assert.NotEmpty(levels);
        Assert.Equal(1, levels[0]);
        for (int i = 1; i < levels.Count; i++)
        {
            Assert.True(levels[i] <= levels[i - 1] + 1,
                $"Heading level jumped from h{levels[i - 1]} to h{levels[i]}.");
        }
    }

    private static void AssertBackLinkSvgHidden(IDocument doc)
    {
        var svgs = doc.QuerySelectorAll("a.back-link svg.back-icon");
        Assert.NotEmpty(svgs);
        Assert.All(svgs, svg =>
        {
            Assert.Equal("true", svg.GetAttribute("aria-hidden"));
            Assert.Equal("false", svg.GetAttribute("focusable"));
        });
    }

    [Fact]
    public async Task ClientAuthenticationAndTokenSettingsUseValidHeadingOutlineAndHiddenBackLinkSvg()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.Clients.Add(new Client
            {
                ClientId = "a11y-client",
                ClientName = "Accessibility Client",
                Enabled = true,
                AllowedGrantTypes = [new ClientGrantType { GrantType = "authorization_code" }]
            });
            await configDb.SaveChangesAsync();
        });

        HttpResponseMessage authResponse = await _client.GetAsync("/Admin/Clients/Authentication/a11y-client");
        Assert.Equal(HttpStatusCode.OK, authResponse.StatusCode);
        IDocument authDoc = await ParseAsync(authResponse);
        AssertNoSkippedHeadingLevels(authDoc);
        Assert.Contains(authDoc.QuerySelectorAll("h2.subsection-heading"), h => h.TextContent.Trim() == "Logout Channels");
        AssertBackLinkSvgHidden(authDoc);

        HttpResponseMessage tokenResponse = await _client.GetAsync("/Admin/Clients/TokenSettings/a11y-client");
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        IDocument tokenDoc = await ParseAsync(tokenResponse);
        AssertNoSkippedHeadingLevels(tokenDoc);
        Assert.Contains(tokenDoc.QuerySelectorAll("h2.subsection-heading"), h => h.TextContent.Trim() == "Refresh Token Policies");
        AssertBackLinkSvgHidden(tokenDoc);
    }

    [Fact]
    public async Task ApiResourceEditorUsesH2SectionHeadingsAndHiddenBackLinkSvg()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.ApiScopes.Add(new ApiScope { Name = "a11y.read", Enabled = true });
            configDb.ApiResources.Add(new ApiResource
            {
                Name = "a11y.api",
                DisplayName = "A11y API",
                Enabled = true
            });
            await configDb.SaveChangesAsync();
        });

        HttpResponseMessage response = await _client.GetAsync("/Admin/Apis/Editor?name=a11y.api&tab=scopes");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        AssertNoSkippedHeadingLevels(doc);
        var h2Texts = doc.QuerySelectorAll("h2.section-title").Select(h => h.TextContent.Trim()).ToList();
        Assert.Contains("Danger zone", h2Texts);
        Assert.Contains("Generate a new secret", h2Texts);
        Assert.Contains("Attach an existing scope", h2Texts);
        Assert.Contains("Create a new scope", h2Texts);
        Assert.Contains("Add a claim type", h2Texts);
        Assert.Empty(doc.QuerySelectorAll("h3.section-title"));
        AssertBackLinkSvgHidden(doc);
    }

    [Fact]
    public async Task LockedScopeChipsExposeLockReasonViaKeyboardAccessibleDetailsDisclosure()
    {
        await _factory.RunInScopeAsync(async sp =>
        {
            ConfigurationDbContext configDb = sp.GetRequiredService<ConfigurationDbContext>();
            configDb.IdentityResources.Add(new IdentityResource
            {
                Name = "openid",
                DisplayName = "OpenID",
                Enabled = true,
                UserClaims = [new IdentityResourceClaim { Type = "sub" }]
            });
            await configDb.SaveChangesAsync();
        });

        HttpResponseMessage response = await _client.GetAsync("/Admin/IdentityResources/Edit?name=openid");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        IElement? lockedChip = doc.QuerySelector(".scope-chip-container[data-claim-locked='true']");
        Assert.NotNull(lockedChip);
        Assert.Null(lockedChip.QuerySelector("span[title]"));

        IElement? details = lockedChip.QuerySelector("details.scope-chip-lock");
        Assert.NotNull(details);
        IElement? summary = details.QuerySelector("summary");
        Assert.NotNull(summary);
        Assert.False(string.IsNullOrWhiteSpace(summary.GetAttribute("aria-label")));

        IElement? reason = details.QuerySelector(".scope-chip-lock-reason");
        Assert.NotNull(reason);
        Assert.False(string.IsNullOrWhiteSpace(reason.TextContent));
        AssertBackLinkSvgHidden(doc);
    }
}

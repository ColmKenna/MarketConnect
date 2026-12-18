using System.Net;
using System.Security.Claims;
using AngleSharp;
using AngleSharp.Dom;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Admin.Tests.Moderation;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Shared;

public sealed class StaffLayoutChromeIntegrationTests(
    AdminWebFactory factory,
    ModeratorDatabaseFixture sharingDatabase)
    : IClassFixture<AdminWebFactory>, IClassFixture<ModeratorDatabaseFixture>
{
    private const string Issuer = "https://identity.test";
    private const string StaffUserId = "admin-test-id";

    private WebApplicationFactory<Program> CreateHost(MarketConnectDbContext db) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Registration:Authority", Issuer);
            builder.ConfigureTestServices(services =>
                services.PostConfigure<IdentityOptions>(o =>
                    o.ClaimsIdentity.UserIdClaimType = ClaimTypes.NameIdentifier));
        });

    private static HttpClient CreateSysAdminClient(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static HttpClient CreateNonSysAdminStaffClient(WebApplicationFactory<Program> host)
    {
        HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "non-admin");
        return client;
    }

    private static HttpClient CreateAnonymousClient(WebApplicationFactory<Program> host)
    {
        HttpClient client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");
        return client;
    }

    private static async Task<IDocument> ParseAsync(HttpResponseMessage response)
    {
        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext context = BrowsingContext.New(AngleSharp.Configuration.Default);
        return await context.OpenAsync(req => req.Content(html));
    }

    private static async Task GrantStaffPermissionsAsync(MarketConnectDbContext db)
    {
        var moderation = new ModerationWorkflow(db, TimeProvider.System);
        await moderation.PermissionAsync("sysadmin", StaffUserId, grant: true);
        var verification = new VerificationWorkflow(db, TimeProvider.System);
        await verification.Permission("sysadmin", StaffUserId, true);
    }

    [Theory]
    [InlineData("/Moderation", "Moderation")]
    [InlineData("/Moderation/History", "History")]
    [InlineData("/Verification", "Verification reviews")]
    public async Task NonSysAdminStaffPages_UseAdminLayoutWithNoSidebarChrome(string path, string expectedCurrentCrumb)
    {
        await using MarketConnectDbContext db = sharingDatabase.Open();
        await GrantStaffPermissionsAsync(db);
        using WebApplicationFactory<Program> host = CreateHost(db);
        using HttpClient client = CreateNonSysAdminStaffClient(host);

        HttpResponseMessage response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string html = await response.Content.ReadAsStringAsync();
        IBrowsingContext context = BrowsingContext.New(AngleSharp.Configuration.Default);
        IDocument doc = await context.OpenAsync(req => req.Content(html));

        Assert.True(doc.Body?.ClassList.Contains("no-sidebar"), $"Expected body.no-sidebar on {path}");
        Assert.Null(doc.QuerySelector("#sidebar"));
        Assert.Null(doc.QuerySelector("#burger"));
        Assert.Null(doc.QuerySelector(".public-container"));
        Assert.DoesNotContain("admin_sidebar_collapsed", html, StringComparison.Ordinal);

        IElement? skipLink = doc.QuerySelector("body a.skip-link");
        Assert.NotNull(skipLink);
        Assert.Equal("#main-content", skipLink!.GetAttribute("href"));

        IElement? main = doc.QuerySelector("main.main#main-content");
        Assert.NotNull(main);
        Assert.Equal("-1", main!.GetAttribute("tabindex"));

        IElement? userBtn = doc.QuerySelector("button#userBtn");
        Assert.NotNull(userBtn);
        Assert.Equal("button", userBtn!.GetAttribute("type"));

        IElement? currentCrumb = doc.QuerySelector("nav[aria-label='Breadcrumb'] span.current");
        Assert.NotNull(currentCrumb);
        Assert.Equal(expectedCurrentCrumb, currentCrumb!.TextContent.Trim());
        Assert.Equal("page", currentCrumb.GetAttribute("aria-current"));
    }

    [Fact]
    public async Task SysAdminDashboard_RendersStaffCardsWithoutBareLinks_AndIncludesSidebarItems()
    {
        using HttpClient client = CreateSysAdminClient(factory);

        HttpResponseMessage response = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        Assert.False(doc.Body?.ClassList.Contains("no-sidebar") ?? false);
        Assert.NotNull(doc.QuerySelector("#sidebar"));
        Assert.NotNull(doc.QuerySelector("#burger"));

        IElement? userBtn = doc.QuerySelector("button#userBtn");
        Assert.NotNull(userBtn);
        Assert.Equal("button", userBtn!.GetAttribute("type"));

        // Staff pages appear in dashboard cards
        Assert.NotNull(doc.QuerySelector("a#dashboard-card-moderators.dashboard-card"));
        Assert.NotNull(doc.QuerySelector("a#dashboard-card-reviewers.dashboard-card"));
        Assert.NotNull(doc.QuerySelector("a#dashboard-card-suspensions.dashboard-card"));

        // Bare links removed from main content
        var mainLinks = doc.QuerySelectorAll("main a").Select(a => a.TextContent.Trim()).ToList();
        Assert.DoesNotContain("Manage Verification Reviewers", mainLinks);
        Assert.DoesNotContain("Manage Moderators", mainLinks);
        Assert.DoesNotContain("Member suspensions and escalations", mainLinks);

        // Staff pages appear in sidebar
        Assert.NotNull(doc.QuerySelector("nav[aria-label='Main'] a[data-tip='Moderators']"));
        Assert.NotNull(doc.QuerySelector("nav[aria-label='Main'] a[data-tip='Reviewers']"));
        Assert.NotNull(doc.QuerySelector("nav[aria-label='Main'] a[data-tip='Suspensions']"));
    }

    [Theory]
    [InlineData("/Admin/Moderators", "Moderators", "Moderators")]
    [InlineData("/Admin/Reviewers", "Reviewers", "Reviewers")]
    [InlineData("/Admin/Suspensions", "Suspensions", "Suspensions")]
    [InlineData("/Admin/Suspensions/History", "Suspensions", "History")]
    public async Task SysAdminStaffPages_RenderPageHeaderBreadcrumbsAndActiveSidebarItem(
        string path,
        string expectedActiveTip,
        string expectedCurrentCrumb)
    {
        await using MarketConnectDbContext db = sharingDatabase.Open();
        using WebApplicationFactory<Program> host = CreateHost(db);
        using HttpClient client = CreateSysAdminClient(host);

        HttpResponseMessage response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        IElement? pageHeader = doc.QuerySelector("div.page-header h1.page-title");
        Assert.NotNull(pageHeader);

        IElement? currentCrumb = doc.QuerySelector("nav[aria-label='Breadcrumb'] span.current");
        Assert.NotNull(currentCrumb);
        Assert.Equal(expectedCurrentCrumb, currentCrumb!.TextContent.Trim());

        var activeNavItems = doc.QuerySelectorAll("a.nav-item.active").ToList();
        Assert.Single(activeNavItems);
        Assert.Equal(expectedActiveTip, activeNavItems[0].GetAttribute("data-tip"));
    }

    [Fact]
    public async Task SysAdminSuspensionMemberPage_RendersPageHeaderBreadcrumbsAndActiveSidebarItem()
    {
        await using MarketConnectDbContext db = sharingDatabase.Open();
        var member = new SharingProfile
        {
            Issuer = Issuer,
            Subject = $"member-{Guid.NewGuid():N}",
            ProfileName = "Aoife Murphy"
        };
        db.Add(member);
        await db.SaveChangesAsync();

        using WebApplicationFactory<Program> host = CreateHost(db);
        using HttpClient client = CreateSysAdminClient(host);

        HttpResponseMessage response = await client.GetAsync($"/Admin/Suspensions/Member/{member.Id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        IElement? heading = doc.QuerySelector("div.page-header h1.page-title");
        Assert.NotNull(heading);
        Assert.Equal(member.ProfileName, heading!.TextContent.Trim());

        IElement? currentCrumb = doc.QuerySelector("nav[aria-label='Breadcrumb'] span.current");
        Assert.NotNull(currentCrumb);
        Assert.Equal(member.ProfileName, currentCrumb!.TextContent.Trim());

        var activeNavItems = doc.QuerySelectorAll("a.nav-item.active").ToList();
        Assert.Single(activeNavItems);
        Assert.Equal("Suspensions", activeNavItems[0].GetAttribute("data-tip"));
    }

    [Fact]
    public async Task PublicLayout_RendersSkipLinkBeforeMainPublicContainer()
    {
        using HttpClient client = CreateAnonymousClient(factory);

        HttpResponseMessage response = await client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        IElement? skipLink = doc.QuerySelector("body a.skip-link");
        Assert.NotNull(skipLink);
        Assert.Equal("#main-content", skipLink!.GetAttribute("href"));
        Assert.Equal("Skip to main content", skipLink.TextContent.Trim());

        IElement? firstFocusable = doc.QuerySelector("body a[href], body button, body input, body select, body textarea");
        Assert.Same(skipLink, firstFocusable);

        IElement? main = doc.QuerySelector("main.public-container#main-content");
        Assert.NotNull(main);
        Assert.Equal("-1", main!.GetAttribute("tabindex"));
    }

    [Fact]
    public async Task ReExecutedPostRequest_ToErrorPage_PopulatesStatusCodeAndRequestId()
    {
        using HttpClient client = CreateSysAdminClient(factory);

        using var content = new FormUrlEncodedContent([]);
        HttpResponseMessage response = await client.PostAsync("/nonexistent-post-target-for-error-test", content);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        IDocument doc = await ParseAsync(response);

        string bodyText = doc.Body?.TextContent ?? string.Empty;
        Assert.Contains("Status Code:", bodyText);
        Assert.Contains("404", bodyText);
        Assert.Contains("Request ID:", bodyText);

        var codeElements = doc.QuerySelectorAll("main code").Select(c => c.TextContent.Trim()).ToList();
        Assert.Contains("404", codeElements);
        Assert.True(codeElements.Count >= 2, "Expected both Status Code and Request ID <code> elements.");
        Assert.All(codeElements, value => Assert.False(string.IsNullOrWhiteSpace(value)));
    }
}

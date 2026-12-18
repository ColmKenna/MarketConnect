using System.Security.Claims;
using System.Text.Encodings.Web;
using AngleSharp.Html.Parser;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketConnect.App.Tests;

public sealed class MemberAccessibilityIntegrationTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    [Fact]
    public async Task DiscoverAndActivityPagesExposeSkipLinkLandmarksAriaCurrentAndPaginationNav()
    {
        await using var db = database.Open();
        var issuer = $"https://{Guid.NewGuid():N}.test";
        var locality = Localities.Find("Maynooth")!;
        var owner = new SharingProfile
        {
            Issuer = issuer,
            Subject = "a11y-member",
            ProfileName = "A11y Member",
            LocalityId = locality.Id,
            IsVerified = true
        };
        db.Add(owner);

        // Seed 21 listings so Discover renders pagination links (batch size is 20).
        for (int i = 0; i < 21; i++)
        {
            db.Add(new Listing
            {
                Owner = owner,
                Title = $"Garden item {i}",
                Description = "Available for local sharing",
                PickupId = locality.Id,
                Kind = OfferKind.Item
            });
        }

        // Seed 21 activity entries so Activity renders the "Older activity" pagination link (page size is 20).
        for (int i = 0; i < 21; i++)
        {
            db.Add(new ActivityEntry
            {
                OwnerId = owner.Id,
                Target = ActivityTarget.ReportOutcome,
                TargetId = Guid.NewGuid(),
                Summary = $"Activity entry {i}",
                At = DateTimeOffset.UtcNow.AddMinutes(-i)
            });
        }

        await db.SaveChangesAsync();

        using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Identity:Authority", issuer);
            builder.UseSetting("Identity:ClientSecret", "a11y-test");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new TestIdentity(issuer));
                services.AddAuthentication(options => options.DefaultAuthenticateScheme = "A11yTest")
                    .AddScheme<AuthenticationSchemeOptions, TestAuthentication>("A11yTest", _ => { });
            });
        });

        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-A11y-Test-Subject", owner.Subject);

        var parser = new HtmlParser();

        // 1. Discover page with pagination
        string discoverHtml = await client.GetStringAsync("/Discover?AreaName=Maynooth");
        var discoverDoc = await parser.ParseDocumentAsync(discoverHtml);

        var skipLink = discoverDoc.QuerySelector("body a.skip-link");
        Assert.NotNull(skipLink);
        Assert.Equal("#main-content", skipLink!.GetAttribute("href"));
        Assert.Equal("Skip to main content", skipLink.TextContent.Trim());

        var firstFocusable = discoverDoc.QuerySelector("body a[href], body button, body input, body select, body textarea");
        Assert.Same(skipLink, firstFocusable);

        var main = discoverDoc.QuerySelector("main#main-content");
        Assert.NotNull(main);
        Assert.Equal("-1", main!.GetAttribute("tabindex"));

        var primaryNav = discoverDoc.QuerySelector("header nav[aria-label='Primary']");
        Assert.NotNull(primaryNav);
        var discoverNavLink = primaryNav!.QuerySelector("a[href='/Discover']");
        Assert.NotNull(discoverNavLink);
        Assert.Equal("page", discoverNavLink!.GetAttribute("aria-current"));
        Assert.Null(primaryNav.QuerySelector("a[href='/Activity']")!.GetAttribute("aria-current"));

        var discoverPagination = discoverDoc.QuerySelector("nav[aria-label='Pagination']");
        Assert.NotNull(discoverPagination);
        Assert.Contains("Next results", discoverPagination!.TextContent);

        // 2. Activity page with pagination and Activity.cshtml header selector compatibility
        string activityHtml = await client.GetStringAsync("/Activity");
        var activityDoc = await parser.ParseDocumentAsync(activityHtml);

        var activityHeaderLink = activityDoc.QuerySelector("header a[href='/Activity']");
        Assert.NotNull(activityHeaderLink);
        Assert.Equal("page", activityHeaderLink!.GetAttribute("aria-current"));
        Assert.NotNull(activityHeaderLink.Closest("nav[aria-label='Primary']"));
        Assert.Null(activityDoc.QuerySelector("header nav[aria-label='Primary'] a[href='/Discover']")!.GetAttribute("aria-current"));

        var activityPagination = activityDoc.QuerySelector("nav[aria-label='Pagination']");
        Assert.NotNull(activityPagination);
        Assert.Contains("Older activity", activityPagination!.TextContent);
    }

    private sealed record TestIdentity(string Issuer);

    private sealed class TestAuthentication(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        TestIdentity identity) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("iss", identity.Issuer),
                new Claim("sub", Request.Headers["X-A11y-Test-Subject"].ToString()),
                new Claim("member", "true"),
                new Claim("email_verified", "true")
            ], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}

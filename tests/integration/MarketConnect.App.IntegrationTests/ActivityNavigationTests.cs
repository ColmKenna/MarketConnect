using System.Security.Claims;
using System.Text.Encodings.Web;
using MarketConnect.App.Pages;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0060")]
public sealed class ActivityNavigationTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    [Fact, Trait("AC", "AC-11")]
    public async Task HistoricalListingAlertsFollowCurrentStateAndPrivateAlertsAreOwnerScoped()
    {
        await using var db = database.Open();
        var issuer = $"https://{Guid.NewGuid():N}.test";
        var owner = new SharingProfile { Issuer = issuer, Subject = "owner", ProfileName = "Owner" };
        var other = new SharingProfile { Issuer = issuer, Subject = "other", ProfileName = "Other" };
        var offer = new Listing { Owner = owner };
        db.AddRange(offer, other);
        await db.SaveChangesAsync();

        ActivityEntry Alert(ActivityTarget target, Guid? targetId = null, string? summary = null) =>
            new() { OwnerId = owner.Id, Target = target, TargetId = targetId, Summary = summary, At = DateTimeOffset.UtcNow };
        var listing = Alert(ActivityTarget.Listing, offer.Id, "Listing approved");
        var missing = Alert(ActivityTarget.ListingRemoval, Guid.NewGuid(), "Listing removed");
        var report = Alert(ActivityTarget.ReportOutcome, Guid.NewGuid(), "Your report was upheld and action was taken.");
        var warning = Alert(ActivityTarget.Warning, Guid.NewGuid(), "Formal warning: Please follow the guidelines.");
        var reinstated = Alert(ActivityTarget.Reinstatement, owner.Id);
        var verification = Alert(ActivityTarget.Verification);
        verification.CaseId = Guid.NewGuid();
        var moved = Alert(ActivityTarget.Verification);
        moved.Event = Notice.Moved;
        var overdue = Alert(ActivityTarget.Verification);
        overdue.Event = Notice.Overdue;
        db.AddRange(listing, missing, report, warning, reinstated, verification, moved, overdue);
        await db.SaveChangesAsync();

        ActivityDetailModel As(SharingProfile member) => new(new SharingProfiles(db),
            new VerificationWorkflow(db, TimeProvider.System), new Discovery(db, TimeProvider.System), db)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim("iss", issuer), new Claim("sub", member.Subject),
                        new Claim("member", "true"), new Claim("email_verified", "true")
                    ], "test"))
                }
            }
        };
        var model = As(owner);
        async Task<RedirectToPageResult> Navigate(ActivityEntry alert) =>
            Assert.IsType<RedirectToPageResult>(await model.OnGetAsync(alert.Id, default));
        Assert.Equal("/Listings/Details", (await Navigate(listing)).PageName);
        offer.Paused = true;
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Mine", (await Navigate(listing)).PageName);
        offer.ModerationStatus = ListingModerationStatus.SoftRemoved;
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Edit", (await Navigate(listing)).PageName);
        db.Add(new ModerationCase
        {
            SubjectId = offer.Id, SubjectKind = ReportSubjectKind.Listing, SubjectOwnerId = owner.Id,
            State = ModerationCaseState.PendingResubmissionReview
        });
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Removed", (await Navigate(listing)).PageName);
        offer.ModerationStatus = ListingModerationStatus.ModerationRemoved;
        await db.SaveChangesAsync();
        Assert.Equal("/Listings/Removed", (await Navigate(listing)).PageName);
        Assert.IsType<PageResult>(await model.OnGetAsync(missing.Id, default));
        Assert.Equal("Listing unavailable", model.Heading);
        Assert.IsType<PageResult>(await model.OnGetAsync(report.Id, default));
        Assert.Equal("Report outcome", model.Heading);
        Assert.Equal(report.Summary, model.Summary);
        Assert.IsType<PageResult>(await model.OnGetAsync(warning.Id, default));
        Assert.Equal("Formal warning", model.Heading);
        Assert.IsType<NotFoundResult>(await As(other).OnGetAsync(warning.Id, default));
        Assert.Equal("/Listings/Mine", (await Navigate(reinstated)).PageName);
        Assert.Equal($"case-{verification.CaseId}", (await Navigate(verification)).Fragment);
        Assert.Equal("Address", (await Navigate(moved)).Fragment);
        var anonymous = As(owner);
        anonymous.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<ForbidResult>(await anonymous.OnGetAsync(report.Id, default));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == owner.Id && a.Seen));

        using var host = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Identity:Authority", issuer);
            builder.UseSetting("Identity:ClientSecret", "activity-test");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(new ActivityIdentity(issuer));
                services.AddAuthentication(options => options.DefaultAuthenticateScheme = "ActivityTest")
                    .AddScheme<AuthenticationSchemeOptions, ActivityAuthentication>("ActivityTest", _ => { });
            });
        });
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
            { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Activity-Test-Subject", owner.Subject);
        var feed = await client.GetStringAsync("/Activity");
        Assert.Contains($"/ActivityDetail/{report.Id}", feed);
        Assert.Contains($"/Verification#case-{verification.CaseId}", feed);
        Assert.Contains("Re-verification required", feed);
        Assert.Contains("Waiting more than 48 hours", feed);
        var outcome = await client.GetStringAsync($"/ActivityDetail/{report.Id}");
        Assert.Contains("<h1>Report outcome</h1>", outcome);
        Assert.Contains("Your report was upheld and action was taken.", outcome);
        client.DefaultRequestHeaders.Remove("X-Activity-Test-Subject");
        client.DefaultRequestHeaders.Add("X-Activity-Test-Subject", other.Subject);
        Assert.Contains("No activity yet", await client.GetStringAsync("/Activity"));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await client.GetAsync($"/ActivityDetail/{report.Id}")).StatusCode);
    }

    private sealed record ActivityIdentity(string Issuer);

    private sealed class ActivityAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, ActivityIdentity identity) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("iss", identity.Issuer), new Claim("sub", Request.Headers["X-Activity-Test-Subject"].ToString()),
                new Claim("member", "true"), new Claim("email_verified", "true")
            ], Scheme.Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}

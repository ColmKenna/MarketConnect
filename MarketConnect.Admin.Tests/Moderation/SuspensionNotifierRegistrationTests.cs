using System.Net;
using System.Security.Claims;
using AngleSharp.Html.Parser;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MarketConnect.Admin.Tests.Moderation;

// The staff host fills in M5's counterparty hook, so a suspension closes the Member's open requests at once.
[Trait("Story", "US-0061")]
public sealed class SuspensionNotifierRegistrationTests(AdminWebFactory factory, ModeratorDatabaseFixture database)
    : IClassFixture<AdminWebFactory>, IClassFixture<ModeratorDatabaseFixture>
{
    private const string Issuer = "https://identity.test";

    private WebApplicationFactory<Program> CreateHost(MarketConnectDbContext db) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:MarketConnectDb", db.Database.GetConnectionString());
            builder.UseSetting("Registration:Authority", Issuer);
            builder.ConfigureTestServices(services => services.PostConfigure<IdentityOptions>(o =>
                o.ClaimsIdentity.UserIdClaimType = ClaimTypes.NameIdentifier));
        });

    [Fact, Trait("AC", "AC-13")]
    public async Task AdminResolvesRequestNotifier()
    {
        await using var db = database.Open();
        using var host = CreateHost(db);
        await using var scope = host.Services.CreateAsyncScope();

        Assert.IsType<RequestSuspensionNotifier>(scope.ServiceProvider.GetRequiredService<ICounterpartySuspensionNotifier>());
    }

    [Fact, Trait("AC", "AC-13")]
    public async Task StaffSuspensionClosesTheMembersOpenRequestsAtOnce()
    {
        await using var db = database.Open();
        var dara = new SharingProfile { Issuer = Issuer, Subject = $"dara-{Guid.NewGuid():N}", ProfileName = "Dara" };
        var niamh = new SharingProfile { Issuer = Issuer, Subject = $"niamh-{Guid.NewGuid():N}", ProfileName = "Niamh" };
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = 1 };
        var now = DateTimeOffset.UtcNow;
        var request = new ListingRequest
        {
            ListingId = ladder.Id, SeekerId = niamh.Id, SharerId = dara.Id, Purpose = "Clearing gutters on a bungalow",
            From = DateOnly.FromDateTime(now.UtcDateTime).AddDays(1), WindowDays = 7, CreatedAt = now,
            ExpiresAt = now.AddDays(7), State = RequestState.Open
        };
        db.AddRange(dara, niamh, ladder, request);
        await db.SaveChangesAsync();
        using var host = CreateHost(db);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var path = $"/Admin/Suspensions/Member/{niamh.Id}";
        var page = await new HtmlParser().ParseDocumentAsync(await client.GetStringAsync(path));

        var saved = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = page.QuerySelector("main input[name=__RequestVerificationToken]")!.GetAttribute("value")!,
            ["decision"] = "suspend",
            ["Reason"] = "Harassment"
        }));

        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var closed = await db.ListingRequests.AsNoTracking().SingleAsync(r => r.Id == request.Id);
        Assert.Equal(RequestState.Closed, closed.State);
        Assert.Equal(RequestCloseCause.SeekerSuspended, closed.CloseCause);
        var alert = await db.Set<ActivityEntry>().AsNoTracking().SingleAsync(a => a.OwnerId == dara.Id);
        Assert.Equal("A request for “Ladder” is no longer active", alert.Summary);
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == niamh.Id));
    }
}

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

// The staff host fills in M5's counterparty hook, so a suspension closes the Member's open requests (M6) and active
// exchanges (M7) at once.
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

    [Fact, Trait("AC", "AC-13"), Trait("Story", "US-0062"), Trait("AC", "AC-12")]
    public async Task AdminResolvesCompositeThatClosesRequestsAndExchanges()
    {
        await using var db = database.Open();
        using var host = CreateHost(db);
        await using var scope = host.Services.CreateAsyncScope();

        Assert.IsType<CompositeSuspensionNotifier>(scope.ServiceProvider.GetRequiredService<ICounterpartySuspensionNotifier>());
    }

    [Fact, Trait("AC", "AC-13"), Trait("Story", "US-0062"), Trait("AC", "AC-12")]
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
        // Niamh is also negotiating to borrow Dara's drill.
        var drill = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = OfferKind.Item,
            Title = "Drill", Description = "Cordless drill", PickupId = 1 };
        var accepted = new ListingRequest
        {
            ListingId = drill.Id, SeekerId = niamh.Id, SharerId = dara.Id, Purpose = "Putting up shelves at home",
            From = request.From, WindowDays = 7, CreatedAt = now, ExpiresAt = now.AddDays(7), State = RequestState.Accepted
        };
        var exchange = new Exchange
        {
            RequestId = accepted.Id, ListingId = drill.Id, SeekerId = niamh.Id, SharerId = dara.Id,
            State = ExchangeState.Negotiating, OpenedAt = now
        };
        db.AddRange(dara, niamh, ladder, request, drill, accepted);
        await db.SaveChangesAsync();
        db.Add(exchange);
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
        var alerts = await db.Set<ActivityEntry>().AsNoTracking().Where(a => a.OwnerId == dara.Id)
            .OrderBy(a => a.Id).Select(a => a.Summary).ToListAsync();
        Assert.Equal(["A request for “Ladder” is no longer active", "Your exchange for “Drill” is no longer active"], alerts);
        var closedExchange = await db.Exchanges.AsNoTracking().SingleAsync(e => e.Id == exchange.Id);
        Assert.Equal((ExchangeState.Closed, (ExchangeCloseCause?)ExchangeCloseCause.SeekerSuspended),
            (closedExchange.State, closedExchange.CloseCause));
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == niamh.Id));
    }
}

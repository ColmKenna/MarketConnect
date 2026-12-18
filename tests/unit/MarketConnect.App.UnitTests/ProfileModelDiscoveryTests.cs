using System.Data.Common;
using System.Security.Claims;
using MarketConnect.App.Pages;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.UnitTests;

public sealed class ProfileModelDiscoveryTests
{
    [Fact]
    public async Task OnGetAsyncLoadsLocationOffersHoldsAndTodayForAnotherMember()
    {
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var db = new MarketConnectDbContext(options);

        var viewerLocality = Localities.All.First();
        var targetLocality = Localities.All.Skip(1).First();
        var viewer = new SharingProfile
        {
            Issuer = "https://issuer.test",
            Subject = "viewer",
            ProfileName = "Viewer",
            ResidentialLocalityId = viewerLocality.Id
        };
        var target = new SharingProfile
        {
            Issuer = "https://issuer.test",
            Subject = "target",
            ProfileName = "Target",
            ResidentialLocalityId = targetLocality.Id
        };
        db.Profiles.AddRange(viewer, target);

        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        var dueOn = new DateOnly(2026, 6, 20);
        var listing = new Listing
        {
            OwnerId = target.Id,
            Owner = target,
            Kind = OfferKind.Item,
            Title = "Garden spade",
            Description = "Sturdy spade",
            PickupId = targetLocality.Id
        };
        db.Listings.Add(listing);
        db.Exchanges.Add(new Exchange
        {
            RequestId = Guid.NewGuid(),
            ListingId = listing.Id,
            SharerId = target.Id,
            SeekerId = viewer.Id,
            State = ExchangeState.OnLoan,
            DueOn = dueOn
        });
        await db.SaveChangesAsync();

        var profiles = new SharingProfiles(db);
        var privacy = new ProfilePrivacy(profiles, db,
            new ProfileDenialWriter(options, clock, NullLogger<ProfileDenialWriter>.Instance),
            NullLogger<ProfilePrivacy>.Instance);
        var discovery = new Discovery(db, clock);
        var page = new ProfileModel(profiles, privacy, NullLogger<ProfileModel>.Instance, discovery: discovery)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext { User = Member("viewer", "Viewer") }
            }
        };

        var result = await page.OnGetAsync(target.Id, CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal(target.Id, page.ProfileId);
        Assert.False(page.IsOwner);
        Assert.Equal(targetLocality, page.ProfileLocation);
        Assert.Equal(new DateOnly(2026, 6, 15), page.Today);
        Assert.False(page.ListingsUnavailable);
        var offer = Assert.Single(page.Offers);
        Assert.Equal(listing.Id, offer.Id);
        Assert.Equal(dueOn, page.Holds[listing.Id]);
    }

    [Fact]
    public async Task OnGetAsyncHandlesDiscoveryStorageFailureWithoutCrashing()
    {
        var profileOptions = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var profileDb = new MarketConnectDbContext(profileOptions);

        var owner = new SharingProfile
        {
            Issuer = "https://issuer.test",
            Subject = "owner",
            ProfileName = "Owner"
        };
        profileDb.Profiles.Add(owner);
        await profileDb.SaveChangesAsync();

        var failingOptions = new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer("Server=localhost;Database=Dummy;")
            .AddInterceptors(new FailingConnectionInterceptor(new TimeoutException("Simulated discovery timeout")))
            .Options;
        await using var failingDb = new MarketConnectDbContext(failingOptions);

        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        var profiles = new SharingProfiles(profileDb);
        var privacy = new ProfilePrivacy(profiles, profileDb,
            new ProfileDenialWriter(profileOptions, clock, NullLogger<ProfileDenialWriter>.Instance),
            NullLogger<ProfilePrivacy>.Instance);
        var discovery = new Discovery(failingDb, clock);
        var page = new ProfileModel(profiles, privacy, NullLogger<ProfileModel>.Instance, discovery: discovery)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext { User = Member("owner", "Owner") }
            }
        };

        var result = await page.OnGetAsync(owner.Id, CancellationToken.None);

        Assert.IsType<PageResult>(result);
        Assert.Equal(owner.Id, page.ProfileId);
        Assert.True(page.IsOwner);
        Assert.True(page.ListingsUnavailable);
        Assert.Empty(page.Offers);
        Assert.Empty(page.Holds);
    }

    private static ClaimsPrincipal Member(string subject, string name) =>
        new(new ClaimsIdentity(
        [
            new Claim("iss", "https://issuer.test"),
            new Claim("sub", subject),
            new Claim("member", "true"),
            new Claim("email_verified", "true"),
            new Claim("profile_name", name)
        ], "test"));

    private sealed class FailingConnectionInterceptor(Exception exception) : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw exception;
    }
}

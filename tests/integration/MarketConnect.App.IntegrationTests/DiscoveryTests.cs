using System.Data.Common;
using System.Data.SqlTypes;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MarketConnect.App.Pages;
using MarketConnect.App.Pages.Listings;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using SkiaSharp;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0058")]
public sealed class DiscoveryTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private static readonly Locality Home = Localities.Find("Maynooth")!;
    private static readonly Locality Pickup = Localities.Find("Celbridge")!;
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 6, 30, 22, 59, 0, TimeSpan.Zero));
    private readonly EphemeralDataProtectionProvider keys = new();

    private static ClaimsPrincipal Member(string subject) => new(new ClaimsIdentity(new Claim[]
    {
        new("iss", "https://issuer.test"), new("sub", subject), new("member", "true"),
        new("email_verified", "true"), new("profile_name", "Neighbour")
    }, "test"));

    private static T As<T>(T page, string subject) where T : PageModel
    {
        var http = new DefaultHttpContext { User = Member(subject) };
        page.PageContext = new PageContext { HttpContext = http };
        page.TempData = new TempDataDictionary(http, new EmptyTempData());
        return page;
    }

    private sealed class EmptyTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private EditModel Editor(MarketConnectDbContext db, string subject) =>
        As(new EditModel(db, new SharingProfiles(db), new Discovery(db, clock),
            new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), keys, clock,
            new ReviewWorkflow(db, clock, NullLogger<ReviewWorkflow>.Instance)), subject);

    private static Listing Apples(SharingProfile owner) => new()
    {
        Id = Guid.NewGuid(), Owner = owner, Kind = OfferKind.Produce, PickupId = Pickup.Id,
        Title = "Apples", Description = "Garden fruit", Quantity = 2, Unit = "kg", SpoilBy = new DateOnly(2026,6,30)
    };

    [Fact, Trait("AC", "AC-1"), Trait("AC", "AC-2"), Trait("AC", "AC-13")]
    public async Task TemporarySearchDoesNotReplaceSavedLocationOrDismissal()
    {
        await using var db = database.Open();
        var profile = (await new SharingProfiles(db).EnsureAsync(Member("location"), default))!;
        profile.LocalityId = Home.Id;
        profile.LocationPromptDismissed = true;
        await db.SaveChangesAsync();
        await using var other = database.Open();
        var search = As(new DiscoverModel(new Discovery(other, clock), new SharingProfiles(other)), "location");
        search.Request.QueryString = new QueryString("?AreaName=Celbridge");
        search.AreaName = "Celbridge";
        await search.OnGetAsync(default);
        Assert.Null(search.Error);
        Assert.True(search.Viewer!.LocationPromptDismissed);
        Assert.Equal(Home.Id, search.Viewer.LocalityId);
        Assert.Equal("In your area", Pickup.From(Pickup));
        Assert.Contains("km away", Pickup.From(Home));
        Assert.Null(Localities.Find("Newtown"));
        Assert.Null(Localities.Find("not a real locality"));
    }

    [Theory, Trait("AC", "AC-4")]
    [InlineData("kg", 1.25, true)]
    [InlineData("litres", 0.5, true)]
    [InlineData("individual items", 1.5, false)]
    [InlineData("bunches", 2, true)]
    [InlineData("kg", 0, false)]
    [InlineData("kg", -1, false)]
    [InlineData("kg", 1.0001, false)]
    [InlineData("other", 1, false)]
    public void ProduceRequiresValidQuantityAndDate(string unit, double quantity, bool valid)
    {
        var today = new DateOnly(2026, 6, 30);
        var input = new OfferEditor { Unit = unit, Quantity = (decimal)quantity, Pickup = Home.Name, SpoilBy = today };
        Assert.Equal(valid, !input.Errors(OfferKind.Produce, today).Any());
        Assert.NotEmpty(input.Errors(OfferKind.Produce, today.AddDays(1)));
        input.SpoilBy = null;
        Assert.NotEmpty(input.Errors(OfferKind.Produce, today));
    }

    [Fact, Trait("AC", "AC-5")]
    public void ContactTextInvalidPhotosAndMetadataAreExcluded()
    {
        var input = new OfferEditor { Pickup = Home.Name };
        Assert.NotEmpty(input.Errors(OfferKind.Item, default));
        input.PhotoIds = [Guid.NewGuid()];
        input.Title = "Call +353 87 123 4567";
        Assert.NotEmpty(input.Errors(OfferKind.Item, default));
        input.Title = "Drill";
        input.Description = "Contact aoife@example.org";
        Assert.NotEmpty(input.Errors(OfferKind.Item, default));
        Assert.Null(PhotoProcessor.Clean(new MemoryStream([1, 2, 3])));
        using var bitmap = new SKBitmap(12, 12);
        using var image = SKImage.FromBitmap(bitmap);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        byte[] source = jpeg.ToArray();
        byte[] tagged = [..source[..2], 255, 225, 0, 11, .."Exif\0\0GPS"u8, ..source[2..]];
        var clean = PhotoProcessor.Clean(new MemoryStream(tagged));
        Assert.NotNull(clean);
        Assert.Equal(-1, clean.AsSpan().IndexOf("GPS"u8));
        using var decoded = SKBitmap.Decode(clean);
        Assert.Equal(12, decoded.Width);
    }

    [Theory, Trait("AC", "AC-9"), Trait("AC", "AC-8"), Trait("AC", "AC-14")]
    [InlineData(6,22)]
    [InlineData(12,23)]
    public async Task IrishMidnightEndsBothAvailableAndPausedOffers(int month, int hour)
    {
        clock.SetUtcNow(new DateTimeOffset(2026, month, 30, hour, 59, 59, TimeSpan.Zero));
        await using var db = database.Open();
        var discovery = new Discovery(db, clock);
        var owner = (await new SharingProfiles(db).EnsureAsync(Member($"expiry{month}"), default))!;
        var first = Apples(owner);
        var second = Apples(owner);
        first.SpoilBy = second.SpoilBy = discovery.Today;
        second.Paused = true;
        db.AddRange(first, second);
        await db.SaveChangesAsync();
        Assert.Equal(2, await discovery.Current.CountAsync(x => x.OwnerId == owner.Id));
        Assert.Single(await discovery.Nearby(Home, 10, null, null).Where(x => x.OwnerId == owner.Id).ToListAsync());
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(await discovery.Current.Where(x => x.OwnerId == owner.Id).ToListAsync());
        Assert.Equal("Expired", second.Status(discovery.Today));
        Assert.Equal(2, await db.Listings.CountAsync(x => x.OwnerId == owner.Id));
    }

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-10"), Trait("AC", "AC-11"), Trait("AC", "AC-12")]
    public async Task FilterBeforePagingAndKeepPickupIndependent()
    {
        await using var db = database.Open();
        var owner = (await new SharingProfiles(db).EnsureAsync(Member("search"), default))!;
        var a = Apples(owner);
        var b = Apples(owner);
        var c = Apples(owner);
        a.PickupId = Home.Id;
        a.Title = "Orchard basket";
        b.Description = "Orchard fruit";
        c.PickupId = Localities.Find("Dublin, Dublin City")!.Id;
        c.Description = b.Description;
        db.AddRange(a, b, c);
        await db.SaveChangesAsync();
        owner.LocalityId = c.PickupId;
        await db.SaveChangesAsync();
        var discovery = new Discovery(db, clock);
        var rows = await discovery.SearchAsync(Home, 10, OfferKind.Produce, "orchard", 0, default);
        Assert.Equal([a.Id, b.Id], rows.Select(x => x.Id).ToArray());
        Assert.All(rows, x => Assert.Empty(x.Owner.Subject));
        Assert.Equal(3, await discovery.Nearby(Home, 25, null, "orchard").CountAsync());
        Assert.Equal(b.Id, (await discovery.Nearby(Pickup, 25, null, "orchard").FirstAsync()).Id);
        Assert.Empty(await discovery.Nearby(Home, 100, OfferKind.Item, "orchard").ToListAsync());
    }

    [Fact, Trait("AC", "AC-6"), Trait("AC", "AC-7"), Trait("AC", "AC-15")]
    public async Task ReviewCannotTransferOrPublishDifferentContentAndRetryIsSafe()
    {
        await using var db = database.Open();
        var page = Editor(db, "publish");
        await page.OnGetAsync(null, OfferKind.Produce, default);
        page.Input = new OfferEditor
        {
            Title = "Pears", Description = "Ripe", Pickup = Pickup.Name, Quantity = 3,
            Unit = "kg", SpoilBy = page.Today
        };
        await page.OnPostAsync(null, "save", [], [], default);
        Assert.NotNull(page.Preview);
        var other = Editor(db, "stranger");
        other.PublicationId = page.PublicationId;
        other.Input = page.Input;
        other.Kind = page.Kind;
        other.Confirmation = page.Confirmation;
        await other.OnPostAsync(null, "confirm", [], [], default);
        Assert.NotNull(other.Preview);
        page.Input.Title = "Conference pears";
        await page.OnPostAsync(null, "confirm", [], [], default);
        Assert.False(await db.Listings.AnyAsync(x => x.Id == page.PublicationId));
        var retry = Editor(db, "publish");
        retry.Input = page.Input;
        retry.PublicationId = page.PublicationId;
        retry.Kind = page.Kind;
        retry.Confirmation = page.Confirmation;
        Assert.IsType<RedirectToPageResult>(await retry.OnPostAsync(null, "confirm", [], [], default));
        await retry.OnPostAsync(null, "confirm", [], [], default);
        var published = await db.Listings.SingleAsync(x => x.Id == page.PublicationId);
        Assert.Equal("Conference pears", published.Title);
        var denial = Assert.IsType<StatusCodeResult>(await other.OnPostAsync(published.Id, "save", [], [], default));
        Assert.Equal(403, denial.StatusCode);
        Assert.True(await db.ProfileWriteDenials.AnyAsync(d => d.TargetProfileId == published.OwnerId));
    }

    private sealed class FailOnce : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Listing>().Any()) throw new DbUpdateException("Injected failure");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-7"), Trait("AC", "AC-8"), Trait("AC", "AC-9")]
    public async Task FailedDirectEditKeepsInputAndExpiredOfferCannotBeRestored()
    {
        await using var db = database.Open();
        var owner = (await new SharingProfiles(db).EnsureAsync(Member("edit"), default))!;
        var listing = Apples(owner);
        listing.Paused = true;
        db.Add(listing);
        await db.SaveChangesAsync();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailOnce()).Options;
        await using var failed = new MarketConnectDbContext(options);
        var page = Editor(failed, "edit");
        await page.OnGetAsync(listing.Id, listing.Kind, default);
        page.Input.Quantity = 1;
        await page.OnPostAsync(listing.Id, "save", [], [], default);
        Assert.Equal(503, page.Response.StatusCode);
        Assert.Equal(1, page.Input.Quantity);
        await db.Entry(listing).ReloadAsync();
        Assert.Equal(2, listing.Quantity);
        var retry = Editor(db, "edit");
        await retry.OnGetAsync(listing.Id, listing.Kind, default);
        retry.Input = page.Input;
        await retry.OnPostAsync(listing.Id, "save", [], [], default);
        await db.Entry(listing).ReloadAsync();
        Assert.Equal(1, listing.Quantity);
        Assert.True(listing.Paused);
        var stale = Editor(db, "edit");
        await stale.OnGetAsync(listing.Id, listing.Kind, default);
        clock.Advance(TimeSpan.FromMinutes(1));
        stale.Input.SpoilBy = stale.Today.AddDays(1);
        await stale.OnPostAsync(listing.Id, "save", [], [], default);
        await db.Entry(listing).ReloadAsync();
        Assert.True(listing.Expired(stale.Today));
    }

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-5")]
    public async Task ProfileErasureCascadesToPublishedAndDraftPhotos()
    {
        await using var db = database.Open();
        var owner = (await new SharingProfiles(db).EnsureAsync(Member("erase"), default))!;
        var listing = Apples(owner);
        db.Add(listing);
        db.ListingPhotos.AddRange(new ListingPhoto { OwnerId = owner.Id, Jpeg = [1], Listing = listing },
            new ListingPhoto { OwnerId = owner.Id, Jpeg = [2], Expires = clock.GetUtcNow() });
        await db.SaveChangesAsync();
        await db.Profiles.Where(p => p.Id == owner.Id).ExecuteDeleteAsync();
        Assert.False(await db.Listings.AnyAsync(x => x.OwnerId == owner.Id));
        Assert.False(await db.ListingPhotos.AnyAsync(x => x.OwnerId == owner.Id));
    }

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-9"), Trait("AC", "AC-13"), Trait("AC", "AC-15")]
    public async Task ProfileShowsPausedUntilExpiryAndOnlyOwnerCanToggle()
    {
        await using var db = database.Open();
        var owner = (await new SharingProfiles(db).EnsureAsync(Member("toggle"), default))!;
        owner.LocalityId = Home.Id;
        var listing = Apples(owner);
        db.Add(listing);
        await db.SaveChangesAsync();
        var discovery = new Discovery(db, clock);
        var page = new MineModel(new SharingProfiles(db), discovery, db,
            new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), new ListingWorkflow(db, clock));
        var version = listing.Version;
        var denied = await As(page, "other").OnPostAsync(listing.Id, version, default);
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(denied).StatusCode);
        Assert.False(listing.Paused);
        As(page, "toggle");
        await page.OnPostAsync(listing.Id, version, default);
        await page.OnPostAsync(listing.Id, version, default);
        Assert.True(Assert.Single(await discovery.ProfileOffersAsync(owner.Id, default)).Paused);
        Assert.Null(await discovery.ProfileLocationAsync(owner.Id, default));
        owner.ResidentialLocalityId = Pickup.Id;
        await db.SaveChangesAsync();
        Assert.Equal(Pickup, await discovery.ProfileLocationAsync(owner.Id, default));
        Assert.DoesNotContain(await discovery.SearchAsync(Home, 10, null, null, 0, default), x => x.Id == listing.Id);
        clock.Advance(TimeSpan.FromMinutes(1));
        await page.OnPostAsync(listing.Id, listing.Version, default);
        Assert.True(listing.Paused);
        Assert.Empty(await discovery.ProfileOffersAsync(owner.Id, default));
        await page.OnGetAsync(null, default);
        Assert.Equal("Expired", Assert.Single(page.Offers).Status(page.Today));
    }

    [Fact, Trait("AC", "AC-11"), Trait("AC", "AC-14")]
    public async Task PhotosAndDetailsRecheckVisibilityOnEveryVisit()
    {
        await using var db = database.Open();
        var profiles = new SharingProfiles(db);
        var owner = (await profiles.EnsureAsync(Member("photos"), default))!;
        var listing = Apples(owner);
        var photo = new ListingPhoto { OwnerId = owner.Id, Jpeg = [1], Listing = listing };
        db.Add(photo);
        await db.SaveChangesAsync();
        var discovery = new Discovery(db, clock);
        var image = As(new PhotoModel(db, discovery, profiles, clock), "other");
        var detail = As(new DetailsModel(discovery, profiles, new ExchangeWorkflow(db, clock)), "other");
        await detail.OnGetAsync(listing.Id, Home.Id, null, default);
        Assert.Equal(listing.Id, detail.Result!.Offer.Id);
        image.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<FileContentResult>(await image.OnGetAsync(photo.Id, default));
        listing.Paused = true;
        await db.SaveChangesAsync();
        Assert.IsType<NotFoundResult>(await image.OnGetAsync(photo.Id, default));
        var stale = As(new DetailsModel(discovery, profiles, new ExchangeWorkflow(db, clock)), "other");
        await stale.OnGetAsync(listing.Id, Home.Id, null, default);
        Assert.Equal(404, stale.Response.StatusCode);
        image.HttpContext.User = Member("other");
        Assert.IsType<FileContentResult>(await image.OnGetAsync(photo.Id, default));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.IsType<NotFoundResult>(await image.OnGetAsync(photo.Id, default));
    }

    [Fact, Trait("AC", "AC-12"), Trait("AC", "AC-14")]
    public async Task QuietInvalidAndFailedSearchHaveDifferentOutcomes()
    {
        await using var db = database.Open();
        var search = As(new DiscoverModel(new Discovery(db, clock), new SharingProfiles(db)), "quiet");
        search.HttpContext.User = new ClaimsPrincipal();
        search.Request.QueryString = new QueryString("?AreaName=Maynooth");
        search.AreaName = Home.Name;
        search.Keyword = Guid.NewGuid().ToString();
        search.Radius = 100;
        await search.OnGetAsync(default);
        Assert.Empty(search.Results!);
        Assert.Null(search.Error);
        search.AreaName = "unrecognised";
        await search.OnGetAsync(default);
        Assert.Contains("recognised", search.Error);
        await using var failed = database.Open("MissingDiscoverDatabase");
        var unavailable = As(new DiscoverModel(new Discovery(failed, clock), new SharingProfiles(failed)), "quiet");
        unavailable.AreaName = Home.Name;
        unavailable.Keyword = "fruit";
        await unavailable.OnGetAsync(default);
        Assert.Equal(503, unavailable.Response.StatusCode);
        Assert.Null(unavailable.Results);
        Assert.Equal("fruit", unavailable.Keyword);
        Assert.Contains("Try again", unavailable.Error);
    }

    [Fact, Trait("AC", "AC-6"), Trait("AC", "AC-7")]
    public async Task FailedNewPublicationLeavesNoPublicRecordAndCanRetry()
    {
        await using var db = database.Open();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailOnce()).Options;
        await using var failed = new MarketConnectDbContext(options);
        var page = Editor(failed, "new-failure");
        await page.OnGetAsync(null, OfferKind.Produce, default);
        page.Input = new OfferEditor { Title = "Beans", Description = "Green", Pickup = Pickup.Name,
            Unit = "kg", Quantity = 2, SpoilBy = page.Today };
        await page.OnPostAsync(null, "save", [], [], default);
        await page.OnPostAsync(null, "confirm", [], [], default);
        Assert.Equal(503, page.Response.StatusCode);
        Assert.False(await db.Listings.AnyAsync(x => x.Id == page.PublicationId));
        var retry = Editor(db, "new-failure");
        retry.Input = page.Input;
        retry.Kind = page.Kind;
        retry.PublicationId = page.PublicationId;
        retry.Confirmation = page.Confirmation;
        await retry.OnPostAsync(null, "confirm", [], [], default);
        Assert.Equal("Beans", (await db.Listings.SingleAsync(x => x.Id == page.PublicationId)).Title);
    }

    [Fact, Trait("AC", "AC-1"), Trait("AC", "AC-2")]
    public async Task SettingsRejectUnknownTownsAndRememberDismissalAfterRemoval()
    {
        await using var db = database.Open();
        var page = As(new LocationModel(new SharingProfiles(db), db), "settings");
        page.PageContext.RouteData = new Microsoft.AspNetCore.Routing.RouteData();
        page.Url = new Microsoft.AspNetCore.Mvc.Routing.UrlHelper(page.PageContext);
        await page.OnPostAsync(Home.Name, default);
        await page.OnPostAsync("Not a town", default);
        await using var reader = database.Open();
        var profile = await reader.Profiles.SingleAsync(x => x.Subject == "settings");
        Assert.Equal(Home.Id, profile.LocalityId);
        Assert.True(page.TempData.ContainsKey("LocationError"));
        await page.OnPostAsync(null, default);
        Assert.IsType<LocalRedirectResult>(await page.OnPostDismissAsync("/Discover", default));
        Assert.IsType<RedirectToPageResult>(await page.OnPostDismissAsync("https://example.org", default));
        await reader.Entry(profile).ReloadAsync();
        Assert.Null(profile.LocalityId);
        Assert.True(profile.LocationPromptDismissed);
    }

    [Theory]
    [InlineData(0, "Each photograph must be between 1 byte and 6 MB.")]
    [InlineData(PhotoProcessor.MaxBytes, "Could not read the photograph. Try a different JPEG or PNG.")]
    [InlineData(PhotoProcessor.MaxBytes + 1, "Each photograph must be between 1 byte and 6 MB.")]
    public async Task Should_RejectInvalidPhotoBeforeStaging_When_UploadHitsSizeBoundary(int length, string message)
    {
        await using var db = database.Open();
        string subject = Guid.NewGuid().ToString("N");
        var page = Editor(db, subject);
        await page.OnGetAsync(null, OfferKind.Item, default);
        using var stream = new MemoryStream(new byte[length]);
        var file = new FormFile(stream, 0, length, "uploads", "invalid.png");

        Assert.IsType<PageResult>(await page.OnPostAsync(null, "revise", [file], [], default));

        Assert.Equal(message, Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        Assert.Empty(page.Input.PhotoIds);
        var ownerId = await db.Profiles.Where(p => p.Subject == subject).Select(p => p.Id).SingleAsync();
        Assert.False(await db.ListingPhotos.AnyAsync(p => p.OwnerId == ownerId));
    }

    [Fact]
    public async Task Should_RetainDraftOrderUntilExpiry_When_RevisingFivePhotographs()
    {
        await using var db = database.Open();
        var page = Editor(db, Guid.NewGuid().ToString("N"));
        await page.OnGetAsync(null, OfferKind.Item, default);
        using var bitmap = new SKBitmap(32, 32);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = png.AsStream();
        var file = new FormFile(stream, 0, stream.Length, "uploads", "item.png");
        await page.OnPostAsync(null, "revise", [file, file, file, file, file], [], default);
        Assert.True(page.ModelState.IsValid);
        Assert.Equal(5, page.Input.PhotoIds.Distinct().Count());
        var reversed = page.Input.PhotoIds.Reverse().ToArray();
        page.Input.PhotoIds = reversed.ToArray();

        await page.OnPostAsync(null, "revise", [], [], default);
        Assert.Equal(reversed, page.Input.PhotoIds);
        await page.OnPostAsync(null, "revise", [file], [], default);
        Assert.Equal("Use up to five photographs.", Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        Assert.Equal(reversed, page.Input.PhotoIds);

        page.ModelState.Clear();
        clock.Advance(TimeSpan.FromHours(2));
        await page.OnPostAsync(null, "revise", [], [], default);
        Assert.Empty(page.Input.PhotoIds);
        Assert.Equal("A photograph is no longer available. Add it again and review your changes.",
            Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        Assert.False(await db.Listings.AnyAsync(l => l.Id == page.PublicationId));
    }

    [Fact]
    public async Task Should_AdoptStagedPhotosInOrderAndReportEachOutcome_When_PublishingThenEditing()
    {
        await using var db = database.Open();
        string subject = Guid.NewGuid().ToString("N");
        var page = Editor(db, subject);
        await page.OnGetAsync(null, OfferKind.Produce, default);
        page.Input = new OfferEditor
        {
            Title = "Beans", Description = "Green", Pickup = Pickup.Name, Unit = "kg", Quantity = 2, SpoilBy = page.Today
        };
        using var bitmap = new SKBitmap(16, 16);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = png.AsStream();
        var file = new FormFile(stream, 0, stream.Length, "uploads", "beans.png");

        Assert.IsType<PageResult>(await page.OnPostAsync(null, "save", [file, file], [], default));
        Assert.NotNull(page.Preview);
        Guid[] staged = page.Input.PhotoIds;
        Guid ownerId = await db.Profiles.Where(p => p.Subject == subject).Select(p => p.Id).SingleAsync();
        await using (var check = database.Open())
        {
            var drafts = await check.ListingPhotos.Where(p => staged.Contains(p.Id)).ToListAsync();
            Assert.Equal(2, drafts.Count);
            Assert.All(drafts, p =>
            {
                Assert.Equal(ownerId, p.OwnerId);
                Assert.Null(p.ListingId);
                Assert.Equal(clock.GetUtcNow().AddHours(2), p.Expires);
            });
        }

        page.Input.Title = "Runner beans";
        Assert.IsType<PageResult>(await page.OnPostAsync(null, "confirm", [], [], default));
        Assert.Equal("The offer changed. Review it again.", Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        Assert.False(await db.Listings.AnyAsync(l => l.Id == page.PublicationId));

        page.ModelState.Clear();
        var published = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(null, "confirm", [], [], default));
        Assert.Equal("Mine", published.PageName);
        Assert.Equal("Listing published.", page.TempData["Notice"]);
        await using (var check = database.Open())
        {
            var adopted = await check.ListingPhotos.Where(p => p.ListingId == page.PublicationId)
                .OrderBy(p => p.Position).ToListAsync();
            Assert.Equal(staged, adopted.Select(p => p.Id));
            Assert.Equal([0, 1], adopted.Select(p => p.Position));
            Assert.All(adopted, p => Assert.Null(p.Expires));
        }

        var edit = Editor(db, subject);
        await edit.OnGetAsync(page.PublicationId, OfferKind.Produce, default);
        Guid staleVersion = edit.Version;
        edit.Input.Quantity = 1;
        Assert.IsType<PageResult>(await edit.OnPostAsync(page.PublicationId, "save", [], [staged[0]], default));
        Assert.NotNull(edit.Preview);
        var saved = Assert.IsType<RedirectToPageResult>(await edit.OnPostAsync(page.PublicationId, "confirm", [], [], default));
        Assert.Equal("Mine", saved.PageName);
        Assert.Equal("Changes saved.", edit.TempData["Notice"]);
        await using (var check = database.Open())
        {
            Assert.False(await check.ListingPhotos.AnyAsync(p => p.Id == staged[0]));
            var kept = await check.ListingPhotos.SingleAsync(p => p.ListingId == page.PublicationId);
            Assert.Equal((staged[1], 0), (kept.Id, kept.Position));
        }

        var stale = Editor(db, subject);
        await stale.OnGetAsync(page.PublicationId, OfferKind.Produce, default);
        stale.Version = staleVersion;
        stale.Input.Quantity = 3;
        Assert.Equal("Mine", Assert.IsType<RedirectToPageResult>(
            await stale.OnPostAsync(page.PublicationId, "save", [], [], default)).PageName);
        Assert.Equal("This offer was already saved, changed or expired. Check its current status.", stale.TempData["Notice"]);
        await using (var check = database.Open())
            Assert.Equal(1, await check.Listings.Where(l => l.Id == page.PublicationId).Select(l => l.Quantity).SingleAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_ResubmitOrReportChanged_When_ConfirmingASoftRemovedListing(bool caseOpenedMeanwhile)
    {
        await using var db = database.Open();
        string subject = Guid.NewGuid().ToString("N");
        var owner = (await new SharingProfiles(db).EnsureAsync(Member(subject), default))!;
        var listing = Apples(owner);
        listing.ModerationStatus = ListingModerationStatus.SoftRemoved;
        listing.ModerationReason = "Remove the phone number";
        db.Add(listing);
        await db.SaveChangesAsync();

        var page = Editor(db, subject);
        Assert.IsType<PageResult>(await page.OnGetAsync(listing.Id, listing.Kind, default));
        Assert.Equal("Remove the phone number", page.SoftRemovalReason);
        page.Input.Description = "Garden fruit, revised";
        Assert.IsType<PageResult>(await page.OnPostAsync(listing.Id, "save", [], [], default));
        Assert.NotNull(page.Preview);
        if (caseOpenedMeanwhile)
        {
            // Another tab resubmitted after this preview was shown.
            await using var other = database.Open();
            other.ModerationCases.Add(new ModerationCase
            {
                SubjectKind = ReportSubjectKind.Listing, SubjectId = listing.Id, SubjectOwnerId = owner.Id,
                State = ModerationCaseState.PendingResubmissionReview,
                CreatedAt = clock.GetUtcNow(), UpdatedAt = clock.GetUtcNow()
            });
            await other.SaveChangesAsync();
        }

        var result = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(listing.Id, "confirm", [], [], default));

        Assert.Equal("Mine", result.PageName);
        Assert.Equal(caseOpenedMeanwhile
                ? "This offer was already saved, changed or expired. Check its current status."
                : "Listing resubmitted for Moderator review.",
            page.TempData["Notice"]);
        await using var check = database.Open();
        var stored = await check.Listings.AsNoTracking().SingleAsync(l => l.Id == listing.Id);
        Assert.Equal(caseOpenedMeanwhile ? "Garden fruit" : "Garden fruit, revised", stored.Description);
        Assert.Equal(ListingModerationStatus.SoftRemoved, stored.ModerationStatus);
        Assert.Equal(1, await check.ModerationCases.CountAsync(c =>
            c.SubjectId == listing.Id && c.State == ModerationCaseState.PendingResubmissionReview));
    }

    [Fact]
    public async Task Should_RedirectWithChangedNotice_When_ListingSaveLosesConcurrencyRace()
    {
        await using var db = database.Open();
        var page = Editor(db, Guid.NewGuid().ToString("N"));
        await page.OnGetAsync(null, OfferKind.Produce, default);
        page.Input = new OfferEditor
        {
            Title = "Beans", Description = "Green", Pickup = Pickup.Name, Unit = "kg", Quantity = 2, SpoilBy = page.Today
        };
        await page.OnPostAsync(null, "save", [], [], default);
        Assert.NotNull(page.Preview);
        bool attempted = false;
        db.SavingChanges += (sender, _) =>
        {
            var context = Assert.IsType<MarketConnectDbContext>(sender);
            if (!context.ChangeTracker.Entries<Listing>().Any(e => e.State == EntityState.Added))
                return;
            attempted = true;
            throw new DbUpdateConcurrencyException();
        };

        var result = await page.OnPostAsync(null, "confirm", [], [], default);

        Assert.True(attempted);
        Assert.Equal("Mine", Assert.IsType<RedirectToPageResult>(result).PageName);
        Assert.Equal("This offer was already saved, changed or expired. Check its current status.", page.TempData["Notice"]);
        await using var check = database.Open();
        Assert.False(await check.Listings.AnyAsync(l => l.Id == page.PublicationId));
    }

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-5"), Trait("AC", "AC-6"), Trait("AC", "AC-15")]
    public async Task StagedPhotosRemainPrivateAndCannotBeReusedByAnotherMember()
    {
        await using var db = database.Open();
        var page = Editor(db, "upload");
        await page.OnGetAsync(null, OfferKind.Item, default);
        page.Input = new OfferEditor { Title = "Ladder", Description = "Folding", Pickup = Pickup.Name };
        using var bitmap = new SKBitmap(32, 32);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var input = png.AsStream();
        var file = new FormFile(input, 0, input.Length, "uploads", "ladder.png");
        await page.OnPostAsync(null, "save", [file], [], default);
        Assert.NotNull(page.Preview);
        var photo = Assert.Single(page.Input.PhotoIds);
        var get = As(new PhotoModel(db, new Discovery(db, clock), new SharingProfiles(db), clock), "other");
        Assert.IsType<NotFoundResult>(await get.OnGetAsync(photo, default));
        var foreign = Editor(db, "other");
        await foreign.OnGetAsync(null, OfferKind.Item, default);
        foreign.Input = new OfferEditor { Title = "Copy", Description = "Attempt", Pickup = Home.Name, PhotoIds = [photo] };
        await foreign.OnPostAsync(null, "save", [], [], default);
        Assert.False(foreign.ModelState.IsValid);
        Assert.Empty(foreign.Input.PhotoIds);
        Assert.Null(foreign.Preview);
        await page.OnPostAsync(null, "confirm", [], [], default);
        Assert.IsType<FileContentResult>(await get.OnGetAsync(photo, default));
        var edit = Editor(db, "upload");
        await edit.OnGetAsync(page.PublicationId, OfferKind.Item, default);
        await edit.OnPostAsync(page.PublicationId, "save", [], [photo], default);
        Assert.False(edit.ModelState.IsValid);
        Assert.Equal(page.PublicationId, (await db.ListingPhotos.SingleAsync(p => p.Id == photo)).ListingId);
    }

    private sealed class SqlRecorder : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
        {
            Commands.Add(command.CommandText);
            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private sealed class AdoptDraftBeforeListingSave(Func<Task> adoptAction) : SaveChangesInterceptor
    {
        private bool _ran;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_ran && eventData.Context!.ChangeTracker.Entries<Listing>().Any(e => e.State == EntityState.Modified))
            {
                _ran = true;
                await adoptAction();
            }

            return result;
        }
    }

    [Fact]
    public async Task Should_NotSelectOrOverwritePhotoJpegBytes_When_EditingPreviewingAndSavingListing()
    {
        string subject = Guid.NewGuid().ToString("N");
        byte[] jpeg1 = [10, 20, 30, 40];
        byte[] jpeg2 = [50, 60, 70, 80];
        byte[] jpegDraft = [90, 91, 92, 93];
        byte[] jpegRaced = [94, 95, 96, 97];
        Guid listingId, otherListingId, photo1Id, photo2Id, draftId, racedDraftId;

        await using (var seed = database.Open())
        {
            var owner = (await new SharingProfiles(seed).EnsureAsync(Member(subject), default))!;
            var listing = Apples(owner);
            var otherListing = Apples(owner);
            var photo1 = new ListingPhoto { OwnerId = owner.Id, Listing = listing, Position = 0, Jpeg = jpeg1 };
            var photo2 = new ListingPhoto { OwnerId = owner.Id, Listing = listing, Position = 1, Jpeg = jpeg2 };
            var draft = new ListingPhoto { OwnerId = owner.Id, Expires = clock.GetUtcNow().AddHours(2), Jpeg = jpegDraft };
            var racedDraft = new ListingPhoto { OwnerId = owner.Id, Expires = clock.GetUtcNow().AddHours(2), Jpeg = jpegRaced };
            seed.Listings.AddRange(listing, otherListing);
            seed.ListingPhotos.AddRange(photo1, photo2, draft, racedDraft);
            await seed.SaveChangesAsync();
            listingId = listing.Id;
            otherListingId = otherListing.Id;
            photo1Id = photo1.Id;
            photo2Id = photo2.Id;
            draftId = draft.Id;
            racedDraftId = racedDraft.Id;
        }

        // 1. Direct save (quantity only — no preview) must never SELECT or UPDATE [Jpeg].
        var directRecorder = new SqlRecorder();
        await using (var directDb = new MarketConnectDbContext(
            new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options()).AddInterceptors(directRecorder).Options))
        {
            var page = Editor(directDb, subject);
            await page.OnGetAsync(listingId, OfferKind.Produce, default);
            directRecorder.Commands.Clear();
            page.Input.Quantity = 3;

            var result = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(listingId, "save", [], [], default));
            Assert.Equal("Mine", result.PageName);
            Assert.NotEmpty(directRecorder.Commands);
            Assert.DoesNotContain(directRecorder.Commands, sql => sql.Contains("[Jpeg]", StringComparison.OrdinalIgnoreCase));
        }

        // 2. Preview + confirm with photo removal, reorder, and draft adoption must never SELECT or UPDATE [Jpeg].
        var editRecorder = new SqlRecorder();
        await using (var editDb = new MarketConnectDbContext(
            new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options()).AddInterceptors(editRecorder).Options))
        {
            var page = Editor(editDb, subject);
            await page.OnGetAsync(listingId, OfferKind.Produce, default);
            editRecorder.Commands.Clear();
            page.Input.PhotoIds = [draftId, photo2Id];

            Assert.IsType<PageResult>(await page.OnPostAsync(listingId, "save", [], [], default));
            Assert.NotNull(page.Preview);
            Assert.NotEmpty(editRecorder.Commands);
            Assert.DoesNotContain(editRecorder.Commands, sql => sql.Contains("[Jpeg]", StringComparison.OrdinalIgnoreCase));

            editRecorder.Commands.Clear();
            var saved = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(listingId, "confirm", [], [], default));
            Assert.Equal("Mine", saved.PageName);
            Assert.Equal("Changes saved.", page.TempData["Notice"]);
            Assert.NotEmpty(editRecorder.Commands);
            Assert.DoesNotContain(editRecorder.Commands, sql => sql.Contains("[Jpeg]", StringComparison.OrdinalIgnoreCase));
        }

        await using (var check = database.Open())
        {
            Assert.False(await check.ListingPhotos.AnyAsync(p => p.Id == photo1Id));
            var stored = await check.ListingPhotos.AsNoTracking()
                .Where(p => p.ListingId == listingId)
                .OrderBy(p => p.Position)
                .ToListAsync();
            Assert.Equal([draftId, photo2Id], stored.Select(p => p.Id));
            Assert.Equal([0, 1], stored.Select(p => p.Position));
            Assert.All(stored, p => Assert.Null(p.Expires));
            Assert.Equal(jpegDraft, stored[0].Jpeg);
            Assert.Equal(jpeg2, stored[1].Jpeg);
        }

        // 3. Concurrent adoption of a draft photo still fails the ListingId concurrency token check.
        var raceInterceptor = new AdoptDraftBeforeListingSave(async () =>
        {
            await using var otherDb = database.Open();
            var raced = await otherDb.ListingPhotos.SingleAsync(p => p.Id == racedDraftId);
            raced.ListingId = otherListingId;
            raced.Expires = null;
            await otherDb.SaveChangesAsync();
        });
        await using (var racedDb = new MarketConnectDbContext(
            new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options()).AddInterceptors(raceInterceptor).Options))
        {
            var page = Editor(racedDb, subject);
            await page.OnGetAsync(listingId, OfferKind.Produce, default);
            page.Input.PhotoIds = [draftId, photo2Id, racedDraftId];
            Assert.IsType<PageResult>(await page.OnPostAsync(listingId, "save", [], [], default));
            Assert.NotNull(page.Preview);

            var racedResult = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(listingId, "confirm", [], [], default));
            Assert.Equal("Mine", racedResult.PageName);
            Assert.Equal("This offer was already saved, changed or expired. Check its current status.", page.TempData["Notice"]);
        }

        await using (var check = database.Open())
        {
            var raced = await check.ListingPhotos.AsNoTracking().SingleAsync(p => p.Id == racedDraftId);
            Assert.Equal(otherListingId, raced.ListingId);
            Assert.Equal(jpegRaced, raced.Jpeg);
        }
    }

    [Fact]
    public async Task FilteredCoveringIndexEliminatesClosedRowReadsAndKeyLookupsForDiscoverSearch()
    {
        await using var db = database.Open("DiscoveryFilteredIndexTests");
        await db.Database.MigrateAsync();

        // 1. Verify sys.indexes and sys.index_columns contain the filtered covering index and dropped the old index.
        await using (var metaConn = new SqlConnection(db.Database.GetConnectionString()))
        {
            await metaConn.OpenAsync();
            await using var indexCmd = metaConn.CreateCommand();
            indexCmd.CommandText = """
                SELECT i.name, i.has_filter, i.filter_definition
                FROM sys.indexes i
                WHERE i.object_id = OBJECT_ID('dbo.Listings') AND i.name IS NOT NULL
                """;
            var indexes = new Dictionary<string, (bool HasFilter, string? Filter)>(StringComparer.OrdinalIgnoreCase);
            await using (var reader = await indexCmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    indexes[reader.GetString(0)] = (reader.GetBoolean(1), reader.IsDBNull(2) ? null : reader.GetString(2));
            }

            Assert.DoesNotContain("IX_Listings_PickupId_Paused_ModerationStatus_SuspensionHidden_SpoilBy", indexes.Keys);
            Assert.Contains("IX_Listings_OwnerId", indexes.Keys);
            Assert.True(indexes.TryGetValue("IX_Listings_PickupId_SpoilBy", out var filtered));
            Assert.True(filtered.HasFilter);
            Assert.NotNull(filtered.Filter);
            Assert.Contains("CollectedAt", filtered.Filter);
            Assert.Contains("DeletedAt", filtered.Filter);
            Assert.Contains("Paused", filtered.Filter);
            Assert.Contains("ModerationStatus", filtered.Filter);
            Assert.Contains("SuspensionHidden", filtered.Filter);

            await using var colsCmd = metaConn.CreateCommand();
            colsCmd.CommandText = """
                SELECT c.name, ic.is_included_column
                FROM sys.index_columns ic
                JOIN sys.indexes i ON i.object_id = ic.object_id AND i.index_id = ic.index_id
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                WHERE i.object_id = OBJECT_ID('dbo.Listings') AND i.name = 'IX_Listings_PickupId_SpoilBy'
                ORDER BY ic.is_included_column, ic.key_ordinal, ic.index_column_id
                """;
            var keyCols = new List<string>();
            var includedCols = new List<string>();
            await using (var reader = await colsCmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    if (reader.GetBoolean(1)) includedCols.Add(reader.GetString(0));
                    else keyCols.Add(reader.GetString(0));
                }
            }

            Assert.Equal(["PickupId", "SpoilBy"], keyCols);
            Assert.Equal(["CollectedAt", "DeletedAt", "Kind", "OwnerId", "Version"], includedCols.OrderBy(x => x).ToArray());
        }

        // 2. Seed a locality with thousands of collected and soft-deleted rows alongside a small set of active listings.
        var profiles = new SharingProfiles(db);
        var owner = (await profiles.EnsureAsync(Member("idx-owner"), default))!;
        var seeker = (await profiles.EnsureAsync(Member("idx-seeker"), default))!;
        var suspendedOwner = (await profiles.EnsureAsync(Member("idx-suspended"), default))!;
        suspendedOwner.Suspended = true;
        await db.SaveChangesAsync();

        var discovery = new Discovery(db, clock);
        var today = discovery.Today;
        var futureSpoil = today.AddDays(5);
        var now = clock.GetUtcNow();

        async Task SeedClosedListingsAsync(int collectedCount, int deletedCount)
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO Listings (Id, OwnerId, Kind, Title, Description, PickupId, Quantity, Unit, SpoilBy, Paused, CollectedAt, DeletedAt, ModerationStatus, SuspensionHidden, Version)
                SELECT NEWID(), {owner.Id}, 1, CONCAT('Heirloom collected ', value), 'Historical collected produce', {Home.Id}, 2.000, 'kg', {futureSpoil}, 0, {now}, NULL, 0, 0, NEWID()
                FROM GENERATE_SERIES(1, {collectedCount});

                INSERT INTO Listings (Id, OwnerId, Kind, Title, Description, PickupId, Quantity, Unit, SpoilBy, Paused, CollectedAt, DeletedAt, ModerationStatus, SuspensionHidden, Version)
                SELECT NEWID(), {owner.Id}, 0, CONCAT('Heirloom deleted ', value), 'Historical soft-deleted item', {Home.Id}, NULL, NULL, NULL, 0, NULL, {now}, 0, 0, NEWID()
                FROM GENERATE_SERIES(1, {deletedCount});

                UPDATE STATISTICS Listings WITH FULLSCAN;
                """);
        }

        await SeedClosedListingsAsync(2000, 2000);

        var activeProduce = Enumerable.Range(0, 15).Select(i => new Listing
        {
            Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Produce, PickupId = Home.Id,
            Title = i < 2 ? $"Heirloom apples {i}" : $"Garden apples {i}",
            Description = "Fresh local produce", Quantity = 2, Unit = "kg", SpoilBy = futureSpoil
        }).ToList();

        var activeItems = Enumerable.Range(0, 9).Select(i => new Listing
        {
            Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Item, PickupId = Home.Id,
            Title = $"Hand tool {i}",
            Description = i == 0 ? "Heirloom garden trowel" : "Sturdy shed tool"
        }).ToList();

        var onLoanItem = new Listing
        {
            Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Item, PickupId = Home.Id,
            Title = "Extension ladder", Description = "Currently out on loan"
        };

        var excludedListings = new[]
        {
            new Listing { Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Produce, PickupId = Home.Id, Title = "Heirloom paused", Description = "Paused", Quantity = 1, Unit = "kg", SpoilBy = futureSpoil, Paused = true },
            new Listing { Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Produce, PickupId = Home.Id, Title = "Heirloom expired", Description = "Expired", Quantity = 1, Unit = "kg", SpoilBy = today.AddDays(-1) },
            new Listing { Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Item, PickupId = Home.Id, Title = "Heirloom moderated", Description = "Removed", ModerationStatus = ListingModerationStatus.SoftRemoved },
            new Listing { Id = Guid.NewGuid(), OwnerId = owner.Id, Kind = OfferKind.Item, PickupId = Home.Id, Title = "Heirloom hidden", Description = "Hidden", SuspensionHidden = true },
            new Listing { Id = Guid.NewGuid(), OwnerId = suspendedOwner.Id, Kind = OfferKind.Item, PickupId = Home.Id, Title = "Heirloom suspended", Description = "Suspended owner" }
        };

        db.Listings.AddRange(activeProduce);
        db.Listings.AddRange(activeItems);
        db.Listings.Add(onLoanItem);
        db.Listings.AddRange(excludedListings);
        await db.SaveChangesAsync();

        var loanRequest = new ListingRequest
        {
            ListingId = onLoanItem.Id, SeekerId = seeker.Id, SharerId = owner.Id,
            Purpose = "Borrowing for hedge trimming", From = today, Until = today.AddDays(3),
            WindowDays = 7, CreatedAt = now, ExpiresAt = now.AddDays(7),
            State = RequestState.Accepted, ListingVersion = onLoanItem.Version
        };
        db.ListingRequests.Add(loanRequest);
        db.Exchanges.Add(new Exchange
        {
            RequestId = loanRequest.Id, ListingId = onLoanItem.Id, SeekerId = seeker.Id, SharerId = owner.Id,
            State = ExchangeState.OnLoan, OpenedAt = now, LoanStartedAt = now, DueOn = today.AddDays(3)
        });
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE STATISTICS Listings WITH FULLSCAN;");

        // 3. Verify identical /Discover SearchAsync results across Kind, AvailableNow, Keyword, and pagination.
        static Guid[] SqlOrdered(IEnumerable<Listing> items) =>
            items.Select(x => x.Id).OrderBy(id => new SqlGuid(id)).ToArray();

        var expectedSearchableIds = SqlOrdered(activeProduce.Concat(activeItems).Append(onLoanItem));
        var expectedAvailableNowIds = SqlOrdered(activeProduce.Concat(activeItems));
        var expectedKeywordIds = SqlOrdered(activeProduce.Take(2).Append(activeItems[0]));

        var page1 = await discovery.SearchAsync(Home, 5, null, null, 0, default);
        var page2 = await discovery.SearchAsync(Home, 5, null, null, 21, default);
        Assert.Equal(21, page1.Count);
        Assert.Equal(4, page2.Count);
        Assert.Equal(expectedSearchableIds, page1.Concat(page2).Select(x => x.Id).ToArray());

        var produceResults = await discovery.SearchAsync(Home, 5, OfferKind.Produce, null, 0, default);
        Assert.Equal(SqlOrdered(activeProduce), produceResults.Select(x => x.Id).ToArray());

        var itemResults = await discovery.SearchAsync(Home, 5, OfferKind.Item, null, 0, default);
        Assert.Equal(SqlOrdered(activeItems.Append(onLoanItem)), itemResults.Select(x => x.Id).ToArray());

        var availablePage1 = await discovery.SearchAsync(Home, 5, null, null, 0, default, availableNow: true);
        var availablePage2 = await discovery.SearchAsync(Home, 5, null, null, 21, default, availableNow: true);
        Assert.Equal(expectedAvailableNowIds, availablePage1.Concat(availablePage2).Select(x => x.Id).ToArray());

        var availableItems = await discovery.SearchAsync(Home, 5, OfferKind.Item, null, 0, default, availableNow: true);
        Assert.Equal(SqlOrdered(activeItems), availableItems.Select(x => x.Id).ToArray());

        var keywordResults = await discovery.SearchAsync(Home, 5, null, "heirloom", 0, default);
        Assert.Equal(expectedKeywordIds, keywordResults.Select(x => x.Id).ToArray());

        // 4. Verify SHOWPLAN_XML (zero key lookups, uses filtered covering index) and SET STATISTICS IO ON (logical reads don't scale with closed rows).
        async Task<(string PlanXml, int ListingsLogicalReads)> MeasurePagingQueryAsync(OfferKind? kind, bool availableNow)
        {
            var query = discovery.Nearby(Home, 5, kind, null, availableNow)
                .Skip(0).Take(21)
                .Select(x => new { x.Id, x.Version });
            await using var template = query.CreateDbCommand();

            await using var conn = new SqlConnection(db.Database.GetConnectionString());
            await conn.OpenAsync();

            static void CopyParameters(DbCommand source, SqlCommand target)
            {
                foreach (DbParameter p in source.Parameters)
                {
                    var clone = target.CreateParameter();
                    clone.ParameterName = p.ParameterName;
                    clone.Value = p.Value ?? DBNull.Value;
                    clone.DbType = p.DbType;
                    if (p.Size > 0) clone.Size = p.Size;
                    target.Parameters.Add(clone);
                }
            }

            // Capture ShowPlanXML (via SET STATISTICS XML ON) and logical reads (via SET STATISTICS IO ON)
            // using the exact parameterized sp_executesql command EF Core executes.
            string? planXml = null;
            var ioMessages = new List<string>();
            conn.InfoMessage += (_, e) => ioMessages.Add(e.Message);
            await using (var onCmd = new SqlCommand("SET STATISTICS XML ON; SET STATISTICS IO ON;", conn))
                await onCmd.ExecuteNonQueryAsync();
            try
            {
                await using var execCmd = new SqlCommand(template.CommandText, conn);
                CopyParameters(template, execCmd);
                await using var reader = await execCmd.ExecuteReaderAsync();
                do
                {
                    while (await reader.ReadAsync())
                    {
                        if (reader.FieldCount == 1 && !reader.IsDBNull(0) && reader.GetValue(0) is string s && s.Contains("<ShowPlanXML", StringComparison.Ordinal))
                            planXml = s;
                    }
                }
                while (await reader.NextResultAsync());
            }
            finally
            {
                await using var offCmd = new SqlCommand("SET STATISTICS XML OFF; SET STATISTICS IO OFF;", conn);
                await offCmd.ExecuteNonQueryAsync();
            }

            Assert.NotNull(planXml);
            var allIo = string.Join("\n", ioMessages);
            var listingsIo = Regex.Match(allIo, @"Table 'Listings'\.\s*Scan count \d+,\s*logical reads (\d+)");
            Assert.True(listingsIo.Success, $"Expected Listings STATISTICS IO output, got: [{allIo}]");
            return (planXml, int.Parse(listingsIo.Groups[1].Value));
        }

        static void AssertCoveredWithoutKeyLookups(string planXml)
        {
            var doc = XDocument.Parse(planXml);
            XNamespace ns = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";
            var listingObjects = doc.Descendants(ns + "Object")
                .Where(o => string.Equals((string?)o.Attribute("Table"), "[Listings]", StringComparison.OrdinalIgnoreCase))
                .ToList();

            Assert.NotEmpty(listingObjects);
            Assert.Contains(listingObjects, o =>
                string.Equals((string?)o.Attribute("Index"), "[IX_Listings_PickupId_SpoilBy]", StringComparison.OrdinalIgnoreCase));

            var keyLookupsOnListings = doc.Descendants(ns + "RelOp")
                .Where(op =>
                    string.Equals((string?)op.Attribute("PhysicalOp"), "Key Lookup", StringComparison.OrdinalIgnoreCase) &&
                    op.Descendants(ns + "Object").Any(o =>
                        string.Equals((string?)o.Attribute("Table"), "[Listings]", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            Assert.Empty(keyLookupsOnListings);

            var indexScanLookups = doc.Descendants(ns + "IndexScan")
                .Where(scan =>
                    ((string?)scan.Attribute("Lookup") is "true" or "1") &&
                    scan.Descendants(ns + "Object").Any(o =>
                        string.Equals((string?)o.Attribute("Table"), "[Listings]", StringComparison.OrdinalIgnoreCase)))
                .ToList();
            Assert.Empty(indexScanLookups);
        }

        var (basePlan, baseReads) = await MeasurePagingQueryAsync(null, availableNow: false);
        AssertCoveredWithoutKeyLookups(basePlan);
        Assert.InRange(baseReads, 1, 10);

        var (kindPlan, kindReads) = await MeasurePagingQueryAsync(OfferKind.Produce, availableNow: false);
        AssertCoveredWithoutKeyLookups(kindPlan);
        Assert.InRange(kindReads, 1, 10);

        var (availPlan, availReads) = await MeasurePagingQueryAsync(null, availableNow: true);
        AssertCoveredWithoutKeyLookups(availPlan);
        Assert.InRange(availReads, 1, 10);

        // Seed 4,000 more closed/deleted rows and confirm logical reads do not scale with closed listings.
        await SeedClosedListingsAsync(2000, 2000);
        var (afterMoreClosedPlan, afterMoreClosedReads) = await MeasurePagingQueryAsync(null, availableNow: false);
        AssertCoveredWithoutKeyLookups(afterMoreClosedPlan);
        Assert.Equal(baseReads, afterMoreClosedReads);
    }
}

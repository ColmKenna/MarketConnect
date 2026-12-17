using System.Security.Claims;
using MarketConnect.App.Pages.Listings;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

// Material-change alerts go through the real listing editor, so they are proven against its preview and save.
[Trait("Story", "US-0061")]
public sealed class RequestChangeTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private const string Issuer = "https://issuer.test";
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    private static readonly Locality Celbridge = Localities.Find("Celbridge")!;
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly EphemeralDataProtectionProvider keys = new();

    private sealed class EmptyTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private static T As<T>(T page, string subject) where T : PageModel
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("iss", Issuer), new Claim("sub", subject), new Claim("member", "true"),
                new Claim("email_verified", "true")
            ], "test"))
        };
        page.PageContext = new PageContext { HttpContext = http };
        page.TempData = new TempDataDictionary(http, new EmptyTempData());
        return page;
    }

    private EditModel Editor(MarketConnectDbContext db, string subject) =>
        As(new EditModel(db, new SharingProfiles(db), new Discovery(db, clock),
            new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), keys, clock,
            new ReviewWorkflow(db, clock, NullLogger<ReviewWorkflow>.Instance)), subject);

    private sealed record Seeded(SharingProfile Dara, SharingProfile Niamh, SharingProfile Ciara, SharingProfile Eoin,
        Listing Ladder);

    private async Task<Seeded> SeedAsync(MarketConnectDbContext db, OfferKind kind = OfferKind.Item)
    {
        SharingProfile Member(string name) =>
            new() { Issuer = Issuer, Subject = $"{name}-{Guid.NewGuid():N}", ProfileName = name };
        var dara = Member("Dara");
        var niamh = Member("Niamh");
        var ciara = Member("Ciara");
        var eoin = Member("Eoin");
        var ladder = new Listing { Id = Guid.NewGuid(), OwnerId = dara.Id, Owner = dara, Kind = kind,
            Title = "Ladder", Description = "Aluminium extension ladder", PickupId = Maynooth.Id };
        if (kind == OfferKind.Produce)
        {
            ladder.Quantity = 2;
            ladder.Unit = "kg";
            ladder.SpoilBy = new DateOnly(2026, 12, 20);
        }
        db.Profiles.AddRange(dara, niamh, ciara, eoin);
        db.Listings.Add(ladder);
        db.ListingPhotos.AddRange(
            new ListingPhoto { OwnerId = dara.Id, Jpeg = [1], Listing = ladder, Position = 0 },
            new ListingPhoto { OwnerId = dara.Id, Jpeg = [2], Listing = ladder, Position = 1 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new Seeded(dara, niamh, ciara, eoin, ladder);
    }

    private async Task<Guid> RequestAsync(MarketConnectDbContext db, Seeded s, SharingProfile seeker)
    {
        var result = await new RequestWorkflow(db, clock).SubmitAsync(seeker.Id, s.Ladder.Id, s.Ladder.Version,
            new RequestInput("Clearing gutters on a bungalow", new DateOnly(2026, 12, 18), null, 7));
        Assert.Equal(SubmitOutcome.Created, result.Outcome);
        return result.RequestId!.Value;
    }

    private static Task<List<string?>> UnseenFor(MarketConnectDbContext db, Guid owner) =>
        db.Set<ActivityEntry>().AsNoTracking().Where(a => a.OwnerId == owner && !a.Seen)
            .OrderBy(a => a.Id).Select(a => a.Summary).ToListAsync();

    // Opens the editor, applies the change, previews it and confirms, as the Sharer does.
    private async Task<IActionResult> EditAsync(MarketConnectDbContext db, Seeded s, Action<OfferEditor> change)
    {
        var page = Editor(db, s.Dara.Subject);
        await page.OnGetAsync(s.Ladder.Id, s.Ladder.Kind, default);
        change(page.Input);
        var result = await page.OnPostAsync(s.Ladder.Id, "save", [], [], default);
        if (page.Confirmation == null) return result;
        var confirm = Editor(db, s.Dara.Subject);
        await confirm.OnGetAsync(s.Ladder.Id, s.Ladder.Kind, default);
        confirm.Input = page.Input;
        confirm.Confirmation = page.Confirmation;
        return await confirm.OnPostAsync(s.Ladder.Id, "confirm", [], [], default);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task MaterialEditAlertsOpenSeekersWithChangedFields()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var niamhs = await RequestAsync(db, s, s.Niamh);
        var ciaras = await RequestAsync(db, s, s.Ciara);
        var eoins = await RequestAsync(db, s, s.Eoin);
        Assert.Equal(RequestActionOutcome.Done, await new RequestWorkflow(db, clock).DeclineAsync(s.Dara.Id, eoins,
            await db.ListingRequests.Where(r => r.Id == eoins).Select(r => r.Version).SingleAsync()));

        var saved = await EditAsync(db, s, input =>
        {
            input.Pickup = Celbridge.Name;
            input.PhotoIds = input.PhotoIds.Reverse().ToArray();
        });

        Assert.IsType<RedirectToPageResult>(saved);
        Assert.Equal(["“Ladder” was updated: pickup area, photographs"], await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(["“Ladder” was updated: pickup area, photographs"], await UnseenFor(db, s.Ciara.Id));
        Assert.Equal(["Your request for “Ladder” was declined"], await UnseenFor(db, s.Eoin.Id));
        var alert = await db.Set<ActivityEntry>().AsNoTracking()
            .SingleAsync(a => a.OwnerId == s.Niamh.Id && !a.Seen);
        Assert.Equal(ActivityTarget.Request, alert.Target);
        Assert.Equal(niamhs, alert.TargetId);
        Assert.NotEqual(ciaras, alert.TargetId);
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task ProduceEditNamesQuantityAndSpoilByAndUsesTheNewTitle()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db, OfferKind.Produce);
        await RequestAsync(db, s, s.Niamh);

        Assert.IsType<RedirectToPageResult>(await EditAsync(db, s, input =>
        {
            input.Title = "Bramley apples";
            input.Quantity = 3;
            input.SpoilBy = new DateOnly(2026, 12, 21);
        }));

        Assert.Equal(["“Bramley apples” was updated: title, quantity, spoil-by date"], await UnseenFor(db, s.Niamh.Id));
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task UnchangedSaveAndPauseToggleSendNoChangeAlert()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var request = await RequestAsync(db, s, s.Niamh);

        Assert.IsType<RedirectToPageResult>(await EditAsync(db, s, _ => { }));
        var mine = As(new MineModel(new SharingProfiles(db), new Discovery(db, clock), db,
            new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), new ListingWorkflow(db, clock)), s.Dara.Subject);
        var version = await db.Listings.Where(l => l.Id == s.Ladder.Id).Select(l => l.Version).SingleAsync();
        await mine.OnPostAsync(s.Ladder.Id, version, default);
        Assert.True(await db.Listings.Where(l => l.Id == s.Ladder.Id).Select(l => l.Paused).SingleAsync());
        version = await db.Listings.Where(l => l.Id == s.Ladder.Id).Select(l => l.Version).SingleAsync();
        await mine.OnPostAsync(s.Ladder.Id, version, default);

        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
        Assert.Equal(RequestState.Open, await db.ListingRequests.Where(r => r.Id == request).Select(r => r.State).SingleAsync());
    }

    [Fact, Trait("AC", "AC-10")]
    public async Task ResolvedAndLapsedRequestsGetNoChangeAlert()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        var closed = await RequestAsync(db, s, s.Niamh);
        var lapsed = await RequestAsync(db, s, s.Ciara);
        await db.ListingRequests.Where(r => r.Id == closed)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.State, RequestState.Closed));
        // Past its expiry time but not yet swept.
        await db.ListingRequests.Where(r => r.Id == lapsed)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.ExpiresAt, clock.GetUtcNow().AddMinutes(-1)));

        Assert.IsType<RedirectToPageResult>(await EditAsync(db, s, input => input.Description = "Now with a stabiliser bar"));

        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
        Assert.Empty(await UnseenFor(db, s.Ciara.Id));
    }

    private sealed class FailListingSaves : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Listing>().Any(e => e.State == EntityState.Modified))
                throw new DbUpdateException("Injected failure");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact, Trait("AC", "AC-10"), Trait("AC", "AC-14")]
    public async Task ChangeAlertsRollBackWithFailedSave()
    {
        await using var db = database.Open();
        var s = await SeedAsync(db);
        await RequestAsync(db, s, s.Niamh);
        await using var failing = new MarketConnectDbContext(new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(new FailListingSaves()).Options);
        var page = Editor(failing, s.Dara.Subject);
        await page.OnGetAsync(s.Ladder.Id, s.Ladder.Kind, default);
        page.Input.Description = "Now with a stabiliser bar";
        var preview = Editor(failing, s.Dara.Subject);
        await preview.OnGetAsync(s.Ladder.Id, s.Ladder.Kind, default);
        preview.Input = page.Input;
        await preview.OnPostAsync(s.Ladder.Id, "save", [], [], default);
        page.Confirmation = preview.Confirmation;

        Assert.IsType<PageResult>(await page.OnPostAsync(s.Ladder.Id, "confirm", [], [], default));

        Assert.Equal(503, page.Response.StatusCode);
        Assert.Empty(await UnseenFor(db, s.Niamh.Id));
        Assert.Equal("Aluminium extension ladder",
            await db.Listings.Where(l => l.Id == s.Ladder.Id).Select(l => l.Description).SingleAsync());
    }

    [Fact, Trait("AC", "AC-10")]
    public void MaterialChangesNameEachField()
    {
        var prior = new Listing { Kind = OfferKind.Produce, Title = "Apples", Description = "Garden fruit", PickupId = Maynooth.Id,
            Quantity = 2, Unit = "kg", SpoilBy = new DateOnly(2026, 12, 20),
            Photos = [new ListingPhoto { Id = Guid.NewGuid(), Jpeg = [1], Position = 0 }] };
        var same = new OfferEditor { Title = "Apples", Description = "Garden fruit", Pickup = Maynooth.Name, Quantity = 2,
            Unit = "kg", SpoilBy = new DateOnly(2026, 12, 20) };
        var photos = prior.Photos.Select(p => p.Id).ToList();
        Assert.Empty(same.MaterialChanges(prior, photos));

        var all = new OfferEditor { Title = "Pears", Description = "Ripe", Pickup = Celbridge.Name, Quantity = 3,
            Unit = "bunches", SpoilBy = new DateOnly(2026, 12, 21) };
        Assert.Equal(["title", "description", "pickup area", "photographs", "quantity", "unit", "spoil-by date"],
            all.MaterialChanges(prior, [Guid.NewGuid()]));

        // Items have no quantity, unit or spoil-by date to compare.
        prior.Kind = OfferKind.Item;
        Assert.Equal(["title", "description", "pickup area"], all.MaterialChanges(prior, photos));
    }
}

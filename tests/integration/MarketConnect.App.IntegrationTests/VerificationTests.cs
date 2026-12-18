using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0059")]
public sealed class VerificationTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";
    private readonly Guid owner = Guid.NewGuid();
    private const string Staff = "reviewer";
    private VerificationWorkflow Flow(MarketConnectDbContext db) => new(db, clock);

    private async Task<VerificationWorkflow> Start(MarketConnectDbContext db)
    {
        db.Profiles.Add(new SharingProfile { Id = owner, Issuer = issuer, Subject = "member",
            ProfileName = "Test", LocalityId = 1, ResidentialLocalityId = 2 });
        await db.SaveChangesAsync();
        var flow = Flow(db);
        await flow.Permission("admin", Staff, true);
        return flow;
    }

    private async Task<Guid> Submit(VerificationWorkflow flow, CheckType type = CheckType.Identity)
    {
        Assert.Null(await flow.Submit(owner, type, 2, [[1], [2]], () => Task.FromResult(true)));
        return await flow.Cases.Where(x => x.OwnerId == owner && x.Kind == type && x.State == Outcome.Pending)
            .Select(x => x.Id).SingleAsync();
    }

    private async Task<Guid> Claim(VerificationWorkflow flow, Guid id) =>
        (await flow.Review(Staff, issuer, id, null, ReviewAction.Claim))!.Item.Claim!.Value;

    [Fact]
    public async Task IndependentReceiptsAndConcurrentSubmissions()
    {
        await using var a = database.Open();
        await using var b = database.Open();
        var flow = await Start(a);
        Task<string?> Send(VerificationWorkflow service) =>
            service.Submit(owner, CheckType.Identity, null, [[1]], () => Task.FromResult(true));
        var results = await Task.WhenAll(Send(flow), Send(Flow(b)));
        Assert.Single(results, x => x == null);
        Assert.NotNull(await flow.Submit(owner, CheckType.Address, 1, [[1]], () => Task.FromResult(true)));
        Assert.NotNull(await flow.Submit(owner, CheckType.Address, 2, [[1]], () => Task.FromResult(false)));
        clock.Advance(TimeSpan.FromMinutes(5));
        var id = await Submit(flow, CheckType.Address);
        var queue = (await flow.Queue(Staff, issuer))!;
        Assert.Equal([CheckType.Identity, CheckType.Address], queue.Select(x => x.Kind).ToArray());
        var other = new SharingProfile { Issuer = issuer, Subject = "other", ProfileName = "Other" };
        a.Add(other);
        await a.SaveChangesAsync();
        Assert.False(await flow.Withdraw(other.Id, id));
        Assert.False(await flow.Residence(owner, 3, false, null, null));
        var claim = await Claim(flow, id);
        Assert.True(await flow.Withdraw(owner, id));
        Assert.False(await flow.Withdraw(owner, id));
        Assert.Null(await flow.Review(Staff, issuer, id, claim, ReviewAction.Read));
        Assert.Equal(1, await a.Set<EvidencePage>().CountAsync(x => x.CaseId == queue[0].Id));
        Assert.False(await a.Set<EvidencePage>().AnyAsync(x => x.CaseId == id));
        Assert.False(await flow.Feed(owner).AnyAsync(x => !x.Seen));
    }

    [Fact]
    public async Task GrantMatrixClaimRaceAndActiveRenewal()
    {
        await using var a = database.Open();
        await using var b = database.Open();
        var flow = await Start(a);
        var id = await Submit(flow);
        Assert.False(await flow.Permission("admin", "admin", true));
        Assert.Null(await flow.Queue("admin", issuer));
        await flow.Permission("admin", "member", true);
        Assert.Empty((await flow.Queue("member", issuer))!);
        Assert.Null(await flow.Review("member", issuer, id, null, ReviewAction.Claim));
        Assert.Null(await flow.Review(Staff, "wrong", id, null, ReviewAction.Claim));
        await flow.Permission("admin", "other", true);
        var pair = await Task.WhenAll(flow.Review(Staff, issuer, id, null, ReviewAction.Claim),
            Flow(b).Review("other", issuer, id, null, ReviewAction.Claim));
        var held = Assert.Single(pair, x => x != null)!.Item;
        string who = held.Reviewer!;
        var token = held.Claim;
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.NotNull(await flow.Review(who, issuer, id, token, ReviewAction.Renew));
        clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Null(await flow.Review(who == Staff ? "other" : Staff, issuer, id, null, ReviewAction.Claim));
        Assert.Equal(new byte[] { 1 }, (await flow.Review(who, issuer, id, token, ReviewAction.Read))!.Image);
        Assert.True(await a.Set<ReviewAudit>().AnyAsync(x => x.CaseId == id && x.Action == "Read page 0" && x.Actor == who));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Null(await flow.Review(who, issuer, id, token, ReviewAction.Read));
        var next = await Claim(flow, id);
        Assert.NotNull(await flow.Review(Staff, issuer, id, next, ReviewAction.Exit));
        var final = await Claim(flow, id);
        await flow.Permission("admin", Staff, false);
        foreach (var action in new[] { ReviewAction.Read, ReviewAction.Renew, ReviewAction.Approve })
            Assert.Null(await flow.Review(Staff, issuer, id, final, action, confirmed: true));
        await flow.Permission("admin", Staff, true);
        Assert.Null(await flow.Review(Staff, issuer, id, final, ReviewAction.Check));
    }

    [Fact]
    public async Task HolderReclaimRetiresOldTokenWithoutLockingOthersOut()
    {
        await using var a = database.Open();
        var flow = await Start(a);
        await flow.Permission("admin", "other", true);
        var id = await Submit(flow);
        var first = await Claim(flow, id);
        var second = await Claim(flow, id);
        Assert.NotEqual(first, second);
        Assert.Null(await flow.Review("other", issuer, id, null, ReviewAction.Claim));
        Assert.Null(await flow.Review(Staff, issuer, id, first, ReviewAction.Exit));
        Assert.NotNull(await flow.Review(Staff, issuer, id, second, ReviewAction.Read));
        Assert.NotNull(await flow.Review(Staff, issuer, id, second, ReviewAction.Exit));
        Assert.NotNull(await flow.Review("other", issuer, id, null, ReviewAction.Claim));
    }

    [Fact]
    public async Task Should_KeepClaimAndAuditUnchanged_When_CheckingOrSendingAnUnknownAction()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        var id = await Submit(flow);
        var token = await Claim(flow, id);
        var view = await flow.Review(Staff, issuer, id, token, ReviewAction.View);
        Assert.NotNull(view);
        Assert.Equal(2, view.Count);
        var audit = db.Set<ReviewAudit>().Where(x => x.CaseId == id);
        Assert.True(await audit.AnyAsync(x => x.Action == "View"));
        int before = await audit.CountAsync();

        var check = await flow.Review(Staff, issuer, id, token, ReviewAction.Check);
        Assert.NotNull(check);
        Assert.Null(check.Image);
        Assert.Null(await flow.Review(Staff, issuer, id, token, (ReviewAction)999));
        Assert.Null(await flow.Review(Staff, issuer, id, token, ReviewAction.Approve, confirmed: false));

        Assert.Equal(before, await audit.CountAsync());
        var item = await flow.Cases.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(Outcome.Pending, item.State);
        Assert.Equal(token, item.Claim);
    }

    [Fact]
    public async Task Should_AuditEachReviewStepAndReleaseOnExit_When_ReviewerWorksACase()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        string reviewer = $"rev-{Guid.NewGuid():N}";
        string outsider = $"out-{Guid.NewGuid():N}";
        Assert.Null(await flow.Review(reviewer, issuer, Guid.NewGuid(), null, ReviewAction.Claim));
        await flow.Permission("admin", reviewer, true);
        var id = await Submit(flow);

        Assert.Null(await flow.Review(outsider, issuer, id, null, ReviewAction.Claim));
        Assert.Null(await flow.Review(reviewer, issuer, Guid.NewGuid(), null, ReviewAction.Claim));
        var claimed = (await flow.Review(reviewer, issuer, id, null, ReviewAction.Claim))!;
        Guid token = claimed.Item.Claim!.Value;
        Assert.Equal(("member", (int?)null), (claimed.Subject, claimed.Locality));
        clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(clock.GetUtcNow().AddMinutes(15),
            (await flow.Review(reviewer, issuer, id, token, ReviewAction.Renew))!.Item.Until);
        Assert.Equal(new byte[] { 2 }, (await flow.Review(reviewer, issuer, id, token, ReviewAction.Read, position: 1))!.Image);
        var missing = await flow.Review(reviewer, issuer, id, token, ReviewAction.Read, position: 9);
        Assert.NotNull(missing);
        Assert.Null(missing.Image);
        var exited = (await flow.Review(reviewer, issuer, id, token, ReviewAction.Exit))!.Item;
        Assert.Equal((null, null, null), (exited.Reviewer, exited.Claim, exited.Until));
        Assert.Null(await flow.Review(reviewer, issuer, id, token, ReviewAction.Read));
        var next = (await flow.Review(reviewer, issuer, id, null, ReviewAction.Claim))!.Item.Claim;
        Assert.NotNull(await flow.Review(reviewer, issuer, id, next, ReviewAction.Reject, "Document expired"));

        await using var check = database.Open();
        Assert.Equal(["Claim", "Renew", "Read page 1", "Read page 9", "Exit", "Denied Read", "Claim", "Rejected"],
            await check.Set<ReviewAudit>().Where(a => a.CaseId == id && a.Actor == reviewer)
                .OrderBy(a => a.Id).Select(a => a.Action).ToArrayAsync());
        Assert.Equal(["Denied Claim", "Unknown case"],
            await check.Set<ReviewAudit>().Where(a => a.CaseId == null && a.Actor == reviewer)
                .OrderBy(a => a.Id).Select(a => a.Action).ToArrayAsync());
        Assert.Equal(["Denied Claim"],
            await check.Set<ReviewAudit>().Where(a => a.Actor == outsider).Select(a => a.Action).ToArrayAsync());
        var item = await check.Set<VerificationCase>().SingleAsync(x => x.Id == id);
        Assert.Equal((Outcome.Rejected, "Document expired", (string?)null), (item.State, item.Reason, item.Note));
        Assert.Null(await flow.Review(reviewer, issuer, id, next, ReviewAction.Renew));
    }

    [Fact]
    public async Task Should_TrimBeforeEnforcingRejectionLimit_When_ReviewerSelectsOther()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        var id = await Submit(flow);
        var token = await Claim(flow, id);
        string note = new('x', 240);

        Assert.Null(await flow.Review(Staff, issuer, id, token, ReviewAction.Reject, "Other", note + "x"));
        Assert.Equal(2, await db.Set<EvidencePage>().CountAsync(p => p.CaseId == id));
        Assert.NotNull(await flow.Review(Staff, issuer, id, token, ReviewAction.Reject, "Other", $" {note} "));

        await using var check = database.Open();
        var item = await Flow(check).Cases.SingleAsync(x => x.Id == id);
        Assert.Equal(Outcome.Rejected, item.State);
        Assert.Equal(note, item.Note);
        Assert.False(await check.Set<EvidencePage>().AnyAsync(p => p.CaseId == id));
    }

    [Fact]
    public async Task WeekendAgeingRejectionAndResubmission()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        var id = await Submit(flow);
        clock.Advance(TimeSpan.FromHours(48));
        await flow.CheckWaiting();
        Assert.Single(await flow.Feed(owner).ToListAsync());
        clock.Advance(TimeSpan.FromSeconds(1));
        await flow.CheckWaiting();
        await flow.CheckWaiting();
        Assert.Equal(1, await flow.Feed(owner).CountAsync(x => !x.Seen));
        var token = await Claim(flow, id);
        Assert.Null(await flow.Review(Staff, issuer, id, token, ReviewAction.Reject, "Other", " "));
        Assert.Null(await flow.Review(Staff, issuer, id, token, ReviewAction.Reject, "bogus"));
        Assert.NotNull(await flow.Review(Staff, issuer, id, token, ReviewAction.Reject, "Other", "Try again"));
        var fresh = await Submit(flow);
        await flow.CheckWaiting();
        var current = Assert.Single((await flow.Queue(Staff, issuer))!);
        Assert.True(current.Repeat);
        Assert.Equal(fresh, current.Id);
        Assert.Equal(clock.GetUtcNow(), current.Received);
        Assert.Equal(2, await flow.Feed(owner).CountAsync(x => !x.Seen));
        Assert.Equal("Try again", (await flow.Cases.SingleAsync(x => x.Id == id)).Note);
    }

    [Fact]
    public async Task MoveDuringReviewAndProtectApprovedName()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        var identity = await Submit(flow);
        var first = await Submit(flow, CheckType.Address);
        var grant = clock.GetUtcNow();
        Assert.NotNull(await flow.Review(Staff, issuer, first, await Claim(flow, first), ReviewAction.Approve, confirmed: true));
        Assert.True(await flow.Residence(owner, 2, true, null, grant));
        Assert.False(await flow.CorrectName(owner, () => throw new InvalidOperationException()));
        var second = await Submit(flow, CheckType.Address);
        var stale = await Claim(flow, second);
        Assert.True(await flow.Residence(owner, 3, true, second, grant));
        Assert.Null(await flow.Review(Staff, issuer, second, stale, ReviewAction.Approve, confirmed: true));
        var p = await db.Profiles.SingleAsync(x => x.Id == owner);
        Assert.True(p.PreviousAddress);
        Assert.Contains("Verified (previous address)", p.Trust.ToString());
        Assert.Equal(grant, p.AddressApproved);
        Assert.Equal(1, p.LocalityId);
        Assert.Equal(3, p.ResidentialLocalityId);
        Assert.Equal(identity, Assert.Single((await flow.Queue(Staff, issuer))!).Id);
        clock.Advance(TimeSpan.FromDays(1));
        Assert.Null(await flow.Submit(owner, CheckType.Address, 3, [[1]], () => Task.FromResult(true)));
        var third = await flow.Cases.SingleAsync(x => x.OwnerId == owner && x.Kind == CheckType.Address && x.State == Outcome.Pending);
        foreach (var id in new[] { third.Id, identity })
            Assert.NotNull(await flow.Review(Staff, issuer, id, await Claim(flow, id), ReviewAction.Approve, confirmed: true));
        var updated = await db.Profiles.SingleAsync(x => x.Id == owner);
        Assert.False(updated.PreviousAddress);
        Assert.Contains("Identity verified", updated.Trust.ToString());
        Assert.Contains("Address verified", updated.Trust.ToString());
        Assert.Equal(clock.GetUtcNow(), updated.AddressApproved);
        Assert.Equal(updated.AddressApproved, updated.IdentityApproved);
    }

    [Fact]
    public async Task AuditFailureRollsBackPurgeAndCompetingDecisionsCommitOnce()
    {
        await using var db = database.Open();
        await using var other = database.Open();
        var flow = await Start(db);
        var id = await Submit(flow);
        var token = await Claim(flow, id);
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailAudit ON ReviewAudit AFTER INSERT AS THROW 51001, 'Synthetic failure', 1;");
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => flow.Review(Staff, issuer, id, token, ReviewAction.Read));
            await Assert.ThrowsAsync<DbUpdateException>(() => flow.Review(Staff, issuer, id, token, ReviewAction.Approve, confirmed: true));
            Assert.Equal(2, await other.Set<EvidencePage>().CountAsync(x => x.CaseId == id));
            Assert.Equal(Outcome.Pending, (await other.Set<VerificationCase>().SingleAsync(x => x.Id == id)).State);
        }
        finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailAudit"); }
        var decisions = await Task.WhenAll(flow.Review(Staff, issuer, id, token, ReviewAction.Approve, confirmed: true),
            Flow(other).Review(Staff, issuer, id, token, ReviewAction.Reject, "Document expired"));
        Assert.Single(decisions, x => x != null);
        Assert.False(await db.Set<EvidencePage>().AnyAsync(x => x.CaseId == id));
        Assert.Equal(1, await flow.Feed(owner).CountAsync(x => !x.Seen));
    }

    [Fact]
    public async Task UpgradeDiscoveryProfiles()
    {
        await using var db = database.Open("UpgradeM4");
        await db.Database.MigrateAsync("20261215161232_DiscoverListings");
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO Profiles (Id, Issuer, Subject, ProfileName, IsPrivate, IsVerified, LocalityId, LocationPromptDismissed)
            VALUES ({owner}, {issuer}, 'test', 'Test', 1, 1, 42, 1)
            """);
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.MigrateAsync());
        await db.Database.ExecuteSqlRawAsync("UPDATE Profiles SET IsVerified=0");
        await db.Database.MigrateAsync();
        var p = await db.Profiles.SingleAsync();
        Assert.Null(p.ResidentialLocalityId);
        Assert.True(p.LocationPromptDismissed);
        Assert.Equal(42, p.LocalityId);
        Assert.Null(p.IdentityApproved);
        Assert.Null(p.AddressApproved);
    }

    [Fact]
    public async Task DisplayedOnly()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        var profile = await db.Profiles.SingleAsync(x => x.Id == owner);
        for (int i = 0; i < 23; i++)
            db.Add(new ActivityEntry { OwnerId = owner, Event = Notice.Moved, At = clock.GetUtcNow() });
        await db.SaveChangesAsync();
        var model = new Pages.ActivityModel(new SharingProfiles(db), flow, new RequestWorkflow(db, clock),
            new ExchangeWorkflow(db, clock), new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider())
        {
            PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new(new System.Security.Claims.ClaimsIdentity([
                        new("iss", issuer), new("sub", profile.Subject), new("member", "true"), new("email_verified", "true")
                    ], "test"))
                }
            }
        };
        await model.OnGetAsync(null, default);
        Assert.Equal(20, model.Entries.Count);
        Assert.True(model.More);
        Assert.Equal(23, await flow.Feed(owner).CountAsync(x => !x.Seen));
        db.Add(new ActivityEntry { OwnerId = owner, Event = Notice.Moved, At = clock.GetUtcNow() });
        await db.SaveChangesAsync();
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestResult>(await model.OnPostAsync("invalid", default));
        await model.OnPostAsync(model.Receipt, default);
        await model.OnPostAsync(model.Receipt, default);
        Assert.Equal(4, await flow.Feed(owner).CountAsync(x => !x.Seen));
        Assert.False((await flow.Feed(owner).AsNoTracking().FirstAsync()).Seen);
        await model.OnGetAsync(model.Entries.Last().Id, default);
        Assert.Equal(3, model.Entries.Count);
    }

    [Fact]
    public async Task FailedPurgeRollsBackNameAndBothCases()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        var id = await Submit(flow);
        await Submit(flow, CheckType.Address);
        var token = await Claim(flow, id);
        Assert.False(await flow.CorrectName(owner, () => Task.FromResult(false)));
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailPurge ON EvidencePage AFTER DELETE AS THROW 51002, 'Synthetic failure', 1;");
        async Task<bool> Change() => await db.Profiles.Where(p => p.Id == owner)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.IsPrivate, false)) == 1;
        try
        {
            await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => flow.CorrectName(owner, Change));
        }
        finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailPurge"); }
        await using var restarted = database.Open();
        var retry = Flow(restarted);
        Assert.True((await restarted.Profiles.SingleAsync(x => x.Id == owner)).IsPrivate);
        Assert.Equal(2, (await retry.Queue(Staff, issuer))!.Count);
        Assert.Equal(2, (await retry.Review(Staff, issuer, id, token, ReviewAction.View))!.Count);
        Assert.True(await retry.CorrectName(owner, () => Task.FromResult(true)));
        Assert.Null(await retry.Review(Staff, issuer, id, token, ReviewAction.Approve, confirmed: true));
        Assert.Equal(2, await retry.Feed(owner).CountAsync(x => x.Event == Notice.Withdrawn));
        Assert.Empty(await retry.Cases.Where(x => x.OwnerId == owner && x.State != Outcome.Withdrawn).ToListAsync());
    }

    [Fact]
    public async Task OnlyRenderedPagesSurviveAnUpload()
    {
        using var bitmap = new SkiaSharp.SKBitmap(60, 40);
        bitmap.Erase(SkiaSharp.SKColors.Green);
        using var png = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        using var jpg = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90);
        using var pdf = new MemoryStream();
        using (var doc = SkiaSharp.SKDocument.CreatePdf(pdf))
        {
            doc.BeginPage(100, 100).Clear(SkiaSharp.SKColors.Red);
            doc.EndPage();
            doc.Close();
        }
        FormFileCollection files = [];
        foreach (var bytes in new[] { png.ToArray(), jpg.ToArray(), pdf.ToArray() })
            files.Add(new FormFile(new MemoryStream(bytes), 0, bytes.Length, "files", "test"));
        var result = await Evidence.Render(files, default);
        Assert.Equal(3, result.Count);
        Assert.All(result, bytes => Assert.True(bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 })));
    }

    [Fact]
    public async Task CameraOrientationIsAppliedBeforeExifIsDropped()
    {
        // 60x40 landscape pixels, red along the top edge, tagged "rotate 90 degrees clockwise to view".
        using var bitmap = new SkiaSharp.SKBitmap(60, 40);
        bitmap.Erase(SkiaSharp.SKColors.Green);
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
            canvas.DrawRect(0, 0, 60, 10, new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.Red });
        using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 95);
        var jpeg = WithExifOrientation(encoded.ToArray(), 6);
        var result = await Evidence.Render(new FormFileCollection { new FormFile(new MemoryStream(jpeg), 0, jpeg.Length, "files", "photo.jpg") }, default);

        using var page = SkiaSharp.SKBitmap.Decode(Assert.Single(result));
        Assert.Equal((40, 60), (page.Width, page.Height));
        Assert.True(page.GetPixel(37, 30).Red > 200, "top edge should now be on the right");
        Assert.True(page.GetPixel(2, 30).Red < 80, "left edge should be the green body");
    }

    private static byte[] WithExifOrientation(byte[] jpeg, ushort orientation)
    {
        // Minimal little-endian TIFF IFD with a single Orientation (0x0112) SHORT entry.
        byte[] exif = [.."Exif\0\0"u8, (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, 1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0,
            (byte)orientation, 0, 0, 0, 0, 0, 0, 0];
        var length = exif.Length + 2;
        return [jpeg[0], jpeg[1], 0xFF, 0xE1, (byte)(length >> 8), (byte)length, ..exif, ..jpeg.AsSpan(2)];
    }

    [Fact]
    public void ApprovalDatesUseTheIrishCalendarDay()
    {
        var lateUtc = new DateTimeOffset(2026, 6, 1, 23, 30, 0, TimeSpan.Zero);
        Assert.Equal("Identity verified · 2 Jun 2026", new Trust(lateUtc, null, false).ToString());
    }

    [Fact]
    public async Task VerificationMigrationCanBeRolledBackAfterApprovalsAndReapplied()
    {
        await using var db = database.Open($"Rollback{Guid.NewGuid():N}");
        try
        {
            await db.Database.MigrateAsync();
            db.Profiles.Add(new SharingProfile { Issuer = issuer, Subject = "member", ProfileName = "Test",
                IsVerified = true, IdentityApproved = clock.GetUtcNow() });
            await db.SaveChangesAsync();
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261215161232_DiscoverListings");
            await migrator.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Should_ShowTheFirstBrokenLimit_When_EvidenceIsRejected()
    {
        static IFormFile FileOf(byte[] bytes) => new FormFile(new MemoryStream(bytes), 0, bytes.Length, "files", "test.png");
        static async Task<string> MessageFor(FormFileCollection files) =>
            (await Assert.ThrowsAsync<InvalidDataException>(() => Evidence.Render(files, default))).Message;
        const string count = "Choose one to three files.";
        const string size = "Each file must be non-empty and at most 10 MB.";
        const string unreadable =
            "Replace the unreadable file. Use JPEG, PNG (up to 32 megapixels) or an unlocked PDF up to 30 pages.";
        IFormFile empty = FileOf([]);
        IFormFile junk = FileOf([0, 1]);

        Assert.Equal(count, await MessageFor([]));
        Assert.Equal(count, await MessageFor([empty, empty, empty, empty]));
        Assert.Equal(size, await MessageFor([empty]));
        Assert.Equal(size, await MessageFor([FileOf(new byte[Evidence.Limit + 1])]));
        Assert.Equal(unreadable, await MessageFor([junk]));
        Assert.Equal(unreadable, await MessageFor([FileOf("%PDF-broken"u8.ToArray())]));
    }

    [Fact]
    public async Task EvidenceLimits()
    {
        static IFormFile FileOf(byte[] bytes) => new FormFile(new MemoryStream(bytes), 0, bytes.Length, "files", "test.png");
        var bad = FileOf([0, 1]);
        foreach (FormFileCollection files in new FormFileCollection[] { [], [bad], [bad,bad,bad,bad],
                     [FileOf(new byte[Evidence.Limit + 1])], [FileOf("%PDF-broken"u8.ToArray())] })
            await Assert.ThrowsAsync<InvalidDataException>(() => Evidence.Render(files, default));
    }

    [Fact]
    public async Task Should_NotHoldProfileLock_When_SubmitChecksSessionFreshness()
    {
        await using var a = database.Open();
        await using var b = database.Open();
        var flow = await Start(a);
        var pendingId = await Submit(flow, CheckType.Identity);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var submitTask = flow.Submit(owner, CheckType.Address, 2, [[1]], async () =>
        {
            entered.SetResult();
            await Task.Delay(TimeSpan.FromMilliseconds(500));
            return true;
        });

        await entered.Task;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var withdrawn = await Flow(b).Withdraw(owner, pendingId);
        var updated = await Flow(b).Residence(owner, 2, false, null, null);
        sw.Stop();

        Assert.True(withdrawn);
        Assert.True(updated);
        Assert.False(submitTask.IsCompleted, $"Concurrent profile operations waited {sw.ElapsedMilliseconds} ms for Submit's freshness check.");
        Assert.True(sw.Elapsed < TimeSpan.FromMilliseconds(400), $"Expected concurrent operations to complete without blocking, took {sw.ElapsedMilliseconds} ms.");
        Assert.Null(await submitTask);
    }

    [Fact]
    public async Task Should_RejectSubmit_When_CorrectNameCommitsDuringSessionFreshnessCheck()
    {
        await using var a = database.Open();
        await using var b = database.Open();
        var flow = await Start(a);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var submitTask = flow.Submit(owner, CheckType.Identity, null, [[1]], async () =>
        {
            entered.SetResult();
            await resume.Task;
            return true;
        });

        await entered.Task;
        Assert.True(await Flow(b).CorrectName(owner, () => Task.FromResult(true)));
        resume.SetResult();

        Assert.Equal("Refresh and try again.", await submitTask);
        Assert.Empty(await b.Set<VerificationCase>().Where(x => x.OwnerId == owner).ToListAsync());
        Assert.Null(await flow.Submit(owner, CheckType.Identity, null, [[1]], () => Task.FromResult(true)));
    }

    [Fact]
    public async Task Should_RejectInvalidSubmitInput_WithoutCheckingSessionFreshness()
    {
        await using var db = database.Open();
        var flow = await Start(db);
        bool checkedSession = false;

        Assert.Equal("Refresh and try again.", await flow.Submit(owner, (CheckType)999, null, [[1]], () =>
        {
            checkedSession = true;
            return Task.FromResult(true);
        }));
        Assert.Equal("Refresh and try again.", await flow.Submit(owner, CheckType.Identity, null, [], () =>
        {
            checkedSession = true;
            return Task.FromResult(true);
        }));
        Assert.False(checkedSession);
    }
}

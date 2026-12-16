using System.Security.Claims;
using MarketConnect.App.Pages;
using MarketConnect.App.Pages.Listings;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0060")]
public sealed class ModerationTests(ProfileDatabase database) : IClassFixture<ProfileDatabase>
{
    private static readonly Locality Maynooth = Localities.Find("Maynooth")!;
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero));
    private readonly string issuer = $"https://{Guid.NewGuid():N}.example.test";

    private static ClaimsPrincipal MemberPrincipal(string iss, string sub) => new(new ClaimsIdentity(
    [
        new Claim("iss", iss), new Claim("sub", sub), new Claim("member", "true"), new Claim("email_verified", "true")
    ], "test"));

    [Fact, Trait("AC", "AC-8"), Trait("AC", "AC-11")]
    public async Task UpgradeFromM4PreservesProfilesListingsAndVerificationActivity()
    {
        var catalog = $"UpgradeM5_{Guid.NewGuid():N}";
        await using var db = database.Open(catalog);
        await db.Database.MigrateAsync("20261216094033_MemberVerification");

        var ownerId = Guid.NewGuid();
        var listingId = Guid.NewGuid();
        var verificationCaseId = Guid.NewGuid();
        var now = clock.GetUtcNow();

        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO Profiles (Id, Issuer, Subject, ProfileName, IsPrivate, IsVerified, LocalityId, LocationPromptDismissed, PreviousAddress, ResidenceLocked)
            VALUES ({ownerId}, {issuer}, 'owner', 'Dara', 1, 0, {Maynooth.Id}, 0, 0, 0);

            INSERT INTO Listings (Id, OwnerId, Kind, Title, Description, PickupId, Paused, Version)
            VALUES ({listingId}, {ownerId}, 0, 'Cordless Drill', 'Works well', {Maynooth.Id}, 0, {Guid.NewGuid()});

            INSERT INTO ActivityEntry (OwnerId, CaseId, Kind, Event, At, Seen)
            VALUES ({ownerId}, {verificationCaseId}, 0, 2, {now}, 0);
            """);

        await db.Database.MigrateAsync();

        var profile = await db.Profiles.SingleAsync(x => x.Id == ownerId);
        Assert.False(profile.Suspended);
        Assert.Null(profile.SuspensionReason);
        Assert.Null(profile.SuspendedAt);

        var listing = await db.Listings.SingleAsync(x => x.Id == listingId);
        Assert.Equal(ListingModerationStatus.None, listing.ModerationStatus);
        Assert.Null(listing.ModerationReason);
        Assert.False(listing.SuspensionHidden);

        var existingActivity = await db.Set<ActivityEntry>().SingleAsync(x => x.OwnerId == ownerId);
        Assert.Equal(ActivityTarget.Verification, existingActivity.Target);
        Assert.Null(existingActivity.TargetId);
        Assert.Null(existingActivity.Summary);
        Assert.Equal(verificationCaseId, existingActivity.CaseId);

        // Multiple M5 ActivityEntry rows with CaseId = null must insert cleanly without violating IX_ActivityEntry_CaseId_Event.
        db.AddRange(
            new ActivityEntry
            {
                OwnerId = ownerId,
                Target = ActivityTarget.ListingRemoval,
                TargetId = listingId,
                Summary = "Listing removed",
                At = now.AddMinutes(1),
                Seen = false
            },
            new ActivityEntry
            {
                OwnerId = ownerId,
                Target = ActivityTarget.Warning,
                TargetId = Guid.NewGuid(),
                Summary = "Formal warning",
                At = now.AddMinutes(2),
                Seen = false
            });
        await db.SaveChangesAsync();

        Assert.Equal(3, await db.Set<ActivityEntry>().CountAsync(x => x.OwnerId == ownerId));
    }

    [Fact, Trait("AC", "AC-6"), Trait("AC", "AC-9")]
    public async Task DiscoveryExcludesModeratedAndSuspensionHiddenListings()
    {
        await using var db = database.Open();
        var owner = new SharingProfile
        {
            Id = Guid.NewGuid(),
            Issuer = issuer,
            Subject = "sharer",
            ProfileName = "Dara",
            LocalityId = Maynooth.Id
        };
        db.Profiles.Add(owner);

        static Listing Make(SharingProfile owner, string title, ListingModerationStatus modStatus = ListingModerationStatus.None, bool suspensionHidden = false)
        {
            var id = Guid.NewGuid();
            return new Listing
            {
                Id = id,
                Owner = owner,
                OwnerId = owner.Id,
                Kind = OfferKind.Item,
                Title = title,
                Description = "Description",
                PickupId = Maynooth.Id,
                ModerationStatus = modStatus,
                SuspensionHidden = suspensionHidden,
                Photos = [new ListingPhoto { Id = Guid.NewGuid(), OwnerId = owner.Id, ListingId = id, Position = 0, Jpeg = [1, 2, 3] }]
            };
        }

        var visible = Make(owner, "Visible Ladder");
        var softRemoved = Make(owner, "Soft Removed Drill", ListingModerationStatus.SoftRemoved);
        var permRemoved = Make(owner, "Permanently Removed Saw", ListingModerationStatus.ModerationRemoved);
        var suspensionHidden = Make(owner, "Suspension Hidden Mower", suspensionHidden: true);

        db.Listings.AddRange(visible, softRemoved, permRemoved, suspensionHidden);
        await db.SaveChangesAsync();

        var discovery = new Discovery(db, clock);
        var today = discovery.Today;

        Assert.True(visible.IsPubliclyVisible(today));
        Assert.Equal("Available", visible.Status(today));
        Assert.False(softRemoved.IsPubliclyVisible(today));
        Assert.Equal("Needs revision", softRemoved.Status(today));
        Assert.False(permRemoved.IsPubliclyVisible(today));
        Assert.Equal("Removed", permRemoved.Status(today));
        Assert.False(suspensionHidden.IsPubliclyVisible(today));
        Assert.Equal("Hidden", suspensionHidden.Status(today));

        var search = await discovery.SearchAsync(Maynooth, 25, null, null, 0, CancellationToken.None);
        Assert.Contains(search, x => x.Id == visible.Id);
        Assert.DoesNotContain(search, x => x.Id == softRemoved.Id || x.Id == permRemoved.Id || x.Id == suspensionHidden.Id);

        var profileOffers = await discovery.ProfileOffersAsync(owner.Id, CancellationToken.None);
        Assert.Single(profileOffers, x => x.Id == visible.Id);

        // Non-owner cannot view photos of moderated or suspension-hidden listings, while owner still can.
        var visitorPhoto = new PhotoModel(db, discovery, new SharingProfiles(db), clock)
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() }
        };
        Assert.IsType<FileContentResult>(await visitorPhoto.OnGetAsync(visible.Photos[0].Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await visitorPhoto.OnGetAsync(softRemoved.Photos[0].Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await visitorPhoto.OnGetAsync(permRemoved.Photos[0].Id, CancellationToken.None));
        Assert.IsType<NotFoundResult>(await visitorPhoto.OnGetAsync(suspensionHidden.Photos[0].Id, CancellationToken.None));

        var ownerPhoto = new PhotoModel(db, discovery, new SharingProfiles(db), clock)
        {
            PageContext = new PageContext
            {
                HttpContext = new DefaultHttpContext { User = MemberPrincipal(issuer, owner.Subject) }
            }
        };
        Assert.IsType<FileContentResult>(await ownerPhoto.OnGetAsync(softRemoved.Photos[0].Id, CancellationToken.None));
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task FilteredUniqueIndexPreventsDuplicateOpenModerationCases()
    {
        await using var db = database.Open();
        var owner = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "reported", ProfileName = "Reported" };
        db.Profiles.Add(owner);
        await db.SaveChangesAsync();

        var subjectId = Guid.NewGuid();
        var now = clock.GetUtcNow();

        var firstCase = new ModerationCase
        {
            SubjectKind = ReportSubjectKind.Listing,
            SubjectId = subjectId,
            SubjectOwnerId = owner.Id,
            State = ModerationCaseState.Open,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.ModerationCases.Add(firstCase);
        await db.SaveChangesAsync();

        var duplicateOpen = new ModerationCase
        {
            SubjectKind = ReportSubjectKind.Listing,
            SubjectId = subjectId,
            SubjectOwnerId = owner.Id,
            State = ModerationCaseState.Open,
            CreatedAt = now.AddMinutes(1),
            UpdatedAt = now.AddMinutes(1)
        };
        db.ModerationCases.Add(duplicateOpen);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        db.Entry(duplicateOpen).State = EntityState.Detached;
        firstCase.State = ModerationCaseState.Dismissed;
        firstCase.ResolvedAt = now.AddMinutes(2);
        await db.SaveChangesAsync();

        var reopened = new ModerationCase
        {
            SubjectKind = ReportSubjectKind.Listing,
            SubjectId = subjectId,
            SubjectOwnerId = owner.Id,
            State = ModerationCaseState.Open,
            CreatedAt = now.AddMinutes(3),
            UpdatedAt = now.AddMinutes(3)
        };
        db.ModerationCases.Add(reopened);
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.ModerationCases.CountAsync(x => x.SubjectKind == ReportSubjectKind.Listing && x.SubjectId == subjectId));
    }

    [Fact, Trait("AC", "AC-8")]
    public void ModerationOptionsDefaultToSevenYearRetention()
    {
        var options = new ModerationOptions();
        Assert.Equal(7, options.CaseRetentionYears);
        Assert.Equal(7, options.SuspensionRetentionYears);
        Assert.False(string.IsNullOrWhiteSpace(options.SupportContactUrl));
    }

    [Fact, Trait("AC", "AC-12"), Trait("AC", "AC-8")]
    public async Task ModeratorGrantLifecycleIsolationClaimReleaseAndAuditRollback()
    {
        await using var db = database.Open();
        var modFlow = new ModerationWorkflow(db, clock);
        var verifyFlow = new VerificationWorkflow(db, clock);

        string staffId = $"mod-{Guid.NewGuid():N}";
        string reviewerId = $"rev-{Guid.NewGuid():N}";
        string adminId = $"sysadmin-{Guid.NewGuid():N}";

        // Default: nobody has Moderator grant.
        Assert.False(await modFlow.IsModeratorAsync(adminId));
        Assert.False(await modFlow.IsModeratorAsync(staffId));
        Assert.False(await modFlow.IsModeratorAsync("  "));

        // Granting Verification Reviewer does NOT grant Moderator.
        Assert.True(await verifyFlow.Permission(adminId, reviewerId, true));
        Assert.False(await modFlow.IsModeratorAsync(reviewerId));

        // Self-assignment is denied and audited.
        Assert.False(await modFlow.PermissionAsync(adminId, adminId, true));
        Assert.True(await db.ModerationAudits.AnyAsync(x => x.Actor == adminId && x.Action == "Denied self assignment"));

        // Granting Moderator does NOT grant Verification Reviewer.
        Assert.True(await modFlow.PermissionAsync(adminId, staffId, true));
        Assert.True(await modFlow.IsModeratorAsync(staffId));
        Assert.Null(await verifyFlow.Queue(staffId, issuer));
        Assert.True(await db.ModerationAudits.AnyAsync(x => x.Actor == adminId && x.Action == "Grant Moderator" && x.Detail == staffId));

        // Revoking Moderator removes the grant, releases any active ModerationCase claims held by staffId, and audits.
        var owner = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "claimed-owner", ProfileName = "Owner" };
        db.Profiles.Add(owner);
        var now = clock.GetUtcNow();
        var claimedCase = new ModerationCase
        {
            SubjectKind = ReportSubjectKind.Listing,
            SubjectId = Guid.NewGuid(),
            SubjectOwnerId = owner.Id,
            State = ModerationCaseState.Open,
            CreatedAt = now,
            UpdatedAt = now,
            ClaimedBy = staffId,
            ClaimToken = Guid.NewGuid(),
            ClaimUntil = now.AddMinutes(15)
        };
        db.ModerationCases.Add(claimedCase);
        await db.SaveChangesAsync();

        Assert.True(await modFlow.PermissionAsync(adminId, staffId, false));
        Assert.False(await modFlow.IsModeratorAsync(staffId));
        var released = await db.ModerationCases.AsNoTracking().SingleAsync(x => x.Id == claimedCase.Id);
        Assert.Null(released.ClaimedBy);
        Assert.Null(released.ClaimToken);
        Assert.Null(released.ClaimUntil);
        Assert.True(await db.ModerationAudits.AnyAsync(x => x.Actor == adminId && x.Action == "Revoke Moderator" && x.Detail == staffId));

        // Durable audit rollback: failure writing ModerationAudits rolls back grant insertion.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailModerationAudit ON ModerationAudits AFTER INSERT AS
            THROW 51000, 'Simulated moderation audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() => modFlow.PermissionAsync(adminId, staffId, true));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailModerationAudit");
        }

        Assert.False(await modFlow.IsModeratorAsync(staffId));
    }

    [Fact, Trait("AC", "AC-1"), Trait("AC", "AC-2")]
    public async Task ReportSubmissionValidatesInputsBlocksSelfAndSuspendedAndGroupsRepeats()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "sharer-r", ProfileName = "Dara" };
        var reporter1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep1", ProfileName = "Aoife" };
        var reporter2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep2", ProfileName = "Niamh" };
        var suspended = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "susp", ProfileName = "Suspended", Suspended = true };
        db.Profiles.AddRange(sharer, reporter1, reporter2, suspended);

        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Item,
            Title = "Faulty Kettle",
            Description = "Has a frayed cord",
            PickupId = Maynooth.Id
        };
        var removedListing = new Listing
        {
            Id = Guid.NewGuid(),
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Item,
            Title = "Removed Saw",
            Description = "Unsafe",
            PickupId = Maynooth.Id,
            ModerationStatus = ListingModerationStatus.ModerationRemoved
        };
        db.Listings.AddRange(listing, removedListing);
        await db.SaveChangesAsync();

        // Validation and authorization failures
        Assert.False((await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Conversation, Guid.NewGuid(), ReportReason.HarassmentOrAbuse, null)).Accepted);
        Assert.False((await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Listing, listing.Id, (ReportReason)999, null)).Accepted);
        Assert.False((await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Other, "   ")).Accepted);
        Assert.False((await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, new string('x', 1001))).Accepted);
        Assert.True((await flow.SubmitReportAsync(sharer.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, null)).Forbidden);
        Assert.True((await flow.SubmitReportAsync(sharer.Id, ReportSubjectKind.Profile, sharer.Id, ReportReason.Misleading, null)).Forbidden);
        Assert.True((await flow.SubmitReportAsync(suspended.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, null)).Forbidden);
        Assert.False((await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Listing, removedListing.Id, ReportReason.UnsafeOrProhibited, null)).Accepted);
        Assert.False((await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Profile, Guid.NewGuid(), ReportReason.SpamOrScam, null)).Accepted);

        // First listing report creates one Open Unassigned case + audit
        var first = await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.UnsafeOrProhibited, "Exposed wires");
        Assert.True(first.Accepted);
        Assert.NotNull(first.CaseId);

        // Repeat report from another Member and from the same Member attach to the same open case
        clock.Advance(TimeSpan.FromMinutes(3));
        var second = await flow.SubmitReportAsync(reporter2.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Other, "Confirmed unsafe");
        var third = await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, null);
        Assert.True(second.Accepted);
        Assert.True(third.Accepted);
        Assert.Equal(first.CaseId, second.CaseId);
        Assert.Equal(first.CaseId, third.CaseId);

        var listingCase = await db.ModerationCases.Include(x => x.Reports).SingleAsync(x => x.Id == first.CaseId);
        Assert.Equal(ModerationCaseState.Open, listingCase.State);
        Assert.Equal(ModerationSeverity.Unassigned, listingCase.Severity);
        Assert.Equal(sharer.Id, listingCase.SubjectOwnerId);
        Assert.Equal(3, listingCase.Reports.Count);

        // Profile reporting + grouping
        var profileFirst = await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Profile, sharer.Id, ReportReason.HarassmentOrAbuse, "Rude messages");
        var profileSecond = await flow.SubmitReportAsync(reporter2.Id, ReportSubjectKind.Profile, sharer.Id, ReportReason.SpamOrScam, null);
        Assert.True(profileFirst.Accepted);
        Assert.Equal(profileFirst.CaseId, profileSecond.CaseId);
        Assert.Equal(2, await db.ModerationReports.CountAsync(x => x.CaseId == profileFirst.CaseId));
        Assert.Equal(5, await db.ModerationAudits.CountAsync(x => x.Action == "Report submitted"));
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task ConcurrentFirstReportsCreateSingleOpenCase()
    {
        await using var db1 = database.Open();
        await using var db2 = database.Open();

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "race-sharer", ProfileName = "Sharer" };
        var r1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "race-r1", ProfileName = "R1" };
        var r2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "race-r2", ProfileName = "R2" };
        db1.Profiles.AddRange(sharer, r1, r2);

        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Item,
            Title = "Race Listing",
            Description = "Concurrent test",
            PickupId = Maynooth.Id
        };
        db1.Listings.Add(listing);
        await db1.SaveChangesAsync();

        var flow1 = new ModerationWorkflow(db1, clock);
        var flow2 = new ModerationWorkflow(db2, clock);
        var results = await Task.WhenAll(
            flow1.SubmitReportAsync(r1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.SpamOrScam, null),
            flow2.SubmitReportAsync(r2.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, "Suspicious"));

        Assert.All(results, r => Assert.True(r.Accepted));
        Assert.Equal(results[0].CaseId, results[1].CaseId);
        Assert.Equal(1, await db1.ModerationCases.CountAsync(x => x.SubjectKind == ReportSubjectKind.Listing && x.SubjectId == listing.Id));
        Assert.Equal(2, await db1.ModerationReports.CountAsync(x => x.CaseId == results[0].CaseId));
    }

    [Fact, Trait("AC", "AC-1")]
    public async Task ReportPageEnforcesSelfReportShowsValidationAndNeutralConfirmation()
    {
        await using var db = database.Open();
        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "page-sharer", ProfileName = "Dara" };
        var reporter = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "page-rep", ProfileName = "Aoife" };
        db.Profiles.AddRange(sharer, reporter);

        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Item,
            Title = "Garden Spade",
            Description = "Sturdy spade",
            PickupId = Maynooth.Id
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        static ReportModel CreatePage(MarketConnectDbContext ctx, TimeProvider time, string iss, string sub)
        {
            DefaultHttpContext http = new() { User = MemberPrincipal(iss, sub) };
            return new ReportModel(ctx, new SharingProfiles(ctx), new ModerationWorkflow(ctx, time))
            {
                PageContext = new PageContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new StubTempData())
            };
        }

        // Invalid kind -> NotFound; self-report -> Forbid
        var selfPage = CreatePage(db, clock, issuer, sharer.Subject);
        Assert.IsType<NotFoundResult>(await selfPage.OnGetAsync("unknown", listing.Id, null, CancellationToken.None));
        Assert.IsType<ForbidResult>(await selfPage.OnGetAsync("listing", listing.Id, null, CancellationToken.None));
        Assert.IsType<ForbidResult>(await selfPage.OnGetAsync("profile", sharer.Id, null, CancellationToken.None));

        // Another Member can open the listing report page
        var reporterPage = CreatePage(db, clock, issuer, reporter.Subject);
        Assert.IsType<PageResult>(await reporterPage.OnGetAsync("listing", listing.Id, "/Listings/Details", CancellationToken.None));
        Assert.Equal("Garden Spade", reporterPage.SubjectLabel);

        // Missing reason / Other without detail shows validation error on PageResult
        reporterPage.Reason = null;
        Assert.IsType<PageResult>(await reporterPage.OnPostAsync("listing", listing.Id, null, CancellationToken.None));
        Assert.NotNull(reporterPage.Error);

        reporterPage.Reason = ReportReason.Other;
        reporterPage.Detail = "";
        Assert.IsType<PageResult>(await reporterPage.OnPostAsync("listing", listing.Id, null, CancellationToken.None));
        Assert.Contains("Other", reporterPage.Error);

        // Valid POST redirects with Submitted = true
        reporterPage.Reason = ReportReason.Misleading;
        reporterPage.Detail = "Wrong location";
        var redirect = Assert.IsType<RedirectToPageResult>(await reporterPage.OnPostAsync("listing", listing.Id, "/discover", CancellationToken.None));
        Assert.True(reporterPage.Submitted);
        Assert.Equal("listing", redirect.RouteValues!["kind"]);

        // Subsequent GET renders neutral confirmation without disclosing case or prior reporters
        Assert.IsType<PageResult>(await reporterPage.OnGetAsync("listing", listing.Id, "/discover", CancellationToken.None));
    }

    private sealed class StubTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}

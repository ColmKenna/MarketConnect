using System.Data.Common;
using System.Security.Claims;
using MarketConnect.App.Pages;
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

        // Revoking again changes nothing, so it is not reported or audited as a revocation.
        Assert.False(await modFlow.PermissionAsync(adminId, staffId, false));
        Assert.Equal(1, await db.ModerationAudits.CountAsync(x => x.Actor == adminId && x.Action == "Revoke Moderator" && x.Detail == staffId));
        Assert.True(await db.ModerationAudits.AnyAsync(x => x.Actor == adminId && x.Action == "Revoke Moderator unchanged" && x.Detail == staffId));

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
        Assert.Equal(3, await db.ModerationAudits.CountAsync(
            x => x.CaseId == first.CaseId && x.Action == "Report submitted"));

        // Profile reporting + grouping
        var profileFirst = await flow.SubmitReportAsync(reporter1.Id, ReportSubjectKind.Profile, sharer.Id, ReportReason.HarassmentOrAbuse, "Rude messages");
        var profileSecond = await flow.SubmitReportAsync(reporter2.Id, ReportSubjectKind.Profile, sharer.Id, ReportReason.SpamOrScam, null);
        Assert.True(profileFirst.Accepted);
        Assert.NotNull(profileFirst.CaseId);
        Assert.Equal(profileFirst.CaseId, profileSecond.CaseId);
        Assert.Equal(2, await db.ModerationReports.CountAsync(x => x.CaseId == profileFirst.CaseId));
        Assert.Equal(2, await db.ModerationAudits.CountAsync(
            x => x.CaseId == profileFirst.CaseId && x.Action == "Report submitted"));
    }

    [Fact]
    public async Task Should_RejectUnknownSubjectsAndOversizedDetails_When_SubmittingReports()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        var reporter = new SharingProfile { Issuer = issuer, Subject = "reporter", ProfileName = "Fiona" };
        var target = new SharingProfile { Issuer = issuer, Subject = "target", ProfileName = "Dara" };
        db.Profiles.AddRange(reporter, target);
        await db.SaveChangesAsync();

        var invalid = await flow.SubmitReportAsync(reporter.Id, (ReportSubjectKind)999, target.Id, ReportReason.Other, null);
        Assert.False(invalid.Accepted);
        Assert.Equal("This subject cannot be reported yet.", invalid.Error);
        string limit = new('a', 1000);
        var excessive = await flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, target.Id, ReportReason.Other, limit + "a");
        Assert.False(excessive.Accepted);
        Assert.Equal("Details must be 1000 characters or fewer.", excessive.Error);
        var valid = await flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, target.Id, ReportReason.Other, $" {limit} ");
        Assert.True(valid.Accepted);
        await using var check = database.Open();
        var report = await check.ModerationReports.SingleAsync(r => r.ReporterProfileId == reporter.Id);
        Assert.Equal(limit, report.Detail);
        Assert.Equal(valid.CaseId, report.CaseId);
    }

    [Fact]
    public async Task Should_LeaveNoCaseOrAudit_When_AllThreeSubmissionAttemptsConflict()
    {
        await using var db = database.Open();
        var reporter = new SharingProfile { Issuer = issuer, Subject = "reporter", ProfileName = "Fiona" };
        var target = new SharingProfile { Issuer = issuer, Subject = "target", ProfileName = "Dara" };
        db.Profiles.AddRange(reporter, target);
        await db.SaveChangesAsync();
        int attempts = 0;
        db.SavingChanges += (_, _) =>
        {
            attempts++;
            throw new DbUpdateConcurrencyException();
        };

        var result = await new ModerationWorkflow(db, clock).SubmitReportAsync(
            reporter.Id, ReportSubjectKind.Profile, target.Id, ReportReason.Misleading, null);

        Assert.Equal(3, attempts);
        Assert.False(result.Accepted);
        Assert.Equal("Could not submit your report right now. Please try again.", result.Error);
        await using var check = database.Open();
        Assert.False(await check.ModerationCases.AnyAsync(c => c.SubjectId == target.Id));
        Assert.False(await check.ModerationReports.AnyAsync(r => r.ReporterProfileId == reporter.Id));
        Assert.False(await check.ModerationAudits.AnyAsync(a => a.TargetProfileId == target.Id));
    }

    [Fact]
    public async Task Should_ReturnExactDenialsInCheckOrderWithoutSideEffects_When_ReportsAreRejected()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        var reporter = new SharingProfile { Issuer = issuer, Subject = $"deny-r-{Guid.NewGuid():N}", ProfileName = "Fiona" };
        var target = new SharingProfile { Issuer = issuer, Subject = $"deny-t-{Guid.NewGuid():N}", ProfileName = "Dara" };
        var suspended = new SharingProfile
        {
            Issuer = issuer, Subject = $"deny-s-{Guid.NewGuid():N}", ProfileName = "Cian", Suspended = true
        };
        db.Profiles.AddRange(reporter, target, suspended);
        var listing = new Listing
        {
            Id = Guid.NewGuid(), Owner = target, OwnerId = target.Id, Kind = OfferKind.Item,
            Title = "Denied Kettle", Description = "Kettle", PickupId = Maynooth.Id
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();
        string tooLong = new('x', 1001);
        const string account = "Your account cannot submit reports right now.";

        // Each case breaks one rule and, where possible, a later one too, to pin which check runs first.
        (Func<Task<ReportSubmissionResult>> Submit, string Error, bool Forbidden)[] cases =
        [
            (() => flow.SubmitReportAsync(reporter.Id, (ReportSubjectKind)999, target.Id, (ReportReason)999, null),
                "This subject cannot be reported yet.", false),
            (() => flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, target.Id, (ReportReason)999, tooLong),
                "Select a valid reason.", false),
            (() => flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, target.Id, ReportReason.Other, "   "),
                "Please explain your report when selecting Other.", false),
            (() => flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, target.Id, ReportReason.Misleading, tooLong),
                "Details must be 1000 characters or fewer.", false),
            (() => flow.SubmitReportAsync(Guid.NewGuid(), ReportSubjectKind.Profile, target.Id, ReportReason.Misleading, null),
                account, true),
            (() => flow.SubmitReportAsync(suspended.Id, ReportSubjectKind.Profile, Guid.NewGuid(), ReportReason.Misleading, null),
                account, true),
            (() => flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, Guid.NewGuid(), ReportReason.Misleading, null),
                "This Member profile could not be found.", false),
            (() => flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Listing, Guid.NewGuid(), ReportReason.Misleading, null),
                "This listing is no longer available to report.", false),
            (() => flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Conversation, Guid.NewGuid(), ReportReason.Misleading, null),
                "This conversation could not be found.", false),
            (() => flow.SubmitReportAsync(target.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, null),
                "You cannot report your own listing or profile.", true)
        ];

        foreach (var (submit, error, forbidden) in cases)
        {
            ReportSubmissionResult result = await submit();
            Assert.Equal(new ReportSubmissionResult(false, error, Forbidden: forbidden), result);
        }

        await using var check = database.Open();
        Guid[] people = [reporter.Id, target.Id, suspended.Id];
        Assert.False(await check.ModerationReports.AnyAsync(r => people.Contains(r.ReporterProfileId)));
        Assert.False(await check.ModerationCases.AnyAsync(c => c.SubjectOwnerId == target.Id));
        Assert.False(await check.ModerationAudits.AnyAsync(a => a.TargetProfileId == target.Id));
    }

    [Fact]
    public async Task Should_RetryAndAttachWithOneAuditEach_When_ACompetingReportCreatesTheCaseFirst()
    {
        await using var db = database.Open();
        var sharer = new SharingProfile { Issuer = issuer, Subject = $"dup-s-{Guid.NewGuid():N}", ProfileName = "Dara" };
        var first = new SharingProfile { Issuer = issuer, Subject = $"dup-a-{Guid.NewGuid():N}", ProfileName = "Aoife" };
        var second = new SharingProfile { Issuer = issuer, Subject = $"dup-b-{Guid.NewGuid():N}", ProfileName = "Niamh" };
        db.Profiles.AddRange(sharer, first, second);
        var listing = new Listing
        {
            Id = Guid.NewGuid(), Owner = sharer, OwnerId = sharer.Id, Kind = OfferKind.Item,
            Title = "Duplicate Kettle", Description = "Kettle", PickupId = Maynooth.Id
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        // The competing report commits a new open case after this submission found none but before it inserts.
        // The filtered unique index then rejects the second case, and the retry attaches to the committed one.
        await using var competingDb = database.Open();
        ReportSubmissionResult? competing = null;
        var competeBeforeSave = new BeforeFirstSaveInterceptor(async () =>
        {
            competing = await new ModerationWorkflow(competingDb, clock)
                .SubmitReportAsync(first.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, null);
            return competing.Accepted;
        });
        await using var reporterDb = new MarketConnectDbContext(
            new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options()).AddInterceptors(competeBeforeSave).Options);

        ReportSubmissionResult result = await new ModerationWorkflow(reporterDb, clock)
            .SubmitReportAsync(second.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.UnsafeOrProhibited, null);

        Assert.True(competeBeforeSave.CompetingActionSucceeded);
        Assert.True(result.Accepted);
        Assert.Equal(competing!.CaseId, result.CaseId);
        await using var check = database.Open();
        var item = await check.ModerationCases.AsNoTracking().Include(x => x.Reports)
            .SingleAsync(x => x.SubjectId == listing.Id);
        Assert.Equal(new HashSet<Guid> { first.Id, second.Id }, item.Reports.Select(r => r.ReporterProfileId).ToHashSet());
        Assert.Equal(2, item.Reports.Count);
        Assert.Equal(2, await check.ModerationAudits.CountAsync(a => a.CaseId == item.Id && a.Action == "Report submitted"));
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

    [Fact, Trait("AC", "AC-1"), Trait("AC", "AC-6")]
    public async Task ReportsAreOnlyAcceptedOnListingsMembersCanSee()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        DateOnly today = new Discovery(db, clock).Today;

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "vis-sharer", ProfileName = "Dara" };
        var suspendedSharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "vis-susp", ProfileName = "Cian", Suspended = true };
        var reporter = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "vis-rep", ProfileName = "Aoife" };
        db.Profiles.AddRange(sharer, suspendedSharer, reporter);

        Listing NewListing(SharingProfile owner, string title) => new()
        {
            Id = Guid.NewGuid(), Owner = owner, OwnerId = owner.Id, Kind = OfferKind.Item,
            Title = title, Description = title, PickupId = Maynooth.Id
        };

        Listing softRemoved = NewListing(sharer, "Soft removed");
        softRemoved.ModerationStatus = ListingModerationStatus.SoftRemoved;
        Listing expired = NewListing(sharer, "Expired");
        expired.SpoilBy = today.AddDays(-1);
        Listing hidden = NewListing(sharer, "Hidden");
        hidden.SuspensionHidden = true;
        Listing ownerSuspended = NewListing(suspendedSharer, "Owner suspended");
        Listing paused = NewListing(sharer, "Paused");
        paused.Paused = true;
        Listing underResubmission = NewListing(sharer, "Under resubmission");
        db.Listings.AddRange(softRemoved, expired, hidden, ownerSuspended, paused, underResubmission);

        // Simulates a resubmission case created after the report's visibility check.
        db.ModerationCases.Add(new ModerationCase
        {
            SubjectKind = ReportSubjectKind.Listing,
            SubjectId = underResubmission.Id,
            SubjectOwnerId = sharer.Id,
            State = ModerationCaseState.PendingResubmissionReview,
            CreatedAt = clock.GetUtcNow(),
            UpdatedAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync();

        foreach (Listing unavailable in new[] { softRemoved, expired, hidden, ownerSuspended, underResubmission })
        {
            ReportSubmissionResult result = await flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Listing, unavailable.Id, ReportReason.Misleading, null);
            Assert.False(result.Accepted, unavailable.Title);
        }

        Assert.False(await db.ModerationReports.AnyAsync(r => r.ReporterProfileId == reporter.Id));
        Assert.Equal(1, await db.ModerationCases.CountAsync(x => x.SubjectOwnerId == sharer.Id || x.SubjectOwnerId == suspendedSharer.Id));

        // Paused listings still show on the Sharer's profile, so they can be reported.
        Assert.True((await flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Listing, paused.Id, ReportReason.Misleading, null)).Accepted);

        // The Report page does not reveal a hidden listing's title.
        DefaultHttpContext http = new() { User = MemberPrincipal(issuer, reporter.Subject) };
        var page = new ReportModel(db, new SharingProfiles(db), new Discovery(db, clock), flow)
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new StubTempData())
        };
        Assert.IsType<NotFoundResult>(await page.OnGetAsync("listing", softRemoved.Id, null, CancellationToken.None));

        // The rejected report does not block the Sharer's resubmission.
        Assert.True(await flow.ResubmitSoftRemovedListingAsync(sharer.Id, softRemoved.Id, today, (l, _) => l.Description = "Revised", []));
    }

    [Fact, Trait("AC", "AC-2")]
    public async Task ReportRetriesWhenModeratorClosesTheCaseMidSubmission()
    {
        await using var db = database.Open();
        await using var modDb = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        var modFlow = new ModerationWorkflow(modDb, clock);

        string mod = "mod-race";
        Assert.True(await flow.PermissionAsync("admin-race", mod, true));

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "mid-sharer", ProfileName = "Dara" };
        var r1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "mid-r1", ProfileName = "Aoife" };
        var r2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "mid-r2", ProfileName = "Niamh" };
        db.Profiles.AddRange(sharer, r1, r2);
        var listing = new Listing
        {
            Id = Guid.NewGuid(), Owner = sharer, OwnerId = sharer.Id, Kind = OfferKind.Item,
            Title = "Race Kettle", Description = "Kettle", PickupId = Maynooth.Id
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        Guid firstCaseId = (await flow.SubmitReportAsync(r1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, null)).CaseId!.Value;
        Guid claimToken = (await modFlow.ClaimCaseAsync(mod, issuer, firstCaseId))!.ClaimToken;

        // The Moderator dismisses the case after the second report has loaded it but before that report saves.
        var dismissBeforeSave = new BeforeFirstSaveInterceptor(() =>
            modFlow.DismissCaseAsync(mod, issuer, firstCaseId, claimToken, "Duplicate"));
        await using var reporterDb = new MarketConnectDbContext(
            new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options()).AddInterceptors(dismissBeforeSave).Options);

        ReportSubmissionResult second = await new ModerationWorkflow(reporterDb, clock)
            .SubmitReportAsync(r2.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.UnsafeOrProhibited, null);

        Assert.True(dismissBeforeSave.CompetingActionSucceeded);
        Assert.True(second.Accepted);
        Assert.NotEqual(firstCaseId, second.CaseId);
        var dismissed = await db.ModerationCases.AsNoTracking().Include(x => x.Reports).SingleAsync(x => x.Id == firstCaseId);
        Assert.Equal(ModerationCaseState.Dismissed, dismissed.State);
        Assert.Single(dismissed.Reports);
        var reopened = await db.ModerationCases.AsNoTracking().Include(x => x.Reports).SingleAsync(x => x.Id == second.CaseId);
        Assert.Equal(ModerationCaseState.Open, reopened.State);
        Assert.Equal(r2.Id, Assert.Single(reopened.Reports).ReporterProfileId);
    }

    [Fact, Trait("AC", "AC-6")]
    public async Task RejectedResubmissionDoesNotSaveTheSharersEdits()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        DateOnly today = new Discovery(db, clock).Today;

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rej-sharer", ProfileName = "Dara" };
        db.Profiles.Add(sharer);
        var listing = new Listing
        {
            Id = Guid.NewGuid(), Owner = sharer, OwnerId = sharer.Id, Kind = OfferKind.Produce,
            Title = "Plums", Description = "Original text", PickupId = Maynooth.Id, Quantity = 1, Unit = "kg",
            SpoilBy = today.AddDays(3), ModerationStatus = ListingModerationStatus.SoftRemoved
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        Assert.False(await flow.ResubmitSoftRemovedListingAsync(sharer.Id, listing.Id, today, (l, _) =>
        {
            l.Description = "Edited text";
            l.SpoilBy = today.AddDays(-1);
        }, []));

        Listing stored = await db.Listings.AsNoTracking().SingleAsync(x => x.Id == listing.Id);
        Assert.Equal("Original text", stored.Description);
        Assert.Equal(today.AddDays(3), stored.SpoilBy);
        Assert.Equal(ListingModerationStatus.SoftRemoved, stored.ModerationStatus);
        Assert.False(await db.ModerationCases.AnyAsync(x => x.SubjectId == listing.Id));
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
            return new ReportModel(ctx, new SharingProfiles(ctx), new Discovery(ctx, time), new ModerationWorkflow(ctx, time))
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

    [Fact, Trait("AC", "AC-3"), Trait("AC", "AC-4"), Trait("AC", "AC-12")]
    public async Task QueueGroupingSelfExclusionClaimRaceAndSeverityReordering()
    {
        await using var db1 = database.Open($"QueueM5_{Guid.NewGuid():N}");
        await db1.Database.MigrateAsync();
        var options = db1.Database.GetConnectionString()!;
        MarketConnectDbContext OpenSecond() =>
            new(new DbContextOptionsBuilder<MarketConnectDbContext>().UseSqlServer(options).Options);
        await using var db2 = OpenSecond();

        var flow1 = new ModerationWorkflow(db1, clock);
        var flow2 = new ModerationWorkflow(db2, clock);

        string admin = "admin-q";
        string mod1 = "mod-q1";
        string mod2 = "mod-q2";
        await flow1.PermissionAsync(admin, mod1, true);
        await flow1.PermissionAsync(admin, mod2, true);

        // Non-moderator (SysAdmin without ModeratorGrant) cannot read queue
        Assert.Null(await flow1.GetQueueAsync(admin, issuer));

        var mod1Profile = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = mod1, ProfileName = "ModOneMember" };
        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "sharer-q", ProfileName = "Dara" };
        var rep1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-q1", ProfileName = "Aoife" };
        var rep2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-q2", ProfileName = "Niamh" };
        db1.Profiles.AddRange(mod1Profile, sharer, rep1, rep2);

        Listing NewListing(SharingProfile owner, string title) => new()
        {
            Id = Guid.NewGuid(),
            Owner = owner,
            OwnerId = owner.Id,
            Kind = OfferKind.Item,
            Title = title,
            Description = "Item",
            PickupId = Maynooth.Id
        };

        var mod1OwnListing = NewListing(mod1Profile, "Mod1 Own Offer");
        var mod1ReportedListing = NewListing(sharer, "Mod1 Reported Offer");
        var listLow = NewListing(sharer, "Low Offer");
        var listUnassignedOld = NewListing(sharer, "Unassigned Old");
        var listUnassignedNew = NewListing(sharer, "Unassigned New");
        var listMedium = NewListing(sharer, "Medium Offer");
        var listHigh = NewListing(sharer, "High Offer");
        var listCritical = NewListing(sharer, "Critical Offer");
        db1.Listings.AddRange(mod1OwnListing, mod1ReportedListing, listLow, listUnassignedOld, listUnassignedNew, listMedium, listHigh, listCritical);
        await db1.SaveChangesAsync();

        // Cases involving mod1 as owner or reporter must be excluded from mod1's queue and claim
        var ownCase = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, mod1OwnListing.Id, ReportReason.Misleading, null);
        var reportedByMod1 = await flow1.SubmitReportAsync(mod1Profile.Id, ReportSubjectKind.Listing, mod1ReportedListing.Id, ReportReason.SpamOrScam, null);

        // Grouped reports on Unassigned Old
        var cUnassignedOld = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listUnassignedOld.Id, ReportReason.Misleading, "First");
        await flow1.SubmitReportAsync(rep2.Id, ReportSubjectKind.Listing, listUnassignedOld.Id, ReportReason.UnsafeOrProhibited, "Second");

        clock.Advance(TimeSpan.FromMinutes(2));
        var cLow = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listLow.Id, ReportReason.SpamOrScam, null);
        clock.Advance(TimeSpan.FromMinutes(2));
        var cUnassignedNew = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listUnassignedNew.Id, ReportReason.Misleading, null);
        clock.Advance(TimeSpan.FromMinutes(2));
        var cMedium = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listMedium.Id, ReportReason.Misleading, null);
        clock.Advance(TimeSpan.FromMinutes(2));
        var cHigh = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listHigh.Id, ReportReason.UnsafeOrProhibited, null);
        clock.Advance(TimeSpan.FromMinutes(2));
        var cCritical = await flow1.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listCritical.Id, ReportReason.UnsafeOrProhibited, null);

        // Self-exclusion checks on mod1
        Assert.Null(await flow1.ClaimCaseAsync(mod1, issuer, ownCase.CaseId!.Value));
        Assert.Null(await flow1.ClaimCaseAsync(mod1, issuer, reportedByMod1.CaseId!.Value));

        // Triage severities and verify automatic queue order: Critical > High > Medium > Unassigned (old, new) > Low
        async Task TriageAsync(Guid caseId, ModerationSeverity sev)
        {
            var claimed = (await flow1.ClaimCaseAsync(mod1, issuer, caseId))!;
            Assert.True(await flow1.AssignSeverityAsync(mod1, issuer, caseId, claimed.ClaimToken, sev));
            Assert.True(await flow1.ReleaseClaimAsync(mod1, issuer, caseId, claimed.ClaimToken));
        }

        await TriageAsync(cLow.CaseId!.Value, ModerationSeverity.Low);
        await TriageAsync(cMedium.CaseId!.Value, ModerationSeverity.Medium);
        await TriageAsync(cHigh.CaseId!.Value, ModerationSeverity.High);
        await TriageAsync(cCritical.CaseId!.Value, ModerationSeverity.Critical);

        var mod1Queue = (await flow1.GetQueueAsync(mod1, issuer))!;
        Assert.DoesNotContain(mod1Queue, x => x.CaseId == ownCase.CaseId || x.CaseId == reportedByMod1.CaseId);
        Assert.Equal(
            [
                cCritical.CaseId!.Value,
                cHigh.CaseId!.Value,
                cMedium.CaseId!.Value,
                cUnassignedOld.CaseId!.Value,
                cUnassignedNew.CaseId!.Value,
                cLow.CaseId!.Value
            ],
            mod1Queue.Select(x => x.CaseId).ToArray());

        var grouped = mod1Queue.Single(x => x.CaseId == cUnassignedOld.CaseId);
        Assert.Equal(2, grouped.ReportCount);
        Assert.Equal(2, grouped.Reasons.Count);
        Assert.Contains("Aoife", grouped.Reporters);
        Assert.Contains("Niamh", grouped.Reporters);

        // Two-Moderator claim race, renewal, expiry and grant revocation
        var claimRace = await Task.WhenAll(
            flow1.ClaimCaseAsync(mod1, issuer, cCritical.CaseId!.Value),
            flow2.ClaimCaseAsync(mod2, issuer, cCritical.CaseId!.Value));
        var winner = Assert.Single(claimRace, x => x != null)!;
        string winningMod = claimRace[0] != null ? mod1 : mod2;
        string losingMod = winningMod == mod1 ? mod2 : mod1;

        Assert.False(await flow1.AssignSeverityAsync(losingMod, issuer, cCritical.CaseId!.Value, winner.ClaimToken, ModerationSeverity.Low));
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.True(await flow1.RenewClaimAsync(winningMod, issuer, cCritical.CaseId!.Value, winner.ClaimToken));
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Null(await flow2.ClaimCaseAsync(losingMod, issuer, cCritical.CaseId!.Value));

        // After 15 minutes from renewal, claim expires and losingMod can claim it
        clock.Advance(TimeSpan.FromMinutes(6));
        var takenOver = await flow2.ClaimCaseAsync(losingMod, issuer, cCritical.CaseId!.Value);
        Assert.NotNull(takenOver);

        // Revoking Moderator grant immediately blocks mutations
        await flow1.PermissionAsync(admin, losingMod, false);
        Assert.False(await flow2.AssignSeverityAsync(losingMod, issuer, cCritical.CaseId!.Value, takenOver!.ClaimToken, ModerationSeverity.Low));
    }

    [Fact, Trait("AC", "AC-5"), Trait("AC", "AC-8")]
    public async Task DismissalRecordsSevenYearHistoryAlertsAllReportersAndRollsBackOnAuditFailure()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);

        string admin = "admin-d";
        string mod = "mod-d";
        await flow.PermissionAsync(admin, mod, true);

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "sharer-d", ProfileName = "Dara" };
        var rep1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-d1", ProfileName = "Aoife" };
        var rep2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-d2", ProfileName = "Niamh" };
        db.Profiles.AddRange(sharer, rep1, rep2);

        var listing = new Listing
        {
            Id = Guid.NewGuid(),
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Item,
            Title = "Clean Lawnchair",
            Description = "Fine chair",
            PickupId = Maynooth.Id
        };
        db.Listings.Add(listing);
        await db.SaveChangesAsync();

        var r1 = await flow.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.SpamOrScam, null);
        await flow.SubmitReportAsync(rep1.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.Misleading, "Repeat");
        await flow.SubmitReportAsync(rep2.Id, ReportSubjectKind.Listing, listing.Id, ReportReason.SpamOrScam, null);

        Guid caseId = r1.CaseId!.Value;
        var claimed = (await flow.ClaimCaseAsync(mod, issuer, caseId))!;

        // Blank dismissal reason is rejected
        Assert.False(await flow.DismissCaseAsync(mod, issuer, caseId, claimed.ClaimToken, "   "));

        // Audit failure rolls back dismissal and alerts
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailDismissAudit ON ModerationAudits AFTER INSERT AS
            THROW 51002, 'Synthetic audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => flow.DismissCaseAsync(mod, issuer, caseId, claimed.ClaimToken, "Frivolous report"));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER FailDismissAudit");
        }

        Assert.Equal(ModerationCaseState.Open, (await db.ModerationCases.AsNoTracking().SingleAsync(x => x.Id == caseId)).State);
        Assert.Equal(0, await db.Set<ActivityEntry>().CountAsync(x => x.Target == ActivityTarget.ReportOutcome && x.TargetId == caseId));

        // Valid dismissal records 7-year RetainUntilUtc and alerts each distinct reporter once
        Assert.True(await flow.DismissCaseAsync(mod, issuer, caseId, claimed.ClaimToken, "Duplicate and no policy breach"));

        var saved = await db.ModerationCases.AsNoTracking().SingleAsync(x => x.Id == caseId);
        Assert.Equal(ModerationCaseState.Dismissed, saved.State);
        Assert.Equal(clock.GetUtcNow().AddYears(7), saved.RetainUntilUtc);

        var alerts = await db.Set<ActivityEntry>().Where(x => x.Target == ActivityTarget.ReportOutcome && x.TargetId == caseId).ToListAsync();
        Assert.Equal(2, alerts.Count);
        Assert.Contains(alerts, a => a.OwnerId == rep1.Id && !a.Seen);
        Assert.Contains(alerts, a => a.OwnerId == rep2.Id && !a.Seen);

        var history = (await flow.GetCaseHistoryAsync(mod))!;
        Assert.Contains(history.Items, h => h.CaseId == caseId && h.State == ModerationCaseState.Dismissed && h.ReportCount == 3 && h.RetainUntilUtc == clock.GetUtcNow().AddYears(7));
    }

    [Fact, Trait("AC", "AC-5")]
    public async Task CaseHistoryIsPagedNewestFirstWithReportCounts()
    {
        // Own catalog, so other tests' resolved cases cannot shift the pages.
        await using var db = database.Open($"HistoryM5_{Guid.NewGuid():N}");
        await db.Database.MigrateAsync();
        var flow = new ModerationWorkflow(db, clock);
        await flow.PermissionAsync("admin-h", "mod-h", true);

        var owner = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "hist-owner", ProfileName = "Dara" };
        var reporter = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "hist-rep", ProfileName = "Aoife" };
        db.Profiles.AddRange(owner, reporter);

        DateTimeOffset newest = new(2099, 1, 1, 0, 0, 0, TimeSpan.Zero);
        List<ModerationCase> cases = Enumerable.Range(0, ModerationWorkflow.HistoryPageSize + 1)
            .Select(i => new ModerationCase
            {
                SubjectKind = ReportSubjectKind.Profile,
                SubjectId = owner.Id,
                SubjectOwnerId = owner.Id,
                State = ModerationCaseState.Dismissed,
                CreatedAt = clock.GetUtcNow(),
                UpdatedAt = clock.GetUtcNow(),
                ResolvedAt = newest.AddMinutes(-i)
            })
            .ToList();
        ModerationCase oldest = cases[^1];
        oldest.Reports.AddRange([
            new ModerationReport { ReporterProfileId = reporter.Id, Reason = ReportReason.SpamOrScam, SubmittedAt = clock.GetUtcNow() },
            new ModerationReport { ReporterProfileId = reporter.Id, Reason = ReportReason.Misleading, SubmittedAt = clock.GetUtcNow() }
        ]);
        db.ModerationCases.AddRange(cases);
        await db.SaveChangesAsync();

        ModerationHistoryPage first = (await flow.GetCaseHistoryAsync("mod-h", page: 0))!;
        Assert.Equal(1, first.Page);
        Assert.True(first.HasMore);
        Assert.Equal(cases.Take(ModerationWorkflow.HistoryPageSize).Select(c => c.Id), first.Items.Select(h => h.CaseId));

        ModerationHistoryPage second = (await flow.GetCaseHistoryAsync("mod-h", page: 2))!;
        Assert.False(second.HasMore);
        ModerationHistoryItem carriedOver = Assert.Single(second.Items);
        Assert.Equal(oldest.Id, carriedOver.CaseId);
        Assert.Equal(2, carriedOver.ReportCount);
        Assert.Equal("Dara", carriedOver.SubjectTitle);

        ModerationHistoryPage beyond = (await flow.GetCaseHistoryAsync("mod-h", page: int.MaxValue))!;
        Assert.Empty(beyond.Items);
        Assert.False(beyond.HasMore);
    }

    [Fact, Trait("AC", "AC-7"), Trait("AC", "AC-11")]
    public async Task WarningActivityDetailShowsTheFullReasonBeyondTheAlertSummaryLimit()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        await flow.PermissionAsync("admin-fw", "mod-fw", true);

        var member = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "fw-member", ProfileName = "Cian" };
        var reporter = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "fw-rep", ProfileName = "Aoife" };
        db.Profiles.AddRange(member, reporter);
        await db.SaveChangesAsync();

        string reason = string.Concat(Enumerable.Repeat("Keep messages respectful. ", 18)).Trim();
        Assert.InRange(reason.Length, 400, ModerationWorkflow.ReasonMaxLength);
        var report = await flow.SubmitReportAsync(reporter.Id, ReportSubjectKind.Profile, member.Id, ReportReason.HarassmentOrAbuse, null);
        var claim = (await flow.ClaimCaseAsync("mod-fw", issuer, report.CaseId!.Value))!;
        Assert.True(await flow.IssueWarningAsync("mod-fw", issuer, report.CaseId.Value, claim.ClaimToken, reason));

        var alert = await db.Set<ActivityEntry>().AsNoTracking().SingleAsync(a => a.OwnerId == member.Id && a.Target == ActivityTarget.Warning);
        Assert.Equal(300, alert.Summary!.Length);

        var page = new ActivityDetailModel(new SharingProfiles(db), new VerificationWorkflow(db, clock), new Discovery(db, clock), db)
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = MemberPrincipal(issuer, member.Subject) } }
        };
        Assert.IsType<PageResult>(await page.OnGetAsync(alert.Id, CancellationToken.None));
        Assert.Equal("Formal warning", page.Heading);
        Assert.Equal($"Formal warning: {reason}", page.Summary);
    }

    [Fact, Trait("AC", "AC-6"), Trait("AC", "AC-8")]
    public async Task UpholdListingPermanentAndSoftRemovalWithEditAndResubmitLoop()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);
        var discovery = new Discovery(db, clock);
        var keys = new EphemeralDataProtectionProvider();

        string admin = "admin-l";
        string mod = "mod-l";
        await flow.PermissionAsync(admin, mod, true);

        var sharer = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "sharer-l", ProfileName = "Dara", LocalityId = Maynooth.Id };
        var rep = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-l", ProfileName = "Aoife" };
        db.Profiles.AddRange(sharer, rep);

        Guid permId = Guid.NewGuid();
        var permListing = new Listing
        {
            Id = permId,
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Produce,
            Title = "Illegal Remedy",
            Description = "Prohibited",
            PickupId = Maynooth.Id,
            Quantity = 1,
            Unit = "kg",
            SpoilBy = new DateOnly(2026, 12, 20)
        };
        Guid softId = Guid.NewGuid();
        var softListing = new Listing
        {
            Id = softId,
            Owner = sharer,
            OwnerId = sharer.Id,
            Kind = OfferKind.Produce,
            Title = "Garden Apples",
            Description = "Call me on 087-0000000",
            PickupId = Maynooth.Id,
            Quantity = 2,
            Unit = "kg",
            SpoilBy = new DateOnly(2026, 12, 20)
        };
        db.Listings.AddRange(permListing, softListing);
        await db.SaveChangesAsync();

        T AsMember<T>(T page, string sub) where T : PageModel
        {
            DefaultHttpContext http = new() { User = MemberPrincipal(issuer, sub) };
            page.PageContext = new PageContext { HttpContext = http };
            page.TempData = new TempDataDictionary(http, new StubTempData());
            return page;
        }

        // 1. Permanent removal
        var permReport = await flow.SubmitReportAsync(rep.Id, ReportSubjectKind.Listing, permId, ReportReason.UnsafeOrProhibited, null);
        var permClaim = (await flow.ClaimCaseAsync(mod, issuer, permReport.CaseId!.Value))!;
        Assert.True(await flow.UpholdListingAsync(mod, issuer, permReport.CaseId.Value, permClaim.ClaimToken, permanent: true, "Prohibited medical item"));

        Assert.DoesNotContain(await discovery.SearchAsync(Maynooth, 25, null, null, 0, CancellationToken.None), x => x.Id == permId);
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == sharer.Id && a.Target == ActivityTarget.ListingRemoval && a.TargetId == permId));
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == rep.Id && a.Target == ActivityTarget.ReportOutcome && a.TargetId == permReport.CaseId));

        // Sharer cannot unpause or edit permanently removed listing; RemovedModel renders read-only notice for owner only
        var mine = AsMember(new MineModel(new SharingProfiles(db), discovery, db, new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), new ListingWorkflow(db, clock)), sharer.Subject);
        await mine.OnPostAsync(permId, permListing.Version, CancellationToken.None);
        Assert.False((await db.Listings.AsNoTracking().SingleAsync(x => x.Id == permId)).Paused);

        var editPerm = AsMember(new EditModel(db, new SharingProfiles(db), discovery, new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), keys, clock, new ReviewWorkflow(db, clock, NullLogger<ReviewWorkflow>.Instance), flow), sharer.Subject);
        var redirectRemoved = Assert.IsType<RedirectToPageResult>(await editPerm.OnGetAsync(permId, OfferKind.Produce, CancellationToken.None));
        Assert.Equal("Removed", redirectRemoved.PageName);
        editPerm.PublicationId = permId;
        editPerm.Kind = OfferKind.Produce;
        Assert.Equal(403, Assert.IsType<StatusCodeResult>(await editPerm.OnPostAsync(permId, "save", [], [], CancellationToken.None)).StatusCode);

        var removedForOther = AsMember(new RemovedModel(db, new SharingProfiles(db), discovery), rep.Subject);
        Assert.IsType<ForbidResult>(await removedForOther.OnGetAsync(permId, CancellationToken.None));
        var removedForOwner = AsMember(new RemovedModel(db, new SharingProfiles(db), discovery), sharer.Subject);
        Assert.IsType<PageResult>(await removedForOwner.OnGetAsync(permId, CancellationToken.None));
        Assert.Equal("Prohibited medical item", removedForOwner.Offer!.ModerationReason);

        // 2. Soft removal -> Sharer edit & resubmit -> Moderator approves resubmission
        var softReport = await flow.SubmitReportAsync(rep.Id, ReportSubjectKind.Listing, softId, ReportReason.Misleading, "Phone number in text");
        var softClaim = (await flow.ClaimCaseAsync(mod, issuer, softReport.CaseId!.Value))!;
        Assert.True(await flow.UpholdListingAsync(mod, issuer, softReport.CaseId.Value, softClaim.ClaimToken, permanent: false, "Remove phone number from description"));

        Assert.DoesNotContain(await discovery.SearchAsync(Maynooth, 25, null, null, 0, CancellationToken.None), x => x.Id == softId);
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == sharer.Id && a.Target == ActivityTarget.ListingResubmit && a.TargetId == softId));
        Assert.Equal("Your report was upheld and the listing was removed.",
            (await db.Set<ActivityEntry>().SingleAsync(a => a.OwnerId == rep.Id && a.TargetId == permReport.CaseId)).Summary);
        Assert.Equal("Your report was upheld and the listing was hidden until the Sharer revises it.",
            (await db.Set<ActivityEntry>().SingleAsync(a => a.OwnerId == rep.Id && a.TargetId == softReport.CaseId)).Summary);

        var editSoft = AsMember(new EditModel(db, new SharingProfiles(db), discovery, new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), keys, clock, new ReviewWorkflow(db, clock, NullLogger<ReviewWorkflow>.Instance), flow), sharer.Subject);
        Assert.IsType<PageResult>(await editSoft.OnGetAsync(softId, OfferKind.Produce, CancellationToken.None));
        Assert.Equal("Remove phone number from description", editSoft.SoftRemovalReason);

        editSoft.Input.Description = "Crisp cooking apples from back garden";
        // First save triggers Visitor preview
        Assert.IsType<PageResult>(await editSoft.OnPostAsync(softId, "save", [], [], CancellationToken.None));
        Assert.NotNull(editSoft.Preview);
        Assert.NotNull(editSoft.Confirmation);

        // Confirm submits resubmission into Moderator queue
        var resubRedirect = Assert.IsType<RedirectToPageResult>(await editSoft.OnPostAsync(softId, "confirm", [], [], CancellationToken.None));
        Assert.Equal("Mine", resubRedirect.PageName);

        // Opening Edit again while awaiting review redirects to Mine
        var editWhilePending = AsMember(new EditModel(db, new SharingProfiles(db), discovery, new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance), keys, clock, new ReviewWorkflow(db, clock, NullLogger<ReviewWorkflow>.Instance), flow), sharer.Subject);
        Assert.Equal("Mine", Assert.IsType<RedirectToPageResult>(await editWhilePending.OnGetAsync(softId, OfferKind.Produce, CancellationToken.None)).PageName);

        // Moderator sees PendingResubmissionReview in queue and approves it
        var queue = (await flow.GetQueueAsync(mod, issuer))!;
        var resubItem = Assert.Single(queue, x => x.SubjectId == softId && x.State == ModerationCaseState.PendingResubmissionReview);
        var resubClaim = (await flow.ClaimCaseAsync(mod, issuer, resubItem.CaseId))!;
        Assert.True(await flow.SuspendMemberAsync("admin", issuer, sharer.Id, null, "Under review", new NoCounterparties()));
        Assert.True(await flow.ReviewResubmissionAsync(mod, issuer, resubItem.CaseId, resubClaim.ClaimToken, approve: true, null));
        Assert.False(await discovery.Current.AnyAsync(x => x.Id == softId));
        var suspension = await db.MemberSuspensions.SingleAsync(s => s.MemberProfileId == sharer.Id);
        Assert.True(await flow.ReinstateMemberAsync("admin", issuer, sharer.Id, suspension.Id, null));

        // Listing is back in Discovery with updated description!
        var restored = await discovery.SearchAsync(Maynooth, 25, null, null, 0, CancellationToken.None);
        Assert.Contains(restored, x => x.Id == softId && x.Description == "Crisp cooking apples from back garden");
        Assert.True(await db.Set<ActivityEntry>().AnyAsync(a => a.OwnerId == sharer.Id && a.Target == ActivityTarget.Listing && a.TargetId == softId));

        // Soft-remove again, resubmit, and reject resubmission -> permanent removal
        var secondReport = await flow.SubmitReportAsync(rep.Id, ReportSubjectKind.Listing, softId, ReportReason.Other, "Still problematic");
        var secondClaim = (await flow.ClaimCaseAsync(mod, issuer, secondReport.CaseId!.Value))!;
        Assert.True(await flow.UpholdListingAsync(mod, issuer, secondReport.CaseId.Value, secondClaim.ClaimToken, permanent: false, "Please clarify"));
        Assert.True(await flow.ResubmitSoftRemovedListingAsync(sharer.Id, softId, discovery.Today, (l, _) => l.Description = "Unchanged bad text", []));
        var secondResub = (await flow.GetQueueAsync(mod, issuer))!.Single(x => x.SubjectId == softId);
        var rejectClaim = (await flow.ClaimCaseAsync(mod, issuer, secondResub.CaseId))!;
        Assert.False(await flow.ReviewResubmissionAsync(mod, issuer, secondResub.CaseId, rejectClaim.ClaimToken, approve: false, ""));
        Assert.True(await flow.ReviewResubmissionAsync(mod, issuer, secondResub.CaseId, rejectClaim.ClaimToken, approve: false, "Failed to fix violation"));
        Assert.Equal(ListingModerationStatus.ModerationRemoved, (await db.Listings.AsNoTracking().SingleAsync(x => x.Id == softId)).ModerationStatus);
    }

    [Fact, Trait("AC", "AC-7"), Trait("AC", "AC-8")]
    public async Task UpholdMemberReportIssuesFormalWarningOrEscalatesToAdministrator()
    {
        await using var db = database.Open();
        var flow = new ModerationWorkflow(db, clock);

        string admin = "admin-m";
        string mod = "mod-m";
        await flow.PermissionAsync(admin, mod, true);

        var member1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "mem-w1", ProfileName = "WarnedMember" };
        var member2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "mem-w2", ProfileName = "EscalatedMember" };
        var rep1 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-w1", ProfileName = "Aoife" };
        var rep2 = new SharingProfile { Id = Guid.NewGuid(), Issuer = issuer, Subject = "rep-w2", ProfileName = "Niamh" };
        db.Profiles.AddRange(member1, member2, rep1, rep2);
        await db.SaveChangesAsync();

        // 1. Formal warning
        var warnCase = await flow.SubmitReportAsync(rep1.Id, ReportSubjectKind.Profile, member1.Id, ReportReason.HarassmentOrAbuse, "Unfriendly tone");
        await flow.SubmitReportAsync(rep2.Id, ReportSubjectKind.Profile, member1.Id, ReportReason.HarassmentOrAbuse, "Second report");
        var warnClaim = (await flow.ClaimCaseAsync(mod, issuer, warnCase.CaseId!.Value))!;
        Assert.False(await flow.IssueWarningAsync(mod, issuer, warnCase.CaseId.Value, warnClaim.ClaimToken, ""));
        Assert.True(await flow.IssueWarningAsync(mod, issuer, warnCase.CaseId.Value, warnClaim.ClaimToken, "Keep community interactions respectful"));

        var warning = await db.ModerationWarnings.SingleAsync(x => x.CaseId == warnCase.CaseId.Value);
        Assert.Equal(member1.Id, warning.MemberProfileId);
        Assert.Equal(clock.GetUtcNow().AddYears(7), warning.RetainUntilUtc);

        var memberAlert = await db.Set<ActivityEntry>().SingleAsync(a => a.OwnerId == member1.Id && a.Target == ActivityTarget.Warning);
        Assert.Contains("Keep community interactions respectful", memberAlert.Summary);

        var reporterAlerts = await db.Set<ActivityEntry>().Where(a => a.Target == ActivityTarget.ReportOutcome && a.TargetId == warnCase.CaseId).ToListAsync();
        Assert.Equal(2, reporterAlerts.Count);
        Assert.All(reporterAlerts, a =>
        {
            Assert.Equal("Your report was upheld and action was taken.", a.Summary);
            Assert.DoesNotContain("warning", a.Summary, StringComparison.OrdinalIgnoreCase);
        });

        // 2. Escalation to Administrator
        var escCase = await flow.SubmitReportAsync(rep1.Id, ReportSubjectKind.Profile, member2.Id, ReportReason.HarassmentOrAbuse, "Severe threats");
        var escClaim = (await flow.ClaimCaseAsync(mod, issuer, escCase.CaseId!.Value))!;
        Assert.False(await flow.EscalateCaseAsync(mod, issuer, escCase.CaseId.Value, escClaim.ClaimToken, "  "));
        Assert.True(await flow.EscalateCaseAsync(mod, issuer, escCase.CaseId.Value, escClaim.ClaimToken, "Recommend immediate account suspension"));

        var escalated = await db.ModerationCases.AsNoTracking().SingleAsync(x => x.Id == escCase.CaseId.Value);
        Assert.Equal(ModerationCaseState.Escalated, escalated.State);
        Assert.Null(escalated.ClaimToken);
        Assert.DoesNotContain((await flow.GetQueueAsync(mod, issuer))!, q => q.CaseId == escCase.CaseId.Value);
        // Reporters are NOT alerted prematurely before SysAdmin finalises the escalation
        Assert.False(await db.Set<ActivityEntry>().AnyAsync(a => a.Target == ActivityTarget.ReportOutcome && a.TargetId == escCase.CaseId.Value));
    }

    [Fact]
    public async Task Should_NotSelectOrOverwritePhotoJpegBytes_When_ResubmittingSoftRemovedListing()
    {
        string subject = $"resubmit-meta-{Guid.NewGuid():N}";
        byte[] jpeg1 = [11, 22, 33, 44];
        byte[] jpeg2 = [55, 66, 77, 88];
        byte[] jpegDraft = [99, 100, 101, 102];
        Guid listingId, photo1Id, photo2Id, draftId;

        await using (var seed = database.Open())
        {
            var owner = new SharingProfile
            {
                Id = Guid.NewGuid(),
                Issuer = issuer,
                Subject = subject,
                ProfileName = "Dara",
                LocalityId = Maynooth.Id
            };
            var listing = new Listing
            {
                Id = Guid.NewGuid(),
                Owner = owner,
                OwnerId = owner.Id,
                Kind = OfferKind.Item,
                Title = "Cordless Drill",
                Description = "Call me for details",
                PickupId = Maynooth.Id,
                ModerationStatus = ListingModerationStatus.SoftRemoved,
                ModerationReason = "Remove contact invitation"
            };
            var photo1 = new ListingPhoto { OwnerId = owner.Id, Listing = listing, Position = 0, Jpeg = jpeg1 };
            var photo2 = new ListingPhoto { OwnerId = owner.Id, Listing = listing, Position = 1, Jpeg = jpeg2 };
            var draft = new ListingPhoto { OwnerId = owner.Id, Expires = clock.GetUtcNow().AddHours(2), Jpeg = jpegDraft };
            seed.Profiles.Add(owner);
            seed.Listings.Add(listing);
            seed.ListingPhotos.AddRange(photo1, photo2, draft);
            await seed.SaveChangesAsync();
            listingId = listing.Id;
            photo1Id = photo1.Id;
            photo2Id = photo2.Id;
            draftId = draft.Id;
        }

        var recorder = new SqlRecorder();
        await using (var db = new MarketConnectDbContext(
            new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options()).AddInterceptors(recorder).Options))
        {
            var http = new DefaultHttpContext { User = MemberPrincipal(issuer, subject) };
            var page = new EditModel(
                db,
                new SharingProfiles(db),
                new Discovery(db, clock),
                new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance),
                new EphemeralDataProtectionProvider(),
                clock,
                new ReviewWorkflow(db, clock, NullLogger<ReviewWorkflow>.Instance),
                new ModerationWorkflow(db, clock))
            {
                PageContext = new PageContext { HttpContext = http },
                TempData = new TempDataDictionary(http, new StubTempData())
            };

            Assert.IsType<PageResult>(await page.OnGetAsync(listingId, OfferKind.Item, default));
            recorder.Commands.Clear();

            page.Input.Description = "Battery included, good condition";
            page.Input.PhotoIds = [draftId, photo2Id];

            Assert.IsType<PageResult>(await page.OnPostAsync(listingId, "save", [], [], default));
            Assert.NotNull(page.Preview);
            Assert.NotEmpty(recorder.Commands);
            Assert.DoesNotContain(recorder.Commands, sql => sql.Contains("[Jpeg]", StringComparison.OrdinalIgnoreCase));

            recorder.Commands.Clear();
            var result = Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(listingId, "confirm", [], [], default));
            Assert.Equal("Mine", result.PageName);
            Assert.Equal("Listing resubmitted for Moderator review.", page.TempData["Notice"]);
            Assert.NotEmpty(recorder.Commands);
            Assert.DoesNotContain(recorder.Commands, sql => sql.Contains("[Jpeg]", StringComparison.OrdinalIgnoreCase));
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

            var listing = await check.Listings.AsNoTracking().SingleAsync(l => l.Id == listingId);
            Assert.Equal("Battery included, good condition", listing.Description);
            Assert.Equal(ListingModerationStatus.SoftRemoved, listing.ModerationStatus);
            Assert.Equal(1, await check.ModerationCases.CountAsync(c =>
                c.SubjectId == listingId && c.State == ModerationCaseState.PendingResubmissionReview));
        }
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

    private sealed class StubTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    // Runs a competing action once, between a workflow's reads and its first SaveChanges.
    private sealed class BeforeFirstSaveInterceptor(Func<Task<bool>> competingAction) : SaveChangesInterceptor
    {
        public bool CompetingActionSucceeded { get; private set; }
        private bool _ran;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_ran)
            {
                _ran = true;
                CompetingActionSucceeded = await competingAction();
            }

            return result;
        }
    }
}

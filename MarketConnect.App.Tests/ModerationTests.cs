using System.Security.Claims;
using MarketConnect.App.Pages.Listings;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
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
}

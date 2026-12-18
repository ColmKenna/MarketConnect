using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class MarketConnectDbContext(DbContextOptions<MarketConnectDbContext> options)
    : DbContext(options)
{
    public DbSet<SharingProfile> Profiles => Set<SharingProfile>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<ListingPhoto> ListingPhotos => Set<ListingPhoto>();
    public DbSet<ProfileWriteDenial> ProfileWriteDenials => Set<ProfileWriteDenial>();
    public DbSet<ModerationCase> ModerationCases => Set<ModerationCase>();
    public DbSet<ModerationReport> ModerationReports => Set<ModerationReport>();
    public DbSet<ModerationWarning> ModerationWarnings => Set<ModerationWarning>();
    public DbSet<ModeratorGrant> ModeratorGrants => Set<ModeratorGrant>();
    public DbSet<MemberSuspension> MemberSuspensions => Set<MemberSuspension>();
    public DbSet<ModerationAudit> ModerationAudits => Set<ModerationAudit>();
    public DbSet<ListingRequest> ListingRequests => Set<ListingRequest>();
    public DbSet<Exchange> Exchanges => Set<Exchange>();
    public DbSet<TermsProposal> TermsProposals => Set<TermsProposal>();
    public DbSet<ExchangeMessage> ExchangeMessages => Set<ExchangeMessage>();
    public DbSet<SharingReview> SharingReviews => Set<SharingReview>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var profiles = builder.Entity<SharingProfile>();
        profiles.Property(p => p.Issuer).HasMaxLength(512).UseCollation("Latin1_General_100_BIN2");
        profiles.Property(p => p.Subject).HasMaxLength(255).UseCollation("Latin1_General_100_BIN2");
        profiles.Property(p => p.ProfileName).HasMaxLength(100);
        profiles.HasIndex(p => new { p.Issuer, p.Subject }).IsUnique();

        profiles.Ignore(x => x.Trust);
        var cases = builder.Entity<VerificationCase>();
        cases.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.OwnerId);
        cases.HasIndex(x => new { x.OwnerId, x.Kind }).IsUnique().HasFilter("[State] = 0");
        cases.HasIndex(x => new { x.State, x.Received });
        cases.Property(x => x.Claim).IsConcurrencyToken();
        cases.Property(x => x.State).IsConcurrencyToken();
        var pages = builder.Entity<EvidencePage>();
        pages.HasKey(x => new { x.CaseId, x.Position });
        pages.HasOne<VerificationCase>().WithMany().HasForeignKey(x => x.CaseId);
        builder.Entity<ReviewerGrant>().HasKey(x => x.StaffId);
        builder.Entity<ReviewerGrant>().Property(x => x.StaffId).UseCollation("Latin1_General_100_BIN2");
        builder.Entity<ReviewAudit>();
        var activity = builder.Entity<ActivityEntry>();
        activity.HasIndex(x => new { x.OwnerId, x.Id });
        activity.HasIndex(x => new { x.OwnerId, x.Id }, "IX_ActivityEntry_OwnerId_Id_Unseen")
            .HasFilter("[Seen] = 0")
            .IncludeProperties(x => new { x.Target, x.TargetId, x.Summary });
        activity.HasIndex(x => new { x.CaseId, x.Event }).IsUnique();
        activity.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.OwnerId);

        var offers = builder.Entity<Listing>();
        offers.Property(x => x.Quantity).HasPrecision(12, 3);
        // Include CollectedAt and DeletedAt so SQL Server can cover IS NULL filter predicates without key lookups.
        offers.HasIndex(x => new { x.PickupId, x.SpoilBy })
            .HasFilter("[CollectedAt] IS NULL AND [DeletedAt] IS NULL AND [Paused] = 0 AND [ModerationStatus] = 0 AND [SuspensionHidden] = 0")
            .IncludeProperties(x => new { x.OwnerId, x.Kind, x.Version, x.CollectedAt, x.DeletedAt });
        var photos = builder.Entity<ListingPhoto>();
        photos.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.OwnerId);
        photos.HasOne(x => x.Listing).WithMany(x => x.Photos)
            .HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.NoAction);
        photos.HasIndex(x => x.Expires);
        photos.Property(x => x.ListingId).IsConcurrencyToken();

        var modCases = builder.Entity<ModerationCase>();
        modCases.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.SubjectOwnerId).OnDelete(DeleteBehavior.NoAction);
        modCases.HasIndex(x => new { x.SubjectKind, x.SubjectId, x.SubjectOwnerId }).IsUnique().HasFilter("[State] IN (0, 1, 7)");
        modCases.HasIndex(x => new { x.State, x.Severity, x.CreatedAt });
        modCases.Property(x => x.ClaimToken).IsConcurrencyToken();
        modCases.Property(x => x.State).IsConcurrencyToken();

        var modReports = builder.Entity<ModerationReport>();
        modReports.HasOne<ModerationCase>().WithMany(x => x.Reports).HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        modReports.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.ReporterProfileId).OnDelete(DeleteBehavior.NoAction);
        modReports.HasIndex(x => new { x.CaseId, x.SubmittedAt });

        var modWarnings = builder.Entity<ModerationWarning>();
        modWarnings.HasOne<ModerationCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        modWarnings.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.MemberProfileId).OnDelete(DeleteBehavior.NoAction);
        modWarnings.HasIndex(x => new { x.MemberProfileId, x.IssuedAt });

        builder.Entity<ModeratorGrant>().HasKey(x => x.StaffId);
        builder.Entity<ModeratorGrant>().Property(x => x.StaffId).UseCollation("Latin1_General_100_BIN2");

        var suspensions = builder.Entity<MemberSuspension>();
        suspensions.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.MemberProfileId).OnDelete(DeleteBehavior.NoAction);
        suspensions.HasOne<ModerationCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.NoAction);
        suspensions.HasIndex(x => new { x.MemberProfileId, x.ReinstatedAt });

        var modAudits = builder.Entity<ModerationAudit>();
        modAudits.HasIndex(x => new { x.CaseId, x.At });
        modAudits.HasIndex(x => new { x.TargetProfileId, x.At });

        var requests = builder.Entity<ListingRequest>();
        requests.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.NoAction);
        requests.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.SeekerId).OnDelete(DeleteBehavior.NoAction);
        requests.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.SharerId).OnDelete(DeleteBehavior.NoAction);
        // One open request per Seeker per listing, including concurrent submissions.
        requests.HasIndex(x => new { x.ListingId, x.SeekerId }).IsUnique().HasFilter("[State] = 0");
        requests.HasIndex(x => new { x.State, x.ExpiresAt });
        requests.HasIndex(x => new { x.SharerId, x.State });
        requests.HasIndex(x => new { x.SeekerId, x.State });

        var exchanges = builder.Entity<Exchange>();
        exchanges.HasOne<ListingRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction);
        exchanges.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.NoAction);
        exchanges.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.SeekerId).OnDelete(DeleteBehavior.NoAction);
        exchanges.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.SharerId).OnDelete(DeleteBehavior.NoAction);
        exchanges.HasOne<TermsProposal>().WithMany().HasForeignKey(x => x.AgreedProposalId).OnDelete(DeleteBehavior.NoAction);
        exchanges.HasIndex(x => x.RequestId).IsUnique();
        // One active exchange holds a listing, including concurrent acceptances. Matches ExchangeRules.IsActive.
        exchanges.HasIndex(x => x.ListingId).IsUnique().HasFilter("[State] IN (0, 1, 6)");
        // The loan clock finds loans by due date.
        exchanges.HasIndex(x => new { x.State, x.DueOn });
        exchanges.HasIndex(x => new { x.SeekerId, x.State });
        exchanges.HasIndex(x => new { x.SharerId, x.State });
        exchanges.HasIndex(x => new { x.State, x.ReviewsReleasedAt, x.EndedAt });

        var proposals = builder.Entity<TermsProposal>();
        proposals.Property(x => x.Quantity).HasPrecision(12, 3);
        proposals.HasOne<Exchange>().WithMany().HasForeignKey(x => x.ExchangeId).OnDelete(DeleteBehavior.NoAction);
        proposals.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.ProposedById).OnDelete(DeleteBehavior.NoAction);
        // At most one pending proposal per exchange. A newer proposal replaces it.
        proposals.HasIndex(x => x.ExchangeId).IsUnique().HasFilter("[State] = 0");
        proposals.HasIndex(x => new { x.ExchangeId, x.CreatedAt });

        var messages = builder.Entity<ExchangeMessage>();
        messages.HasOne<Exchange>().WithMany().HasForeignKey(x => x.ExchangeId).OnDelete(DeleteBehavior.NoAction);
        messages.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.NoAction);
        messages.HasIndex(x => new { x.ExchangeId, x.SentAt });

        var reviews = builder.Entity<SharingReview>();
        reviews.HasOne<Exchange>().WithMany().HasForeignKey(x => x.ExchangeId).OnDelete(DeleteBehavior.NoAction);
        // No FK to Profiles so M2 account erasure can delete a profile while retaining published reviews as Former member.
        // At most one review per exchange and author, including concurrent submissions.
        reviews.HasIndex(x => new { x.ExchangeId, x.AuthorId }).IsUnique();
        reviews.HasIndex(x => new { x.RecipientId, x.PublishedAt, x.Id });
    }
}

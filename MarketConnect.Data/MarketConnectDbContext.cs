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

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var profiles = builder.Entity<SharingProfile>();
        profiles.Property(p => p.Issuer).HasMaxLength(512).UseCollation("Latin1_General_100_BIN2");
        profiles.Property(p => p.Subject).HasMaxLength(255).UseCollation("Latin1_General_100_BIN2");
        profiles.Property(p => p.ProfileName).HasMaxLength(100);
        profiles.HasIndex(p => new { p.Issuer, p.Subject }).IsUnique();

        var offers = builder.Entity<Listing>();
        offers.Property(x => x.Quantity).HasPrecision(12, 3);
        offers.HasIndex(x => new { x.PickupId, x.Paused, x.SpoilBy });
        var photos = builder.Entity<ListingPhoto>();
        photos.HasOne<SharingProfile>().WithMany().HasForeignKey(x => x.OwnerId);
        photos.HasOne(x => x.Listing).WithMany(x => x.Photos)
            .HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.NoAction);
        photos.HasIndex(x => x.Expires);
        photos.Property(x => x.ListingId).IsConcurrencyToken();
    }
}

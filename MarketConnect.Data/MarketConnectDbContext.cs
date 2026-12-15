using MarketConnect.Domain;
using Microsoft.EntityFrameworkCore;

namespace MarketConnect.Data;

public sealed class MarketConnectDbContext(DbContextOptions<MarketConnectDbContext> options)
    : DbContext(options)
{
    public DbSet<SharingProfile> Profiles => Set<SharingProfile>();
    public DbSet<ProfileWriteDenial> ProfileWriteDenials => Set<ProfileWriteDenial>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        var profiles = builder.Entity<SharingProfile>();
        profiles.Property(p => p.Issuer).HasMaxLength(512).UseCollation("Latin1_General_100_BIN2");
        profiles.Property(p => p.Subject).HasMaxLength(255).UseCollation("Latin1_General_100_BIN2");
        profiles.Property(p => p.ProfileName).HasMaxLength(100);
        profiles.HasIndex(p => new { p.Issuer, p.Subject }).IsUnique();
    }
}

using System.Security.Claims;
using MarketConnect.Data;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0056")]
public sealed class SharingProfileTests : IClassFixture<ProfileDatabase>
{
    private readonly ProfileDatabase database;

    public SharingProfileTests(ProfileDatabase database) => this.database = database;

    private static ClaimsPrincipal Member(string subject, string seed = "GardenSarah") =>
        new(new ClaimsIdentity(new Claim[]
        {
            new("iss", "https://issuer.test"), new("sub", subject), new("member", "true"),
            new("email_verified", "true"), new("profile_name", seed)
        }, "test"));

    [Fact, Trait("AC", "AC-13"), Trait("AC", "AC-18")]
    public async Task FirstVisitsAfterFailedInsertCreateOnePrivateProfile()
    {
        await using var first = database.Open();
        await using var second = database.Open();
        var member = Member("retry");
        var profiles = new SharingProfiles(first);
        Assert.Null(await profiles.EnsureAsync(Member("retry", " "), default));
        await first.Database.ExecuteSqlRawAsync(
            "ALTER TABLE Profiles ADD CONSTRAINT BlockRetry CHECK (Subject <> 'retry')");
        try
        {
            await using var failed = database.Open();
            await Assert.ThrowsAsync<DbUpdateException>(() =>
                new SharingProfiles(failed).EnsureAsync(member, default));
        }
        finally
        {
            await first.Database.ExecuteSqlRawAsync("ALTER TABLE Profiles DROP CONSTRAINT BlockRetry");
        }

        var visits = await Task.WhenAll(profiles.EnsureAsync(member, default),
            new SharingProfiles(second).EnsureAsync(member, default));
        var saved = await first.Profiles.AsNoTracking().SingleAsync(p => p.Subject == "retry");
        Assert.All(visits, visit => Assert.Equal(saved.Id, visit?.Id));
        Assert.True(saved.IsPrivate);
        Assert.False(saved.IsVerified);
        Assert.Equal("GardenSarah", saved.ProfileName);
    }
}

public sealed class ProfileDatabase : IAsyncLifetime
{
    private readonly MsSqlContainer sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public MarketConnectDbContext Open() => new(new DbContextOptionsBuilder<MarketConnectDbContext>()
        .UseSqlServer(sql.GetConnectionString() + ";Initial Catalog=ProfileTests").Options);

    public async Task InitializeAsync()
    {
        await sql.StartAsync();
        await using var db = Open();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => sql.DisposeAsync().AsTask();
}

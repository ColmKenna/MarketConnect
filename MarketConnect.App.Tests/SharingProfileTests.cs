using System.Security.Claims;
using MarketConnect.Data;
using MarketConnect.Domain;
using MarketConnect.App.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.MsSql;

namespace MarketConnect.App.Tests;

[Trait("Story", "US-0056")]
public sealed class SharingProfileTests : IClassFixture<ProfileDatabase>
{
    private readonly ProfileDatabase database;

    public SharingProfileTests(ProfileDatabase database) => this.database = database;

    [Fact]
    public async Task ProductionRequiresDeploymentWhileDevelopmentMigrates()
    {
        await using var db = database.Open("Readiness");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ProfileSchema.EnsureReadyAsync(db, false, default));
        Assert.Contains("sharing migration bundle", error.Message);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());

        await ProfileSchema.EnsureReadyAsync(db, true, default);
        await ProfileSchema.EnsureReadyAsync(db, false, default);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
    }

    private ProfilePrivacy Privacy(SharingProfiles profiles, MarketConnectDbContext db, TimeProvider clock)
    {
        var writer = new ProfileDenialWriter(database.Options(), clock, NullLogger<ProfileDenialWriter>.Instance);
        return new ProfilePrivacy(profiles, db, writer, NullLogger<ProfilePrivacy>.Instance);
    }

    [Theory, Trait("AC", "AC-15")]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyStandardModeAllowsBiographyAndPhoto(bool isPrivate)
    {
        var profile = new SharingProfile
        {
            Issuer = "issuer", Subject = "owner", ProfileName = "Sarah", IsPrivate = isPrivate
        };
        var allowed = new List<ProfileField>
        {
            ProfileField.ProfileName, ProfileField.Verification, ProfileField.ActiveListings,
            ProfileField.Reputation, ProfileField.Reviews
        };
        if (!isPrivate) allowed.AddRange([ProfileField.Biography, ProfileField.Photo]);
        Assert.Equal(allowed, Enum.GetValues<ProfileField>().Where(profile.CanShowToOtherMembers));
    }

    [Theory, Trait("AC", "AC-14"), Trait("AC", "AC-15")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReaderProjectionContainsExactlyThePermittedCurrentFields(bool isPrivate)
    {
        await using var db = database.Open();
        var profile = new SharingProfile
        {
            Issuer = "https://issuer.test", Subject = $"projection-{isPrivate}",
            ProfileName = "GardenSarah", IsPrivate = isPrivate, IsVerified = !isPrivate
        };
        db.Profiles.Add(profile);
        await db.SaveChangesAsync();

        await using var reader = database.Open();
        var summary = await new SharingProfiles(reader).ReadAsync(profile.Id, default);
        Assert.NotNull(summary);
        Assert.Equal(profile.ProfileName, summary.ProfileName);
        Assert.Equal(profile.IsVerified, summary.IsVerified);

        // A new DTO field must be explicitly mapped to a visibility rule before shipping.
        var currentFields = new Dictionary<ProfileField, string[]>
        {
            [ProfileField.ProfileName] = [nameof(ProfileSummary.ProfileName)],
            [ProfileField.Verification] = [nameof(ProfileSummary.IsVerified), nameof(ProfileSummary.Status)]
        };
        Assert.Equal(profile.Trust, summary.Status);
        Assert.Equal(["Address", "Identity", "Previous"], typeof(Trust).GetProperties().Select(p => p.Name).Order());
        var permitted = currentFields.Where(pair => profile.CanShowToOtherMembers(pair.Key))
            .SelectMany(pair => pair.Value).Order();
        Assert.Equal(permitted, summary.GetType().GetProperties().Select(p => p.Name).Order());
        Assert.Empty(reader.ChangeTracker.Entries());
    }

    [Fact, Trait("AC", "AC-16")]
    public async Task DenialSurvivesReopeningAndAuditFailureNeverAllowsTheWrite()
    {
        await using var db = database.Open();
        var profiles = new SharingProfiles(db);
        var owner = await profiles.EnsureAsync(Member("owner"), default);
        var pat = Member("reader", "Pat");
        var reader = await profiles.EnsureAsync(pat, default);
        var clock = new FakeTimeProvider();
        var privacy = Privacy(profiles, db, clock);
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            owner!.IsPrivate = false;
            Assert.Equal(PrivacyResult.Denied, await privacy.ChangeAsync(pat, owner.Id, false, default));
            Assert.True(db.ChangeTracker.HasChanges());
            await transaction.RollbackAsync();
        }
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE ProfileWriteDenials WITH NOCHECK ADD CONSTRAINT BlockAudit CHECK (1=0)");
        try
        {
            Assert.Equal(PrivacyResult.Unavailable, await privacy.ChangeAsync(pat, owner.Id, false, default));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE ProfileWriteDenials DROP CONSTRAINT BlockAudit");
        }

        await using var reopened = database.Open();
        var audit = await reopened.ProfileWriteDenials.SingleAsync();
        Assert.Equal(reader!.Id, audit.ActorProfileId);
        Assert.Equal(owner.Id, audit.TargetProfileId);
        Assert.Equal(clock.GetUtcNow(), audit.OccurredUtc);
        Assert.Equal("ChangeProfilePrivacy", audit.Action);
        Assert.Equal("Denied", audit.Outcome);
        Assert.True(await reopened.Profiles.Where(p => p.Id == reader.Id || p.Id == owner.Id)
            .AllAsync(p => p.IsPrivate));
    }

    [Fact, Trait("AC", "AC-19")]
    public async Task MissingStoreReturnsRetryWithoutClaimingAPreference()
    {
        await using var db = database.Open("Unavailable");
        var profiles = new SharingProfiles(db);
        var privacy = Privacy(profiles, db, TimeProvider.System);
        var page = new ProfileModel(profiles, privacy, NullLogger<ProfileModel>.Instance)
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = Member("missing") } }
        };
        Assert.IsType<PageResult>(await page.OnPostAsync(Guid.NewGuid(), false, default));
        Assert.Equal(503, page.Response.StatusCode);
        Assert.True(page.PreferenceUnavailable);
        Assert.Null(page.Profile);
        Assert.False(page.Saved);
    }

    [Fact, Trait("AC", "AC-19")]
    public async Task FailedSaveReloadsPrivatePreferenceAndAllowsRetry()
    {
        await using var db = database.Open();
        var profiles = new SharingProfiles(db);
        var member = Member("save");
        var owner = await profiles.EnsureAsync(member, default);
        var privacy = Privacy(profiles, db, TimeProvider.System);
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE Profiles ADD CONSTRAINT BlockStandard CHECK (Subject <> 'save' OR IsPrivate = 1)");
        try
        {
            Assert.Equal(PrivacyResult.SaveFailed, await privacy.ChangeAsync(member, owner!.Id, false, default));
            Assert.True((await profiles.EnsureAsync(member, default))!.IsPrivate);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Profiles DROP CONSTRAINT BlockStandard");
        }
        Assert.Equal(PrivacyResult.Saved, await privacy.ChangeAsync(member, owner.Id, false, default));
        await using var reopened = database.Open();
        Assert.False((await reopened.Profiles.SingleAsync(p => p.Id == owner.Id)).IsPrivate);
    }

    private static ClaimsPrincipal Member(string subject, string seed = "GardenSarah") =>
        new(new ClaimsIdentity(new Claim[]
        {
            new("iss", "https://issuer.test"), new("sub", subject), new("member", "true"),
            new("email_verified", "true"), new("profile_name", seed)
        }, "test"));

    [Fact, Trait("AC", "AC-13"), Trait("AC", "AC-18")]
    public async Task FirstVisitsAfterFailedInsertCreateOnePrivateProfile()
    {
        var barrier = new ConcurrentInsertBarrier();
        var options = new DbContextOptionsBuilder<MarketConnectDbContext>(database.Options())
            .AddInterceptors(barrier).Options;
        await using var first = new MarketConnectDbContext(options);
        await using var second = new MarketConnectDbContext(options);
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
        Assert.Equal(1, barrier.DuplicateInserts);
        var saved = await first.Profiles.AsNoTracking().SingleAsync(p => p.Subject == "retry");
        Assert.All(visits, visit => Assert.Equal(saved.Id, visit?.Id));
        Assert.True(saved.IsPrivate);
        Assert.False(saved.IsVerified);
        Assert.Equal("GardenSarah", saved.ProfileName);
    }

    // Both independent requests must observe the missing profile before either inserts.
    private sealed class ConcurrentInsertBarrier : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrivals;
        private int duplicates;
        public int DuplicateInserts => duplicates;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref arrivals) == 2) bothReady.TrySetResult();
            await bothReady.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Exception is DbUpdateException
                { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } })
                Interlocked.Increment(ref duplicates);
            return Task.CompletedTask;
        }
    }
}

public sealed class ProfileDatabase : IAsyncLifetime
{
    private readonly MsSqlContainer sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public MarketConnectDbContext Open(string catalog = "ProfileTests") => new(Options(catalog));

    public DbContextOptions<MarketConnectDbContext> Options(string catalog = "ProfileTests") =>
        new DbContextOptionsBuilder<MarketConnectDbContext>()
            .UseSqlServer(sql.GetConnectionString() + ";Initial Catalog=" + catalog).Options;

    public async Task InitializeAsync()
    {
        await sql.StartAsync();
        await using var db = Open();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => sql.DisposeAsync().AsTask();
}

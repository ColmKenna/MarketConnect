using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages;
using MarketConnect.Admin.Registration;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.Admin.Tests.Account;

[Collection(Task02SqlServerCollection.Name)]
public sealed class CorrectNameTests(Task02SqlServerFactory factory, CorrectNameDatabase database)
    : IClassFixture<CorrectNameDatabase>
{
    private const string Password = "Example9!";
    private const string Issuer = "https://issuer.example.test";
    private const string Original = "Original Member";
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero));
    private readonly Guid version = Guid.NewGuid();
    private readonly string subject = Guid.NewGuid().ToString("N");
    private readonly Guid owner = Guid.NewGuid();

    [Fact]
    public async Task Should_RefuseStaleSession_When_SessionClaimNoLongerMatches()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);
        var claims = Assert.IsType<ClaimsIdentity>(page.User.Identity);
        claims.RemoveClaim(Assert.Single(page.User.FindAll(MemberClient.SessionVersionClaim)));
        claims.AddClaim(new Claim(MemberClient.SessionVersionClaim, Guid.NewGuid().ToString("N")));

        var result = await page.OnPostAsync("New Member", Password, default);

        Assert.Equal(403, Assert.IsType<StatusCodeResult>(result).StatusCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task Should_ShowSupportWithoutCheckingPassword_When_MemberAlreadyVerified()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing, verified: true);

        Assert.IsType<PageResult>(await page.OnPostAsync("New Member", "wrong", default));
        Assert.True(page.Support);
        Assert.True(page.ModelState.IsValid);
        var user = await AssertUnchangedAsync();
        Assert.Equal(0, user.AccessFailedCount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("  Original Member  ")]
    [InlineData("Bad\nName")]
    [InlineData("New Member", null)]
    [InlineData("New Member", "wrong")]
    public async Task Should_KeepIdentity_When_NameOrPasswordIsInvalid(string? name, string? password = Password)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);

        Assert.IsType<PageResult>(await page.OnPostAsync(name, password, default));
        string error = Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage;
        Assert.Equal(password == "wrong"
            ? "Could not confirm your password. Try again or sign in again."
            : "Enter a different full name and your current password.", error);
        var user = await AssertUnchangedAsync();
        Assert.Equal(password == "wrong" ? 1 : 0, user.AccessFailedCount);
    }

    [Fact]
    public async Task Should_RejectChangedProof_When_SessionRotatesAfterResolvingAccount()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);
        // The user manager resolves its tracked account, then the password check reloads the row.
        var identity = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Guid rotated = Guid.NewGuid();
        await identity.Users.Where(u => u.Id == subject).ExecuteUpdateAsync(s => s.SetProperty(u => u.SessionVersion, rotated));

        Assert.IsType<PageResult>(await page.OnPostAsync("New Member", Password, default));
        Assert.Equal("Could not confirm your password. Try again or sign in again.",
            Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        var saved = await identity.Users.AsNoTracking().SingleAsync(u => u.Id == subject);
        Assert.Equal(rotated, saved.SessionVersion);
        Assert.Equal(Original, saved.FullName);
    }

    [Fact]
    public async Task Should_RejectValidPasswordForAnotherSubject_When_AccountLookupChanges()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        string otherId = Guid.NewGuid().ToString("N");
        var other = new ApplicationUser
        {
            Id = otherId, UserName = otherId, Email = $"{otherId}@example.test",
            EmailConfirmed = true, RegistrationConsentUtc = clock.GetUtcNow(), SessionVersion = version
        };
        Assert.True((await users.CreateAsync(other, Password)).Succeeded);
        // Resolve sees the tracked email. Password verification looks up its current owner in SQL.
        var original = await users.FindByIdAsync(subject);
        Assert.NotNull(original);
        original.Email = other.Email;

        Assert.IsType<PageResult>(await page.OnPostAsync("New Member", Password, default));
        Assert.Equal("Could not confirm your password. Try again or sign in again.",
            Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task Should_RejectDifferentServers_When_CatalogsCannotShareATransaction()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        // Only the catalog metadata is read from this context. Authentication uses the fixture.
        await using var other = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=other.invalid;Database=Identity").Options);
        var page = await CreatePageAsync(scope.ServiceProvider, sharing, metadata: other);

        var result = await page.OnPostAsync("New Member", Password, default);

        Assert.Equal(503, Assert.IsType<StatusCodeResult>(result).StatusCode);
        await AssertUnchangedAsync();
    }

    [Fact]
    public async Task Should_EscapeTheIdentityCatalogName_When_ItContainsAClosingBracket()
    {
        string bracketed = new SqlConnectionStringBuilder(factory.IdentityConnectionString)
        {
            InitialCatalog = $"CorrectName]Identity_{Guid.NewGuid():N}"
        }.ConnectionString;
        await using var target = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(bracketed, sql => sql.MigrationsAssembly(typeof(Program).Assembly.FullName)).Options);
        await target.Database.MigrateAsync();
        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await using var sharing = database.Open();
            var page = await CreatePageAsync(scope.ServiceProvider, sharing, metadata: target);
            // The conditional update runs against the catalog named by the injected Identity context.
            target.Users.Add(new ApplicationUser
            {
                Id = subject, UserName = subject, Email = $"{subject}@example.test", EmailConfirmed = true,
                SessionVersion = version, RegistrationConsentUtc = clock.GetUtcNow(), FullName = Original
            });
            await target.SaveChangesAsync();

            var result = await page.OnPostAsync("New Member", Password, default);

            Assert.Equal("https://member.example.test/Verification", Assert.IsType<RedirectResult>(result).Url);
            var updated = await target.Users.AsNoTracking().SingleAsync(u => u.Id == subject);
            Assert.Equal("New Member", updated.FullName);
            Assert.NotEqual(version, updated.SessionVersion);
            await AssertUnchangedAsync();
        }
        finally
        {
            await target.Database.EnsureDeletedAsync();
        }
    }

    [Fact]
    public async Task Should_RefuseStaleUpdate_When_ConsentIsWithdrawnDuringProof()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);
        var identity = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        identity.SavingChanges += (_, _) =>
            identity.ChangeTracker.Entries<ApplicationUser>().Single(e => e.Entity.Id == subject).Entity.RegistrationConsentUtc = null;

        var result = await page.OnPostAsync("New Member", Password, default);

        Assert.Equal(409, Assert.IsType<StatusCodeResult>(result).StatusCode);
        var user = await AssertUnchangedAsync();
        Assert.Null(user.RegistrationConsentUtc);
    }

    [Fact]
    public async Task Should_TrimAndSaveOneHundredCharacters_When_CorrectingPendingChecks()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);
        await SubmitChecksAsync(sharing);
        string name = new('N', 100);
        Assert.IsType<PageResult>(await page.OnPostAsync(name + "x", Password, default));
        Assert.Equal("Enter a different full name and your current password.",
            Assert.Single(page.ModelState[string.Empty]!.Errors).ErrorMessage);
        await AssertUnchangedAsync();
        page.ModelState.Clear();

        var result = await page.OnPostAsync($" {name} ", Password, default);

        Assert.Equal("https://member.example.test/Verification", Assert.IsType<RedirectResult>(result).Url);
        Assert.Contains("Set-Cookie", page.Response.Headers.Keys);
        await using var check = factory.Services.CreateAsyncScope();
        var identity = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await identity.Users.SingleAsync(u => u.Id == subject);
        Assert.Equal(name, user.FullName);
        Assert.NotNull(user.SessionVersion);
        Assert.NotEqual(version, user.SessionVersion);
        await AssertChecksAsync(Outcome.Withdrawn, 0);
    }

    [Fact]
    public async Task Should_RollBackBothCatalogs_When_WithdrawalCannotBeSaved()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var sharing = database.Open();
        var page = await CreatePageAsync(scope.ServiceProvider, sharing);
        await SubmitChecksAsync(sharing);
        sharing.SavingChanges += (_, _) => throw new DbUpdateConcurrencyException();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => page.OnPostAsync("New Member", Password, default));

        Assert.DoesNotContain("Set-Cookie", page.Response.Headers.Keys);
        await AssertUnchangedAsync();
        await AssertChecksAsync(Outcome.Pending, 2);
    }

    private async Task<CorrectNameModel> CreatePageAsync(IServiceProvider services, MarketConnectDbContext sharing,
        bool verified = false, ApplicationDbContext? metadata = null)
    {
        var signIn = services.GetRequiredService<SignInManager<ApplicationUser>>();
        var account = new ApplicationUser
        {
            Id = subject, Email = $"{subject}@example.test", UserName = subject, EmailConfirmed = true,
            SessionVersion = version, RegistrationConsentUtc = clock.GetUtcNow(), FullName = Original
        };
        var created = await signIn.UserManager.CreateAsync(account, Password);
        Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(e => e.Code)));
        sharing.Profiles.Add(new SharingProfile
        {
            Id = owner, Issuer = Issuer, Subject = subject, ProfileName = "Member",
            ResidentialLocalityId = 2, IsVerified = verified
        });
        await sharing.SaveChangesAsync();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Registration:Authority"] = Issuer + "/",
            ["Clients:MemberUri"] = "https://member.example.test/"
        }).Build();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(signIn.UserManager.Options.ClaimsIdentity.UserIdClaimType, subject),
            new Claim(MemberClient.SessionVersionClaim, version.ToString("N"))
        ], "test"));
        var http = new DefaultHttpContext { RequestServices = services, User = principal };
        signIn.Context = http;
        return new CorrectNameModel(signIn, services.GetRequiredService<MemberAccess>(),
            metadata ?? services.GetRequiredService<ApplicationDbContext>(), sharing,
            new VerificationWorkflow(sharing, clock), config)
        {
            PageContext = new PageContext { HttpContext = http }
        };
    }

    private async Task SubmitChecksAsync(MarketConnectDbContext sharing)
    {
        var flow = new VerificationWorkflow(sharing, clock);
        Assert.Null(await flow.Submit(owner, CheckType.Identity, null, [[1]], () => Task.FromResult(true)));
        Assert.Null(await flow.Submit(owner, CheckType.Address, 2, [[2]], () => Task.FromResult(true)));
    }

    private async Task<ApplicationUser> AssertUnchangedAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await identity.Users.AsNoTracking().SingleAsync(u => u.Id == subject);
        Assert.Equal(Original, user.FullName);
        Assert.Equal(version, user.SessionVersion);
        return user;
    }

    private async Task AssertChecksAsync(Outcome expected, int evidenceCount)
    {
        await using var db = database.Open();
        var cases = await db.Set<VerificationCase>().Where(c => c.OwnerId == owner).ToListAsync();
        Assert.Equal(2, cases.Count);
        Assert.All(cases, item => Assert.Equal(expected, item.State));
        var ids = cases.Select(item => item.Id).ToArray();
        Assert.Equal(evidenceCount, await db.Set<EvidencePage>().CountAsync(p => ids.Contains(p.CaseId)));
        Assert.Equal(expected == Outcome.Withdrawn,
            await db.Set<ReviewAudit>().AnyAsync(a => a.Actor == subject && a.Action == "Corrected registered name"));
    }
}

// Name correction enlists the Identity update in a transaction on a second catalog on the same SQL instance.
public sealed class CorrectNameDatabase(Task02SqlServerFactory factory) : IAsyncLifetime
{
    private readonly string connection = new SqlConnectionStringBuilder(factory.IdentityConnectionString)
    {
        InitialCatalog = $"CorrectName_{Guid.NewGuid():N}"
    }.ConnectionString;

    public MarketConnectDbContext Open() =>
        new(new DbContextOptionsBuilder<MarketConnectDbContext>().UseSqlServer(connection).Options);

    public async Task InitializeAsync()
    {
        await using var db = Open();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = Open();
        await db.Database.EnsureDeletedAsync();
    }
}

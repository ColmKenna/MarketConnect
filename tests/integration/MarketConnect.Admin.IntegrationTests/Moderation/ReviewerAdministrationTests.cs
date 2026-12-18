using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Data;
using MarketConnect.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace MarketConnect.Admin.Tests.Moderation;

public sealed class ReviewerAdministrationTests(ModeratorDatabaseFixture sharingDatabase)
    : IClassFixture<ModeratorDatabaseFixture>
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 16, 12, 15, 0, TimeSpan.Zero));

    [Fact]
    public async Task SysAdmin_CanGrantAndRevokeReviewer_WithAuditing()
    {
        await using MarketConnectDbContext sharingDb = sharingDatabase.Open();
        await using TestHarness harness = await TestHarness.CreateAsync(sharingDb, _clock);
        ApplicationUser admin = await harness.CreateUserAsync("reviewer-sysadmin-1");
        ApplicationUser staff = await harness.CreateUserAsync("reviewer-staff-1");
        ClaimsPrincipal adminPrincipal = PrincipalFor(admin, isSysAdmin: true);

        Assert.True(await harness.Administration.ChangeAsync(adminPrincipal, $" {staff.UserName} ", true));
        Assert.NotNull(await sharingDb.Set<ReviewerGrant>().AsNoTracking().SingleOrDefaultAsync(g => g.StaffId == staff.Id));

        Assert.True(await harness.Administration.ChangeAsync(adminPrincipal, staff.UserName, false));
        Assert.Null(await sharingDb.Set<ReviewerGrant>().AsNoTracking().SingleOrDefaultAsync(g => g.StaffId == staff.Id));

        Assert.Equal(2, harness.Audit.Events.Count);
        Assert.All(harness.Audit.Events, e =>
        {
            Assert.Equal(AuditCategory.User, e.Category);
            Assert.Equal(AuditAction.Update, e.Action);
            Assert.Equal(AuditOutcome.Succeeded, e.Outcome);
            Assert.Equal(AuditReasonCode.Succeeded, e.ReasonCode);
            Assert.Equal(staff.Id, e.TargetId);
        });
        Assert.Equal("Grant Verification Reviewer", harness.Audit.Events[0].Details);
        Assert.Equal("Revoke Verification Reviewer", harness.Audit.Events[1].Details);
    }

    [Fact]
    public async Task InvalidTargets_SelfGrant_AndNonSysAdmin_AreDeniedAndAudited()
    {
        await using MarketConnectDbContext sharingDb = sharingDatabase.Open();
        await using TestHarness harness = await TestHarness.CreateAsync(sharingDb, _clock);
        ApplicationUser admin = await harness.CreateUserAsync("reviewer-sysadmin-2");
        ApplicationUser member = await harness.CreateUserAsync("reviewer-member-1", registrationConsentUtc: _clock.GetUtcNow().UtcDateTime);
        ApplicationUser staff = await harness.CreateUserAsync("reviewer-staff-2");
        ClaimsPrincipal adminPrincipal = PrincipalFor(admin, isSysAdmin: true);
        ClaimsPrincipal nonAdminPrincipal = PrincipalFor(staff, isSysAdmin: false);

        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, admin.UserName, true));
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, member.UserName, true));
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, "missing-reviewer", true));
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, "   ", true));
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, staff.UserName, null));
        Assert.False(await harness.Administration.ChangeAsync(nonAdminPrincipal, staff.UserName, true));

        Assert.Null(await sharingDb.Set<ReviewerGrant>().AsNoTracking().SingleOrDefaultAsync(g => g.StaffId == staff.Id));
        Assert.Equal(6, harness.Audit.Events.Count);
        Assert.All(harness.Audit.Events, e =>
        {
            Assert.Equal(AuditOutcome.Denied, e.Outcome);
            Assert.Equal(AuditReasonCode.ValidationFailed, e.ReasonCode);
        });
        Assert.Equal(admin.Id, harness.Audit.Events[0].TargetId);
        Assert.Null(harness.Audit.Events[1].TargetId);
        Assert.Equal("Revoke Verification Reviewer", harness.Audit.Events[4].Details);
    }

    [Fact]
    public async Task PersistenceFailure_RecordsFailedAdminAudit_AndRollsBackGrant()
    {
        await using MarketConnectDbContext sharingDb = sharingDatabase.Open();
        await using TestHarness harness = await TestHarness.CreateAsync(sharingDb, _clock);
        ApplicationUser admin = await harness.CreateUserAsync("reviewer-sysadmin-3");
        ApplicationUser staff = await harness.CreateUserAsync("reviewer-staff-3");
        ClaimsPrincipal adminPrincipal = PrincipalFor(admin, isSysAdmin: true);

        await sharingDb.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailReviewAuditAdminTest ON ReviewAudit AFTER INSERT AS
            THROW 51002, 'Simulated review audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => harness.Administration.ChangeAsync(adminPrincipal, staff.UserName, true));
        }
        finally
        {
            await sharingDb.Database.ExecuteSqlRawAsync("DROP TRIGGER FailReviewAuditAdminTest");
        }

        Assert.Null(await sharingDb.Set<ReviewerGrant>().AsNoTracking().SingleOrDefaultAsync(g => g.StaffId == staff.Id));
        AdminAuditEvent auditEvent = Assert.Single(harness.Audit.Events);
        Assert.Equal(AuditOutcome.Failed, auditEvent.Outcome);
        Assert.Equal("ReviewPermissionFailed", auditEvent.ReasonCode.Value);
        Assert.Equal(staff.Id, auditEvent.TargetId);
        Assert.Equal("Grant Verification Reviewer", auditEvent.Details);
    }

    private static ClaimsPrincipal PrincipalFor(ApplicationUser user, bool isSysAdmin)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.UserName!)];
        if (isSysAdmin) claims.Add(new Claim(ClaimTypes.Role, Config.SysAdminRole));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private sealed class RecordingAuditWriter : IAuditWriter
    {
        public List<AdminAuditEvent> Events { get; } = [];

        public Task WriteAsync(AdminAuditEvent auditEvent, CancellationToken cancellationToken = default)
        {
            Events.Add(auditEvent);
            return Task.CompletedTask;
        }
    }

    private sealed class TestHarness : IAsyncDisposable
    {
        private readonly SqliteConnection _sqlite;
        private readonly ServiceProvider _provider;
        private readonly IServiceScope _scope;

        private TestHarness(
            SqliteConnection sqlite,
            ServiceProvider provider,
            IServiceScope scope,
            UserManager<ApplicationUser> users,
            RecordingAuditWriter audit,
            ReviewerAdministration administration)
        {
            _sqlite = sqlite;
            _provider = provider;
            _scope = scope;
            Users = users;
            Audit = audit;
            Administration = administration;
        }

        public UserManager<ApplicationUser> Users { get; }
        public RecordingAuditWriter Audit { get; }
        public ReviewerAdministration Administration { get; }

        public static async Task<TestHarness> CreateAsync(MarketConnectDbContext sharingDb, TimeProvider clock)
        {
            SqliteConnection sqlite = new("DataSource=:memory:");
            await sqlite.OpenAsync();

            ServiceCollection services = new();
            services.AddLogging();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(sqlite));
            services.AddIdentityCore<ApplicationUser>()
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            ServiceProvider provider = services.BuildServiceProvider();
            IServiceScope scope = provider.CreateScope();
            ApplicationDbContext identityDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await identityDb.Database.EnsureCreatedAsync();

            UserManager<ApplicationUser> users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            VerificationWorkflow workflow = new(sharingDb, clock);
            RecordingAuditWriter audit = new();
            ReviewerAdministration administration = new(users, workflow, audit);

            return new TestHarness(sqlite, provider, scope, users, audit, administration);
        }

        public async Task<ApplicationUser> CreateUserAsync(
            string username,
            DateTime? registrationConsentUtc = null)
        {
            ApplicationUser user = new()
            {
                Id = Guid.NewGuid().ToString("N"),
                UserName = username,
                Email = $"{username}@example.test",
                EmailConfirmed = true,
                FullName = username,
                RegistrationConsentUtc = registrationConsentUtc
            };
            IdentityResult result = await Users.CreateAsync(user);
            Assert.True(result.Succeeded);
            return user;
        }

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await _provider.DisposeAsync();
            await _sqlite.DisposeAsync();
        }
    }
}

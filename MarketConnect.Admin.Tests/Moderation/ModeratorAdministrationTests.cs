using System.Net;
using System.Security.Claims;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Pages.Admin;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Tests.Infrastructure;
using MarketConnect.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.MsSql;

namespace MarketConnect.Admin.Tests.Moderation;

[Trait("Story", "US-0060")]
[Trait("AC", "AC-12")]
public sealed class ModeratorAdministrationTests(
    AdminWebFactory factory,
    ModeratorDatabaseFixture sharingDatabase)
    : IClassFixture<AdminWebFactory>, IClassFixture<ModeratorDatabaseFixture>
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 16, 12, 15, 0, TimeSpan.Zero));

    [Fact]
    public async Task AnonymousRequest_ToModeratorsPage_RedirectsToLogin()
    {
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "anonymous");

        HttpResponseMessage response = await client.GetAsync("/Admin/Moderators");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login?returnUrl=", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task NonAdminRequest_ToModeratorsPage_IsRedirectedToAccessDenied()
    {
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-Auth", "non-admin");

        HttpResponseMessage response = await client.GetAsync("/Admin/Moderators");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/AccessDenied", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task SysAdmin_CanGrantAndRevokeModerator_WithAuditing()
    {
        await using TestHarness harness = await TestHarness.CreateAsync(sharingDatabase.Open(), _clock);
        ApplicationUser admin = await harness.CreateUserAsync("sysadmin-1");
        ApplicationUser staff = await harness.CreateUserAsync("staff-1");
        ClaimsPrincipal adminPrincipal = PrincipalFor(admin, isSysAdmin: true);
        ModeratorsModel page = CreatePage(harness.Administration, adminPrincipal);

        IActionResult grantResult = await page.OnPostAsync(staff.UserName!, true);
        Assert.IsType<RedirectToPageResult>(grantResult);
        Assert.Equal("Moderator access granted.", page.Status);
        Assert.True(await harness.Workflow.IsModeratorAsync(staff.Id));

        IActionResult revokeResult = await page.OnPostAsync(staff.UserName!, false);
        Assert.IsType<RedirectToPageResult>(revokeResult);
        Assert.Equal("Moderator access revoked.", page.Status);
        Assert.False(await harness.Workflow.IsModeratorAsync(staff.Id));

        Assert.Equal(2, harness.Audit.Events.Count);
        Assert.All(harness.Audit.Events, e =>
        {
            Assert.Equal(AuditCategory.User, e.Category);
            Assert.Equal(AuditAction.Update, e.Action);
            Assert.Equal(AuditOutcome.Succeeded, e.Outcome);
            Assert.Equal(AuditReasonCode.Succeeded, e.ReasonCode);
            Assert.Equal(staff.Id, e.TargetId);
        });
        Assert.Equal("Grant Moderator", harness.Audit.Events[0].Details);
        Assert.Equal("Revoke Moderator", harness.Audit.Events[1].Details);
    }

    [Fact]
    public async Task InvalidTargets_SelfGrant_AndNonSysAdmin_AreDeniedAndAudited()
    {
        await using TestHarness harness = await TestHarness.CreateAsync(sharingDatabase.Open(), _clock);
        ApplicationUser admin = await harness.CreateUserAsync("sysadmin-2");
        ApplicationUser member = await harness.CreateUserAsync("member-1", registrationConsentUtc: _clock.GetUtcNow().UtcDateTime);
        ApplicationUser staff = await harness.CreateUserAsync("staff-2");
        ClaimsPrincipal adminPrincipal = PrincipalFor(admin, isSysAdmin: true);
        ClaimsPrincipal nonAdminPrincipal = PrincipalFor(staff, isSysAdmin: false);
        ModeratorsModel page = CreatePage(harness.Administration, adminPrincipal);

        // Self-grant
        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(admin.UserName!, true));
        Assert.Equal("Choose another staff account.", page.Status);
        Assert.False(await harness.Workflow.IsModeratorAsync(admin.Id));

        // Registered member (RegistrationConsentUtc != null)
        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync(member.UserName!, true));
        Assert.Equal("Choose another staff account.", page.Status);
        Assert.False(await harness.Workflow.IsModeratorAsync(member.Id));

        // Unknown username, blank username, null grant, non-SysAdmin
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, "missing-user", true));
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, "   ", true));
        Assert.False(await harness.Administration.ChangeAsync(adminPrincipal, staff.UserName, null));
        Assert.False(await harness.Administration.ChangeAsync(nonAdminPrincipal, staff.UserName, true));
        Assert.False(await harness.Workflow.IsModeratorAsync(staff.Id));

        Assert.Equal(6, harness.Audit.Events.Count);
        Assert.All(harness.Audit.Events, e =>
        {
            Assert.Equal(AuditOutcome.Denied, e.Outcome);
            Assert.Equal(AuditReasonCode.ValidationFailed, e.ReasonCode);
        });
    }

    [Fact]
    public async Task PersistenceFailure_RecordsFailedAdminAudit_AndRollsBackGrant()
    {
        await using MarketConnectDbContext sharingDb = sharingDatabase.Open();
        await using TestHarness harness = await TestHarness.CreateAsync(sharingDb, _clock);
        ApplicationUser admin = await harness.CreateUserAsync("sysadmin-3");
        ApplicationUser staff = await harness.CreateUserAsync("staff-3");
        ClaimsPrincipal adminPrincipal = PrincipalFor(admin, isSysAdmin: true);

        await sharingDb.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER FailModerationAuditAdminTest ON ModerationAudits AFTER INSERT AS
            THROW 51001, 'Simulated moderation audit failure', 1;
            """);
        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => harness.Administration.ChangeAsync(adminPrincipal, staff.UserName, true));
        }
        finally
        {
            await sharingDb.Database.ExecuteSqlRawAsync("DROP TRIGGER FailModerationAuditAdminTest");
        }

        Assert.False(await harness.Workflow.IsModeratorAsync(staff.Id));
        AdminAuditEvent auditEvent = Assert.Single(harness.Audit.Events);
        Assert.Equal(AuditOutcome.Failed, auditEvent.Outcome);
        Assert.Equal("ModeratorPermissionFailed", auditEvent.ReasonCode.Value);
        Assert.Equal(staff.Id, auditEvent.TargetId);
    }

    private static ClaimsPrincipal PrincipalFor(ApplicationUser user, bool isSysAdmin)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.UserName!)];
        if (isSysAdmin) claims.Add(new Claim(ClaimTypes.Role, Config.SysAdminRole));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static ModeratorsModel CreatePage(ModeratorAdministration administration, ClaimsPrincipal user)
    {
        DefaultHttpContext http = new() { User = user };
        return new ModeratorsModel(administration)
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new StubTempDataProvider())
        };
    }

    private sealed class StubTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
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
        private readonly MarketConnectDbContext _sharingDb;

        private TestHarness(
            SqliteConnection sqlite,
            ServiceProvider provider,
            IServiceScope scope,
            MarketConnectDbContext sharingDb,
            UserManager<ApplicationUser> users,
            ModerationWorkflow workflow,
            RecordingAuditWriter audit,
            ModeratorAdministration administration)
        {
            _sqlite = sqlite;
            _provider = provider;
            _scope = scope;
            _sharingDb = sharingDb;
            Users = users;
            Workflow = workflow;
            Audit = audit;
            Administration = administration;
        }

        public UserManager<ApplicationUser> Users { get; }
        public ModerationWorkflow Workflow { get; }
        public RecordingAuditWriter Audit { get; }
        public ModeratorAdministration Administration { get; }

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
            ModerationWorkflow workflow = new(sharingDb, clock);
            RecordingAuditWriter audit = new();
            ModeratorAdministration administration = new(users, workflow, audit);

            return new TestHarness(sqlite, provider, scope, sharingDb, users, workflow, audit, administration);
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
            await _sharingDb.DisposeAsync();
        }
    }
}

public sealed class ModeratorDatabaseFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public MarketConnectDbContext Open() => new(new DbContextOptionsBuilder<MarketConnectDbContext>()
        .UseSqlServer(_sql.GetConnectionString() + ";Initial Catalog=ModeratorTests").Options);

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        await using MarketConnectDbContext db = Open();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _sql.DisposeAsync().AsTask();
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Options;
using MarketConnect.Admin;
using MarketConnect.Admin.Configuration;
using MarketConnect.Admin.Data;
using MarketConnect.Admin.Data.Adapters;
using MarketConnect.Admin.Registration;
using MarketConnect.Admin.Services.AuditLogs;
using MarketConnect.Admin.Services.Diagnostics;
using MarketConnect.Admin.Services.Roles;
using MarketConnect.Admin.Services.SecretReveals;
using MarketConnect.Admin.Services.Users;
using MarketConnect.Admin.Services.Validation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.AddSqlServerDbContext<ApplicationDbContext>("IdentityDb");

AddMemberServices(builder);
builder.Services.AddHttpContextAccessor();

ConfigureDataProtection(builder);

builder.Services.AddOptions<AdminConsoleOptions>()
    .Bind(builder.Configuration.GetSection("AdminConsole"))
    .Validate(
        options => options.DefaultPageSize is >= AdminConsoleOptions.MinPageSize and <= AdminConsoleOptions.MaxPageSize,
        $"AdminConsole:DefaultPageSize must be between {AdminConsoleOptions.MinPageSize} and {AdminConsoleOptions.MaxPageSize}.")
    .ValidateOnStart();
builder.Services.AddOptions<MarketConnect.Domain.ModerationOptions>()
    .Bind(builder.Configuration.GetSection(MarketConnect.Domain.ModerationOptions.SectionName))
    .Validate(o => o.CaseRetentionYears >= 1 && o.SuspensionRetentionYears >= 1 && !string.IsNullOrWhiteSpace(o.SupportContactUrl),
        "Moderation retention years must be at least 1 and SupportContactUrl must be configured.")
    .ValidateOnStart();

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager<RegistrationSignInManager>()
    .AddDefaultTokenProviders();

// Admin mutations rotate the Identity security stamp. Validate it on every
// authenticated request so a revoked cookie cannot remain valid until the
// framework's default validation interval elapses.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

builder.Services.PostConfigure<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>(
    IdentityConstants.ApplicationScheme, options =>
    {
        var validate = options.Events.OnValidatePrincipal;
        options.Events.OnValidatePrincipal = async context =>
        {
            bool memberSession = context.Principal?.HasClaim(c => c.Type == "member_remember") == true;
            await validate(context);
            if (memberSession) context.ShouldRenew = false;

            if (context.Principal?.Identity?.IsAuthenticated != true) return;

            if (!await IsCurrentSessionAsync(context.Principal, memberSession, context.HttpContext))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            }
        };
    });

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";

    // Stated rather than inherited. HttpOnly and Lax are already the framework defaults;
    // writing them down is the point, because a consumer reading this file should see the
    // decisions rather than have to know what ASP.NET Core picks when nobody chooses.
    options.Cookie.HttpOnly = true;

    // SameSite is deliberately not set here. IdentityServer's ASP.NET Identity integration
    // post-configures this cookie to SameSiteMode.None, after this callback runs, so that it
    // survives the cross-site contexts the protocol needs — front-channel logout iframes and
    // the check-session endpoint. Setting it here would be overwritten and would leave this
    // file claiming a value the application does not use.
    //
    // That makes Secure non-negotiable rather than merely advisable: browsers reject
    // SameSite=None unless the cookie is also Secure, and the previous default of
    // SameAsRequest would have emitted exactly that combination over plain HTTP.
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

    // The framework defaults, made visible. A template cannot know a consumer's risk
    // appetite; it can make sure they are looking at a knob rather than an absence.
    // Revocation does not wait for these — SecurityStampValidator above runs every request.
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
});

var (razorClientUri, blazorClientUri) = ClientUris(builder.Configuration);

IIdentityServerBuilder isBuilder = builder.Services
    .AddIdentityServer(options =>
    {
        options.EmitStaticAudienceClaim = true;
        options.Events.RaiseSuccessEvents = true;
        options.Events.RaiseFailureEvents = true;
        options.Events.RaiseInformationEvents = true;
    })
    .AddAspNetIdentity<ApplicationUser>()
    .AddProfileService<MemberProfileService>()
    .AddConfigurationStore(options =>
    {
        options.ConfigureDbContext = db => db.UseSqlServer(
            builder.Configuration.GetConnectionString("IdentityConfigDb") ??
            "Server=(localdb)\\mssqllocaldb;Database=IdentityConfigDb_DesignTime;Trusted_Connection=True;MultipleActiveResultSets=true",
            sql => sql
                .MigrationsAssembly(typeof(Program).Assembly.FullName)
                .EnableRetryOnFailure());
    })
    .AddOperationalStore(options =>
    {
        options.ConfigureDbContext = db => db.UseSqlServer(
            builder.Configuration.GetConnectionString("IdentityOperationalDb") ??
            "Server=(localdb)\\mssqllocaldb;Database=IdentityOperationalDb_DesignTime;Trusted_Connection=True;MultipleActiveResultSets=true",
            sql => sql
                .MigrationsAssembly(typeof(Program).Assembly.FullName)
                .EnableRetryOnFailure());

        // Off by default, which means expired authorisation codes, refresh tokens and
        // reference tokens accumulate in PersistedGrants forever. The symptom arrives
        // months later as slow token operations, and the cause is a one-line opt-in.
        options.EnableTokenCleanup = true;
        options.TokenCleanupInterval = 3600; // seconds; stated rather than inherited

        // RemoveConsumedTokens is deliberately left off: it discards refresh tokens once
        // used, which also discards the evidence reuse detection relies on. That is a
        // consumer's call, not a default worth propagating.
    });

ConfigureSigning(builder, isBuilder);

// Registered after AddAspNetIdentity, whose SecurityStampValidatorCallback.UpdatePrincipal carries the
// IdentityServer session claims (idp, amr, auth_time and the rest) onto the refreshed principal. That
// callback still runs first; the member session claims are then restored only if it left them out.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    Func<SecurityStampRefreshingPrincipalContext, Task>? identityServerRefresh = options.OnRefreshingPrincipal;
    options.OnRefreshingPrincipal = async context =>
    {
        if (identityServerRefresh != null)
            await identityServerRefresh(context);

        if (context.NewPrincipal?.Identity is not ClaimsIdentity identity)
            return;
        foreach (string claimType in new[] { "member_remember", MemberClient.SessionVersionClaim })
        {
            if (!identity.HasClaim(c => c.Type == claimType)
                && context.CurrentPrincipal?.FindFirst(claimType) is { } claim)
                identity.AddClaim(new Claim(claim.Type, claim.Value, claim.ValueType, claim.Issuer, claim.OriginalIssuer));
        }
    };
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<ConfigurationDbContext>("ConfigurationDb")
    .AddDbContextCheck<PersistedGrantDbContext>("OperationalDb");

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SysAdminOnly", policy => policy.RequireRole(Config.SysAdminRole));

    // Protection by omission. An endpoint that declares no authorisation is denied rather
    // than served, so a page added outside the /Admin convention fails closed. Everything
    // meant to be reachable anonymously says so: the [AllowAnonymous] pages under /Account
    // and /Error, the root redirect below, and the health endpoints in ServiceDefaults.
    // Duende's protocol endpoints are unaffected — UseIdentityServer runs before
    // UseAuthorization and terminates those requests first.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddRazorPages(options => { options.Conventions.AuthorizeFolder("/Admin", "SysAdminOnly"); });

builder.Services.AddIdentityServerAdminServices();

// Host-owned adapters for the persistence ports the admin-services library defines. The library
// stays free of any reference to ApplicationDbContext/ApplicationUser; these are the only classes
// that bridge the two.
builder.Services.AddScoped<IIdentityUserAdministrationStore, EfIdentityUserAdministrationStore>();
builder.Services.AddScoped<IRoleAdministrationStore, EfRoleAdministrationStore>();
builder.Services.AddScoped<IAdminAuditStore, EfAdminAuditStore>();
builder.Services.AddScoped<ISecretRevealStore, EfSecretRevealStore>();
builder.Services.AddScoped<IIdentityDiagnosticsStore, EfIdentityDiagnosticsStore>();

builder.Services.AddScoped<IDatabaseSchemaReadinessValidator, DatabaseSchemaReadinessValidator>();

WebApplication app = builder.Build();

if (args.Contains("--bootstrap-admin"))
{
    await AdminBootstrapper.BootstrapSysAdminAsync(app.Services, app.Configuration);
    return;
}

await InitializeDatabasesAsync(app);

await DevelopmentSeeder.SeedIfDevelopmentAsync(app.Environment, async () =>
{
    using IServiceScope scope = app.Services.CreateScope();
    IServiceProvider services = scope.ServiceProvider;

    ApplicationDbContext identityDb = services.GetRequiredService<ApplicationDbContext>();
    ConfigurationDbContext configDb = scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>();
    PersistedGrantDbContext operationalDb = scope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>();

    UserManager<ApplicationUser> userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    RoleManager<IdentityRole> roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

    // All seed credentials are development-only values now that runtime admin bootstrapping
    // is decoupled into --bootstrap-admin. They are demanded when this seed runs, not on every start.
    string sysAdminEmail = app.Configuration.Required("Seed:SysAdminEmail");
    string sysAdminPassword = app.Configuration.Required("Seed:SysAdminPassword");
    string razorClientSecret = app.Configuration.Required("Clients:RazorSecret");
    string blazorClientSecret = app.Configuration.Required("Clients:BlazorSecret");
    string testUserPassword = app.Configuration.Required("Seed:TestUserPassword");

    var seedClients = new List<SeedClientSpec>
    {
        new("razorclient", "Example Razor Client", razorClientUri, razorClientSecret),
        new("blazorclient", "Example Blazor Client", blazorClientUri, blazorClientSecret)
    };

    // Duende's own Client defaults are these same three values, so leaving the section unset
    // in configuration changes nothing observable — it exists as a documented, effective knob
    // for a consumer who wants shorter-lived tokens, not as a mandatory setting.
    var tokenLifetimes = new TokenLifetimes(
        app.Configuration.GetValue(
            "IdentityServer:TokenLifetimes:AccessTokenLifetimeSeconds",
            TokenLifetimes.Default.AccessTokenLifetimeSeconds),
        app.Configuration.GetValue(
            "IdentityServer:TokenLifetimes:IdentityTokenLifetimeSeconds",
            TokenLifetimes.Default.IdentityTokenLifetimeSeconds),
        app.Configuration.GetValue(
            "IdentityServer:TokenLifetimes:AuthorizationCodeLifetimeSeconds",
            TokenLifetimes.Default.AuthorizationCodeLifetimeSeconds));

    await SeedData.SeedAsync(
        identityDb,
        configDb,
        operationalDb,
        userManager,
        roleManager,
        seedClients,
        sysAdminEmail,
        sysAdminPassword,
        testUserPassword,
        tokenLifetimes);
    if (app.Configuration["Clients:MemberSecret"] is { Length: > 0 } secret)
        await MemberClient.SeedAsync(configDb, app.Configuration.Required("Clients:MemberUri"), secret);
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseStatusCodePagesWithReExecute("/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("X-Frame-Options", "SAMEORIGIN");
    context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseIdentityServer();
app.UseAuthorization();

// Anonymous on purpose: challenging here would hand the login page returnUrl=/ when the
// console is where the user is actually going. The challenge happens at /Admin instead.
app.MapGet("/", () => Results.Redirect("/Admin")).ExcludeFromDescription().AllowAnonymous();

app.MapRazorPages();
app.MapMemberSessionCheck();
app.MapDefaultEndpoints();

app.Run();

static async Task<bool> IsCurrentSessionAsync(ClaimsPrincipal principal, bool memberSession, HttpContext http)
{
    string? subjectId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value;
    if (string.IsNullOrEmpty(subjectId)) return false;

    var db = http.RequestServices.GetRequiredService<ApplicationDbContext>();
    var timeProvider = http.RequestServices.GetRequiredService<TimeProvider>();
    var current = await db.Users.AsNoTracking()
        .Where(u => u.Id == subjectId)
        .Select(u => new { u.LockoutEnd, u.EmailConfirmed, u.RegistrationConsentUtc, u.SessionVersion })
        .SingleOrDefaultAsync(http.RequestAborted);
    if (current is null
        || (current.LockoutEnd.HasValue && current.LockoutEnd.Value > timeProvider.GetUtcNow()))
        return false;

    if (!memberSession) return true;
    return Guid.TryParse(principal.FindFirst(MemberClient.SessionVersionClaim)?.Value, out var version)
        && version != Guid.Empty && current.EmailConfirmed && current.RegistrationConsentUtc != null
        && current.SessionVersion == version;
}

static async Task InitializeDatabasesAsync(WebApplication app)
{
    await using (AsyncServiceScope migrationScope = app.Services.CreateAsyncScope())
    {
        // Runs first and only in Development, so a fresh clone reaches a running host with a
        // single `dotnet run --project AppHost` rather than a manual migration-bundle step. The
        // readiness check right after this would otherwise fail closed on that same empty schema.
        await DevelopmentSeeder.ApplyDevelopmentMigrationsAsync(
            app.Environment,
            migrationScope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            migrationScope.ServiceProvider.GetRequiredService<ConfigurationDbContext>(),
            migrationScope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>());
    }

    await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
    {
        // Deployment applies reviewed migration bundles. The web process only verifies
        // readiness and must do so before any environment-specific seed operation. In
        // Development the migrations just above make this a no-op; it still runs there so
        // Development exercises the same gate Production relies on.
        await scope.ServiceProvider
            .GetRequiredService<IDatabaseSchemaReadinessValidator>()
            .EnsureReadyAsync();
    }
}

static void ConfigureSigning(WebApplicationBuilder builder, IIdentityServerBuilder isBuilder)
{
    if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
        isBuilder.AddDeveloperSigningCredential(false);
    else
    {
        string? certPath = builder.Configuration["IdentityServer:SigningCertificatePath"];
        string? certPassword = builder.Configuration["IdentityServer:SigningCertificatePassword"];
        if (string.IsNullOrWhiteSpace(certPath) || string.IsNullOrWhiteSpace(certPassword))
            throw new InvalidOperationException(
                "IdentityServer:SigningCertificatePath and IdentityServer:SigningCertificatePassword are required outside Development.");

        string resolvedCertPath = Path.IsPathRooted(certPath)
            ? certPath
            : Path.Combine(builder.Environment.ContentRootPath, certPath);
        X509Certificate2 cert = Pkcs12CertificateLoader.LoadFromFile(resolvedCertPath, certPassword);
        isBuilder.AddSigningCredential(cert);
    }
}

static void ConfigureDataProtection(WebApplicationBuilder builder)
{
    IDataProtectionBuilder dataProtection = builder.Services
        .AddDataProtection()
        .SetApplicationName("IdentityServerProject")
        .PersistKeysToDbContext<ApplicationDbContext>();

    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
    {
        string? certificatePath = builder.Configuration["DataProtection:CertificatePath"];
        string? certificatePassword = builder.Configuration["DataProtection:CertificatePassword"];
        if (string.IsNullOrWhiteSpace(certificatePath) || string.IsNullOrWhiteSpace(certificatePassword))
            throw new InvalidOperationException(
                "DataProtection:CertificatePath and DataProtection:CertificatePassword are required outside Development.");

        string resolvedCertificatePath = Path.IsPathRooted(certificatePath)
            ? certificatePath
            : Path.Combine(builder.Environment.ContentRootPath, certificatePath);
        try
        {
            X509Certificate2 certificate = Pkcs12CertificateLoader.LoadFromFile(
                resolvedCertificatePath,
                certificatePassword);
            dataProtection.ProtectKeysWithCertificate(certificate);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                "The configured Data Protection certificate could not be loaded.", ex);
        }
    }
}

static (AbsoluteHttpUri Razor, AbsoluteHttpUri Blazor) ClientUris(IConfiguration configuration)
{
    var razorClientUri = AbsoluteHttpUri.Create(configuration["Clients:RazorClientUri"]
                                                ?? "https://localhost"); // Fallback for design-time tools
    var blazorClientUri = AbsoluteHttpUri.Create(configuration["Clients:BlazorClientUri"]
                                                 ?? "https://localhost"); // Fallback for design-time tools
    return (razorClientUri, blazorClientUri);
}

static void AddMemberServices(WebApplicationBuilder builder)
{
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddScoped<RegistrationService>();
    builder.Services.AddScoped<MemberAccess>();
    builder.Services.AddScoped<ReviewerAdministration>();
    builder.Services.AddScoped<ModeratorAdministration>();
    builder.Services.AddScoped<SuspensionAdministration>();
    builder.Services.AddScoped<MarketConnect.Data.RequestWorkflow>();
    builder.Services.AddScoped<MarketConnect.Data.ExchangeWorkflow>();
    builder.Services.AddScoped<MarketConnect.Data.RequestSuspensionNotifier>();
    builder.Services.AddScoped<MarketConnect.Data.ExchangeSuspensionNotifier>();
    builder.Services.AddScoped<MarketConnect.Data.ICounterpartySuspensionNotifier, MarketConnect.Data.CompositeSuspensionNotifier>();
    builder.Services.AddDbContext<MarketConnect.Data.MarketConnectDbContext>(options =>
        options.UseSqlServer(builder.Configuration.GetConnectionString("MarketConnectDb")));
    builder.Services.AddScoped<MarketConnect.Data.VerificationWorkflow>();
    builder.Services.AddScoped<MarketConnect.Data.ModerationWorkflow>();
    builder.Services.AddSingleton<SharingSchemaGate>();
    builder.Services.AddScoped<RegistrationMailDelivery>();
    builder.Services.AddSingleton<IRegistrationMailSender, LocalRegistrationMailSender>();
    if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Registration:Enabled"))
        builder.Services.AddHostedService<RegistrationMailWorker>();
}

public partial class Program;

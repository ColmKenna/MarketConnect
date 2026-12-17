# MarketConnect

Open `MarketConnect.slnx` with .NET 11. Aspire runs two web hosts and a SQL Server container.

| Project | Path | Responsibility |
| --- | --- | --- |
| MarketConnect.Domain | `src/MarketConnect.Domain` | Sharing profiles, visibility rules and denied profile writes. |
| MarketConnect.App | `src/MarketConnect.App` | Member sign-in, sharing home, profile views and privacy settings. |
| MarketConnect.Data | `src/MarketConnect.Data` | SQL Server persistence for the domain. Its only project reference is Domain. |
| MarketConnect.Admin | `src/MarketConnect.Admin` | Duende IdentityServer, ASP.NET Core Identity and the Razor Pages console at /Admin. |
| MarketConnect.Admin.Services | `src/MarketConnect.Admin.Services` | Identity administration services independent of the web host. |
| MarketConnect.AppHost | `src/MarketConnect.AppHost` | Aspire orchestration and database connections. |
| MarketConnect.ServiceDefaults | `src/MarketConnect.ServiceDefaults` | Shared telemetry and health checks. |
| MarketConnect.App.UnitTests | `tests/unit/MarketConnect.App.UnitTests` | Fast member domain and authentication unit tests. |
| MarketConnect.Admin.UnitTests | `tests/unit/MarketConnect.Admin.UnitTests` | Fast admin service, policy, validation, and page model unit tests. |
| MarketConnect.App.IntegrationTests | `tests/integration/MarketConnect.App.IntegrationTests` | Member SQL Server and WebApplicationFactory integration tests. |
| MarketConnect.Admin.IntegrationTests | `tests/integration/MarketConnect.Admin.IntegrationTests` | Admin WebApplicationFactory, SQLite, and SQL Server integration tests. |
| Playwright E2E suite | `tests/e2e` | Chromium end-to-end journeys against both running hosts. |

## Application database

Aspire supplies `MarketConnectDb` only to the member app. The `Profiles` table has a unique
issuer and subject pair. Profiles start private. Other members currently see only the profile
name and verification status in either mode. `ProfileWriteDenials` permanently records the
actor and target profile IDs, time, action and outcome independently of the request transaction.

For standalone EF commands, set `ConnectionStrings__MarketConnectDb` in the shell to the
intended development database. Check the server and database before applying the existing
migrations. EF tooling has no default LocalDB target.

```pwsh
dotnet tool restore
dotnet ef dbcontext info --context MarketConnectDbContext --project src/MarketConnect.Data --startup-project src/MarketConnect.App
dotnet ef database update --context MarketConnectDbContext --project src/MarketConnect.Data --startup-project src/MarketConnect.App
```

For deployment, apply the `sharing` bundle to `MarketConnectDb` as described below.
The admin host retains the original data protection application name and secret reveal
purpose so existing keys can still be used. Development account names are unchanged.

## Identity databases

1. **`ApplicationDbContext`** (Database: `IdentityDb`):
   - ASP.NET Core Identity (Users, Roles, UserClaims, UserRoles, Logins, Tokens).
   - Administrative audit log entries (`AuditLogEntry`).
   - Bound secret reveal metadata (`SecretRevealRecord`).
   - ASP.NET Core Data Protection key repository (`DataProtectionKeys`).
2. **`ConfigurationDbContext`** (Database: `IdentityConfigDb`):
   - Duende IdentityServer configuration store (Clients, Identity Resources, API Resources, API Scopes).
3. **`PersistedGrantDbContext`** (Database: `IdentityOperationalDb`):
   - Duende IdentityServer operational store (Authorization codes, refresh tokens, reference tokens, user consent, signing keys).

---

## Prerequisites

- [.NET 11 SDK](https://dotnet.microsoft.com/download) (feature band `11.0.100` or later, per `global.json`)
- [Docker Desktop](https://www.docker.com/) or a compatible container runtime — required both for the .NET Aspire SQL Server container and for the SQL Server integration tests
- [PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) (`pwsh`) — required to run `scripts/Create-MigrationBundles.ps1`. Pre-installed on GitHub Actions' `ubuntu-latest` runners; install locally with `dotnet tool install --global PowerShell` if `pwsh` is not already on your `PATH`.
- Node.js 24 and npm for the Chromium journey and admin component tests.

---

## Getting Started

### 1. Configure User Secrets

Before launching via Aspire, configure the required development secrets for `AppHost`:

```pwsh
cd src/MarketConnect.AppHost

dotnet user-secrets set "Parameters:sql-password"            "YourStrong@SA!Password"
dotnet user-secrets set "Parameters:razor-client-secret"     "dev-secret-for-razor-client"
dotnet user-secrets set "Parameters:blazor-client-secret"    "dev-secret-for-blazor-client"
dotnet user-secrets set "Parameters:member-client-secret"    "dev-secret-for-member-client"
dotnet user-secrets set "Parameters:seed-sysadmin-password"  "SysAdminPass123!"
dotnet user-secrets set "Parameters:seed-test-user-password" "TestUserPass123!"
cd ../..
```

None of these have a built-in default. AppHost fails fast naming the missing key rather than
falling back to a committed credential.

### 2. Run the Solution (.NET Aspire)

The AppHost uses Aspire 17.0.1. If you have an older Aspire CLI on your PATH, run `aspire update --self` before starting the AppHost.

```pwsh
dotnet run --project src/MarketConnect.AppHost
```

Aspire will output the URL for the **Aspire Dashboard**, from which you can monitor logs, traces, metrics, and inspect running endpoints.

To enable test registrations, set `Registration:Enabled` to `true` in AppHost user secrets
and restart AppHost. Open the member app and select **Create an account**. Use the Mailpit
inbox in the dashboard to confirm a test address, then sign in. Development applies
migrations automatically. See [Database Migrations](#database-migrations) for deployment.

### 3. Default Ports & Endpoints

| Service | Port / URL | Description |
|---|---|---|
| **Application** | `https://localhost:5010` | Member home, sharing profiles and development health endpoints |
| **IdentityServer Host** | `https://localhost:5001` | OIDC discovery endpoint (`/.well-known/openid-configuration`) & Admin Console (`/Admin`) |
| **Aspire Dashboard** | Dynamic (see console output) | Telemetry, logs, and distributed application management |

### 4. Development Seed Data

In **Development only**, the host seeds a small amount of example data so the console is usable
immediately. No seeding of any kind occurs in other environments.

AppHost supplies the secret and origin for the `marketconnect-member` OIDC client.
The admin host also seeds two example registrations, `razorclient` and `blazorclient`.
Neither is wired to MarketConnect.App. Replace them through **Admin → Clients**
when configuring a real application.

A development administrator and a standard test user are also seeded:

| Account | Email | Password source | Role |
|---|---|---|---|
| System Administrator | `Seed:SysAdminEmail` (`admin@sales.local` in `appsettings.Development.json`) | `Seed:SysAdminPassword`, from `Parameters:seed-sysadmin-password` | `SysAdmin` |
| Standard Test User | `testuser@sales.local` | `Seed:TestUserPassword`, from `Parameters:seed-test-user-password` | *(none)* |

---

## Creating the First Administrator

Outside Development, **no administrator is created at startup**. This is deliberate: seeding an
administrator on every boot means an account you delete or demote through the console reappears
the next time the process restarts, silently undoing a revocation.

Instead, provision the first administrator with an explicit one-time command. It connects
directly to `IdentityDb`, so the schema must already exist (migration bundles applied) and the
connection string must be supplied — outside Aspire nothing injects it for you:

```pwsh
dotnet user-secrets set "AdminBootstrap:Email"    "admin@your-company.example"
dotnet user-secrets set "AdminBootstrap:Password" "<a strong password>"

$env:ConnectionStrings__IdentityDb = "Server=...;Database=IdentityDb;User ID=...;Password=...;TrustServerCertificate=True"
dotnet run --project src/MarketConnect.Admin -- --bootstrap-admin
```

Credentials come from configuration — user secrets, environment variables, or your platform's
secret store. Without a reachable `IdentityDb` the command fails with
`ConnectionString is missing ... 'ConnectionStrings:IdentityDb'` before it does any work.

The command:

- creates the `SysAdmin` role if it does not yet exist;
- creates the user and assigns the role;
- **refuses to modify an account that already exists** — it logs a warning and exits without
  touching passwords or role assignments, so it can never be used to re-elevate a demoted user;
- exits the process when finished rather than continuing into normal web startup.

It falls back to `Seed:SysAdminEmail` / `Seed:SysAdminPassword` when the `AdminBootstrap:*` keys
are not set.

---

## Database Migrations

| Bundle | Database | Migrations |
|---|---|---|
| identity | IdentityDb | src/MarketConnect.Admin/Migrations/Application |
| configuration | IdentityConfigDb | src/MarketConnect.Admin/Migrations/Configuration |
| operational | IdentityOperationalDb | src/MarketConnect.Admin/Migrations/Operational |
| sharing | MarketConnectDb | src/MarketConnect.Data/Migrations |

### First Run with .NET Aspire

**In Development, both hosts apply their pending migrations.** A fresh clone with the
required secrets configured reaches a running application with a single
`dotnet run --project src/MarketConnect.AppHost`. Re-running is a no-op once the schema is current.

**Outside Development, apply migrations before starting the hosts.** Each host checks its
databases and refuses to start with pending migrations. Schema changes stay a
deployment step there, applied through the reviewed bundles below.

The rest of this section is therefore for **Staging, Production, and any environment where you want
to rehearse the deployment path** rather than for ordinary local development.

From the repository root, build the bundles:

```pwsh
dotnet tool restore
./scripts/Create-MigrationBundles.ps1
```

With AppHost still running, use its active SQL Server container and the AppHost SQL password to run
the bundles in order. This snippet discovers Aspire's dynamically assigned host port and does not
print the password:

```pwsh
$sqlContainer = docker ps --filter "name=sqlserver" --format "{{.Names}}" | Select-Object -First 1
if (-not $sqlContainer) { throw "No running AppHost SQL Server container was found." }

$sqlPort = (docker port $sqlContainer 1433/tcp | Select-Object -First 1) -replace '^.*:', ''
$secretLine = dotnet user-secrets list --project src/MarketConnect.AppHost/MarketConnect.AppHost.csproj |
    Where-Object { $_ -match '^Parameters:sql-password\s*=\s*(.+)$' } |
    Select-Object -First 1
if (-not $secretLine) { throw "The AppHost SQL password is not configured." }
$sqlPassword = [regex]::Match($secretLine, '^Parameters:sql-password\s*=\s*(.+)$').Groups[1].Value

function Invoke-MigrationBundle([string] $bundle, [string] $database) {
    $connection = [System.Data.Common.DbConnectionStringBuilder]::new()
    $connection['Data Source'] = "127.0.0.1,$sqlPort"
    $connection['Initial Catalog'] = $database
    $connection['User ID'] = 'sa'
    $connection['Password'] = $sqlPassword
    $connection['TrustServerCertificate'] = 'True'
    $file = if ($IsWindows) { "$bundle.exe" } else { $bundle }
    & "./artifacts/migrations/$file" --connection $connection.ConnectionString
    if ($LASTEXITCODE -ne 0) { throw "$bundle migration bundle failed." }
}

Invoke-MigrationBundle identity IdentityDb
Invoke-MigrationBundle configuration IdentityConfigDb
Invoke-MigrationBundle operational IdentityOperationalDb
Invoke-MigrationBundle sharing MarketConnectDb
```

After all four commands report `Done.`, restart AppHost.
The bundles are idempotent, so it is safe to run them again when
deploying a new migration.

### Generating Migration Bundles for Production

Build the four framework-dependent bundles with PowerShell 7. Install the matching .NET
runtime on the deployment runner. Supply the intended database with `--connection` for each bundle.

```pwsh
./scripts/Create-MigrationBundles.ps1 -OutputDir "artifacts/migrations"
```

---

## Testing

```pwsh
# Whole solution
dotnet test MarketConnect.slnx

# Fast unit tests only (no Docker required)
dotnet test tests/unit/MarketConnect.Admin.UnitTests/MarketConnect.Admin.UnitTests.csproj
dotnet test tests/unit/MarketConnect.App.UnitTests/MarketConnect.App.UnitTests.csproj

# Integration suites
dotnet test tests/integration/MarketConnect.Admin.IntegrationTests/MarketConnect.Admin.IntegrationTests.csproj
dotnet test tests/integration/MarketConnect.App.IntegrationTests/MarketConnect.App.IntegrationTests.csproj

```

**Docker must be running.** A portion of the suite provisions real SQL Server containers via
Testcontainers to cover migration adoption, concurrency, and cross-instance behaviour that an
in-memory provider cannot represent. Without a container runtime those tests fail to connect
rather than skipping.

### Member browser tests

Run from the repository root with Docker running, a .NET HTTPS development certificate
and ports 15501 and 15510 free. The runner starts both Debug hosts on localhost and creates
disposable SQL Server and Mailpit containers. It uses its own credentials and databases.

```pwsh
dotnet dev-certs https
dotnet build MarketConnect.slnx
cd tests/e2e
npm ci
npm run install:browser
npm run test:e2e
cd ../..
```

On Linux, use `npm run install:browser -- --with-deps` to install Chromium system libraries.
The CI workflow runs this journey separately after `dotnet test`. It covers registration,
confirmation, direct-link sign-in, owner and reader visibility, privacy changes, denied
writes, antiforgery and sign-out.

### Admin component tests

```pwsh
cd src/MarketConnect.Admin
npm install
npm run test:admin-ui
```

---

## Configuration Reference

When running the member host outside Aspire, configure `Identity__Authority` with the
IdentityServer HTTPS origin and `Identity__ClientSecret` with the secret registered for
`marketconnect-member`. Set `ConnectionStrings__MarketConnectDb` separately. For local
development the Admin host uses `Clients__MemberUri` and `Clients__MemberSecret` to seed
that client. Keep client secrets outside source control.

Key configuration sections in `MarketConnect.Admin`:

```json
{
  "AdminConsole": {
    "DefaultPageSize": 10
  },
  "Clients": {
    "RazorClientUri": "https://localhost:5001",
    "BlazorClientUri": "https://localhost:5002",
    "RazorSecret": "<secret>",
    "BlazorSecret": "<secret>"
  },
  "Seed": {
    "SysAdminEmail": "admin@sales.local",
    "SysAdminPassword": "<password>",
    "TestUserPassword": "<password>"
  },
  "AdminBootstrap": {
    "Email": "<administrator email>",
    "Password": "<password>"
  },
  "DataProtection": {
    "CertificatePath": "path/to/cert.pfx",
    "CertificatePassword": "<cert-password>"
  },
  "IdentityServer": {
    "SigningCertificatePath": "path/to/signing-cert.pfx",
    "SigningCertificatePassword": "<cert-password>"
  }
}
```

The `Clients` and `Seed` sections are consumed only by the Development seeder. `AdminBootstrap`
is read only by `--bootstrap-admin`. The two certificate sections are required in every
environment except Development and Testing.

---

## Production Checklist

- [ ] `IdentityServer:SigningCertificatePath` and password configured — the host will not start without them.
- [ ] `DataProtection:CertificatePath` and password configured, so the key ring is encrypted at rest.
- [ ] All four migration bundles applied to their databases, including `sharing` on `MarketConnectDb`.
- [ ] The member client has the deployed HTTPS origin, sign-in and sign-out callbacks, and access to `openid` and `sharing_profile`.
- [ ] First administrator created with `--bootstrap-admin`, and the bootstrap credentials removed from configuration afterwards.
- [ ] Real client registrations created through **Admin → Clients**, and the `razorclient` / `blazorclient` development placeholders deleted.
- [ ] A Duende IdentityServer license configured if you exceed the free tier — see below.

---

## License

The original template code is licensed under the [MIT License](LICENSE).

> [!IMPORTANT]
> **Duende IdentityServer is a commercial product**, separately licensed by Duende Software and not
> covered by this repository's MIT license. It is free for development and testing, and for
> qualifying companies and open-source projects, but production use otherwise requires a paid
> license. Review the [Duende licensing terms](https://duendesoftware.com/products/identityserver)
> before deploying, and configure a license key per Duende's instructions once you have one.

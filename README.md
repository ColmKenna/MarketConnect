# MarketConnect

Open `MarketConnect.slnx` with .NET 11. Aspire runs two web hosts and a SQL Server container.

| Project | Responsibility |
| --- | --- |
| MarketConnect.Domain | Business rules and entities. No infrastructure dependencies. Empty until the first domain story. |
| MarketConnect.App | Application web host with development health endpoints. |
| MarketConnect.Data | SQL Server persistence for the domain. Its only project reference is Domain. |
| MarketConnect.Admin | Duende IdentityServer, ASP.NET Core Identity and the Razor Pages console at /Admin. |
| MarketConnect.Admin.Services | Identity administration services independent of the web host. |
| MarketConnect.Admin.Tests | Admin unit and integration tests. |
| MarketConnect.AppHost | Aspire orchestration and database connections. |
| MarketConnect.ServiceDefaults | Shared telemetry and health checks. |

## Application database

Only the app receives the MarketConnectDb connection from Aspire. For standalone use set
`ConnectionStrings__MarketConnectDb`. The app has no tables or initial migration yet.
After introducing the first entity, run these commands from the repository root with
the connection string configured for a development database.

```pwsh
dotnet tool restore
dotnet ef migrations add InitialCreate --context MarketConnectDbContext --project MarketConnect.Data --startup-project MarketConnect.App --output-dir Migrations
dotnet ef database update --context MarketConnectDbContext --project MarketConnect.Data --startup-project MarketConnect.App
```

The bundle script and startup migration steps below apply only to the identity stores.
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
- Node.js (v18+) *optional, only needed for the front-end component tests in `MarketConnect.Admin`*

---

## Getting Started

### 1. Configure User Secrets

Before launching via Aspire, configure the required development secrets for `AppHost`:

```pwsh
cd MarketConnect.AppHost

dotnet user-secrets set "Parameters:sql-password"            "YourStrong@SA!Password"
dotnet user-secrets set "Parameters:razor-client-secret"     "dev-secret-for-razor-client"
dotnet user-secrets set "Parameters:blazor-client-secret"    "dev-secret-for-blazor-client"
dotnet user-secrets set "Parameters:seed-sysadmin-password"  "SysAdminPass123!"
dotnet user-secrets set "Parameters:seed-test-user-password" "TestUserPass123!"
cd ..
```

None of these have a built-in default. AppHost fails fast naming the missing key rather than
falling back to a committed credential.

### 2. Run the Solution (.NET Aspire)

The AppHost uses Aspire 17.0.1. If you have an older Aspire CLI on your PATH, run `aspire update --self` before starting the AppHost.

```pwsh
dotnet run --project MarketConnect.AppHost
```

Aspire will output the URL for the **Aspire Dashboard**, from which you can monitor logs, traces, metrics, and inspect running endpoints.

That is the whole first run. In Development the host applies all pending migrations itself before
serving, so a fresh clone needs no migration-bundle step and no manual port discovery — see
[Database Migrations](#database-migrations) for the deployment path used outside Development.

### 3. Default Ports & Endpoints

| Service | Port / URL | Description |
|---|---|---|
| **Application** | `https://localhost:5010` | Development health endpoints (`/health`, `/alive`) |
| **IdentityServer Host** | `https://localhost:5001` | OIDC discovery endpoint (`/.well-known/openid-configuration`) & Admin Console (`/Admin`) |
| **Aspire Dashboard** | Dynamic (see console output) | Telemetry, logs, and distributed application management |

### 4. Development Seed Data

In **Development only**, the host seeds a small amount of example data so the console is usable
immediately. No seeding of any kind occurs in other environments.

The admin host seeds two example registrations, `razorclient` and `blazorclient`.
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
dotnet run --project MarketConnect.Admin -- --bootstrap-admin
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

Each `DbContext` has dedicated migrations under `MarketConnect.Admin/Migrations`:
- `Migrations/Application` (`ApplicationDbContext`)
- `Migrations/Configuration` (`ConfigurationDbContext`)
- `Migrations/Operational` (`PersistedGrantDbContext`)

### First Run with .NET Aspire

**In Development, nothing here is required.** The host applies pending migrations for all three
contexts itself on startup, so a fresh clone reaches a running application with a single
`dotnet run --project MarketConnect.AppHost`. Re-running is a no-op once the schema is current.

**Outside Development the host never creates or migrates schemas.** It verifies migration state and
refuses to start when anything is pending, naming the bundle to run. Schema changes stay a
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
$secretLine = dotnet user-secrets list --project MarketConnect.AppHost/MarketConnect.AppHost.csproj |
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
    & "./artifacts/migrations/$bundle.exe" --connection $connection.ConnectionString
    if ($LASTEXITCODE -ne 0) { throw "$bundle migration bundle failed." }
}

Invoke-MigrationBundle identity IdentityDb
Invoke-MigrationBundle configuration IdentityConfigDb
Invoke-MigrationBundle operational IdentityOperationalDb
```

After all three commands report `Done.`, restart the `identityserver` resource in the Aspire
Dashboard (or restart AppHost). The bundles are idempotent, so it is safe to run them again when
deploying a new migration.

### Generating Migration Bundles for Production

Use the provided PowerShell script to build self-contained EF Core migration executables for CI/CD deployments:

```pwsh
./scripts/Create-MigrationBundles.ps1 -OutputDir "artifacts/migrations"
```

---

## Testing

```pwsh
# Whole solution
dotnet test MarketConnect.slnx

# The admin services, page models, and integration suites
dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj

```

**Docker must be running.** A portion of the suite provisions real SQL Server containers via
Testcontainers to cover migration adoption, concurrency, and cross-instance behaviour that an
in-memory provider cannot represent. Without a container runtime those tests fail to connect
rather than skipping.

Front-end component tests for the admin console pages are run separately with Node:

```pwsh
cd MarketConnect.Admin
npm install
npm run test:admin-ui
```

---

## Configuration Reference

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
- [ ] All three migration bundles applied to their databases.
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

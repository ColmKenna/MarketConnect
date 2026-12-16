---
generated_by: aspire-story-planner
map_version: 1
updated: 2026-12-14T23:10
---

# Solution map

## M4 planning supplement

**Scanned at:** 4651e66 · 2026-12-15
**Watch:** MarketConnect.slnx, Directory.Packages.props, MarketConnect.AppHost/, MarketConnect.Admin/, MarketConnect.Admin.Services/, MarketConnect.Admin.Tests/, MarketConnect.App/, MarketConnect.App.Tests/, MarketConnect.Data/, MarketConnect.Domain/
**Coverage:** partial review of staff access, audit, profile and discovery. No runtime or live database inspection. Earlier sections retain their original dates.

- MarketConnect.Domain/SharingProfile.cs has one IsVerified flag, LocalityId and LocationPromptDismissed. M3 added listing pages, Discovery.cs and the DiscoverListings migration. This supersedes the older inventory below. MarketConnect.App/Pages/_Offer.cshtml distinguishes Member and Visitor summaries.
- MarketConnect.Admin/Data/ApplicationUser.cs owns FullName. Registration/MemberClient.cs includes name and profile_name. MarketConnect.Admin.Tests/Infrastructure/AdminAuthorizationIntegrationTests.cs asserts SysAdminOnly for every /Admin page. Data/Adapters/EfRoleAdministrationStore.cs in the staff host manages Identity roles. M4 reviewer permission and assignment rules are proposed.
- MarketConnect.Admin.Services/AuditLogs/AuditWriter.cs logs a persistence failure and allows the caller to continue. Protecting evidence requires stronger guarantees. MarketConnect.App.Tests/DiscoveryPageTests.cs, DiscoveryTests.cs and discover.e2e.cjs cover HTTP, SQL and browser behaviour. See the [merged M3 evidence](03-discover/traceability.md).

Story-local scan. Paths relative to repository root. Check watches and pointers before reuse.

## root

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.slnx, *.csproj, MarketConnect.AppHost/, global.json, Directory.Packages.props
**Coverage:** partial: Join-related paths only, no runtime inspection

SDK 11.0.100 in global.json. Central versions in Directory.Packages.props. Project inventory from git ls-files — MarketConnect.slnx, MarketConnect.Admin/MarketConnect.Admin.csproj, MarketConnect.Admin.Services/MarketConnect.Admin.Services.csproj, MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj, MarketConnect.App/MarketConnect.App.csproj, MarketConnect.AppHost/MarketConnect.AppHost.csproj, MarketConnect.Data/MarketConnect.Data.csproj, MarketConnect.Domain/MarketConnect.Domain.csproj, MarketConnect.ServiceDefaults/MarketConnect.ServiceDefaults.csproj

## aspire

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.slnx, MarketConnect.AppHost/, MarketConnect.ServiceDefaults/, Directory.Packages.props
**Coverage:** partial: Join-related paths only, no runtime inspection

MarketConnect.AppHost/AppHost.cs registers identityserver and marketconnect-app with separate SQL databases. Directory.Packages.props pins Aspire.Hosting.AppHost 17.0.1.

## identity

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.Admin/, Directory.Packages.props
**Coverage:** partial: Join-related paths only, no runtime inspection

MarketConnect.Admin/Program.cs uses ASP.NET Identity, EF stores and IdentityServer. Data/ApplicationUser.cs has FullName. Pages/Account/Login.cshtml.cs uses username and nonpersistent sign-in.

## frontend:marketconnect-app

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.App/, MarketConnect.Data/, MarketConnect.AppHost/
**Coverage:** partial: Join-related paths only, no runtime inspection

MarketConnect.App/Program.cs registers SQL and maps default endpoints. MarketConnect.Data/MarketConnectDbContext.cs has an empty context body.

## tests

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.Admin.Tests/, MarketConnect.slnx
**Coverage:** partial: Join-related paths only, no runtime inspection

MarketConnect.Admin.Tests/Infrastructure/AdminSmokeTests.cs uses xUnit, AdminWebFactory and AngleSharp.

## conventions

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.slnx, .editorconfig
**Coverage:** partial: Join-related paths only, no runtime inspection

Local branch main. Recent git subjects at 438a5b3 and d152ea0 are plain descriptions. No tracker convention inferred.

## precedents

**Scanned at:** 438a5b3b73ba · 2026-12-14
**Watch:** MarketConnect.Admin/Pages/Account/
**Coverage:** partial: Join-related paths only, no runtime inspection

MarketConnect.Admin/Pages/Account/Login.cshtml.cs validates returns. Logout.cshtml.cs handles protocol logout.

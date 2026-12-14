---
generated_by: aspire-story-planner
map_version: 1
updated: 2026-12-14T23:10
---

# Solution map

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

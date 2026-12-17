---
generated_by: aspire-story-planner
map_version: 1
updated: 2026-12-17T12:50
---

# Solution map

## M9 planning supplement

**Scanned at:** 7ce0a73 (feature/us-0063-collect, M8 committed) · 2026-12-17 12:50
**Watch:** MarketConnect.Domain/Exchange.cs, MarketConnect.Domain/Listing.cs, MarketConnect.Domain/SharingReview.cs, MarketConnect.Data/ReviewWorkflow.cs, MarketConnect.App/ExchangeClock.cs, MarketConnect.Data/ExchangeWorkflow.cs, MarketConnect.Data/ExchangeWorkflow.Handover.cs, MarketConnect.Data/ExchangeSuspensionNotifier.cs, MarketConnect.Data/ListingVisibility.cs, MarketConnect.Data/RequestWorkflow.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.App/Program.cs, MarketConnect.App/Discovery.cs, MarketConnect.App/Pages/Exchanges/, MarketConnect.App/Pages/Listings/, MarketConnect.App/Pages/Suspended.cshtml, MarketConnect.App.Tests/
**Coverage:** Partial source review of exchanges, suspension, discovery, listing pages and requests. No build, live database or runtime checks.

- **M8 as committed:**
  - `ExchangeState.Completed = 5`. `Exchange` has `FirstConfirmedById`, `FirstConfirmedAt`, `HandoverReminderAt`, `ReviewReminderAt` and `ReviewsReleasedAt`.
  - `ConfirmHandoverAsync` accepts produce only. Its second confirmation sets Completed, `EndedAt` and `Listing.CollectedAt`. `SweepAsync` ends with `RemindOutstandingAsync`.
  - `Listing.CollectedAt` is honoured by `IsPubliclyVisible`, `Status`, `WhereCurrent`, `Discovery.Summaries`, Listings/Edit, Listings/Mine and the request view.
  - Handover and review pages need Development and `Features:ProduceHandover` (`HandoverEnabled`). run-profile.cjs turns it on.
  - `ReviewEligible` and five ReviewWorkflow queries are produce-only. The reputation aggregate labels Quality as produce. ExchangeClock also runs `ReviewWorkflow.SweepAsync`.
  - Migrations end at `20261217114525_ReviewProfileRetention`.
- **Terms and holds:**
  - `TermsProposal.ReturnBy` is required for items by `ValidateTerms`.
  - `HoldAsync` returns the agreed return-by date as `ExpectedBack`. Listing details already print "Expected back by".
  - The filtered unique index on `Exchanges.ListingId` is `[State] IN (0, 1)` (`MarketConnectDbContext.cs:108`).
- **Suspension:**
  - `CloseForMemberAsync`, `SweepAsync` and `CloseLockedAsync` close every active exchange with a suspended party.
  - `ActAsync` refuses every action when a party is suspended.
  - `Program.cs:54` redirects suspended Members to `/Suspended` for every page except `/Logout`.
- **Discovery and listings:**
  - `WhereRequestable` hides held listings from search. Discover has only a `Kind` option, with no availability filter.
  - `Listings/Edit` redirects whenever the listing is held (M7 fix `227cefd`).
  - The member app has no listing deletion.
  - The request clock's `TryCloseAsync` closes requests whose listing leaves `WhereCurrent`.
- **Requests:** `RequestWorkflow.cs:144` marks the M9 overdue hook. `ExpiringForSeekerAsync` drives the pinned Activity block.

## M8 planning supplement

**Scanned at:** 1fd444d · 2026-12-16
**Watch:** MarketConnect.Domain/, MarketConnect.Data/ExchangeWorkflow.cs, MarketConnect.Data/ExchangeWorkflow.Obligations.cs, MarketConnect.Data/Migrations/, MarketConnect.App/Pages/Exchanges/, MarketConnect.App/ExchangeClock.cs, MarketConnect.App/Pages/Profile.cshtml.cs, MarketConnect.App.Tests/
**Coverage:** Partial Roslyn review and tracked path inventory after M7. No live database, build or runtime checks.

- ExchangeState has Negotiating, Agreed, Abandoned, Cancelled and Closed. ExchangeRules.ActiveStates holds the first two. ReviewsPermitted returns false. Exchange has a concurrency version and AgreedProposalId. Listing distinguishes Item and Produce.
- ExchangeWorkflow.EndAsync uses Atomic and checks the version. Accepted proposals update the agreement. SweepAsync checks suspended parties and unavailable listings, with a locked closure recheck. Keep that behaviour while one confirmation is pending.
- ExchangeSafeguards follows Exchanges in migrations. Existing test paths include ExchangeEndTests, ExchangeTermsTests, ExchangeObligationTests, ExchangeClockTests, DiscoveryPageTests, SharingProfileTests and agree.e2e.cjs under MarketConnect.App.Tests.
- M8 confirmation, completion, review storage and publication are proposed. M2 deletion remains a separate verification dependency.

## M7 planning supplement

**Scanned at:** 86a7f8b · 2026-12-16
**Watch:** MarketConnect.Domain/ListingRequest.cs, MarketConnect.Domain/Moderation.cs, MarketConnect.Data/RequestWorkflow.cs, MarketConnect.Data/RequestSuspensionNotifier.cs, MarketConnect.Data/ModerationWorkflow.cs, MarketConnect.App/Discovery.cs, MarketConnect.App/RequestClock.cs, MarketConnect.App/Pages/Requests/, MarketConnect.App/Pages/Report.cshtml.cs, MarketConnect.Admin/Program.cs, MarketConnect.Admin/Pages/Moderation/
**Coverage:** Partial review of the merged M6 request workflow and pages, moderation reporting, the suspension notifier and the account-deletion state. No runtime or live database inspection.

- **M6:** `US-0061` is merged on local `main` at `86a7f8b`.
  - Migration `20261216155153_ListingRequests`.
  - `RequestState.Accepted = 4` is reserved for M7.
  - `RequestWorkflow` is the `Atomic` and `UPDLOCK` workflow precedent, with `RequestActionOutcome` results and version tokens.
  - `ActivityTarget` values run 0–7 (`Request = 7`).
  - `Requests/Details.cshtml` uses a confirm-by-link (`confirmDecline`) pattern rather than modals.
- **Suspension:** `MarketConnect.Admin/Program.cs:36` registers `RequestSuspensionNotifier` as the only `ICounterpartySuspensionNotifier`. `RequestClock` is the one-minute sweep hosted in `MarketConnect.App/Program.cs:14`.
- **Moderation:**
  - `ReportSubjectKind.Conversation = 2` exists, but `Report.cshtml.cs` `TryParseKind` and `ModerationWorkflow.SubmitReportAsync` accept only Listing and Profile.
  - `LockEscalationAsync` requires a Profile case.
  - `ModerationAudit` has no retention purge, and no page reads it.
- **Account deletion:** M2 (`US-0057`) has a plan with T-3 to T-5 not started, so the member app has no deletion code yet. The member app also has no listing deletion.
- **Tests:** `ProfileDatabase` SQL fixture, `RequestSiteCollection` shared page-test host, `RequestTests`, `RequestPageTests`, `RequestClockTests`, `MarketConnect.Admin.Tests/Moderation/SuspensionNotifierRegistrationTests.cs`, and `request.e2e.cjs`.

## M6 planning supplement

**Scanned at:** 60c05fe · 2026-12-16
**Watch:** MarketConnect.App/Program.cs, MarketConnect.App/MemberAuthentication.cs, MarketConnect.App/Evidence.cs, MarketConnect.App/OfferEditor.cs, MarketConnect.App/Pages/, MarketConnect.Data/ListingVisibility.cs, MarketConnect.Data/ModerationWorkflow.Suspensions.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.Domain/Verification.cs, MarketConnect.Admin/Program.cs, MarketConnect.Admin/Pages/Account/, MarketConnect.App.Tests/
**Coverage:** partial review of the member app pages, the OIDC events, the M5 suspension hook and the identity-host member sign-in and registration pages. No runtime or live database inspection.

- M5 (`US-0060`) is merged on local `main` at `60c05fe`. Migration `20261216111939_ModerationFoundation`. `MarketConnect.Data/ListingVisibility.cs` `WhereCurrent(today)` is the shared visibility rule (expired, moderated, suspension-hidden, suspended owner). `MarketConnect.App/Program.cs` redirects suspended Members to `/Suspended` on every page except `/Logout`.
- `ActivityTarget` (values 0–6) and `ActivityEntry.Target/TargetId/Summary` live in `MarketConnect.Domain/Verification.cs`. `MarketConnect.App/Pages/ActivityDetail.cshtml.cs` routes alerts by target. `ModerationWorkflow.Notify` (`MarketConnect.Data/ModerationWorkflow.cs`) is the alert-writing precedent.
- `ICounterpartySuspensionNotifier` and `NoCounterparties` are in `MarketConnect.Data/ModerationWorkflow.Suspensions.cs`. They are registered in `MarketConnect.Admin/Program.cs`, and `SuspendMemberAsync` calls the notifier after commit.
- `MarketConnect.App/Evidence.cs` `ReviewClock` is the one-minute `PeriodicTimer` and `TimeProvider` background precedent. `MarketConnect.App/OfferEditor.cs` has the contact-detail regex and `RequiresPreview`.
- `MarketConnect.Admin/Pages/Account/MemberLogin.cshtml` links to Register without a return URL. `ConfirmEmail.cshtml` sends members to `Clients:MemberUri` home. `RegisterModel.RegistrationEnabled` is limited to Development or Testing. `MarketConnect.App/MemberAuthentication.cs` forces the redirect to `/` for non-GET challenges.
- Tests: `MarketConnect.App.Tests/ActivityNavigationTests.cs` (WebApplicationFactory with test authentication), `SuspensionTests.cs`, `moderate.e2e.cjs`. `run-profile.cjs` starts SQL Server and Mailpit with registration enabled.

## M5 planning supplement

**Scanned at:** 2a191dc · 2026-12-16
**Watch:** MarketConnect.Domain/, MarketConnect.Data/, MarketConnect.App/Pages/Activity.cshtml, MarketConnect.App/Discovery.cs, MarketConnect.Admin/ReviewerAdministration.cs, MarketConnect.Admin/Pages/Verification.cshtml
**Coverage:** partial review of merged M4 verification, Activity, Listing, SharingProfile and staff grant patterns. No runtime or live database inspection.

- M4 (`US-0059`) merged at `2a191dc` with migration `20261216094033_MemberVerification`. `MarketConnect.Domain/Verification.cs` defines `VerificationCase`, `EvidencePage`, `ReviewerGrant`, `ReviewAudit`, and `ActivityEntry` (currently typed to verification `CaseId`, `CheckType`, and `Notice`).
- `MarketConnect.Admin/ReviewerAdministration.cs` implements `SysAdmin`-only explicit `ReviewerGrant` management with non-self, staff-only checks and `IAuditWriter` logging — the direct precedent for M5's `ModeratorGrant`.
- `MarketConnect.Domain/Listing.cs` has `Paused` and `SpoilBy`; `SharingProfile.cs` has verification and locality fields. M5 adds distinct moderation removal states, `SuspensionHidden`, profile suspension fields, and generalized `ActivityEntry` navigation targets.

## M4 planning supplement

**Scanned at:** 4651e66 · 2026-12-15
**Watch:** MarketConnect.slnx, Directory.Packages.props, MarketConnect.AppHost/, MarketConnect.Admin/, MarketConnect.Admin.Services/, MarketConnect.Admin.Tests/, MarketConnect.App/, MarketConnect.App.Tests/, MarketConnect.Data/, MarketConnect.Domain/
**Coverage:** partial review of staff access, audit, profile and discovery. No runtime or live database inspection. Earlier sections retain their original dates.

- MarketConnect.Domain/SharingProfile.cs has one IsVerified flag, LocalityId and LocationPromptDismissed. M3 added listing pages, Discovery.cs and the DiscoverListings migration. This supersedes the older inventory below. MarketConnect.App/Pages/_Offer.cshtml distinguishes Member and Visitor summaries.
- MarketConnect.Admin/Data/ApplicationUser.cs owns FullName. Registration/MemberClient.cs includes name and profile_name. MarketConnect.Admin.Tests/Infrastructure/AdminAuthorizationIntegrationTests.cs asserts SysAdminOnly for every /Admin page. Data/Adapters/EfRoleAdministrationStore.cs in the staff host manages Identity roles. M4 reviewer permission and assignment rules are proposed.
- MarketConnect.Admin.Services/AuditLogs/AuditWriter.cs logs a persistence failure and allows the caller to continue. Protecting evidence requires stronger guarantees. MarketConnect.App.Tests/DiscoveryPageTests.cs, DiscoveryTests.cs and discover.e2e.cjs cover HTTP, SQL and browser behaviour. See the [merged M3 evidence](03-discover/traceability.md).

Discover supplement at d7415e14ef4f (2026-12-15). Earlier sections retain their original scan dates. Identity, frontend, tests and precedents changed since cb403629ce4d. Recheck older claims outside the partial scan below before reuse.

**Watch** MarketConnect.Admin/Registration/, MarketConnect.App/, MarketConnect.App.Tests/, MarketConnect.Data/, MarketConnect.Domain/

- MarketConnect.Admin/Registration/MemberClient.cs declares the member session freshness scope and check path. MarketConnect.App/MemberAuthentication.cs checks freshness and requires authorization across the Razor Pages folder. Pages/Profile.cshtml separates owner details from Member content.
- MarketConnect.App/Program.cs registers MarketConnectDb and no-store responses. ProfileSchema.cs applies development migrations and rejects pending migrations outside development. The tracked Pages and Domain inventories contain no listing page or listing entity at this revision.
- MarketConnect.App.Tests/MemberSessionFreshnessTests.cs uses xUnit traits. Its project also contains session-freshness.e2e.cjs and package.json runs run-profile.cjs. No runtime verification.

Story-local scan. Paths relative to repository root. Check watches and pointers before reuse.

## root

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.slnx, *.csproj, MarketConnect.AppHost/, global.json, Directory.Packages.props
**Coverage:** partial: Join and Account paths, no runtime inspection

SDK 11.0.100 in global.json. Central versions in Directory.Packages.props. Project inventory from git ls-files — MarketConnect.slnx, MarketConnect.Admin/MarketConnect.Admin.csproj, MarketConnect.Admin.Services/MarketConnect.Admin.Services.csproj, MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj, MarketConnect.App/MarketConnect.App.csproj, MarketConnect.App.Tests/MarketConnect.App.Tests.csproj, MarketConnect.AppHost/MarketConnect.AppHost.csproj, MarketConnect.Data/MarketConnect.Data.csproj, MarketConnect.Domain/MarketConnect.Domain.csproj, MarketConnect.ServiceDefaults/MarketConnect.ServiceDefaults.csproj

## aspire

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.slnx, MarketConnect.AppHost/, MarketConnect.ServiceDefaults/, Directory.Packages.props
**Coverage:** partial: Join and Account paths, no runtime inspection

MarketConnect.AppHost/AppHost.cs registers identityserver and marketconnect-app with separate SQL databases. The host supplies the member authority and client origin and wires development registration-mail (Mailpit). IdentityDb, IdentityConfigDb and IdentityOperationalDb are separate from MarketConnectDb.

## identity

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.Admin/, Directory.Packages.props
**Coverage:** partial: Join and Account paths, no runtime inspection

MarketConnect.Admin/Program.cs uses ASP.NET Identity, EF stores and IdentityServer. Security stamps are checked every request. Data/ApplicationUser.cs carries registration consent and a profile seed. Registration/MemberClient.cs issues member claims for confirmed registrations. Registration/RegistrationMailDelivery.cs handles local delivery and retries. Program.cs enables the worker only in Development with registration enabled.

## frontend:marketconnect-app

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.App/, MarketConnect.Data/, MarketConnect.Domain/, MarketConnect.AppHost/
**Coverage:** partial: Join and Account paths, no runtime inspection

MarketConnect.App/MemberAuthentication.cs sets up member OIDC with PKCE and fixed expiry. MemberTickets.cs caches tickets in memory. SharingProfiles.cs uses issuer and subject. MarketConnect.Data/MarketConnectDbContext.cs stores Profiles and ProfileWriteDenials.

## tests

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.Admin.Tests/, MarketConnect.App.Tests/, MarketConnect.slnx, README.md, .github/workflows/ci.yml
**Coverage:** partial: Join and Account paths, no runtime inspection

MarketConnect.Admin.Tests/Account/RegistrationDeliveryTests.cs uses xUnit Story and AC traits, SQL fixtures and AngleSharp. MarketConnect.App.Tests contains MemberTicketTests.cs and SharingProfileTests.cs. Its package.json runs run-profile.cjs for browser coverage.

## conventions

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.slnx, .editorconfig, README.md, scripts/Create-MigrationBundles.ps1
**Coverage:** partial: Join and Account paths, no runtime inspection

Local branch main. Git subjects at d1f8bcf and 1a802c5 use story and task IDs. README.md describes member browser checks and separate migration bundles including Sharing.

## precedents

**Scanned at:** cb403629ce4d · 2026-12-15
**Watch:** MarketConnect.Admin/Pages/Account/, MarketConnect.Admin/Registration/, MarketConnect.App/Pages/
**Coverage:** partial: Join and Account paths, no runtime inspection

MarketConnect.Admin/Pages/Account/MemberLogin.cshtml.cs checks local returns and member authorization context. Register.cshtml.cs validates member-specific passwords before Registration/RegistrationService.cs hashes them. Registration/MemberAccess.cs serializes account changes. MarketConnect.App/Pages/Logout.cshtml.cs uses POST for logout.

# US-0061 — Request a listing and manage expiry — Implementation plan

**Story:** [US-0061](story.md) · [Traceability](traceability.md) · [Original M6 checklist](../06-request.md)
**planned_against_revision:** 1
**Generated:** 2026-12-16 Dublin · **Status:** Planned
**Scan:** MarketConnect, local `main` at `60c05fe` (M5 `US-0060` T-1 to T-7 and review fixes merged). Only `planning-docs/iterations/mvp/02-account*` is dirty, and it isn't watched by this story. Map-assisted: reused `root`, `aspire`, `identity`, `tests` and `conventions` after pointer checks. Rescanned `frontend:marketconnect-app` and `precedents` because the M5 commits changed watched paths. Static inspection only. No build, test or database run.

## Overall model pairing

Source: Aspire Story Planner model matrix snapshot dated 2026-10-31, read 2026-12-16. Effort means Claude effort, Codex reasoning effort or Antigravity thinking level. Confirm availability in the harness before running. These are recommendations only and change no session configuration.

**Human Tight-Loop pairing and assertion review (T-1, T-5):**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6-astra` | `high` | `gpt-6-astra` | `high` |
| Antigravity | Gemini 4 Argon (High) | `high` | Gemini 4 Argon (High) | `high` |

**Agent-Assisted implementation and scenario design (T-2, T-3, T-4):**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Agent-Autonomous browser verification (T-6):** same as the Agent-Assisted table.

Launch examples: `claude --model claude-opus-5-5 --effort high`, `codex -m gpt-6.1-sol` with `model_reasoning_effort = "medium"`.

## Story and decisions

See [story.md](story.md) for personas, Gherkin criteria AC-1 to AC-14 and the Activity audience table. The decisions that shape implementation:

- **Request model:**
  - `ListingRequest` in `MarketConnectDb` with states Open, Declined, Expired and Closed, plus Accepted reserved for M7.
  - A filtered unique index allows one Open request per Seeker per listing.
  - Expiry windows are 3, 7, 14 or 30 days. The nudge is sent at 24 hours remaining, and *Keep open* adds 7 days.
- **Timing:** a required *From* date (today to +90 days, Irish calendar) and an optional *Until* date on or after it. Purpose is 10–500 characters and rejects contact details using the `OfferEditor` contact regex.
- **Pages:**
  - Listing details links Visitors to an anonymous `/Join` page and Members to `/Listings/Request/{id}`, which stays under `AuthorizeFolder("/")`.
  - `/Requests` lists Received and Sent requests.
  - `/Requests/Details/{id}` is visible to the two parties only. Everyone else gets 404.
- **Return after sign-up:** a data-protected 24-hour `__Host-` cookie holds the request path and the search `back` URL. It is consumed once in `MemberAuthentication` when an OIDC sign-in completes with the default `/` redirect.
- **Activity:**
  - New `ActivityTarget.Request`. Alerts follow the `ModerationWorkflow.Notify` precedent (Target, TargetId and Summary), and `ActivityDetail` redirects request alerts to the request.
  - A condition-driven "Needs attention" block pins expiring requests.
- **Closure:**
  - `RequestClock` sweeps every minute. It nudges, expires and closes open requests whose listing is no longer requestable or whose party is suspended.
  - A new `ICounterpartySuspensionNotifier` implementation replaces `NoCounterparties` in `MarketConnect.Admin/Program.cs`, so suspension closes requests immediately. The sweep heals any notifier failure.
- **Other stories:** no requirement changes to other stories. An M2 erasure observation is recorded in Gaps.

## Journey flow

```mermaid
flowchart TD
    Search["Discover results (locality, radius, kind, keyword)"] --> Listing["Listing details"]
    Listing --> SignedIn{"Signed-in Member?"}
    SignedIn -->|"No"| Join["/Join prompt: what an account unlocks (T-5)"]
    Join -->|"Not now or Back to browsing"| Search
    Join -->|"Create an account"| Identity["Identity host: register, confirm email, sign in"]
    Join -->|"Sign in"| Form
    Identity -->|"Same browser, return cookie"| Form
    SignedIn -->|"Yes"| Eligible{"Eligible? Active, not owner, no open request"}
    Eligible -->|"No"| Explain["Explain why, link to existing request"]
    Eligible -->|"Yes"| Form["/Listings/Request form: purpose, timing, window (T-1)"]
    Form --> Avail{"Listing still requestable and unchanged?"}
    Avail -->|"Unavailable"| Gone["'No longer available', nothing created"]
    Avail -->|"Changed"| Form
    Avail -->|"Yes"| Open["Open request, alerts, /Requests (T-1)"]
    Open --> Review["Sharer review with trust summary (T-2)"]
    Review -->|"Decline"| Declined["Declined, Seeker alerted (T-2)"]
    Review -->|"Accept"| Later["Accept arrives in M7"]
    Open -->|"24 hours left"| Nudge["Pinned nudge in Activity (T-3)"]
    Nudge -->|"Keep open"| Open
    Nudge -->|"No action"| Expired["Expired, Seeker alerted (T-3)"]
    Open -->|"Material edit"| Changed["Seekers alerted with changed fields (T-4)"]
    Changed --> Open
    Open -->|"Listing gone or party suspended"| Closed["Closed, other party alerted (T-4)"]
```

## Interaction sequence

```mermaid
sequenceDiagram
    participant V as Visitor or Seeker browser
    participant App as MarketConnect.App
    participant Id as MarketConnect.Admin identity host
    participant Flow as RequestWorkflow (proposed)
    participant Db as MarketConnectDb
    participant Clock as RequestClock (proposed)
    participant Mod as SuspensionAdministration (observed)
    participant S as Sharer browser
    V->>App: GET /Join for a listing (anonymous)
    alt Create an account
        App-->>V: Set protected return cookie, redirect to Identity Register
        V->>Id: Register, confirm email, sign in (OIDC)
        Id-->>App: OIDC callback with default redirect to home
        App-->>V: OnTicketReceived redirects to stored request form, cookie cleared
    else Sign in
        V->>App: GET /Listings/Request (authorized folder)
        App-->>V: OIDC challenge returns to the request form
    end
    V->>App: POST request (purpose, timing, window, listing version)
    App->>Flow: SubmitAsync
    Flow->>Db: UPDLOCK listing, check requestable, owner, suspension, overdue seam
    alt Rejected
        Flow-->>App: Unavailable, Changed, Ineligible or Duplicate
        App-->>V: Message, input kept
    else Created
        Flow->>Db: Insert ListingRequest and two ActivityEntry rows, commit
        App-->>V: Redirect to /Requests/Details
    end
    S->>App: GET /Requests/Details
    App->>Flow: Load for party, otherwise 404
    App-->>S: Member summary partial, decline action
    S->>App: POST decline with request version
    App->>Flow: DeclineAsync
    Flow->>Db: Open to Declined, alert Seeker
    Mod->>Flow: NotifyAsync after a suspension commits
    Flow->>Db: Close the member's open requests, alert counterparties
    loop Every minute
        Clock->>Flow: SweepAsync
        Flow->>Db: Nudge, expire, close unavailable, each alert once
    end
```

## Solution context

Observed at local `main` `60c05fe`. Proposed additions don't exist yet and follow M4/M5 conventions.

| Project / path | Status | Evidence / proposed role |
|---|---|---|
| `MarketConnect.Domain/ListingRequest.cs` | Proposed new | `ListingRequest`, `RequestState` (Open 0, Declined 1, Expired 2, Closed 3, Accepted 4 reserved), `RequestCloseCause`, `RequestOptions` (windows, nudge lead, extension, limits) |
| `MarketConnect.Domain/Verification.cs` | Observed | `ActivityTarget` enum, values 0–6. Add `Request = 7` |
| `MarketConnect.Data/MarketConnectDbContext.cs` | Observed | Add `ListingRequests` DbSet, filtered unique index `(ListingId, SeekerId) WHERE [State] = 0`, indexes `(State, ExpiresAt)`, `(SharerId, State)` and `(SeekerId, State)`, `Version` concurrency token, `NoAction` FKs to `Profiles` and `Listings` |
| `MarketConnect.Data/Migrations/` | Observed | Latest is `20261216111939_ModerationFoundation`. Add one M6 migration |
| `MarketConnect.Data/RequestWorkflow.cs` | Proposed new | Submit, load-for-party, decline, keep-open, sweep, close-for-member. `Atomic` and `UPDLOCK` pattern from `VerificationWorkflow.cs`, `Notify` pattern from `ModerationWorkflow.cs:49` |
| `MarketConnect.Data/ListingVisibility.cs` | Observed | `WhereCurrent(today)` excludes expired, moderated, suspension-hidden and suspended-owner listings. Requestable means `WhereCurrent` and `!Paused` |
| `MarketConnect.Data/ModerationWorkflow.Suspensions.cs` | Observed | `ICounterpartySuspensionNotifier` and `NoCounterparties`. `SuspendMemberAsync` calls the notifier after commit |
| `MarketConnect.Admin/Program.cs:35` | Observed | Registers `NoCounterparties`. T-4 replaces it with the request notifier |
| `MarketConnect.App/Evidence.cs` `ReviewClock` | Observed | One-minute `PeriodicTimer` with `TimeProvider`, error logged and retried. Precedent for `RequestClock` |
| `MarketConnect.App/Pages/Listings/Details.cshtml(.cs)` | Observed | Anonymous details with `back`. Add the request entry point |
| `MarketConnect.App/Pages/_Offer.cshtml` | Observed | "Shared by" trust block. Extract `_MemberSummary.cshtml` |
| `MarketConnect.App/Pages/Activity.cshtml(.cs)`, `ActivityDetail.cshtml.cs` | Observed | Target-based navigation from M5 T-7. Add the Request target and the pinned block |
| `MarketConnect.App/Pages/Listings/Edit.cshtml.cs`, `OfferEditor.cs` | Observed | `RequiresPreview` compares title, description, pickup and photos. The save happens in a single `SaveChangesAsync` |
| `MarketConnect.App/Pages/Listings/Mine.cshtml(.cs)` | Observed | Add the open-request count |
| `MarketConnect.App/MemberAuthentication.cs` | Observed | OIDC events. `OnRedirectToIdentityProvider` forces `/` for non-GET requests. Add the return-cookie consumption |
| `MarketConnect.App/Program.cs` | Observed | Suspension middleware redirects suspended Members on every page except `/Logout` and `/Suspended`. Register `RequestWorkflow`, `RequestClock` and `RequestOptions` |
| `MarketConnect.App/Pages/Listings/Request.cshtml(.cs)`, `Pages/Requests/Index`, `Pages/Requests/Details`, `Pages/Join.cshtml(.cs)` | Proposed new | Request form, list, detail and review page, Visitor join prompt |
| `MarketConnect.Admin/Pages/Account/MemberLogin.cshtml`, `Register.cshtml` | Observed | Add a "Back to browsing" link to `{Clients:MemberUri}/Join?handler=Cancel`. `Clients:MemberUri` is already used by `MemberLogin.cshtml.cs:29` |
| `MarketConnect.App.Tests` | Observed | SQL fixture `ProfileDatabase`, `FakeTimeProvider` (`VerificationTests.cs`), `WebApplicationFactory` with test auth (`ActivityNavigationTests.cs:100`), storage-failure 503 precedent (`DiscoveryTests.cs`), Playwright via `run-profile.cjs` with Mailpit and registration enabled |
| `MarketConnect.Admin.Tests` | Observed | AngleSharp page tests, `Account/` tests, `AdminAuthorizationIntegrationTests` |

Conventions: xUnit `[Trait("Story", "US-0061")]` and method-level `[Trait("AC", "AC-n")]`. Commit subjects follow `feat(US-0061): T-n <summary>`. The user's global instructions forbid attribution trailers.

## Test plan

Domain failures are results, not exceptions. Access is tested through the real Razor Pages pipeline. Time rules use `FakeTimeProvider`. Every SQL test uses the real SQL Server fixture.

| Row | ACs | Class | Test (name) | Type | Project | Why this level | Task |
|---|---|---|---|---|---|---|---|
| M6-1 | AC-3, AC-4, AC-11, AC-12 | Success + domain | `RequestTests.SubmitCreatesOpenRequestAndBothAlerts`, `SubmitRejectsUnrequestableListings` (theory: paused, expired, removed, soft-removed, suspension-hidden, owner suspended, deleted), `SubmitRejectsChangedVersion`, `SubmitValidatesPurposeTimingAndWindow`, `SubmitRejectsOwnerAndSuspendedSeeker`, `ConcurrentSubmissionsCreateOneOpenRequest` | Integration (SQL) | `MarketConnect.App.Tests` | Rules need the real filtered index and locking | T-1 |
| M6-2 | AC-3, AC-12 | Success + access | `RequestPageTests.VisitorIsChallengedOnRequestForm`, `NonPartyGets404`, `PartiesSeeRequest`, `RequestAlertOpensRequest`, `RequestsIndexListsReceivedAndSent`, `MineShowsOpenRequestCount` | Integration (HTTP) | `MarketConnect.App.Tests` | Authorization lives in folder conventions and page wiring | T-1 |
| M6-3 | AC-14 | Exceptional | `RequestPageTests.SubmitShowsRetryAndKeepsInputWhenStorageFails` | Integration (HTTP, broken connection) | `MarketConnect.App.Tests` | Fault at the database boundary, `DiscoveryTests` precedent | T-1 |
| M6-4 | AC-6, AC-7, AC-12 | Success + access | `RequestTests.DeclineBySharerAlertsSeekerAndKeepsListingDiscoverable`, `OnlySharerCanDecline`, `DeclineLeavesOtherRequestsOpen`; `RequestPageTests.SharerSeesTrustSummaryWithoutPrivateFields`, `DistanceUnavailableWithoutResidences` | Integration (SQL + HTTP) | `MarketConnect.App.Tests` | Party predicate and rendered privacy | T-2 |
| M6-5 | AC-14 | Exceptional | `RequestPageTests.DeclineShowsRetryWhenStorageFails` | Integration (HTTP) | `MarketConnect.App.Tests` | Fault at the database boundary | T-2 |
| M6-6 | AC-4, AC-5, AC-8, AC-14 | Success + domain + exceptional | `RequestClockTests.NudgeOnceAt24HoursLeft`, `KeepOpenExtendsSevenDaysOnlyWithinWindowAndOnlyBySeeker`, `NudgeRepeatsNextCycle`, `ExpireOnceAfterWindow`, `DeclineAfterExpiryRejected`, `ConcurrentSweepsSendNoDuplicateAlerts`, `CustomWindowSetsExpiry` | Integration (SQL, `FakeTimeProvider`) | `MarketConnect.App.Tests` | Time boundaries and idempotency need real transactions | T-3 |
| M6-7 | AC-9 | Success | `RequestPageTests.PinnedBlockShowsTextLabelAndSurvivesSeen`, `PinnedBlockClearsAfterKeepOpenDeclineOrExpiry` | Integration (HTTP) | `MarketConnect.App.Tests` | Rendered state across Seen POST | T-3 |
| M6-8 | AC-10 | Success | `RequestTests.MaterialEditAlertsOpenSeekersWithChangedFields`, `PauseToggleSendsNoChangeAlert`, `ClosedRequestsGetNoChangeAlert`, `ChangeAlertsRollBackWithFailedSave` | Integration (SQL + HTTP through `Edit`) | `MarketConnect.App.Tests` | Changes existing save behaviour | T-4 |
| M6-9 | AC-13 | Domain | `RequestClockTests.SweepClosesRequestsForUnrequestableListings` (theory), `PausedListingKeepsRequestsOpen`; `RequestTests.SuspensionNotifierClosesSeekerAndSharerRequests`, `NotifierAndSweepCloseOnce`, `ClosureAlertsAreNeutral` | Integration (SQL) | `MarketConnect.App.Tests` | Cross-host closure and idempotency | T-4 |
| M6-10 | AC-13 | Wiring | `SuspensionNotifierRegistrationTests.AdminResolvesRequestNotifier` | Integration (host) | `MarketConnect.Admin.Tests` | DI wiring on the staff host | T-4 |
| M6-11 | AC-1, AC-2 | Success + access | `JoinPageTests.VisitorSeesExplanationAndThreeChoices`, `MemberIsRedirectedToRequestForm`, `RegisterSetsProtectedCookieAndRedirectsToAuthority`, `CancelReturnsToLocalBackOrDiscover`, `NonLocalBackIsIgnored`; `MemberAuthenticationTests.ReturnCookieAppliesOnlyToDefaultRedirectAndIsCleared`, `TamperedOrExpiredReturnCookieIgnored` | Integration (HTTP) + unit for event handler | `MarketConnect.App.Tests` | Cookie and OIDC event wiring | T-5 |
| M6-12 | AC-2 | Success | `MemberLoginPageTests.ShowsBackToBrowsingLink`, `RegisterPageTests.ShowsBackToBrowsingLink` | Integration (AngleSharp) | `MarketConnect.Admin.Tests` | Identity host markup | T-5 |
| M6-13 | AC-1–AC-10 | Journey | `request.e2e.cjs` demos 1 and 2 | E2E (Playwright) | `MarketConnect.App.Tests` | Cross-host registration, return and two-person journey | T-6 |

Reused regression evidence: `DiscoveryPageTests`, `DiscoveryTests`, `ActivityNavigationTests`, `ModerationTests`, `SuspensionTests`, `MemberAuthenticationTests`, `discover.e2e.cjs`, `moderate.e2e.cjs`.

Manual check: the clock-driven nudge and expiry can't be waited out in a browser. They are proven in M6-6 with `FakeTimeProvider`. The demonstration uses a request seeded close to expiry, and its result is recorded in traceability.

---

## Tasks and order

**Lanes:**
- Lane A runs T-1, then T-2, then T-3, then T-4. They share `RequestWorkflow.cs`, `Requests/Details` and `RequestClock`, so they run in sequence.
- Lane B runs T-5 after T-1, alongside lane A. Of the files it touches, it shares only `Listings/Details.cshtml` with lane A, and T-1 finishes that file before T-5 starts.
- T-6 runs last.
- Only T-1 adds a migration.

---

### T-1 — Submit and view a request

**Covers:** AC-3, AC-4 (window choice and stored expiry), AC-11, AC-12, AC-14 (submit). Prerequisite schema for T-2 to T-6.
**Touches:**
- Proposed: `MarketConnect.Domain/ListingRequest.cs`, the M6 migration, `MarketConnect.Data/RequestWorkflow.cs`, `MarketConnect.App/Pages/Listings/Request.cshtml(.cs)`, `Pages/Requests/Index.cshtml(.cs)`, `Pages/Requests/Details.cshtml(.cs)` (read-only party view), `MarketConnect.App.Tests/RequestTests.cs`, `RequestPageTests.cs`.
- Observed: `MarketConnect.Domain/Verification.cs`, `MarketConnect.Data/MarketConnectDbContext.cs`, `MarketConnect.App/Program.cs`, `Pages/Listings/Details.cshtml`, `Pages/ActivityDetail.cshtml.cs`, `Pages/Listings/Mine.cshtml(.cs)`, `Pages/_Layout.cshtml` (nav link).

**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** L / High
**Rationale:** Security sensitivity is High because the task introduces a new ownership predicate (who may see and act on a request) and the uniqueness rule. Strong precedents in `VerificationWorkflow` and `ModerationWorkflow` keep confidence High.
**Tests:** M6-1, M6-2, M6-3
**Depends on:** M5 merged (`60c05fe`)
**Design constraints:**
- Requestable means `ListingVisibility.WhereCurrent(today)` and `!Paused`.
- Lock the listing row with `UPDLOCK` inside `Atomic` and compare the posted listing `Version`. The overdue-loan seam returns false until M9.
- Purpose is 10–500 characters, trimmed, and rejects the `OfferEditor` contact regex. *From* runs from today to +90 days, and *Until* is on or after *From*.
- Windows are 3, 7, 14 or 30 days with 7 as the default. `ExpiresAt = CreatedAt + window`.
- A duplicate Open request returns `Duplicate` with the existing request id, catching the unique-index violation from a race.
- Alerts:
  - Sharer: unseen, Target `Request`, summary `New request for “{title}” from {profile name}`.
  - Seeker: seen, summary `Request sent for “{title}”`.
  - Both are added in the same transaction as the request.
- Non-parties get 404. `Requests/Index` shows Received and Sent, open first.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6-astra` | `high` | `gpt-6-astra` | `high` |
| Antigravity | Gemini 4 Argon (High) | `high` | Gemini 4 Argon (High) | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** The party predicate, the uniqueness rule under concurrency and the listing-version contract are access and correctness boundaries that T-2 to T-4 inherit.
- **Verifiable increments:**
  1. Add the domain entity, `RequestOptions`, `ActivityTarget.Request`, the DbContext mapping and the migration. Verify with `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build` and the existing `ModerationTests` upgrade test.
  2. Add `RequestWorkflow.SubmitAsync`, `LoadForPartyAsync` and `ListForMemberAsync` with result types (`Created`, `Unavailable`, `Changed`, `Ineligible`, `Duplicate`, `Invalid`). **Scenario Review:** agree the M6-1 scenarios before writing them, then write them.
  3. Add the `Listings/Request` form (listing summary, purpose, From, Until labelled by kind, window radios defaulting to 7). Add the member-only "Request this listing" link on details, hidden for owners. Add the `Requests/Index` and `Requests/Details` read-only views, the `ActivityDetail` case for the Request target, the open-request count on `Mine`, and the nav link. Write M6-2 and M6-3, catching storage failures with `ProfilePrivacy.IsStorageFailure` as the precedent.
- **Delegable sliver (`Requests/Index` and form markup):** Once the workflow contract and M6-2 access tests pass, delegate the Razor markup for `Requests/Index.cshtml` and `Listings/Request.cshtml`. Scope: markup only, no change to page-model authorization. Verify with `dotnet test MarketConnect.App.Tests --filter "Story=US-0061"`.

  | Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
  |---|---|---|---|---|
  | Claude Code | `claude-sonnet-5-5` | `low` | `claude-sonnet-5-5` | `low` |
  | Codex CLI | `gpt-6-luna` | `high` | `gpt-6-luna` | `high` |
  | Antigravity | Gemini 3.8 Flash (Low) | `low` | Gemini 3.8 Flash (Low) | `low` |

- **Verification:** `dotnet build MarketConnect.slnx`, the pending-model-changes check above, `dotnet test MarketConnect.App.Tests --filter "Story=US-0061"`, then the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`.
- **Stop conditions:** Stop if the M5 upgrade test or `ActivityNavigationTests` fail on the baseline, or if the filtered unique index can't be expressed for SQL Server.
- **Provisional commit:** `feat(US-0061): T-1 add listing requests with submit, party views and alerts`

---

### T-2 — Sharer reviews and declines a request

**Covers:** AC-6, AC-7, AC-12 (decline access), AC-14 (decline)
**Touches:** `MarketConnect.Data/RequestWorkflow.cs`, `MarketConnect.App/Pages/Requests/Details.cshtml(.cs)`, `MarketConnect.App/Pages/_Offer.cshtml`, proposed `MarketConnect.App/Pages/_MemberSummary.cshtml`, `MarketConnect.App/Discovery.cs` (only if the summary projection needs residential locality), tests
**Ownership:** Implementation **Agent-Assisted**; Tests **Delegated**
**Complexity / confidence:** M / High
**Rationale:** The task reuses T-1's party predicate without changing its meaning, so security is Medium. Extracting `_MemberSummary` from `_Offer` gives a Medium blast radius across Discover and Profile. The decline scenarios are fully settled by AC-6 and AC-7.
**Tests:** M6-4, M6-5, plus regression `DiscoveryPageTests` and `ActivityNavigationTests`
**Depends on:** T-1
**Design constraints:**
- The summary shows profile name (linked), `Trust` text, "No ratings yet", "No vouches yet", and member distance from residential localities, or "Distance unavailable".
- No full name, email or address is shown.
- Decline needs a confirmation step and no reason. It is Open to Declined with the request `Version` checked. Expired or closed requests return `AlreadyResolved` with "This request has already expired" or "is no longer active".
- The Seeker alert is unseen, Target `Request`, summary `Your request for “{title}” was declined`.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6-luna` | `high` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0061`, task `T-2`, projects `MarketConnect.App` and `MarketConnect.Data`. The Sharer opens a request, sees the Seeker's trust signals and distance, and can decline. The Seeker is alerted and the listing stays available. Models: as in the table above.
- **Acceptance criteria:** Read AC-6, AC-7, AC-12 (decline and party lines) and AC-14 in `planning-docs/iterations/mvp/06-request/story.md`. In short:
  - The Sharer sees profile name, dated verification, "No ratings yet", "No vouches yet" and approximate distance, and never private fields.
  - Declining makes the request Declined, alerts the Seeker neutrally, keeps the listing discoverable and leaves other requests unchanged.
  - Only the Sharer can decline.
  - On storage failure: retry, input kept, nothing stored.
- **Experience intent:** The Sharer's primary job on this page is deciding with confidence. Put the Seeker summary first, then purpose and timing, then the Decline button with a confirmation step. State labels are text.
- **Read first:** `MarketConnect.App/Pages/_Offer.cshtml`, `MarketConnect.App/Pages/Profile.cshtml`, `MarketConnect.Data/RequestWorkflow.cs`, `MarketConnect.App/Pages/Requests/Details.cshtml.cs`, `MarketConnect.Domain/Verification.cs` (`Trust`), `MarketConnect.App.Tests/ActivityNavigationTests.cs`, `MarketConnect.App.Tests/DiscoveryTests.cs` (503 precedent).
- **Scope:** Permitted: the files in Touches and `MarketConnect.App.Tests`. Exclude the clock, the pinned Activity block, `Edit` and `MemberAuthentication`. Don't change who can view a request. Planning docs stay with the planner.
- **Steps and tests:**
  1. Run `DiscoveryPageTests` and `ActivityNavigationTests` as a baseline.
  2. Extract `_MemberSummary.cshtml` from the "Shared by" block in `_Offer.cshtml` with identical output, and re-run the baseline.
  3. Add `RequestWorkflow.DeclineAsync(sharerId, requestId, version)`.
  4. Render the summary and decline confirmation on `Requests/Details` for the Sharer.
  5. Write the M6-4 and M6-5 tests with `[Trait("Story","US-0061")]` and AC traits.
- **Review point:** Before merging, present the rendered Sharer view (HTML from the M6-4 test or a screenshot), the `_Offer` diff with unchanged baseline results, and the decline result matrix. The human confirms that the privacy and wording are acceptable.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0061"` and the full `MarketConnect.App.Tests`.
- **Stop conditions:** Stop if extracting the partial changes Discover or Profile output, or if decline seems to need a reason field.
- **Completion:** Report the changed files and test results. Commit as `feat(US-0061): T-2 let Sharers review and decline requests` only when the user asks.

---

### T-3 — Nudge, extend, expire and pin expiring requests

**Covers:** AC-4 (expiry honoured), AC-5, AC-8, AC-9, AC-14 (clock and keep-open)
**Touches:** `MarketConnect.Data/RequestWorkflow.cs`, proposed `MarketConnect.App/RequestClock.cs`, `MarketConnect.App/Program.cs`, `MarketConnect.App/Pages/Activity.cshtml(.cs)`, `MarketConnect.App/Pages/Requests/Details.cshtml(.cs)`, proposed `MarketConnect.App.Tests/RequestClockTests.cs`, `RequestPageTests.cs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Scenario Review**
**Complexity / confidence:** M / High
**Rationale:** The time boundaries (exactly 24 hours, the moment of expiry, repeated cycles) and sweep idempotency make the oracle Medium. `ReviewClock` and `VerificationWorkflow.CheckWaiting` are direct precedents.
**Tests:** M6-6, M6-7, plus regression `ActivityNavigationTests` and `VerificationTests` (the Activity feed)
**Depends on:** T-2, which shares the workflow and Details page
**Design constraints:**
- The sweep runs once a minute with `TimeProvider`.
- Nudge when `ExpiresAt - now <= 24h` and `NudgedAt` is null. Set `NudgedAt` and add an unseen alert: `Your request for “{title}” expires in 24 hours. Keep it open?`
- *Keep open* is Seeker only and only when 24 hours or less remain. It sets `ExpiresAt += 7 days`, clears `NudgedAt` and increments `Extensions`.
- Expire when `now >= ExpiresAt`. Set state Expired and add one alert: `Your request for “{title}” expired without a response`.
- Every transition uses a conditional update or the version token, so two concurrent sweeps send one alert. Actions treat `ExpiresAt <= now` as expired even before the sweep runs.
- The "Needs attention" block is the first element in `/Activity`. It lists the Seeker's open requests with 24 hours or less remaining, labelled with text ("Expires in N hours"), with a *Keep open* POST. It's computed from request state, not `Seen`.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0061`, task `T-3`. Unanswered requests nudge the Seeker at 24 hours left, can be kept open for seven more days and expire automatically. Expiring requests stay pinned in Activity until resolved. Models: as in the table above.
- **Acceptance criteria:** AC-4, AC-5, AC-8, AC-9 and AC-14 in `planning-docs/iterations/mvp/06-request/story.md`. In short:
  - A custom window sets the expiry.
  - One nudge per cycle at 24 hours left. *Keep open* adds seven days, Seeker only, within the window.
  - Expiry alerts the Seeker once. Later decline or *Keep open* is rejected.
  - The pinned block survives Seen and clears on extend, decline, expiry or closure.
  - A clock failure is logged and causes no duplicate alerts.
- **Experience intent:** For the Seeker, the pinned block's one job is to make keeping the request alive a single click, using text labels rather than colour.
- **Read first:** `MarketConnect.App/Evidence.cs` (`ReviewClock`), `MarketConnect.Data/VerificationWorkflow.cs` (`CheckWaiting`, `Atomic`), `MarketConnect.Data/RequestWorkflow.cs`, `MarketConnect.App/Pages/Activity.cshtml(.cs)`, `MarketConnect.App.Tests/VerificationTests.cs` (`FakeTimeProvider`).
- **Scope:** Permitted: the files in Touches. Exclude `Edit`, closure for unavailable listings or suspension (T-4), `MemberAuthentication` and migrations. Use the fields T-1 added (`NudgedAt`, `Extensions`). If a schema change seems necessary, stop.
- **Steps and tests:**
  1. Baseline `ActivityNavigationTests` and `VerificationTests`.
  2. **Scenario Review:** present M6-6 and M6-7 scenarios with exact timestamps, for example expiry at 09:00 27 Dec with the nudge at 09:00 26 Dec and none at 08:59.
  3. After agreement, implement `SweepAsync(now)` and `KeepOpenAsync`, `RequestClock` and its registration, the expiry and *Keep open* UI on `Requests/Details`, and the pinned block.
  4. Write the agreed tests.
- **Review point:** The scenario list before tests are written. Then the test results and a rendered Activity page before completion.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0061"` and the full `MarketConnect.App.Tests`.
- **Stop conditions:** Stop if the Activity feed or unseen badge regress, or if idempotency needs a schema change.
- **Completion:** Report the files, tests and results. Commit as `feat(US-0061): T-3 nudge, extend and expire requests` only on request.

---

### T-4 — Alert material changes and close requests when a listing or party goes away

**Covers:** AC-10, AC-13
**Touches:** `MarketConnect.App/Pages/Listings/Edit.cshtml.cs`, `MarketConnect.App/OfferEditor.cs`, `MarketConnect.Data/RequestWorkflow.cs` (change alerts, sweep closure, `CloseForMemberAsync`), proposed `MarketConnect.Data/RequestSuspensionNotifier.cs`, `MarketConnect.Admin/Program.cs:35` (DI registration), `MarketConnect.App/RequestClock.cs`, tests in both test projects
**Ownership:** Implementation **Agent-Assisted**; Tests **Scenario Review**
**Complexity / confidence:** M / Medium
**Rationale:**
- The task changes existing behaviour: the listing save path and the staff host's suspension wiring.
- Blast radius is Medium across both hosts.
- Confidence is Medium because the notifier runs after the suspension commit, so the healing sweep has to be proven.
**Tests:** M6-8, M6-9, M6-10, plus regression `SuspensionTests`, `ModerationTests` and the existing `Edit` tests in `DiscoveryPageTests`
**Depends on:** T-3 (`RequestClock` and sweep)
**Design constraints:**
- Material fields: title, description, pickup, photo order or set, quantity, unit and spoil-by.
- Change alerts go to Seekers with Open requests only. They are added before the existing single `SaveChangesAsync`, so they roll back with the save. Summary: `“{title}” was updated: {fields}`.
- Pausing or unpausing sends no alert. A paused listing keeps its open requests.
- The sweep closes Open requests whose listing isn't `WhereCurrent`, or is deleted, or whose Seeker or Sharer is suspended. Closure sets state Closed with a cause.
  - Seeker summary: `Your request for “{title}” is no longer active`.
  - Sharer summary, when the Seeker is suspended: `A request for “{title}” is no longer active`.
  - No reason or wording about suspension or moderation.
- The notifier calls `CloseForMemberAsync(memberId)` and is idempotent with the sweep.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0061`, task `T-4`, projects `MarketConnect.App`, `MarketConnect.Data` and `MarketConnect.Admin`. Seekers learn about material edits. Open requests close neutrally when their listing becomes unavailable or a party is suspended, filling in M5's counterparty hook. Models: as in the table above.
- **Acceptance criteria:** AC-10 and AC-13 in `planning-docs/iterations/mvp/06-request/story.md`. In short:
  - A material edit alerts each Seeker with an open request once, naming the changed fields. Declined or closed requests get nothing, and pausing sends nothing.
  - Removal, soft removal, suspension hiding, expiry, deletion or suspension of either party closes the request with a neutral alert.
  - A paused listing keeps its requests.
- **Read first:** `MarketConnect.App/Pages/Listings/Edit.cshtml.cs`, `MarketConnect.App/OfferEditor.cs` (`RequiresPreview`), `MarketConnect.Data/ModerationWorkflow.Suspensions.cs` (`ICounterpartySuspensionNotifier`, `SuspendMemberAsync`), `MarketConnect.Admin/Program.cs`, `MarketConnect.Admin/SuspensionAdministration.cs`, `MarketConnect.Data/ListingVisibility.cs`, `MarketConnect.Data/RequestWorkflow.cs`, `MarketConnect.App/RequestClock.cs`, `MarketConnect.App.Tests/SuspensionTests.cs`.
- **Scope:** Permitted: the files in Touches. Changing the DI registration in `MarketConnect.Admin/Program.cs` is in scope. Changing `SuspendMemberAsync` or the moderation decisions is not. If closure seems to need that, stop and report. No migration.
- **Steps and tests:**
  1. Baseline `SuspensionTests`, `ModerationTests` and the existing `Edit` tests.
  2. **Scenario Review:** present M6-8, M6-9 and M6-10 scenarios, including notifier-then-sweep idempotency.
  3. Implement change detection and alerts in `Edit`, sweep closure, `RequestSuspensionNotifier` and its Admin registration.
  4. Write the agreed tests.
- **Review point:** The scenarios before tests. Then the alert wording table and the `Edit` diff before completion. The human confirms the wording is neutral.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0061"`, the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`.
- **Stop conditions:** Stop if any regression in `SuspensionTests` or `ModerationTests` appears, or if the `Edit` save can no longer stay a single transaction.
- **Completion:** Report the results. Commit as `feat(US-0061): T-4 alert listing changes and close unavailable requests` only on request.

---

### T-5 — Join prompt and return after sign-in or registration

**Covers:** AC-1, AC-2
**Touches:**
- Proposed: `MarketConnect.App/Pages/Join.cshtml(.cs)`, `MarketConnect.App/JoinReturn.cs` (cookie protect, read and clear), `JoinPageTests.cs`, Admin page tests.
- Observed: `MarketConnect.App/MemberAuthentication.cs` (`OnTicketReceived`), `MarketConnect.App/Pages/Listings/Details.cshtml` (Visitor link), `MarketConnect.Admin/Pages/Account/MemberLogin.cshtml`, `MarketConnect.Admin/Pages/Account/Register.cshtml`, `MarketConnect.App.Tests/MemberAuthenticationTests.cs`.

**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** M / Medium
**Rationale:** Security sensitivity is High because the task changes OIDC event handling and adds a redirect-bearing cookie. Confidence is Medium because the cross-host registration round trip is only provable end to end.
**Tests:** M6-11, M6-12, plus regression `MemberAuthenticationTests`, `MemberSessionFreshnessTests` and the Admin `Account/` tests
**Depends on:** T-1 (the request form exists). Runs in parallel with T-2 to T-4.
**Design constraints:**
- `/Join` is `[AllowAnonymous]`. It takes `listing` and `back`, shows the listing title and the explanation of what an account unlocks, and offers:
  - *Create an account*: a GET handler sets the cookie and redirects to `{Identity:Authority}/Account/Register`.
  - *Sign in*: a link to `/Listings/Request/{id}`, which challenges and returns.
  - *Not now*: back to `back`, or `/Discover`.
- Signed-in Members are redirected to the request form.
- The cookie is `__Host-`, Secure, HttpOnly, SameSite=Lax and protected with `IDataProtector` purpose `Join.Return.v1`. It holds a local request path and a local back URL and lasts 24 hours.
- `OnTicketReceived` applies it only when `ReturnUri` is `/`, only to a validated local path, and always deletes it.
- `Cancel` reads the back URL, clears the cookie and redirects locally.
- The identity host links "Back to browsing" to `{Clients:MemberUri}/Join?handler=Cancel`.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6-astra` | `high` | `gpt-6-astra` | `high` |
| Antigravity | Gemini 4 Argon (High) | `high` | Gemini 4 Argon (High) | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** It changes how sign-in completion picks its redirect, adds a cookie-borne redirect target and touches identity-host pages. Open-redirect and session-fixation risks need human review.
- **Verifiable increments:**
  1. **Scenario Review:** agree the M6-11 cases (tampered, expired, non-local, stale cookie with a non-default `ReturnUri`).
  2. Add `JoinReturn` with unit tests.
  3. Add the `OnTicketReceived` handling with tests, then re-run `MemberAuthenticationTests` and `MemberSessionFreshnessTests`.
  4. Add the `/Join` page and handlers and the Visitor link on details, with M6-11 HTTP tests.
  5. Add the "Back to browsing" links on `MemberLogin` and `Register`, with M6-12.
- **Delegable sliver (`/Join` markup and Admin links):** After increments 2 and 3 pass review, delegate the Join page copy and markup and the two Admin links. Scope: markup only, no change to cookie or event logic.

  | Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
  |---|---|---|---|---|
  | Claude Code | `claude-sonnet-5-5` | `low` | `claude-sonnet-5-5` | `low` |
  | Codex CLI | `gpt-6-luna` | `high` | `gpt-6-luna` | `high` |
  | Antigravity | Gemini 3.8 Flash (Low) | `low` | Gemini 3.8 Flash (Low) | `low` |

- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0061"`, the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`.
- **Stop conditions:** Stop if the return requires changing the OIDC client registration, scopes or `RedirectUri` seeding in `MemberClient.cs`, or the registration-token flow. Those are outside the agreed design.
- **Provisional commit:** `feat(US-0061): T-5 add join prompt and return to the request after sign-up`

---

### T-6 — M6 browser demonstration

**Covers:** End-to-end evidence for AC-1 to AC-10. The clock ACs are proven in M6-6 and the demonstration uses a seeded near-expiry request.
**Touches:** proposed `MarketConnect.App.Tests/request.e2e.cjs`, `MarketConnect.App.Tests/run-profile.cjs` (register the script)
**Ownership:** Implementation **Agent-Autonomous**; Tests **Delegated**
**Complexity / confidence:** M / High
**Rationale:** The task is test-only with the `moderate.e2e.cjs` and `verify.e2e.cjs` precedents and the Mailpit registration harness already in `run-profile.cjs`. All dimensions are Low.
**Tests:** M6-13, plus regression on all existing e2e scripts
**Depends on:** T-1 to T-5
**Design constraints:** Use only real UI paths and no direct database writes, except one documented seed that moves a request's `ExpiresAt` near the nudge threshold, done through a test-only SQL helper like other e2e fixtures.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Handoff prompt (Agent-Autonomous)**
- **Context and goal:** Story `US-0061`, task `T-6`. Add `request.e2e.cjs`, which runs the two M6 demonstrations against disposable hosts. Models: as in the table above.
- **Acceptance criteria:** AC-1 to AC-10 in `planning-docs/iterations/mvp/06-request/story.md`.
- **Read first:** `MarketConnect.App.Tests/run-profile.cjs`, `moderate.e2e.cjs`, `verify.e2e.cjs`, `discover.e2e.cjs`, `planning-docs/iterations/mvp/06-request.md` (Demonstration).
- **Scope:**
  - Demo 1:
    1. A Visitor searches with filters and opens a listing.
    2. *Request this listing* shows the join prompt. *Not now* returns to the same filters.
    3. The Visitor repeats, registers through Mailpit, confirms and signs in, and lands on the request form.
    4. They submit, then check both Activity views and `/Requests`.
    5. The Sharer sees the trust summary, makes a material edit, and the Seeker gets the change alert.
  - Demo 2:
    1. Decline one request.
    2. Submit another with a 14-day window.
    3. Seed it near expiry, then check the pinned block and *Keep open*.
    4. Pause the listing and confirm a new submission shows "no longer available".
  - Permitted: the two files in Touches. Don't modify application code. Report gaps instead.
- **Verification:** from `MarketConnect.App.Tests`, run `dotnet build ../MarketConnect.slnx` then `npm run test:e2e`. This needs Docker for SQL Server and Mailpit.
- **Stop conditions:** Stop and report if a demonstration step fails because of application behaviour.
- **Completion:** Report the scripts, the run output and any failures. Commit as `test(US-0061): T-6 add M6 browser demonstration` only on request.

---

## Completion

Apply `story-folder.md` §7:
1. T-1 to T-6 merged, with all `Story=US-0061` tests, the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`, and every e2e script passing on a clean checkout of the merged default-branch SHA. No pending EF model changes.
2. Measure line and branch coverage for `RequestWorkflow.cs`, `RequestClock.cs`, `JoinReturn.cs`, `RequestSuspensionNotifier.cs` and the new page models with `dotnet-coverage` into a git-ignored folder. Add tests for any uncovered rule branches.
3. Manual checks recorded in traceability:
   - Keyboard and screen-reader pass on `/Join`, the request form, `Requests/Details` and the pinned block.
   - The seeded near-expiry demonstration.
   - Cross-device email confirmation landing on the home page, as the accepted trade-off.

## Gaps and observations

| Item | Assumption / evidence needed | Affected task | Blocking? |
|---|---|---|---|
| Model IDs in sibling plans | The M5 plan cites `gpt-6.3-astra`, `gpt-6.2-sol` and Gemini 4 Carbon/Neon/Hydrogen, which the planner's 2026-10-31 matrix can't verify. This plan uses the verified matrix. Confirm in `/model` before running | All | No |
| Registration only in Development or Testing | AC-1's registration path is proven in e2e (`Registration__Enabled`) | T-5, T-6 | No |
| Overdue loans | The eligibility seam returns false until M9 | T-1 | No |
| Closure lag after moderation removal | The sweep closes within about a minute. Moderation decisions aren't changed | T-4 | No |
| M2 erasure (`US-0057`) | Erasure must close open requests and anonymise purpose text. Recorded here because the M2 docs have uncommitted edits | Observation | No |
| M5 index row | The README index still shows US-0060 as Planned although its traceability says In progress and the code is merged. A Sync of US-0060 should refresh it | Observation | No |

## Verification summary

- **Identity and revisions:** `US-0061`, `requirements_revision: 1`, `planned_against_revision: 1`. The ID and slug were unallocated before writing.
- **Coverage:** all 11 source criteria map to AC-1 to AC-11. AC-12 to AC-14 cover safeguards. Every AC has tasks and test rows (M6-1 to M6-13), and the clock ACs have a recorded manual demonstration in addition to SQL evidence.
- **Diagrams:** the flowchart and sequence diagram are in story.md and this plan, follow the Mermaid safety rules (no semicolons, no `#`, quoted flowchart labels, simple IDs) and match the tasks and touch map.
- **Tiers and models:** every task and sliver has concrete models and effort for Claude Code, Codex CLI and Antigravity.
- **Grounding:** observed paths were checked at `60c05fe`. Proposed paths are labelled. No application code was changed during planning.
- **Unverified:** no build or test was run during planning.

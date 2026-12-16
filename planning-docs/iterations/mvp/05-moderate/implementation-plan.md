# US-0060 — Report a problem and resolve it — Implementation plan

**Story:** [US-0060](story.md) · [Traceability](traceability.md) · [Original M5 checklist](../05-moderate.md)
**planned_against_revision:** 1
**Generated:** 2026-12-16 10:56 Dublin · **Status:** Planned
**Scan:** MarketConnect, local `main` at `2a191dc` (M4 `US-0059` merged), branch `feature/us-0060-moderate`. Reused [solution-map.md](../solution-map.md) and verified M4 working-tree additions (`Verification.cs`, `ReviewerAdministration.cs`, `Listing.cs`, `SharingProfile.cs`, `Activity.cshtml`). Static inspection only; no live runtime or database execution.

## Overall model pairing

Recommendations use the Aspire Story Planner model matrix snapshot dated `2026-12-16`. Effort means Claude effort, Codex reasoning effort, or Gemini thinking level. Confirm availability in the chosen harness before execution. These recommendations do not change the current session's model.

**Human Tight-Loop pairing and assertion review (T-2, T-4, T-5, T-6):**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6.3-astra` | `high` | `gpt-6.3-astra` | `high` |
| Antigravity | Gemini 4 Carbon | `high` | Gemini 4 Carbon | `high` |

**Agent-Assisted implementation and scenario design (T-1, T-3, T-7):**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.2-sol` | `medium` | `gpt-6.1-terra` | `medium` |
| Antigravity | Gemini 4 Neon (Medium) | `medium` | Gemini 4 Hydrogen (Low) | `low` |

## Story and decisions

See [story.md](story.md) for full personas, ubiquitous language, and Gherkin acceptance criteria (`AC-1`–`AC-12`, mapping all 12 source criteria in [05-moderate.md](../05-moderate.md)).

Key decisions shaping implementation:
- **Staff separation:** Explicit `ModeratorGrant` in `MarketConnectDb` managed by `SysAdmin` (`/Admin/Moderators`, mirroring `ReviewerAdministration.cs`). `SysAdmin` alone grants no `/Moderation` access; `Moderator` cannot suspend Members. Self-exclusion applies to both roles.
- **Reporting & grouping:** Dedicated `/Report` page in `MarketConnect.App` with structured reason categories + optional note (required for *Other*), neutral receipt confirmation, and atomic grouping of repeat reports onto the single open `ModerationCase` per subject.
- **Queue, claim & severity:** Reuse M4's 15-minute exclusive claim for investigating/resolving a case. Queue orders `Critical > High > Medium > Unassigned > Low`, oldest open case first within each severity.
- **Listing removal & visibility:** Upholding a listing report lets the Moderator choose **Permanent removal** (`ModerationRemoved`, read-only notice with reason) or **Soft removal** (`SoftRemoved`, Sharer edits & resubmits to the Moderation queue). Suspension uses a separate `SuspensionHidden` flag so reinstatement never revives expired produce, self-paused offers, or Moderator-removed listings.
- **Suspended Member experience:** A suspended Member stays signed in but is restricted across `MarketConnect.App` to `/Suspended`, showing their account summary, mandatory suspension reason, and configured support link (`Moderation:SupportContactUrl`).
- **Retention & Activity:** Moderation cases and suspension records store `RetainUntilUtc` from configurable 7-year defaults (`OI-05`, `OI-02`). `ActivityEntry` is generalized to navigate directly to listings, removal/resubmit notices, report outcomes, warnings, and M4 verification cases (`US-008 AC3`).

## Journey flow

```mermaid
flowchart TD
    Subject[Listing or Member profile] --> CanReport{Signed in, active & not own subject?}
    CanReport -->|No| NoBtn[No report action shown]
    CanReport -->|Yes| ReportPage[Dedicated Report page: reason + note]
    ReportPage --> Valid{Reason valid?}
    Valid -->|No| ReportPage
    Valid -->|Yes| OpenCase{Open case on subject?}
    OpenCase -->|Yes| Attach[Attach report to existing open case]
    OpenCase -->|No| NewCase[Create Unassigned moderation case]
    Attach --> Receipt[Neutral confirmation]
    NewCase --> Receipt

    Mod[Moderator] --> ModAuth{Explicit Moderator grant & not involved?}
    ModAuth -->|No| DenyMod[Access denied]
    ModAuth -->|Yes| Queue[Queue: Critical > High > Medium > Unassigned > Low, oldest first]
    Queue --> Claim{15-min claim available?}
    Claim -->|No| Queue
    Claim -->|Yes| Detail[Claimed case detail]
    Detail --> Severity[Set severity → queue reorders]
    Detail --> Action{Resolution}
    Action -->|Dismiss| Dismissed[Close with reason, 7-yr retention, alert all reporters]
    Action -->|Uphold listing: Permanent| Perm[Permanently remove listing, alert Sharer + reporters]
    Action -->|Uphold listing: Soft| Soft[Soft-remove listing, alert Sharer + reporters]
    Soft --> EditResubmit[Sharer edits & resubmits → Moderation queue]
    Action -->|Uphold Member: Warn| Warn[Record formal warning, alert Member + reporters]
    Action -->|Uphold Member: Escalate| Esc[Admin escalations queue]

    Admin[SysAdmin] --> AdminPath{Escalated case or direct Member lookup}
    AdminPath --> Suspend[Suspend Member with mandatory reason]
    Suspend --> Hide[Hide active listings via SuspensionHidden]
    Suspend --> Restrict[Member restricted to /Suspended + reason + support link]
    AdminPath --> Reinstate[Reinstate suspended Member]
    Reinstate --> Restore[Restore SuspensionHidden listings and retain 7-yr record]

    Member[Active Member] --> Activity[Activity list]
    Activity -->|Open alert| Direct[Direct target: listing, removal/edit notice, warning, or verification]
```

## Interaction sequence

```mermaid
sequenceDiagram
    actor M as Member
    participant App as MarketConnect.App
    participant Admin as MarketConnect.Admin
    participant ModSvc as ModerationWorkflow (proposed)
    participant DB as MarketConnectDb
    actor Mod as Moderator
    actor Sys as SysAdmin

    M->>App: POST /Report (subject, reason, note)
    App->>ModSvc: Validate active Member, non-self, subject exists
    ModSvc->>DB: Attach to open ModerationCase or create Unassigned case
    ModSvc-->>App: Neutral receipt confirmation

    Mod->>Admin: Open /Moderation & claim case
    Admin->>ModSvc: Verify ModeratorGrant & not reporter/subject
    ModSvc->>DB: Reserve 15-min claim & persist ModerationAudit
    alt Denied or claimed by another Moderator
        ModSvc-->>Admin: Refresh queue without mutation
    else Claimed
        Mod->>Admin: Update severity or resolve (Dismiss / Remove / SoftRemove / Warn / Escalate)
        Admin->>ModSvc: Recheck grant, claim & concurrency token
        ModSvc->>DB: Commit outcome, 7-yr RetainUntilUtc, listing state, ActivityEntry alerts & durable audit
        ModSvc-->>Admin: Case updated
    end

    opt Escalated case or direct suspension
        Sys->>Admin: Suspend or reinstate Member (mandatory reason)
        Admin->>ModSvc: Verify SysAdmin & non-self
        ModSvc->>DB: Record MemberSuspension (7-yr retention), toggle SuspensionHidden on active listings, audit & alerts
        ModSvc-->>Admin: Confirmation
    end

    M->>App: Any request while suspended
    App->>DB: Check SharingProfile.Suspended
    App-->>M: Redirect to /Suspended (account summary, reason, support link)

    M->>App: Open /Activity & follow alert link
    App->>DB: Resolve generalized ActivityEntry target
    App-->>M: Navigate directly to listing, removal/edit view, warning, or verification case
```

## Solution context

Observed at local `main` `2a191dc`. Proposed additions do not exist yet and follow existing M3/M4 conventions.

| Project / path | Status | Evidence / proposed role |
|---|---|---|
| `MarketConnect.Domain/Listing.cs` | Observed | Add `ModerationStatus` (`None`, `SoftRemoved`, `ModerationRemoved`), `ModerationReason`, `SuspensionHidden`; update visibility helper |
| `MarketConnect.Domain/SharingProfile.cs` | Observed | Add `Suspended`, `SuspensionReason`, `SuspendedAt` |
| `MarketConnect.Domain/Verification.cs` | Observed | Generalize `ActivityEntry` with target type, target ID, and summary/label while keeping M4 verification compatibility |
| `MarketConnect.Domain/Moderation.cs` | Proposed new | `ModerationCase`, `ModerationReport`, `ModerationWarning`, `ModeratorGrant`, `MemberSuspension`, `ModerationAudit`, `ModerationOptions` |
| `MarketConnect.Data/MarketConnectDbContext.cs` & migration | Observed | DbSets, filtered unique index for one open case per subject, retention columns, generalized `ActivityEntry` |
| `MarketConnect.Data/ModerationWorkflow.cs` | Proposed new | Transactional report grouping, queue ordering, 15-min claims, resolution, resubmission, suspension/reinstatement, retention & durable audit (mirrors `VerificationWorkflow.cs`) |
| `MarketConnect.App/Pages/Report.cshtml(.cs)` | Proposed new | Dedicated Report page for Listing or Member profile with structured reasons + neutral confirmation |
| `MarketConnect.App/Pages/Suspended.cshtml(.cs)` & filter | Proposed new | Restricted `/Suspended` account view + enforcement filter across member pages (`MemberAuthentication.cs` precedent) |
| `MarketConnect.App/Pages/Activity.cshtml(.cs)` & `Pages/Listings/*` | Observed | Direct alert navigation (`US-008 AC3`), read-only permanent removal notice, soft-removal edit & resubmit |
| `MarketConnect.Admin/ModeratorAdministration.cs` & `Pages/Admin/Moderators.cshtml(.cs)` | Proposed new | `SysAdminOnly` grant/revoke of `ModeratorGrant` with durable audit (mirrors `ReviewerAdministration.cs`) |
| `MarketConnect.Admin/Pages/Moderation/*` | Proposed new | Moderator queue, case detail/claim/triage/resolve, resubmission review, 7-yr case history (mirrors `Pages/Verification.cshtml`) |
| `MarketConnect.Admin/Pages/Admin/Suspensions/*` | Proposed new | `SysAdminOnly` escalations queue, direct Member suspension/reinstatement, 7-yr suspension history |
| `MarketConnect.App.Tests` & `MarketConnect.Admin.Tests` | Observed | `ModerationTests.cs` (SQL/HTTP), `AdminAuthorizationIntegrationTests.cs`, `moderate.e2e.cjs` (Playwright) |

## Test plan

Reuse existing `MarketConnect.App.Tests` (xUnit + disposable SQL Server + Playwright via `run-profile.cjs`) and `MarketConnect.Admin.Tests` (xUnit + AngleSharp + `AdminAuthorizationIntegrationTests`). Tag new xUnit tests with `[Trait("Story", "US-0060")]` and `[Trait("AC", "AC-n")]`.

| Matrix row | ACs | Level | Project | Verification intent |
|---|---|---|---|---|
| M5-1 Schema & backward compatibility | AC-8, AC-11 | SQL Integration | `MarketConnect.App.Tests` | Upgrade from M4 migration preserves existing `SharingProfile`, `Listing`, and M4 `ActivityEntry` rows; retention defaults = 7 years. |
| M5-2 Staff grant & isolation matrix | AC-12 | Integration | `MarketConnect.Admin.Tests` | `SysAdmin` grants/revokes `Moderator` with audit; self-grant & non-staff rejected; `SysAdmin` blocked from `/Moderation`; `Moderator` blocked from `/Admin/Suspensions`. |
| M5-3 Report submission & grouping race | AC-1, AC-2 | SQL + HTTP Integration | `MarketConnect.App.Tests` | Structured reason + *Other* validation; Visitor/self-report/suspended-Member rejected; repeat reports attach to one open case; concurrent first-report race creates one case. |
| M5-4 Queue order, 15-min claim & dismissal | AC-3, AC-4, AC-5 | SQL Integration | `MarketConnect.App.Tests` | Grouping, self-exclusion, `Critical > High > Medium > Unassigned > Low` + oldest-first ordering; competing claim/expiry/revocation rejected; dismissal alerts all reporters & sets 7-yr `RetainUntilUtc`. |
| M5-5 Listing removal (permanent vs soft) & resubmission | AC-6, AC-8 | SQL + HTTP Integration | `MarketConnect.App.Tests` | Permanent removal hides from Discovery & blocks edit; soft removal allows edit & resubmit back to queue; approval restores listing; Sharer & all reporters alerted. |
| M5-6 Member warning & escalation handoff | AC-7, AC-8 | SQL Integration | `MarketConnect.App.Tests` | Formal warning alerts Member & reporters; escalation moves case to Admin queue; reporters notified once `SysAdmin` finalises; audit failure rolls back transaction. |
| M5-7 Suspension, `/Suspended` enforcement & selective restore | AC-8, AC-9, AC-10 | SQL + HTTP Integration | `MarketConnect.App.Tests` | Mandatory reason & non-self enforced; active listings get `SuspensionHidden`; `/Suspended` blocks all sharing routes; reinstatement restores only `SuspensionHidden` listings and retains 7-yr record. |
| M5-8 Generalized Activity navigation | AC-11 | HTTP + Playwright E2E | `MarketConnect.App.Tests` | Every alert type navigates directly to target; permanently removed listing alert opens read-only notice (no 404); M4 verification alerts & unseen badge still pass. |
| M5-9 Full M5 demonstration E2E | AC-1..AC-12 | Playwright E2E | `MarketConnect.App.Tests` | `moderate.e2e.cjs` executes both M5 demonstration flows across Member, Moderator, and `SysAdmin` sessions against a disposable database. |

---

## Tasks and order

Parallelism: After **T-1**, **T-2** (Admin Moderator grants) and **T-3** (App Report submission) can run in parallel without file contention. **T-4** depends on T-1, T-2, T-3. **T-5** depends on T-4. **T-6** depends on T-1 and T-5. **T-7** depends on T-5 and T-6.

---

### T-1 — Schema, listing moderation states, generalized Activity and retention options

**Covers:** Prerequisite for T-2 through T-7; schema foundation for AC-8, AC-11
**Touches:** `MarketConnect.Domain/Listing.cs`, `MarketConnect.Domain/SharingProfile.cs`, `MarketConnect.Domain/Verification.cs`, proposed `MarketConnect.Domain/Moderation.cs`, `MarketConnect.Data/MarketConnectDbContext.cs`, proposed EF migration after `20261216094033_MemberVerification`, `MarketConnect.App/Discovery.cs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Scenario Review**
**Complexity / confidence:** M / High
**Rationale:** Medium blast radius across Domain, Data, Discovery, and existing M4 Activity rows; strong M4 schema precedent keeps confidence High.
**Tests:** Matrix row M5-1; existing `DiscoveryTests.cs` and `VerificationTests.cs` regressions
**Depends on:** M4 (`US-0059`, merged at `2a191dc`)
**Design constraints:** Separate `ModerationStatus` (`None`, `SoftRemoved`, `ModerationRemoved`) and `SuspensionHidden` from `Listing.Paused`; enforce at most one open `ModerationCase` per subject via filtered unique index; default `CaseRetentionYears = 7` and `SuspensionRetentionYears = 7`; preserve existing M4 `ActivityEntry` behaviour.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.2-sol` | `medium` | `gpt-6.1-terra` | `medium` |
| Antigravity | Gemini 4 Neon (Medium) | `medium` | Gemini 4 Hydrogen (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context & goal:** Story `US-0060`, Task `T-1`. Add the M5 moderation/suspension domain model, EF Core migration, listing visibility guards, generalized `ActivityEntry` target metadata, and `ModerationOptions` across `MarketConnect.Domain`, `MarketConnect.Data`, and `MarketConnect.App` so T-2..T-7 can build cleanly without breaking M3/M4.
- **Read first:** `MarketConnect.Domain/Listing.cs`, `MarketConnect.Domain/SharingProfile.cs`, `MarketConnect.Domain/Verification.cs`, `MarketConnect.Data/MarketConnectDbContext.cs`, `MarketConnect.App/Discovery.cs`, `MarketConnect.App.Tests/VerificationTests.cs`.
- **Scope:** Permitted: `MarketConnect.Domain/`, `MarketConnect.Data/`, `MarketConnect.App/Discovery.cs`, `MarketConnect.App/Program.cs` (options binding), `MarketConnect.App.Tests/`. Exclude UI pages and staff workflows (T-2..T-7) and planning docs.
- **Steps & tests:**
  1. Define `Moderation.cs` entities (`ModerationCase`, `ModerationReport`, `ModerationWarning`, `ModeratorGrant`, `MemberSuspension`, `ModerationAudit`, `ModerationOptions` with 7-year defaults and `SupportContactUrl`).
  2. Add `ModerationStatus`, `ModerationReason`, `SuspensionHidden` to `Listing` and `Suspended`, `SuspensionReason`, `SuspendedAt` to `SharingProfile`. Update Discovery queries to exclude `SoftRemoved`, `ModerationRemoved`, and `SuspensionHidden`.
  3. Generalize `ActivityEntry` with target type/id/message fields while preserving M4 `CaseId`/`Kind`/`Event` mapping.
  4. Generate EF Core migration on top of `20261216094033_MemberVerification` with a filtered unique index preventing duplicate open cases for the same `(SubjectKind, SubjectId)`.
  5. Add M5-1 SQL upgrade test in `MarketConnect.App.Tests/ModerationTests.cs` tagged `[Trait("Story", "US-0060")]`.
- **Review point:** Present the EF migration diff, `ActivityEntry` backward-compatibility mapping, and M5-1 test scenarios before finalizing T-1; proceed on natural-language approval.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build`, `dotnet test MarketConnect.App.Tests --no-build`.
- **Stop conditions:** Stop if `MarketConnectDbContext` has uncommitted model drift or if M4 `VerificationTests` fail on baseline.

---

### T-2 — Grant and revoke Moderator authority with durable audit

**Covers:** AC-12 (staff grant isolation & audit)
**Touches:** Proposed `MarketConnect.Admin/ModeratorAdministration.cs`, proposed `MarketConnect.Admin/Pages/Admin/Moderators.cshtml(.cs)`, `MarketConnect.Admin/Pages/Admin/Index.cshtml`, `MarketConnect.Data/ModerationWorkflow.cs` (grant methods), `MarketConnect.Admin.Tests/`
**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** S / High
**Rationale:** Security sensitivity is High (staff permission grant/revocation and admin audit); direct M4 `ReviewerAdministration.cs` precedent keeps confidence High.
**Tests:** Matrix row M5-2; existing `AdminAuthorizationIntegrationTests.cs` and `PageModelAuditCoverageTests.cs`
**Depends on:** T-1 (`ModeratorGrant` & `ModerationAudit` schema)
**Design constraints:** `SysAdminOnly` page; reject self-grant and non-staff targets (`RegistrationConsentUtc != null`); record durable audit in `AdminAuditEvent` and `ModerationAudit`; granting `Moderator` must not grant `SysAdmin` or `Verification Reviewer`, and `SysAdmin` alone must not grant `Moderator`.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6.3-astra` | `high` | `gpt-6.3-astra` | `high` |
| Antigravity | Gemini 4 Carbon | `high` | Gemini 4 Carbon | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** Staff privilege assignment (`ModeratorGrant`) and audit guarantees are security-sensitive boundaries that must be verified against `AdminAuthorizationIntegrationTests` and `PageModelAuditCoverageTests`.
- **Verifiable increments:**
  1. Implement `ModeratorAdministration.cs` mirroring `ReviewerAdministration.cs`, enforcing `SysAdminRole`, non-self, staff-only target, and durable audit rollback on failure.
  2. Add `/Admin/Moderators` page and link from `/Admin/Index.cshtml`.
  3. Extend `AdminAuthorizationIntegrationTests` and `ModerationTests` for M5-2 (grant, revoke, self-grant denial, non-staff denial, audit coverage).
- **Delegable sliver (UI markup & test scaffold):** Once `ModeratorAdministration.cs` is approved, delegating `/Admin/Moderators.cshtml` markup and M5-2 test boilerplate can use `claude-sonnet-5-5` (`low`) / `gpt-6.1-terra` (`medium`) / Gemini 4 Hydrogen (Low) (`low`) for both implementation and test writing.

---

### T-3 — Report a listing or Member profile with repeat grouping

**Covers:** AC-1, AC-2
**Touches:** Proposed `MarketConnect.App/Pages/Report.cshtml(.cs)`, `MarketConnect.App/Pages/Listings/*`, `MarketConnect.App/Pages/Profile.cshtml`, `MarketConnect.Data/ModerationWorkflow.cs` (report submission), `MarketConnect.App.Tests/ModerationTests.cs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Scenario Review**
**Complexity / confidence:** M / High
**Rationale:** Concurrency handling on simultaneous first reports and anti-abuse validation (self-report, Visitor, suspended Member) warrant Scenario Review; clean Razor Pages precedent keeps confidence High.
**Tests:** Matrix row M5-3; existing `DiscoveryPageTests.cs` and `SharingProfileTests.cs`
**Depends on:** T-1 (`ModerationCase` & `ModerationReport` schema + filtered unique index)
**Design constraints:** Dedicated `/Report` page with structured reason categories + optional note (required when *Other* is selected); hide Report action for Visitors and on own listing/profile and reject server-side; neutral confirmation never discloses prior reporters; concurrent first reports create exactly one open case.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.2-sol` | `medium` | `gpt-6.1-terra` | `medium` |
| Antigravity | Gemini 4 Neon (Medium) | `medium` | Gemini 4 Hydrogen (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context & goal:** Story `US-0060`, Task `T-3`. Let signed-in active Members report another Member's listing or profile via `/Report`, grouping repeat reports onto the existing open case.
- **Acceptance criteria:** Full text of `AC-1` and `AC-2` from [story.md](story.md).
- **Read first:** `MarketConnect.App/Pages/Profile.cshtml`, `MarketConnect.App/Pages/_Offer.cshtml`, `MarketConnect.Data/ModerationWorkflow.cs`, `MarketConnect.Domain/Moderation.cs`.
- **Scope:** Permitted: `MarketConnect.App/Pages/Report.cshtml(.cs)`, report links on listing detail and `Profile.cshtml`, `MarketConnect.Data/ModerationWorkflow.cs`, `MarketConnect.App.Tests/ModerationTests.cs`. Exclude Moderator UI (T-4/T-5) and suspension enforcement filter (T-6, though reject `profile.Suspended == true` in `ModerationWorkflow`).
- **Steps & tests:**
  1. Implement `SubmitReportAsync` in `ModerationWorkflow` validating active non-suspended reporter, existing non-self target, valid reason (and non-empty note for *Other*), attaching to existing open `ModerationCase` or creating a new `Unassigned` case with unique-index race retry.
  2. Add `/Report` Razor Page and link it from listing detail and Member profile (hidden for Visitors and self).
  3. Add M5-3 tests covering validation, *Other* note, Visitor/self/suspended rejection, repeat grouping (same & different reporter), neutral confirmation, and two-context concurrent first-report race.
- **Review point:** Review M5-3 test scenarios and concurrency retry logic before running final verification.
- **Verification:** `dotnet test MarketConnect.App.Tests --filter "Story=US-0060"` and full `MarketConnect.App.Tests` regression.
- **Stop conditions:** Stop if filtered unique index conflict handling fails on SQL Server or if existing listing/profile tests regress.

---

### T-4 — Moderation queue, 15-minute claim, severity triage and dismissal

**Covers:** AC-3, AC-4, AC-5, AC-8 (case retention & audit), AC-12 (Moderator access & self-exclusion)
**Touches:** `MarketConnect.Data/ModerationWorkflow.cs`, proposed `MarketConnect.Admin/Pages/Moderation/Index.cshtml(.cs)`, `Case.cshtml(.cs)`, `History.cshtml(.cs)`, `MarketConnect.Admin/Program.cs`, `MarketConnect.App.Tests/ModerationTests.cs`, `MarketConnect.Admin.Tests/`
**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** L / High
**Rationale:** Security sensitivity is High (cross-host staff authorization, self-exclusion on both reporter and subject, exclusive 15-minute claim locking, durable audit rollback).
**Tests:** Matrix row M5-4; M5-2 isolation checks for `/Moderation`
**Depends on:** T-1, T-2, T-3
**Design constraints:** Require active `ModeratorGrant`; exclude any case where staff user is reporter or subject; queue order `Critical > High > Medium > Unassigned > Low` (oldest open case first within severity); 15-min renewable claim; dismissal requires reason, sets 7-yr `RetainUntilUtc`, writes durable audit (rollback on failure), and sends privacy-safe unseen Activity alert to **all** attached reporters.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6.3-astra` | `high` | `gpt-6.3-astra` | `high` |
| Antigravity | Gemini 4 Carbon | `high` | Gemini 4 Carbon | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** Enforces Moderator isolation from `SysAdmin`, self-exclusion against both reporter and reported Member identities, concurrency-safe 15-minute claims, and transactional audit/alert consistency.
- **Verifiable increments:**
  1. Implement `ModerationWorkflow` queue query (grouped counts, severity sort, self-exclusion), claim/renew/release, severity update, and dismiss transition with 7-year `RetainUntilUtc` and transactional audit + multi-reporter `ActivityEntry` inserts.
  2. Add `/Moderation/Index`, `/Moderation/Case`, and `/Moderation/History` in `MarketConnect.Admin` (mirroring `/Verification.cshtml` auth and claim-refresh patterns), including clear empty-queue state and text-labelled severity badges.
  3. Add M5-4 SQL/HTTP tests (competing Moderator claims, claim expiry, revocation mid-claim, severity reorder, multi-reporter dismissal alerts, audit failure rollback).
- **Delegable sliver (Queue & History Razor markup):** Once `ModerationWorkflow` contracts and auth checks are locked, Razor markup for `/Moderation/Index.cshtml` and `/Moderation/History.cshtml` can be delegated using `claude-sonnet-5-5` (`medium`) / `gpt-6.2-sol` (`medium`) / Gemini 4 Neon (Medium) (`medium`) with `claude-sonnet-5-5` (`low`) / `gpt-6.1-terra` (`medium`) / Gemini 4 Hydrogen (Low) (`low`) for view tests.

---

### T-5 — Uphold listing and Member reports (permanent/soft removal, resubmission, warning and escalation)

**Covers:** AC-6, AC-7, AC-8
**Touches:** `MarketConnect.Data/ModerationWorkflow.cs`, `MarketConnect.Admin/Pages/Moderation/Case.cshtml(.cs)`, `MarketConnect.App/Pages/Listings/*` (read-only permanent removal notice + soft-removal edit & resubmit), `MarketConnect.App.Tests/ModerationTests.cs`
**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** L / High
**Rationale:** Security sensitivity and reversibility are High (permanent listing removal, soft-removal resubmission state machine, formal warnings, and escalation handoff to `SysAdmin`).
**Tests:** Matrix rows M5-5, M5-6
**Depends on:** T-4
**Design constraints:** Upholding a listing report offers **Permanent removal** (`ModerationRemoved`, read-only notice with reason, cannot edit/republish) or **Soft removal** (`SoftRemoved`, Sharer edits & resubmits into Moderation queue for approve or permanent-remove); both alert Sharer with reason and all reporters with privacy-safe summary; upholding a Member report offers **Formal warning** (alerts Member + reporters) or **Escalate to Administrator** (moves to Admin escalations queue; reporters alerted once `SysAdmin` finalises); 7-year `RetainUntilUtc` and durable audit rollback throughout.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6.3-astra` | `high` | `gpt-6.3-astra` | `high` |
| Antigravity | Gemini 4 Carbon | `high` | Gemini 4 Carbon | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** Permanent listing removal is irreversible, soft-removal resubmission re-enters the moderation queue with owner-only edit boundaries, and Member escalation hands off authority cleanly to `SysAdmin`.
- **Verifiable increments:**
  1. Extend `ModerationWorkflow` with `UpholdListingAsync` (Permanent vs Soft), `ResubmitSoftRemovedListingAsync`, `ReviewResubmissionAsync` (Approve → Active or Reject → Permanent removal), `IssueWarningAsync`, and `EscalateCaseAsync`.
  2. Wire uphold controls in `MarketConnect.Admin/Pages/Moderation/Case.cshtml(.cs)` and add the Sharer's read-only removal notice and soft-removal edit/resubmit flow in `MarketConnect.App/Pages/Listings/*`.
  3. Add M5-5 and M5-6 tests (Discovery exclusion, blocked edit on permanent removal, soft-removal edit & resubmit approval/rejection loop, warning alerts, escalation state, audit rollback).
- **Delegable sliver (Sharer removal notice & resubmit Razor view):** Once workflow states are verified, Razor markup for the read-only removal notice and resubmit banner can be delegated with `claude-sonnet-5-5` (`low`) / `gpt-6.1-terra` (`medium`) / Gemini 4 Hydrogen (Low) (`low`) for implementation and tests.

---

### T-6 — Administrator suspension, restricted `/Suspended` experience and reinstatement

**Covers:** AC-8, AC-9, AC-10, AC-12 (`SysAdmin` boundary)
**Touches:** `MarketConnect.Data/ModerationWorkflow.cs`, proposed `MarketConnect.Admin/Pages/Admin/Suspensions/Index.cshtml(.cs)`, `Member.cshtml(.cs)`, `History.cshtml(.cs)`, `MarketConnect.Admin/Pages/Admin/Index.cshtml`, proposed `MarketConnect.App/Pages/Suspended.cshtml(.cs)`, `MarketConnect.App/MemberAuthentication.cs` (or Razor Pages filter), `MarketConnect.App.Tests/ModerationTests.cs`, `MarketConnect.Admin.Tests/`
**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** L / High
**Rationale:** Security sensitivity is High (global access restriction across `MarketConnect.App`, `SysAdmin`-only suspension/reinstatement, non-self enforcement, selective listing visibility restoration, and 7-year retention).
**Tests:** Matrix row M5-7; M5-2 `SysAdmin` boundary checks
**Depends on:** T-1, T-5 (escalated case handoff)
**Design constraints:** `SysAdminOnly`; block self-suspension; require mandatory suspension reason; allow suspension from escalated case (resolving the escalation and notifying attached reporters privacy-safely; or `SysAdmin` can issue warning / return to Moderator) OR directly from a Member record; set `SuspensionHidden = true` only on active listings; immediately redirect suspended Member on any `MarketConnect.App` request to `/Suspended` (showing account summary, reason, configured `SupportContactUrl`, and Sign Out); invoke extensible counterparty-alert hook (no-op until M6/M7); reinstatement restores only `SuspensionHidden` listings and retains 7-year suspension history (`OI-02`).

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6.3-astra` | `high` | `gpt-6.3-astra` | `high` |
| Antigravity | Gemini 4 Carbon | `high` | Gemini 4 Carbon | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** Suspension enforcement touches every authenticated route in `MarketConnect.App`, must not accidentally lock out sign-out or leak other Members' data, and must preserve listing states (`Paused`, `Expired`, `ModerationRemoved`, `SoftRemoved`) across suspend/reinstate cycles.
- **Verifiable increments:**
  1. Implement `SuspendMemberAsync`, `ReinstateMemberAsync`, and `ResolveEscalationAsync` in `ModerationWorkflow` with 7-year `RetainUntilUtc`, durable audit rollback, selective `SuspensionHidden` toggling, and an `ICounterpartySuspensionNotifier` no-op hook for M6/M7.
  2. Add `SysAdminOnly` `/Admin/Suspensions` pages (escalations queue, direct Member lookup/action, 7-year suspension history).
  3. Add `/Suspended` page and a Razor Pages filter/middleware in `MarketConnect.App` redirecting suspended Members to `/Suspended` (allowing `/Suspended` and `/Logout` only) and rejecting direct POSTs to `/Listings/*` and `/Report`.
  4. Add M5-7 tests (escalated & direct suspension, mandatory reason, non-self, selective restore preserving paused/expired/removed, direct POST bypass attempts while suspended, 7-yr history).
- **Delegable sliver (`/Suspended` page & history table markup):** Once the enforcement filter and workflow methods are verified, delegating `/Suspended.cshtml` and `History.cshtml` markup can use `claude-sonnet-5-5` (`low`) / `gpt-6.1-terra` (`medium`) / Gemini 4 Hydrogen (Low) (`low`).

---

### T-7 — Generalized Activity alert navigation and M5 browser verification

**Covers:** AC-11 and full M5 end-to-end demonstration (AC-1..AC-12)
**Touches:** `MarketConnect.App/Pages/Activity.cshtml(.cs)`, proposed `MarketConnect.App/Pages/ActivityDetail.cshtml(.cs)` (for report outcome / warning notices), `MarketConnect.App.Tests/moderate.e2e.cjs`, `MarketConnect.App.Tests/run-profile.cjs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Scenario Review**
**Complexity / confidence:** M / High
**Rationale:** Cross-feature Activity routing and multi-persona Playwright verification have clear M4 `verify.e2e.cjs` precedent; Scenario Review ensures both M5 demonstration flows and M4 regressions are covered.
**Tests:** Matrix rows M5-8, M5-9; existing `verify.e2e.cjs` and `discover.e2e.cjs` regressions
**Depends on:** T-5, T-6
**Design constraints:** Every alert in `/Activity` navigates directly to its target (M4 `/Verification#case-{id}`, active listing, read-only permanent removal notice with reason, soft-removal edit/resubmit page, privacy-safe report outcome summary, formal warning notice, or `/Listings/Mine` on reinstatement); never 404 on a removed listing; preserve M4 newest-first ordering, 20-per-page pagination, and displayed-only unseen acknowledgement.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.2-sol` | `medium` | `gpt-6.1-terra` | `medium` |
| Antigravity | Gemini 4 Neon (Medium) | `medium` | Gemini 4 Hydrogen (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context & goal:** Story `US-0060`, Task `T-7`. Wire direct alert navigation in `/Activity` for all M4 and M5 alert types (`US-008 AC3`) and add `moderate.e2e.cjs` proving both M5 demonstration flows end-to-end in a real browser.
- **Acceptance criteria:** Full text of `AC-11` plus both M5 demonstration scenarios from [05-moderate.md](../05-moderate.md#demonstration).
- **Read first:** `MarketConnect.App/Pages/Activity.cshtml(.cs)`, `MarketConnect.App.Tests/verify.e2e.cjs`, `MarketConnect.App.Tests/run-profile.cjs`.
- **Scope:** Permitted: `MarketConnect.App/Pages/Activity.cshtml(.cs)`, `MarketConnect.App/Pages/ActivityDetail.cshtml(.cs)` (or route targets), `MarketConnect.App.Tests/moderate.e2e.cjs`, `MarketConnect.App.Tests/run-profile.cjs`, `MarketConnect.App.Tests/ModerationTests.cs`. Exclude M6/M7 request/exchange alerts.
- **Steps & tests:**
  1. Update `/Activity` to resolve direct links for all M4 and M5 alert types without breaking M4's seen-acknowledgement script or pagination.
  2. Add `moderate.e2e.cjs` exercising Demo 1 (repeat reports on same subject → grouping → severity reorder → dismiss one case → uphold & remove listing → follow Activity alert to removal notice) and Demo 2 (warn Member, escalate → `SysAdmin` suspend with mandatory reason → check hidden listings & `/Suspended` view → reinstate → inspect 7-year case & suspension histories).
  3. Wire `moderate.e2e.cjs` into `run-profile.cjs` and run the full test suite + coverage collection.
- **Review point:** Review the `moderate.e2e.cjs` scenario list against [05-moderate.md](../05-moderate.md#demonstration) before final E2E execution.
- **Verification:** `dotnet test MarketConnect.slnx --no-build`, `npm run test:e2e` in `MarketConnect.App.Tests`, and coverage check via `dotnet-coverage`.
- **Stop conditions:** Stop if M4 `verify.e2e.cjs` or `discover.e2e.cjs` regresses.

---

## Completion

Follow `story-folder.md` and `traceability-conventions.md`:
1. All seven tasks (`T-1`..`T-7`) pass unit, SQL/HTTP integration, `AdminAuthorizationIntegrationTests`, and Playwright E2E (`moderate.e2e.cjs` + existing M1/M3/M4 suites) with zero pending EF model changes.
2. Collect line and branch coverage on modified production files (`ModerationWorkflow.cs`, `ModeratorAdministration.cs`, `Listing.cs`, `SharingProfile.cs`, Razor Pages) into a git-ignored folder and verify no high-risk branch is uncovered.
3. Update [traceability.md](traceability.md) with branch commits and verification results, then repeat verification on `main` after merge and record the merged SHA.
4. Manual checks before production: accessibility walkthrough (text-labelled severity/removal/suspension badges, keyboard flow on `/Report` and `/Suspended`) and production verification of `Moderation:CaseRetentionYears`, `Moderation:SuspensionRetentionYears`, and `Moderation:SupportContactUrl`.

## Gaps and observations

| Item | Assumption / evidence needed | Affected task | Blocking? |
|---|---|---|---|
| Support contact URL | Assumed configurable via `Moderation:SupportContactUrl` (e.g. `mailto:` or help page); confirm production value before release | T-1, T-6 | No |
| Counterparty alert hook | Requests and conversations arrive in M6/M7; M5 introduces `ICounterpartySuspensionNotifier` no-op hook tested via fake | T-6 | No |
| Conversation reporting & audit | `US-006 AC1` (conversation part) and `US-043 AC2` belong to M7; `SubjectKind` enum leaves room for `Conversation` | T-1, T-3 | No |
| Account deletion vs 7-yr retention | When M2 (`US-0057`) erasure runs, retain anonymised/internal 7-year moderation and suspension records per `OI-02`/`OI-05` | Observation | No |

## Verification summary

Self-checked against `plan-template.md` §5:
- **Identity, revisions & registers:** `US-0060`, `requirements_revision: 1`, `planned_against_revision: 1`; `moderator` actor and M5 bounded-context/solution-map entries updated consistently.
- **Coverage & diagrams:** All 12 source criteria from `05-moderate.md` map to `AC-1`..`AC-12` and `T-1`..`T-7`; Mermaid flowchart and sequence diagram appear in checkpoint, `story.md`, and `implementation-plan.md` and match the touch map.
- **Models & tiers:** Every live task (`T-1`..`T-7`) and delegable sliver specifies concrete implementation and test-writing models plus effort/thinking settings for Claude Code, Codex CLI, and Antigravity using the `2026-12-16` matrix snapshot.
- **Grounding:** Observed paths verified at `main` `2a191dc`; proposed new paths clearly labelled; no application code modified during planning.

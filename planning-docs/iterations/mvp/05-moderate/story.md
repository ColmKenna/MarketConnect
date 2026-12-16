---
id: US-0060
slug: 05-moderate
title: Report a problem and resolve it
status: Planned
requirements_revision: 1
actor: member
other_actors: [moderator, staff-administrator, visitor]
bounded_context: sharing
touches: [identity-access]
source_ref: [US-006, US-043, US-044, US-048, US-008]
created: 2026-12-16
updated: 2026-12-16
---

# Report a problem and resolve it: UX & User Stories

**Generated:** 16 December 2026 · **Bounded context:** Sharing with Identity & Access
**Primary user:** Member · **Scope:** Report a listing or Member, triage and resolve moderation cases, suspend or reinstate Members, retain seven-year histories, and navigate directly from Activity alerts.

[M5 checklist](../05-moderate.md) · [Original requirements](../../00-mvp.md) · [Shared checks](../README.md#shared-checks) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)

---

## 1. Bounded Context & Scope

### Bounded context

- **Domain area:** Sharing (owning listings, profiles, Activity alerts, moderation reports, cases, warnings, and sharing suspension state).
- **Ubiquitous language:**
  - **Report** — One Member's structured submission flagging a listing or Member profile with a category and optional explanation (required for *Other*).
  - **Moderation case** — The single grouped queue item for an open subject. Repeat reports on the same open subject attach to this case rather than creating duplicates.
  - **Severity** — Triage priority assigned by a Moderator (`Unassigned`, `Low`, `Medium`, `High`, `Critical`) that automatically orders the queue (`Critical > High > Medium > Unassigned > Low`, oldest open case first within each tier).
  - **Claim** — A Moderator's exclusive, renewable 15-minute reservation of a moderation case while investigating and resolving it.
  - **Permanent removal** — A Moderator decision that permanently removes a listing from discovery and locks it against editing or republishing, leaving a read-only removal notice with reason for the Sharer.
  - **Soft removal** — A Moderator decision that hides a listing from discovery until the Sharer edits it to address the stated reason and resubmits it for Moderator review.
  - **Formal warning** — A recorded moderation sanction issued against a Member for upheld behaviour, visible to the Member and retained for seven years.
  - **Suspension** — An Administrator (`SysAdmin`) action with a mandatory reason that hides a Member's active listings (`SuspensionHidden`) and restricts the Member to a suspended-account view until reinstated.
- **Upstream contexts:** Identity & Access supplies authenticated Member and staff sessions, `SysAdmin` authority, explicit `Moderator` grant administration, and admin audit infrastructure.
- **Downstream contexts:** Discovery consumes listing visibility (`ModerationRemoved`, `SoftRemoved`, `SuspensionHidden`). Future M6–M9 features (requests, private conversations, exchanges, loans) and Iteration 3 project commitments will consume the suspension check, counterparty alert hook, and generalized Activity target links.
- **Terms that mean something different elsewhere:** *Claim* in Sharing/Moderation means a 15-minute staff case reservation (matching M4 Verification), distinct from an OIDC/Identity `Claim` in Identity & Access and from a damage/loss *Claim* in Iteration 1.

### Scope

- **In scope:**
  - Reporting a listing or Member profile via a dedicated `/Report` page with structured reason categories and optional detail (required for *Other*), plus neutral receipt confirmation (`US-006 AC1`).
  - Grouping repeat reports (from the same Member or another Member) against an open subject onto the existing open moderation case (`US-006 AC3`).
  - Explicit `Moderator` grant administration by `SysAdmin` in `MarketConnect.Admin` (isolated from `SysAdmin` and `Verification Reviewer`, with durable audit and self-exclusion).
  - Moderation queue displaying grouped subject, attached reports, reasons, reporters, severity, and age; 15-minute exclusive claim; severity assignment and automatic reordering; dismissal with reason and privacy-safe alerts to all attached reporters (`US-043 AC1, AC3, AC4`, `US-006 AC2`).
  - Upholding a listing report with Moderator choice of **Permanent removal** or **Soft removal (edit & resubmit for review)**, alerting the Sharer with the removal reason and all attached reporters with a privacy-safe resolution notice (`US-044 AC1`).
  - Upholding a Member behaviour report with either a **Formal warning** or **Escalation to Administrator (`SysAdmin`)** for suspension (`US-044 AC2`).
  - Administrator (`SysAdmin`) suspension (from an escalated case or directly from a Member record, non-self) with mandatory reason: hiding active listings (`SuspensionHidden`), restricting the Member to a `/Suspended` account view (account summary, reason, configured support link), and reinstatement restoring only `SuspensionHidden` active listings (`US-048 AC1, AC4`).
  - Configurable seven-year retention (`OI-05`, `OI-02`, default 7 years per `Q24`) on moderation cases and suspension/reinstatement records, inspectable in staff history views (`US-044 AC3`, `US-048 AC4`).
  - Generalized Activity alert navigation so opening any alert in `/Activity` navigates directly to the related listing, removal/resubmit view, report outcome, warning notice, or verification case (`US-008 AC3`).
- **Out of scope:**
  - Reporting private conversations and audited Moderator access to private conversations (`US-006 AC1` conversation part, `US-043 AC2` → M7).
  - Blocking/alerting active requests, conversations, or project commitments (`US-048 AC1` counterparty alerts → M6/M7/Iteration 3; M5 provides the extension hook).
  - Active loan tracking and return continuity during suspension (`US-048 AC2–AC3` → M9).
  - A full support-ticket or appeals workflow (use a configured support contact/help URL).
  - Email or push notifications (in-app Activity only).
- **Assumptions:**
  - M4 (`US-0059`) is merged on `main` (`2a191dc`), supplying `ActivityEntry`, `ReviewerGrant` conventions, and `MarketConnect.Admin` staff pages.
  - Retention periods are configurable via `Moderation:CaseRetentionYears` (default `7`) and `Moderation:SuspensionRetentionYears` (default `7`), and support contact via `Moderation:SupportContactUrl`.
  - When a Moderator escalates a Member behaviour case to `SysAdmin`, attached reporters receive their privacy-safe resolution alert once `SysAdmin` finalises the escalated outcome (suspend, issue formal warning instead, or close/return).

---

## 2. Personas

### Aoife, Member (Reporter)

- **Role:** Neighbour browsing listings and Member profiles.
- **Responsibilities:** Uses MarketConnect to find and share items safely.
- **Context on arrival:** She spots a misleading or unsafe listing, or inappropriate behaviour on a profile, while signed in.
- **Goal:** "Let me flag a problem quickly without exposing myself to retaliation, and tell me when it has been handled."
- **Pain points:** Blank report forms feel slow and ambiguous; silence after reporting erodes trust in the community.

### Dara, Member (Sharer / Subject)

- **Role:** Neighbour who publishes listings and participates in sharing.
- **Responsibilities:** Keeps his listings accurate and follows community rules.
- **Context on arrival:** He receives an Activity alert that a listing was removed or that he received a warning, or signs in while suspended.
- **Goal:** "Tell me clearly what happened, why, and whether I can fix my listing or contact support."
- **Pain points:** Landing on a dead 404 link or being locked out with no explanation leaves no path to correct mistakes.

### Ciara, Moderator

- **Role:** Staff member holding an explicit `Moderator` grant.
- **Responsibilities:** Triages incoming reports, prioritises safety issues, investigates cases, removes/soft-removes listings, issues formal warnings, or escalates severe Member behaviour to an Administrator.
- **Context on arrival:** Works through a shared moderation queue where multiple Members may report the same subject and another Moderator may be online at the same time.
- **Goal:** "Group duplicate reports, let me prioritise urgent safety cases first, prevent collisions with other Moderators, and choose permanent or fixable removal cleanly."
- **Pain points:** Duplicate queue rows fragment attention; accidental collisions or missing history weaken accountability.

### Conor, Authorised Staff Administrator (`SysAdmin`)

- **Role:** Platform administrator holding `SysAdmin` authority.
- **Responsibilities:** Grants and revokes `Moderator` permissions, handles escalated suspension requests or urgent direct suspensions, reinstates Members, and inspects seven-year histories.
- **Context on arrival:** Reviews escalated moderation cases or locates a Member record directly; may also hold an ordinary Member account (self-exclusion applies).
- **Goal:** "Keep Moderator triage separate from account suspension, require a clear reason on every suspension, and restore only the right listings on reinstatement."
- **Pain points:** Restoring a suspended Member's listings by flipping a generic paused flag would accidentally republish expired, self-paused, or Moderator-removed listings.

### Maeve, Visitor

- **Role:** Signed-out neighbour browsing local discovery.
- **Responsibilities:** Evaluates public offers before deciding to join.
- **Context on arrival:** No authenticated Member session.
- **Goal:** "Browse available local offers without seeing removed or suspended listings."

---

## 3. Flow Sketch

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

The interaction sequence uses observed hosts and databases; moderation/suspension services and generalized Activity links are **proposed new**.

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

---

## 4. Design Decisions

### Explicit Moderator grant vs. Identity role; SysAdmin for suspension

- **Chose:** Explicit `ModeratorGrant` in `MarketConnectDb` managed by `SysAdmin` (mirroring M4's `ReviewerGrant`), with `SysAdmin` handling suspension and reinstatement from either an escalated case or directly from a Member record.
- **Over:** A plain ASP.NET Identity `Moderator` role, or a third separate `Suspension Administrator` grant.
- **Because:** Matches M4's audited separation of duties (`SysAdmin` cannot casually triage moderation cases without a grant, and Moderators cannot suspend Members) while avoiding unnecessary staff-role sprawl in MVP.
- **Trade-off accepted:** Adds a dedicated `/Admin/Moderators` grant page alongside `/Admin/Reviewers`.

### Dedicated Report page with structured reasons vs. inline free-text form

- **Chose:** Dedicated `/Report` page linked from listing detail and Member profile views, offering structured reason categories plus an optional note (required when *Other* is selected).
- **Over:** An inline collapsible form or a free-text-only box.
- **Because:** Fits Razor Pages navigation cleanly, applies *recognition over recall* for Members, and gives Moderators consistent triage categories.
- **Trade-off accepted:** One extra navigation step from the listing/profile to `/Report` and back.

### Privacy-safe reporter resolution notices vs. full disciplinary disclosure

- **Chose:** Reporters receive a privacy-safe Activity alert (`Dismissed` vs. `Upheld — action taken`, or `Upheld — listing removed` for listing reports) without revealing whether a Member was warned/suspended or exposing internal notes. Repeat reports return a neutral confirmation that never discloses prior reporters.
- **Over:** Telling reporters the exact sanction issued against another Member.
- **Because:** Balances *visibility of system status* with Member privacy and fairness.
- **Trade-off accepted:** Reporters do not learn whether a Member report resulted in a formal warning or suspension.

### Moderator-chosen Permanent vs. Soft listing removal

- **Chose:** When upholding a listing report, the Moderator chooses **Permanent removal** (`ModerationRemoved` — permanently hidden, Sharer sees a read-only removal notice with reason) or **Soft removal** (`SoftRemoved` — hidden until the Sharer edits and resubmits it to the Moderation queue for approval). All attached reporters are notified either way.
- **Over:** Always permanently deleting/removing upheld listings.
- **Because:** Distinguishes prohibited or harmful offers from fixable mistakes (such as misleading photos or unclear descriptions) without forcing Sharers to recreate listings from scratch.
- **Trade-off accepted:** Adds a listing resubmission review state in the Moderation queue.

### Distinct listing visibility flags vs. reusing `Listing.Paused`

- **Chose:** Separate moderation removal state (`None`, `SoftRemoved`, `ModerationRemoved`) and `SuspensionHidden` flag on `Listing`, distinct from Sharer-controlled `Paused` and `SpoilBy` expiry.
- **Over:** Reusing `Listing.Paused` for moderation and suspension.
- **Because:** Guarantees that reinstating a suspended Member restores only listings hidden by the suspension, without reviving expired produce, self-paused listings, or Moderator-removed listings.
- **Trade-off accepted:** Discovery and listing queries check three visibility conditions instead of one.

### Restricted signed-in Suspended Account view vs. hard sign-in lockout

- **Chose:** A suspended Member remains able to sign in, but every protected or browsing page in `MarketConnect.App` redirects them to `/Suspended`, showing their own account summary, the suspension reason, and a configured support/resolution link.
- **Over:** Blocking sign-in at IdentityServer.
- **Because:** Lets a suspended Member see *why* they were suspended and how to contact support, while blocking all participation — and cleanly supports M9's active-loan return path later.
- **Trade-off accepted:** Requires an enforcement check on `MarketConnect.App` requests against `SharingProfile.Suspended`.

### Activity & audience policy

| Event | Recipient | Unseen on creation | Direct navigation target (`US-008 AC3`) |
|---|---|---|---|
| Report dismissed | All attached reporters | Yes | Report outcome summary (`/Activity` detail or `/Reports/{id}`) |
| Listing permanently removed | Sharer (with reason) & all reporters (privacy-safe) | Yes | Sharer → read-only removal notice on listing; Reporter → report outcome summary |
| Listing soft-removed | Sharer (with reason) & all reporters (privacy-safe) | Yes | Sharer → edit & resubmit page for listing; Reporter → report outcome summary |
| Listing resubmission approved / rejected | Sharer | Yes | Active listing (approved) or removal/edit notice (rejected) |
| Formal warning recorded | Warned Member (with reason) & all reporters (privacy-safe) | Yes | Warned Member → warning notice on Account/Activity; Reporter → report outcome summary |
| Escalated case finalised (`SysAdmin`) | All attached reporters (privacy-safe); suspended Member sees `/Suspended` | Yes | Reporter → report outcome summary |
| Member reinstated | Reinstated Member | Yes | Member profile / listings (`/Listings/Mine`) |
| M4 Verification events | Submitting Member | Per M4 policy | `/Verification#case-{id}` (preserved) |

---

## 5. User Stories

### US-0060: Report a problem and resolve it

| Field | Value |
|---|---|
| **Story** | As Aoife, I want to report unsafe, dishonest, or inappropriate listings or Members and follow activity alerts to the affected item, so that Moderators and Administrators can resolve issues fairly, protect the community, and explain every decision. |
| **Priority** | Must Have for M5 |
| **Status** | Ready |
| **Dependencies** | [M1](../01-join/story.md) confirmed identity, [M3](../03-discover/story.md) listings and profiles, [M4](../04-verify/story.md) Activity and staff permission pattern. |

**Source coverage** · Maps all 12 criteria from [05-moderate.md](../05-moderate.md#acceptance-checklist) without adding roadmap stories.

| Original | US-0060 scenarios |
|---|---|
| US-006 AC1 | AC-1 |
| US-006 AC2 | AC-5, AC-6, AC-7 |
| US-006 AC3 | AC-2 |
| US-043 AC1 | AC-3 |
| US-043 AC3 | AC-4 |
| US-043 AC4 | AC-5 |
| US-044 AC1 | AC-6 |
| US-044 AC2 | AC-7 |
| US-044 AC3 | AC-8 |
| US-048 AC1 | AC-9 |
| US-048 AC4 | AC-8, AC-10 |
| US-008 AC3 | AC-11 |

Additional safeguard: AC-12 covers staff grant isolation (`Moderator` vs `SysAdmin` vs `Verification Reviewer`), self-exclusion, and transactional/audit failure safety.

**Acceptance criteria**

**AC-1 · Submit a report on a listing or Member profile**

```gherkin
Given Aoife is a signed-in active Member viewing Dara's "Cordless Drill" listing or Dara's Member profile
When she opens the Report page, selects "Misleading or unsafe item" with an optional note (or selects "Other" with a required explanation) and submits
Then the report is queued for moderation and she sees a neutral confirmation that her report was received
And when she selects "Other" without an explanation, submission is rejected with a clear validation message
And neither a Visitor nor Dara viewing his own listing or profile is shown a report action, and direct POST attempts are rejected
```

**AC-2 · Group repeat reports on the same open subject**

```gherkin
Given an open moderation case already exists for Dara's "Cordless Drill" listing from Aoife
When another Member (or Aoife again) submits a repeat report against that same listing
Then the new report is attached to the existing open moderation case rather than creating a duplicate queue entry
And the confirmation does not disclose that another Member has already reported the listing
When two Members submit the first report on the same subject concurrently
Then only one open moderation case is created and both reports are attached to it
```

**AC-3 · View the grouped moderation queue**

```gherkin
Given Ciara holds an active Moderator grant and two reports exist on Dara's "Cordless Drill" listing plus one report on another Member's profile
When she opens the moderation queue in MarketConnect.Admin
Then she sees one grouped row for Dara's listing displaying the subject, attached report count, reasons, reporters, severity (Unassigned) and age
And any case where Ciara is the reporter or the reported Member is excluded from her queue and inaccessible by direct URL
And when no open cases exist, the queue displays a clear empty state
```

**AC-4 · Claim a case and prioritise by severity**

```gherkin
Given Ciara opens an available case in the moderation queue
When she claims the case
Then she holds an exclusive 15-minute claim and another Moderator attempting to claim or mutate the case is rejected and prompted to refresh
When Ciara assigns severity "Critical" to a newer case while an older case is "Unassigned" and another is "Low"
Then the moderation queue automatically reorders as Critical > High > Medium > Unassigned > Low, oldest open case first within each severity
And if Ciara's claim expires or her Moderator grant is revoked before saving, the action is rejected without mutating the case
```

**AC-5 · Dismiss a frivolous or duplicate report**

```gherkin
Given Ciara holds a valid claim on an open case with two attached reporters (Aoife and another Member)
When she dismisses the case as frivolous or duplicate with a mandatory dismissal reason
Then the case closes as Dismissed, the dismissal and reason are recorded in case history with a 7-year retention date
And both attached reporters receive an unseen Activity alert stating their report was reviewed and dismissed
```

**AC-6 · Uphold a listing report (permanent or soft removal)**

```gherkin
Given Ciara holds a valid claim on an open listing report against Dara's "Cordless Drill"
When she upholds the report and chooses Permanent removal with reason "Prohibited unsafe item"
Then the listing is marked permanently removed, disappears from Discovery for Visitors and Members, and cannot be edited or republished by Dara
And Dara receives an unseen Activity alert with the removal reason, and all attached reporters receive a privacy-safe "Upheld — listing removed" alert
When instead Ciara upholds a listing report and chooses Soft removal with reason "Missing safety details"
Then the listing is hidden from Discovery until Dara edits it and resubmits it for Moderator review, which re-enters the moderation queue for approve or permanent-remove resolution
```

**AC-7 · Uphold a Member behaviour report (formal warning or escalation)**

```gherkin
Given Ciara holds a valid claim on an open Member behaviour report against Dara
When she upholds the report and records a formal warning with a mandatory reason
Then the warning is recorded in case history, Dara receives an unseen Activity alert with the warning reason, and all attached reporters receive a privacy-safe "Upheld — action taken" alert
When instead Ciara upholds the report and escalates the case to an Administrator for suspension with an escalation note
Then the case moves to the SysAdmin escalations queue and Ciara cannot suspend Dara herself
And attached reporters receive their privacy-safe resolution alert once SysAdmin finalises the escalated case
```

**AC-8 · Retain seven-year case and suspension histories**

```gherkin
Given moderation retention defaults are configured to 7 years (OI-05 for cases, OI-02 for suspensions)
When any moderation case is resolved (dismissed, upheld, or escalated and finalised) or any suspension/reinstatement is saved
Then the full record is persisted with RetainUntilUtc calculated from the configured retention period and inspectable in staff history views
And if writing the durable audit record fails, the transaction rolls back with no partial status change or alert
```

**AC-9 · Suspend a Member with mandatory reason**

```gherkin
Given Conor (SysAdmin) opens an escalated moderation case for Dara or looks up Dara directly in Admin Suspensions
When Conor attempts to suspend Dara without a reason (or attempts to suspend himself)
Then the request is rejected with a validation/authorization error
When Conor suspends Dara with reason "Repeated harassment"
Then Dara's active listings are marked SuspensionHidden and vanish from Discovery, while any self-paused, expired, or Moderator-removed listings keep their prior states
And on Dara's next request to MarketConnect.App, he is restricted to the Suspended Account page displaying his account summary, the reason "Repeated harassment", and the configured support link, and is blocked from browsing, editing/publishing listings, and submitting reports
And the counterparty alert hook is invoked (no-op until M6/M7 active requests and conversations exist)
```

**AC-10 · Reinstate a suspended Member**

```gherkin
Given Dara is suspended and previously had one active listing (now SuspensionHidden), one self-paused listing, one expired produce listing, and one permanently removed listing
When Conor (SysAdmin) reinstates Dara with an optional reinstatement note
Then Dara's active listing is restored to Discovery, while his self-paused, expired, and permanently removed listings remain unchanged
And Dara regains normal Member access, receives an unseen Activity alert confirming reinstatement, and the historical suspension record remains retained for 7 years
```

**AC-11 · Navigate directly from Activity alerts**

```gherkin
Given Dara and Aoife have unseen and seen alerts in /Activity covering verification, permanent listing removal, soft listing removal, report outcome, formal warning, and reinstatement
When either Member opens a specific alert in /Activity
Then they are navigated directly to the related item (active listing, read-only permanent removal notice with reason, soft-removal edit/resubmit page, report outcome summary, warning notice, or verification case) without landing on a 404
And M4's newest-first ordering, 20-per-page pagination, and displayed-only unseen acknowledgement remain intact
```

**AC-12 · Enforce staff permission isolation and safe failure handling**

```gherkin
Given Conor (SysAdmin) has not been granted Moderator access and Ciara (Moderator) is not a SysAdmin
When Conor grants or revokes Moderator access for Ciara in /Admin/Moderators
Then the change is durably audited, self-grant and non-staff targets are rejected, and revocation immediately blocks Ciara from /Moderation
And Conor cannot access or mutate /Moderation without a Moderator grant, and Ciara cannot access or execute /Admin/Suspensions
```

**Edge cases addressed:**
- Concurrent first reports on the same subject race safely via unique filtered index / retry on open case.
- Self-reporting, self-moderation, and self-suspension are hidden in UI and rejected server-side.
- Clicking an Activity alert for a permanently removed listing shows a read-only removal notice with reason instead of a 404.
- Reinstating a suspended Member never revives expired produce, self-paused listings, or Moderator-removed listings.
- Suspended Members cannot bypass `/Suspended` by posting directly to `/Listings/New`, `/Listings/Edit`, or `/Report`.
- Durable audit failure rolls back the entire moderation or suspension transaction.

**Non-functional notes:**
- Accessibility: Status badges (severity, removed, suspended) must communicate state with text labels, not colour alone.
- Privacy: Never leak reporter identities to reported Members, never leak prior reporters on repeat reports, and never leak private warning/suspension details to reporters.

---

## 6. Requires Clarification

All core UX and domain decisions were settled during exploration. Follow-up checks deferred to later increments:
1. **M6–M7 (`06-request`, `07-agree`):** Wire active request/conversation counterparty alerts into the M5 suspension hook, add conversation reporting (`US-006 AC1`, `US-043 AC2`), and extend Activity links to requests and exchanges.
2. **M9 (`09-lend`):** Allow suspended Members with active loans to complete return confirmation (`US-048 AC2–AC3`) from the restricted `/Suspended` experience.

---

## 7. Recommended Next Steps

1. Execute [implementation-plan.md](implementation-plan.md) tasks T-1 through T-7 on `feature/us-0060-moderate`.
2. Verify both M5 demonstration scenarios end-to-end with `moderate.e2e.cjs` and SQL integration tests.
3. Update [traceability.md](traceability.md) once branch verification passes and again after merge to `main`.

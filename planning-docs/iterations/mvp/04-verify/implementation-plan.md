# US-0059 — Verify a Member and notify them — Implementation plan

[Story](story.md) · [Traceability](traceability.md) · [Original M4 checklist](../04-verify.md)

**planned_against_revision:** 1

**Generated** 2026-12-16 00:00 Dublin · **Status** In progress

Planning baseline on local main at 4651e669073e. Pending planning edits include M2, M4 and M1/M3 cross-references. The [M4 solution map supplement](../solution-map.md#m4-planning-supplement) covers the affected access, audit, profile and discovery paths. Static inspection only. No live schema or runtime conclusions.

## Overall model pairing

Use human pairing and assertion review for T-2 through T-7. The reviewer owns decisions about evidence access, irreversible changes and cross-host authority.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

For T-1 and T-8 use assisted implementation and scenario design followed by test writing against agreed outcomes.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

Recommendations use the Aspire Story Planner matrix dated 2026-12-14. Effort means Claude effort, Codex reasoning effort or Gemini thinking level. Confirm availability in the chosen harness before execution. These recommendations change no session settings.

## Story and decisions

Aoife can verify identity and address independently, correct a rejection privately and keep identity approval after a move. Niamh needs an exclusive claim to review a case. Dara sees dated approvals. Maeve sees no verification data. Conor’s permission management alone gives no access to documents.

- T-1 preserves existing discovery defaults and separates explicitly supplied residence. T-6 governs every residence change after address submission, including a move within one locality.
- T-2 keeps staff management separate from reviewing. T-3 binds each complete submission to one owner and type. T-4 combines exclusive review with durable logging before disclosure.
- T-5 reserves one valid result and confirms evidence deletion before final success. T-6 and T-7 reuse the withdrawal and recovery rules for moves and name corrections.
- T-8 connects all producers to private Activity. Submission and withdrawal start seen. Approval, rejection, required address re-verification and one overdue reminder per submission start unseen. In-app only.
- Follow the [approved status and event tables](story.md#4-design-decisions) and [12 parent criteria](../04-verify.md#acceptance-checklist). Maintain participation after email confirmation. Defer the support case system, M6 request checks and future alert producers.

## Journey flow

```mermaid
flowchart TD
    Profile[Member profile] --> Centre[Verification centre and history]
    Profile --> Move[I've moved]
    Move --> Confirm{Confirm move?}
    Confirm -->|Cancel| Profile
    Confirm -->|Yes, cancel pending address review| Await[Awaiting new address evidence]
    Await --> Upload
    Profile --> Account[Account details]
    Account --> Prior{Any existing approval?}
    Prior -->|Yes| Support[Contact support]
    Prior -->|No| Password{Fresh password accepted?}
    Password -->|No| Account
    Password -->|Yes, withdraw affected applications| Centre
    Centre --> Type{Choose type}
    Type -->|Identity| Upload[Evidence submission]
    Type -->|Address| Town[Confirm residential locality]
    Town --> Upload
    Upload --> Valid{Accepted?}
    Valid -->|Invalid or interrupted| Upload
    Valid -->|Duplicate| Centre
    Valid -->|Yes| Pending[Pending review]
    Pending -->|Member withdraws| Withdraw[Invalidate claim and delete files]
    Withdraw --> Centre
    Pending -->|Over 48 hours once| Activity[Activity and unseen count]
    Pending --> Queue[Staff queue, oldest first]
    Staff[Staff reviewer] --> Allowed{Permitted and independent?}
    Allowed -->|No| Deny[No case access]
    Allowed -->|Yes| Queue
    Queue --> Claim{Claim available?}
    Claim -->|No| Queue
    Claim -->|Yes| View[Audit access and open protected viewer]
    View -->|Exit or inactivity| Queue
    View -->|Withdrawn or revoked| Deny
    View --> Decision{Decision}
    Decision -->|Reject| Reason[Choose reason and explain Other]
    Decision -->|Approve| Finish[Recheck authority and record one outcome]
    Reason --> Finish
    Finish -->|Stale| Queue
    Finish -->|Audit or deletion failure| Retry[Block access and recover safely]
    Retry --> Finish
    Finish -->|Deletion confirmed and decision final| Activity
    Activity --> Centre
    Centre -->|Correct rejection with fresh files| Type
    Finish -->|Approved type and date| Member[Signed-in profile and listing summaries]
```

## Interaction sequence

```mermaid
sequenceDiagram
    actor M as Member
    participant App as MarketConnect.App
    participant Admin as MarketConnect.Admin
    participant V as Verification service (proposed)
    participant DB as MarketConnectDb
    participant Files as Private evidence store (proposed)
    actor R as Reviewer
    M->>App: Choose identity or address and submit
    App->>Admin: Validate session and registered identity
    App->>V: Submit as current owner
    V->>DB: Check type, active case and locality
    alt Invalid, duplicate or interrupted
        V-->>App: Explain correction or show existing case
    else Accepted
        V->>Files: Protect files for this case
        V->>DB: Commit pending case and submission activity
        V-->>App: Show pending and allow withdrawal
    end
    opt Still pending beyond 48 hours
        V->>DB: Flag ageing and add one unseen alert
    end
    R->>Admin: Open queue and claim case
    Admin->>V: Verify explicit permission and exclude own cases
    V->>DB: Reserve available case for 15 minutes
    alt Denied, stale or already claimed
        V-->>Admin: No evidence, refresh queue
    else Authorised access
        V->>DB: Recheck claim and persist access log
        opt Audit succeeded
            V->>Files: Request protected view
            Files-->>Admin: Return viewer content through authorised path
        end
    end
    alt Owner withdraws, moves or corrects name
        M->>App: Confirm change
        opt Name correction
            App->>Admin: Verify fresh password and eligibility
        end
        App->>V: Withdraw affected pending cases
    else Staff decision
        R->>Admin: Approve or reject with reason
        Admin->>V: Recheck permission, claim, owner and current facts
    end
    V->>DB: Reserve one valid transition, audit and block further access
    alt Stale action
        V-->>Admin: No conflicting write, refresh
    else Valid transition
        V->>Files: Permanently delete all affected copies
        alt Deletion or audit incomplete
            V->>DB: Preserve recoverable progress without final success
        else Confirmed
            V->>DB: Finalise status, history and activity exactly once
        end
    end
    M->>App: Open Activity
    App->>DB: Read own newest entries and acknowledge displayed IDs
    App-->>M: Show outcome, next action and remaining unseen count
```

The diagram shows logical responsibilities. Keep the existing App and Admin hosts unless technical evidence requires another deployment. Use an authenticated private boundary for staff requests to Sharing. The Member password stays at the identity host. Confirm the transport, actor binding and storage provider in the owning tasks.

## Solution context

Observed at local main `4651e66`. Proposed pages, workflow and permissions below do not exist merely because the plan names them.

| Observed evidence | Proposed change |
|---|---|
| MarketConnect.Domain/SharingProfile.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.App/ProfileSchema.cs | Migrate locality and replace the single visible verification flag with independent outcomes. Persist cases, claims, activity and protected evidence references. |
| MarketConnect.App/Pages/Profile.cshtml, Location.cshtml.cs, Discover.cshtml.cs, _Offer.cshtml, _Prompt.cshtml, _Layout.cshtml and MarketConnect.App/Discovery.cs | Add Member journeys, owner history, dated trust summaries and an unseen count. Preserve anonymous response restrictions. |
| MarketConnect.Admin/Data/ApplicationUser.cs, Registration/MemberClient.cs, Registration/MemberAccess.cs and MarketConnect.App/MemberAuthentication.cs | Identity owns registered name and password proof. Coordinate sessions and cross-host authority without sharing credentials. |
| MarketConnect.Admin/Pages/Admin/Roles/Index.cshtml, Data/Adapters/EfRoleAdministrationStore.cs and MarketConnect.Admin.Tests/Infrastructure/AdminAuthorizationIntegrationTests.cs | Keep SysAdminOnly on /Admin. Propose a separate reviewer area in the staff host and explicit permission management by authorised administrators. |
| MarketConnect.Admin.Services/AuditLogs/AuditWriter.cs | Existing telemetry can survive failed audit persistence. Require a separate durable acknowledgement before evidence release or decision completion. |
| MarketConnect.AppHost/AppHost.cs | Preserve the separate identity and Sharing stores. Confirm private communication and storage wiring before connecting staff review. |
| MarketConnect.App.Tests/DiscoveryTests.cs, DiscoveryPageTests.cs, discover.e2e.cjs, SessionFreshnessTests.cs and MarketConnect.Admin.Tests/Infrastructure | Extend SQL, host, access, fake-clock and browser coverage. Reuse existing regressions and keep synthetic evidence out of reports. |

**Deployment and recovery** · Include additive migrations with the first consumer. Verify fresh and upgraded SQL databases. Respect MarketConnect.App/ProfileSchema.cs and scripts/Create-MigrationBundles.ps1 outside Development. Check migration readiness before exposing new readers. Keep session freshness and service health checks. Use disposable fixtures during development.

**Proposed consistency rules** · Enforce one active submission per owner and type and one final decision per submission in durable storage. Bind a renewable reviewer reservation to a case version. Use a recoverable operation for irreversible changes. Competing actions must recheck the current state before they win. If audit persistence fails before reservation, release no content and perform no irreversible action. Once reserved, block further evidence reads, resume cleanup on retry and publish one result only after the required work succeeds. Keep the event intent durable with the result so delivery can retry independently.

## Test plan

Existing regression evidence to inspect first includes AdminAuthorizationIntegrationTests, FallbackAuthorizationTests and AntiforgeryTests in MarketConnect.Admin.Tests/Infrastructure and DiscoveryTests, DiscoveryPageTests, SessionFreshnessTests and discover.e2e.cjs in MarketConnect.App.Tests. Keep /Admin protection, cookie freshness, raw Visitor response restrictions, expiry and pickup distances intact. Reuse assertions where they still apply. The verified M3 baseline does not prove any new M4 behaviour.

App and Admin below denote MarketConnect.App.Tests and MarketConnect.Admin.Tests. Both means coordinated host or browser coverage using those projects. Use unit tests for deterministic rules, real SQL for uniqueness and recovery, HTTP for policy and response contents, and separate browsers for competing users. Control time for claims, ageing and document dates. Inject failure at each irreversible boundary. Manual evidence covers clarity and focus. Every row below is new planned evidence subject to Scenario Review.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-1 | UpgradeDiscoveryProfiles | AC-4 | App SQL | Success and legacy exception | Migrate populated and null M3 profiles. Retain search, pickups and dismissal. Require reconciliation for true flags without dates or types. |
| T-1 | SeparateDistances | AC-4, AC-5 | App browser | Success and omission | Use a 20 km residence and 5 km pickup. Switch origin, remove residence and revisit after dismissal. Verify scope, labels and no unintended move. |
| T-1 | AudienceProjection | AC-10 | App HTTP | Privacy | Seed two types and two dates. Compare raw Visitor and Member responses in both profile modes. No private application state. |
| T-2 | ReviewerGrantMatrix | AC-7 | Admin HTTP | Allow and deny | Exercise assignment, self-grant, ordinary admin, reviewer-only session, direct routes and revocation. Keep /Admin restricted. |
| T-2 | IndependentReviewer | AC-7 | Admin integration | Deny | Use a linked staff and Member identity, missing mapping and another Member. Exclude own cases and deny uncertain authority. |
| T-3 | IndependentReceipts | AC-1, AC-3 | App SQL | Success and race | Accept both types. Race two same-type receipts. Persist one pending case per type and one event per accepted receipt. |
| T-3 | EvidenceLimits | AC-2 | App unit | Validation | Check supported formats and actual content, current and expired identity examples, three-month boundary, exactly three files, fourth file and 10 MB limit. |
| T-3 | InterruptedUpload | AC-2, AC-3, AC-20 | App HTTP + storage | Failure | Fail file two and retry after session expiry. Verify no partial queue entry, timer, public URL or residual temporary copy. |
| T-3 | OwnerWithdrawal | AC-15, AC-20 | App SQL + storage | Recovery | Use owner and foreign sessions. Withdraw one type with a simulated claim, interrupt deletion and retry. Block access immediately and retain the other type. |
| T-3 | RecipientBoundary | AC-1, AC-15 | App HTTP | Privacy | Submit and withdraw as Aoife. Another Member cannot read or acknowledge her private records. Both lifecycle entries start seen. |
| T-4 | OldestEligibleFirst | AC-8, AC-14 | Admin integration | Order and boundary | Equal timestamps, mixed case types and multi-page queue. Confirm stable order, empty state and ageing only after 48 elapsed hours. |
| T-4 | ClaimRace | AC-7, AC-8 | Admin + App SQL | Concurrency | Two reviewers open together. One wins. Renew at minute ten, expire at minute 25, release on exit and deny stale actions after revocation. |
| T-4 | AuditBeforeView | AC-7, AC-12 | Admin HTTP + storage | Privacy and failure | Read twice, persist two access records. Inject audit failure and verify zero bytes returned. Check direct access, caching and no public links. |
| T-4 | WithdrawOpenReview | AC-8, AC-12, AC-15 | Both browser | Interruption | Withdraw in a Member session while staff view a case. Clear reachable viewer, deny all further reads and decisions, return to queue. |
| T-5 | DecisionRace | AC-9, AC-12, AC-13 | Both SQL | Concurrency | Race conflicting approvals, rejection, withdrawal and claim expiry. Assert one valid winner, one durable decision audit and one outcome event if decided. |
| T-5 | RejectAndReapply | AC-11 | Both browser | Validation and recovery | Exercise all reasons, require Other explanation, preserve prior approval and show owner-only correction. Require new files and restart the clock. |
| T-5 | DatedTrust | AC-9, AC-10 | App HTTP + browser | Success and privacy | Grant separate dates. Verify both on Member profile, card and detail. Check pending and rejected privacy, signed-out response and private history. |
| T-5 | RecoverDecision | AC-12, AC-13, AC-20 | Both SQL + storage | Failure | Interrupt audit, deletion of a derived copy, finalisation and event delivery independently. Restart, withhold premature success and prove no copies or duplicate effects remain. |
| T-6 | MoveWithinTown | AC-4, AC-5, AC-6 | App browser | Success and cancellation | Cancel once, confirm the same town, then change towns. Verify locked direct edits, unchanged search and offer and no clock before fresh files. |
| T-6 | MoveDuringReview | AC-6, AC-15 | Both integration | Race | Move while both types are pending. Invalidate address access only, deny old decisions and verify cleanup, identity continuity and a single re-verification event. |
| T-6 | ReplacePreviousAddress | AC-6, AC-10 | App HTTP | Projection | Exercise prior approval and no prior approval. Reject then approve fresh evidence. Check retained date, new date and Visitor privacy. |
| T-7 | NameProof | AC-18, AC-19 | Both browser | Success and rejection | Correct a name with both cases pending. Try wrong password, cancellation and expired session. Confirm registration changes once and display name stays fixed. |
| T-7 | ProtectApprovedName | AC-19 | Admin + App HTTP | Access | Test identity, address and previous-address approvals. Reject direct and stale correction attempts, display support route and keep cases intact. |
| T-7 | ResumeCorrection | AC-18, AC-20 | Both integration | Failure and race | Race approval against correction. Interrupt before and after the identity write. Resume with one name, no stale approval and no duplicate withdrawals. |
| T-8 | WeekendAgeing | AC-14, AC-20 | App SQL + fake time | Boundary and replay | Start Friday 09:00 UTC. At 48 hours emit nothing. Advance one second and race two workers without queue traffic. Verify one alert, suppress terminal cases. |
| T-8 | PrivateTimeline | AC-16, AC-17 | App HTTP | Order and privacy | Mix seen submissions and withdrawals with unseen outcomes. Verify links, recipient-only access, textual states, valid empty view and no external delivery. |
| T-8 | DisplayedOnly | AC-17, AC-20 | App browser + SQL | Concurrency and failure | Display 20 of 23 unseen entries. Insert a new entry before acknowledgement. Expect four unseen. Retry failed load, duplicate acknowledgement and failed event delivery. |
| T-8 | M4Walkthrough | AC-14, AC-16, AC-17 | Both browser + manual | Journey | Recheck AC-9–11 as prior-task regressions. Use two Members, two reviewers and Visitor. Capture redacted status text, keyboard focus, narrow-screen recovery, alert counts and dates through rejection, resubmission, approval and move. |

## Tasks and order

| Task | Outcome | Depends on | Implementation | Size | Confidence |
|---|---|---|---|---|---|
| T-1 | Separate residential locality from discovery | M1, M3 | Agent-Assisted | M | High |
| T-2 | Grant and revoke review authority | M1 | Human Tight-Loop | M | Medium |
| T-3 | Submit and withdraw private evidence | T-1 | Human Tight-Loop | L | Medium |
| T-4 | Review an exclusive case in a protected viewer | T-2, T-3 | Human Tight-Loop | L | Medium |
| T-5 | Decide once, erase evidence and show history | T-4 | Human Tight-Loop | L | Medium |
| T-6 | Declare a move and verify the new address | T-5 | Human Tight-Loop | M | High |
| T-7 | Correct an unverified registered name | T-5 | Human Tight-Loop | M | Medium |
| T-8 | Show private activity, counts and overdue alerts | T-5, T-6, T-7 | Agent-Assisted | M | Medium |

T-1 and T-2 can proceed independently. T-3 needs T-1. Join the two paths at T-4. After T-5, T-6 and T-7 can develop their screens separately once the shared withdrawal contract is stable. Coordinate migrations, event producers and browser runner edits through a single owner. T-8 proves the integrated journey. Each task must leave the solution buildable and a demonstrable outcome. Scenario Review is part of each task.

### T-1 — Separate residential locality from discovery

**US-0059 · AC-4, AC-5, AC-10 · Agent-Assisted · Scenario Review · Size M · High confidence**

**Depends on** M1 profile and merged M3 discovery at 68745df.

**Outcome** Aoife keeps her searches and pickup areas. Dara can tell travel distance from Member distance.

**Ownership** · Additive migration and existing owner and audience checks. Legacy verification provenance needs review. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate M/M/L/M/M/M. No confidence adjustment. Use the implementation model for scenario design and the test model for agreed cases.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.Domain/SharingProfile.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.App/ProfileSchema.cs, Discovery.cs, Pages/Location.cshtml.cs, Pages/Profile.cshtml, Pages/Discover.cshtml.cs, Pages/_Offer.cshtml and Pages/_Prompt.cshtml in MarketConnect.App. Regress MarketConnect.App.Tests/DiscoveryTests.cs, DiscoveryPageTests.cs and discover.e2e.cjs.

**Proposed work** · In Domain and Data add optional ResidentialLocalityId and separate approval projections with grant dates. Retain the old locality as the search default. In App separate the two controls and adapt summaries. Include App.Tests. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Show before/after profile rows and the exact Visitor and Member fields. Agree how true legacy flags will be reconciled, plus handling of an already dismissed prompt. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-1

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-4 · Separate location purposes**

```gherkin
Given an M3 profile has Maynooth saved and an existing offer has Celbridge pickup
When M4 becomes available
Then Maynooth remains the default search locality and the suggested pickup for new offers
And the existing offer stays in Celbridge and residential locality starts unset
When Aoife temporarily searches Dublin or changes her default to Naas
Then neither action changes residence, existing pickup areas or verification
And she can participate while residential locality is unset
```

**AC-5 · Protect residential changes**

```gherkin
Given Dara has a saved search locality and no residential locality
When he opens a Member summary
Then he sees no Member distance and may explicitly set his residential locality
And the M3 permanent dismissal preference remains effective
When both Members supply residential localities 20 km apart and the pickup is 5 km from the search origin
Then the Member distance is about 20 km and the pickup distance is about 5 km
And after the first address submission every residential change requires I've moved, even after rejection or withdrawal
```

**AC-10 · Limit trust disclosures**

```gherkin
Given Aoife has identity approval and a pending or rejected address application
When Dara views her profile, listing card or detail in either privacy mode
Then he sees the approved identity and grant date with no indication of the pending or rejected application
And no evidence, registered name, reason, reviewer identity or precise address is disclosed
When Maeve opens the same listing signed out
Then neither rendered content nor response data contains verification information
And only Aoife sees her complete submission statuses and decision history among Members
```

#### Implementation and verification

1. Upgrade a copy of the M3 schema with null and populated localities. Keep the existing search value, dismissal, pickup and profile visibility. Leave residence unset. Use additive schema changes and prove old data survives.
2. Demonstrate independent search, pickup and residential origins in both privacy modes. Keep the existing pickup suggestion tied to search default. Prompt only when appropriate. Keep the permanent dismissal effective.
3. Use controlled fixtures to render both approvals and dates independently. Display previous-address status separately. T-3 must lock residence on first address submission and T-6 owns subsequent changes. Revalidate summaries with real outcomes in T-5.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-1 | UpgradeDiscoveryProfiles | AC-4 | App SQL | Success and legacy exception | Migrate populated and null M3 profiles. Retain search, pickups and dismissal. Require reconciliation for true flags without dates or types. |
| T-1 | SeparateDistances | AC-4, AC-5 | App browser | Success and omission | Use a 20 km residence and 5 km pickup. Switch origin, remove residence and revisit after dismissal. Verify scope, labels and no unintended move. |
| T-1 | AudienceProjection | AC-10 | App HTTP | Privacy | Seed two types and two dates. Compare raw Visitor and Member responses in both profile modes. No private application state. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-1, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · Do not invent historical approvals or infer residence. Stop conversion of ambiguous rows pending evidence. Escalate any new access predicate or irreversible migration for human review. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-2 — Grant and revoke review authority

**US-0059 · AC-7 · Human Tight-Loop · Scenario Review · Size M · Medium confidence**

**Depends on** M1 authentication and existing staff identity management.

**Outcome** Conor can grant review access explicitly. Niamh can work without permission to manage accounts.

**Ownership** · A mistaken grant could expose private files or confer staff powers. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate H/H/M/H/M/H. No confidence adjustment. Pair on the steps below. Keep the decision and its checks together under human review. No separate delegated work package.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.Admin/Pages/Admin/Roles/Index.cshtml, MarketConnect.Admin/Data/Adapters/EfRoleAdministrationStore.cs, MarketConnect.Admin.Services/Roles/RoleService.cs, MarketConnect.Admin/Registration/MemberClient.cs, MarketConnect.Admin.Tests/Infrastructure/AdminAuthorizationIntegrationTests.cs and FallbackAuthorizationTests.cs.

**Proposed work** · Admin and Admin.Services own explicit VerificationReviewer permission management and a proposed Pages/Verification staff entry outside /Admin. Use Admin.Tests. Preserve the existing /Admin policy. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Pair on who may assign or revoke the permission and how staff identities map to the Member subject. Show the grant matrix, the dual-account example and the behaviour of an existing session after revocation. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-2

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-7 · Restrict staff access**

```gherkin
Given Conor can administer staff permissions and Niamh has no reviewer permission
When Niamh or an ordinary system administrator requests the queue, a claim, evidence or a decision directly
Then access is denied even with a valid account
When Conor explicitly grants Verification Reviewer to Niamh
Then she can review eligible cases without acquiring general account management rights
And she cannot inspect, claim or decide her own case or grant herself access
And revocation or a failed session check blocks subsequent reads, renewals and decisions
```

#### Implementation and verification

1. Keep the assignment action under authorised administration and require current authority on submission. Prevent self-grant. Check indirect role and user-edit paths cannot bypass the grant restriction. Record grant and revocation without evidence content.
2. Demonstrate a permission-gated empty queue. Check reviewer rights on every request. Neither general staff status nor a hidden navigation link is sufficient. Show that existing identity administration remains restricted.
3. Prove self-exclusion against a synthetic case, including a dual-role account. Provide the same authority check for T-4 and T-5. If independence cannot be established, deny access.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-2 | ReviewerGrantMatrix | AC-7 | Admin HTTP | Allow and deny | Exercise assignment, self-grant, ordinary admin, reviewer-only session, direct routes and revocation. Keep /Admin restricted. |
| T-2 | IndependentReviewer | AC-7 | Admin integration | Deny | Use a linked staff and Member identity, missing mapping and another Member. Exclude own cases and deny uncertain authority. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj --no-build`. Check existing staff route and role regressions. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-2, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · Stop before exposing case data if staff linkage or immediate revocation is unproved. Do not relax SysAdminOnly, infer identity from display names or expose a general evidence API. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-3 — Submit and withdraw private evidence

**US-0059 · AC-1, AC-2, AC-3, AC-15, AC-20 · Human Tight-Loop · Scenario Review · Size L · Medium confidence**

**Depends on** T-1 provides locality and separate verification types.

**Outcome** Aoife knows which documents to send, what to redact and whether each application was received.

**Ownership** · Private upload, owner binding and permanent deletion require explicit safeguards. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate H/H/H/H/M/H. No confidence adjustment. Pair on the steps below. Keep the decision and its checks together under human review. No separate delegated work package.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/MemberAuthentication.cs, MarketConnect.App/SharingProfiles.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.AppHost/AppHost.cs and MarketConnect.App.Tests/SessionFreshnessTests.cs.

**Proposed work** · In Domain and Data add VerificationSubmission, evidence references, one active case per owner and type, durable transition records and recipient-scoped activity events. In App add Pages/Verification, private file handling and recovery. Include App.Tests and AppHost only for approved private storage wiring. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Review the storage isolation and deletion proof with synthetic documents, including temporary copies, backup treatment and interrupted operations. Agree exact byte limit, calendar boundaries, safe rendering and allowed redactions. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-3

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-1 · Apply independently**

```gherkin
Given Aoife has confirmed her email and sees her registered full name in the verification centre
When she submits a valid passport JPEG and separately submits a utility bill PDF for Maynooth
Then each submission has its own receipt, pending status, review clock and withdrawal action
And approval or rejection of one leaves the other unchanged
And email confirmation alone still permits browsing and publication
```

**AC-2 · Check evidence before review**

```gherkin
Given Aoife is choosing evidence on her phone
When she selects identity or address
Then she sees accepted documents, what must remain readable, what she may redact, who can view files and when they are deleted
And identity accepts a valid unexpired passport, driving licence or national identity card
And address requires a declared residential locality and a utility bill, bank statement or government correspondence issued within three months
And each application accepts one to three JPEG, PNG or PDF files up to 10 MB each
And a fourth file, an 11 MB file, an unreadable upload or unsupported content identifies the problem before submission
```

**AC-3 · Prevent duplicate or partial applications**

```gherkin
Given Aoife starts an address submission and the second file upload is interrupted
When she returns or retries
Then she can tell whether a submission succeeded and can replace failed files
And an incomplete attempt creates no reviewable case, clock or activity entry and abandoned files are removed
When two tabs submit the same type together
Then only one pending case exists and both tabs can locate it without exposing another Member’s case
```

**AC-15 · Withdraw during review**

```gherkin
Given Niamh has opened Aoife’s address evidence and her identity case is also pending
When Aoife withdraws the address case before a decision wins
Then the claim ends, all further access is denied, the active viewer closes or clears and evidence is immediately deleted
And a stale decision fails, identity review continues and a withdrawal entry adds no unseen count
And no further ageing alert is generated for the withdrawn case
```

**AC-20 · Recover interrupted work**

```gherkin
Given a decision, withdrawal, move or name change is being processed
When the audit store, evidence deletion or a participating service fails
Then no final success is shown without the required durable audit and confirmed deletion
And once withdrawal or finalisation starts the old files cannot be reopened
And recovery resumes the same operation without duplicate decisions, activity or inconsistent personal details
When activity delivery is interrupted after a durable outcome
Then retry restores the missing entry once without changing the decision or restoring evidence
```

#### Implementation and verification

1. From the owner profile show registered name, independent states and accepted documents. Require residence only for address. Validate actual format, readability and file limits. Leave judgement of document validity to the reviewer. Reject malformed or unsafe content without exposing the original.
2. Accept a complete set once. Start the UTC clock and record a seen submission event together with pending state. Protect uniqueness under simultaneous requests. Bind the declared town and name version. Lock direct residence changes after first address submission even after rejection or withdrawal.
3. Provide owner-only withdrawal. Atomically invalidate access and any outstanding claim, initiate immediate permanent deletion and record one seen withdrawal. Resume interrupted operations safely. Test against a simulated active claim now and an open viewer in T-4. Keep the other type independent.
4. Deliver the recipient-bound event store and owner-scoped read and acknowledgement rules needed by T-5 and T-8. Exercise cleanup through profile closure fixtures before enabling real data.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-3 | IndependentReceipts | AC-1, AC-3 | App SQL | Success and race | Accept both types. Race two same-type receipts. Persist one pending case per type and one event per accepted receipt. |
| T-3 | EvidenceLimits | AC-2 | App unit | Validation | Check supported formats and actual content, current and expired identity examples, three-month boundary, exactly three files, fourth file and 10 MB limit. |
| T-3 | InterruptedUpload | AC-2, AC-3, AC-20 | App HTTP + storage | Failure | Fail file two and retry after session expiry. Verify no partial queue entry, timer, public URL or residual temporary copy. |
| T-3 | OwnerWithdrawal | AC-15, AC-20 | App SQL + storage | Recovery | Use owner and foreign sessions. Withdraw one type with a simulated claim, interrupt deletion and retry. Block access immediately and retain the other type. |
| T-3 | RecipientBoundary | AC-1, AC-15 | App HTTP | Privacy | Submit and withdraw as Aoife. Another Member cannot read or acknowledge her private records. Both lifecycle entries start seen. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-3, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · No public listing photo pipeline, public URL, permanent address field or file payloads in logs. Stop real uploads until all copies, temporary storage and failed-deletion recovery are accounted for. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-4 — Review an exclusive case in a protected viewer

**US-0059 · AC-7, AC-8, AC-12, AC-14, AC-15 · Human Tight-Loop · Scenario Review · Size L · Medium confidence**

**Depends on** T-2 authority and T-3 protected cases and withdrawal.

**Outcome** Niamh sees the oldest eligible case, knows who can work on it and loses access as soon as authority ends.

**Ownership** · Access logging, claims and withdrawal span hosts and must agree when requests race. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate H/H/M/H/M/H. No confidence adjustment. Pair on the steps below. Keep the decision and its checks together under human review. No separate delegated work package.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.Admin.Tests/Infrastructure/AdminAuthorizationIntegrationTests.cs, MarketConnect.Admin.Services/AuditLogs/AuditWriter.cs, MarketConnect.Admin/Registration/MemberClient.cs, MarketConnect.AppHost/AppHost.cs and MarketConnect.Data/MarketConnectDbContext.cs.

**Proposed work** · Add queue and viewer under the T-2 staff entry, review coordination in Admin.Services, claim state and durable evidence-access audit in Sharing. Use App, Domain, Data, Admin, Admin.Tests and App.Tests. Wire only the agreed authenticated private service path in AppHost. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Pair on the staff-to-Sharing trust boundary, authoritative clock, renewal activity, loss of a connection and durable audit acknowledgement. Show a two-reviewer race and a withdrawal during viewing. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-4

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-7 · Restrict staff access**

```gherkin
Given Conor can administer staff permissions and Niamh has no reviewer permission
When Niamh or an ordinary system administrator requests the queue, a claim, evidence or a decision directly
Then access is denied even with a valid account
When Conor explicitly grants Verification Reviewer to Niamh
Then she can review eligible cases without acquiring general account management rights
And she cannot inspect, claim or decide her own case or grant herself access
And revocation or a failed session check blocks subsequent reads, renewals and decisions
```

**AC-8 · Order and reserve cases**

```gherkin
Given an identity application arrived at 09:00 and an address re-verification at 09:10
When Niamh opens the queue
Then the older case appears first with reference, type, first or repeat review, received time, waiting time and claim status
And no document, name or address appears in the queue
When Niamh opens the older case at 10:00
Then a second reviewer cannot claim or inspect it before release
And activity at 10:10 extends exclusivity until 10:25
And explicit exit releases immediately while inactivity or a closed connection allows expiry
And the original 09:00 service clock continues throughout
```

**AC-12 · Audit every evidence access**

```gherkin
Given Niamh holds the active claim and has passed the current permission check
When she opens a document twice
Then each access has a durable record with reviewer, case, document reference and time before content is returned
And only the registered name and relevant evidence are shown, with declared locality for address reviews
And the protected viewer offers no download action or reusable public URL
When audit recording fails
Then no evidence opens and Niamh sees a safe retry action
```

**AC-14 · Flag ageing once**

```gherkin
Given a complete submission arrived Friday at 09:00 UTC and is still pending
When the time reaches Sunday 09:00 UTC
Then the case has reached 48 hours and has no overdue alert yet
When the elapsed time exceeds 48 hours
Then the queue shows an ageing label independent of colour and the Member receives one unseen in-app alert
And repeat checks, claims and page refreshes create no duplicate even if no reviewer opened the queue
```

**AC-15 · Withdraw during review**

```gherkin
Given Niamh has opened Aoife’s address evidence and her identity case is also pending
When Aoife withdraws the address case before a decision wins
Then the claim ends, all further access is denied, the active viewer closes or clears and evidence is immediately deleted
And a stale decision fails, identity review continues and a withdrawal entry adds no unseen count
And no further ageing alert is generated for the withdrawn case
```

#### Implementation and verification

1. Page the queue by received time then stable case reference. Include type, category, waiting time, claim and textual ageing status. Exclude own and incomplete cases. Use the same strictly-over-48-hours rule as T-8.
2. Acquire a 15-minute claim atomically. Renew only on meaningful active work. Release on explicit exit and expire abandoned claims. Enforce reviewer, case and current claim version before every access, renewal and later decision.
3. Commit a durable access record before delivering each protected view. Limit content to registered name, relevant document and residential locality for address cases. Prevent public access, caching and download controls. Clear an open view on withdrawal or revocation and refuse further reads. Show safe recovery after a failed audit.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-4 | OldestEligibleFirst | AC-8, AC-14 | Admin integration | Order and boundary | Equal timestamps, mixed case types and multi-page queue. Confirm stable order, empty state and ageing only after 48 elapsed hours. |
| T-4 | ClaimRace | AC-7, AC-8 | Admin + App SQL | Concurrency | Two reviewers open together. One wins. Renew at minute ten, expire at minute 25, release on exit and deny stale actions after revocation. |
| T-4 | AuditBeforeView | AC-7, AC-12 | Admin HTTP + storage | Privacy and failure | Read twice, persist two access records. Inject audit failure and verify zero bytes returned. Check direct access, caching and no public links. |
| T-4 | WithdrawOpenReview | AC-8, AC-12, AC-15 | Both browser | Interruption | Withdraw in a Member session while staff view a case. Clear reachable viewer, deny all further reads and decisions, return to queue. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build` and `dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-4, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · Do not rely solely on AuditWriter, a browser timer or the UI for authority. Stop if files can be delivered before durable logging or the service cannot enforce loss of claim. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-5 — Decide once, erase evidence and show history

**US-0059 · AC-9, AC-10, AC-11, AC-12, AC-13, AC-20 · Human Tight-Loop · Scenario Review · Size L · Medium confidence**

**Depends on** T-4 supplies the audited viewer, claim and access checks.

**Outcome** Niamh can justify one decision. Aoife receives a dated approval or a useful private correction with her other approval intact.

**Ownership** · Irreversible deletion and multiple observers make partial or contradictory results high risk. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate H/H/H/H/M/H. No confidence adjustment. Pair on the steps below. Keep the decision and its checks together under human review. No separate delegated work package.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.Admin.Services/AuditLogs/AuditWriter.cs, MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/Pages/_Offer.cshtml, MarketConnect.Data/MarketConnectDbContext.cs and MarketConnect.App.Tests/DiscoveryPageTests.cs.

**Proposed work** · Extend T-3 and T-4 in Admin, Admin.Services, App, Domain and Data with a decision transition, private history and outcome event. Exercise both test projects. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Agree rejection choices and visible note validation. Pair on durable operation ordering and show fault traces for concurrent decisions, withdrawal, deletion failure and restart before enabling completion. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-5

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-9 · Grant a dated approval**

```gherkin
Given Niamh holds a valid claim for Aoife’s identity case and confirms the document is valid and unexpired
When she approves it on 15 December 2026
Then the durable decision records Niamh’s staff identity, type, case reference, outcome and timestamp
And after confirmed file deletion Aoife sees Identity verified dated 15 December 2026 and one unseen approval alert
And an independent address approval on 17 December displays its own date without replacing the first
```

**AC-10 · Limit trust disclosures**

```gherkin
Given Aoife has identity approval and a pending or rejected address application
When Dara views her profile, listing card or detail in either privacy mode
Then he sees the approved identity and grant date with no indication of the pending or rejected application
And no evidence, registered name, reason, reviewer identity or precise address is disclosed
When Maeve opens the same listing signed out
Then neither rendered content nor response data contains verification information
And only Aoife sees her complete submission statuses and decision history among Members
```

**AC-11 · Reject with a useful reason**

```gherkin
Given Niamh is reviewing address evidence issued on 14 September for a 15 December submission
When she attempts rejection without a reason or selects Other without an explanation
Then no decision is saved and she can correct the omission
When she selects Proof of address too old and adds a short explanation
Then Aoife receives the reason and explanation privately with a fresh submission action
And any previous-address or independent identity approval remains visible
And resubmission requires fresh files, keeps the earlier decision metadata and starts a new 48-hour window
```

**AC-12 · Audit every evidence access**

```gherkin
Given Niamh holds the active claim and has passed the current permission check
When she opens a document twice
Then each access has a durable record with reviewer, case, document reference and time before content is returned
And only the registered name and relevant evidence are shown, with declared locality for address reviews
And the protected viewer offers no download action or reusable public URL
When audit recording fails
Then no evidence opens and Niamh sees a safe retry action
```

**AC-13 · Finish exactly one decision**

```gherkin
Given Niamh’s claim expires and a second reviewer acquires it
When both attempt conflicting decisions or the winning request is replayed
Then at most one current authorised decision succeeds
And the stale reviewer sees the current outcome or a refresh action without access to files
And approval and rejection each permanently remove originals, derived views and temporary copies
And only the decision, permitted metadata, history and audit remain, with one outcome alert
```

**AC-20 · Recover interrupted work**

```gherkin
Given a decision, withdrawal, move or name change is being processed
When the audit store, evidence deletion or a participating service fails
Then no final success is shown without the required durable audit and confirmed deletion
And once withdrawal or finalisation starts the old files cannot be reopened
And recovery resumes the same operation without duplicate decisions, activity or inconsistent personal details
When activity delivery is interrupted after a durable outcome
Then retry restores the missing entry once without changing the decision or restoring evidence
```

#### Implementation and verification

1. Recheck current reviewer grant, claim, case version, identity and address facts. Require a supported reason, and a nonblank Member-visible explanation for Other. Do not persist sensitive document details in notes.
2. Reserve one outcome with a durable audit and close access before deletion. Delete all copies and confirm completion. Make retries safe after a crash at each boundary. No approval, final rejection or success indication while mandatory work is incomplete.
3. Publish only the affected type and date. Show private history and a single outcome event. Give rejected Members a fresh submission path and clock. Verify owner, signed-in, previous-address and Visitor views using actual committed results. T-8 renders activity and count.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-5 | DecisionRace | AC-9, AC-12, AC-13 | Both SQL | Concurrency | Race conflicting approvals, rejection, withdrawal and claim expiry. Assert one valid winner, one durable decision audit and one outcome event if decided. |
| T-5 | RejectAndReapply | AC-11 | Both browser | Validation and recovery | Exercise all reasons, require Other explanation, preserve prior approval and show owner-only correction. Require new files and restart the clock. |
| T-5 | DatedTrust | AC-9, AC-10 | App HTTP + browser | Success and privacy | Grant separate dates. Verify both on Member profile, card and detail. Check pending and rejected privacy, signed-out response and private history. |
| T-5 | RecoverDecision | AC-12, AC-13, AC-20 | Both SQL + storage | Failure | Interrupt audit, deletion of a derived copy, finalisation and event delivery independently. Restart, withhold premature success and prove no copies or duplicate effects remain. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build` and `dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-5, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · Stop on unprovable deletion, duplicate outcomes, private response leakage or a path that permits an unaudited decision. Preserve recovery records, never re-open evidence after deletion starts. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-6 — Declare a move and verify the new address

**US-0059 · AC-4, AC-5, AC-6, AC-10, AC-15 · Human Tight-Loop · Scenario Review · Size M · High confidence**

**Depends on** T-5 supplies current decisions, history and retriable cleanup.

**Outcome** Aoife can report a move within one town or between towns without losing identity verification or changing collection arrangements.

**Ownership** · A move invalidates an address review and permanently removes its evidence. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate H/M/H/M/M/H. No confidence adjustment. Pair on the steps below. Keep the decision and its checks together under human review. No separate delegated work package.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.App/Pages/Location.cshtml.cs, MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/Discovery.cs, MarketConnect.App.Tests/DiscoveryTests.cs and discover.e2e.cjs.

**Proposed work** · In App add Pages/Verification/Move. In Domain and Data coordinate residence, address case, previous approval and events. Exercise App.Tests and Admin.Tests for a live reviewer. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Show the confirmation wording, cancellation, a same-town move and a concurrent decision. Agree what the owner and neighbour each see when the new application is rejected. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-6

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-4 · Separate location purposes**

```gherkin
Given an M3 profile has Maynooth saved and an existing offer has Celbridge pickup
When M4 becomes available
Then Maynooth remains the default search locality and the suggested pickup for new offers
And the existing offer stays in Celbridge and residential locality starts unset
When Aoife temporarily searches Dublin or changes her default to Naas
Then neither action changes residence, existing pickup areas or verification
And she can participate while residential locality is unset
```

**AC-5 · Protect residential changes**

```gherkin
Given Dara has a saved search locality and no residential locality
When he opens a Member summary
Then he sees no Member distance and may explicitly set his residential locality
And the M3 permanent dismissal preference remains effective
When both Members supply residential localities 20 km apart and the pickup is 5 km from the search origin
Then the Member distance is about 20 km and the pickup distance is about 5 km
And after the first address submission every residential change requires I've moved, even after rejection or withdrawal
```

**AC-6 · Move within or between towns**

```gherkin
Given Aoife has an approved address and an independent identity approval or pending identity review
When she confirms I've moved from Maynooth to Celbridge or to another home in Maynooth
Then any pending address review is withdrawn, its claim is invalidated and its files are deleted
And identity status and identity evidence stay unchanged
And her address shows Verified (previous address) with the old date until the new address is approved
And a new address case awaits evidence outside the staff queue and has no running timer
When she supplies new evidence and it is approved
Then Address verified shows the new grant date
And without prior address approval a move never grants previous-address status
And cancelling the move keeps the old locality and submission
```

**AC-10 · Limit trust disclosures**

```gherkin
Given Aoife has identity approval and a pending or rejected address application
When Dara views her profile, listing card or detail in either privacy mode
Then he sees the approved identity and grant date with no indication of the pending or rejected application
And no evidence, registered name, reason, reviewer identity or precise address is disclosed
When Maeve opens the same listing signed out
Then neither rendered content nor response data contains verification information
And only Aoife sees her complete submission statuses and decision history among Members
```

**AC-15 · Withdraw during review**

```gherkin
Given Niamh has opened Aoife’s address evidence and her identity case is also pending
When Aoife withdraws the address case before a decision wins
Then the claim ends, all further access is denied, the active viewer closes or clears and evidence is immediately deleted
And a stale decision fails, identity review continues and a withdrawal entry adds no unseen count
And no further ageing alert is generated for the withdrawn case
```

#### Implementation and verification

1. Require confirmation and an explicit locality. Route every post-submission residential change through this action. Treat an explicitly declared same-town move as a move. Keep search and pickup unchanged.
2. Withdraw only the old pending address case using T-3 safeguards. Preserve identity cases. If previously approved, retain the earlier date with the previous-address label. Show the owner that evidence is required and emit the appropriate event once.
3. Prepare an untimed case outside the queue. Submit now or later. Prove a new approval replaces the historical qualification while a rejection or withdrawal keeps it. Recheck a stale reviewer and a double submit.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-6 | MoveWithinTown | AC-4, AC-5, AC-6 | App browser | Success and cancellation | Cancel once, confirm the same town, then change towns. Verify locked direct edits, unchanged search and offer and no clock before fresh files. |
| T-6 | MoveDuringReview | AC-6, AC-15 | Both integration | Race | Move while both types are pending. Invalidate address access only, deny old decisions and verify cleanup, identity continuity and a single re-verification event. |
| T-6 | ReplacePreviousAddress | AC-6, AC-10 | App HTTP | Projection | Exercise prior approval and no prior approval. Reject then approve fresh evidence. Check retained date, new date and Visitor privacy. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build` and `dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-6, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · Stop if a direct locality edit bypasses the move, unrelated evidence is affected or a routine search change triggers re-verification. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-7 — Correct an unverified registered name

**US-0059 · AC-18, AC-19, AC-20 · Human Tight-Loop · Scenario Review · Size M · Medium confidence**

**Depends on** T-5 supplies definitive approval checks and withdrawal coordination.

**Outcome** Aoife can fix a registration mistake once, keep her display name and understand why an existing approval requires support.

**Ownership** · A password-protected account mutation must remain consistent with two independent reviews. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate H/H/H/H/M/H. No confidence adjustment. Pair on the steps below. Keep the decision and its checks together under human review. No separate delegated work package.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include MarketConnect.Admin/Data/ApplicationUser.cs, MarketConnect.Admin/Registration/MemberAccess.cs, MarketConnect.Admin/Registration/MemberClient.cs, MarketConnect.App/MemberAuthentication.cs, MarketConnect.App.Tests/SessionFreshnessTests.cs and the M2 proof scenarios in planning-docs/iterations/mvp/02-account/story.md.

**Proposed work** · Identity-side confirmation in Admin, Member entry and recovery in App, coordination in Sharing via Domain and Data, plus both test projects. Reuse an existing M2 proof mechanism only after verifying it exists. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Pair on proof freshness, self-only binding, throttling, support destination, stale sessions and a decision racing with correction. Review interruption traces on either side of the identity write. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-7

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-18 · Correct an unverified name**

```gherkin
Given Aoife has no approval and both types of evidence are pending
When she confirms a corrected registered name with her current password
Then both affected applications are withdrawn, claims invalidated and files deleted
And the verification centre reflects the corrected name while the public display name stays unchanged
And a retry cannot create a duplicate withdrawal or let a stale reviewer approve the old name
```

**AC-19 · Protect an approved name**

```gherkin
Given Aoife has identity approval, address approval or a previous-address approval
When she opens account details or attempts a direct name correction
Then she is directed to support and no registered name or case changes
Given an eligible Member submits an incorrect password, cancels or loses the session
When the correction cannot be authorised
Then no application is withdrawn and the Member can retry safely or sign in again
```

**AC-20 · Recover interrupted work**

```gherkin
Given a decision, withdrawal, move or name change is being processed
When the audit store, evidence deletion or a participating service fails
Then no final success is shown without the required durable audit and confirmed deletion
And once withdrawal or finalisation starts the old files cannot be reopened
And recovery resumes the same operation without duplicate decisions, activity or inconsistent personal details
When activity delivery is interrupted after a durable outcome
Then retry restores the missing entry once without changing the decision or restoring evidence
```

#### Implementation and verification

1. Show registered full name separately from display name. Require current password proof at the identity host bound to this owner and change. Do not forward the password to Sharing. Recheck both approvals including previous address before committing.
2. Deny verified accounts on direct and UI paths with a support route. For eligible corrections reserve the change, invalidate affected claims, withdraw and delete both affected submissions through the shared transition. Coordinate a single registered name update with durable recovery.
3. Refresh the name displayed in the verification centre and invalidate stale operations. Preserve the display name. Prove a restart or replay cannot strand a partial update or approve evidence under the old name.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-7 | NameProof | AC-18, AC-19 | Both browser | Success and rejection | Correct a name with both cases pending. Try wrong password, cancellation and expired session. Confirm registration changes once and display name stays fixed. |
| T-7 | ProtectApprovedName | AC-19 | Admin + App HTTP | Access | Test identity, address and previous-address approvals. Reject direct and stale correction attempts, display support route and keep cases intact. |
| T-7 | ResumeCorrection | AC-18, AC-20 | Both integration | Failure and race | Race approval against correction. Interrupt before and after the identity write. Resume with one name, no stale approval and no duplicate withdrawals. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build` and `dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-7, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · Stop if the only available password path bypasses existing protection or if a competing approval can slip through. Do not implement M2 deletion or a new support system. Pause only affected work when prerequisites or access assumptions fail and report the evidence.

### T-8 — Show private activity, counts and overdue alerts

**US-0059 · AC-14, AC-16, AC-17, AC-20 · Agent-Assisted · Scenario Review · Size M · Medium confidence**

**Depends on** T-5, T-6 and T-7 emit the outcomes. T-3 provides recipient-scoped access and T-4 defines queue age..

**Outcome** MarketConnect.App/Pages/_Layout.cshtml, MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/DraftCleanup.cs, MarketConnect.App.Tests/DiscoveryPageTests.cs, MarketConnect.App.Tests/run-profile.cjs and MarketConnect.App.Tests/MarketConnect.App.Tests.csproj.

**Ownership** · Reuses the approved owner boundary. Time, pagination and replay need reviewed examples. Security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively rate M/M/L/M/M/H. No confidence adjustment. Use the implementation model for scenario design and the test model for agreed cases.

| Harness | Implementation or pairing model | Effort | Test writing or review model | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

#### Scope and review

Read repository instructions and planning-docs/iterations/mvp/04-verify/story.md revision 1. Project short names below use the MarketConnect prefix. Observed starting points include Add App/Pages/Activity, Member navigation and an overdue worker in MarketConnect.App. Extend Data and Domain for event uniqueness and acknowledgement. Use App.Tests and the existing browser runner.

**Proposed work** · Review the event matrix, exact 48-hour boundary and a 23-entry page with a concurrent arrival. Agree the evidence of successful display before acknowledging entries. Verify earlier task outputs in the target checkout. Keep changes inside these responsibilities. Use synthetic documents and separate accounts. Maintain existing session, antiforgery, ownership and Visitor boundaries.

**Scenario Review before writing tests** · Produce one overdue event per still-pending submission beyond 48 elapsed hours, including weekends, even without a queue visit. Share T-4 timing rules. Handle simultaneous workers, restarts and resolved or withdrawn cases.|Render 20 newest entries per page with stable ordering, timestamp, status, next step and links to the correct decision. Distinguish unseen entries in text. Keep submitted and withdrawn entries seen at creation.|Acknowledge only recipient-owned IDs actually displayed after a successful render. Retain unseen concurrent and off-page entries. Hide zero counts and show retries separately from empty history. Run the full M4 demonstration with synthetic documents. Show the expected results and failure evidence. Resume when the reviewer agrees. Characterise relevant existing behaviour before changing it.

#### Acceptance criteria for US-0059 T-8

These scenarios describe the final outcome. The steps and checks below define this task’s contribution where other surfaces follow later.

**AC-14 · Flag ageing once**

```gherkin
Given a complete submission arrived Friday at 09:00 UTC and is still pending
When the time reaches Sunday 09:00 UTC
Then the case has reached 48 hours and has no overdue alert yet
When the elapsed time exceeds 48 hours
Then the queue shows an ageing label independent of colour and the Member receives one unseen in-app alert
And repeat checks, claims and page refreshes create no duplicate even if no reviewer opened the queue
```

**AC-16 · Deliver private activity**

```gherkin
Given Aoife submits one case, withdraws it and then submits a second
When the second case is rejected
Then Activity contains those four timestamped entries newest first with one unseen rejection
And the rejection links to the correct decision, reason and next action
And approval, re-verification required and overdue events each add one unseen entry when applicable
And no email or push notification is sent for these events
And Dara cannot open Aoife’s activity or history by changing a link
```

**AC-17 · Acknowledge only what was displayed**

```gherkin
Given Aoife has 23 unseen alerts
When the newest 20 are successfully displayed in Activity and one newer alert arrives after the page was selected
Then the remaining count is four and the newly arrived alert stays unseen
And a failed load or replay cannot clear undisplayed entries
And displayed unseen entries are visually and textually distinguishable on first viewing
And the navigation count disappears at zero
And empty Activity and an empty staff queue each explain that there is nothing to show
```

**AC-20 · Recover interrupted work**

```gherkin
Given a decision, withdrawal, move or name change is being processed
When the audit store, evidence deletion or a participating service fails
Then no final success is shown without the required durable audit and confirmed deletion
And once withdrawal or finalisation starts the old files cannot be reopened
And recovery resumes the same operation without duplicate decisions, activity or inconsistent personal details
When activity delivery is interrupted after a durable outcome
Then retry restores the missing entry once without changing the decision or restoring evidence
```

#### Implementation and verification

1. Stop for review if the owner boundary needs to change or an alert contains evidence or private notes outside the authorised view. No email, push or later event producers.

| Task | Proposed check | ACs | Surface and level | Outcome | Arrange and verify |
|---|---|---|---|---|---|
| T-8 | WeekendAgeing | AC-14, AC-20 | App SQL + fake time | Boundary and replay | Start Friday 09:00 UTC. At 48 hours emit nothing. Advance one second and race two workers without queue traffic. Verify one alert, suppress terminal cases. |
| T-8 | PrivateTimeline | AC-16, AC-17 | App HTTP | Order and privacy | Mix seen submissions and withdrawals with unseen outcomes. Verify links, recipient-only access, textual states, valid empty view and no external delivery. |
| T-8 | DisplayedOnly | AC-17, AC-20 | App browser + SQL | Concurrency and failure | Display 20 of 23 unseen entries. Insert a new entry before acknowledgement. Expect four unseen. Retry failed load, duplicate acknowledgement and failed event delivery. |
| T-8 | M4Walkthrough | AC-14, AC-16, AC-17 | Both browser + manual | Journey | Recheck AC-9–11 as prior-task regressions. Use two Members, two reviewers and Visitor. Capture redacted status text, keyboard focus, narrow-screen recovery, alert counts and dates through rejection, resubmission, approval and move. |

Use Rider for diagnostics, builds and tests when available. Run the affected projects with Docker and disposable SQL Server. CLI fallback from the repository root is `dotnet build MarketConnect.slnx` followed by `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-build`. For browser changes follow README.md setup and run `npm --prefix MarketConnect.App.Tests run test:e2e` with both hosts and the new cases registered. Inspect changed-file coverage once after test changes per AGENTS.md.

Tag new xUnit checks with Story=US-0059 and method-level AC values for the assertions made. Record equivalent IDs for browser cases. Report US-0059 T-8, changed paths, baseline failures, redacted results, test counts and gaps. Follow repository branch and commit instructions when authorised. Leave planning files, unrelated edits and external publishing alone.

**Stop conditions** · undefined Pause only affected work when prerequisites or access assumptions fail and report the evidence.

## Completion

1. Confirm all eight tasks are merged into the default branch. Record exact commits or the merged PR equivalent and inspect each changed assertion against revision 1. Preserve original AC IDs and record contributing tasks.
2. On a clean default-branch checkout, build the full solution and execute both test projects without a story filter. Use Rider first when available. CLI fallback is `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx --no-build --logger trx --collect:"XPlat Code Coverage" --results-directory artifacts/m4`. For focused xUnit checks verify adapter support for `--filter "Story=US-0059"`. Record discovered, passed, failed and skipped counts and coverage gaps. Keep reports ignored.
3. With Docker, development HTTPS, SQL Server and Mailpit available, follow the README member browser setup. Leave ports 15501 and 15510 available. From MarketConnect.App.Tests run `npm ci`, `npm run install:browser` and `npm run test:e2e`. Verify explicit registration of new journeys and run any separate staff harness. Recheck app and identity migration snapshots for affected stores.
4. Repeat the M4 demonstration with synthetic files and controlled clocks. Capture redacted status, queue order, access log counts, withdrawal, deletion proof, recovery after restart and unseen totals. Review keyboard and mobile behaviour. Never include raw documents, secrets or real personal data in evidence.
5. Update [traceability](traceability.md) with the actual SHA and observed results. Require passing evidence at the agreed levels, completed dependencies and no blocking drift before Done. M2 closure integration is a joint-release check. M6 and later alert sources keep their own milestones.

## Gaps and observations

Requirements are confirmed. Resolve these implementation decisions with evidence during the named tasks.

| Decision or risk | Working assumption and proof needed | Effect |
|---|---|---|
| Staff identity linkage | Compare the actual staff and Member identity across both hosts. Deny review if independence cannot be established. Prove with a dual-role account and a revoked session. | T-2, T-4. Blocks evidence access until proved. |
| Evidence protection | Use storage dedicated to verification. Document temporary processing, safe rendering, access control, deletion of all variants and recovery after partial failure. Verify backup handling before claiming permanent erasure. | T-3 to T-5. Blocks real evidence use. |
| Validity boundaries | Proposed test convention is three calendar months inclusive at submission, and identity validity through the review date. Agree month-end, expiry-day, time zone and precise byte-limit examples. | T-3, T-5. Settle before boundary assertions. |
| Existing verification flag | M1 and M3 lack type and grant date. Inspect deployed data before migration. Never infer both approvals, a residential locality or an approval date from the flag. | T-1. Blocks conversion of any true values lacking provenance. |
| Name and closure coordination | Verify proof freshness, old-session handling, recovery across stores and repeatable erasure with M2. Confirm support destination and audit retention rules. | T-7. Blocks affected integration or release until resolved. |
| Audit and alert integrity | Require durable access logs, repeatable cleanup and one alert per event even through a restart. Validate the recovery path without real documents. | T-3 to T-8. Blocks finalisation if unproved. |

A protected viewer reduces casual copying but cannot prevent screenshots. Confirm deletion across all storage variants and retention boundaries before enabling real submissions. No new staff authority or resource configuration is assumed to exist.

## Verification summary

Eight approved tasks, six Human Tight-Loop and two Agent-Assisted, each with Scenario Review. Twenty scenarios and 28 proposed checks. See [branch verification](traceability.md) for the implemented tasks, actual test names, results and remaining deployment checks. The handoffs above preserve the approved plan.

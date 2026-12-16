---
id: US-0059
slug: 04-verify
title: Verify a Member and notify them
status: In progress
requirements_revision: 1
actor: member
other_actors: [verification-reviewer, staff-administrator, visitor]
bounded_context: sharing
touches: [identity-access]
source_ref: [US-005, US-047, US-008]
created: 2026-12-15
updated: 2026-12-16
---

# Verify a Member and notify them: UX & User Stories

**Generated** 15 December 2026 · **Bounded context** Sharing with Identity & Access

**Primary user** Member · **Scope** Apply privately, review evidence, explain the decision and recover from rejection.

[M4 checklist](../04-verify.md) · [Original requirements](../../00-mvp.md) · [Shared checks](../README.md#shared-checks) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)

## 1. Bounded Context & Scope

### Bounded context

Sharing owns the Member’s trust status, review workflow and activity. Identity & Access supplies registered identity, password confirmation, authenticated sessions and staff permissions. Discovery consumes dated approvals. Later requests and loans consume only the sharing information appropriate to their audience.

| Term | Meaning in Sharing |
|---|---|
| Verification type | Identity or address. Each has its own application, outcome and approval date. |
| Residential locality | Town explicitly declared for address review and distances between Members. No permanent street address. |
| Default search locality | Starting point for discovery and the suggested pickup area for new offers. |
| Submission | One accepted set of evidence for one type. Its received time starts the review clock. |
| Claim | A reviewer’s exclusive, renewable 15-minute reservation of a case. Separate from an identity claim. |
| Decision | One approval or rejection, recorded with reviewer, time and any rejection reason. |
| Previous address | Earlier address approval retained as historical after a move. It cannot certify the new locality. |
| Unseen alert | An activity entry that requires attention and has yet to be displayed to its recipient. |

### Scope

- Include the owner’s profile, verification centre and history, evidence submission, **I've moved**, account name correction, Activity, staff queue and protected review. Include explicit permission assignment and revocation.
- Email confirmation remains sufficient for participation under the M1 rules. Verification is optional. No automatic expiry of approvals in M4. Document validity is assessed during review.
- Exclude automatic identity adjudication, permanent residential address storage, public verification for Visitors, email or push alerts, a new support case system and new request, loan or rating features.
- Assume up to three files of 10 MB each per submission, protected storage reserved for evidence, 48 elapsed hours including weekends and 20 entries per Activity page. The owner can revisit decisions without retaining documents.
- The [12 source criteria](../04-verify.md#acceptance-checklist) keep their original numbers. For US-005 AC4, declaring a move prepares the new case immediately. It becomes reviewable and enters the timed staff queue only after evidence arrives.

## 2. Personas

| Persona | Responsibilities and situation | Goal and concern |
|---|---|---|
| Aoife, Member | She has a confirmed email, a public display name and documents on her phone. She may be moving or correcting a registration mistake. | “Tell me what to supply, who can see it and how to fix a rejection.” |
| Dara, Member | He is considering a neighbour’s offer. Pickup may be far from their home locality. | “Show me what was checked, when, and how far I need to travel.” |
| Niamh, Verification Reviewer | She works through a shared queue and can be interrupted mid-review. | “Help me review the right case once and explain my decision without retaining documents.” |
| Conor, authorised staff administrator | He manages staff access and may also have an ordinary Member account. | “Let me grant or revoke reviewing authority without exposing applications.” |
| Maeve, Visitor | She browses signed out. | “Let me inspect the offer while keeping Member verification information private.” |

## 3. Flow Sketch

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

The interaction sequence uses observed hosts and databases. The verification service, evidence store and calls between hosts are proposals. Service ownership does not imply a new deployable application.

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

## 4. Design Decisions

| Choice | Alternative | Reason and trade-off |
|---|---|---|
| Show two dated approvals | One badge | Makes the scope of each check clear. The summary needs two labels when both are approved. |
| Separate home, search and pickup | Reuse the saved town for all three | Preserves search preferences and avoids treating a workplace as home. Existing Members must explicitly supply a home locality. |
| Claim a case before viewing | Let reviewers work on the same files | Limits disclosure and duplicate work. Interrupted claims need expiry and recovery. |
| Delete evidence on every terminal action | Keep files for later reviews | Reduces exposure. Resubmission requires fresh files, and audit history must stand alone. |
| Structured rejection reasons and a short note | Free text alone | Gives Members specific next steps. Reviewers must avoid copying sensitive details into persistent notes. |
| Acknowledge only displayed entries | Clear the entire inbox on opening | Preserves unseen older or concurrent alerts. A count may remain after the first page. |

### Status and audience

| Per-type state | Owner | Other signed-in Members |
|---|---|---|
| Never verified | Get verified | Not yet verified |
| Awaiting evidence | Evidence required | Not yet verified |
| Pending | Verification pending, submitted time and withdrawal action | Not yet verified |
| Approved | Identity verified or Address verified with grant date | Same approved type and date |
| Rejected | Reason, any explanation and resubmission action | Not yet verified |
| Prior address approved, then moved | Verified (previous address), earlier date and current action | Verified (previous address) and earlier grant date |

The previous-address row takes precedence in other Members’ views until a new approval, including after rejection or withdrawal. Both types can appear together. A Visitor receives no verification fields. Private profile mode retains the M3 audience rules. Never return private application details in hidden markup.

### Activity policy

| Event | Entry | Unseen on creation |
|---|---|---|
| Evidence submitted or submission withdrawn | Each event | No |
| Approved or rejected | Each decision | Yes |
| Address re-verification required | On a qualifying move | Yes |
| Pending longer than 48 elapsed hours | Once per submission | Yes |

## 5. User Stories

### US-0059: Verify a Member and notify them

| Field | Value |
|---|---|
| Story | As Aoife, I want my identity or address checked confidentially so neighbours know what was verified and I can correct a rejected submission. |
| Priority | Must Have for M4 |
| Status | Ready for implementation subject to the task-specific checks in section 6. |
| Dependencies | [M1](../01-join/story.md) confirmed identity and [M3](../03-discover/story.md) profiles and offers. Coordinate erasure with [M2](../02-account/story.md) when enabled. |

**Source coverage** · The grouped delivery record adds no roadmap stories.

| Original | US-0059 scenarios |
|---|---|
| US-005 AC1 | AC-1, AC-2, AC-3 |
| US-005 AC2 | AC-9, AC-10, AC-16 |
| US-005 AC3 | AC-11, AC-16 |
| US-005 AC4 | AC-4, AC-5, AC-6 |
| US-005 AC5 | AC-6, AC-9 |
| US-047 AC1 | AC-7, AC-8 |
| US-047 AC2 | AC-9, AC-12, AC-13 |
| US-047 AC3 | AC-11, AC-13 |
| US-047 AC4 | AC-14 |
| US-047 AC5 | AC-8, AC-12, AC-13, AC-15 |
| US-008 AC1 | AC-16, AC-17 |
| US-008 AC2 | AC-14, AC-16, AC-17 |

Additional safeguards cover name correction (AC-18–19), staff authority (AC-7), withdrawal (AC-15) and recovery (AC-20).

**Acceptance criteria**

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

**Rejection choices** · Document unreadable or incomplete, Document expired, Proof of address too old, Name does not match the account, Address does not match the declared locality, Unsupported document type, Other. Offer a short Member-visible note for every choice. Require it for Other. Explain that notes must exclude document numbers, street addresses and unrelated personal data.

**Edge cases addressed** · Keep queue order stable for simultaneous arrivals, paginate long queues and show pending work while a request is running. Distinguish temporary failure from empty results. Keep instructions, queue labels, focus, retry and withdrawal usable on mobile and by keyboard. A protected viewer cannot prevent screenshots. Withdrawing stops further access and clears the active view where reachable. It cannot retrieve a copy already seen.

## 6. Requires Clarification

Requirements are confirmed. Resolve these implementation decisions with evidence during the named tasks.

| Decision or risk | Working assumption and proof needed | Effect |
|---|---|---|
| Staff identity linkage | Compare the actual staff and Member identity across both hosts. Deny review if independence cannot be established. Prove with a dual-role account and a revoked session. | T-2, T-4. Blocks evidence access until proved. |
| Evidence protection | Use storage dedicated to verification. Document temporary processing, safe rendering, access control, deletion of all variants and recovery after partial failure. Verify backup handling before claiming permanent erasure. | T-3 to T-5. Blocks real evidence use. |
| Validity boundaries | Proposed test convention is three calendar months inclusive at submission, and identity validity through the review date. Agree month-end, expiry-day, time zone and precise byte-limit examples. | T-3, T-5. Settle before boundary assertions. |
| Existing verification flag | M1 and M3 lack type and grant date. Inspect deployed data before migration. Never infer both approvals, a residential locality or an approval date from the flag. | T-1. Blocks conversion of any true values lacking provenance. |
| Name and closure coordination | Verify proof freshness, old-session handling, recovery across stores and repeatable erasure with M2. Confirm support destination and audit retention rules. | T-7. Blocks affected integration or release until resolved. |
| Audit and alert integrity | Require durable access logs, repeatable cleanup and one alert per event even through a restart. Validate the recovery path without real documents. | T-3 to T-8. Blocks finalisation if unproved. |

## 7. Recommended Next Steps

1. Review the [branch evidence and release gates](traceability.md) before merging US-0059. All eight tasks are implemented on feature/us-0059-verify.
2. Run the [M4 demonstration](../04-verify.md#demonstration) with synthetic files, separate accounts, two reviewers and a controlled clock.
3. Recheck M6 participation without verification and reuse the Activity rules in later milestones.

### Effect on other stories

| Record | From M4 onward | Historical evidence |
|---|---|---|
| US-0056 AC-13–15 | Extend owner account details with protected correction. Keep full name private and email confirmation separate from both approvals. | Preserve joining criteria. A new Member still starts unverified. |
| US-0058 AC-1–3, AC-10, AC-13 | Split the former profile locality into default search and explicitly supplied residence. Use M4 AC-4–6 and AC-10 for distances and trust after rollout. Recheck offer, profile and browser assertions against both localities. | Preserve M3 revision 1 as verified at 68745df. M4 owns the transition and later behaviour. |
| US-0057 | Coordinate closure with pending evidence, claims, name corrections, private alerts and permitted audit retention. | Pending M2 work remains untouched. |

### Repository touch map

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

### Revision history

| Dublin time | Revision | Change | Plan impact |
|---|---|---|---|
| 2026-12-15 23:55 | 1 | Recorded approved M4 requirements, defaults and AC-1 through AC-20. | Initial decomposition for review. |
| 2026-12-16 00:00 | 1 | Recorded eight approved tasks and the initial traceability snapshot. | Planned against unchanged requirements. |
| 2026-12-16 | 1 | Implemented T-1 through T-8 at 127f89a. | Awaiting main integration and deployment checks. |

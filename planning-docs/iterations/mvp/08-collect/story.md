---
id: US-0063
slug: 08-collect
title: Complete a produce collection and review it
status: Planned
requirements_revision: 2
actor: member
other_actors: []
bounded_context: sharing
touches: [identity-access]
source_ref: [US-017, US-007, US-021, US-019, US-009]
created: 2026-12-16
updated: 2026-12-17
---

# Complete a produce collection and review it: UX & User Stories

**Generated:** 16 December 2026

**Bounded context:** Sharing

**Primary user:** Member as Sharer or Seeker

**Scope:** Finish an agreed produce exchange from My exchanges, then leave named feedback and see published reputation on listings and profiles.

---

## 1. Bounded Context & Scope

### Bounded context

- **Domain area:** [Sharing](../bounded-contexts.md) owns the exchange, listing, activity and reviews.
- **Ubiquitous language**
  - **Sharer** offers produce. The **Seeker** collects it. Both are [Members](../actors.md).
  - **Confirmation** records one party's statement that physical collection happened.
  - **Pending handover** means one confirmation is missing. The listing stays held.
  - **Completed** means both parties confirmed. Collection ends the exchange.
  - **Closed listing** means the collected produce cannot be offered again through that listing.
  - **Private review** is a submitted rating and comment visible only to its author until publication.
  - **Publication** releases named feedback and includes it in reputation.
- **Upstream contexts:** Identity & Access supplies the session and account lifecycle. Sharing resolves the current profile.
- **Downstream contexts:** Identity & Access checks outstanding obligations before deletion. Completion removes this hold.
- **Terms that mean something different elsewhere:** M7's Closed exchange records forced closure. A completed collection closes the listing and leaves the exchange Completed. Commerce ratings are separate.

### Scope

- **In scope:** The [six M8 source criteria](../08-collect.md), agreed refinements below, M7 cancellation and eligibility regressions, activity reminders, published reputation and M2 attribution.
- **Out of scope:** Loan clocks, returns, claims, disputes, automatic completion, moderator escalation, review moderation, replies, commerce and implementing account erasure.
- **Assumptions:** Use existing activity alerts. Measure elapsed time from the recorded instant, show local deadlines and treat the exact deadline as closed. A delayed worker catches up without extending eligibility. Use a review form reached from exchange details. A completed exchange remains accessible in history.

---

## 2. Personas

### Sarah, Sharer

- **Role:** Neighbour offering surplus apples.
- **Responsibilities:** Hand over the agreed quantity and confirm once it changes hands.
- **Context on arrival:** She has her phone at the gate and may be first to confirm.
- **Goal:** “Show me who still needs to confirm so I know when the apples are off the market.”
- **Pain points:** A stray tap could end an exchange. A missing confirmation can leave her offer stuck.

### James, Seeker

- **Role:** Neighbour collecting the apples.
- **Responsibilities:** Confirm receipt and decide whether to share feedback.
- **Context on arrival:** He may return through Activity hours later.
- **Goal:** “Let me confirm collection and tell other neighbours what to expect.”
- **Pain points:** He needs to know when his name and words become visible and whether he missed the deadline.

---

## 3. Flow Sketch

```mermaid
flowchart TD
    Start[My exchanges or Activity] --> Gate{Signed-in party?}
    Gate -->|No| Deny[Sign in or deny private access]
    Gate -->|Yes| Detail[Exchange details]
    Detail -->|Agreed produce| Ask[Confirm inline]
    Ask -->|Go back| Detail
    Ask -->|Confirm| Result{Recorded outcome}
    Result -->|Failed or stale| Refresh[Check current state before retry]
    Refresh --> Detail
    Result -->|First| Freeze[Freeze terms and withdraw pending change]
    Freeze --> Wait[Show missing party and alert them]
    Wait -->|Still waiting after 24 hours| Remind[One reminder]
    Remind --> Detail
    Wait -->|Other party returns| Detail
    Detail -->|Cancel before second confirmation| Cancel[Cancelled without reviews]
    Result -->|Second| Done[Completed and listing closed]
    Detail -->|Already completed| Done
    Done --> Choice{Own review?}
    Choice -->|Yes| Edit[Edit existing review even after deadline]
    Choice -->|No and window closed| End[Submissions closed]
    Choice -->|No and within 14 days| Form[Rate and write or come back later]
    Form -->|Invalid or failed| Form
    Form -->|Submit| Both{Both submitted?}
    Both -->|Yes| Publish[Publish both]
    Both -->|No| Private[Only author can see review]
    Private -->|Other submits in time| Publish
    Private -->|Deadline| Single[Publish one]
    Edit -->|Private| Private
    Edit -->|Published| Profile[Updated summary and signed-in profile]
    Publish --> Profile
    Single --> Profile
    Done -->|Day 12| Nudge[Remind each member still eligible without a review]
    Nudge --> Detail
```

The sequence shows proposed M8 behaviour in existing projects. The clock runs independently of page visits.

```mermaid
sequenceDiagram
    actor S as Sarah
    actor J as James
    participant App as MarketConnect.App
    participant Data as MarketConnect.Data
    participant DB as SQL Server
    participant Clock as ExchangeClock
    S->>App: Confirm handover
    App->>Data: Resolve signed-in member and check party, terms and version
    alt Denied, stale or cancelled
        Data-->>App: No write, deny or refresh for authorised party
    else Eligible produce
        Data->>DB: Freeze agreed terms, withdraw pending change and record confirmation and activity atomically
        opt Stale proposal action after confirmation
            Data-->>App: Refuse change and show frozen agreement with cancellation available
        end
        DB-->>App: Pending handover via workflow
        opt Still pending at 24 hours
            Clock->>Data: Check outstanding party
            Data->>DB: Record one reminder
        end
        J->>App: Confirm collection
        App->>Data: Recheck party and state under lock
        alt Cancellation won or save failed
            Data-->>App: No partial completion, reload or retry
        else Second distinct confirmation
            Data->>DB: Complete, close listing and record completion time atomically
            Data-->>App: Offer review to both on details
        end
    end
    opt Completed exchange
        S->>App: Submit named feedback
        App->>Data: Check author, role, time and uniqueness
        Data->>DB: Save private review
        opt Day 12 and James has no review
            Clock->>Data: Remind eligible non-submitters once
        end
        alt James submits in time
            J->>App: Submit feedback
            App->>Data: Validate second author
            Data->>DB: Save and publish both together
        else Deadline reached
            Clock->>Data: Publish any outstanding review once
            Data->>DB: Release submitted feedback only
        end
        S->>App: Edit own published feedback
        App->>Data: Verify author and replace existing contribution
        App->>Data: Read public summary or signed-in profile
        Data-->>App: Published values with audience-appropriate attribution
    end
```

---

## 4. Design Decisions

### Confirm at the gate

- **Chose:** Role-specific inline confirmation followed by Confirm or Go back.
- **Over:** One tap.
- **Because:** The second confirmation ends cancellation rights.
- **Trade-off accepted:** An extra tap on a phone.

### Finish produce immediately

- **Chose:** Complete on the second confirmation and close the listing.
- **Over:** An intermediate Active stage.
- **Because:** Neither neighbour owes a return.
- **Trade-off accepted:** M9 needs a different outcome for tools.

### Handle a missing confirmation

- **Chose:** One reminder and M7 cancellation.
- **Over:** Automatic completion or moderator intervention.
- **Because:** Silence cannot prove physical collection.
- **Trade-off accepted:** An exchange can stay pending indefinitely.

### Protect independent first submissions

- **Chose:** Publish together or after 14 days and close new submissions then.
- **Over:** Immediate publication or late submissions.
- **Because:** Neither member can read the other's feedback before deciding their initial rating.
- **Trade-off accepted:** Reputation can take two weeks to appear.

### Allow corrections

- **Chose:** Keep author edits open and mark published changes.
- **Over:** Locking text or stars at publication.
- **Because:** Members can correct mistakes after seeing the published result.
- **Trade-off accepted:** A member can retaliate through edits. Blindness protects initial submissions only.

### Keep the headline comparable

- **Chose:** Ask for an independent overall score and optional role-specific detail.
- **Over:** A composite of all aspects.
- **Because:** Skipped questions should have no weight.
- **Trade-off accepted:** The overall score can differ from the aspect averages.

---

## 5. User Stories

### US-0063: Complete a produce collection and review it

| Field | Value |
|---|---|
| **Story** | As Sarah or James, I want to record that collection happened and review my neighbour so that our arrangement ends clearly and others can judge future exchanges. |
| **Priority** | Must Have |
| **Status** | Ready |
| **Dependencies** | [M7 agreement](../07-agree/story.md), M1 profiles, M3 discovery and M4 Activity. M2 owns deletion. |

| Source | M8 refinement |
|---|---|
| US-017 AC1, AC3 | AC-1–AC-3, AC-5–AC-7. Produce goes directly to Completed. [M9](../09-lend.md) owns Active loans. |
| US-007 AC3 | AC-5–AC-6. Close the listing with the second confirmation. |
| US-021 AC1, AC3 | AC-4–AC-6. Cancellation ends on completion. Produce offers no return route. |
| US-019 AC1, AC2, AC3 | AC-8–AC-16. Submission and named publication are separate. Editing survives the deadline. |
| US-009 AC3 and shared UX | AC-17–AC-18. Show Former member after erasure and support mobile and keyboard access. |
| M7 proposal changes after agreement | AC-19. First confirmation freezes the accepted terms. Earlier M7 behaviour still applies before confirmation. |

**Acceptance criteria:**

*Scenario 1: AC-1 — Confirm deliberately*

```gherkin
Given Sarah and James agreed two bags of apples
When either opens the action on exchange details
Then Sarah sees “I've handed over the produce” or James sees “I've collected the produce” according to role
And the inline step warns that confirmation by both ends cancellation
And Go back records nothing and returns focus to the action
```

*Scenario 2: AC-2 — Wait for the other person*

```gherkin
Given James confirms first at 10:00 on 1 December
When either party opens the exchange
Then both see James confirmed and Sarah outstanding in text, with the listing held
And Sarah has one immediate activity link and James cannot confirm for her
And reversing the order reverses the names and alert recipient
```

*Scenario 3: AC-3 — Remind once*

```gherkin
Given only James has confirmed since 10:00 on 1 December
When the clock runs before, at and repeatedly after 10:00 on 2 December
Then no reminder appears early and Sarah receives exactly one when due if still outstanding
And completion, cancellation or forced closure suppresses future reminders
And time alone never completes the exchange
```

*Scenario 4: AC-4 — Cancel while waiting*

```gherkin
Given Sarah has confirmed and James has not
When either party cancels with an M7 reason
Then the exchange is Cancelled, the other party is alerted and the hold ends subject to normal listing visibility
And neither can confirm or review it
```

*Scenario 5: AC-5 — Complete once*

```gherkin
Given Sarah has confirmed an agreed produce exchange
When James confirms and refreshes the page
Then both see Completed with a review option and no return, loan clock or active obligation
And the closed listing cannot reappear in discovery, be resumed, requested or accepted from an older request
And a stale cancellation is refused with a completion explanation and no tool return link
```

*Scenario 6: AC-6 — Resolve races and failures*

```gherkin
Given James has a pending collection open in two tabs
When confirmation races cancellation or a repeated confirmation
Then only one terminal outcome commits and both tabs can reload the same result
And replay by one person never counts twice or emits duplicate alerts
And a failed transaction leaves no partial confirmation, closure or alert and offers a safe retry
```

*Scenario 7: AC-7 — Protect the exchange*

```gherkin
Given a signed-out visitor, an unrelated Member or a suspended party has the exchange link
When they open or post a confirmation or review
Then existing sign-in, access denial or suspension handling prevents private disclosure and writes
And even a party cannot confirm a negotiating exchange or complete a tool through this produce action
```

*Scenario 8: AC-8 — Ask only relevant questions*

```gherkin
Given James opens the review form after collection
When he rates Sarah's overall performance 4 out of 5 and writes “Ready at the agreed time”
Then he can optionally score communication, punctuality, friendliness and respect, accuracy of listing description, and quality and condition of produce
And Sarah sees only the first three optional aspects when rating James
And all scores use whole stars from 1 to 5 and the form explains named publication and the exact deadline before submission
```

*Scenario 9: AC-9 — Validate and recover*

```gherkin
Given Sarah is completing her review on a phone
When she omits the overall score, enters only spaces or 501 characters, or sends a forbidden aspect or score of 6
Then the form identifies each invalid field and keeps valid input without saving
And an independent overall score and 1 to 500 characters of nonblank feedback suffice with every aspect skipped
And save errors preserve input for retry and Maybe later submits nothing
```

*Scenario 10: AC-10 — Restrict review authorship*

```gherkin
Given Sarah has one review of James for the completed collection
When she retries creation or James attempts to change her review
Then there is still one unchanged review from Sarah for this exchange and James can write only his own
And direct submissions for negotiating, agreed, pending, cancelled, abandoned or forcibly closed exchanges fail
```

*Scenario 11: AC-11 — Keep the first review private*

```gherkin
Given Sarah submits on day 3 and James has not submitted
When Sarah returns and edits her feedback
Then only Sarah sees the latest version and its pending publication status
And James, other Members and visitors cannot obtain its content or scores from pages, alerts or aggregates
```

*Scenario 12: AC-12 — Publish together*

```gherkin
Given Sarah's private review exists and James submits before the deadline
When the second submission commits
Then both reviews become visible together on the respective counterparties' profiles with their authors' display names
And concurrent submissions or retries produce one contribution per author without revealing feedback early
```

*Scenario 13: AC-13 — Remind at 48 hours remaining*

```gherkin
Given collection completed on 1 December at 10:00 UTC
When the clock processes 13 December at 10:00 UTC more than once
Then each eligible party still without a submission receives one reminder linking to the exchange
And nobody is reminded early, after submitting or once the window closes
```

*Scenario 14: AC-14 — Close submissions at the deadline*

```gherkin
Given collection completed on 1 December at 10:00 UTC
When a first submission arrives just before, exactly at or after 15 December at 10:00 UTC
Then only the one before the deadline is eligible even if the worker is late
And the deadline sweep publishes a lone review once or publishes nothing if neither submitted
And a returning non-author sees submissions closed and a stale form cannot bypass the deadline
```

*Scenario 15: AC-15 — Edit after publication*

```gherkin
Given Sarah's published rating of James is 3 and the deadline has passed
When she returns to the prefilled review, changes it to 5 and saves revised text
Then the same review immediately shows the latest values, Edited and the modification date
And its old scores are replaced in all summaries without changing the review count or reopening the window
```

*Scenario 16: AC-16 — Show reputation by audience*

```gherkin
Given James has published overall scores 5 and 3 and only one communication score of 4
When a visitor views a listing and a Member opens James's private or standard profile
Then the public reputation summary shows 4 out of 5 from 2 reviews without review bodies or author details
And the signed-in profile also shows named reviews and communication averaging 4 from one answer
And unrated aspects have no fabricated score and a profile with no published feedback says “No reviews yet”
```

*Scenario 17: AC-17 — Respect deletion*

```gherkin
Given Sarah has published a review of James and is eligible for account deletion
When her profile is erased and a Member revisits the review
Then the retained contribution shows “Former member” without her old display name or a working profile link
And James's score and count still include it
```

*Scenario 18: AC-18 — Support mobile and keyboard use*

```gherkin
Given James opens details and the review form on a narrow screen or using a keyboard
When he confirms, selects stars, clears an optional rating and saves
Then controls have accessible names, visible focus and usable touch targets without horizontal scrolling
And pending, saving, validation and success states are conveyed in text without colour alone
And repeated taps while saving cannot create extra actions
```

*Scenario 19: AC-19 — Freeze the agreed terms*

```gherkin
Given Sarah and James agreed two bags and a proposal for three bags is pending
When either party first confirms collection against the two-bag agreement
Then the pending proposal is withdrawn and both see two bags as fixed
And neither can propose or accept a change, including from an older tab
And either can still cancel with a reason until both confirm
And if a changed agreement won the race, the stale confirmation fails and the member must review the new terms
```

**Edge cases addressed**

- After a lost response, reload before retrying. Never infer success from a tap. Expired sessions must pass the same checks again.
- An empty review history is different from a failed read. Show a retry on failure. Keep the summary visible above a long list and provide a way to reach older reviews.
- After downtime, skip expired prompts, publish overdue submissions and recheck state before each alert. A reminder never discloses the other person's rating or text.

**Repository touch map and dependencies**

| Observed at local main `1fd444d` | Proposed change or verification |
|---|---|
| MarketConnect.Domain ExchangeRules holds Negotiating and Agreed. ReviewsPermitted returns false. | Retain the hold with one confirmation. Add Completed and a separate durable listing closure. Check eligibility on every write. |
| MarketConnect.Data ExchangeWorkflow checks versions, uses Atomic and locks rows. M7 accepts changed terms. | Serialise handover and cancellation against the same exchange. Protect submissions, publication and edits with durable uniqueness and time checks. |
| MarketConnect.App exchange details, ExchangeClock, Profile and discovery | Add participant actions, activity deadlines, the review form and audience-filtered reads. No new identity role, API or Aspire resource. |
| MarketConnect.App.Tests exchange, discovery and profile suites | Extend SQL, page and browser coverage. Verify actual deletion with [M2](../02-account/story.md) when available. A missing-profile fixture alone cannot close that check. |

**Revision history**

- 2026-12-16 23:56 local · Revision 1 recorded AC-1–AC-18.
- 2026-12-17 09:19 local · Revision 2 adds AC-19 after approval of the terms freeze. T-1 owns the freeze and T-2 checks the same agreement at completion. Existing criteria retain their IDs. [Implementation plan](implementation-plan.md) and [traceability](traceability.md) start at revision 2.

---

## 7. Recommended Next Steps

1. Start T-1 with the M7 terms and cancellation regression tests.
2. Exercise both confirmation orders and a cancellation race with two signed-in Members before adding feedback.
3. Demonstrate blind publication, timed release and editing with a controlled clock. Repeat attribution with real deletion before closing the shared M2 check.

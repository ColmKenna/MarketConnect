---
id: US-0064
slug: 09-lend
title: Lend, extend and return an item
status: In progress
requirements_revision: 2
actor: member
other_actors: [visitor, staff-administrator]
bounded_context: sharing
touches: [identity-access]
source_ref: [US-017, US-011, US-012, US-016, US-018, US-013, US-020, US-048]
created: 2026-12-17
updated: 2026-12-17
---

# Lend, extend and return an item: UX & User Stories

**Generated:** 17 December 2026

**Bounded context:** Sharing

**Primary user:** Member as Sharer or Seeker

**Scope:** Turn an agreed item exchange into a tracked loan. Show what is out and when it is due, handle reminders and overdue loans, and let the Sharer extend or recover the item and lend it again.

[M9 checklist](../09-lend.md) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)

---

## 1. Bounded Context & Scope

### Bounded context

- **Domain area:** [Sharing](../bounded-contexts.md) owns exchanges, loans, listings, Activity and reviews.
- **Ubiquitous language**
  - **Sharer** lends the item. The **Seeker** borrows it. Both are [Members](../actors.md).
  - **Handover confirmation** is each party's own statement that the item changed hands. It reuses M8 confirmation for items.
  - **On loan** means both parties confirmed handover. The exchange holds the listing until return.
  - **Due date** is the agreed return-by date, an Irish calendar date. A loan is due by the end of that day.
  - **Overdue** starts at midnight Irish time after the due date. It persists until return or extension. Reading an alert does not clear it.
  - **Extension** is the Sharer moving the due date later. The later mutual workflow belongs to Iteration 1.
  - **Return report** is the Seeker's timestamped statement that the item was given back. It alerts the Sharer and closes nothing.
  - **Return confirmation** is the Sharer's statement that the item came back in acceptable condition. It completes the exchange.
  - **Wind-down access** lets a suspended party reach only their own loans, and item exchanges with a handover confirmation, until those end.
  - **Handover switch** is the development-only `Features:Handover` setting, renamed from M8's `Features:ProduceHandover`. It gates handover confirmation, loan actions and reviews for both kinds until the MVP release decision.
  - **Condition of the item** is the borrower's optional review score for a returned loan. It is separate from M8's produce quality score.
- **Upstream contexts:** Identity & Access supplies the session. Staff suspension comes from the M5 staff host.
- **Downstream contexts:** Identity & Access checks outstanding obligations before account deletion. An active loan blocks deletion until return.
- **Terms that mean something different elsewhere:** M7 uses *Closed* for forced closure. M8 uses *Completed* for finished exchanges, which now includes returned loans. *Deleted listing* is the owner's permanent withdrawal. It differs from moderation removal and from *Paused*.

### Scope

- **In scope:** The [14 M9 source criteria](../09-lend.md), the six agreed decisions below, the M2 deletion shared check and the shared M4/M5 alert check.
- **Out of scope:**
  - Claims and disputes, mutual extension and Seeker-initiated extension requests.
  - Automatic return or escalation, and staff closing loans.
  - Changes to produce collection or produce review rules. Item reviews add one Seeker score and one profile average, and nothing else changes in reputation.
  - Turning the handover switch on for real users. That is a release decision outside this story.
  - Implementing account erasure.
- **Assumptions:**
  - Use Activity alerts and the M6 pinned-notice pattern.
  - A reminder is due from 00:00 Irish time on the due date, 24 hours before the end of that day. DST days are 23 or 25 hours.
  - If a loan starts inside that window, the activation alert stands in for the reminder.
  - The conversation stays open during a loan, while M8 keeps terms frozen.
  - Negotiating and pre-handover holds stay out of search. Only on-loan items appear.
  - Borrowed and lent-out loans appear at the top of the existing Exchanges page.

---

## 2. Personas

### Sarah, Sharer

- **Role:** Neighbour lending a cordless drill.
- **Responsibilities:** Hand the drill over, recover it, and decide whether to extend.
- **Context on arrival:** She checks Exchanges or an Activity alert when the due date passes.
- **Goal:** "Show me who has my drill, when it is due and what I can do if it is late."
- **Pain points:** She cannot remove or relist the drill while it is out. She doesn't want the platform to act against a neighbour without her.

### James, Seeker

- **Role:** Neighbour borrowing the drill for a weekend job.
- **Responsibilities:** Return the drill by the due date and keep his standing.
- **Context on arrival:** He may hold several items and returns to the app days later.
- **Goal:** "Tell me what I hold, what is due first and what happens if I'm late."
- **Pain points:** He has given the drill back, but Sarah hasn't confirmed. He doesn't want to be blocked for her delay without any record.

---

## 3. Flow Sketch

```mermaid
flowchart TD
    Start["Agreed item exchange"] --> Confirm["Each party confirms handover"]
    Confirm --> Both{"Both confirmed?"}
    Both -->|"No"| Pending["Pending handover, clock stopped"]
    Pending --> Confirm
    Both -->|"Yes"| Active["On loan, due date from agreed return-by"]
    Active --> Shown["Listing, search, profile and Exchanges show 'On loan, back by' date"]
    Active --> Locked["Delete disabled with reason, availability and due date read-only"]
    Active --> Near{"Due date has started?"}
    Near -->|"Yes"| Reminder["One reminder to Seeker"]
    Active --> Late{"Midnight after due date, not returned?"}
    Late -->|"Yes"| Overdue["Overdue: both alerted, pinned notice, Seeker cannot request"]
    Active --> Report["Seeker reports return"]
    Overdue --> Report
    Report --> Alerted["Sharer alerted, loan still open"]
    Alerted --> Choose
    Active --> Choose{"Sharer chooses"}
    Overdue --> Choose
    Choose -->|"Extend"| Extended["New due date, flag cleared, reminder re-armed, Seeker alerted"]
    Extended --> Active
    Choose -->|"Confirm return"| Done["Completed, listing available, reviews open"]
    Choose -->|"Wait or talk"| Overdue
    Active --> Susp{"A party suspended?"}
    Susp -->|"Yes"| WindDown["Loan continues, other party alerted, wind-down access to this loan only"]
    WindDown --> Choose
    Done --> Again["Sharer accepts another request or deletes the listing"]
```

The sequence shows proposed M9 behaviour in existing projects. The clock runs independently of page visits.

```mermaid
sequenceDiagram
    actor Sh as Sarah (Sharer)
    actor Se as James (Seeker)
    participant App as MarketConnect.App
    participant Data as MarketConnect.Data workflows
    participant DB as SQL Server
    participant Clock as ExchangeClock
    participant Admin as MarketConnect.Admin
    Se->>App: Confirm item received (second confirmation)
    App->>Data: Check party, version, frozen terms and item kind under lock
    alt Stale, denied or ended
        Data-->>App: No write, reload current state
    else Eligible
        Data->>DB: Start loan with due date and alert both atomically
    end
    loop Every minute
        Clock->>Data: Sweep active loans
        opt Due date has started
            Data->>DB: One reminder to Seeker
        end
        opt Midnight after due date passed
            Data->>DB: Flag overdue once and alert both
        end
    end
    Se->>App: Request another listing
    App->>Data: RequestWorkflow checks overdue loans
    Data-->>App: Refused with explanation and link to loan
    Se->>App: Report return
    App->>Data: Record report once and alert Sharer
    Admin->>Data: Suspension notifier for one party
    Data->>DB: Keep loan, alert the other party, no closure
    Sh->>App: Extend or confirm return (wind-down page if suspended)
    App->>Data: Recheck Sharer, version and loan state under lock
    alt Extend
        Data->>DB: Move due date, clear overdue, re-arm reminder, alert Seeker
    else Confirm return
        Data->>DB: Complete, release hold, open review window, alert Seeker
    end
```

---

## 4. Design Decisions

### Keep a loan going through suspension

- **Chose:** Wind-down access. A suspended party reaches only their own loans from `/Suspended`. There they can message, report return, confirm return or extend, according to role. The same applies to an item exchange where either party has confirmed handover.
- **Over:** Closing the exchange, locking the suspended party out entirely, or a staff closure tool.
- **Because:** Suspension protects the community. It shouldn't strand someone's property or leave the other party with no counterpart.
- **Trade-off accepted:** A suspended Member keeps a narrow, audited-by-design route into the app.

### Let the borrower say "I've given it back"

- **Chose:** The Seeker can report return. It is timestamped, shown to both and alerts the Sharer once. Only the Sharer closes the loan, and overdue rules still apply.
- **Over:** Leaving the Seeker without a way to record return, or pausing the request block on a report.
- **Because:** The Seeker gets a record and a nudge without being able to escape the overdue consequence by assertion.
- **Trade-off accepted:** An unresponsive Sharer can still leave a Seeker overdue. The Iteration 1 claims and disputes work handles that.

### Explain why deletion is unavailable

- **Chose:** Add listing deletion to My listings. While any exchange holds the listing, show the action disabled with the reason and the due date, and refuse direct posts.
- **Over:** Deferring US-011 AC4, or hiding the action.
- **Because:** A disabled control with its reason tells the Sharer *when* deletion becomes possible. This applies recognition over recall and error prevention.
- **Trade-off accepted:** M9 adds a listing lifecycle state not planned in M3.

### Allow edits during a loan

- **Chose:** Allow description, photograph and pickup edits while an item is on loan. Show availability and the due date read-only. Keep the M7 full lock before handover.
- **Over:** Keeping the full lock for the whole loan.
- **Because:** A loan may last weeks. The terms the lock protected are already frozen and handed over.
- **Trade-off accepted:** Listing text can change while the item is out. Exchange history keeps the original title.

### Show the loan where people already look

- **Chose:** "Borrowed" and "Lent out" sections at the top of Exchanges, soonest due first. The listing, profile and search show an "On loan · back by" marker. An "Available now only" search option hides on-loan items.
- **Over:** A separate loans page.
- **Because:** Exchanges is already the hub for arrangements. Search can then show what will soon be available without offering a request.
- **Trade-off accepted:** The Exchanges page carries more content for heavy users.

### Never escalate automatically

- **Chose:** Overdue loans stay open with one alert each and a pinned notice. Only the Sharer acts.
- **Over:** Automatic claims, repeated alerts or staff escalation.
- **Because:** The source criteria (US-020 AC3) forbid automatic escalation. Claims arrive in Iteration 1.
- **Trade-off accepted:** A loan can stay overdue indefinitely.

### Release behind M8's switch

- **Chose:** Item handover, loan actions and item reviews sit behind the same development-only switch as M8, renamed `Features:Handover`. Listing deletion and editing during a loan are not gated, because they need no handover.
- **Over:** A separate loans switch, or removing the switch and going live with M8 and M9 together.
- **Because:** One switch keeps the test combinations small, and the release decision stays with the MVP release rather than one story.
- **Trade-off accepted:** Produce collection and loans must be released together.

### Rate the item's condition separately

- **Chose:** A returned loan opens M8 reviews. The borrower's fifth optional score is "Condition of the item", stored and averaged separately. The profile shows "Condition of items lent" next to M8's "Quality and condition of produce".
- **Over:** Reusing the produce quality score with a different label, or giving item reviews no condition score.
- **Because:** A blended average of tomato freshness and drill condition would tell readers nothing. This matches the system to the real world.
- **Trade-off accepted:** One more review column and profile line.

---

## 5. User Stories

### US-0064: Lend, extend and return an item

| Field | Value |
|---|---|
| **Story** | As Sarah or James, I want to track a lent item from handover to return so that I know what is due, can recover it and can lend it again. |
| **Priority** | Must Have |
| **Status** | Ready |
| **Dependencies** | [M8](../08-collect/story.md) handover confirmation, Completed state, review window and handover switch. [M7](../07-agree/story.md) terms, holds and conversation. M5 suspension and M6 requests. [M2](../02-account/story.md) owns deletion. |

| Source | M9 refinement |
|---|---|
| US-017 AC1, AC2 (AC3 repeat) | AC-1, AC-2. Item exchanges become On loan. Produce stays with M8. |
| US-011 AC3, AC4 | AC-3, AC-5. Deletion is new in M9 and refused while any exchange holds the listing. |
| US-012 AC3 | AC-4. On-loan items return to unfiltered search with a marker. |
| US-016 AC3 | AC-6. Editing is allowed during a loan, with locked availability and due date. |
| US-018 AC1, AC2, AC3 | AC-7, AC-8, AC-9. |
| US-013 AC2 | AC-10. |
| US-020 AC1, AC2, AC3 | AC-9, AC-11, AC-12, AC-14, AC-22. Return reports (AC-13) refine the Sharer-only confirmation. AC-22 defines the reviews AC1 unlocks. |
| US-048 AC2, AC3 | AC-15, AC-16, AC-17. Wind-down access. |
| Shared checks: US-009 AC2, US-021 AC3, US-008 | AC-2, AC-9, AC-18. |
| Shared UX | AC-19, AC-20, AC-21. |

**Acceptance criteria:**

*Scenario 1: AC-1 — Confirm an item handover deliberately*

```gherkin
Given Sarah and James agreed to lend the drill from 8 January 2027 with return by 15 January 2027
When either opens the handover action on exchange details
Then Sarah sees “I've handed over the drill” and James sees “I've received the drill”
And the inline step shows the return-by date and warns that confirmation by both starts the loan and ends cancellation
And Go back records nothing and returns focus to the action
And one confirmation leaves the exchange pending with no loan clock, names who is outstanding and applies the M8 term freeze, alert and reminder
And on a host without the handover switch the action is not offered and a direct post returns Not Found, as in M8
```

*Scenario 2: AC-2 — Start the loan*

```gherkin
Given Sarah has confirmed handing over the drill agreed for return by 15 January 2027
When James confirms receipt on 8 January 2027
Then both see On loan with due date 15 January 2027 taken from the frozen agreed terms
And both are alerted with the due date and the conversation stays open while term proposals stay closed
And cancellation is refused and directs both parties to the return route
And if the agreed return-by date had already passed, the loan starts overdue and Sarah's extend and return options come first
```

*Scenario 3: AC-3 — Show the item as on loan*

```gherkin
Given the drill is on loan until 15 January 2027
When a Visitor or any Member opens the listing details, or Sarah's profile, or Sarah opens My listings
Then each shows “On loan · back by 15 Jan 2027” with no request action
And no one but the parties sees the borrower's name or other terms
```

*Scenario 4: AC-4 — Mark on-loan items in search*

```gherkin
Given the drill on loan matches Aoife's search near Maynooth
When she searches with no availability option
Then the drill appears in distance order marked “On loan · back by 15 Jan 2027” with no request action
And choosing “Available now only” leaves it out
And listings held before handover stay out of search as in M7
```

*Scenario 5: AC-5 — Delete a listing only when nothing holds it*

```gherkin
Given Sarah's drill is on loan
When she opens My listings
Then “Delete listing” is shown unavailable with “You can delete this after the drill is returned (due 15 Jan 2027)”
And a direct delete post is refused with the same explanation and changes nothing
And the same refusal applies while a negotiation or agreed exchange holds the listing
And once the drill is returned, she can delete it after a confirm step, and it leaves search, profiles and request forms while exchange history keeps its title
And open requests on the deleted listing close and their Seekers are alerted without a reason
```

*Scenario 6: AC-6 — Edit during a loan*

```gherkin
Given the drill is on loan until 15 January 2027
When Sarah edits the listing
Then she can change the description, photographs and pickup area, which publish as usual
And availability and the due date are shown read-only with an explanation that the loan manages them
And a forged post that changes availability is refused without saving anything
And before both handover confirmations the M7 edit lock still applies
```

*Scenario 7: AC-7 — See what I hold*

```gherkin
Given James borrows the drill due 15 January and a ladder due 12 January, and returned a saw last week
When he opens Exchanges
Then Borrowed lists the ladder then the drill, each with item, Sharer and due date, and omits the saw
And an overdue loan says Overdue in text and sorts first
And Sarah's Lent out section lists the drill with James and the due date
And with no loans the sections explain that items appear after both confirm handover
```

*Scenario 8: AC-8 — Remind before the due date*

```gherkin
Given the drill is due on 15 January 2027
When the clock runs before, at and repeatedly after 00:00 Irish time on 15 January
Then James receives exactly one reminder linking to the exchange, and none before that time
And a loan that starts after that time gets no separate reminder because its activation alert gives the due date
And an extension re-arms one reminder for the new date, and a return suppresses any pending reminder
```

*Scenario 9: AC-9 — Flag overdue at midnight*

```gherkin
Given the drill is due on 15 January 2027 and Sarah has not confirmed return
When the clock runs at and after 00:00 Irish time on 16 January, including after downtime
Then the loan is flagged overdue once, and Sarah and James each receive exactly one alert
And Overdue shows in text on the exchange, both overviews and a pinned Activity notice that stays until return or extension even after the alerts are opened
And James's notice explains that he cannot send new requests until the loan is returned or extended
And nothing is flagged at 23:59 on 15 January
```

*Scenario 10: AC-10 — Block requests while overdue*

```gherkin
Given James holds an overdue loan
When he opens the request form for another listing, or submits one from a form opened earlier
Then the form explains before he types that he must resolve his overdue loan first, links to it, and no request is created
And once Sarah confirms return or extends the loan, he can request again
And his existing open requests are unchanged
```

*Scenario 11: AC-11 — Extend the due date*

```gherkin
Given the drill is on loan, overdue or not
When Sarah chooses a new due date later than the current one, no earlier than today and within 90 days of today
Then the due date changes, any overdue flag and pinned notice clear, one reminder is re-armed and James is alerted with the new date
And an earlier date, a past date or a date beyond 90 days is rejected with the reason and changes nothing
And James has no extend action and asks Sarah in the conversation
```

*Scenario 12: AC-12 — Confirm return*

```gherkin
Given the drill is on loan
When Sarah confirms through an inline step that it came back in acceptable condition
Then the exchange is Completed, the hold ends and the drill returns to search and request forms subject to normal visibility and Paused
And James is alerted, overdue flags and pinned notices clear and both can review within M8's 14-day window starting at the return
And Sarah can accept another open request for the drill
And the inline step tells her that if the drill isn't in acceptable condition she can leave the loan open and talk to James
```

*Scenario 13: AC-13 — Report a return*

```gherkin
Given James has given the drill back
When he chooses “I've given it back” and confirms
Then the report time is recorded and shown to both, and Sarah is alerted once to confirm the return
And the loan stays open, overdue rules still apply and only Sarah can close it
And repeating the report changes nothing and sends no further alert
```

*Scenario 14: AC-14 — Never escalate automatically*

```gherkin
Given the drill has been overdue for 30 days
When the clock keeps running
Then the loan stays open and overdue with no automatic closure, claim, moderation case or further alerts
And Sarah's options are confirm return and extend, with no claim option until Iteration 1
```

*Scenario 15: AC-15 — Suspend the borrower*

```gherkin
Given James holds the drill when staff suspend him
When the suspension takes effect
Then the loan stays On loan and neither the suspension notifier nor the sweep closes it
And Sarah is alerted that the loan continues and can still message, extend or confirm return
And James's /Suspended page links only to his loans, where he can read, message and report return while every other page stays blocked
```

*Scenario 16: AC-16 — Suspend the lender*

```gherkin
Given Sarah has lent the drill when staff suspend her
When the suspension takes effect
Then James is alerted that the loan continues and is told how to arrange the return
And James can still message Sarah and report return
And Sarah's /Suspended page links only to her loans, where she can message, extend and confirm return
And the listing stays hidden while she is suspended, including after return
```

*Scenario 17: AC-17 — Keep a pending item handover through suspension*

```gherkin
Given Sarah confirmed handing over the drill and James has not confirmed
When either of them is suspended
Then the exchange stays pending instead of closing, and both can confirm, cancel with a reason or message through wind-down access
And an item exchange with no handover confirmation still closes as in M7, and produce stays as in M8
```

*Scenario 18: AC-18 — Block account deletion during a loan*

```gherkin
Given Sarah or James has a loan on the drill, overdue or not
When either requests account deletion
Then the loan is listed as an outstanding obligation with a link and deletion is refused
And after Sarah confirms return the loan no longer blocks deletion
```

*Scenario 19: AC-19 — Resolve races and failures*

```gherkin
Given Sarah has the loan open in two tabs
When she extends in one and confirms return in the other, or the clock flags overdue while she extends
Then exactly one outcome commits per version, the other tab reports that the loan changed and reloads, and no duplicate alerts appear
And a return or extension that commits first is never overwritten by a later overdue flag
And a failed save leaves no partial state and offers a retry after reloading
```

*Scenario 20: AC-20 — Protect the loan*

```gherkin
Given a Visitor, an unrelated Member or the wrong party has the exchange link
When they open it or post confirm return, extend or report return
Then existing sign-in, access denial or refusal applies without revealing the loan
And only Sarah can extend or confirm return and only James can report return
And a suspended Member reaches only their own loan pages and cannot use them to act on other exchanges
```

*Scenario 21: AC-21 — Support mobile and keyboard use*

```gherkin
Given James and Sarah use a narrow screen or a keyboard
When they confirm handover, report return, extend with a date and confirm return
Then controls have accessible names, visible focus and usable touch targets without horizontal scrolling
And On loan, Due today, Overdue and Return reported are conveyed in text without colour alone
And repeated taps while saving cannot create extra actions
```

*Scenario 22: AC-22 — Review a returned loan*

```gherkin
Given Sarah confirmed the drill's return on 16 January 2027
When Sarah or James opens “Review exchange” on the completed exchange within 14 days
Then each can leave M8's overall score and feedback with optional communication, punctuality, and friendliness and respect scores
And James can also rate accuracy of listing description and condition of the item, and the item form never mentions produce
And a posted produce quality score on an item review, or an item condition score from Sarah or on a produce review, is rejected and saves nothing
And reviews publish together, or at the 14-day deadline from the return, exactly as for produce
And Sarah's profile shows “Condition of items lent” as its own average, separate from “Quality and condition of produce”
And a loan still open, or an item exchange cancelled before the loan started, cannot be reviewed
And on a host without the handover switch item reviews return Not Found, as in M8
```

**Edge cases addressed**

- After a lost response, reload before retrying. Never infer success from a tap.
- After clock downtime, flag overdue loans once, skip stale reminders and recheck state under lock before each alert.
- An item agreed before M9 with no return-by date cannot start a loan. The handover action asks the parties to agree a return-by date first.

**Repository touch map and dependencies**

| Observed at `7ce0a73` on feature/us-0063-collect, where M8 is committed but not yet merged to main | Proposed change or verification |
|---|---|
| MarketConnect.Domain/Exchange.cs: `ExchangeState.Completed = 5`. `ExchangeRules.ActiveStates` is Negotiating and Agreed. `TermsProposal.ReturnBy` exists. M8 added `FirstConfirmedById`, `FirstConfirmedAt`, `HandoverReminderAt`, `ReviewReminderAt` and `ReviewsReleasedAt`. `ReviewEligible` requires produce. | Add an On loan state and loan fields. The listing hold, the filtered unique index on `Exchanges.ListingId` and the obligation query must include it. |
| MarketConnect.Data/ExchangeWorkflow.cs: `CloseForMemberAsync`, `SweepAsync` and `ActAsync` close or refuse every active exchange with a suspended party. `HoldAsync` returns the agreed return-by date. | Exempt loans and item handovers with one confirmation. Add start, remind, overdue, extend, report and return. |
| MarketConnect.Data/ExchangeWorkflow.Handover.cs: `ConfirmHandoverAsync` is restricted to produce, and its second confirmation completes and sets `Listing.CollectedAt`. Pages/Exchanges/Details and Review check `HandoverEnabled` (Development plus `Features:ProduceHandover`). | Allow item confirmation. The second confirmation starts the loan, and never sets `CollectedAt`. Rename the switch. |
| MarketConnect.Data/ReviewWorkflow.cs filters produce in six places. `SharingReview` has five optional scores, and the reputation aggregate labels Quality as produce. Pages/Exchanges/Review.cshtml. | Admit returned loans, add the item condition score and its profile average. |
| MarketConnect.Domain/Listing.cs `CollectedAt` closes a produce listing through `IsPubliclyVisible`, `Status`, `WhereCurrent`, the Discovery projection, Edit, Mine and request views. | Precedent for the deletion field. |
| MarketConnect.Data/ListingVisibility.cs and MarketConnect.App/Discovery.cs: `WhereRequestable` hides holds. Search has a kind option only. | Separate searchable from requestable for on-loan items. Add the "Available now only" option. Exclude deleted listings from `WhereCurrent`. |
| MarketConnect.Data/RequestWorkflow.cs:144 marks the M9 hook. The M6 pinned Activity block exists. | Refuse requests while overdue. Pin overdue notices. |
| MarketConnect.App/Program.cs:53 redirects suspended Members. Pages/Suspended.cshtml. | Narrow exception for the suspended party's own loan pages. |
| Pages/Exchanges (Index, Details), Pages/Listings (Details, Edit, Mine, Request), Profile, Discover | Loan sections, actions, markers, edit lock and deletion. No new role, API or Aspire resource. |
| MarketConnect.App.Tests exchange, handover, request, discovery, suspension and browser suites | Extend with lend suites and lend.e2e.cjs. Verify deletion with [M2](../02-account/story.md) when available. |

**Effect on other stories**

- **[M7](../07-agree/story.md):** M7 states that suspension closes active exchanges. That no longer applies to loans or to item exchanges with a handover confirmation. Before handover it still applies. The M7 edit lock now ends at loan start.
- **[M8](../08-collect/story.md):** Item handover reuses M8 confirmation, and return reuses Completed and the review window. Item reviews add a separate condition score. M8's switch is renamed `Features:Handover`. Produce behaviour is unchanged.
- **[M5](../05-moderate/story.md):** The restricted `/Suspended` view gains links to the suspended party's own loans. No other privilege returns.
- **[M3](../03-discover/story.md):** M3 rejected deletion as a response to expiry. M9 adds an owner-initiated deletion that M3 did not cover.
- **[M2](../02-account/story.md):** The existing obligation query covers loans automatically once the new state is active. Real refusal is verified when M2 lands.

**Revision history**

- 2026-12-17 09:36 local · Revision 1 records AC-1 to AC-21 after approval of wind-down access, return reports, disabled deletion with its reason, and editing during a loan.
- 2026-12-17 12:50 local · Revision 2 adds AC-22 for item reviews with a separate condition score, puts loans behind M8's renamed handover switch (AC-1, AC-22), and re-grounds the touch map on committed M8.
- 2026-12-17 16:25 local · Status: In progress (Sync). T-1 to T-8 and lend.e2e.cjs are committed on feature/us-0064-lend at `a75446c`, not merged. AC-18 waits on M2 and AC-21 on manual evidence. Requirements unchanged.

---

## 6. Gaps

| Item | Assumption or evidence needed | Affects | Blocking |
|---|---|---|---|
| M8 merge | M8 is committed on feature/us-0063-collect but not merged to main. Branch M9 from that tip and rebase after M8 merges. | All | No |
| Release | The handover switch stays development-only. Turning it on is an MVP release decision. | All | No |
| M2 deletion | Real refusal and release need the M2 entry point. | T-1 (AC-18) | Blocks AC-18 closure only |
| Item terms without a return-by date | M7 validation requires one for items. Rows predating that rule are assumed absent. Check during T-1. | T-1 | No |

---

## 7. Recommended Next Steps

1. Branch from the M8 tip and start T-1 with the switch rename and the suspension and hold regression tests.
2. Demonstrate the clock with a controlled Irish-time clock across a DST boundary before exposing overdue blocks.
3. Pair on the suspension wind-down access rule before any page changes.

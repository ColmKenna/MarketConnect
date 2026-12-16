---
id: US-0062
slug: 07-agree
title: Accept, negotiate or cancel an exchange
status: Planned
requirements_revision: 2
actor: member
other_actors: [moderator]
bounded_context: sharing
touches: [identity-access]
source_ref: [US-014, US-015, US-021, US-009, US-043, US-019]
created: 2026-12-16
updated: 2026-12-16
---

# Accept, negotiate or cancel an exchange: UX & User Stories

**Generated:** 16 December 2026 · **Bounded context:** Sharing, with Moderator access through the staff host
**Primary user:** Member as Sharer and Seeker · **Scope:**
- Accept a request, which opens a private exchange and holds the listing.
- Exchange messages and structured term proposals, and agree or change terms.
- Abandon before agreement, or cancel with a reason before handover.
- Close exchanges when a party is suspended or the listing is removed.
- Supply active exchanges as deletion blockers.
- Let Members report a conversation, and give Moderators audited access to it.

[M7 checklist](../07-agree.md) · [Original requirements](../../00-mvp.md) · [Shared checks](../README.md#shared-checks) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)

---

## 1. Bounded Context & Scope

### Bounded context

- **Domain area:** Sharing. It owns listings, requests, Activity, suspension state and now exchanges. Moderator access to a reported conversation runs on the staff host (`MarketConnect.Admin`) against the same `MarketConnectDb`, following M5.
- **Ubiquitous language:**
  - **Exchange:** the private arrangement between one Sharer and one Seeker, opened when the Sharer accepts a request. One request opens at most one exchange.
  - **Negotiating / Agreed / Abandoned / Cancelled / Closed:** exchange states. *Abandoned* means ended before any terms were agreed. *Cancelled* means ended by a party after agreement, with a reason. *Closed* means ended because a party was suspended or the listing was removed. M8 adds the handover states.
  - **Hold:** while an exchange is Negotiating or Agreed, its listing is held. It is hidden from search and can't receive new requests or another acceptance, but its details page stays visible with a "Held for an exchange" notice. Ending the exchange releases the hold.
  - **Terms:** the structured proposal fields (handover date, return-by date, quantity, and what is given in return). **Agreed terms** are the last proposal both parties accepted.
  - **Proposal:** one party's offered terms, Pending until the counterparty accepts or declines it, the proposer withdraws it, or a newer proposal replaces it.
  - **Conversation:** the messages and proposal events in an exchange, visible only to its two parties and to a Moderator who explicitly opens a reported conversation.
- **Upstream contexts:**
  - M6 supplies `ListingRequest` with the reserved `Accepted` state.
  - M5 supplies suspension, `ICounterpartySuspensionNotifier`, moderation cases, Moderator claims and `ModerationAudit`.
  - Identity & Access supplies sessions and staff identity.
- **Downstream contexts:**
  - M8 adds handover confirmation, completion and reviews, and must keep cancellation open until both parties confirm.
  - M9 turns the agreed return-by date into the loan due date.
  - M2 deletion consumes the active-exchange blockers.
- **Terms that mean something different elsewhere:**
  - A *Closed* exchange is not a closed request or a closed moderation case.
  - A *hold* is not `Paused`. Pausing is the Sharer's own availability switch, and the two are independent.

### Scope

- **In scope:**
  - Accepting an open request: the exchange opens, the listing is held and the Seeker is alerted (`US-014 AC2`).
  - A private conversation with messages and structured term proposals (`US-015 AC1`).
  - Agreeing terms and recording them visibly against the exchange (`US-015 AC2`).
  - Proposed changes that don't take effect until accepted (`US-015 AC3`).
  - Abandoning a negotiation (`US-015 AC4`) and cancelling agreed terms with a reason (`US-021 AC1`).
  - No reviews on any exchange that isn't Completed (`US-021 AC2`, `US-019 AC2`).
  - Sharing's active-exchange blockers for account deletion (`US-009 AC2`).
  - Reporting a conversation, and Moderator access to it with a permanent audit record (`US-043 AC2`).
  - Closing exchanges on suspension or listing removal, which extends the M5 counterparty hook.
- **Out of scope:**
  - Handover confirmation, completion and the review form (M8).
  - Refusing cancellation after handover (`US-021 AC3` → M8).
  - Loans (M9).
  - The deletion confirmation and refusal page itself (M2 `US-0057` T-5).
  - Real-time messaging, email or push notifications, and money in terms (D-13, later iteration).
  - A timeout for stalled negotiations.
  - Blocking Members from each other (later iteration).
- **Assumptions:**
  - M6 (`US-0061`) is merged on local `main` at `86a7f8b`.
  - Pages are server-rendered without client script, so new messages appear on load or refresh.
  - The member app has no listing deletion. Listings leave through moderation, suspension or spoil-by expiry.

---

## 2. Personas

### Dara, Member (Sharer)

- **Context on arrival:** Has reviewed Niamh's request for the "Ladder" listing and wants to go ahead.
- **Goal:** "Let me say yes, sort out the details privately, and get out cleanly if it doesn't work."
- **Pain points:** Two people both thinking they're getting the ladder. Being bound to dates they never agreed to.

### Niamh, Member (Seeker)

- **Context on arrival:** Follows an Activity alert saying the request was accepted.
- **Goal:** "Show me exactly what we agreed, and don't let it change behind my back."
- **Pain points:** Vague arrangements made over text messages. Not knowing why something fell through.

### Ciara, Member (another Seeker)

- **Context on arrival:** Has an open request on "Ladder" when Dara accepts Niamh's.
- **Goal:** "Tell me where I stand without telling me someone else's business."

### Aoife, Moderator

- **Context on arrival:** Claims a case reporting abusive messages in a conversation.
- **Goal:** "Let me see what was said when I need to, and make sure every look is on the record."

---

## 3. Flow Sketch

```mermaid
flowchart TD
    Req["Sharer opens an open request"] --> Acc["Accept request, confirm step"]
    Acc --> Held{"Listing already held by another exchange?"}
    Held -->|"Yes"| Blocked["Explain, offer decline, request unchanged"]
    Held -->|"No"| Open["Exchange opens as Negotiating, listing held, Seeker alerted"]
    Open --> Conv["Exchange page: conversation and terms panel"]
    Conv --> Propose["Either party proposes terms"]
    Propose --> Respond{"Counterparty responds"}
    Respond -->|"Accept"| Agreed["Agreed terms recorded, visible to both"]
    Respond -->|"Decline, withdraw or counter-proposal"| Conv
    Agreed --> Change["Either party proposes a change"]
    Change --> ChangeResp{"Other party responds"}
    ChangeResp -->|"Accept"| Agreed
    ChangeResp -->|"Decline or withdraw"| Stands["Original agreed terms stand"]
    Stands --> Agreed
    Conv -->|"Abandon"| Abandoned["Abandoned, counterparty alerted, listing released, no reviews"]
    Agreed -->|"Cancel with reason"| Cancelled["Cancelled, counterparty alerted with reason, listing released, no reviews"]
    Agreed --> M8["Handover arrives in M8"]
    Conv -->|"Report conversation"| Report["Moderation case, conversation subject"]
    Report --> ModOpen["Moderator opens conversation, access permanently audited"]
    Open -->|"Party suspended or listing removed"| Closed["Closed as no longer active, neutral alert, read-only"]
```

### Interaction sequence

```mermaid
sequenceDiagram
    participant Sh as Sharer browser
    participant Sk as Seeker browser
    participant App as MarketConnect.App pages
    participant Req as RequestWorkflow (observed)
    participant Ex as ExchangeWorkflow (proposed)
    participant Db as MarketConnectDb
    participant Adm as MarketConnect.Admin moderation
    participant Mod as Moderator browser
    Sh->>App: POST accept request with request version
    App->>Req: AcceptAsync for Sharer
    Req->>Db: Lock request and listing, check open, party, version, not held
    alt Expired, closed, changed or listing held
        Req-->>App: Outcome
        App-->>Sh: Message, request unchanged
    else Eligible
        Req->>Db: Request Accepted, insert Exchange Negotiating, alert Seeker, one transaction
        App-->>Sh: Redirect to exchange page
    end
    Sk->>App: GET exchange (party check, otherwise 404)
    Sk->>App: POST message or terms proposal
    App->>Ex: Add for party
    Ex->>Db: Insert, replace any pending proposal, alert counterparty
    Sh->>App: POST accept proposal with proposal id and exchange version
    App->>Ex: AcceptProposalAsync
    Ex->>Db: Proposal still pending - record agreed terms, alert Seeker
    opt Cancel after agreement
        Sk->>App: POST cancel with reason and detail
        App->>Ex: CancelAsync
        Ex->>Db: Cancelled, release hold, alert Sharer with reason
    end
    Note over Adm,Db: A suspension commits and the notifier closes the exchanges. The app clock heals misses and listing removals.
    Mod->>Adm: POST open reported conversation with current claim
    Adm->>Db: Write ModerationAudit ConversationOpened
    Adm-->>Mod: Messages and terms history, each later view audited
```

---

## 4. Design Decisions

### Hold the listing on acceptance, one active exchange per listing

- **Chose:** Accepting holds the listing. It disappears from search results, rejects new requests with M6's "no longer available" message, and the Sharer can't accept another request on it. Its details page stays visible to everyone, including Visitors and both parties. It shows "Held for an exchange" in place of the Request action, and "Expected back by {date}" when an agreed item exchange has a return-by date. Produce and negotiations show no date, and no party or other term is revealed. Other open requests stay open, keep their expiry and nudges, and show "On hold: the Sharer is arranging this listing with someone else." Abandon, cancel or closure releases the hold.
- **Over:** Closing the other open requests on acceptance, or holding only once terms are agreed.
- **Because:** Two Seekers should never both believe they're getting the same thing, and the Sharer keeps a queue if the first exchange falls through.
- **Trade-off accepted:** A produce listing is held whole even when only part of the quantity is agreed. A Seeker who goes silent holds the listing until the Sharer abandons the negotiation.
- **Implementation constraint:** The hold isn't part of `ListingVisibility.WhereCurrent` and isn't `Paused`, so M6's request sweep doesn't close the waiting requests.

### Structured terms: dates, quantity and what's given in return

- **Chose:**
  - *Handover on*: required, today to 90 days ahead, Irish calendar.
  - *Return by*: required for items, on or after handover. Not shown for produce.
  - *Quantity*: for produce listings with a quantity, greater than 0 and no more than the listed amount, in the listing's unit.
  - *In return*: optional free text up to 200 characters. Blank shows as "Nothing in return".
  - The first proposal is pre-filled from the request's *From* and *Until*.
- **Over:** A fixed reciprocity taxonomy, or a single free-text box.
- **Because:** M8 and M9 need real handover and return dates, and nobody has asked for categorised reciprocity yet.
- **Trade-off accepted:** Where to meet is arranged in messages, not in terms.

### Proposals: one pending, newest replaces, only the counterparty decides

- **Chose:** An exchange has at most one Pending proposal. A new proposal from either party replaces it and is shown as a counter-proposal. The proposer may withdraw it. Only the counterparty may accept or decline, and accepting names the proposal, so a replaced or withdrawn proposal can't be accepted. Every proposal event appears in the conversation as a system line.
- **Over:** Several parallel proposals, or allowing either party to accept.
- **Because:** One open question at a time is easier to follow and can't be agreed by mistake.

### Changes to agreed terms don't take effect until accepted

- **Chose:** After agreement, the terms panel shows **Agreed terms** and, when a change is pending, **Proposed change** beside them, with the changed fields listed in text ("Return by: 21 Dec → 23 Dec"). Accepting replaces the agreed terms. Declining or withdrawing leaves them in force. Previous agreed terms stay in the conversation history.

### One "End this exchange" control: Abandon before agreement, Cancel after

- **Chose:** While Negotiating, the control is **Abandon negotiation** and the reason is optional. Once Agreed, it is **Cancel exchange** and a reason is required: Plans changed, No longer available, Couldn't agree on arrangements, or Other, with optional detail up to 300 characters. The counterparty sees the reason and detail in the exchange and in the alert. It uses M6's confirm-by-link pattern from decline, not a modal.
- **Over:** Separate pages, or a modal dialog.
- **Because:** One place to end an arrangement matches the existing decline pattern, and `US-021` requires a reason only after agreement.

### Conversation: plain text, contact details allowed, refresh-based

- **Chose:**
  - Messages are plain text, 1–2,000 characters, shown oldest first with the newest at the bottom.
  - Posting redirects back to the latest message.
  - Contact details are allowed. M6's request form already tells Seekers "Contact details are shared after acceptance."
  - Ended exchanges are read-only.
  - New messages raise one unseen "New messages from {name}" alert per exchange per recipient, refreshed rather than duplicated while unseen.
- **Over:** Live updates, which would need client script the app doesn't use. Also over filtering contact details.
- **Trade-off accepted:** A party sees a reply only when they reload or follow the alert.

### Navigation and Activity

- **Chose:** `/Exchanges` lists the Member's exchanges with active ones first. `/Exchanges/{id}` is the exchange page, visible to its two parties only. An "Exchanges" nav link sits beside "Requests". The accepted request links to its exchange. A new Activity target `Exchange` opens the exchange page.

### Suspension or listing removal closes the exchange

- **Chose:** If either party is suspended, or the listing is moderation-removed, soft-removed or suspension-hidden, an active exchange closes as "no longer active". The hold is released, the conversation becomes read-only, and the remaining party gets a neutral alert. Reinstatement doesn't reopen it. The suspension notifier closes exchanges immediately, and the app clock heals any miss and handles listing removal.
- **Over:** Freezing the exchange until reinstatement.
- **Because:** This matches M6 request closure and never leaves a counterparty waiting indefinitely.
- **Note:** A produce listing passing its spoil-by date doesn't close an agreed exchange. The parties agreed dates and can cancel.

### Moderator access to a reported conversation

- **Chose:**
  - A party can choose "Report this conversation" on the exchange page. It reuses `/Report` with the conversation kind, and the reported Member is the counterparty. Reports group by exchange.
  - On the Moderator's case page, the messages and terms history stay hidden until the Moderator, holding a current claim, chooses **Open conversation for investigation**. That writes a permanent `ModerationAudit` entry, and every later view of the content writes another.
  - "From that point" means visible from the moment of opening. It does not mean only messages sent after opening.
  - Conversation cases have the same Member outcomes as profile cases: dismiss, warn or escalate for suspension.
  - Parties are never told that a Moderator opened the conversation.
- **Because:** `US-043 AC2` requires both the gated reveal and the permanent record. `ModerationAudit` has no retention expiry today.

### Reviews

- **Chose:** A single rule permits reviews only on a Completed exchange, a state M8 introduces. M7 offers no review affordance on any exchange. M8 rechecks it with the real review form.

### Account deletion blockers

- **Chose:** Sharing exposes a Member's active exchanges (Negotiating or Agreed), each with the listing title, counterparty name and a link, for M2's eligibility contract. Open requests and ended exchanges don't block. Until M2 T-5 ships the deletion page, `US-009 AC2` is verified at the Sharing boundary only and stays open in traceability.

### Activity & audience policy

| Event | Recipient | Unseen on creation | Navigation target |
|---|---|---|---|
| Request accepted | Seeker | Yes | `/Exchanges/{id}` |
| You accepted a request | Sharer | No (receipt) | `/Exchanges/{id}` |
| New messages | Counterparty | Yes, one per exchange while unseen | `/Exchanges/{id}` |
| Terms proposed or change proposed | Counterparty | Yes | `/Exchanges/{id}` |
| Terms agreed or change accepted | Proposer | Yes | `/Exchanges/{id}` |
| Proposal declined | Proposer | Yes | `/Exchanges/{id}` |
| Negotiation abandoned | Counterparty | Yes | `/Exchanges/{id}` |
| Exchange cancelled, with reason | Counterparty | Yes | `/Exchanges/{id}` |
| Exchange no longer active | The party who wasn't suspended, or both parties on listing removal | Yes | `/Exchanges/{id}` |

Withdrawing a proposal sends no alert. It appears in the conversation. Closure alerts never mention suspension, moderation or a reason.

---

## 5. User Stories

### US-0062: Accept, negotiate or cancel an exchange

| Field | Value |
|---|---|
| **Story** | As a Member, I want to agree terms privately with the person I'm sharing with, or end the arrangement before handover, so that we both know what was promised and nobody is held to something that no longer works. |
| **Priority** | Must Have for M7 |
| **Status** | Planned |
| **Dependencies** | [M6](../06-request/story.md) requests, [M5](../05-moderate/story.md) suspension, moderation and audit, [M4](../04-verify/story.md) Activity, [M2](../02-account/story.md) deletion flow (for end-to-end AC-8 only). |

**Source coverage** · Maps all 10 criteria from [07-agree.md](../07-agree.md#acceptance-checklist).

| Original | US-0062 scenarios |
|---|---|
| US-014 AC2 | AC-1 |
| US-015 AC1 | AC-2 |
| US-015 AC2 | AC-3 |
| US-015 AC3 | AC-4 |
| US-015 AC4 | AC-5, AC-7 |
| US-021 AC1 | AC-6 |
| US-021 AC2 | AC-7 |
| US-009 AC2 | AC-8 |
| US-043 AC2 | AC-9 |
| US-019 AC2 | AC-7 |

Additional safeguards: AC-10 (hold), AC-11 (access and concurrency), AC-12 (suspension and removal), AC-13 (storage failure).

**Acceptance criteria**

#### Success

**AC-1 · Accept a request (US-014 AC2)**

```gherkin
Given Dara is reviewing Niamh's open request for "Ladder" and no exchange holds "Ladder"
When Dara chooses "Accept request" and confirms
Then the request becomes Accepted and an exchange between Dara and Niamh opens in state Negotiating
And Niamh receives an unseen "Dara accepted your request for Ladder" Activity alert that opens the exchange
And Dara lands on the exchange page and has a "You accepted Niamh's request for Ladder" receipt in Activity
And "Ladder" no longer appears in discovery and its owner sees it as "Held for an exchange" on My listings
And the request page links to the exchange for both parties
```

**AC-2 · Private conversation with messages and proposals (US-015 AC1)**

```gherkin
Given the exchange between Dara and Niamh is Negotiating
When either of them opens /Exchanges/{id}
Then they see the listing title, the counterparty's profile name, the conversation and a terms panel
And either can send a message of 1 to 2,000 characters, which the other sees on their next page load
And either can submit a terms proposal pre-filled from the request's dates
And the counterparty receives one unseen "New messages from <name>" alert per exchange until they open it
And a Member who is not a party gets 404 for the exchange and its actions
```

**AC-3 · Agree terms (US-015 AC2)**

```gherkin
Given Niamh proposed "Handover on 20 Dec 2026, Return by 21 Dec 2026, In return: a dozen eggs"
When Dara accepts that proposal
Then the exchange becomes Agreed with those terms recorded against it
And both parties see "Agreed terms" with each field, who proposed them and when they were agreed
And Niamh receives an unseen "Dara agreed the terms for Ladder" alert
And for a produce listing of "5 kg" the quantity must be more than 0 and no more than 5 kg, and items require a Return by date on or after handover
```

**AC-4 · Changes to agreed terms need acceptance (US-015 AC3)**

```gherkin
Given the agreed terms say Return by 21 Dec 2026
When Dara proposes a change to Return by 23 Dec 2026
Then both parties still see Return by 21 Dec 2026 under "Agreed terms"
And both see "Proposed change: Return by 21 Dec → 23 Dec" pending Niamh's answer
And only Niamh can accept or decline it, and Dara can withdraw it
And when Niamh declines it, or Dara withdraws it, the agreed terms stay 21 Dec
And when Niamh accepts it, the agreed terms become 23 Dec and the earlier terms remain in the conversation history
```

**AC-5 · Abandon a negotiation (US-015 AC4)**

```gherkin
Given the exchange is Negotiating with no agreed terms
When Niamh chooses "Abandon negotiation" and confirms, with or without a reason
Then the exchange becomes Abandoned and read-only for both parties
And Dara receives an unseen "Niamh ended the negotiation for Ladder" alert
And "Ladder" is released from the hold
And no review can be left by either party
```

**AC-6 · Cancel agreed terms with a reason (US-021 AC1)**

```gherkin
Given the exchange is Agreed and handover has not been confirmed
When Niamh chooses "Cancel exchange", selects "Plans changed", adds "Job postponed" and confirms
Then the exchange becomes Cancelled and read-only
And Dara receives an unseen "Niamh cancelled the exchange for Ladder: Plans changed" alert and sees the detail on the exchange
And "Ladder" is released and appears in discovery again unless Dara has paused it
And cancelling without selecting a reason is refused with "Choose a reason for cancelling."
```

**AC-7 · No reviews before completion (US-021 AC2, US-019 AC2, US-015 AC4)**

```gherkin
Given an exchange is Negotiating, Agreed, Abandoned, Cancelled or Closed
When either party views it
Then no review option is offered
And the review eligibility rule refuses a review for every state except Completed
```

**AC-8 · Active exchanges block account deletion (US-009 AC2)**

```gherkin
Given Niamh has an Agreed exchange for "Ladder" with Dara and an Abandoned exchange for "Wheelbarrow"
When the deletion eligibility check asks Sharing for Niamh's outstanding obligations
Then it returns one blocker: "Exchange for Ladder with Dara", linked to the exchange
And Niamh's open requests and ended exchanges are not blockers
And when M2's deletion page is available, Niamh's deletion attempt is refused and shows that blocker
```

#### Domain failures

**AC-9 · Report a conversation and audited Moderator access (US-043 AC2)**

```gherkin
Given Niamh reports the conversation with Dara for "Harassment or abuse"
Then a moderation case for that conversation is queued with Dara as the reported Member
And when Aoife, a Moderator who is neither party, claims the case
Then the case shows the report but no conversation content
And when Aoife chooses "Open conversation for investigation"
Then the messages and terms history become visible to Aoife
And a permanent ModerationAudit entry records Aoife, the case, the exchange and the time
And every later view of the content records another entry
And a Moderator without a current claim, or who is a party, can't open it
And Dara and Niamh are not told that it was opened
And the case can be dismissed, warned or escalated like a profile case
```
- *Trigger:* report on a private conversation · *User sees:* report confirmation (Member), gated content (Moderator)
- *System does:* case with subject Conversation, audit on open and on each view · *Recovery:* normal case outcomes

**AC-10 · Held listing and other requests**

```gherkin
Given Ciara also has an open request on "Ladder" and Dara accepted Niamh's
Then Ciara's request stays Open, keeps its expiry and nudge, and shows "On hold: the Sharer is arranging this listing with someone else"
And Dara sees "Ladder is held for another exchange" instead of an Accept action on Ciara's request
And a new request on "Ladder" is refused with "This listing is no longer available"
And "Ladder" doesn't appear in search results
But anyone opening the "Ladder" details page, including a Visitor and both parties, sees it with "Held for an exchange" and no Request action
And when the agreed terms say Return by 21 Dec 2026, the notice reads "Expected back by 21 Dec 2026"
And while negotiating, or for produce, the notice gives no date
And a paused listing's details page still shows "This offer is no longer available"
And when Dara and Niamh's exchange ends, Dara can accept Ciara's request
```

**AC-11 · Access and concurrency**

```gherkin
Given the exchange rules
Then only the two parties can open an exchange or act on it, and everyone else gets 404
And only the Sharer can accept a request, and two concurrent acceptances on one listing open one exchange
And accepting an expired, declined or closed request is refused with the M6 message
And accepting a replaced or withdrawn proposal is refused with "This proposal was replaced. Check the latest terms."
And a party can't accept or decline their own proposal
And messages, proposals and responses on an ended exchange are refused with "This exchange has ended"
And a suspended Member is redirected to /Suspended and the workflow refuses their actions
```

**AC-12 · Suspension or listing removal ends the exchange**

```gherkin
Given Dara and Niamh's exchange is Negotiating or Agreed
When Dara is suspended, or "Ladder" is moderation-removed, soft-removed or hidden by suspension
Then the exchange becomes Closed and read-only and the hold is released
And Niamh receives "Your exchange for Ladder is no longer active"
And when Niamh is suspended instead, Dara receives "Your exchange for Ladder is no longer active"
And no alert mentions suspension, moderation or a reason
And the suspension notifier and the clock together close each exchange exactly once
```

#### Exceptional failures

**AC-13 · Storage failure**

```gherkin
Given the database is unavailable
When a party accepts a request, sends a message, proposes, accepts, declines or withdraws a proposal, abandons or cancels
Then they see "We couldn't save that. Try again." with a retry and their input kept
And no partial exchange, message, terms change, state change or alert is stored
And when the exchange clock fails, the error is logged and the next run sends no duplicate alerts
```

**Edge cases addressed:**
- Double acceptance resolves to one exchange through a filtered unique index on active exchanges per listing and the request version.
- A counter-proposal submitted while the counterparty is accepting the previous one resolves to one outcome through the exchange version and the one-pending-proposal index.
- The suspension notifier and the clock both close exchanges idempotently under a row lock.

**Non-functional notes:**
- **Accessibility:** states, the hold and proposed changes use text labels, not colour alone. The conversation is an ordered list with author and time for each message. Every control is a server-rendered link or button reachable by keyboard.
- **Privacy:** exchange pages show profile names only. Contact details typed into messages stay in the conversation. Moderator access is audited per view.
- **Attribution:** party names render through one helper, so M2 erasure can show "Former member".

---

## 6. Gaps

| Item | Assumption / evidence needed | Affected task | Blocks? |
|---|---|---|---|
| M2 eligibility contract | M2 T-3 defines the contract. M7 supplies a Sharing query that it wraps | T-6 | No. AC-8 stays open until M2 T-5 |
| Closure-pending interlock | M2's plan asks for an interlock before the first accepted exchange. Acceptance should refuse a Member whose closure is pending once M2 T-4 adds that state | Observation for US-0057 | No |
| Former-member attribution | Party names fall back to "Former member" when the profile is gone. Rechecked after M2 erasure | T-1 | No |
| Stalled negotiations | No timeout. Either party can abandon | Observation | No |
| Spoil-by during an agreed exchange | Doesn't close the exchange. Parties can cancel | T-4 | No |
| Listing deletion | The member app offers no listing deletion. A future delete must respect holds | Observation | No |

---

## 7. Revision history

| Date | Change | Reason | ACs | Revision | Plan impact |
|---|---|---|---|---|---|
| 2026-12-16 | Created from the M7 checklist with the agreed decisions: hold on accept, dates-and-in-return terms, close on suspension, supply deletion blockers | Initial planning | AC-1–AC-13 | 1 | Planned |
| 2026-12-16 | Default "block deletion of a held listing" replaced by an observation, since the member app has no listing deletion | Scan correction before saving | None | 1 (editorial) | None |
| 2026-12-16 | A held listing's details page stays visible to everyone with a "Held for an exchange" notice and the agreed return-by date when there is one, instead of returning 404. Accepting a paused listing is allowed | User decision during T-1 Scenario Review | AC-10 | 2 | T-1 re-planned: details page and M7-2 rows. Other tasks unaffected |

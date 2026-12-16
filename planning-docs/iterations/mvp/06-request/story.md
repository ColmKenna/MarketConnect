---
id: US-0061
slug: 06-request
title: Request a listing and manage expiry
status: Planned
requirements_revision: 1
actor: member
other_actors: [visitor]
bounded_context: sharing
touches: [identity-access]
source_ref: [US-003, US-013, US-014, US-008, US-016]
created: 2026-12-16
updated: 2026-12-16
---

# Request a listing and manage expiry: UX & User Stories

**Generated:** 16 December 2026 · **Bounded context:** Sharing with Identity & Access
**Primary user:** Member as Seeker and Sharer · **Scope:** Join at the point of requesting, submit a request with timing and an expiry window, let the Sharer assess or decline it, nudge and expire unanswered requests, keep expiring alerts prominent, alert Seekers to material listing edits and close requests whose listing or counterparty goes away.

[M6 checklist](../06-request.md) · [Original requirements](../../00-mvp.md) · [Shared checks](../README.md#shared-checks) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)

---

## 1. Bounded Context & Scope

### Bounded context

- **Domain area:** Sharing. It owns listings, profiles, Activity alerts, suspension state and now listing requests.
- **Ubiquitous language:**
  - **Request** — A Seeker's ask for one listing, carrying a purpose, proposed timing and an expiry time. At most one open request per Seeker per listing.
  - **Open / Declined / Expired / Closed** — Request states. *Closed* means the listing or a party became unavailable. *Accepted* is reserved for M7.
  - **Expiry window** — The Seeker-chosen lifetime of an open request: 3, 7 (default), 14 or 30 days.
  - **Nudge** — A time-critical Activity alert sent to the Seeker when 24 hours remain. *Keep open* extends the expiry by seven days.
  - **Material change** — A saved edit to a listing's title, description, pickup area, photographs, quantity, unit or spoil-by date.
  - **Join prompt** — The explanation a Visitor sees when trying to request, describing what an account unlocks.
- **Upstream contexts:** Identity & Access supplies registration, email confirmation and the member OIDC session. M5 supplies `SharingProfile.Suspended`, the `/Suspended` restriction and `ICounterpartySuspensionNotifier`.
- **Downstream contexts:** M7 accepts requests and opens the private exchange. M9 blocks requests while a loan is overdue. M2 erasure must close and anonymise requests.
- **Terms that mean something different elsewhere:** *Closed* request is not a closed moderation case. *Expiry* of a request is not produce spoil-by expiry.

### Scope

- **In scope:**
  - A Visitor join prompt with return to the request form after sign-in or registration in the same browser, and return to the filtered search on *Not now* or abandonment (`US-003 AC1–AC2`).
  - Submitting a request with purpose, timing and expiry window. The Sharer is alerted and both parties see it in Activity and `/Requests` (`US-013 AC1, AC3, AC4`).
  - The weekly nudge and seven-day extension (`US-013 AC5`).
  - Sharer review with trust signals and distance, and decline (`US-014 AC1, AC3`).
  - Automatic expiry (`US-014 AC4`).
  - Pinned time-critical alerts in Activity (`US-008 AC4`).
  - Material-change alerts to Seekers with open requests (`US-016 AC2`).
  - Closing open requests when their listing becomes unavailable or a party is suspended, implementing M5's counterparty hook.
- **Out of scope:**
  - Accepting a request and the private conversation (`US-014 AC2`, `US-015` → M7).
  - Blocking requests while a loan is overdue (`US-013 AC2` → M9). M6 provides an eligibility seam that always passes.
  - Seeker withdrawal, email or push notifications, vouch creation and ratings (shown as "No vouches yet" and "No ratings yet").
- **Assumptions:**
  - M5 (`US-0060`) is merged on local `main` at `60c05fe`.
  - The nudge lead time is 24 hours, matching the loan reminder default in `Q24`. Extensions are unlimited.
  - Return after registration works in the same browser only. Confirming email on another device lands on the sharing home.

---

## 2. Personas

### Niamh, Member (Seeker)

- **Context on arrival:** Searching for a ladder near Ballina, often signed out on first visit.
- **Goal:** "Let me ask for this without losing my search, tell me when the Sharer answers, and don't let my request quietly die."
- **Pain points:** Losing filters after a sign-up detour. Requests that vanish without explanation.

### Dara, Member (Sharer)

- **Context on arrival:** Receives an Activity alert for a new request against a listing.
- **Goal:** "Show me enough about the person asking to decide, let me say no cleanly, and keep the listing open for others."
- **Pain points:** Requests from people with no visible trust signals. Stale requests piling up.

### Maeve, Visitor

- **Context on arrival:** No account, browsing filtered results.
- **Goal:** "Tell me why I need an account and let me back out without starting over."

---

## 3. Flow Sketch

```mermaid
flowchart TD
    Search["Discover results (locality, radius, kind, keyword)"] --> Listing["Listing details"]
    Listing --> Ask["Select 'Request this listing'"]
    Ask --> SignedIn{"Signed-in Member?"}
    SignedIn -->|"No"| Join["Join prompt: what an account unlocks"]
    Join -->|"Not now or abandon sign-up"| Search
    Join -->|"Create account or sign in"| Identity["Identity host: register, confirm email, sign in"]
    Identity -->|"Same browser"| Form
    SignedIn -->|"Yes"| Eligible{"Eligible? Active, not owner, no open request"}
    Eligible -->|"No"| Explain["Explain why, link to existing request"]
    Eligible -->|"Yes"| Form["Request form: purpose, timing, expiry window"]
    Form --> Submit["Submit"]
    Submit --> Avail{"Listing still available and unchanged?"}
    Avail -->|"Unavailable"| Gone["'No longer available', no request created"]
    Avail -->|"Changed"| Form
    Avail -->|"Yes"| Open["Request open, Sharer alerted, Seeker sees it in Activity"]
    Open --> Review["Sharer reviews: trust, reputation, vouches, distance"]
    Review -->|"Decline"| Declined["Declined, Seeker alerted, listing stays available"]
    Review -->|"Accept"| Later["Accept arrives in M7"]
    Open -->|"24 hours left"| Nudge["Pinned 'expiring' alert for Seeker"]
    Nudge -->|"Keep open"| Open
    Nudge -->|"No action"| Expired["Expired, Seeker alerted"]
    Open -->|"Listing edited materially"| Changed["Seekers with open requests alerted"]
    Changed --> Open
    Open -->|"Listing removed or party suspended"| Closed["Closed, other party alerted"]
```

### Interaction sequence

```mermaid
sequenceDiagram
    participant V as Visitor or Seeker browser
    participant App as MarketConnect.App
    participant Id as MarketConnect.Admin identity host
    participant Flow as RequestWorkflow (proposed)
    participant Db as MarketConnectDb
    participant Clock as RequestClock (proposed)
    participant S as Sharer browser
    V->>App: GET Join page (anonymous) from listing details
    alt Create an account
        App-->>V: Set protected return cookie, redirect to Register
        V->>Id: Register, confirm email, sign in (OIDC)
        Id-->>App: OIDC callback to home
        App-->>V: Redirect to stored request form, cookie cleared
    else Sign in or already a Member
        V->>App: GET request form (authorized folder)
        App-->>V: OIDC challenge returns to the request form
    end
    V->>App: POST request (purpose, timing, window, listing version)
    App->>Flow: Submit for seeker and listing
    Flow->>Db: Lock listing row, check visibility, owner, suspension, open request
    alt Unavailable, changed or ineligible
        Flow-->>App: Rejection reason
        App-->>V: Message, input kept, nothing created
    else Eligible
        Flow->>Db: Insert ListingRequest and both ActivityEntry rows in one transaction
        App-->>V: Redirect to request detail
    end
    S->>App: GET request detail
    App->>Flow: Load for a party (Sharer or Seeker only, otherwise 404)
    App-->>S: Seeker trust summary, distance, decline action
    S->>App: POST decline
    App->>Flow: Decline with request version
    Flow->>Db: State Declined, alert Seeker
    loop Every minute
        Clock->>Flow: Sweep at current time
        Flow->>Db: Nudge at 24h left, expire overdue, close unavailable, alert once each
    end
```

---

## 4. Design Decisions

### Return cookie in the member app vs. a return URL threaded through registration

- **Chose:** The member app writes a data-protected, 24-hour `__Host-` cookie holding the request form path and the search `back` URL before sending a Visitor to registration. When an OIDC sign-in completes with the default home redirect, the app redirects once to the stored path and clears the cookie.
- **Over:** Passing `returnUrl` through `Register`, the confirmation email and `ConfirmEmail` on the identity host.
- **Because:** `MemberLogin.cshtml` and `ConfirmEmail.cshtml` currently drop any return path. A cookie keeps registration tokens and email content unchanged and avoids an open-redirect surface on the identity host.
- **Trade-off accepted:** Confirming email on a different device lands on the sharing home.

### Anonymous Join page vs. an anonymous request form

- **Chose:** Listing details links a Visitor to an anonymous `/Join` page and a Member to `/Listings/Request/{id}`, which stays inside the existing `AuthorizeFolder("/")` convention. A Visitor who opens the form URL directly gets the standard OIDC challenge and returns to it.
- **Over:** One anonymous page that shows the prompt or the form depending on the session.
- **Because:** Request submission keeps the folder-wide authorization instead of a hand-written check inside an anonymous page. The experience is the same: the prompt for Visitors, the form after sign-in.
- **Trade-off accepted:** Two pages instead of one.

### Structured timing vs. free text

- **Chose:** A required *From* date (today up to 90 days ahead, Irish calendar) and an optional *Until* date on or after it, labelled *Return by* for items and *Collect by* for produce.
- **Over:** A free-text timing field.
- **Because:** M7 terms and M9 loan dates can build on real dates, and validation is possible.
- **Trade-off accepted:** Slightly slower to fill in than a sentence.

### Fixed expiry choices, 24-hour nudge, unlimited extensions

- **Chose:** 3, 7 (default), 14 or 30 days. The Seeker is nudged once per cycle when 24 hours remain. *Keep open* adds seven days to the current expiry and starts a new cycle.
- **Over:** A free numeric window, or a maximum request lifetime.
- **Because:** Recognition over recall for the window. Each extension is an explicit Seeker action, so unlimited extension doesn't leave silent stale requests.
- **Trade-off accepted:** A persistent Seeker can keep a request open indefinitely while the Sharer ignores it. The Sharer can always decline.

### Condition-driven pinned alerts vs. the `Seen` flag

- **Chose:** A "Needs attention" block at the top of `/Activity`, computed from open requests with 24 hours or less remaining, labelled in text ("Expires in 23 hours") with a *Keep open* action.
- **Over:** Styling unseen alerts differently.
- **Because:** `US-008 AC4` and the shared check require prominence until the condition is resolved. Opening Activity marks entries seen, so `Seen` can't drive it.
- **Trade-off accepted:** Activity runs one extra query.

### Close requests automatically when a listing or party goes away

- **Chose:** Open requests close when their listing is removed, soft-removed, hidden by suspension, expired or deleted, or when either party is suspended. The other party gets a neutral "no longer active" alert. The `RequestClock` sweep is the source of truth. A suspension also closes requests immediately through an `ICounterpartySuspensionNotifier` implementation registered in `MarketConnect.Admin`.
- **Over:** Leaving requests to expire.
- **Because:** Requests against hidden listings mislead both parties, and M5 left the hook for this. A paused listing keeps its requests: the Sharer can still decline them.
- **Trade-off accepted:** Closures after moderation removal can lag by up to a minute.

### Activity & audience policy

| Event | Recipient | Unseen on creation | Navigation target |
|---|---|---|---|
| Request sent | Seeker | No (receipt) | `/Requests/Details/{id}` |
| New request | Sharer | Yes | `/Requests/Details/{id}` |
| Request declined | Seeker | Yes | `/Requests/Details/{id}` |
| Request expiring (nudge) | Seeker | Yes, and pinned until resolved | `/Requests/Details/{id}` |
| Request expired | Seeker | Yes | `/Requests/Details/{id}` |
| Listing changed | Seekers with open requests | Yes | `/Requests/Details/{id}` |
| Request no longer active | The party who wasn't suspended, or the Seeker for an unavailable listing | Yes | `/Requests/Details/{id}` |

Summaries never mention suspension, moderation, reasons or private account details.

---

## 5. User Stories

### US-0061: Request a listing and manage expiry

| Field | Value |
|---|---|
| **Story** | As a Member, I want to ask for a listing and have the Sharer assess or decline my request, so that I can arrange to use it without requests hanging open forever. |
| **Priority** | Must Have for M6 |
| **Status** | Planned |
| **Dependencies** | [M1](../01-join/story.md) registration and session, [M3](../03-discover/story.md) listings and discovery, [M4](../04-verify/story.md) trust and Activity, [M5](../05-moderate/story.md) suspension, listing visibility and Activity targets. |

**Source coverage** · Maps all 11 criteria from [06-request.md](../06-request.md#acceptance-checklist).

| Original | US-0061 scenarios |
|---|---|
| US-003 AC1 | AC-1 |
| US-003 AC2 | AC-2 |
| US-013 AC1 | AC-3 |
| US-013 AC3 | AC-11 |
| US-013 AC4 | AC-4 |
| US-013 AC5 | AC-5 |
| US-014 AC1 | AC-6 |
| US-014 AC3 | AC-7 |
| US-014 AC4 | AC-8 |
| US-008 AC4 | AC-9 |
| US-016 AC2 | AC-10 |

Additional safeguards: AC-12 (access), AC-13 (closure and the M5 suspension hook), AC-14 (storage failure).

**Acceptance criteria**

#### Success

**AC-1 · Join prompt and return to the request (US-003 AC1)**

```gherkin
Given Maeve is signed out and viewing Dara's "Ladder" listing reached from a search for Ballina, 25 km, Items, "ladder"
When Maeve selects "Request this listing"
Then Maeve sees a join prompt explaining that an account lets them request listings, receive Activity alerts and see Member distance and verification details
And it offers "Create an account", "Sign in" and "Not now"
And when Maeve creates an account, confirms the email and signs in in the same browser, Maeve lands on the request form for "Ladder"
And an existing Member who chooses "Sign in" also lands on that request form
```

**AC-2 · Not now or abandoning sign-up keeps the search (US-003 AC2)**

```gherkin
Given Maeve reached the join prompt from results for Ballina, 25 km, Items, "ladder", results page 2
When Maeve selects "Not now", or "Back to browsing" on the identity sign-in or registration page
Then Maeve returns to those results with the same locality, radius, kind, keyword and page
And a missing or non-local back address falls back to Discover
```

**AC-3 · Submit a request (US-013 AC1)**

```gherkin
Given Niamh is an active Member viewing Dara's available "Ladder" listing and has no overdue loans
When Niamh submits the purpose "Clearing gutters on a bungalow", From 20 Dec 2026 and Return by 21 Dec 2026
Then a request is created in state Open
And Dara receives an unseen "New request" Activity alert that opens the request
And Niamh's Activity shows a "Request sent" entry and the request appears under Sent in /Requests
And the request appears under Received in Dara's /Requests and as an open-request count on My listings
```

**AC-4 · Custom expiry window (US-013 AC4)**

```gherkin
Given Niamh is composing a request
When Niamh chooses a 14-day expiry window instead of the 7-day default
Then the request expires 14 days after submission
And both Niamh and Dara see the expiry date and time on the request
And only 3, 7, 14 or 30 days are accepted
```

**AC-5 · Weekly nudge and extension (US-013 AC5)**

```gherkin
Given Niamh's open request expires at 09:00 on 27 Dec 2026
When the time reaches 09:00 on 26 Dec 2026
Then Niamh receives one unseen "Request expiring" Activity alert
And when Niamh selects "Keep open", the expiry moves to 09:00 on 3 Jan 2027 and a new nudge cycle begins
And "Keep open" is not offered or accepted more than 24 hours before expiry, or by anyone but the Seeker
```

**AC-6 · Sharer reviews the request (US-014 AC1)**

```gherkin
Given Dara opens Niamh's request against "Ladder"
Then Dara sees Niamh's profile name, dated verification status, "No ratings yet", "No vouches yet" and the approximate distance between their residential localities
And Dara sees the purpose, timing and expiry
And when either residential locality is missing, distance shows as unavailable
And Niamh's full name, email address and exact address are never shown
```

**AC-7 · Decline (US-014 AC3)**

```gherkin
Given Dara is reviewing Niamh's open request
When Dara confirms "Decline request"
Then the request becomes Declined and Niamh receives a neutral "Request declined" alert
And "Ladder" remains discoverable and other open requests on it are unchanged
```

**AC-8 · Automatic expiry (US-014 AC4)**

```gherkin
Given Niamh's request is open with no response and its expiry time passes
When the request clock next runs
Then the request becomes Expired and Niamh receives exactly one "Request expired" alert
And a decline or "Keep open" submitted after the expiry time is rejected with "This request has already expired"
```

**AC-9 · Expiring alerts stay prominent (US-008 AC4)**

```gherkin
Given Niamh has an open request with 24 hours or less remaining
When Niamh opens Activity
Then a "Needs attention" block at the top lists it with a text label such as "Expires in 23 hours" and a "Keep open" action
And it remains after the alert is marked seen
And it disappears only when Niamh extends the request or it is declined, expired or closed
```

**AC-10 · Material change alerts (US-016 AC2)**

```gherkin
Given Niamh and Ciara have open requests on "Ladder" and Eoin's request on it is declined
When Dara saves a change to the pickup area and photographs
Then Niamh and Ciara each receive one alert naming the changed fields ("pickup area, photographs")
And Eoin receives no alert
And marking the listing unavailable or available sends no change alert
```

#### Domain failures

**AC-11 · Listing becomes unavailable or changes while composing (US-013 AC3)**

```gherkin
Given Niamh opened the request form for "Ladder"
When before Niamh submits, the listing is paused, expires, is removed or soft-removed, is hidden by suspension or is deleted
Then Niamh sees "This listing is no longer available" and no request is created
And when instead Dara saved an edit, Niamh sees "This listing was updated. Check the details and submit again." with the input kept
```
- *Trigger:* listing state or version differs at submit · *User sees:* message, input preserved where a retry is possible
- *System does:* the transaction creates no request and no alerts · *Recovery:* back to results, or resubmit

**AC-12 · Access to requests**

```gherkin
Given the request rules
Then a Visitor opening the request form is sent to sign in and cannot submit
And Dara is not offered and cannot submit a request on their own listing
And Niamh cannot hold two open requests on one listing, including two concurrent submissions
And a Member who is neither the Seeker nor the Sharer gets 404 for the request
And only the Sharer can decline and only the Seeker can keep a request open
And a suspended Member is redirected to /Suspended and the workflow rejects their submission
```
- *Trigger:* crafted URL, double-click, stale tab · *User sees:* sign-in, not found, or a link to the existing request
- *System does:* filtered unique index, party check on every read and action · *Recovery:* open the existing request

**AC-13 · Closure when a listing or party goes away**

```gherkin
Given Niamh has an open request on "Ladder"
When "Ladder" is removed, soft-removed, hidden by suspension, expires or is deleted, or Dara is suspended
Then the request becomes Closed and Niamh receives "Your request for Ladder is no longer active"
And when Niamh is suspended instead, Niamh's open requests close and each Sharer receives "A request for <title> is no longer active"
And no alert mentions suspension, moderation or a reason
And pausing "Ladder" leaves the request open
```

#### Exceptional failures

**AC-14 · Storage failure**

```gherkin
Given the database is unavailable
When Niamh submits a request, Dara declines one or Niamh keeps one open
Then they see "We couldn't save that. Try again." with a retry and their input kept
And no partial request, state change or alert is stored
And when the request clock fails, the error is logged and the next run sends no duplicate alerts
```

**Edge cases addressed:**
- Double-submit and concurrent decline/expiry resolve to one outcome through the filtered unique index and request version token.
- The suspension notifier and the sweep both close requests idempotently, so a notifier failure after suspension commits is healed by the next sweep.
- The return cookie only applies when sign-in finishes on the default home redirect, and is cleared after use, so a stale cookie can't hijack a later sign-in.

**Non-functional notes:**
- Accessibility: the pinned block and request states use text labels, not colour alone. The join prompt and request form are server-rendered and keyboard reachable.
- Privacy: purpose text rejects email addresses and phone numbers using the `OfferEditor` contact pattern. No private account fields appear on request pages.

---

## 6. Gaps

| Item | Assumption / evidence needed | Affected task | Blocks? |
|---|---|---|---|
| Cross-device email confirmation | Lands on the sharing home. Accepted trade-off | T-5 | No |
| Registration availability | `RegisterModel.RegistrationEnabled` is Development or Testing only, so AC-1's registration path is verified in the E2E environment | T-5, T-6 | No |
| Overdue loans | Eligibility seam returns false until M9 | T-1 | No |
| Account erasure | M2 erasure must close and anonymise requests. Recorded for US-0057, not changed here | Observation | No |

---

## 7. Revision history

| Date | Change | Reason | ACs | Revision | Plan impact |
|---|---|---|---|---|---|
| 2026-12-16 | Created from the M6 checklist with the agreed recommendations | Initial planning | AC-1–AC-14 | 1 | Planned |
| 2026-12-16 | Join prompt moved to an anonymous `/Join` page while the request form stays under folder authorization | Decomposition review: keeps submission behind existing authorization, same experience | AC-1, AC-12 | 1 (editorial) | None |

---
id: US-0056
slug: 01-join
title: Join MarketConnect and control my sharing profile
status: Planned
requirements_revision: 1
actor: visitor
other_actors: [member]
bounded_context: identity-access
touches: [sharing]
source_ref: [US-051, US-002, US-052, US-053, US-046, US-055]
created: 2026-12-14
updated: 2026-12-14
---

# Join MarketConnect: UX & User Stories

**Generated** 14 December 2026 · **Bounded context** Identity & Access with Sharing
**Primary user** Visitor becoming a Member · **Scope** Registration through first sign-in and profile privacy

## 1. Bounded Context & Scope

### Bounded context

**Identity & Access** owns credentials, consent, confirmation and sessions. **Sharing** consumes an authenticated identity and owns the Member’s profile and visibility. Staff review in M4 supplies a separate trust decision.

- **Visitor** — someone browsing without a member session.
- **Member** — a person with a sharing account. Protected access requires confirmed email and a valid session.
- **Email confirmed** — the account holder has proved access to the inbox.
- **Verified** — staff have approved identity or address evidence.
- **Profile name** — the name other people see, distinct from the private full name.
- **Private profile** — a limited signed-in view. Standard mode adds optional biography and photo when available.

### Scope

- **In scope** — one registration flow for [US-051 and US-002](../01-join.md), inbox and sign-in outcomes, protected navigation, first home, profile reads, privacy changes and sign-out.
- **Out of scope** — password reset implementation, role selection, directory search, biography/photo editing, contact collection, staff review, listings, exchanges and reviews.
- **Assumptions** — M1 uses a direct profile link for a second Member. M2 allows reset for unconfirmed accounts without confirming them. Before M2, email guidance can point to sign-in and explain recovery availability without a dead reset link. Full recovery remains open.
- **Visibility over time** — M3 public listing cards can show the profile name without opening a profile. M4 supplies verification changes, M6 checks request eligibility and M8 adds reviews. Private mode never hides these agreed public contributions.

## 2. Personas

### Visitor

- **Role and responsibility** — prospective neighbour registering with an email address they control.
- **Context on arrival** — may complete the email step on another device or return after a link expires.
- **Goal** — join once and control what neighbours learn about me.
- **Pain point** — uncertainty about whether an email check grants access or establishes trust.

### Member

- **Role and responsibility** — profile owner and reader of other neighbours’ profiles.
- **Context on arrival** — signed in, possibly returning to a saved link before any listings exist.
- **Goal** — recognise another participant and keep personal information private.
- **Pain point** — changing one preference could appear to expose contact details.

## 3. Flow Sketch

### Journey flow

```mermaid
flowchart TD
    V[Visitor] --> R[Register]
    R --> D{Valid details and consents?}
    D -->|No| R
    D -->|Yes| E[Same check email page]
    D -->|Save failed| X[Retry safely] --> R
    E --> A{Inbox instructions}
    A -->|New| C[Open confirmation link]
    A -->|Unconfirmed| O[Use original email] --> C
    A -->|Confirmed| M[Recovery guidance / M2 reset]
    C --> L{Link state}
    L -->|Valid| Y[Email confirmed]
    L -->|Used| U[Already confirmed]
    L -->|Expired or replaced| P[Request replacement with password]
    P -->|Correct and explicitly requested| N[Only newest link works] --> C
    P -->|Incorrect| P
    P -->|Forgot password| M
    M --> S[Sign in]
    Y --> S
    U --> S
    V -->|Protected destination| S
    S -->|Unconfirmed| P
    S -->|Invalid or locked| S
    S -->|Confirmed and authenticated| B{Profile ready?}
    B -->|Unavailable| T[Retry setup] --> B
    B -->|Yes| H[Sharing home or safe destination]
    H --> F[My profile] --> G[Save privacy preference]
    G -->|Failed| F
    H --> J[Another Member's limited profile]
    J -->|Attempted edit| K[Deny and audit]
    H -->|Sign out or session expired| S
```

### Interaction sequence

Proposed member interactions. Admin and App are existing hosts. Mail, the member client and profile storage behaviour are additions.

```mermaid
sequenceDiagram
    actor V as Visitor / Member
    participant A as MarketConnect.App
    participant I as MarketConnect.Admin (IdentityServer)
    participant D as IdentityDb
    participant E as Proposed mail delivery
    participant P as MarketConnectDb
    V->>A: Join
    A->>I: Open registration
    V->>I: Submit details and consents
    I->>D: Validate and resolve unique email
    alt New
        I->>D: Record consent, account, profile name seed and mail intent
        I->>E: Queue confirmation after commit
    else Existing
        I->>E: Reminder or recovery guidance without token rotation
    end
    I-->>V: Same check email response
    E-->>V: Deliver privately with retry
    V->>I: Open link
    alt Expired or replaced
        I-->>V: Offer replacement
        V->>I: Password and explicit resend
        I->>D: Only on valid proof rotate current generation
        I->>E: Send replacement only on success
    else Already used
        I-->>V: Already confirmed, sign in
    else Current
        I->>D: Confirm email only
        I-->>V: Sign in explicitly
    end
    V->>A: Open protected destination
    A->>I: Member sign-in challenge
    V->>I: Email and password
    alt Invalid, locked or unconfirmed
        I-->>V: Block access, offer resend only after proof
    else Confirmed and allowed
        I-->>A: Validated identity and scoped bootstrap data
        A->>P: Ensure one profile per subject
        alt Store unavailable
            A-->>V: Retry setup
        else Ready
            A-->>V: Home or authorized return
            V->>A: Read profile or save privacy
            A->>P: Limit fields by viewer, enforce owner on write
            alt Unauthorized write
                A->>P: Record permanent denial
                A-->>V: Access denied
            else Authorized
                A-->>V: Allowed fields or confirmed preference
            end
        end
    end
    V->>A: Sign out
    A->>I: End session in both hosts
    I-->>V: Login
```

## 4. Design Decisions

| Chose | Over | Because | Trade-off accepted |
|---|---|---|---|
| Editable first-name default with audience hint | Full name by default | A Visitor can pick a recognisable name before sharing | Some names need correction, so preserve edits |
| Neutral response and private inbox guidance | Public duplicate warning | Account membership stays private | Recovery requires inbox access |
| Reminder and password-protected replacement | Automatic reissue | Duplicate attempts leave the original link usable | Forgotten passwords depend on M2 |
| Explicit sign-in after confirmation | Automatic session | Opening mail on another device should confirm only the address | One extra step |
| Direct home with separate text labels for both statuses | Mandatory onboarding | New Members can participate before staff review | Home has limited content in M1 |
| Private by default with an owner control | One fixed visibility rule | Members decide whether future optional content appears | Explain why both modes look alike in M1 |

Use clear field labels, keyboard-accessible actions and status text independent of colour. Announce errors and pending saves. On mobile keep the visibility explanation beside the toggle. Avoid empty links to future features.

## 5. User Stories

### US-0056: Join and control my sharing profile

| Field | Value |
|---|---|
| **Story** | As a Visitor, I want to join as a Member and choose how neighbours see me so that I can participate without exposing my contact details. |
| **Priority** | Must Have |
| **Status** | Ready for M1 planning and delivery. Later evidence stays open. |
| **Dependencies** | Existing identity host, mail delivery, member sign-in and profile storage in this plan. See [shared checks](../README.md#shared-checks). |

**Acceptance criteria**

Source shorthand 051.1 means US-051 AC1 in the [M1 checklist](../01-join.md). These local IDs preserve all upstream references. The approved explicit sign-in replaces the immediate home redirect in US-052 AC1 for this journey. Password proof extends US-052 AC4. Original checklists remain unchanged.

*Scenario 1 · AC-1 · Register with a name I control (051.1)*

```gherkin
Given I open registration as a Visitor
When I enter Sarah Murphy as my full name
Then profile name starts as Sarah and explains who sees it
And I can change it to GardenSarah without later name edits overwriting my choice
And the form also offers email, password, password confirmation, the privacy notice and separate consent and 18+ controls
```

*Scenario 2 · AC-2 · Consent before creation (002.4, 002.5)*

```gherkin
Given I have otherwise valid details
When I omit either privacy consent or the 18+ assertion
Then the missing choice is identified in text and no account or email is created
And successful registration records explicit consent before account creation completes
```

*Scenario 3 · AC-3 · Correct mistakes (051.4, 051.5)*

```gherkin
Given I have entered GardenSarah and an email
When I submit fewer than eight characters, no digit, no special character or mismatched passwords
Then each applicable error appears beside its field and submission stops
And non-sensitive entries survive and passwords are never echoed
```

*Scenario 4 · AC-4 · Join once (051.2)*

```gherkin
Given sarah@example.test is unused and my details and consents are valid
When I submit registration
Then one unconfirmed account retains the chosen name for provisioning and a confirmation email is queued for that address
And the page says “Check your email for next steps” without starting a session
```

*Scenario 5 · AC-5 · Recover discreetly (051.3, 002.2)*

```gherkin
Given the email already belongs to an account
When I submit valid registration details again
Then I see the same response as a new applicant and the existing account is unchanged
And only the registered inbox gets recovery instructions if confirmed or a reminder to use the original link if unconfirmed
And a reminder leaves the original link valid
```

*Scenario 6 · AC-6 · Confirm on another device (052.1)*

```gherkin
Given I registered on a laptop and open a current link on my phone
When confirmation succeeds
Then I see “Your email address has been confirmed” and a Sign in action
And neither device gains a session from the link and staff verification stays unchanged
```

*Scenario 7 · AC-7 · Recover from a stale link (052.2, 052.3)*

```gherkin
Given I open a link older than 24 hours, a superseded link or a link already used successfully
When the service evaluates it
Then expired links explain expiry and superseded links explain they cannot be used, both offering replacement
And a successfully used link shows “Already confirmed” with Sign in
And none of these paths grants access
```

*Scenario 8 · AC-8 · Replace only after password proof (052.4, 053.4)*

```gherkin
Given my account is unconfirmed
When I try signing in or requesting a replacement
Then access stays blocked and only a correct password enables an explicit resend
And generating a replacement immediately invalidates all older links and only the newest link can confirm
And incorrect credentials give the generic sign-in error without sending mail
```

*Scenario 9 · AC-9 · Return after sign-in (053.1, 053.2, 046.1)*

```gherkin
Given I open another Member’s protected profile signed out
When I sign in with a confirmed email and correct password
Then I return to that profile subject to current permissions, otherwise normal sign-in lands on sharing home
And an unsafe destination falls back to home and unknown email and wrong password show the same error
```

*Scenario 10 · AC-10 · Limit failed attempts (053.3)*

```gherkin
Given my account has four consecutive failed sign-ins
When a fifth consecutive failure occurs
Then the account is locked for 15 minutes and one security notification goes to the registered address
And no session starts during lockout
```

*Scenario 11 · AC-11 · Expire both sessions (053.5, 055.2, 055.3)*

```gherkin
Given I sign in with or without Remember me
When I close the browser or return after 30 days of inactivity
Then without Remember me a fresh browser session requires sign-in after close
And remembered access lasts at most 30 days and either session expires after 30 inactive days
And the next protected interaction requires sign-in without silently replaying a change
```

*Scenario 12 · AC-12 · Leave safely (055.1)*

```gherkin
Given I am on any signed-in member page
When I select Sign out
Then I reach login and neither the previous app session nor identity session restores protected access
```

*Scenario 13 · AC-13 · Start sharing (002.1, 002.3)*

```gherkin
Given I confirmed my email and have never passed staff review
When I sign in for the first time and then return
Then I reach home without another form and have exactly one sharing profile named GardenSarah
And home welcomes me by name, shows Email confirmed and Identity not yet verified, explains participation is allowed and offers My profile and Sign out
And a second Member sees Not yet verified and email confirmation alone suffices for browsing in M3 and requesting in M6
```

*Scenario 14 · AC-14 · Separate owner and reader views (New)*

```gherkin
Given Sarah and Pat are signed in
When they each open Sarah’s profile
Then Sarah can see her full name, email, confirmation state, profile name and verification state
And Pat receives only profile name and verification state in M1, even by direct URL
And signed-out readers must sign in for either profile mode
```

*Scenario 15 · AC-15 · Control visibility (New)*

```gherkin
Given Sarah’s profile starts with Private profile on
When Sarah turns it off, reloads and later turns it back on
Then the saved state follows her between sessions and both modes explain what others see
And only standard mode permits future biography and photo, both allow active listings, reputation and reviews when available
And neither reveals full name, email, email confirmation, phone or exact address as account fields to other Members
```

*Scenario 16 · AC-16 · Protect another Member’s preference (046.2)*

```gherkin
Given Pat is signed in
When Pat submits a change targeting Sarah’s privacy preference
Then access is denied, neither preference changes and a permanent security audit entry records actor, action, target, time and denial without secrets
```

*Scenario 17 · AC-17 · Recover from interrupted registration (New)*

```gherkin
Given account storage or mail delivery is unavailable
When I submit or retry
Then a failed save offers a safe retry without claiming success and a queued delivery failure can be retried without a second account or rotating a valid link
And the public response reveals no account state
```

*Scenario 18 · AC-18 · Retry profile setup (New)*

```gherkin
Given my email is confirmed but sharing storage is unavailable on first sign-in
When I retry after service returns
Then the failure first shows a retry action without exposing private data and retry opens one private profile with my chosen name
```

*Scenario 19 · AC-19 · Avoid false saves (New)*

```gherkin
Given my profile is private
When saving standard mode fails before commit
Then I see that the change failed with a retry option and the saved profile stays private
```

**Edge cases addressed** — duplicate and delayed mail, reused links, forgotten passwords, cross-device sign-in, unsafe returns, concurrent provisioning, expired sessions, direct profile reads, forbidden writes and failed saves.

## 6. Requires Clarification

Requirements are approved. Implementation review must settle the mail transport and durable retry behaviour (T-2), identity handoff and session coordination (T-4–5), and the permanent audit store (T-7). See [gaps and evidence](implementation-plan.md#gaps-and-observations). No production provider is assumed.

## 7. Recommended Next Steps

**M4 extension, 2026-12-15** · [US-0059 AC-18–19](../04-verify/story.md#5-user-stories) adds registered name correction after joining. AC-13–15 retain their original scope. The display name stays independent and private account fields remain owner-only in Member views. This cross-reference preserves M1 revision 1.

1. Review the [task order and ownership](implementation-plan.md#tasks-and-order), starting with the registration form.
2. Run the two-Member demonstration and record [evidence](traceability.md) as work lands.
3. Recheck deferred behaviours in M2, M3, M4, M6 and M8 before closing the corresponding parent criteria.

**Revision history** — 2026-12-14 23:05 Dublin · Revision 1 · Approved unified journey, AC-1–19. Initial plan covers all criteria. US-0056 is the local planning identifier for this slice, not an additional MVP backlog item.

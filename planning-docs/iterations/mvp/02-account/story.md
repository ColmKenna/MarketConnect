---
id: US-0057
slug: 02-account
title: Recover or delete my MarketConnect account
status: Planned
requirements_revision: 1
actor: member
other_actors: [visitor]
bounded_context: identity-access
touches: [sharing]
source_ref: [US-054, US-009]
created: 2026-12-15
updated: 2026-12-15
---

# Recover or delete my account: UX & User Stories

**Generated** 15 December 2026 · **Bounded context** Identity & Access with Sharing
**Primary user** Member · **Scope** Regain access or leave permanently
[M2 checklist](../02-account.md) · [Plan](implementation-plan.md) · [Evidence](traceability.md)

## 1. Bounded Context & Scope

### Bounded context

Identity & Access owns the **account** (credentials and confirmation state), **session** (permission to act while signed in) and **reset link** (single-use permission to replace a password). **Closure** ends access immediately. **Erasure** removes identifying data after closure. Sharing supplies eligibility upstream and consumes closure downstream. Its **profile** is the public or private representation of a Member. Changing profile visibility leaves the account intact.

### Scope

- Include [US-054](../../00-mvp.md#us-054) and the agreed M2 portion of [US-009](../../00-mvp.md#us-009). Reuse [M1](../01-join/story.md) sign-in, lockout, confirmation and mail behaviours.
- Demonstrate deletion with no history. Verify real conversations and exchanges in M7, reviews in M8 and loans in M9. US-009 AC2 remains with M7 and later obligation owners. Add a check when claims exist.
- Exclude staff recovery, deactivation, commercial controls, new history screens and marketing preferences. No new role. Assume inbox access for self-service recovery.

## 2. Personas

### Member

A neighbour manages their own sharing account. They may arrive on a different device with only their email address. They want to regain access without contacting support. When leaving, they need to understand what becomes irreversible, when access stops and when erasure finishes.

### Visitor

Anyone can reach Forgot password before signing in. The page must help the person with inbox access without telling a visitor whether an address is registered.

## 3. Flow Sketch

### Journey flow

```mermaid
flowchart TD
    A[Member sign-in] --> B[Forgot password]
    B --> C[Submit email]
    C --> D[Same response for all addresses]
    D -->|Mail arrives| E{Link valid?}
    D -->|Delayed| B
    E -->|Expired or used| B
    E -->|Yes| F[Choose and repeat password]
    F -->|Invalid input| F
    F -->|Saved and sessions revoked| A
    G[Own profile] --> H[Account settings]
    H --> I[Review permanent deletion]
    I -->|Cancel| H
    I --> J[Prove current password and confirm]
    J -->|Expired session| A
    J -->|Wrong password| I
    J --> K{Eligible?}
    K -->|Unknown or unavailable| L[Keep account unchanged and offer retry]
    L --> I
    K -->|Blocked from M7| M[Show specific obligations]
    K -->|Yes| N[Close access and show signed-out receipt]
    N --> O[Erase personal data]
    O -->|Interrupted| P[Resume pending work]
    P --> O
    O -->|Complete| Q[Send confirmation to former address]
    Q -->|Delivery failed| R[Retry mail only]
    R --> Q
```

### Interaction sequence

Hosts and stores exist. Recovery, live session checks, closure messages and completion mail below are proposed. Admin owns the password prompt. The App never receives the password.

```mermaid
sequenceDiagram
    actor M as Member
    participant App as MarketConnect.App
    participant ID as MarketConnect.Admin
    participant DB as IdentityDb
    participant S as MarketConnectDb
    participant Mail as Transactional mail
    alt Recovery
        M->>ID: Submit email
        ID->>DB: Queue reset only for registered Member
        ID-->>M: Same acknowledgement for every address
        opt Eligible
            ID->>Mail: Deliver one-hour link
            Mail-->>M: Reset instructions
            M->>ID: Open link and submit new password
            ID->>DB: Recheck link and policy on submit
            alt Valid and unused
                ID->>DB: Commit password and revoke earlier sessions together
                ID-->>M: Start fresh member sign-in via App
                App->>ID: Check old ticket on next request
                ID-->>App: Reject stale session
            else Expired or consumed
                ID-->>M: Request another link
            else Invalid password
                ID-->>M: Show rules and allow correction
            end
        end
    else Permanent deletion
        M->>App: Open own account settings
        App->>ID: Start subject-bound confirmation
        M->>ID: Prove password and confirm
        ID->>App: Check eligibility for same Member
        App->>S: Check available obligations
        S-->>App: Eligibility result
        App-->>ID: Eligible, blocked or unknown
        alt Verified and eligible
            ID->>DB: Close access, revoke sessions and persist work
            ID-->>M: Signed-out receipt, erasure pending
            loop Until Sharing acknowledges
                ID->>App: Authenticated erasure request with operation ID
                App->>S: Erase or anonymise once
                App-->>ID: Acknowledge or retry later
            end
            ID->>DB: Finish identity cleanup and queue receipt
            ID->>Mail: Send after erasure, retry on failure
        else Denied or unavailable
            ID-->>M: No closure, explain next safe step
        end
    end
```

## 4. Design Decisions

| Decision | Alternative considered | Reason and trade-off |
|---|---|---|
| Show one acknowledgement | Tell people that an address is unknown | Protect membership privacy. A typo is harder to spot, so allow a fresh request and suggest checking the address and spam folder. |
| One-hour single-use link with a fresh sign-in | Sign in automatically | Supports cross-device recovery while keeping confirmation and lockout independent. Members enter the new password again. |
| Check all sessions on the next protected request | Wait for ordinary session expiry | Other devices lose access immediately. Already displayed pages may remain visible until the next request. |
| Dedicated account settings, current password and explicit final action | Delete directly from profile | Separate privacy changes from permanent departure. Provide a clear Cancel action and a recovery route for forgotten passwords. |
| Signed-out receipt followed by completion email | Keep the browser waiting for every store | The Member can leave while retries continue. Use “Your account is closed. We’ll email you when erasure is complete.” Reserve completion wording for the email. |

Keep consequences and the final action together. Use text as well as colour, label fields, focus the first error and announce pending or failed submissions. On a narrow screen keep Cancel distinct from Delete my account. Never require the original browser to open a reset link.

## 5. User Stories

### US-054 · Reset forgotten password

| Field | Value |
|---|---|
| Story | As a Member who has forgotten my password, I want a link in my inbox so that I can regain access myself. |
| Priority | Must Have |
| Status | Ready for M2 development |
| Dependencies | US-051, US-052, US-053 and M1 mail delivery |

*Scenario 1 · AC-1 · Request a link privately (US-054 AC1)*

```gherkin
Given I enter ada@example.test, an unknown address or a staff-only address
When I submit Forgot password
Then I always see “If this address belongs to a member, we’ll send a reset link.”
And only a registered Member receives a usable reset link, even if email confirmation is pending
```

*Scenario 2 · AC-2 · Choose a valid password (US-054 AC2)*

```gherkin
Given I open an unused link after 15 minutes
When I enter fewer than eight characters, omit an ASCII digit or special character, or the two entries differ
Then I see the relevant registration rule and both password fields clear
And I can correct the entries using the same link and submit a matching password such as river9!a
```

*Scenario 3 · AC-3 · End every old session (US-054 AC3)*

```gherkin
Given I have an ordinary browser session and a remembered session on another device
When I successfully reset my password
Then I reach fresh member sign-in and the old password fails
And neither earlier session can complete its next protected request or silently sign me back in, and the new password works for my confirmed account
```

*Scenario 4 · AC-4 · Replace an unusable link (US-054 AC4)*

```gherkin
Given a link is 61 minutes old, malformed or already consumed
When I open it or submit a form left open while it expired
Then I see an explanation and a way to request a new link
And the password is unchanged and only one of two simultaneous valid submissions can succeed
```

*Scenario 5 · AC-5 · Keep confirmation separate (M1 continuity)*

```gherkin
Given my registered email is still unconfirmed
When I reset my password and try to sign in
Then I still need email confirmation and can use M1’s resend journey with the new password
And reset alone creates no session and does not bypass an active sign-in lockout
```

*Scenario 6 · AC-6 · Recover from interruption (Recovery failure)*

```gherkin
Given the mail service is unavailable or a password save fails before commit
When I request a link or submit a valid password respectively
Then a queued message retries without exposing membership, or the failed save offers a safe retry
And a rolled-back save leaves the password, sessions and link intact
```

**Edge cases addressed** · Delayed mail, interrupted submissions, concurrent use, unconfirmed membership and remembered devices. A lost response after a possible commit should direct the Member to try sign-in or request another link.

### US-009 · Delete my account

| Field | Value |
|---|---|
| Story | As a Member leaving MarketConnect, I want to close my account and erase my personal information so that neighbours can no longer identify me through my account. |
| Priority | Must Have |
| Status | Ready for the M2 no-history journey. Historical verification remains open. |
| Dependencies | M1 authentication and profiles, transactional mail, later [shared checks](../README.md#shared-checks) |

*Scenario 7 · AC-7 · Leave permanently (US-009 AC1)*

```gherkin
Given I am signed in to my own confirmed account with no active exchanges, open claims or unreturned loans
When I review the consequences, prove my current password and confirm deletion
Then I am signed out, old sessions and reset links stop working and I see that erasure is pending
And erasure removes my personal data and anonymises retained contributions, even if I never created a profile
```

*Scenario 8 · AC-8 · Protect former identity (US-009 AC3)*

```gherkin
Given another Member has saved my profile link
When they open it after erasure or later see a retained contribution
Then the old profile is unavailable and retained history identifies me only as “Former member”
And no profile link, name or address identifies me in that attribution
```

*Scenario 9 · AC-9 · Confirm completed erasure (US-009 AC4)*

```gherkin
Given my deletion was accepted and the former address is available solely for the receipt
When erasure completes within the applicable statutory period
Then the service sends a transactional confirmation to my former address only after completion
And delivery failure retries the same receipt without reopening my account and successful delivery clears the temporary recipient
```

*Scenario 10 · AC-10 · Back out or fail proof (Deletion safeguard)*

```gherkin
Given I reach deletion from account settings
When I cancel, supply the wrong password, lose my session or attempt to confirm for another Member
Then cancellation returns to settings, incorrect proof permits a controlled retry, expiry requires fresh sign-in and a mismatched account is denied
And no deletion is queued and no other account details appear
```

*Scenario 11 · AC-11 · Distinguish refusal from pending work (Deletion failure)*

```gherkin
Given the eligibility check fails or Sharing stops after closure was accepted
When I submit the request again or the service restarts
Then before acceptance I can retry with the account unchanged, while after acceptance access stays closed and erasure resumes
And repeated submissions produce one operation and completion mail waits for all erasure steps
```

**Edge cases addressed** · No profile, repeated clicks, stale sessions, failure on either side of acceptance and delayed notification. A receipt must never depend on a working former sign-in.

## 6. Requires Clarification

- **Timing and retention** · The source gives no numeric statutory period. Obtain the approved deadline, treatment of audit records and temporary delivery retention before signing off T-3 and T-4 on real data. Use a test clock for local proof.
- **Delivery** · The observed worker is development-only. A production sender and operational retry owner are required for live delivery in T-2 and T-4. Local Mailpit demonstrations can proceed.
- **Shared checks** · No attributed history exists to verify in M2. Keep AC-8 open for the later screens. These checks do not block the no-history demonstration.

## 7. Recommended Next Steps

1. Prove revocation across both hosts before enabling password reset.
2. Prove repeatable erasure with disposable data before exposing deletion.
3. Exercise both journeys in two browsers and record the results against the [traceability matrix](traceability.md).

### Repository touch map

| Observed evidence from repository root | Proposed changes |
|---|---|
| MarketConnect.Admin/Pages/Account/MemberLogin.cshtml.cs, Register.cshtml.cs in the same folder | Add ForgotPassword, ResetPassword and DeleteAccount Razor Pages there. Preserve the member client return check and reuse registration rules. |
| MarketConnect.Admin/Registration/MemberAccess.cs, MemberClient.cs, RegistrationService.cs and RegistrationMailDelivery.cs | Add reset issuance, live session checks, closure coordination and mail kinds. Preserve staff paths and the existing confirmation lifetime. |
| MarketConnect.Admin/Data/ApplicationUser.cs and RegistrationMail.cs, MarketConnect.Admin/Program.cs | Persist revocation state, durable closure progress and temporary protected mail data. Inspect IdentityOperationalDb for grants. |
| MarketConnect.App/MemberAuthentication.cs, MemberTickets.cs, Pages/Profile.cshtml and SharingProfiles.cs | Check session freshness, add owner-only Account settings and handle authenticated Sharing requests. |
| MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.Domain/SharingProfile.cs and ProfileWriteDenial.cs | Resolve issuer and subject, remove profile data and sever identifying audit references. |
| MarketConnect.AppHost/AppHost.cs, scripts/Create-MigrationBundles.ps1 | Wire authenticated host communication and include schema changes in existing deployment paths. |
| MarketConnect.Admin.Tests/Account/RegistrationDeliveryTests.cs, MarketConnect.App.Tests/MemberTicketTests.cs, SharingProfileTests.cs and run-profile.cjs | Extend SQL, host and two-browser coverage. |

### Revision history

2026-12-15 10:27 local · Revision 1 · Confirmed M2 scope and experience for AC-1 through AC-11. Initial plan. No other story requirements changed.

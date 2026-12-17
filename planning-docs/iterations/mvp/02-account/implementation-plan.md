# US-0057 — Recover or delete an account — Implementation plan

**Story** [US-0057](story.md) · **planned_against_revision:** 1 · **Generated** 2026-12-15 10:29 local
**Scan** MarketConnect main `cb403629ce4d`. Rechecked the clean worktree after M1 landed. Refreshed all map sections because of project, identity, test and host changes since `438a5b3b73ba`. Static inspection only. Semantic index unavailable.

## Overall model pairing

Use human pairing for the five changes to authentication or erasure. No independent delegation is planned. Each increment needs its corresponding permission or data-loss check. If routine work is later separated, the matrix defaults for delegated implementation and test writing are Claude Sonnet 5.5 (`claude-sonnet-5-5`, medium), Codex CLI `gpt-6.2-sol` (medium) or Antigravity Gemini 4 Neon (Medium), medium. Source for all recommendations is the local Aspire Story Planner model matrix dated 2026-12-14. Check availability at execution.

| Harness | Implementation pairing | Effort | Test-writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

## Story and decisions

Deliver [seven source checks](../02-account.md) and four supporting scenarios. Identity & Access owns credential proof and durable closure. Sharing supplies eligibility and acknowledges profile cleanup. The signed-out receipt shows acceptance immediately. Completion mail follows erasure. This refines the checkpoint’s invalidation arrow into a live check on the next protected request and makes the worker independent of the browser. No changes to M1, later obligations or staff access.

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

## Solution context

| Observed evidence from repository root | Proposed changes |
|---|---|
| MarketConnect.Admin/Pages/Account/MemberLogin.cshtml.cs, Register.cshtml.cs in the same folder | Add ForgotPassword, ResetPassword and DeleteAccount Razor Pages there. Preserve the member client return check and reuse registration rules. |
| MarketConnect.Admin/Registration/MemberAccess.cs, MemberClient.cs, RegistrationService.cs and RegistrationMailDelivery.cs | Add reset issuance, live session checks, closure coordination and mail kinds. Preserve staff paths and the existing confirmation lifetime. |
| MarketConnect.Admin/Data/ApplicationUser.cs and RegistrationMail.cs, MarketConnect.Admin/Program.cs | Persist revocation state, durable closure progress and temporary protected mail data. Inspect IdentityOperationalDb for grants. |
| MarketConnect.App/MemberAuthentication.cs, MemberTickets.cs, Pages/Profile.cshtml and SharingProfiles.cs | Check session freshness, add owner-only Account settings and handle authenticated Sharing requests. |
| MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.Domain/SharingProfile.cs and ProfileWriteDenial.cs | Resolve issuer and subject, remove profile data and sever identifying audit references. |
| MarketConnect.AppHost/AppHost.cs, scripts/Create-MigrationBundles.ps1 | Wire authenticated host communication and include schema changes in existing deployment paths. |
| MarketConnect.Admin.Tests/Account/RegistrationDeliveryTests.cs, MarketConnect.App.Tests/MemberTicketTests.cs, SharingProfileTests.cs and run-profile.cjs | Extend SQL, host and two-browser coverage. |

**Observed constraints.** Admin validates the Identity security stamp on every request. App stores fixed-expiry tickets in local memory. Its member client uses code with PKCE, openid and sharing_profile. Login checks its authorization context. RegistrationService relies on Register for member password policy. RegistrationMail retains delivered rows. SharingProfiles.EnsureAsync can create a profile on a first visit. Explicitly exercise these boundaries.

**Proposed deployment.** Use server-authenticated, least-privilege calls between hosts. Keep credentials outside source. Do not expose an erasure API to browser tokens or give either host direct access to the other’s database. Agree caller identity, audience, timeout and retry rules in T-1. Avoid reciprocal Aspire startup waits. Verify additive migrations on empty and upgraded disposable databases before activating readers. Roll back by stopping new requests while preserving accepted work and revocations. Keep health checks, correlation IDs and redacted failure logs. Check URLs, telemetry and worker logs for leaked proof or recipient data.

## Test plan

Use existing M1 baselines before changing behaviour. In RegistrationDeliveryTests reuse NewUnconfirmedConfirmedAndStaffSubmissionsShareTheSameResponse, DeliveryRetriesTheSameIntentWithoutChangingTheAccount and ResendAndLoginShareOneLockoutAndSuccessfulProofResetsFailures. In App reuse MemberTicketTests.NeitherRenewalNorReplayExtendsASession and SharingProfileTests.DenialSurvivesReopeningAndAuditFailureNeverAllowsTheWrite. These cover M1 only. Add separate US-0057 suites to avoid inherited M1 traits. Use real SQL for locking and retries, HTTP for observable responses and isolated browser contexts for cookie boundaries.

| Row | Proposed suite | Level | AC traits |
|---|---|---|---|
| V1 | SessionFreshness | Admin + App integration and browser | AC-3 |
| V2 | MemberReset | Admin unit + SQL integration and App browser | AC-1, AC-2, AC-3, AC-4, AC-5, AC-6 |
| V3 | SharingErasure | App SQL integration | AC-7, AC-8, AC-11 |
| V4 | ClosureRecovery | Admin SQL integration + cross-host fault tests | AC-7, AC-8, AC-9, AC-11 |
| V5 | DeleteMyAccount | Admin + App integration and browser | AC-7, AC-9, AC-10, AC-11 |

### Verification for every package

Read repository instructions first. Establish the affected baseline. Run the following from the root with .NET 11 and Docker for disposable SQL Server and Mailpit. Run the browser commands from MarketConnect.App.Tests for browser rows after extending its runner. A zero-test filter supplies no evidence.

```powershell
dotnet build MarketConnect.slnx
dotnet test MarketConnect.Admin.Tests/MarketConnect.Admin.Tests.csproj --filter "Story=US-0057"
dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --filter "Story=US-0057"
dotnet test MarketConnect.slnx
Set-Location MarketConnect.App.Tests
npm ci
npm run install:browser
npm run test:e2e
```

## Tasks and order

T-1 unlocks T-2 and T-3. They can proceed in parallel with separate test files. Integrate both before releasing T-4 so reset and closure races are covered. T-5 exposes the completed workflow. Each package includes its migrations, host wiring, tests and a runnable demonstration. No standalone scenario tasks.

**Common handoff.** Pair on one task at a time. Review its numbered scenarios before test implementation. Stay within listed projects and necessary supporting tests. Keep planning files with the planner. Stop dependent work if the service trust model, retention decision or observed baseline contradicts the task. Report baseline failures separately. Verify with the commands above. Add xUnit Story US-0057 and individual AC traits for assertions actually covered. Reference US-0057 and T-n in any authorised commit following M1. Report changed files, results and residual gaps. Publication requires separate authorisation.

### T-1 — Reject every stale member session

**US-0057 · Covers** AC-3 · **Depends on** None. Shared prerequisite for T-2, T-4 and T-5.
**Ownership** Human Tight-Loop · **Tests** Scenario Review · **Complexity / confidence** L / Medium
**Rationale and review** Changing trust across two hosts affects every protected request. Review the service authentication and freshness contract before changing issuance.

**Read first and scope** · MarketConnect.Admin/Program.cs, Registration/MemberClient.cs and Data/ApplicationUser.cs, MarketConnect.App/MemberAuthentication.cs and MemberTickets.cs, MarketConnect.AppHost/AppHost.cs. Include both test projects and the application migration if needed.

**Acceptance in this package** · Prove the revocation part with a fixture. T-2 proves the complete journey.

- **AC-3** Given I have an ordinary browser session and a remembered session on another device, when I successfully reset my password, then I reach fresh member sign-in and the old password fails and neither earlier session can complete its next protected request or silently sign me back in, and the new password works for my confirmed account.

1. Propose a per-Member session version issued with the authenticated identity. Bind it at authentication time so a delayed callback cannot mint a fresh session from old proof. Confirm the issuer, subject, version and active state through an authenticated server-only check. Review the actual client grants and stored tokens. Invalidate applicable grants and Identity cookies as well as App tickets. Keep staff policies separate.
2. First characterise remembered and ordinary tickets. Deploy additive schema and issuer support before requiring the version in App. Verify the claim through the real member client. Reject old or missing versions on callback and every protected request, including writes. Deny protected work during a status outage with retry guidance. Do not rely on process memory, a stale positive cache or asynchronous logout alone. Demonstrate rotation with a fixture before T-2 consumes it.
3. **V1 · SessionFreshness · Admin + App integration and browser** — Rotate one of two Members’ versions with two active browsers. Both old sessions fail immediately, including a delayed callback and a second App instance. The other Member and a fresh sign-in work. Simulate an unavailable check and verify no protected write.

**Pairing and test review**

| Harness | Implementation pairing | Effort | Test-writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

### T-2 — Recover access from an emailed link

**US-0057 · Covers** AC-1, AC-2, AC-3, AC-4, AC-5, AC-6 · **Depends on** T-1 for revocation in the password transaction.
**Ownership** Human Tight-Loop · **Tests** Scenario Review · **Complexity / confidence** L / High
**Rationale and review** Password replacement and reset proof are security-sensitive. Review request parity, exact expiry and concurrent redemption before implementing tests.

**Read first and scope** · MarketConnect.Admin/Pages/Account/MemberLogin.cshtml, MemberLogin.cshtml.cs and Register.cshtml.cs, Registration/MemberAccess.cs, RegistrationService.cs and RegistrationMailDelivery.cs, Data/RegistrationMail.cs, MarketConnect.Admin.Tests/Account/RegistrationDeliveryTests.cs and MarketConnect.App.Tests/profile.e2e.cjs.

**Acceptance in this package** · Verify the named outcomes with dependencies. Cross-task criteria close only after all mapped evidence exists.

- **AC-1** Given I enter ada@example.test, an unknown address or a staff-only address, when I submit Forgot password, then I always see “If this address belongs to a member, we’ll send a reset link.” and only a registered Member receives a usable reset link, even if email confirmation is pending.
- **AC-2** Given I open an unused link after 15 minutes, when I enter fewer than eight characters, omit an ASCII digit or special character, or the two entries differ, then I see the relevant registration rule and both password fields clear and I can correct the entries using the same link and submit a matching password such as river9!a.
- **AC-3** Given I have an ordinary browser session and a remembered session on another device, when I successfully reset my password, then I reach fresh member sign-in and the old password fails and neither earlier session can complete its next protected request or silently sign me back in, and the new password works for my confirmed account.
- **AC-4** Given a link is 61 minutes old, malformed or already consumed, when I open it or submit a form left open while it expired, then I see an explanation and a way to request a new link and the password is unchanged and only one of two simultaneous valid submissions can succeed.
- **AC-5** Given my registered email is still unconfirmed, when I reset my password and try to sign in, then I still need email confirmation and can use M1’s resend journey with the new password and reset alone creates no session and does not bypass an active sign-in lockout.
- **AC-6** Given the mail service is unavailable or a password save fails before commit, when I request a link or submit a valid password respectively, then a queued message retries without exposing membership, or the failed save offers a safe retry and a rolled-back save leaves the password, sessions and link intact.

1. Propose ForgotPassword and ResetPassword pages plus a dedicated reset purpose and mail kind. Link from member sign-in and replace the member recovery email’s support-only guidance. Staff instructions stay unchanged. Use identical public status, body and navigation for all addresses, including queue failure. Limit repeated requests uniformly. Never log links or passwords.
2. Queue eligible requests durably. Check protected proof on GET without consuming it and recheck on POST inside the credential update. Use the same member validation as Register, including confirmation, without imposing additional staff rules. Commit replacement, revocation and invalidation of all older links atomically. Preserve confirmation state and existing lockout. Suppress stale queued links. On success start a fresh App challenge because MemberLogin requires a valid local member authorization context. Verify no open return or implicit sign-in.
3. **V2 · MemberReset · Admin unit + SQL integration and App browser** — Compare responses and queued mail for known, unknown, staff, closed and unconfirmed addresses. Test 59:59, 60:00 and 60:01 with a controlled clock, invalid input, two redemptions, rollback, SMTP retry and two devices. Assert unchanged confirmation, policy parity, old password failure, new sign-in and fresh resend.

**Pairing and test review**

| Harness | Implementation pairing | Effort | Test-writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

### T-3 — Erase an eligible sharing profile exactly once

**US-0057 · Covers** AC-7, AC-8, AC-11 · **Depends on** T-1 for the trusted host boundary. T-4 consumes this operation.
**Ownership** Human Tight-Loop · **Tests** Human-Authored · **Complexity / confidence** M / Medium
**Rationale and review** Irreversible profile removal and audit retention require a human decision about which links may survive. Agree the before-and-after data examples first.

**Read first and scope** · MarketConnect.App/SharingProfiles.cs, ProfilePrivacy.cs, ProfileDenialWriter.cs and Program.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.Domain/SharingProfile.cs and ProfileWriteDenial.cs, MarketConnect.App.Tests/SharingProfileTests.cs and AppHost wiring.

**Acceptance in this package** · Demonstrate the Sharing portion. T-4 and T-5 prove the complete journey.

- **AC-7** Given I am signed in to my own confirmed account with no active exchanges, open claims or unreturned loans, when I review the consequences, prove my current password and confirm deletion, then I am signed out, old sessions and reset links stop working and I see that erasure is pending and erasure removes my personal data and anonymises retained contributions, even if I never created a profile.
- **AC-8** Given another Member has saved my profile link, when they open it after erasure or later see a retained contribution, then the old profile is unavailable and retained history identifies me only as “Former member” and no profile link, name or address identifies me in that attribution.
- **AC-11** Given the eligibility check fails or Sharing stops after closure was accepted, when I submit the request again or the service restarts, then before acceptance I can retry with the account unchanged, while after acceptance access stays closed and erasure resumes and repeated submissions produce one operation and completion mail waits for all erasure steps.

1. Propose authenticated eligibility and erasure operations for Admin, keyed by trusted issuer, subject and operation ID. Reject a browser-supplied target or mismatched replay. A missing profile is valid. An unavailable store is unknown, never permission to proceed. No synthetic loans or exchanges. Require a binding eligibility check before future obligation creation can race closure.
2. Agree audit treatment for actor and target IDs. Inspect profile creation and denial writes for races. Deploy needed Sharing migration first. Commit removal, unlinking and a minimal duplicate-operation record together. Prevent a late profile write or first visit from recreating the record. Demonstrate an authenticated retry after a lost response and inspect the former public URL from another Member. Reserve the Former member projection for real history consumers.
3. **V3 · SharingErasure · App SQL integration** — Use two Members, both audit directions and an absent profile. Inspect stored rows and public reads after retry, concurrent provisioning and rollback. Prove unrelated data survives, no identifying link remains and an unavailable store cannot authorise closure. Recheck real attribution in M7–M9.

**Pairing and test review**

| Harness | Implementation pairing | Effort | Test-writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

### T-4 — Close access now and finish erasure after interruptions

**US-0057 · Covers** AC-7, AC-8, AC-9, AC-11 · **Depends on** T-2 for recovery races, T-1 session checks and T-3 Sharing acknowledgement.
**Ownership** Human Tight-Loop · **Tests** Human-Authored · **Complexity / confidence** L / Medium
**Rationale and review** Durable cross-store deletion is irreversible. A human must settle retention, deadlines and ambiguous delivery outcomes before real-data release.

**Read first and scope** · MarketConnect.Admin/Data/ApplicationUser.cs and RegistrationMail.cs, Registration/MemberAccess.cs, MemberClient.cs and RegistrationMailDelivery.cs, Program.cs, MarketConnect.AppHost/AppHost.cs, scripts/Create-MigrationBundles.ps1 and both test projects.

**Acceptance in this package** · Verify the named outcomes with dependencies. Cross-task criteria close only after all mapped evidence exists.

- **AC-7** Given I am signed in to my own confirmed account with no active exchanges, open claims or unreturned loans, when I review the consequences, prove my current password and confirm deletion, then I am signed out, old sessions and reset links stop working and I see that erasure is pending and erasure removes my personal data and anonymises retained contributions, even if I never created a profile.
- **AC-8** Given another Member has saved my profile link, when they open it after erasure or later see a retained contribution, then the old profile is unavailable and retained history identifies me only as “Former member” and no profile link, name or address identifies me in that attribution.
- **AC-9** Given my deletion was accepted and the former address is available solely for the receipt, when erasure completes within the applicable statutory period, then the service sends a transactional confirmation to my former address only after completion and delivery failure retries the same receipt without reopening my account and successful delivery clears the temporary recipient.
- **AC-11** Given the eligibility check fails or Sharing stops after closure was accepted, when I submit the request again or the service restarts, then before acceptance I can retry with the account unchanged, while after acceptance access stays closed and erasure resumes and repeated submissions produce one operation and completion mail waits for all erasure steps.

1. Propose a durable closure operation and worker owned by Admin. Require fresh subject-bound proof and positive eligibility. In one IdentityDb transaction close access, advance session state, suppress recovery and record pending work with a protected temporary recipient. Use a unique operation per closure. Before commit roll back on failure. After commit report pending and resume, never reopen. T-5 supplies the public entry.
2. Verify a fixture can drive the operation without publishing a bypass endpoint. Fence sign-in, reset, confirmation, duplicate registration and in-flight mail against closure. Retry authenticated Sharing cleanup to acknowledgement. Inventory identity, grants, consent, profile seeds, prior mail including delivered recipients, tokens and audit references. Purge or unlink under the approved rules. Atomically record completion and a single receipt intent only after required cleanup. Retry delivery separately with a stable message identifier, clear recipient on success and alert on stalled work before the agreed deadline. A lost SMTP acknowledgement can cause duplicate delivery. Never promise exactly-once transport.
3. **V4 · ClosureRecovery · Admin SQL integration + cross-host fault tests** — Interrupt each commit boundary, restart the worker and replay acknowledgements. Inspect both stores, grants, mail and redacted logs. Assert zero early receipts, one logical intent, correct former address, cleanup after send and no reset or reactivation. Include deadline and permanent delivery failure with a test clock.

**Pairing and test review**

| Harness | Implementation pairing | Effort | Test-writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

### T-5 — Let a Member confirm or cancel permanent deletion

**US-0057 · Covers** AC-7, AC-9, AC-10, AC-11 · **Depends on** T-4 durable acceptance and T-1 to T-3 via T-4.
**Ownership** Human Tight-Loop · **Tests** Scenario Review · **Complexity / confidence** M / High
**Rationale and review** Fresh password proof and owner binding change access rules. Review cancellation, expiry, replay and lockout scenarios before writing tests.

**Read first and scope** · MarketConnect.App/Pages/Profile.cshtml, MemberAuthentication.cs and Pages/Logout.cshtml.cs, MarketConnect.Admin/Pages/Account/MemberLogin.cshtml.cs and Registration/MemberAccess.cs, MarketConnect.App.Tests/run-profile.cjs and profile.e2e.cjs, MarketConnect.Admin.Tests/Account/RegistrationDeliveryTests.cs.

**Acceptance in this package** · Verify the named outcomes with dependencies. Cross-task criteria close only after all mapped evidence exists.

- **AC-7** Given I am signed in to my own confirmed account with no active exchanges, open claims or unreturned loans, when I review the consequences, prove my current password and confirm deletion, then I am signed out, old sessions and reset links stop working and I see that erasure is pending and erasure removes my personal data and anonymises retained contributions, even if I never created a profile.
- **AC-9** Given my deletion was accepted and the former address is available solely for the receipt, when erasure completes within the applicable statutory period, then the service sends a transactional confirmation to my former address only after completion and delivery failure retries the same receipt without reopening my account and successful delivery clears the temporary recipient.
- **AC-10** Given I reach deletion from account settings, when I cancel, supply the wrong password, lose my session or attempt to confirm for another Member, then cancellation returns to settings, incorrect proof permits a controlled retry, expiry requires fresh sign-in and a mismatched account is denied and no deletion is queued and no other account details appear.
- **AC-11** Given the eligibility check fails or Sharing stops after closure was accepted, when I submit the request again or the service restarts, then before acceptance I can retry with the account unchanged, while after acceptance access stays closed and erasure resumes and repeated submissions produce one operation and completion mail waits for all erasure steps.

1. Propose App Account settings and Admin DeleteAccount pages. Navigate from the owner view only. Show permanence, sign-out and email timing before the final action. Bind a short-lived single-use confirmation to the initiating authenticated Member. Recheck current credentials at Admin using shared failure accounting. Preserve antiforgery protection. Cancel without side effects. Expired sessions require a fresh start. Never submit the password through App.
2. Build proof and rejection tests before linking the page. Confirm with a protected POST only. Show safe retry before acceptance. On acceptance clear local sessions and show a signed-out pending receipt without personal data, even if the worker is offline. Handle lost responses without implying the account still exists. Keep focus and errors accessible. Walk both journeys in narrow and desktop browser contexts.
3. **V5 · DeleteMyAccount · Admin + App integration and browser** — Test cancel, wrong password, mismatched subject, stale session, forged post, duplicate clicks and an outage. Confirm immediate logout in both browsers, private pending feedback and later Mailpit receipt. Check keyboard navigation, error announcement and distinct destructive controls manually.

**Pairing and test review**

| Harness | Implementation pairing | Effort | Test-writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

## Completion

Record implementation and merged references plus test assertions in [traceability](traceability.md). Demonstrate a reset in one browser invalidating another, deletion with and without a profile, interrupted cleanup and the eventual inbox receipt. Capture redacted evidence and manual accessibility results. Recheck attribution with actual M7 conversations, M8 reviews and M9 loans. Keep full AC-8 and the historical part of AC-7 open until then. Require all live assertions, dependencies, merged work and no blocking drift for Implementation complete. Done also needs successful verification at the merged default-branch SHA.

## Gaps and observations

| Unresolved item | Evidence needed | Affects | Blocks |
|---|---|---|---|
| Service trust and token inventory | Review client grants, deployed credentials, authenticated caller tests and outage behaviour | T-1, T-3, T-4 | Cross-host activation |
| One-hour boundary | Proposed expiry at elapsed time ≥ 60 minutes. Source says over one hour. Confirm exact instant in scenario review. | T-2 | Boundary test only |
| Production delivery | Sender, worker enablement, retry owner and delivery evidence beyond local Mailpit | T-2, T-4 | Live mail |
| Statutory period and retention | Approved deadline, audit and backup handling, temporary recipient expiry and failed delivery escalation | T-3, T-4 | Real-data erasure and compliance sign-off |
| Future history and blockers | Add eligibility interlock before first accepted exchange, then loan and claim checks when available | T-3, T-4 | Historical proof and release of those later features |

## Verification summary

Planning coverage comprises eleven scenarios, five packages and five test rows. Existing M1 fixtures are precedents. No implementation, build, runtime or test verification is claimed.

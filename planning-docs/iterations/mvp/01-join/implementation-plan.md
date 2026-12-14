# US-0056 — Join MarketConnect — Implementation plan

**Story** [Join and control my sharing profile](story.md) · **planned_against_revision:** 1
**Generated** 2026-12-14 23:09 Dublin · **Status** Planned, decomposition for review
**Scan** MarketConnect main at `438a5b3b73ba`. No prior map. Direct inspection of the solution, hosts, stores, account pages and test precedent. Planning files untracked. No semantic index available.

## Overall model pairing

Use the following for human pairing and scenario review on T-2 through T-7.

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

For assisted implementation and writing agreed tests use the following.

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.2-sol | low |
| Antigravity | Gemini 4 Carbon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

**Model recommendations reviewed 14 December 2026.** T-1 uses general coding models and lower effort for agreed tests. T-2 through T-7 use the strongest reasoning options selected for cross-host identity, session and privacy review. Human ownership stays unchanged.

- [Claude Code model selection](https://code.claude.com/docs/en/model-config) and [effort settings](https://platform.claude.com/docs/en/build-with-claude/effort) — Use `claude-opus-5-5` at high effort for implementation pairing and test review on T-2 through T-7 under the current subscription.
- [Codex CLI models](https://developers.openai.com/codex/models/) and [reasoning levels](https://developers.openai.com/api/docs/models) — check `/model` for account access. If Astra high is unavailable, use `gpt-6.2-sol` at high effort.
- [Antigravity models and thinking levels](https://antigravity.google/docs/models/?app=antigravity) — Neon and Carbon require eligible plans. On other plans use Gemini 4 Hydrogen at the effort shown for each task.

## Story and decisions

Deliver [one journey](story.md#5-user-stories) across US-051 and US-002. The local ID groups the six source references without renumbering them. Confirmation proves inbox access. Explicit sign-in grants a member session. Staff alone confer Verified. Registration defaults profile name to first name. Only an owner may switch off privacy. Keep full name and contact details outside all other-member responses.

The agreed US-052 redirect and resend changes take precedence here. M2 must preserve unconfirmed status during password reset. Do not silently close parent stories or edit later increments.

## Journey flow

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

## Interaction sequence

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

## Solution context

Paths below are relative to the repository. In handoffs, Admin, App, Data, Domain and AppHost abbreviate the respective MarketConnect projects. Test project names use the same prefix.

| Observed evidence | Consequence |
|---|---|
| MarketConnect.AppHost/AppHost.cs registers identityserver and marketconnect-app on separate resources. App uses MarketConnectDb and HTTPS 5010. Sample client URIs use other ports. | T-4 must verify a dedicated client and callback registration. |
| MarketConnect.Admin/Program.cs lines 66–73 configure Identity, unique email, minimum length 8 and token providers. Data/ApplicationUser.cs has FullName. | Check effective rules and enforce race-safe uniqueness. Keep sharing preferences out of Identity. |
| MarketConnect.Admin/Pages/Account/Login.cshtml.cs lines 37–56 use username, nonpersistent sign-in, lockout counting and validated returns. Logout.cshtml.cs handles protocol logout. | Preserve staff flows. Verify new email, resend and session behaviour in both hosts. |
| MarketConnect.App/Program.cs maps default endpoints only. MarketConnect.Data/MarketConnectDbContext.cs has no profile sets. | Member Razor Pages, OIDC, profile schema and denial persistence are proposed additions. No separate API is assumed. |
| MarketConnect.Admin.Tests/Infrastructure/AdminSmokeTests.cs uses AdminWebFactory and AngleSharp. | Reuse for page checks. Real identity flows require a fixture without authentication shortcuts. |

## Test plan

All named tests below are proposed. Each row describes a test family with concrete arrangements and assertions in its task. Use disposable SQL Server, a captured inbox and controllable time. Exercise real cookies and redirects in a browser against both Aspire hosts. Never target live accounts.

| Row | Proposed family | Criteria | Level | Project |
|---|---|---|---|---|
| M1 | RegistrationForm | AC-1, AC-2, AC-3 | Unit + integration | Admin.Tests |
| M2 | RegistrationDelivery | AC-2, AC-4, AC-5, AC-17 | SQL integration + mail capture | Admin.Tests |
| M3 | ConfirmationLifecycle | AC-6, AC-7, AC-8 | Integration + controlled clock | Admin.Tests |
| M4 | MemberSignIn | AC-9, AC-10 | Integration + two-host browser | Admin.Tests and App.Tests |
| M5 | SessionBoundaries | AC-11, AC-12 | Integration + browser | Admin.Tests and App.Tests |
| M6 | ProfileBoundary | AC-13, AC-14, AC-18 | SQL integration + browser | App.Tests |
| M7 | PrivacyPreference | AC-15, AC-16, AC-19 | Unit + SQL integration + browser | App.Tests |

**Manual evidence** — record build SHA, browser, viewport and observed outcome for keyboard error recovery, narrow-screen readability, first-name correction, cross-device email opening, status comprehension and the privacy explanation. Capture redacted screenshots only. Compare the two test inboxes and two Member sessions. No existing smoke test is credited as proof of this journey.

## Tasks and order

T-1 → T-2 → T-3 → T-4 → T-5 → T-6 → T-7. The sequence keeps overlapping account and App startup changes together. Each task leaves a runnable solution. Keep incomplete public flows unavailable until dependencies work. Revisit registration activation in T-6. No independent delegated slices are assumed inside security work because the tests depend on the same decisions.

### T-1 — Choose a profile name and correct registration errors

**US-0056 · AC-1, AC-2, AC-3** · Agent-Assisted implementation · Scenario Review tests · Complexity / confidence M / High
**Depends on** None.
**Rationale** The form has a Razor precedent but first-name parsing and accessible feedback need review. No account write in this slice.

**Implementation and test writing**

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.2-sol | low |
| Antigravity | Gemini 4 Carbon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

**Handoff** — Implement US-0056 T-1, choose a profile name and correct registration errors. Read repository instructions and MarketConnect.Admin/Pages/Account/Login.cshtml and Login.cshtml.cs, MarketConnect.Admin/Program.cs, MarketConnect.Admin.Tests/Infrastructure/AdminSmokeTests.cs. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — Admin/Pages/Account/Register.cshtml and page model, Admin.Tests registration tests. Keep other increments and planning files unchanged.

- **AC-1** Given I open registration as a Visitor, when I enter Sarah Murphy as my full name, then profile name starts as Sarah and explains who sees it and I can change it to GardenSarah without later name edits overwriting my choice and the form also offers email, password, password confirmation, the privacy notice and separate consent and 18+ controls.
- **AC-2** Given I have otherwise valid details, when I omit either privacy consent or the 18+ assertion, then the missing choice is identified in text and no account or email is created and successful registration records explicit consent before account creation completes.
- **AC-3** Given I have entered GardenSarah and an email, when I submit fewer than eight characters, no digit, no special character or mismatched passwords, then each applicable error appears beside its field and submission stops and non-sensitive entries survive and passwords are never echoed.

**Work and demonstration** — Render a registration preview without a public entry link until T-2. Show name audience and separate unchecked choices. Suggest the first name until manual edit, with an editable fallback for single or compound names. Reject blank profile names. Pair client hints with server validation, preserve non-secret inputs and prevent double submission. T-2 owns the durable consent assertion.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Review Sarah Murphy, a single name, manual edits and the keyboard error path against rendered HTML before implementing tests. Agree how to handle ambiguous names. Show a valid preview without a false success response.

**M1 · RegistrationForm · Unit + integration · Admin.Tests** — Submit each missing choice and each password defect independently. Inspect field messages, focus targets and retained values. A valid preview has no persistence or mail side effect.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use the existing page test factory and inspect keyboard behaviour. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-1")]`. Report US-0056 T-1, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

### T-2 — Create one account and deliver the right private instructions

**US-0056 · AC-2, AC-4, AC-5, AC-17** · Human Tight-Loop implementation · Scenario Review tests · Complexity / confidence L / Medium
**Depends on** T-1 for validated input.
**Rationale** New identity writes, consent and duplicate behaviour affect shared account data.

**Human pairing and test review**

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

**Handoff** — Pair with the owner on US-0056 T-2, create one account and deliver the right private instructions. Read repository instructions and MarketConnect.Admin/Program.cs, MarketConnect.Admin/Data/ApplicationUser.cs, MarketConnect.Admin/Data/ApplicationDbContext.cs, MarketConnect.AppHost/AppHost.cs. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — Admin registration handler, identity migration and durable mail queue, AppHost local mail capture, Admin.Tests. Keep other increments and planning files unchanged.

- **AC-2** Given I have otherwise valid details, when I omit either privacy consent or the 18+ assertion, then the missing choice is identified in text and no account or email is created and successful registration records explicit consent before account creation completes.
- **AC-4** Given sarah@example.test is unused and my details and consents are valid, when I submit registration, then one unconfirmed account retains the chosen name for provisioning and a confirmation email is queued for that address and the page says “Check your email for next steps” without starting a session.
- **AC-5** Given the email already belongs to an account, when I submit valid registration details again, then I see the same response as a new applicant and the existing account is unchanged and only the registered inbox gets recovery instructions if confirmed or a reminder to use the original link if unconfirmed and a reminder leaves the original link valid.
- **AC-17** Given account storage or mail delivery is unavailable, when I submit or retry, then a failed save offers a safe retry without claiming success and a queued delivery failure can be retried without a second account or rotating a valid link and the public response reveals no account state.

**Work and demonstration** — First verify unique-email enforcement under concurrency and existing staff password behaviour. Add an additive migration for consent evidence, chosen-name seed and mail intent. Record notice version and time with the account in a transaction. Review effective password rules against AC-3 without weakening staff policy. Exercise two concurrent equivalent submissions. Queue the appropriate mail only after durable acceptance, retry the same intent and never replace the original link on a duplicate. Demonstrate using a test inbox. Keep public entry disabled until T-3 and T-4 are safe.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Agree the mail adapter, duplicate race handling, consent rollback and redacted delivery failure evidence. Check messages for existing staff accounts. Before M2 provide accurate recovery guidance without a broken link. Confirmed recovery completion is deferred.

**M2 · RegistrationDelivery · SQL integration + mail capture · Admin.Tests** — Compare response status, body and navigation across three states. Assert one account, consent before commit, unchanged existing credentials and name, correct recipient and message. Force rollback, concurrent duplicate and delivery retry. Verify no token or password in logs.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use disposable SQL, test mail and the Aspire hosts where applicable. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-2")]`. Report US-0056 T-2, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

### T-3 — Confirm once and replace a link safely

**US-0056 · AC-6, AC-7, AC-8** · Human Tight-Loop implementation · Scenario Review tests · Complexity / confidence L / Medium
**Depends on** T-2 for account and mail intent.
**Rationale** Token lifetime, password proof and confirmation state control access.

**Human pairing and test review**

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

**Handoff** — Pair with the owner on US-0056 T-3, confirm once and replace a link safely. Read repository instructions and MarketConnect.Admin/Program.cs, MarketConnect.Admin/Pages/Account/Login.cshtml.cs, MarketConnect.Admin/Data/ApplicationDbContext.cs. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — Admin/Pages/Account/ConfirmEmail and Resend pages, account-scoped link state, Admin.Tests. Keep other increments and planning files unchanged.

- **AC-6** Given I registered on a laptop and open a current link on my phone, when confirmation succeeds, then I see “Your email address has been confirmed” and a Sign in action and neither device gains a session from the link and staff verification stays unchanged.
- **AC-7** Given I open a link older than 24 hours, a superseded link or a link already used successfully, when the service evaluates it, then expired links explain expiry and superseded links explain they cannot be used, both offering replacement and a successfully used link shows “Already confirmed” with Sign in and none of these paths grants access.
- **AC-8** Given my account is unconfirmed, when I try signing in or requesting a replacement, then access stays blocked and only a correct password enables an explicit resend and generating a replacement immediately invalidates all older links and only the newest link can confirm and incorrect credentials give the generic sign-in error without sending mail.

**Work and demonstration** — Establish the current sign-in baseline first. Block unconfirmed member sign-in across applicable entry points before activating links. Preserve staff access. Issue a time-limited account-bound confirmation, distinguish used from invalid links and never start a session. Require correct credentials plus deliberate resend. Atomically replace the active generation and queue its mail. Serialize competing confirm and resend operations. Keep reset and staff verification independent.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Review expiry boundary, simultaneous use, wrong password handling, lost mail and staff regression. Demonstrate two inbox links with only the newest usable. Agree how failed password proofs count toward T-4 lockout.

**M3 · ConfirmationLifecycle · Integration + controlled clock · Admin.Tests** — Open a current link in a fresh client, repeat it, test just before and after 24 hours, then try malformed and superseded links. Check no session. Wrong proof sends nothing. Race two resends and verify exactly one active generation.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use disposable SQL, test mail and the Aspire hosts where applicable. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-6")]`. Report US-0056 T-3, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

### T-4 — Sign in and return to a protected member destination

**US-0056 · AC-9, AC-10** · Human Tight-Loop implementation · Scenario Review tests · Complexity / confidence L / Medium
**Depends on** T-3 for confirmation gate and T-2 for notification delivery.
**Rationale** Client registration, trusted identity data and lockout cross host boundaries.

**Human pairing and test review**

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

**Handoff** — Pair with the owner on US-0056 T-4, sign in and return to a protected member destination. Read repository instructions and MarketConnect.AppHost/AppHost.cs, MarketConnect.Admin/Program.cs, MarketConnect.Admin/Data/SeedData.cs, MarketConnect.Admin/Pages/Account/Login.cshtml.cs, MarketConnect.App/Program.cs. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — Member OIDC client and registered callback, App Razor Pages home and challenge, Admin.Tests and new MarketConnect.App.Tests in MarketConnect.slnx. Keep other increments and planning files unchanged.

- **AC-9** Given I open another Member’s protected profile signed out, when I sign in with a confirmed email and correct password, then I return to that profile subject to current permissions, otherwise normal sign-in lands on sharing home and an unsafe destination falls back to home and unknown email and wrong password show the same error.
- **AC-10** Given my account has four consecutive failed sign-ins, when a fifth consecutive failure occurs, then the account is locked for 15 minutes and one security notification goes to the registered address and no session starts during lockout.

**Work and demonstration** — Characterise existing staff login and registered clients. Wire AppHost authority and client settings for the member app separately from sample clients. Prove the issuer, stable subject, member eligibility, confirmation and scoped profile bootstrap data before App consumes them. Use server-side OIDC and protected cookies. Support email sign-in, generic errors, lockout and notification. Validate local return destinations and recheck authorization. Demonstrate with protected home, then repeat against T-6 profiles. Keep staff-only accounts out of automatic provisioning unless eligible.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Review redirect and logout registrations, actual issued fields, identity-store changes and staff isolation. Decide member eligibility and minimal name handoff without exposing private data to unrelated clients. Test unavailable identity with safe retry.

**M4 · MemberSignIn · Integration + two-host browser · Admin.Tests and App.Tests** — Use a fresh confirmed account, an unconfirmed one and a staff fixture. Exercise missing and invalid credentials, a successful login between failures, five failures, one notification and unlock after 15 minutes. Follow local and external returns. Verify member identity, no staff privilege and no redirect loop.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use disposable SQL, test mail and the Aspire hosts where applicable. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-9")]`. Report US-0056 T-4, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

### T-5 — Remember a session and sign out across both hosts

**US-0056 · AC-11, AC-12** · Human Tight-Loop implementation · Scenario Review tests · Complexity / confidence L / Medium
**Depends on** T-4 for member authentication.
**Rationale** Cookie lifetime and federated logout can silently restore access across clients.

**Human pairing and test review**

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

**Handoff** — Pair with the owner on US-0056 T-5, remember a session and sign out across both hosts. Read repository instructions and MarketConnect.Admin/Pages/Account/Login.cshtml.cs, MarketConnect.Admin/Pages/Account/Logout.cshtml.cs, MarketConnect.Admin/Program.cs, MarketConnect.App/Program.cs. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — App shared navigation and sign-out callback, both hosts’ member-session configuration, Admin.Tests and App.Tests. Keep other increments and planning files unchanged.

- **AC-11** Given I sign in with or without Remember me, when I close the browser or return after 30 days of inactivity, then without Remember me a fresh browser session requires sign-in after close and remembered access lasts at most 30 days and either session expires after 30 inactive days and the next protected interaction requires sign-in without silently replaying a change.
- **AC-12** Given I am on any signed-in member page, when I select Sign out, then I reach login and neither the previous app session nor identity session restores protected access.

**Work and demonstration** — Inspect cookie and server session lifetimes on both hosts. Carry the explicit Remember me choice through member sign-in. Bound persistent access from sign-in, enforce idle expiry and avoid silent restoration by the other host. Add protected sign-out from shared navigation, invalidate both sessions and end on login. Verify staff and other client behaviour stays intact.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Agree absolute and idle clocks, revocation proof and handling an unavailable logout endpoint. Local access must end even on partial failure. Show browser restart and replay results before accepting the change.

**M5 · SessionBoundaries · Integration + browser · Admin.Tests and App.Tests** — Run both remember choices with controlled clocks. Check before and at 30 days, including active remembered use, browser restart, expired form interaction, back navigation and old session reuse after logout. Check sign-out from home and later from profile.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use disposable SQL, test mail and the Aspire hosts where applicable. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-11")]`. Report US-0056 T-5, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

### T-6 — Land on home with one private profile

**US-0056 · AC-13, AC-14, AC-18** · Human Tight-Loop implementation · Scenario Review tests · Complexity / confidence L / Medium
**Depends on** T-4 for trusted identity, T-5 for shared navigation.
**Rationale** First access crosses the identity boundary and needs strict owner-only fields.

**Human pairing and test review**

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

**Handoff** — Pair with the owner on US-0056 T-6, land on home with one private profile. Read repository instructions and MarketConnect.App/Program.cs, MarketConnect.App/MarketConnect.App.csproj, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.Domain/MarketConnect.Domain.csproj. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — Domain sharing profile, Data migration, App/Pages/Index and Profiles/Details, App.Tests. Keep other increments and planning files unchanged.

- **AC-13** Given I confirmed my email and have never passed staff review, when I sign in for the first time and then return, then I reach home without another form and have exactly one sharing profile named GardenSarah and home welcomes me by name, shows Email confirmed and Identity not yet verified, explains participation is allowed and offers My profile and Sign out and a second Member sees Not yet verified and email confirmation alone suffices for browsing in M3 and requesting in M6.
- **AC-14** Given Sarah and Pat are signed in, when they each open Sarah’s profile, then Sarah can see her full name, email, confirmation state, profile name and verification state and Pat receives only profile name and verification state in M1, even by direct URL and signed-out readers must sign in for either profile mode.
- **AC-18** Given my email is confirmed but sharing storage is unavailable on first sign-in, when I retry after service returns, then the failure first shows a retry action without exposing private data and retry opens one private profile with my chosen name.

**Work and demonstration** — Verify the T-4 contract. Add a private-by-default profile keyed uniquely by issuer and subject. Apply schema before readers. Create once on first successful sign-in, including a direct destination, without querying IdentityDb from App. Handle concurrent first visits and retry without overwriting preferences. Show personalised home with both status labels and no onboarding. Authorize every read and project only permitted fields on the server. Enable the member journey after end-to-end verification.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Review two distinct Member responses and rendered source for hidden data. Check fresh and failed provisioning, an absent name seed and staff-only access. Require an agreed missing-seed fallback before provisioning existing accounts.

**M6 · ProfileBoundary · SQL integration + browser · App.Tests** — Open two concurrent callbacks and repeat after a failed write. Assert one GardenSarah profile, no extra form and both text statuses. Compare owner, second Member and signed-out requests including direct links and cached responses. Repeat safe return and logout here.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use disposable SQL, test mail and the Aspire hosts where applicable. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-13")]`. Report US-0056 T-6, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

### T-7 — Change privacy and audit denied writes

**US-0056 · AC-15, AC-16, AC-19** · Human Tight-Loop implementation · Scenario Review tests · Complexity / confidence M / Medium
**Depends on** T-6 for persisted profiles and reader boundary.
**Rationale** Ownership checks and permanent denial records affect privacy across requests.

**Human pairing and test review**

| Harness | Implementation pairing | Effort | Test writing review | Effort |
|---|---|---|---|---|
| Claude Code | claude-opus-5-5 | high | claude-opus-5-5 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Neon (High) | high | Gemini 4 Neon (High) | high |

**Handoff** — Pair with the owner on US-0056 T-7, change privacy and audit denied writes. Read repository instructions and MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.App/Program.cs and T-6 additions. Scope changes to those relevant projects plus these proposed additions (project names use the MarketConnect prefix) — App/Pages/Profiles privacy editor, Domain visibility rules, Data audit storage, App.Tests. Keep other increments and planning files unchanged.

- **AC-15** Given Sarah’s profile starts with Private profile on, when Sarah turns it off, reloads and later turns it back on, then the saved state follows her between sessions and both modes explain what others see and only standard mode permits future biography and photo, both allow active listings, reputation and reviews when available and neither reveals full name, email, email confirmation, phone or exact address as account fields to other Members.
- **AC-16** Given Pat is signed in, when Pat submits a change targeting Sarah’s privacy preference, then access is denied, neither preference changes and a permanent security audit entry records actor, action, target, time and denial without secrets.
- **AC-19** Given my profile is private, when saving standard mode fails before commit, then I see that the change failed with a retry option and the saved profile stays private.

**Work and demonstration** — Expose Private profile on the owner screen, initially on. Explain both modes before save. Derive owner from the trusted session and validate antiforgery. Reject mismatched targets without mutating either account. Persist denials independently from failed writes. Show success only after commit and reload saved state after failure. Model future field eligibility with fixtures only. Do not collect future fields.

**Scenario review** — before writing tests, agree the following evidence and decisions with the owner. Review the audit destination, durability on rollback and failure handling when logging is unavailable. Denied actions must stay denied. Inspect Pat’s HTTP response in both modes and Sarah’s view after a failed save.

**M7 · PrivacyPreference · Unit + SQL integration + browser · App.Tests** — Toggle, reload, sign in again and revert. Exercise mismatched target with valid antiforgery and a separate invalid form. Check durable denial after reopening storage. Simulate save failure. Use a visibility matrix for future fields, then repeat in real features.

**Verification and limits** — run relevant baseline tests before changes, then `dotnet build MarketConnect.slnx` and `dotnet test MarketConnect.slnx`. Use disposable SQL, test mail and the Aspire hosts where applicable. Tag xUnit tests with `[Trait("Story", "US-0056")]` and method-level AC traits such as `[Trait("AC", "AC-15")]`. Report US-0056 T-7, files, test counts, failures and gaps. Stop affected work if the reviewed contract, repository evidence or access rules conflict. Preserve unrelated work and follow user authorization for commits and publication.

## Completion

Run the [M1 demonstration](../01-join.md#demonstration) with a fresh Visitor and an independent Member. In the first inbox exercise reminder, replacement, stale link, successful confirmation, explicit login and re-use. On the second account verify restricted fields and denied writes. Retest protected return, logout and idle expiry. Preserve evidence in [traceability](traceability.md).

For completion require assertions for each live AC, merged task references and manual evidence at the tested revision. Verified Sync must run against a clean merged default-branch SHA, with all required tests discovered and passing. Record later feature evidence separately. A fixture cannot close a deferred product check.

## Gaps and observations

| Decision or dependency | Evidence needed | Affects | Blocking scope |
|---|---|---|---|
| Mail transport and consent record | Test inbox, approved production delivery route, recoverable queue and notice version | T-2–3 | Production mail and consent rollout |
| Reset before confirmation | M2 reset leaves confirmation false, then correct password permits resend | T-2–3 | Full recovery demonstration only |
| Client and existing accounts | Inspect persisted client registration, validate scoped subject, eligibility and profile-name seed for new and existing accounts | T-4, T-6 | Client rollout and provisioning |
| Coordinated sessions | Demonstrate expiry and logout without silent reauthentication | T-5 | Session acceptance |
| Permanent denial audit | Confirm retention, access restrictions and failed-write behaviour against selected store | T-7 | Audit acceptance |
| Later content | M3 listing visibility, M4 trust update, M6 request/return, M8 review and future photo/bio fixtures | T-6–7 | Cross-increment closure only |

## Verification summary

Revision 1 covers 19 local scenarios and all 24 source criteria. Seven tasks include one Agent-Assisted and six Human Tight-Loop packages. All require Scenario Review. No implementation evidence or test runs claimed.

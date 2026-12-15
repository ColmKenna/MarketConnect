# US-0058 — Publish and find nearby listings — Implementation plan

[Story](story.md) · [Evidence](traceability.md) · [M3 checklist](../03-discover.md)

**planned_against_revision:** 1
**Generated** 2026-12-15 16:05 Dublin · **Status** Done · [Merged verification](traceability.md)

Local main at d7415e14ef4f. M2 and M3 documentation changes present. Reused the project inventory and Aspire wiring in the [solution map](../solution-map.md). Used the Discover supplement for changed authentication, pages and tests. No runtime inspection.

## Overall model pairing

Use the following for human pairing and implementation review on T-2, T-4 and T-5. A human owns access and disclosure decisions and reviews the assertions.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

For T-1, T-3 and T-6, use the implementation model for scenario design and the test model for agreed cases.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

Source is the Aspire Story Planner model matrix dated 2026-12-14. Confirm harness availability at execution. No settings have been changed.

## Story and decisions

Aoife wants to share an item or produce without revealing a private address. Maeve can browse anonymously. Dara can search temporarily without moving his profile. Copy the pickup locality once, keep profile and pickup distances distinct and require an accurate public preview before sensitive changes. Irish calendar expiry overrides manual availability.

Preserve all [source mappings](story.md#5-user-stories). M4 supplies changes to verification, M6 request summaries, M8 review effects and M9 loan rules and availability filtering. Time/skills awaits that kind. No permanent removal, new role, exact address or new trust calculation. Coordinate erasure with M2 without revising its requirements.

## Journey flow

```mermaid
flowchart TD
    V[Visitor or Member] --> D[Discover]
    D --> S[Select locality, kind, keyword and radius]
    S --> R{Search outcome}
    R -->|Invalid locality or service error| E[Correct or retry with choices retained]
    E --> S
    R -->|Quiet| Q{Below 100 km?}
    Q -->|Yes, offer next radius| S
    Q -->|No, change search| S
    R -->|Matches| C[Cards nearest first]
    C --> L[Listing detail]
    L -->|Gone or back| D
    L -->|Member only| P[Sharer profile]
    M[Member] --> O[Own profile]
    O -->|Save locality| D
    M --> A[My listings]
    A -->|New or editable| F[Create or edit]
    F --> B{Valid fields and photos?}
    B -->|No, retain inputs| F
    B -->|Yes| N{New or sensitive change?}
    N -->|Yes| H[Visitor preview]
    H -->|Revise| F
    H -->|Confirm| W[Check session, ownership and state]
    N -->|No| W
    A -->|Toggle availability| W
    W -->|Denied or expired| X[No change, explain next step]
    W -->|Save failed, retry| F
    W -->|Saved| A
    A -->|Expired produce| Y[Read only, create another listing]
    Y --> F
```

## Interaction sequence

The locality catalogue and photo processor are proposed responsibilities. The diagram does not require separate services.

```mermaid
sequenceDiagram
    actor Owner as Sharer
    participant App as MarketConnect.App
    participant Auth as MemberAuthentication
    participant Places as Localities (proposed)
    participant Images as Photo processing (proposed)
    participant DB as MarketConnectDb
    actor Reader as Visitor or Member
    Owner->>App: Start publication or edit
    App->>Auth: Check confirmed session
    App->>DB: Resolve owner and existing listing if editing
    alt Missing authority
        App-->>Owner: Deny change or offer sign-in
    else Eligible owner
        App->>Places: Resolve pickup locality
        opt New photographs
            App->>Images: Validate and strip metadata privately
        end
        alt Invalid or processing failed
            App-->>Owner: Explain correction or retry
        else Valid
            opt New or sensitive edit
                App-->>Owner: Render Visitor view
                Owner->>App: Confirm reviewed version
            end
            App->>Auth: Recheck session on submit
            App->>DB: Save only if owner, state and review still valid
            alt Committed
                DB-->>App: Updated listing
                App-->>Owner: Show current status in My listings
            else Stale or denied
                App-->>Owner: Explain why no change was made
            else Write failed
                App-->>Owner: Retain edits for retry
            end
        end
    end
    Reader->>App: Search or open detail
    opt Member view requested
        App->>Auth: Establish current Member access
    end
    opt Search
        App->>Places: Resolve temporary or saved origin
    end
    App->>DB: Read eligible listings for this surface and time
    alt Matches
        App-->>Reader: Return only allowed fields and photos
    else Empty or stale
        App-->>Reader: Offer search choices or return to results
    else Lookup or read failure
        App-->>Reader: Keep search and offer retry
    end
```

## Solution context

Paths are relative to the repository root at `d7415e14ef4f`. Additions below are proposals.

| Observed evidence | Proposed responsibility |
|---|---|
| MarketConnect.App/MemberAuthentication.cs and MemberSessionFreshness.cs | Preserve folder-wide protection and freshness checks. Expose only explicit anonymous discovery reads. |
| MarketConnect.App/Pages/Index.cshtml and Profile.cshtml | Add discovery navigation, saved locality and labelled Member offers without exposing owner-only details. |
| MarketConnect.App/Program.cs and ProfileSchema.cs | Reuse SQL registration and migration readiness checks. Add discovery, editing and photo processing in the app. |
| MarketConnect.Domain/SharingProfile.cs and MarketConnect.Data/MarketConnectDbContext.cs | Extend Sharing storage with preferences, listings and lifecycle rules. |
| MarketConnect.App.Tests/SharingProfileTests.cs, MemberSessionFreshnessTests.cs and run-profile.cjs | Retain profile and session regressions. Add SQL, clock, access and browser scenarios. |
| MarketConnect.AppHost/AppHost.cs | Reuse MarketConnectDb. Revisit wiring only if storage needs another resource. |

**Deployment** · The existing Razor Pages app uses SQL directly. No new API, scope, BFF route or identity configuration is assumed. Preserve ServiceDefaults and the folder authorization convention. Apply additive Sharing migrations before dependent reads outside Development using the existing bundle process in scripts/Create-MigrationBundles.ps1. Check a fresh database and an upgraded profile database, including startup with a pending migration. Keep schema, behaviour and its tests together within each task.

## Test plan

MarketConnect.App.Tests/MarketConnect.App.Tests.csproj references xUnit, ASP.NET host testing, AngleSharp, fake time and SQL Testcontainers. Reuse SharingProfileTests.cs for profile regression, MemberSessionFreshnessTests.cs and session-freshness.e2e.cjs for session regressions and run-profile.cjs for browser orchestration. Inspect their assertions before extending them. None currently establishes M3 completion.

All rows below are proposed in MarketConnect.App.Tests. Unit tests isolate validation and time. Host tests check access and rendered responses. SQL tests prove ownership, persistence and query translation. Browser tests exercise the journey across requests. Manual review supplements automation for readability. Each task includes Scenario Review before test writing.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-1 | DismissalSurvivesSignIn | AC-1 | SQL + browser | No saved locality, dismiss once, sign in elsewhere. No second invitation, manual save still works. |
| T-1 | LocalitySelection | AC-2 | integration | Try duplicate names, unknown input and a temporary choice. Require disambiguation, preserve the saved key and reject unknown input. |
| T-2 | ItemPickupSnapshot | AC-3 | SQL + browser | Override Maynooth with Celbridge. Move the profile, reload and inspect the unchanged offer. Require selection without a default. |
| T-2 | PublicationPrivacy | AC-5 | unit + integration | Omit required fields, submit phone/email in either text field, invalid bytes or failed processing. Keep safe inputs and block publication. Inspect all generated image variants for GPS and other metadata. |
| T-2 | ReviewedPublication | AC-6, AC-15 | host + browser | Compare preview with Visitor output. Try skipped, changed, replayed and foreign confirmation. Only the reviewed version publishes once. |
| T-2 | PublishRetry | AC-7 | SQL integration | Fail the commit after processing. Check zero exposed rows or orphaned public files, retry once and read one complete offer. |
| T-2 | PrivateDraftAccess | AC-15 | host integration | Visitor, other Member, expired ticket, session outage and missing antiforgery proof cannot read private drafts or submit changes. Verify sign-in or safe refusal and the applicable denial audit. |
| T-2 | ClosureCleanup | AC-3, AC-5 | SQL integration | Repeat Sharing erasure with staged and published content, locality and prompt data. Inspect for identifying remnants. Supporting regression pending M2 integration. |
| T-3 | ProduceInputs | AC-4, AC-5, AC-6 | unit + browser | Exercise all four units, missing and nonpositive values, today and yesterday. Show placeholder without photo, reject invalid optional photos and require the reviewed valid version. |
| T-3 | ProduceRetry | AC-7 | SQL integration | Interrupt a photo-free save. Retain the quantity and date, retry once and verify a single complete row. |
| T-3 | IrishMidnight | AC-4, AC-9 | unit + SQL | Test available and paused batches before and at Irish midnight in June and December using a fake clock. Verify warning, owner-only expiry and rejected late confirmation. |
| T-4 | SensitiveEdit | AC-5, AC-6 | host + browser | Change each sensitive field and a mixed set. Require fresh preview, revalidate replacement photos and contact text. Save valid quantity or date alone directly. |
| T-4 | EditRollback | AC-7 | SQL + browser | Fail a 2 kg to 1 kg edit. Verify a separate reader still sees 2 kg and editor retains 1 kg. Retry and read 1 kg once. |
| T-4 | PauseAndExpire | AC-8, AC-9 | SQL + browser | Edit while paused and restore both kinds. Cross midnight in a stale form. Reject extension and reactivation, offer new listing only. No permanent removal. |
| T-4 | EditAuthority | AC-15 | host integration | Use foreign owner, expired session and stale versions for edit and toggle. Assert no mutation, no private fields and appropriate audit without submitted content. |
| T-5 | OriginAndRanking | AC-2, AC-10 | SQL integration | Use controlled centres at 0, 5, 10 and 11 km and two origins. Check inclusive raw cutoff, stable ties, same-locality wording and saved preference unchanged. |
| T-5 | FilterAndWiden | AC-10, AC-12 | browser | Match title and description separately, combine with kind, widen 10 to 25 to 50 to 100 and return from detail. Verify order, retained filters, no automatic expansion and no further option. |
| T-5 | VisitorResponse | AC-11 | host + browser | Compare preview, card, detail and image responses for both privacy modes and both kinds. Assert summaries, photo order and placeholders. Inspect raw output for restricted fields and verify profile challenge. |
| T-5 | RecoverSearch | AC-12, AC-14 | host + browser | Delay lookup, fail search, then return zero results at 100 km. Distinguish pending, retry and quiet states. Pause or expire an open result and revisit detail and image links. |
| T-6 | TwoDistances | AC-1, AC-2, AC-13 | integration + browser | Use 5 km pickup and 20 km Member distance, then change temporary origin and remove either saved locality. Check labels, omission, prompt persistence and unchanged saved locations. |
| T-6 | ProfileVisibility | AC-8, AC-9, AC-13, AC-14 | SQL + browser | Open owner, other Member and Visitor sessions. Compare available, paused, restored and expired rows, stale links, photo visibility and trust fields without fabricated values. |
| T-6 | AccessibleJourney | AC-13, AC-14 | manual | Record viewport, keyboard route, focus on retry, readable status without colour and distinguishable distance labels. Attach redacted observations for the tested SHA. |

## Tasks and order

Use the approved sequence. Schema, shared forms and visibility rules overlap, so avoid parallel changes to these files. Each task leaves a runnable increment. Verify intermediate read rules against fixtures until their screens arrive.

| Task | Outcome | Depends on | Implementation | Size |
|---|---|---|---|---|
| T-1 | Save a locality and remember dismissal | M1 | Agent-Assisted | M |
| T-2 | Publish an item after Visitor preview | T-1 | Human Tight-Loop | L |
| T-3 | Publish produce and expire it on Irish dates | T-2 | Agent-Assisted | M |
| T-4 | Edit, pause and restore owned offers | T-3 | Human Tight-Loop | M |
| T-5 | Find nearby listings as a Visitor or Member | T-4 | Human Tight-Loop | L |
| T-6 | Show Member trust and profile offers | T-5 | Agent-Assisted | M |

### T-1 — Save a locality and remember dismissal

**US-0058 · AC-1, AC-2 · Agent-Assisted · Tests under Scenario Review · M / Medium confidence**

**Depends on** M1 confirmed profile and protected settings.

**Outcome** Dara can set a home locality without being forced to save a search.

**Ownership** Existing owner checks stay intact. The catalogue and cross-device preference are new. Risk ratings for security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively are M/L/L/M/M/M. No confidence adjustment.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

#### Scope and review

Read applicable repository instructions and planning-docs/iterations/mvp/03-discover/story.md revision 1. Observed starting points include MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/SharingProfiles.cs, MarketConnect.Domain/SharingProfile.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.App/ProfileSchema.cs. References to earlier M3 tasks are planned dependencies. Verify them in the target checkout.

**Proposed changes** · LocalityCatalogue and an owner settings section on Profile. Add optional locality ID and durable dismissal state in a Sharing migration. Add the checks below to MarketConnect.App.Tests. Keep changes within these responsibilities. Preserve existing profile privacy, session freshness, unrelated edits and M2 behaviour.

**Before writing tests** · Show the county-disambiguated suggestions, unknown-input behaviour and saved-versus-temporary examples. Agree the catalogue rights, stable keys and dismissal persistence before importing data. Resume on agreement. Characterise any uncovered existing behaviour first.

#### Acceptance criteria for US-0058 T-1

The complete scenarios below define the end state. Implement the portion in the ordered steps and tests. Later surfaces are verified by their owning tasks.

**AC-1 · Prompt once**

```gherkin
Given Dara has no saved locality and has never dismissed the location prompt
When he views Aoife’s profile
Then he sees no Member distance and one invitation to set a locality
When he dismisses it and signs in again on another device
Then the invitation stays dismissed and he can still save Maynooth on his own profile
```

**AC-2 · Separate a search from a preference**

```gherkin
Given Dara has saved Maynooth or has no saved locality
When he temporarily searches Celbridge
Then listings use Celbridge and his saved preference remains unchanged
And Member summaries use only saved profile locations
And an unrecognised locality offers correction without replacing a valid choice
```

#### Implementation and verification

1. Use a small controlled catalogue for tests. Type a prefix, distinguish duplicate names and require a recognised choice. Reuse owner checks for saving and dismissal. Show existing profiles with no saved locality after migration.
2. Demonstrate the prompt on another Member’s summary, then dismiss, start another session and verify manual settings remain. Keep temporary selection independent of the stored preference. T-5 supplies the search UI and T-6 completes the summary.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-1 | DismissalSurvivesSignIn | AC-1 | SQL + browser | No saved locality, dismiss once, sign in elsewhere. No second invitation, manual save still works. |
| T-1 | LocalitySelection | AC-2 | integration | Try duplicate names, unknown input and a temporary choice. Require disambiguation, preserve the saved key and reject unknown input. |

Use Rider’s solution build and test tools first when connected. Otherwise build with `dotnet build MarketConnect.slnx` and run `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj` from the root with Docker available. Follow README.md member browser setup and run `npm run test:e2e` in MarketConnect.App.Tests for UI changes. Confirm new browser cases actually run. Inspect modified files in Rider and measure line and branch coverage of changed production files once after test changes per AGENTS.md. Record baseline failures separately.

Use xUnit Story=US-0058 and method-level AC traits for the assertions covered, and equivalent browser case identifiers. Report US-0058 T-1, changed paths, criteria, evidence, counts and residual risks. Follow repository branch and commit instructions only when authorised. Leave planning files and publishing to their owners.

**Stop conditions** · Do not import an unapproved dataset or broaden profile access. Stop production catalogue work if provenance or coverage is uncertain. Pause affected work on missing prerequisites, conflicting access rules or changes beyond scope. Report the evidence and continue independent checks.

### T-2 — Publish an item after Visitor preview

**US-0058 · AC-3, AC-5, AC-6, AC-7, AC-15 · Human Tight-Loop · Tests under Scenario Review · L / Medium confidence**

**Depends on** T-1 supplies recognised localities.

**Outcome** Aoife sees what strangers will see before an offer can go live.

**Ownership** Publishing photos and private previews introduces new owner checks and public content handling. Risk ratings for security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively are H/H/M/H/M/H. No confidence adjustment. Human pairing applies throughout. The decisions and their checks share one access boundary, so no independent delegation is proposed.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read applicable repository instructions and planning-docs/iterations/mvp/03-discover/story.md revision 1. Observed starting points include MarketConnect.App/MemberAuthentication.cs, MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/Program.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.Domain/SharingProfile.cs, MarketConnect.App/ProfileSchema.cs. References to earlier M3 tasks are planned dependencies. Verify them in the target checkout.

**Proposed changes** · Listing and private photo records in Domain/Data, a Sharing migration, App/Pages/Listings/Create, Preview and Mine Razor Pages, image processor and shared Visitor view. App means MarketConnect.App. Add the checks below to MarketConnect.App.Tests. Keep changes within these responsibilities. Preserve existing profile privacy, session freshness, unrelated edits and M2 behaviour.

**Before writing tests** · Pair on owner binding, private staging, image size and format limits, processor choice and the reviewed version. Inspect a stripped sample, stale confirmation and a failed commit before enabling publication. Resume on agreement. Characterise any uncovered existing behaviour first.

#### Acceptance criteria for US-0058 T-2

The complete scenarios below define the end state. Implement the portion in the ordered steps and tests. Later surfaces are verified by their owning tasks.

**AC-3 · Publish an item with an independent pickup area**

```gherkin
Given Aoife has saved Maynooth and starts an item listing
When she reviews the pickup field
Then Maynooth is suggested and she may choose Celbridge instead
When she confirms the Visitor preview of "Drill", "Cordless drill", one photo and Celbridge
Then nearby Seekers can find the drill and My listings shows Available
And changing her profile locality later leaves the drill in Celbridge
And an owner without a saved locality must select a pickup area before publication
```

**AC-5 · Prevent accidental disclosure**

```gherkin
Given Aoife is creating or editing an offer and sees privacy reminders beside the description and photos
When she omits a title, description or pickup area, removes the last item photo or enters aoife@example.org or +353 87 123 4567 in the title or description
Then the form identifies the problem and keeps the remaining input without publishing
When a photo is unreadable or processing fails
Then she can replace it or retry and no original becomes public
When a valid photo with GPS metadata is processed
Then preview and published copies contain no embedded metadata, including GPS
```

**AC-6 · Review the exact public version**

```gherkin
Given Aoife creates an offer or changes its title, description, photos or pickup area
When she reaches the mandatory preview
Then she sees the Visitor card and detail with a choice to revise or confirm
And skipping confirmation or changing reviewed content prevents that version going live
When she confirms the current valid version
Then the published view immediately reflects the reviewed content
And changing only quantity, spoil-by date or availability requires no preview
```

**AC-7 · Save safely and retry**

```gherkin
Given 2 kg of apples are published and Aoife changes the quantity to 1 kg
When saving fails
Then Seekers still see 2 kg and Aoife sees her 1 kg edit and a retry action
When retry succeeds
Then Seekers see 1 kg immediately and there is only one offer
And a failed new publication leaves no public listing and keeps the work for retry
```

**AC-15 · Enforce ownership on every change**

```gherkin
Given Dara is not the owner of Aoife’s drill
When he requests her private preview, attempts to edit it or submits an availability change
Then he receives no private content, no change is saved and protected write denials follow the existing audit convention
When a Visitor attempts publication or Aoife’s session expires before confirmation
Then sign-in is required before publication and no change is made
And a failed session check cannot grant access or commit a pending change
```

#### Implementation and verification

1. Copy the profile default into a separate pickup field. Require recognised pickup, title, description and at least one valid item photo. Show privacy reminders and reject recognisable phones and emails. Prove an invalid file cannot publish.
2. Evaluate private SQL storage first. Bound uploads and decoded size, strip metadata before preview, keep drafts owner-only and expire abandoned material. No raw image URL. Verify another Member cannot fetch staged content.
3. Render the public card and detail from permitted fields. Bind confirmation to the owner and reviewed content, recheck session and antiforgery, commit once. Retry safely without losing edits. Show Available in My listings and verify the discovery read model against SQL before the T-5 UI.
4. Check M2’s erasure contract for saved and staged content. Prove repeatable cleanup with disposable records before closure and publication ship together.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-2 | ItemPickupSnapshot | AC-3 | SQL + browser | Override Maynooth with Celbridge. Move the profile, reload and inspect the unchanged offer. Require selection without a default. |
| T-2 | PublicationPrivacy | AC-5 | unit + integration | Omit required fields, submit phone/email in either text field, invalid bytes or failed processing. Keep safe inputs and block publication. Inspect all generated image variants for GPS and other metadata. |
| T-2 | ReviewedPublication | AC-6, AC-15 | host + browser | Compare preview with Visitor output. Try skipped, changed, replayed and foreign confirmation. Only the reviewed version publishes once. |
| T-2 | PublishRetry | AC-7 | SQL integration | Fail the commit after processing. Check zero exposed rows or orphaned public files, retry once and read one complete offer. |
| T-2 | PrivateDraftAccess | AC-15 | host integration | Visitor, other Member, expired ticket, session outage and missing antiforgery proof cannot read private drafts or submit changes. Verify sign-in or safe refusal and the applicable denial audit. |
| T-2 | ClosureCleanup | AC-3, AC-5 | SQL integration | Repeat Sharing erasure with staged and published content, locality and prompt data. Inspect for identifying remnants. Supporting regression pending M2 integration. |

Use Rider’s solution build and test tools first when connected. Otherwise build with `dotnet build MarketConnect.slnx` and run `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj` from the root with Docker available. Follow README.md member browser setup and run `npm run test:e2e` in MarketConnect.App.Tests for UI changes. Confirm new browser cases actually run. Inspect modified files in Rider and measure line and branch coverage of changed production files once after test changes per AGENTS.md. Record baseline failures separately.

Use xUnit Story=US-0058 and method-level AC traits for the assertions covered, and equivalent browser case identifiers. Report US-0058 T-2, changed paths, criteria, evidence, counts and residual risks. Follow repository branch and commit instructions only when authorised. Leave planning files and publishing to their owners.

**Stop conditions** · Stop if image safety, stage isolation, closure compatibility or transaction ownership cannot be proved. External storage or new Aspire resources require a revised design. Pause affected work on missing prerequisites, conflicting access rules or changes beyond scope. Report the evidence and continue independent checks.

### T-3 — Publish produce and expire it on Irish dates

**US-0058 · AC-4, AC-5, AC-6, AC-7, AC-9 · Agent-Assisted · Tests under Scenario Review · M / High confidence**

**Depends on** T-2 supplies the form, preview, publication and owner list.

**Outcome** Aoife can share apples without a photo and understand exactly when neighbours stop seeing them.

**Ownership** Extends reviewed publication rules. Quantity precision and Irish time boundaries need agreed examples. Risk ratings for security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively are M/M/L/M/M/M. No confidence adjustment.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

#### Scope and review

Read applicable repository instructions and planning-docs/iterations/mvp/03-discover/story.md revision 1. Observed starting points include MarketConnect.App/ProfileSchema.cs, MarketConnect.Data/MarketConnectDbContext.cs, MarketConnect.App.Tests/MarketConnect.App.Tests.csproj and T-2 publication changes. References to earlier M3 tasks are planned dependencies. Verify them in the target checkout.

**Proposed changes** · Produce fields and Irish-date eligibility rule in MarketConnect.Domain, migration in MarketConnect.Data, adaptive form and owner status in MarketConnect.App. Add the checks below to MarketConnect.App.Tests. Keep changes within these responsibilities. Preserve existing profile privacy, session freshness, unrelated edits and M2 behaviour.

**Before writing tests** · Review quantity precision, missing photos and controlled winter and summer instants. Agree the expected eligibility and status text before coding tests. Resume on agreement. Characterise any uncovered existing behaviour first.

#### Acceptance criteria for US-0058 T-3

The complete scenarios below define the end state. Implement the portion in the ordered steps and tests. Later surfaces are verified by their owning tasks.

**AC-4 · Publish produce**

```gherkin
Given the Irish date is 15 December 2026
When Aoife confirms the preview for "Apples", "Cooking apples", Maynooth, 2.5 kg and 15 December 2026 without a photo
Then the offer is discoverable with its quantity, a placeholder and an Expires today warning
And the form also accepts 1 litre, 3 individual items or 2 bunches
And zero, negative or missing quantities, missing units and missing or past dates prevent publication
```

**AC-5 · Prevent accidental disclosure**

```gherkin
Given Aoife is creating or editing an offer and sees privacy reminders beside the description and photos
When she omits a title, description or pickup area, removes the last item photo or enters aoife@example.org or +353 87 123 4567 in the title or description
Then the form identifies the problem and keeps the remaining input without publishing
When a photo is unreadable or processing fails
Then she can replace it or retry and no original becomes public
When a valid photo with GPS metadata is processed
Then preview and published copies contain no embedded metadata, including GPS
```

**AC-6 · Review the exact public version**

```gherkin
Given Aoife creates an offer or changes its title, description, photos or pickup area
When she reaches the mandatory preview
Then she sees the Visitor card and detail with a choice to revise or confirm
And skipping confirmation or changing reviewed content prevents that version going live
When she confirms the current valid version
Then the published view immediately reflects the reviewed content
And changing only quantity, spoil-by date or availability requires no preview
```

**AC-7 · Save safely and retry**

```gherkin
Given 2 kg of apples are published and Aoife changes the quantity to 1 kg
When saving fails
Then Seekers still see 2 kg and Aoife sees her 1 kg edit and a retry action
When retry succeeds
Then Seekers see 1 kg immediately and there is only one offer
And a failed new publication leaves no public listing and keeps the work for retry
```

**AC-9 · Enforce Irish expiry even while paused**

```gherkin
Given apples have a spoil-by date of 30 June 2026
When it is 23:59 in Ireland on 30 June
Then available apples are still discoverable with Expires today
When Irish midnight starts 1 July
Then both available and paused batches disappear from discovery and Member-facing profiles
And only Aoife sees them in My listings marked Expired
And even a previously opened form cannot extend or reactivate them
And she can start a new listing to advertise again
```

#### Implementation and verification

1. Add Produce to the existing form. Require a positive quantity, supported unit and valid spoil-by date. Keep shared privacy checks and optional photo processing. Show a placeholder and verify publication with no photo.
2. Evaluate the Irish calendar date from a controllable clock at read and write time. Keep today inclusive and show Expires today. Give expiry precedence over manual availability. Recheck on confirmation and reject expired edits.
3. Demonstrate an expired row visible only in My listings, with a route to start a new offer. Exercise eligibility in SQL now and through profile and discovery reads in T-5 and T-6. Include produce in the closure cleanup fixture.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-3 | ProduceInputs | AC-4, AC-5, AC-6 | unit + browser | Exercise all four units, missing and nonpositive values, today and yesterday. Show placeholder without photo, reject invalid optional photos and require the reviewed valid version. |
| T-3 | ProduceRetry | AC-7 | SQL integration | Interrupt a photo-free save. Retain the quantity and date, retry once and verify a single complete row. |
| T-3 | IrishMidnight | AC-4, AC-9 | unit + SQL | Test available and paused batches before and at Irish midnight in June and December using a fake clock. Verify warning, owner-only expiry and rejected late confirmation. |

Use Rider’s solution build and test tools first when connected. Otherwise build with `dotnet build MarketConnect.slnx` and run `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj` from the root with Docker available. Follow README.md member browser setup and run `npm run test:e2e` in MarketConnect.App.Tests for UI changes. Confirm new browser cases actually run. Inspect modified files in Rider and measure line and branch coverage of changed production files once after test changes per AGENTS.md. Record baseline failures separately.

Use xUnit Story=US-0058 and method-level AC traits for the assertions covered, and equivalent browser case identifiers. Report US-0058 T-3, changed paths, criteria, evidence, counts and residual risks. Follow repository branch and commit instructions only when authorised. Leave planning files and publishing to their owners.

**Stop conditions** · Stop if the clock or SQL path cannot express the same Irish boundary or new units would change the approved rules. Pause affected work on missing prerequisites, conflicting access rules or changes beyond scope. Report the evidence and continue independent checks.

### T-4 — Edit, pause and restore owned offers

**US-0058 · AC-5, AC-6, AC-7, AC-8, AC-9, AC-15 · Human Tight-Loop · Tests under Scenario Review · M / High confidence**

**Depends on** T-3 supplies both kinds and the common expiry rule.

**Outcome** Aoife can pause an offer immediately and retry edits without overwriting the published version.

**Ownership** Every edit, photo replacement and availability change must enforce ownership and current state. Risk ratings for security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively are H/M/L/M/M/H. No confidence adjustment. Human pairing applies throughout. The decisions and their checks share one access boundary, so no independent delegation is proposed.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read applicable repository instructions and planning-docs/iterations/mvp/03-discover/story.md revision 1. Observed starting points include MarketConnect.App/MemberAuthentication.cs, MarketConnect.App/SharingProfiles.cs, MarketConnect.Domain/ProfileWriteDenial.cs, MarketConnect.App/Pages/Profile.cshtml and T-2/T-3 listing writes. References to earlier M3 tasks are planned dependencies. Verify them in the target checkout.

**Proposed changes** · MarketConnect.App/Pages/Listings/Edit, commands on Mine and version checks in the Sharing write path. Extend Domain/Data only for listing state, concurrency and audit support. Add the checks below to MarketConnect.App.Tests. Keep changes within these responsibilities. Preserve existing profile privacy, session freshness, unrelated edits and M2 behaviour.

**Before writing tests** · Pair on the field comparison, owner predicate, safe denial audit and concurrent expiry. Compare stored versions and evidence from two Member sessions before accepting changes. Resume on agreement. Characterise any uncovered existing behaviour first.

#### Acceptance criteria for US-0058 T-4

The complete scenarios below define the end state. Implement the portion in the ordered steps and tests. Later surfaces are verified by their owning tasks.

**AC-5 · Prevent accidental disclosure**

```gherkin
Given Aoife is creating or editing an offer and sees privacy reminders beside the description and photos
When she omits a title, description or pickup area, removes the last item photo or enters aoife@example.org or +353 87 123 4567 in the title or description
Then the form identifies the problem and keeps the remaining input without publishing
When a photo is unreadable or processing fails
Then she can replace it or retry and no original becomes public
When a valid photo with GPS metadata is processed
Then preview and published copies contain no embedded metadata, including GPS
```

**AC-6 · Review the exact public version**

```gherkin
Given Aoife creates an offer or changes its title, description, photos or pickup area
When she reaches the mandatory preview
Then she sees the Visitor card and detail with a choice to revise or confirm
And skipping confirmation or changing reviewed content prevents that version going live
When she confirms the current valid version
Then the published view immediately reflects the reviewed content
And changing only quantity, spoil-by date or availability requires no preview
```

**AC-7 · Save safely and retry**

```gherkin
Given 2 kg of apples are published and Aoife changes the quantity to 1 kg
When saving fails
Then Seekers still see 2 kg and Aoife sees her 1 kg edit and a retry action
When retry succeeds
Then Seekers see 1 kg immediately and there is only one offer
And a failed new publication leaves no public listing and keeps the work for retry
```

**AC-8 · Pause and resume**

```gherkin
Given Aoife has an available drill and unexpired apples
When she marks either offer Unavailable in My listings
Then it leaves search and browse but remains labelled Unavailable on her Member-facing profile and in My listings
And she can edit it without making it available
When she restores availability before any expiry
Then it returns to search and neither state offers permanent removal
```

**AC-9 · Enforce Irish expiry even while paused**

```gherkin
Given apples have a spoil-by date of 30 June 2026
When it is 23:59 in Ireland on 30 June
Then available apples are still discoverable with Expires today
When Irish midnight starts 1 July
Then both available and paused batches disappear from discovery and Member-facing profiles
And only Aoife sees them in My listings marked Expired
And even a previously opened form cannot extend or reactivate them
And she can start a new listing to advertise again
```

**AC-15 · Enforce ownership on every change**

```gherkin
Given Dara is not the owner of Aoife’s drill
When he requests her private preview, attempts to edit it or submits an availability change
Then he receives no private content, no change is saved and protected write denials follow the existing audit convention
When a Visitor attempts publication or Aoife’s session expires before confirmation
Then sign-in is required before publication and no change is made
And a failed session check cannot grant access or commit a pending change
```

#### Implementation and verification

1. Use a fresh server read to classify changes. Reuse preview for any sensitive field, including mixed edits and photo order. Direct-save only quantity, spoil-by date and availability when valid. Require ownership, a fresh session and antiforgery on each write.
2. Retain the previous published version and recoverable inputs on failure. Reject stale confirmation and recheck expiry on save. Demonstrate retry and a second Member’s denied change with redacted audit evidence.
3. Pause and restore either kind from My listings, preserving Unavailable on edit. Verify discovery eligibility and profile status through read fixtures. Do not expose permanent removal. T-5 and T-6 verify the public and Member surfaces.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-4 | SensitiveEdit | AC-5, AC-6 | host + browser | Change each sensitive field and a mixed set. Require fresh preview, revalidate replacement photos and contact text. Save valid quantity or date alone directly. |
| T-4 | EditRollback | AC-7 | SQL + browser | Fail a 2 kg to 1 kg edit. Verify a separate reader still sees 2 kg and editor retains 1 kg. Retry and read 1 kg once. |
| T-4 | PauseAndExpire | AC-8, AC-9 | SQL + browser | Edit while paused and restore both kinds. Cross midnight in a stale form. Reject extension and reactivation, offer new listing only. No permanent removal. |
| T-4 | EditAuthority | AC-15 | host integration | Use foreign owner, expired session and stale versions for edit and toggle. Assert no mutation, no private fields and appropriate audit without submitted content. |

Use Rider’s solution build and test tools first when connected. Otherwise build with `dotnet build MarketConnect.slnx` and run `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj` from the root with Docker available. Follow README.md member browser setup and run `npm run test:e2e` in MarketConnect.App.Tests for UI changes. Confirm new browser cases actually run. Inspect modified files in Rider and measure line and branch coverage of changed production files once after test changes per AGENTS.md. Record baseline failures separately.

Use xUnit Story=US-0058 and method-level AC traits for the assertions covered, and equivalent browser case identifiers. Report US-0058 T-4, changed paths, criteria, evidence, counts and residual risks. Follow repository branch and commit instructions only when authorised. Leave planning files and publishing to their owners.

**Stop conditions** · Stop on an owner bypass, audit leakage, stale write or a need to implement later loan locks. Pause affected work on missing prerequisites, conflicting access rules or changes beyond scope. Report the evidence and continue independent checks.

### T-5 — Find nearby listings as a Visitor or Member

**US-0058 · AC-2, AC-10, AC-11, AC-12, AC-14 · Human Tight-Loop · Tests under Scenario Review · L / Medium confidence**

**Depends on** T-4 supplies eligibility, current offer state and reviewed public content.

**Outcome** Maeve can judge distance and inspect a real offer without registering or exposing a private address.

**Ownership** Anonymous reads are an exception to the protected folder. Disclosure and distance filtering share the same result set. Risk ratings for security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively are H/H/L/H/M/H. No confidence adjustment. Human pairing applies throughout. The decisions and their checks share one access boundary, so no independent delegation is proposed.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-fable-5-2 | high | claude-fable-5-2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

#### Scope and review

Read applicable repository instructions and planning-docs/iterations/mvp/03-discover/story.md revision 1. Observed starting points include MarketConnect.App/MemberAuthentication.cs, MarketConnect.App/Program.cs, MarketConnect.App/Pages/Index.cshtml, MarketConnect.App/Pages/Profile.cshtml, MarketConnect.Data/MarketConnectDbContext.cs and T-2 Visitor preview. References to earlier M3 tasks are planned dependencies. Verify them in the target checkout.

**Proposed changes** · MarketConnect.App/Pages/Discover and Listings/Details, restricted delivery of eligible processed photos and a Sharing search query. Reuse T-1 locality data and the T-3 clock. Add the checks below to MarketConnect.App.Tests. Keep changes within these responsibilities. Preserve existing profile privacy, session freshness, unrelated edits and M2 behaviour.

**Before writing tests** · Pair on the anonymous route allowlist and returned fields. Inspect HTML, response data, image access, protected routes and SQL boundary results in a signed-out browser before opening access. Resume on agreement. Characterise any uncovered existing behaviour first.

#### Acceptance criteria for US-0058 T-5

The complete scenarios below define the end state. Implement the portion in the ordered steps and tests. Later surfaces are verified by their owning tasks.

**AC-2 · Separate a search from a preference**

```gherkin
Given Dara has saved Maynooth or has no saved locality
When he temporarily searches Celbridge
Then listings use Celbridge and his saved preference remains unchanged
And Member summaries use only saved profile locations
And an unrecognised locality offers correction without replacing a valid choice
```

**AC-10 · Find nearby offers**

```gherkin
Given Maeve selects Maynooth from locality suggestions or Dara starts with Maynooth saved
And available offers lie at 0, 5, 10 and 11 km from its centre
When either opens the default search
Then the first three appear nearest first within 10 km, with "In your area" for Maynooth and "About 5 km away" for the second
When the Seeker combines Items and "cordless"
Then matching titles and descriptions are included and produce is excluded
And changing to All or Produce applies that choice with distance ordering preserved
And a second origin recalculates both inclusion and order using pickup locality centres
```

**AC-11 · Inspect an offer anonymously**

```gherkin
Given Maeve is signed out and Aoife has Private profile enabled
When Maeve opens a drill card and its detail without registering
Then the card shows the first photo, title, kind, short description, pickup locality and approximate distance
And detail shows all published photos and the full description
And produce shows quantity, unit and spoil-by date on both surfaces with a placeholder when no photo exists
And the only Sharer information is display name, reputation summary and approximate area
And neither response supplies private account fields, contact details, exact addresses, precise coordinates, verification, vouches or a profile link
And direct profile access still requires sign-in
```

**AC-12 · Widen deliberately**

```gherkin
Given Maeve searches for Produce matching "apples" within 10 km and the nearest match lies 18 km away
When the search completes
Then she sees a quiet-area message and an offer to widen to 25 km without automatic expansion
When she selects 25 km, then 50 km, then 100 km
Then each search preserves the locality, keyword and kind and includes matches up to that radius nearest first with approximate distances
And zero matches at 100 km offers a change of locality or filters with no wider option
```

**AC-14 · Recover from stale results and errors**

```gherkin
Given Maeve has a filtered search open
When a listing becomes unavailable or expires before she opens its result
Then she sees that the offer is no longer available and can return to her search
And expired content and photos are withheld from other readers
When locality lookup or search fails
Then she sees a retry action with her choices intact instead of a quiet-area message
And while a search is pending she can tell it is still running
```

#### Implementation and verification

1. Keep folder protection. Allow only specific public reads. Give Visitors a direct Discover entry and Members a navigation link. Share the Visitor view with preview. Resolve a temporary choice before a saved origin. Never write profile settings during search.
2. Select eligible rows first. Apply kind and title-or-description keyword together. Calculate centre distance before rounding, include the boundary, order nearest first with stable ties. Verify realistic volume against SQL. Preserve search state on back and widen only on request.
3. Show pending, quiet, maximum-radius, invalid locality and retry states. Recheck eligibility on old detail and photo URLs. Suppress private fields in the response itself. Verify a Visitor cannot open profile, editing or private preview routes.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-5 | OriginAndRanking | AC-2, AC-10 | SQL integration | Use controlled centres at 0, 5, 10 and 11 km and two origins. Check inclusive raw cutoff, stable ties, same-locality wording and saved preference unchanged. |
| T-5 | FilterAndWiden | AC-10, AC-12 | browser | Match title and description separately, combine with kind, widen 10 to 25 to 50 to 100 and return from detail. Verify order, retained filters, no automatic expansion and no further option. |
| T-5 | VisitorResponse | AC-11 | host + browser | Compare preview, card, detail and image responses for both privacy modes and both kinds. Assert summaries, photo order and placeholders. Inspect raw output for restricted fields and verify profile challenge. |
| T-5 | RecoverSearch | AC-12, AC-14 | host + browser | Delay lookup, fail search, then return zero results at 100 km. Distinguish pending, retry and quiet states. Pause or expire an open result and revisit detail and image links. |

Use Rider’s solution build and test tools first when connected. Otherwise build with `dotnet build MarketConnect.slnx` and run `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj` from the root with Docker available. Follow README.md member browser setup and run `npm run test:e2e` in MarketConnect.App.Tests for UI changes. Confirm new browser cases actually run. Inspect modified files in Rider and measure line and branch coverage of changed production files once after test changes per AGENTS.md. Record baseline failures separately.

Use xUnit Story=US-0058 and method-level AC traits for the assertions covered, and equivalent browser case identifiers. Report US-0058 T-5, changed paths, criteria, evidence, counts and residual risks. Follow repository branch and commit instructions only when authorised. Leave planning files and publishing to their owners.

**Stop conditions** · Stop if anonymous access must spread beyond discovery reads, private data is serialized, or filtering depends on downloading the full catalogue of listings. Pause affected work on missing prerequisites, conflicting access rules or changes beyond scope. Report the evidence and continue independent checks.

### T-6 — Show Member trust and profile offers

**US-0058 · AC-1, AC-2, AC-8, AC-9, AC-13, AC-14 · Agent-Assisted · Tests under Scenario Review · M / High confidence**

**Depends on** T-5 supplies cards, detail and public read rules.

**Outcome** Dara can distinguish the trip to collect an offer from the distance to its owner.

**Ownership** Reuses established Member access and profile visibility. Two distance meanings and missing trust data need review. Risk ratings for security, blast radius, reversal difficulty, lack of precedent, oracle ambiguity and regression risk respectively are M/M/L/M/M/M. No confidence adjustment.

| Harness | Implementation or pairing | Effort | Test writing or review | Effort |
|---|---|---|---|---|
| Claude Code | claude-sonnet-5-5 | medium | claude-sonnet-5-5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

#### Scope and review

Read applicable repository instructions and planning-docs/iterations/mvp/03-discover/story.md revision 1. Observed starting points include MarketConnect.App/Pages/Profile.cshtml, MarketConnect.App/SharingProfiles.cs, MarketConnect.App/MemberAuthentication.cs and T-5 card and detail views. References to earlier M3 tasks are planned dependencies. Verify them in the target checkout.

**Proposed changes** · Member summary and profile listing sections in MarketConnect.App with the existing Sharing read model. Use MarketConnect.App.Tests for two-session checks. Add the checks below to MarketConnect.App.Tests. Keep changes within these responsibilities. Preserve existing profile privacy, session freshness, unrelated edits and M2 behaviour.

**Before writing tests** · Review side-by-side Visitor, other Member and owner renders with Private profile on and off. Agree labels for two distances and missing trust data before test implementation. Resume on agreement. Characterise any uncovered existing behaviour first.

#### Acceptance criteria for US-0058 T-6

The complete scenarios below define the end state. Implement the portion in the ordered steps and tests. Later surfaces are verified by their owning tasks.

**AC-1 · Prompt once**

```gherkin
Given Dara has no saved locality and has never dismissed the location prompt
When he views Aoife’s profile
Then he sees no Member distance and one invitation to set a locality
When he dismisses it and signs in again on another device
Then the invitation stays dismissed and he can still save Maynooth on his own profile
```

**AC-2 · Separate a search from a preference**

```gherkin
Given Dara has saved Maynooth or has no saved locality
When he temporarily searches Celbridge
Then listings use Celbridge and his saved preference remains unchanged
And Member summaries use only saved profile locations
And an unrecognised locality offers correction without replacing a valid choice
```

**AC-8 · Pause and resume**

```gherkin
Given Aoife has an available drill and unexpired apples
When she marks either offer Unavailable in My listings
Then it leaves search and browse but remains labelled Unavailable on her Member-facing profile and in My listings
And she can edit it without making it available
When she restores availability before any expiry
Then it returns to search and neither state offers permanent removal
```

**AC-9 · Enforce Irish expiry even while paused**

```gherkin
Given apples have a spoil-by date of 30 June 2026
When it is 23:59 in Ireland on 30 June
Then available apples are still discoverable with Expires today
When Irish midnight starts 1 July
Then both available and paused batches disappear from discovery and Member-facing profiles
And only Aoife sees them in My listings marked Expired
And even a previously opened form cannot extend or reactivate them
And she can start a new listing to advertise again
```

**AC-13 · Compare travel and trust**

```gherkin
Given Dara and Aoife have saved localities 20 km apart and her drill pickup is 5 km from Dara
When Dara views its card and detail as a Member
Then he sees about 5 km for pickup and a link to Aoife’s profile
And her Member summary uses about 20 km alongside verification, reputation and vouches
And pickup and Member distances are clearly distinguished wherever both appear
When either profile lacks a location
Then the Member distance is omitted and no exact address or contact field is disclosed
And empty trust data never implies verification, a rating or a vouch
```

**AC-14 · Recover from stale results and errors**

```gherkin
Given Maeve has a filtered search open
When a listing becomes unavailable or expires before she opens its result
Then she sees that the offer is no longer available and can return to her search
And expired content and photos are withheld from other readers
When locality lookup or search fails
Then she sees a retry action with her choices intact instead of a quiet-area message
And while a search is pending she can tell it is still running
```

#### Implementation and verification

1. Use the existing authenticated view boundary. Add Member-only profile links and verification, reputation and vouch summaries to cards and detail. Use real available values and honest empty states. Do not invent trust scores.
2. Compute profile distance only from both saved localities. Keep temporary search distance tied to pickup. Repeat with one missing location and a dismissed prompt.
3. List Available and labelled Unavailable offers on Member-facing profiles. Exclude expired content, including photos. Verify old search results recover correctly and public responses stay unchanged. Repeat the M3 demonstration with narrow screens and keyboard navigation.

| Task | Proposed check | Criteria | Level | Arrange and verify |
|---|---|---|---|---|
| T-6 | TwoDistances | AC-1, AC-2, AC-13 | integration + browser | Use 5 km pickup and 20 km Member distance, then change temporary origin and remove either saved locality. Check labels, omission, prompt persistence and unchanged saved locations. |
| T-6 | ProfileVisibility | AC-8, AC-9, AC-13, AC-14 | SQL + browser | Open owner, other Member and Visitor sessions. Compare available, paused, restored and expired rows, stale links, photo visibility and trust fields without fabricated values. |
| T-6 | AccessibleJourney | AC-13, AC-14 | manual | Record viewport, keyboard route, focus on retry, readable status without colour and distinguishable distance labels. Attach redacted observations for the tested SHA. |

Use Rider’s solution build and test tools first when connected. Otherwise build with `dotnet build MarketConnect.slnx` and run `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj` from the root with Docker available. Follow README.md member browser setup and run `npm run test:e2e` in MarketConnect.App.Tests for UI changes. Confirm new browser cases actually run. Inspect modified files in Rider and measure line and branch coverage of changed production files once after test changes per AGENTS.md. Record baseline failures separately.

Use xUnit Story=US-0058 and method-level AC traits for the assertions covered, and equivalent browser case identifiers. Report US-0058 T-6, changed paths, criteria, evidence, counts and residual risks. Follow repository branch and commit instructions only when authorised. Leave planning files and publishing to their owners.

**Stop conditions** · Stop if a new access rule, trust calculation, identity claim or broader profile exposure is needed. Return security changes for human review. Pause affected work on missing prerequisites, conflicting access rules or changes beyond scope. Report the evidence and continue independent checks.

## Completion

Prefer Rider for solution builds and tests. The CLI fallback is the root build and full `dotnet test MarketConnect.slnx` suite. Confirm the adapter discovers the new xUnit traits before relying on `--filter "Story=US-0058"`. Run browser checks separately with Docker, the .NET development certificate, ports 15501 and 15510 free, disposable SQL Server and Mailpit. In MarketConnect.App.Tests run `npm ci`, `npm run install:browser` and `npm run test:e2e`. Check the runner includes the new scenarios. Retain the existing M1 and M2 regressions.

Repeat the [M3 demonstration](../03-discover.md#demonstration) with two origins, two kinds and both audiences. Capture redacted screenshots, keyboard and narrow-screen observations, Irish boundary instants and assertion results. Record the actual merged commits or PR mappings per task, test counts, skipped cases and exact SHA. Require reviewed assertions for all criteria, completed dependencies and no blocking drift. Mark Done only after verified Sync on a clean merged default-branch revision with all required checks passing.

## Gaps and observations

The requirements are confirmed. The following implementation choices need evidence before the affected work ships.

| Question | Proposed assumption and evidence needed | Impact |
|---|---|---|
| Which localities and centres can be distributed? | Prefer an approved local catalogue with stable identifiers and disambiguating county names. Verify coverage and reuse terms. Use controlled fixtures for tests. | T-1, T-5. Blocks production catalogue selection. |
| Where do photos live? | Evaluate private storage in MarketConnectDb first. Check size limits, processing library, cleanup and retry behaviour before accepting uploads. | T-2, T-3. Blocks production photo handling. |
| How does closure remove new Sharing records? | Verify the M2 erasure path against listings, staged and published photos, locality and prompt state. Confirm no identifying content survives closure. | T-2, T-3. Blocks joint release with closure until proved. |
| What rounding and quantity rules apply? | Propose nearest whole km for display, exact centre distances for inclusion, decimal kg and litres, whole items and bunches. Agree boundary examples before tests. | T-3, T-5. Affects boundary assertions only. |

T-4 must reuse the agreed quantity rules, and T-6 must reuse distance rounding. Keep photo drafts out of public storage and logs. A privacy reminder and preview cannot guarantee removal of addresses visible in pixels or arbitrary prose.

## Verification summary

Six approved tasks, three per implementation tier, all with Scenario Review. Fifteen scenarios map to planned evidence. The original task descriptions and proposed checks are retained as planned. See [traceability](traceability.md) for implemented checks, merged evidence and verification limits.

# US-0063 — Complete a produce collection and review it — Implementation plan

**Story:** [US-0063](story.md) · [Evidence snapshot](traceability.md)

**planned_against_revision:** 2

**Scan:** Local main `1fd444d6982580acce744407de4023b017b36090`, 17 December 2026 at 09:21 Dublin time. Cached origin/main `c8daa8183ed8ab9ef3246e15cec2e2ba8f9cb6eb` is behind local main. Remote freshness unknown. Worktree contains planning edits including unrelated M2 and M7 documents. No production drift since the [M8 scan](../solution-map.md#m8-planning-supplement).

## Overall model pairing

Use one harness. Recommendations follow the Aspire Story Planner model matrix dated 2026-12-14. Availability in individual accounts has not been checked. The human owns the critical decisions and reviews the assertions before test writing.

| Harness | Pairing and plan review | Assisted implementation and scenario design | Writing agreed tests |
|---|---|---|---|
| Claude Code | Claude Fable 5.2 high | Claude Sonnet 5.5 medium | Claude Sonnet 5.5 low |
| Codex CLI | gpt-6.3-astra high | gpt-6.2-sol medium | gpt-6.1-terra medium |
| Antigravity | Gemini 4 Carbon high | Gemini 4 Neon (Medium) medium | Gemini 4 Hydrogen (Low) low |

## Story and decisions

Sarah and James confirm the same physical collection. The first confirmation freezes accepted terms and withdraws pending changes while preserving cancellation. The second completes produce directly, closes the listing and starts a 14-day feedback window. M7 still governs changes before confirmation. M9 owns loan activation. [Original criteria and M8 refinements](story.md#5-user-stories) distinguish submission from publication and permit later editing.

## Journey flow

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

## Interaction sequence

These are proposed interactions on the existing member host, workflow and clock.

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

## Solution context

| Observed in the repository | Planned use |
|---|---|
| MarketConnect.Domain/Exchange.cs and Listing.cs | Preserve Agreed with one confirmation so the M7 active hold and deletion blocker still apply. Add Completed separately from forced Closed. Paused alone cannot represent final collection. |
| MarketConnect.Data/ExchangeWorkflow.cs and ExchangeWorkflow.Obligations.cs | Follow Atomic, locked rechecks, version tokens and EndAsync. Reuse party-scoped reads. Check ListingVisibility.cs and all direct writes independently. |
| MarketConnect.Data/MarketConnectDbContext.cs and Migrations/20261216230721_ExchangeSafeguards.cs | Add compatible migrations before consuming fields. Test fresh and upgraded databases. Existing rows start without confirmations or reviews. |
| MarketConnect.App/Pages/Exchanges/Details.cshtml, ExchangeClock.cs, Discovery.cs and Pages/Profile.cshtml | Existing Razor Pages, activity and sweep patterns. Keep current session, suspension and antiforgery enforcement. No new role, client, API or Aspire resource. |
| MarketConnect.App.Tests and [M7 plan](../07-agree/implementation-plan.md) | Reuse SQL fixture, controlled time, page host and Playwright runner. Confirm current fixture names before coding. |

**Proposed new identifiers** include MarketConnect.Domain/SharingReview.cs, MarketConnect.Data/ReviewWorkflow.cs, the Review page pair, migration names chosen during implementation, the suites below and MarketConnect.App.Tests/collect.e2e.cjs following agree.e2e.cjs. **Unresolved** real M2 deletion entry point and database retention behaviour require confirmation in T-6. Check retention before committing T-3 foreign keys.

## Test plan

Use unit tests for role, validation and time rules. Use real SQL Server for constraints, isolation, recovery and aggregates. Page tests exercise authentication, binding, antiforgery, ownership and rendered responses. Browser tests demonstrate two separate member sessions, Activity links, refresh and focus. Reuse existing assertions where sufficient. Suite names below are proposed in MarketConnect.App.Tests. Baselines are observed regression candidates and have not been run for M8.

| Row | Criteria | Baseline | New evidence and level | Arrange and verify |
|---|---|---|---|---|
| M8-1 | AC-1, AC-2, AC-3, AC-7, AC-18, AC-19 | Review a two-tab proposal race and the persisted alert count before accepting the guard. If the agreement changed, require a fresh read. Demonstrate first confirmation on an isolated test host and release the public action with T-2. | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests · HandoverTests | SQL + page + browser |
| M8-2 | AC-4, AC-5, AC-6, AC-7, AC-19 | Pair on transaction and lock order first. Prove cancellation wins or completion wins, never both. Then inspect direct URLs, outstanding requests and the obligation query. Stop if a closed listing can reappear. Show the review entry only once submission is available. | ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests · CollectionCompletionTests | SQL + page + browser |
| M8-3 | AC-7, AC-8, AC-9, AC-10, AC-11, AC-18 | Pair on the read and write access matrix before the migration. Prove isolation by direct requests and duplicate races, then review the mobile form and errors. Stop if an author ID supplied by the browser controls access. | ExchangeRulesTests, ExchangePageTests, RequestPageTests · PrivateReviewTests | unit + SQL + page + browser |
| M8-4 | AC-11, AC-12, AC-13, AC-14 | Pair on the time table and visibility predicates. Inspect two concurrent saves against a sweep, then restart after a failed transaction. Stop if one half of a pair can leak or a retry changes the original publication time. | ExchangeClockTests, RequestClockTests · ReviewPublicationTests | unit + SQL + page |
| M8-5 | AC-11, AC-12, AC-15, AC-16, AC-18 | Review before exposing the review link. Compare visitor, private-profile, standard-profile and author responses side by side before and after an edit. Confirm skipped scores do not dilute averages and retries cannot overwrite a newer edit silently. | DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs · ReputationTests | SQL + page + browser |
| M8-6 | AC-17 | Review a missing-profile fixture and the real deletion result separately. If M2 is unavailable, report the remaining cross-story check. Stop any incompatible schema change and reconcile with the M2 owner. | SharingProfileTests, profile.e2e.cjs · ReviewAttributionTests | SQL + page + cross-story browser |

**Outcome checks.** Confirm success after commit only. For expected rejection verify the correct current state, unchanged data and absence of private fields. On failed writes verify rollback and safe retry. For a lost response reload before retrying. Simulate failures in isolated fixtures. Never run destructive tests on shared data.

**Shared handoff for T-1 through T-6.** Read the story, repository instructions, listed paths and matrix row before changes. Limit each task to its named behaviour and supporting wiring, migrations and tests. Establish a green baseline or report existing failures. Review scenarios with the human before writing tests. Use xUnit `[Trait("Story", "US-0063")]` and method-level `[Trait("AC", "AC-19")]` with the applicable ID for each assertion. Register the proposed browser suite in run-profile.cjs using the M7 pattern. Report files, commands, results, remaining risks and task/AC references. Stop affected work if a required contract differs or another feature must change. Follow repository branch and commit practice only when authorised. No publishing is implied.

From the solution root, use Rider build and test discovery when available. CLI verification for each task follows. Start the project's SQL test resources and browser harness prerequisites. Run EF checks after model changes and Admin tests for shared schema, suspension or account changes.

```powershell
dotnet build MarketConnect.slnx
dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build
dotnet test MarketConnect.App.Tests --filter "Story=US-0063"
dotnet test MarketConnect.App.Tests
dotnet test MarketConnect.Admin.Tests
node MarketConnect.App.Tests/run-profile.cjs
```

Confirm nonzero discovery and that the browser runner actually includes the new scenarios. At the end of test changes collect Cobertura in a temporary directory with dotnet-coverage per repository guidance. Report line and branch gaps for changed production files and test consequential omissions. Record keyboard and narrow-screen checks with build, viewport, focus path, textual status and result.

## Tasks and order

Work in order because the same exchange, review and visibility paths change across tasks. Demonstrate intermediate states on a test host. Release T-1 and T-2 together. Coordinate the production rollout with T-3 through T-5 so the first collection gets its full review window. T-6 must prove safe missing-profile rendering before public release. The real erasure demonstration remains a separate dependency.

### T-1 — Confirm collection and freeze terms

**Covers:** AC-1, AC-2, AC-3, AC-7, AC-18, AC-19

**Touches:** Exchange.cs, ExchangeWorkflow.cs, ExchangeClock.cs and Pages/Exchanges/Details.cshtml with its page model. Add confirmation fields and a migration.

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** M / High

**Rationale:** M7 party checks already apply. Changing proposal behaviour and coordinating reminders creates medium regression risk. No confidence adjustment.

**Tests:** M8-1 · HandoverTests alongside ExchangeTermsTests, ExchangeClockTests, ExchangePageTests

**Depends on:** None

**Design constraints:** Show Sarah and James who is waiting. Keep Agreed and the hold with one confirmation. Under the existing version and lock checks, persist actor, instant and agreed proposal, withdraw pending changes and alert the other member once. Disable and reject renegotiation. Keep EndAsync and suspension closure working. Recheck eligibility at the 24-hour sweep. Preserve the existing exchange activity link.

**Assisted review point** · Review a two-tab proposal race and the persisted alert count before accepting the guard. If the agreement changed, require a fresh read. Demonstrate first confirmation on an isolated test host and release the public action with T-2.

**Models and thinking effort** · Use the implementation model for scenario design and the test model after review.

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

**US-0063 / T-1 handoff** · Apply the shared verification and scope instructions above. Demonstrate M8-1 with the following acceptance checks. For shared criteria verify the part owned here and rerun the complete scenario when its other tasks land.

**AC-1 — Confirm deliberately**

```gherkin
Given Sarah and James agreed two bags of apples
When either opens the action on exchange details
Then Sarah sees “I've handed over the produce” or James sees “I've collected the produce” according to role
And the inline step warns that confirmation by both ends cancellation
And Go back records nothing and returns focus to the action
```

**AC-2 — Wait for the other person**

```gherkin
Given James confirms first at 10:00 on 1 December
When either party opens the exchange
Then both see James confirmed and Sarah outstanding in text, with the listing held
And Sarah has one immediate activity link and James cannot confirm for her
And reversing the order reverses the names and alert recipient
```

**AC-3 — Remind once**

```gherkin
Given only James has confirmed since 10:00 on 1 December
When the clock runs before, at and repeatedly after 10:00 on 2 December
Then no reminder appears early and Sarah receives exactly one when due if still outstanding
And completion, cancellation or forced closure suppresses future reminders
And time alone never completes the exchange
```

**AC-7 — Protect the exchange**

```gherkin
Given a signed-out visitor, an unrelated Member or a suspended party has the exchange link
When they open or post a confirmation or review
Then existing sign-in, access denial or suspension handling prevents private disclosure and writes
And even a party cannot confirm a negotiating exchange or complete a tool through this produce action
```

**AC-18 — Support mobile and keyboard use**

```gherkin
Given James opens details and the review form on a narrow screen or using a keyboard
When he confirms, selects stars, clears an optional rating and saves
Then controls have accessible names, visible focus and usable touch targets without horizontal scrolling
And pending, saving, validation and success states are conveyed in text without colour alone
And repeated taps while saving cannot create extra actions
```

**AC-19 — Freeze the agreed terms**

```gherkin
Given Sarah and James agreed two bags and a proposal for three bags is pending
When either party first confirms collection against the two-bag agreement
Then the pending proposal is withdrawn and both see two bags as fixed
And neither can propose or accept a change, including from an older tab
And either can still cancel with a reason until both confirm
And if a changed agreement won the race, the stale confirmation fails and the member must review the new terms
```

### T-2 — Complete produce and close the listing atomically

**Covers:** AC-4, AC-5, AC-6, AC-7, AC-19

**Touches:** Exchange.cs, Listing.cs, ExchangeWorkflow.cs, ExchangeWorkflow.Obligations.cs, ListingVisibility.cs, request acceptance, listing management and exchange details. Add completion and permanent collection fields with a migration.

**Ownership:** Implementation Human Tight-Loop · Tests Scenario Review

**Complexity / confidence:** L / High

**Rationale:** Permanent closure spans discovery, requests and deletion obligations. Reversing an erroneous completion is high risk. No confidence adjustment.

**Tests:** M8-2 · CollectionCompletionTests alongside ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests

**Depends on:** T-1 for the frozen agreement

**Design constraints:** Keep cancellation with reason available up to the second distinct confirmation. Lock and recheck the same agreed proposal, current version, produce kind and parties. Store Completed, the completion instant and durable listing closure together. Release the obligation without exposing the listing. Reject stale resume, edit, request, acceptance and cancellation routes. Keep history reachable and tool behaviour unchanged.

**Human pairing and verification increments** · Pair on transaction and lock order first. Prove cancellation wins or completion wins, never both. Then inspect direct URLs, outstanding requests and the obligation query. Stop if a closed listing can reappear. Show the review entry only once submission is available.

**Models and thinking effort** · Pair on implementation and test design. Keep the transaction and access checks together. No separately delegated changes.

| Harness | Implementation pairing | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Fable 5.2 | high | Claude Fable 5.2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

**US-0063 / T-2 handoff** · Apply the shared verification and scope instructions above. Demonstrate M8-2 with the following acceptance checks. For shared criteria verify the part owned here and rerun the complete scenario when its other tasks land.

**AC-4 — Cancel while waiting**

```gherkin
Given Sarah has confirmed and James has not
When either party cancels with an M7 reason
Then the exchange is Cancelled, the other party is alerted and the hold ends subject to normal listing visibility
And neither can confirm or review it
```

**AC-5 — Complete once**

```gherkin
Given Sarah has confirmed an agreed produce exchange
When James confirms and refreshes the page
Then both see Completed with a review option and no return, loan clock or active obligation
And the closed listing cannot reappear in discovery, be resumed, requested or accepted from an older request
And a stale cancellation is refused with a completion explanation and no tool return link
```

**AC-6 — Resolve races and failures**

```gherkin
Given James has a pending collection open in two tabs
When confirmation races cancellation or a repeated confirmation
Then only one terminal outcome commits and both tabs can reload the same result
And replay by one person never counts twice or emits duplicate alerts
And a failed transaction leaves no partial confirmation, closure or alert and offers a safe retry
```

**AC-7 — Protect the exchange**

```gherkin
Given a signed-out visitor, an unrelated Member or a suspended party has the exchange link
When they open or post a confirmation or review
Then existing sign-in, access denial or suspension handling prevents private disclosure and writes
And even a party cannot confirm a negotiating exchange or complete a tool through this produce action
```

**AC-19 — Freeze the agreed terms**

```gherkin
Given Sarah and James agreed two bags and a proposal for three bags is pending
When either party first confirms collection against the two-bag agreement
Then the pending proposal is withdrawn and both see two bags as fixed
And neither can propose or accept a change, including from an older tab
And either can still cancel with a reason until both confirm
And if a changed agreement won the race, the stale confirmation fails and the member must review the new terms
```

### T-3 — Submit private role-specific reviews

**Covers:** AC-7, AC-8, AC-9, AC-10, AC-11, AC-18

**Touches:** ExchangeRules in Exchange.cs, MarketConnectDbContext.cs, exchange details. Add SharingReview.cs, ReviewWorkflow.cs, a migration and Pages/Exchanges/Review.cshtml with page model.

**Ownership:** Implementation Human Tight-Loop · Tests Scenario Review

**Complexity / confidence:** L / High

**Rationale:** New ownership predicates and private reads have high security sensitivity. No confidence adjustment.

**Tests:** M8-3 · PrivateReviewTests alongside ExchangeRulesTests, ExchangePageTests, RequestPageTests

**Depends on:** T-2 for the completion instant and parties

**Design constraints:** Define eligibility for completed produce and protect reads and writes by current member. Derive recipient and role from the exchange. Enforce one review per exchange and author in SQL. Validate the overall score, optional role fields and trimmed nonblank text server-side. Reject late creation. Allow private author edits. Show name, deadline, Maybe later and retry. Keep publication and public entry disabled until T-4 and T-5 support the full promise.

**Human pairing and verification increments** · Pair on the read and write access matrix before the migration. Prove isolation by direct requests and duplicate races, then review the mobile form and errors. Stop if an author ID supplied by the browser controls access.

**Models and thinking effort** · Pair on implementation and test design. Keep the transaction and access checks together. No separately delegated changes.

| Harness | Implementation pairing | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Fable 5.2 | high | Claude Fable 5.2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

**US-0063 / T-3 handoff** · Apply the shared verification and scope instructions above. Demonstrate M8-3 with the following acceptance checks. For shared criteria verify the part owned here and rerun the complete scenario when its other tasks land.

**AC-7 — Protect the exchange**

```gherkin
Given a signed-out visitor, an unrelated Member or a suspended party has the exchange link
When they open or post a confirmation or review
Then existing sign-in, access denial or suspension handling prevents private disclosure and writes
And even a party cannot confirm a negotiating exchange or complete a tool through this produce action
```

**AC-8 — Ask only relevant questions**

```gherkin
Given James opens the review form after collection
When he rates Sarah's overall performance 4 out of 5 and writes “Ready at the agreed time”
Then he can optionally score communication, punctuality, friendliness and respect, accuracy of listing description, and quality and condition of produce
And Sarah sees only the first three optional aspects when rating James
And all scores use whole stars from 1 to 5 and the form explains named publication and the exact deadline before submission
```

**AC-9 — Validate and recover**

```gherkin
Given Sarah is completing her review on a phone
When she omits the overall score, enters only spaces or 501 characters, or sends a forbidden aspect or score of 6
Then the form identifies each invalid field and keeps valid input without saving
And an independent overall score and 1 to 500 characters of nonblank feedback suffice with every aspect skipped
And save errors preserve input for retry and Maybe later submits nothing
```

**AC-10 — Restrict review authorship**

```gherkin
Given Sarah has one review of James for the completed collection
When she retries creation or James attempts to change her review
Then there is still one unchanged review from Sarah for this exchange and James can write only his own
And direct submissions for negotiating, agreed, pending, cancelled, abandoned or forcibly closed exchanges fail
```

**AC-11 — Keep the first review private**

```gherkin
Given Sarah submits on day 3 and James has not submitted
When Sarah returns and edits her feedback
Then only Sarah sees the latest version and its pending publication status
And James, other Members and visitors cannot obtain its content or scores from pages, alerts or aggregates
```

**AC-18 — Support mobile and keyboard use**

```gherkin
Given James opens details and the review form on a narrow screen or using a keyboard
When he confirms, selects stars, clears an optional rating and saves
Then controls have accessible names, visible focus and usable touch targets without horizontal scrolling
And pending, saving, validation and success states are conveyed in text without colour alone
And repeated taps while saving cannot create extra actions
```

### T-4 — Publish together or at the deadline

**Covers:** AC-11, AC-12, AC-13, AC-14

**Touches:** ExchangeClock.cs and proposed ReviewWorkflow.cs. Add publication timestamps, durable reminder keys and due-work lookup where needed.

**Ownership:** Implementation Human Tight-Loop · Tests Scenario Review

**Complexity / confidence:** L / High

**Rationale:** Publication discloses private feedback irreversibly. Time and concurrent writers affect the same visibility boundary. No confidence adjustment.

**Tests:** M8-4 · ReviewPublicationTests alongside ExchangeClockTests, RequestClockTests

**Depends on:** T-3 for review storage and author checks

**Design constraints:** Use one server clock and serialise submission, editing and release per exchange. Recheck time after locking. Before 14 elapsed days accept the second distinct review and release both in one transaction. At or after cutoff refuse new submissions and release any lone review on the due sweep. At day 12 alert eligible missing authors once. Skip expired reminders, retry failed batches and avoid starving later exchanges. Require published status in every non-author projection.

**Human pairing and verification increments** · Pair on the time table and visibility predicates. Inspect two concurrent saves against a sweep, then restart after a failed transaction. Stop if one half of a pair can leak or a retry changes the original publication time.

**Models and thinking effort** · Pair on implementation and test design. Keep the transaction and access checks together. No separately delegated changes.

| Harness | Implementation pairing | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Fable 5.2 | high | Claude Fable 5.2 | high |
| Codex CLI | gpt-6.3-astra | high | gpt-6.3-astra | high |
| Antigravity | Gemini 4 Carbon | high | Gemini 4 Carbon | high |

**US-0063 / T-4 handoff** · Apply the shared verification and scope instructions above. Demonstrate M8-4 with the following acceptance checks. For shared criteria verify the part owned here and rerun the complete scenario when its other tasks land.

**AC-11 — Keep the first review private**

```gherkin
Given Sarah submits on day 3 and James has not submitted
When Sarah returns and edits her feedback
Then only Sarah sees the latest version and its pending publication status
And James, other Members and visitors cannot obtain its content or scores from pages, alerts or aggregates
```

**AC-12 — Publish together**

```gherkin
Given Sarah's private review exists and James submits before the deadline
When the second submission commits
Then both reviews become visible together on the respective counterparties' profiles with their authors' display names
And concurrent submissions or retries produce one contribution per author without revealing feedback early
```

**AC-13 — Remind at 48 hours remaining**

```gherkin
Given collection completed on 1 December at 10:00 UTC
When the clock processes 13 December at 10:00 UTC more than once
Then each eligible party still without a submission receives one reminder linking to the exchange
And nobody is reminded early, after submitting or once the window closes
```

**AC-14 — Close submissions at the deadline**

```gherkin
Given collection completed on 1 December at 10:00 UTC
When a first submission arrives just before, exactly at or after 15 December at 10:00 UTC
Then only the one before the deadline is eligible even if the worker is late
And the deadline sweep publishes a lone review once or publishes nothing if neither submitted
And a returning non-author sees submissions closed and a stale form cannot bypass the deadline
```

### T-5 — Edit published feedback and show reputation

**Covers:** AC-11, AC-12, AC-15, AC-16, AC-18

**Touches:** Profile.cshtml and page model, Discovery.cs, listing details and proposed review form and workflow. Add a shared published reputation query.

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** M / High

**Rationale:** Reuses the reviewed access contracts. Updating several read surfaces has medium blast radius. Reassess ownership if the audience rules must change. No confidence adjustment.

**Tests:** M8-5 · ReputationTests alongside DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs

**Depends on:** T-3 and T-4 for author checks and published-only reads

**Design constraints:** Use the same owner edit path after publication without a creation deadline. Keep original publication and one row, mark published edits with date, and refresh summaries immediately. Average independent overall scores and each supplied aspect separately. Show anonymous visitors aggregate only. Render encoded feedback on both signed-in profile modes. Distinguish no reviews from failure and make older feedback reachable.

**Assisted review point** · Review before exposing the review link. Compare visitor, private-profile, standard-profile and author responses side by side before and after an edit. Confirm skipped scores do not dilute averages and retries cannot overwrite a newer edit silently.

**Models and thinking effort** · Use the implementation model for scenario design and the test model after review.

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

**US-0063 / T-5 handoff** · Apply the shared verification and scope instructions above. Demonstrate M8-5 with the following acceptance checks. For shared criteria verify the part owned here and rerun the complete scenario when its other tasks land.

**AC-11 — Keep the first review private**

```gherkin
Given Sarah submits on day 3 and James has not submitted
When Sarah returns and edits her feedback
Then only Sarah sees the latest version and its pending publication status
And James, other Members and visitors cannot obtain its content or scores from pages, alerts or aggregates
```

**AC-12 — Publish together**

```gherkin
Given Sarah's private review exists and James submits before the deadline
When the second submission commits
Then both reviews become visible together on the respective counterparties' profiles with their authors' display names
And concurrent submissions or retries produce one contribution per author without revealing feedback early
```

**AC-15 — Edit after publication**

```gherkin
Given Sarah's published rating of James is 3 and the deadline has passed
When she returns to the prefilled review, changes it to 5 and saves revised text
Then the same review immediately shows the latest values, Edited and the modification date
And its old scores are replaced in all summaries without changing the review count or reopening the window
```

**AC-16 — Show reputation by audience**

```gherkin
Given James has published overall scores 5 and 3 and only one communication score of 4
When a visitor views a listing and a Member opens James's private or standard profile
Then the public reputation summary shows 4 out of 5 from 2 reviews without review bodies or author details
And the signed-in profile also shows named reviews and communication averaging 4 from one answer
And unrated aspects have no fabricated score and a profile with no published feedback says “No reviews yet”
```

**AC-18 — Support mobile and keyboard use**

```gherkin
Given James opens details and the review form on a narrow screen or using a keyboard
When he confirms, selects stars, clears an optional rating and saves
Then controls have accessible names, visible focus and usable touch targets without horizontal scrolling
And pending, saving, validation and success states are conveyed in text without colour alone
And repeated taps while saving cannot create extra actions
```

### T-6 — Preserve attribution after account erasure

**Covers:** AC-17

**Touches:** Review projection, Profile.cshtml and SharingProfileTests. Reuse ExchangeRules.FormerMember. No changes to the identity host.

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** S / Medium

**Rationale:** The attribution fallback exists. Missing M2 end-to-end evidence creates medium uncertainty about lifecycle integration. No confidence adjustment.

**Tests:** M8-6 · ReviewAttributionTests alongside SharingProfileTests, profile.e2e.cjs

**Depends on:** T-5 for profile projection. M2 for real erasure evidence

**Design constraints:** Resolve the author through the current profile and retain the review if that profile disappears. Suppress stale names, author links and cached identity fields. Check that the migration preserves reviews through the actual deletion contract. Avoid adding an erasure implementation here.

**Assisted review point** · Review a missing-profile fixture and the real deletion result separately. If M2 is unavailable, report the remaining cross-story check. Stop any incompatible schema change and reconcile with the M2 owner.

**Models and thinking effort** · Use the implementation model for scenario design and the test model after review.

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.2-sol | medium | gpt-6.1-terra | medium |
| Antigravity | Gemini 4 Neon (Medium) | medium | Gemini 4 Hydrogen (Low) | low |

**US-0063 / T-6 handoff** · Apply the shared verification and scope instructions above. Demonstrate M8-6 with the following acceptance checks. For shared criteria verify the part owned here and rerun the complete scenario when its other tasks land.

**AC-17 — Respect deletion**

```gherkin
Given Sarah has published a review of James and is eligible for account deletion
When her profile is erased and a Member revisits the review
Then the retained contribution shows “Former member” without her old display name or a working profile link
And James's score and count still include it
```

## Completion

Record merged task evidence, discovered tests and reviewed assertions against every live criterion in [traceability](traceability.md). Run verified Sync on a clean checkout of the merged default-branch SHA, including the browser flow, manual accessibility evidence and real deletion. Missing, skipped, failing or stale required evidence precludes Done. Keep earlier verification history if the implementation changes.

## Gaps and observations

| Item | Evidence needed | Affects | Blocking |
|---|---|---|---|
| M2 integration | Verify actual deletion and retained reviews with [US-0057](../02-account/story.md). Validate the schema against the deletion contract before migration. | T-3, T-6 | Incompatible retention blocks schema work. Missing end-to-end proof blocks AC-17 closure. |
| Existing open requests | Check M7 holds and enforce refusal after collection even through an older request. Preserve historical records. | T-2 | A successful second acceptance blocks release. |
| Clock recovery | Recheck deadlines under lock and demonstrate restart without duplicate effects. | T-1, T-4 | Required for acceptance. |

## Verification summary

Planning only. Six tasks cover all 19 criteria at revision 2. Three Agent-Assisted and three Human Tight-Loop tasks all include Scenario Review. No production changes, live schema inspection or runtime verification.

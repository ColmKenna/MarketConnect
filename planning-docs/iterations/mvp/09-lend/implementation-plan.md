# US-0064 — Lend, extend and return an item — Implementation plan

**Story:** [US-0064](story.md) · [Evidence snapshot](traceability.md)

**planned_against_revision:** 2

**Generated:** 17 December 2026 at 09:36 Dublin time · **Re-planned:** 12:50 for revision 2

**Scan:**
- Re-planned against `7ce0a73` on feature/us-0063-collect. M8 (US-0063) T-1 to T-6 and its review fixes are committed there, on top of local main `1fd444d`. M8 is not merged to main yet, and remote freshness is unknown.
- The worktree holds only planning edits for M2, M7, M8 and M9.
- The [M8 supplement](../solution-map.md#m8-planning-supplement) was reused. M9 rescanned exchanges, suspension, discovery, listing pages and requests in the [M9 supplement](../solution-map.md#m9-planning-supplement).

## Overall model pairing

Use one harness. Recommendations follow the Aspire Story Planner model matrix snapshot dated 2026-10-31. Availability in individual accounts has not been checked. The M8 plan names models (for example gpt-6.2-sol and Gemini 4 Neon) that appear in no local matrix. Reconcile those before reusing them. The human owns the suspension access rule and reviews scenarios before tests are written.

| Harness | Pairing and plan review | Assisted implementation and scenario design | Writing agreed tests |
|---|---|---|---|
| Claude Code | Claude Opus 5.5 (`claude-opus-5-5`) high | Claude Sonnet 5.5 (`claude-sonnet-5-5`) medium | Claude Sonnet 5.5 low |
| Codex CLI | gpt-6-astra high | gpt-6.1-sol medium | gpt-6-luna high |
| Antigravity | Gemini 4 Argon (High) | Gemini 3.8 Flash (Medium) | Gemini 3.8 Flash (Low) |

Select models with `claude --model <id> --effort <level>`, `codex -m <id>` with `model_reasoning_effort`, or the Antigravity model picker. Gemini 4 Argon needs Google AI Pro, Ultra or Enterprise. On other plans use Gemini 3.8 Flash (High) for the Frontier rows.

## Story and decisions

- The second item handover confirmation starts a loan instead of completing the exchange. Its due date is the frozen agreed return-by date.
- The loan holds the listing until Sarah confirms return. Return completes the exchange through M8 and opens reviews.
- Reminders, overdue flags and the request block are clock-driven and never escalate.
- Four agreed decisions shape the work:
  - Suspended parties get wind-down access to their own loans only.
  - James can report a return without closing the loan.
  - Listing deletion is new, and is shown unavailable with its reason while any exchange holds the listing.
  - Editing is allowed during a loan, with availability and due date read-only.
- Two decisions added in revision 2:
  - Item handover, loan actions and item reviews share M8's development-only switch, renamed `Features:Handover`.
  - Borrowers rate "Condition of the item" as a separate score with its own profile average.
- [Full criteria and refinements](story.md#5-user-stories).

## Journey flow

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

## Interaction sequence

These are proposed interactions on the existing member host, staff host, workflows and clock. There is no new API, identity client or Aspire resource.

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

## Solution context

| Observed in the repository | Planned use |
|---|---|
| MarketConnect.Domain/Exchange.cs: `ExchangeState` ends at `Completed = 5`. `ExchangeRules.ActiveStates`, `IsActive`, `ReviewWindow` (14 days), `ReviewsPermitted` and `ReviewEligible` (produce only). `TermsProposal.ReturnBy`. M8 added `FirstConfirmedById`, `FirstConfirmedAt`, `HandoverReminderAt`, `ReviewReminderAt` and `ReviewsReleasedAt`. | Add `OnLoan = 6`. Add loan fields: start instant, due date, reminder instant, overdue instant and return-report instant. ActiveStates includes On loan, so the hold and obligations follow. |
| MarketConnect.Data/MarketConnectDbContext.cs:108: unique `Exchanges.ListingId` index filtered `[State] IN (0, 1)`. Latest migration `20261217114525_ReviewProfileRetention`. | Update the filter with the new state in the same migration. Test fresh and upgraded databases. |
| MarketConnect.Data/ExchangeWorkflow.cs: `Atomic`, `ActAsync` (UPDLOCK, refusal for suspended parties), `CloseForMemberAsync`, `SweepAsync`, `CloseLockedAsync`, `HoldAsync`, `Alert`. ExchangeWorkflow.Handover.cs: `ConfirmHandoverAsync` refuses non-produce listings, and its second confirmation sets Completed, `EndedAt` and `Listing.CollectedAt`. `RemindOutstandingAsync` runs at the end of `SweepAsync`. | Follow the lock, version and outcome patterns. Exempt loans and item handovers with one confirmation from closure. Add loan actions in proposed partial files. |
| MarketConnect.Data/ExchangeWorkflow.Obligations.cs `ObligationsForMemberAsync` | Already keyed on `IsActive`. Verify that loans appear and disappear on return. |
| MarketConnect.Data/ListingVisibility.cs `WhereCurrent`, `WhereRequestable`. MarketConnect.App/Discovery.cs `Requestable`, `Nearby`, `SearchAsync`, `HeldIdsAsync`. Pages/Discover.cshtml.cs has only a `Kind` option. | Add a searchable query that includes on-loan items, and an "Available now only" option. Deleted listings leave `WhereCurrent`, so the M6 request clock closes their requests. |
| MarketConnect.Data/RequestWorkflow.cs:144 `// M9 adds the overdue-loan block here`, `SubmitOutcome`, `ExpiringForSeekerAsync` (pinned Activity block) | Add an overdue refusal outcome. Follow the pinned pattern for overdue notices. |
| MarketConnect.App/Program.cs:53 suspended redirect. Pages/Suspended.cshtml. MarketConnect.Data/CompositeSuspensionNotifier.cs and ExchangeSuspensionNotifier.cs | Narrow exception for a suspended party's own loan pages. The notifier keeps loans and alerts the other party. |
| Pages/Exchanges/Index and Details, Pages/Listings/Details, Edit, Mine and Request, Pages/Profile.cshtml, Pages/_Offer.cshtml, ExchangeDisplay.cs | Loan sections, actions and wording, the edit lock relaxation and deletion. |
| Pages/Exchanges/Details.cshtml.cs:30 and Review.cshtml.cs:17 `HandoverEnabled` = Development and `Features:ProduceHandover`. Details.cshtml:96 and :219 show the review link and handover block for produce only. Set in run-profile.cjs:15, agree.e2e.cjs:198, HandoverPageTests, PrivateReviewPageTests and RequestPageTests. | Rename to `Features:Handover` and widen both blocks to items. |
| MarketConnect.Data/ReviewWorkflow.cs: produce filters at lines 100, 386, 431, 478 and 519 plus the `ReviewEligible` call at 193. Quality validation at 152-160. Reputation aspects at 313-318. `SharingReview` (Domain/SharingReview.cs). Pages/Exchanges/Review.cshtml:47-48. ExchangeClock.cs runs `ReviewWorkflow.SweepAsync` each minute. | Admit returned loans, add the item condition score and its separate aspect. |
| MarketConnect.Domain/Listing.cs `CollectedAt`, honoured by `IsPubliclyVisible`, `Status`, `ListingVisibility.WhereCurrent`, `Discovery.Summaries`, Listings/Edit, Listings/Mine and the request view in RequestWorkflow.cs:198. | Precedent for each place the deletion field must reach. |
| MarketConnect.App.Tests: ExchangeTests, ExchangeClockTests, ExchangeObligationTests, ExchangePageTests, HandoverTests, HandoverPageTests, CollectionCompletionTests, CollectionCompletionPageTests, PrivateReviewTests, PrivateReviewPageTests, ReviewPublicationTests, ReputationTests, ReviewAttributionTests (M8), RequestTests, RequestPageTests, DiscoveryTests, DiscoveryPageTests, SuspensionTests, ActivityNavigationTests, SharingProfileTests, run-profile.cjs, agree.e2e.cjs, collect.e2e.cjs. MarketConnect.Admin.Tests/Moderation/SuspensionNotifierRegistrationTests.cs | Regression baseline and fixtures. Shared `RequestSite` host, `ProfileDatabase` SQL fixture, `FakeTimeProvider`. |

**Proposed new identifiers:**
- `ExchangeState.OnLoan = 6`, with the display "On loan".
- `Features:Handover`, replacing `Features:ProduceHandover`.
- `SharingReview.ItemCondition`, a nullable score, and the reputation aspect "Condition of items lent".
- `ExchangeWorkflow.Loans.cs` (start, extend, report and return) and `ExchangeWorkflow.LoanClock.cs` (reminder and overdue).
- `SubmitOutcome.Overdue`, and a listing deletion field such as `Listing.DeletedAt`.
- Migrations named during implementation.
- Test suites LoanTests, LoanPageTests, LoanClockTests, LoanSuspensionTests, LoanReviewTests and ListingDeletionTests, plus MarketConnect.App.Tests/lend.e2e.cjs.

**Unresolved:**
- The real M2 deletion entry point. It affects AC-18 closure only.

## Test plan

- **Levels:**
  - Unit tests for date and role rules.
  - Real SQL Server for state, locking, filtered indexes, clock idempotence and visibility.
  - Page tests for authentication, antiforgery, ownership, the suspended route exception and rendered states.
  - Browser tests for two separate member sessions, a controlled clock, Activity links and focus.
- **Reuse:** existing assertions where they still hold. Suite names below are proposed in MarketConnect.App.Tests unless noted.
- **Baselines:** The listed baselines are regression candidates that have not been run for M9. Several M7 tests assert that suspension closes every active exchange. Update them only for loans and item handovers with one confirmation, and keep them for everything else.

| Row | Criteria | Baseline to reuse | New evidence | Levels | Arrange and verify |
|---|---|---|---|---|---|
| M9-1 | AC-1, AC-2, AC-15 (closure part), AC-16 (closure part), AC-18, AC-20 | HandoverTests, HandoverPageTests, ExchangeTests, ExchangeObligationTests, SuspensionTests | LoanTests | SQL + page + browser | Switch off: no action and Not Found. Agreed item with return-by date, both confirmation orders, already-past due date, two-tab confirm race, suspension of each party during a loan and the M7 closure of non-loan exchanges, obligations before and after loan start |
| M9-2 | AC-3, AC-4, AC-7, AC-21 | DiscoveryTests, DiscoveryPageTests, SharingProfileTests, ExchangePageTests, discover.e2e.cjs | LoanPageTests | SQL + page + browser | Visitor, unrelated Member, Sharer and Seeker views of one loan. Distance order with an on-loan item. Available-now option. Overview ordering with overdue, two loans and an empty state. No borrower name for non-parties. |
| M9-3 | AC-8, AC-9, AC-10, AC-14 | ExchangeClockTests, RequestClockTests, RequestTests, RequestPageTests, ActivityNavigationTests | LoanClockTests | unit + SQL + page | FakeTimeProvider at 23:59 and 00:00 Irish time on due and due+1, across a DST change. Repeated and delayed sweeps. Pinned notice after alerts are read. Stale request form. Request after resolution. 30-day overdue with no further effects. |
| M9-4 | AC-11, AC-12, AC-13, AC-19, AC-20, AC-21 | ExchangeEndTests, HandoverTests, M8 review suites | LoanTests, LoanPageTests | SQL + page + browser | Date bounds. Extend versus return and versus overdue in two tabs. Repeated report. Return reopening search and requests. Review window from the return instant. Wrong-party posts. |
| M9-5 | AC-15, AC-16, AC-17, AC-20 | SuspensionTests, ExchangeClockTests, MarketConnect.Admin.Tests SuspensionNotifierRegistrationTests | LoanSuspensionTests | SQL + page + browser | Suspend Seeker, then Sharer, during a loan and during a pending item handover. Suspended party reaches own loan pages only. Direct URLs to other exchanges, listings and requests still redirect. Alerts to the active party only. Reinstatement restores normal access. |
| M9-6 | AC-6 | ExchangePageTests (M7 held-edit guard) | LoanPageTests | page + browser | Edit during negotiation is still redirected. Edit during a loan publishes text and photos. Forged availability post is refused unchanged. |
| M9-8 | AC-22 | PrivateReviewTests, PrivateReviewPageTests, ReviewPublicationTests, ReputationTests, ReviewAttributionTests | LoanReviewTests | SQL + page + browser | Returned loan within and after 14 days. Open loan and pre-loan cancellation refused. Item form wording. Forged Quality on items, forged ItemCondition from the Sharer or on produce. Publication together and at the deadline. Separate profile averages with mixed produce and item reviews. Switch off. |
| M9-7 | AC-5 | RequestClockTests, DiscoveryTests, ExchangeObligationTests | ListingDeletionTests | SQL + page + browser | Disabled action with reason during each hold state. Direct post refused. Delete after return with confirm step. Search, profile and request form exclusion. Request closure with alerts. History keeps title. |

**Outcome checks:**
- Confirm success after commit only.
- For expected refusals, verify unchanged data, the current state and no private fields.
- For failed writes, verify rollback and a safe retry. Simulate failures in isolated fixtures. Never run destructive tests on shared data.

**Shared handoff for T-1 to T-7:**
- Read the story, repository instructions, listed paths and matrix row before making changes. Limit each task to its named behaviour, supporting migrations, wiring and tests.
- Establish a green baseline or report existing failures. Review scenarios with the human before writing tests.
- Use xUnit `[Trait("Story", "US-0064")]` and method-level `[Trait("AC", "AC-n")]`. Register lend.e2e.cjs in run-profile.cjs following the M7 and M8 pattern.
- Page tests that reach handover, loan actions or reviews turn on `Features:Handover` in a Development host, as M8's suites do. Each gated surface keeps one switch-off test.
- Work on a branch such as feature/us-0064-lend cut from the M8 tip (`7ce0a73` or later), and rebase after M8 merges to main.
- Report files, commands, results, remaining risks and task and AC references.
- Stop affected work if a required contract differs, M8 has changed a dependency, or another story's behaviour must change beyond the agreed effects.
- Follow repository branch and commit practice only when authorised. Use subjects like `feat(US-0064): T-n …`. No publishing is implied.

From the solution root, use Rider build and test discovery when available. The CLI verification below applies to every task. Start the project's SQL test resources and browser prerequisites first. Run EF checks after model changes, and run the Admin tests for suspension changes.

```powershell
dotnet build MarketConnect.slnx
dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build
dotnet test MarketConnect.App.Tests --filter "Story=US-0064"
dotnet test MarketConnect.App.Tests
dotnet test MarketConnect.Admin.Tests
node MarketConnect.App.Tests/run-profile.cjs
```

- Confirm that discovery finds a nonzero number of tests and that the browser runner includes the new scenarios.
- At the end of test changes, collect Cobertura into a git-ignored folder with dotnet-coverage. Report line and branch gaps for the production files you changed.
- Record keyboard and narrow-screen checks with the build, viewport, focus path, text status and result.

## Tasks and order

M8 is committed on feature/us-0063-collect, so T-1 can start now from that tip. After T-1, two lanes run in parallel, and a third opens after T-4. Tasks serialise inside each lane because they share files and migrations.

| Lane | Order | Shared surface |
|---|---|---|
| Exchange workflow | T-1 → T-3 → T-4 → T-5 | ExchangeWorkflow partials, Exchanges/Details, the clock and the suspension middleware |
| Listing surfaces | T-1 → T-2 → T-6 → T-7 | Discovery, Listings pages, Mine and the listing migration |
| Reviews | T-4 → T-8 | ReviewWorkflow and the Review page. Shares only the review link on Exchanges/Details with T-5, so rebase whichever merges second. |

| Task | Outcome | Implementation | Tests | Size / confidence |
|---|---|---|---|---|
| T-1 | Start the loan on item handover | Agent-Assisted | Scenario Review | L / Medium |
| T-2 | Show loans where people look | Agent-Assisted | Scenario Review | M / High |
| T-3 | Remind, flag overdue and block requests | Agent-Assisted | Scenario Review | M / High |
| T-4 | Extend, report and confirm return | Agent-Assisted | Scenario Review | L / High |
| T-5 | Keep loans going through suspension | Human Tight-Loop | Scenario Review | M / High |
| T-6 | Edit a listing during a loan | Agent-Assisted | Scenario Review | S / High |
| T-7 | Delete a listing when nothing holds it | Agent-Assisted | Scenario Review | M / Medium |
| T-8 | Review a returned loan | Agent-Assisted | Scenario Review | M / High |

### T-1 — Start the loan on item handover

**Covers:** AC-1, AC-2, AC-18, plus the closure-exemption parts of AC-15 and AC-16 and the access part of AC-20

**Touches:** Exchange.cs, SharingReview.cs (column only), MarketConnectDbContext.cs with one migration, ExchangeWorkflow.cs, ExchangeWorkflow.Handover.cs, ExchangeWorkflow.Obligations.cs (verification), ExchangeDisplay.cs, Pages/Exchanges/Details.cshtml(.cs) and Review.cshtml.cs (switch rename), and the switch settings in run-profile.cjs, agree.e2e.cjs, HandoverPageTests, PrivateReviewPageTests and RequestPageTests. Proposed new ExchangeWorkflow.Loans.cs.

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** L / Medium

**Rationale:** ActiveStates drives holds, discovery, obligations, sweeps and the filtered unique index, so the blast radius is High. M8's committed handover gives direct precedent. Access predicates keep their meaning. Confidence is Medium because the state change reaches every sweep. No adjustment.

**Tests:** M9-1 · LoanTests alongside HandoverTests, HandoverPageTests, ExchangeTests, ExchangeObligationTests and SuspensionTests

**Depends on:** M8 T-1 to T-6 (committed at `7ce0a73`)

**Design constraints:**
- Rename `Features:ProduceHandover` to `Features:Handover` everywhere it is read or set. Keep `HandoverEnabled` development-only. Do this first, as its own commit, with M8's suites green.
- Let item exchanges use M8 confirmation. Widen the handover block (Details.cshtml:219) to items with role wording ("I've handed over the drill", "I've received the drill") and the return-by date in the inline step. Leave produce wording unchanged. Items with one confirmation keep M8's cancel-while-waiting.
- Make M8's pending alert and `RemindOutstandingAsync` reminder say "handover" for items. They say "collection" today.
- The second distinct confirmation, under the same lock and version, sets `OnLoan`, the start instant and the due date from the frozen agreed proposal, and alerts both with the date. The item branch never sets `Completed`, `EndedAt` or `Listing.CollectedAt`.
- Add `OnLoan = 6` to ActiveStates and change the filtered unique index to `[State] IN (0, 1, 6)` in one migration, and exempt loans from `CloseForMemberAsync` and `SweepAsync` closure in the same change. That prevents a suspension closing a loan between tasks.
- Do the same for item exchanges with exactly one confirmation.
- Keep cancellation refused once the loan starts, with a pointer to the return route.
- Add all loan columns now (start instant, due date, reminder, overdue and return-report instants) and the nullable `SharingReview.ItemCondition`, so that T-3, T-4 and T-8 need no migration.
- Refuse to start a loan with no return-by date.
- Produce paths are unchanged.

**Assisted review point:** Before accepting the change, review:
- The migration on fresh and upgraded databases.
- A two-tab second-confirmation race.
- Suspension of each party during a loan.
- An M7 negotiating exchange that still closes.
- The obligations list before and after loan start.
- The switch-off host: no item action, and a direct post returns Not Found.

Stop if any non-loan exchange stops closing on suspension, or if an item's second confirmation sets `CollectedAt`.

**Models and thinking effort:** Implementation needs frontier reasoning for the state invariants. Test design uses the workhorse after scenario review.

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Opus 5.5 | high | Claude Sonnet 5.5 | medium |
| Codex CLI | gpt-6-astra | high | gpt-6.1-sol | medium |
| Antigravity | Gemini 4 Argon (High) | high | Gemini 3.8 Flash (Medium) | medium |

**US-0064 / T-1 handoff:**
- Apply the shared verification and scope instructions above.
- **Read first:** MarketConnect.Domain/Exchange.cs, SharingReview.cs, MarketConnect.Data/ExchangeWorkflow.cs, ExchangeWorkflow.Handover.cs, ExchangeWorkflow.Obligations.cs, MarketConnectDbContext.cs, Migrations/20261217093437_ProduceHandover.cs (column precedent), Pages/Exchanges/Details.cshtml(.cs), HandoverTests.cs, HandoverPageTests.cs, CollectionCompletionTests.cs and SuspensionTests.cs.
- **Out of scope:** Clock reminders, extension, return, display surfaces, wind-down access and the item review form.
- Demonstrate M9-1 against these acceptance checks:

**AC-1 — Confirm an item handover deliberately**

```gherkin
Given Sarah and James agreed to lend the drill from 8 January 2027 with return by 15 January 2027
When either opens the handover action on exchange details
Then Sarah sees “I've handed over the drill” and James sees “I've received the drill”
And the inline step shows the return-by date and warns that confirmation by both starts the loan and ends cancellation
And Go back records nothing and returns focus to the action
And one confirmation leaves the exchange pending with no loan clock, names who is outstanding and applies the M8 term freeze, alert and reminder
And on a host without the handover switch the action is not offered and a direct post returns Not Found, as in M8
```

**AC-2 — Start the loan**

```gherkin
Given Sarah has confirmed handing over the drill agreed for return by 15 January 2027
When James confirms receipt on 8 January 2027
Then both see On loan with due date 15 January 2027 taken from the frozen agreed terms
And both are alerted with the due date and the conversation stays open while term proposals stay closed
And cancellation is refused and directs both parties to the return route
And if the agreed return-by date had already passed, the loan starts overdue and Sarah's extend and return options come first
```

**AC-18 — Block account deletion during a loan**

```gherkin
Given Sarah or James has a loan on the drill, overdue or not
When either requests account deletion
Then the loan is listed as an outstanding obligation with a link and deletion is refused
And after Sarah confirms return the loan no longer blocks deletion
```

Until M2 exists, prove AC-18 through `ObligationsForMemberAsync`, and report the end-to-end check as open.

**AC-15 and AC-16 (closure part):** Suspending either party during a loan or a pending item handover leaves the exchange unclosed by the notifier and the sweep. Alerts and wind-down access belong to T-5.

**AC-20 (access part):** Only the two parties can confirm. Visitors and unrelated Members see nothing.

### T-2 — Show loans where people look

**Covers:** AC-3, AC-4, AC-7, plus AC-21 for these surfaces

**Touches:** ListingVisibility.cs, Discovery.cs, Pages/Discover.cshtml(.cs), Pages/_Offer.cshtml, Pages/Listings/Details.cshtml(.cs), Pages/Listings/Mine.cshtml, Pages/Profile.cshtml, Pages/Exchanges/Index.cshtml(.cs), ExchangeWorkflow.cs (`HoldAsync`, list projection) and ExchangeDisplay.cs

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** M / High

**Rationale:** Search behaviour changes, because held items currently stay hidden. Search must never reveal the borrower. Strong page precedent keeps precedent Low.

**Tests:** M9-2 · LoanPageTests alongside DiscoveryTests, DiscoveryPageTests, SharingProfileTests and ExchangePageTests

**Depends on:** T-1

**Design constraints:**
- Keep `WhereRequestable` excluding every hold. Add a searchable query that also returns On loan items, and leave negotiation holds out.
- Show "On loan · back by {date}" without a request action. Expose only the due date, which `HoldAsync` already reveals.
- Add "Available now only" next to the kind option and preserve it across pages.
- On Exchanges, put Borrowed then Lent out above the existing list, soonest due first, with overdue first in text. Show the empty state text.

**Assisted review point:** Compare Visitor, unrelated Member and party responses for one loan side by side. Check the narrow-screen overview. Stop if any non-party response contains the borrower's name or terms.

**Models and thinking effort:**

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.1-sol | medium | gpt-6-luna | high |
| Antigravity | Gemini 3.8 Flash (Medium) | medium | Gemini 3.8 Flash (Low) | low |

**US-0064 / T-2 handoff:**
- Apply the shared instructions.
- **Read first:** Discovery.cs, ListingVisibility.cs, Pages/Discover.cshtml.cs, Pages/_Offer.cshtml, Pages/Listings/Details.cshtml.cs, Pages/Exchanges/Index.cshtml, DiscoveryPageTests.cs and discover.e2e.cjs.
- **Out of scope:** Clock behaviour, the actions on the loan and listing deletion.

**AC-3 — Show the item as on loan**

```gherkin
Given the drill is on loan until 15 January 2027
When a Visitor or any Member opens the listing details, or Sarah's profile, or Sarah opens My listings
Then each shows “On loan · back by 15 Jan 2027” with no request action
And no one but the parties sees the borrower's name or other terms
```

**AC-4 — Mark on-loan items in search**

```gherkin
Given the drill on loan matches Aoife's search near Maynooth
When she searches with no availability option
Then the drill appears in distance order marked “On loan · back by 15 Jan 2027” with no request action
And choosing “Available now only” leaves it out
And listings held before handover stay out of search as in M7
```

**AC-7 — See what I hold**

```gherkin
Given James borrows the drill due 15 January and a ladder due 12 January, and returned a saw last week
When he opens Exchanges
Then Borrowed lists the ladder then the drill, each with item, Sharer and due date, and omits the saw
And an overdue loan says Overdue in text and sorts first
And Sarah's Lent out section lists the drill with James and the due date
And with no loans the sections explain that items appear after both confirm handover
```

**AC-21 (these surfaces):** The markers and sections convey status in text, keep focus visible and need no horizontal scrolling on a narrow screen.

### T-3 — Remind, flag overdue and block requests

**Covers:** AC-8, AC-9, AC-10, AC-14

**Touches:** ExchangeClock.cs, ExchangeWorkflow.cs `SweepAsync` entry, proposed ExchangeWorkflow.LoanClock.cs, RequestWorkflow.cs (`SubmitAsync` hook and `SubmitOutcome`), Pages/Listings/Request.cshtml(.cs), Pages/Activity.cshtml(.cs) and Pages/Exchanges/Details

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** M / High

**Rationale:** Time-based, idempotent clock work changes request eligibility. The M6 and M8 clock and pinned-block precedents keep precedent Low.

**Tests:** M9-3 · LoanClockTests alongside ExchangeClockTests, RequestClockTests, RequestTests, RequestPageTests and ActivityNavigationTests

**Depends on:** T-1 for loan fields

**Design constraints:**
- Call the loan sweep from `SweepAsync`, after `RemindOutstandingAsync`, so ExchangeClock needs no new loop.
- Use `ListingVisibility.Today` (Europe/Dublin):
  - The reminder is due once `Today >= DueOn`. It is skipped when the loan started after that threshold.
  - Overdue applies once `Today > DueOn`.
- Recheck each loan under lock and set the reminder or overdue instant once, with one alert per recipient.
- The pinned Activity notice is driven by state, not by whether the alert was seen.
- Refuse requests in `SubmitAsync` with a dedicated outcome, and explain the block on the form's GET.
- No further alerts or effects after the first overdue flag.

**Assisted review point:** Walk through the time table on a fake clock, including 23:59, 00:00, a DST weekend and a sweep restarted after a failed transaction. Stop if a retry can send a second alert.

**Models and thinking effort:** The time and idempotency rules need workhorse test design.

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | medium |
| Codex CLI | gpt-6.1-sol | medium | gpt-6.1-sol | medium |
| Antigravity | Gemini 3.8 Flash (Medium) | medium | Gemini 3.8 Flash (Medium) | medium |

**US-0064 / T-3 handoff:**
- Apply the shared instructions.
- **Read first:** ExchangeClock.cs, RequestClock.cs, ExchangeWorkflow.cs `SweepAsync` (which ends by calling `RemindOutstandingAsync`), ExchangeWorkflow.Handover.cs `RemindOutstandingAsync`, RequestWorkflow.cs (`SubmitAsync`, `ExpiringForSeekerAsync`), Pages/Activity.cshtml.cs, Pages/Listings/Request.cshtml.cs and ExchangeClockTests.cs.
- **Out of scope:** Extension and return actions. The clearing behaviour they trigger is verified in T-4.

**AC-8 — Remind before the due date**

```gherkin
Given the drill is due on 15 January 2027
When the clock runs before, at and repeatedly after 00:00 Irish time on 15 January
Then James receives exactly one reminder linking to the exchange, and none before that time
And a loan that starts after that time gets no separate reminder because its activation alert gives the due date
And an extension re-arms one reminder for the new date, and a return suppresses any pending reminder
```

**AC-9 — Flag overdue at midnight**

```gherkin
Given the drill is due on 15 January 2027 and Sarah has not confirmed return
When the clock runs at and after 00:00 Irish time on 16 January, including after downtime
Then the loan is flagged overdue once, and Sarah and James each receive exactly one alert
And Overdue shows in text on the exchange, both overviews and a pinned Activity notice that stays until return or extension even after the alerts are opened
And James's notice explains that he cannot send new requests until the loan is returned or extended
And nothing is flagged at 23:59 on 15 January
```

**AC-10 — Block requests while overdue**

```gherkin
Given James holds an overdue loan
When he opens the request form for another listing, or submits one from a form opened earlier
Then the form explains before he types that he must resolve his overdue loan first, links to it, and no request is created
And once Sarah confirms return or extends the loan, he can request again
And his existing open requests are unchanged
```

**AC-14 — Never escalate automatically**

```gherkin
Given the drill has been overdue for 30 days
When the clock keeps running
Then the loan stays open and overdue with no automatic closure, claim, moderation case or further alerts
And Sarah's options are confirm return and extend, with no claim option until Iteration 1
```

### T-4 — Extend, report and confirm return

**Covers:** AC-11, AC-12, AC-13, AC-19, plus AC-20 and AC-21 for these actions

**Touches:** Proposed ExchangeWorkflow.Loans.cs, ExchangeWorkflow.cs (`ExchangeActionOutcome` if needed), Pages/Exchanges/Details.cshtml(.cs) and ExchangeDisplay.cs. Reuses M8's Completed state and `EndedAt`, which start the review window.

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** L / High

**Rationale:** Three concurrent actions race with the clock, and return reopens a listing for requests. The M7 and M8 action pattern applies directly.

**Tests:** M9-4 · LoanTests and LoanPageTests alongside ExchangeEndTests, HandoverTests and the M8 review suites

**Depends on:** T-1. T-3 for the flags that extension and return clear.

**Design constraints:**
- Only the Sharer extends or confirms return, and only the Seeker reports return. Every action checks role, version and On loan under lock.
- An extension must be later than the current due date, no earlier than today and within `ExchangeRules.HandoverLatestDays` (90) of today. It clears the overdue and reminder instants and alerts the Seeker.
- A report records an instant once and alerts the Sharer once. It changes nothing else.
- Return sets `ExchangeState.Completed` and `EndedAt` to the return instant, which starts M8's 14-day window. It releases the hold and alerts the Seeker. It never sets `Listing.CollectedAt`, so Paused and moderation visibility still decide where the drill shows.
- Use inline confirm steps that match M8.

**Assisted review point:** Show extend against return, and extend against the overdue sweep, in two tabs. Show a repeated report and a return followed by acceptance of an older open request. Stop if a later overdue flag can overwrite a committed return or extension.

**Models and thinking effort:**

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Opus 5.5 | high | Claude Sonnet 5.5 | medium |
| Codex CLI | gpt-6-astra | high | gpt-6.1-sol | medium |
| Antigravity | Gemini 4 Argon (High) | high | Gemini 3.8 Flash (Medium) | medium |

**US-0064 / T-4 handoff:**
- Apply the shared instructions.
- **Read first:** ExchangeWorkflow.cs (`EndAsync`, `ActAsync`, `Atomic`), ExchangeWorkflow.Handover.cs (completion branch), `ExchangeRules.ReviewEligible`, ReviewWorkflow.cs `SweepAsync`, Pages/Exchanges/Details.cshtml(.cs), ExchangeEndTests.cs and CollectionCompletionTests.cs.
- **Out of scope:** Suspended-party access, the clock thresholds and the item review form (T-8). For AC-12's review line, T-4 proves that `EndedAt` is the return instant. T-8 proves the reviews.

**AC-11 — Extend the due date**

```gherkin
Given the drill is on loan, overdue or not
When Sarah chooses a new due date later than the current one, no earlier than today and within 90 days of today
Then the due date changes, any overdue flag and pinned notice clear, one reminder is re-armed and James is alerted with the new date
And an earlier date, a past date or a date beyond 90 days is rejected with the reason and changes nothing
And James has no extend action and asks Sarah in the conversation
```

**AC-12 — Confirm return**

```gherkin
Given the drill is on loan
When Sarah confirms through an inline step that it came back in acceptable condition
Then the exchange is Completed, the hold ends and the drill returns to search and request forms subject to normal visibility and Paused
And James is alerted, overdue flags and pinned notices clear and both can review within M8's 14-day window starting at the return
And Sarah can accept another open request for the drill
And the inline step tells her that if the drill isn't in acceptable condition she can leave the loan open and talk to James
```

**AC-13 — Report a return**

```gherkin
Given James has given the drill back
When he chooses “I've given it back” and confirms
Then the report time is recorded and shown to both, and Sarah is alerted once to confirm the return
And the loan stays open, overdue rules still apply and only Sarah can close it
And repeating the report changes nothing and sends no further alert
```

**AC-19 — Resolve races and failures**

```gherkin
Given Sarah has the loan open in two tabs
When she extends in one and confirms return in the other, or the clock flags overdue while she extends
Then exactly one outcome commits per version, the other tab reports that the loan changed and reloads, and no duplicate alerts appear
And a return or extension that commits first is never overwritten by a later overdue flag
And a failed save leaves no partial state and offers a retry after reloading
```

**AC-20 — Protect the loan**

```gherkin
Given a Visitor, an unrelated Member or the wrong party has the exchange link
When they open it or post confirm return, extend or report return
Then existing sign-in, access denial or refusal applies without revealing the loan
And only Sarah can extend or confirm return and only James can report return
And a suspended Member reaches only their own loan pages and cannot use them to act on other exchanges
```

T-5 owns the last line of AC-20.

**AC-21 — Support mobile and keyboard use**

```gherkin
Given James and Sarah use a narrow screen or a keyboard
When they confirm handover, report return, extend with a date and confirm return
Then controls have accessible names, visible focus and usable touch targets without horizontal scrolling
And On loan, Due today, Overdue and Return reported are conveyed in text without colour alone
And repeated taps while saving cannot create extra actions
```

### T-5 — Keep loans going through suspension

**Covers:** AC-15, AC-16, AC-17, plus the suspended-access line of AC-20

**Touches:** MarketConnect.App/Program.cs suspension middleware, Pages/Suspended.cshtml(.cs), ExchangeWorkflow.cs `ActAsync` refusal, ExchangeSuspensionNotifier.cs and `CloseForMemberAsync` alerts, and Pages/Exchanges/Details. No change to the staff host's decision flow.

**Ownership:** Implementation Human Tight-Loop · Tests Scenario Review

**Complexity / confidence:** M / High

**Rationale:** This changes an access rule for suspended Members, so security sensitivity is High. The scope is narrow and the decision is settled.

**Tests:** M9-5 · LoanSuspensionTests alongside SuspensionTests, ExchangeClockTests and MarketConnect.Admin.Tests/Moderation/SuspensionNotifierRegistrationTests.cs

**Depends on:** T-1 for the closure exemption. T-4 for the actions exposed through wind-down access.

**Design constraints:**
- Exempt only `/Exchanges/Details` for an exchange in which the signed-in suspended Member is a party and that is On loan, or is an item exchange with a handover confirmation. Every other path, including other exchanges, still redirects to `/Suspended`.
- Decide the exemption from the database on each request, never from route or form data alone.
- `ActAsync` permits messages and loan actions for those exchanges, and still refuses them for other states.
- `/Suspended` lists those loans as links.
- The notifier alerts the active party that the loan continues. It never alerts the suspended party and never states the reason.
- Reinstatement restores normal behaviour.

**Human pairing and verification increments:**
1. Agree the exemption predicate and write the redirect tests first: own loan, another exchange, a listing, a request and a POST to a non-loan exchange.
2. Implement the middleware exemption and `ActAsync` change. Pair on the predicate's single source of truth.
3. Add `/Suspended` links and notifier alerts.
4. Run a browser check with a suspended Sharer, then a suspended Seeker.

Stop if any non-loan surface becomes reachable while suspended.

**Delegable sliver:** The `/Suspended` loan links and wording (step 3 display only). Give it a fast model after the predicate is merged.

**Models and thinking effort:** The pairing model is for the human. The sliver has its own settings. In Antigravity, Claude Opus 5.5 (Thinking) is an optional quota-limited choice for the pairing, with Gemini 4 Argon (High) as the fallback.

| Harness | Implementation pairing | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Opus 5.5 | high | Claude Opus 5.5 | high |
| Codex CLI | gpt-6-astra | high | gpt-6-astra | high |
| Antigravity | Gemini 4 Argon (High) | high | Gemini 4 Argon (High) | high |

| Sliver harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | low | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6-luna | high | gpt-6-luna | high |
| Antigravity | Gemini 3.8 Flash (Low) | low | Gemini 3.8 Flash (Low) | low |

**US-0064 / T-5 work package:**
- **Read first:** MarketConnect.App/Program.cs:52-63, Pages/Suspended.cshtml(.cs), ExchangeWorkflow.cs `ActAsync`, ExchangeSuspensionNotifier.cs, CompositeSuspensionNotifier.cs, SuspensionTests.cs and MarketConnect.Admin/Program.cs suspension registration.
- **Out of scope:** Staff screens, request and listing behaviour for suspended Members, and moderation.

**AC-15 — Suspend the borrower**

```gherkin
Given James holds the drill when staff suspend him
When the suspension takes effect
Then the loan stays On loan and neither the suspension notifier nor the sweep closes it
And Sarah is alerted that the loan continues and can still message, extend or confirm return
And James's /Suspended page links only to his loans, where he can read, message and report return while every other page stays blocked
```

**AC-16 — Suspend the lender**

```gherkin
Given Sarah has lent the drill when staff suspend her
When the suspension takes effect
Then James is alerted that the loan continues and is told how to arrange the return
And James can still message Sarah and report return
And Sarah's /Suspended page links only to her loans, where she can message, extend and confirm return
And the listing stays hidden while she is suspended, including after return
```

**AC-17 — Keep a pending item handover through suspension**

```gherkin
Given Sarah confirmed handing over the drill and James has not confirmed
When either of them is suspended
Then the exchange stays pending instead of closing, and both can confirm, cancel with a reason or message through wind-down access
And an item exchange with no handover confirmation still closes as in M7, and produce stays as in M8
```

**AC-20 (suspended line):** A suspended Member reaches only their own loan pages and cannot use them to act on other exchanges.

### T-6 — Edit a listing during a loan

**Covers:** AC-6

**Touches:** Pages/Listings/Edit.cshtml(.cs) (`HeldAsync` and `Held`), with OfferEditor.cs as a read-only reference

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** S / High

**Rationale:** This relaxes the M7 held-edit guard from `227cefd`, so existing behaviour changes. The scope is small with strong precedent.

**Tests:** M9-6 · LoanPageTests alongside the ExchangePageTests held-edit test

**Depends on:** T-1

**Design constraints:**
- Allow the edit form when the only hold is On loan. Keep the redirect for Negotiating, Agreed and pending handover.
- Show availability and the due date read-only, with "Managed by the loan. Change the due date from the exchange."
- Ignore or refuse any posted availability change during a loan, and save nothing in that case.
- Existing preview, moderation and material-change alerts are unchanged.

**Assisted review point:** Show the M7 test still passing for a negotiation, and a forged availability post rejected during a loan.

**Models and thinking effort:**

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.1-sol | medium | gpt-6-luna | high |
| Antigravity | Gemini 3.8 Flash (Medium) | medium | Gemini 3.8 Flash (Low) | low |

**US-0064 / T-6 handoff:**
- Apply the shared instructions.
- **Read first:** Pages/Listings/Edit.cshtml(.cs), Pages/Listings/Mine.cshtml.cs `OnPostAsync` and the held-edit assertions in ExchangePageTests.cs.
- **Out of scope:** Deletion and the Paused toggle on Mine, which stays hidden while held.

**AC-6 — Edit during a loan**

```gherkin
Given the drill is on loan until 15 January 2027
When Sarah edits the listing
Then she can change the description, photographs and pickup area, which publish as usual
And availability and the due date are shown read-only with an explanation that the loan manages them
And a forged post that changes availability is refused without saving anything
And before both handover confirmations the M7 edit lock still applies
```

### T-7 — Delete a listing when nothing holds it

**Covers:** AC-5

**Touches:** Listing.cs and MarketConnectDbContext.cs with a migration, ListingVisibility.cs `WhereCurrent`, Pages/Listings/Mine.cshtml(.cs), Pages/Listings/Edit.cshtml.cs, Details, Profile and the exchange history projection

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** M / Medium

**Rationale:**
- No owner-deletion precedent exists, and M3 rejected deletion in an expiry context.
- Visibility changes reach discovery, requests and profiles.
- Using a soft delete keeps the change reversible.
- Confidence is Medium because M2's erasure of listings is not yet defined. No adjustment.

**Tests:** M9-7 · ListingDeletionTests alongside RequestClockTests, DiscoveryTests and ExchangeObligationTests

**Depends on:** T-1 for the On loan hold. Run after T-6 in the listing lane, because both edit Mine and the listing migration lane.

**Design constraints:**
- Model the deletion instant on M8's `Listing.CollectedAt`, and reach every place it is honoured: `IsPubliclyVisible`, `Status` ("Deleted"), `WhereCurrent`, the `Discovery.Summaries` projection, Listings/Edit, Listings/Mine and the request view (RequestWorkflow.cs:198). Deleted listings leave `WhereCurrent`, so search, profiles, details and request forms exclude them, and the existing request clock closes open requests with its standard alert.
- While any active exchange holds the listing, show the action unavailable with the reason and, for loans, the due date. Refuse the direct POST unchanged under a listing row lock.
- Use a confirm step that matches the existing confirm-by-link pattern.
- Keep exchange and request history readable with the title.
- Offer deletion for any kind of listing that is not already Collected.
- Check the field against the M2 erasure plan before migrating.

**Assisted review point:** Review the visibility query change and the lock order against request submission and acceptance. Show the refusal in each hold state, and a race between deletion and request acceptance. Stop if a deleted listing can be accepted, requested or shown.

**Models and thinking effort:**

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.1-sol | medium | gpt-6-luna | high |
| Antigravity | Gemini 3.8 Flash (Medium) | medium | Gemini 3.8 Flash (Low) | low |

**US-0064 / T-7 handoff:**
- Apply the shared instructions.
- **Read first:** MarketConnect.Domain/Listing.cs, `git show 0fcb9d1` (how M8 threaded `CollectedAt`), ListingVisibility.cs, RequestWorkflow.cs (`TryCloseAsync`, `AcceptAsync`), Pages/Listings/Mine.cshtml(.cs), Pages/Requests/Details.cshtml (`confirmDecline` pattern), the M2 plan and RequestClockTests.cs.
- **Out of scope:** Moderation removal, account erasure and photo purging beyond existing behaviour.

**AC-5 — Delete a listing only when nothing holds it**

```gherkin
Given Sarah's drill is on loan
When she opens My listings
Then “Delete listing” is shown unavailable with “You can delete this after the drill is returned (due 15 Jan 2027)”
And a direct delete post is refused with the same explanation and changes nothing
And the same refusal applies while a negotiation or agreed exchange holds the listing
And once the drill is returned, she can delete it after a confirm step, and it leaves search, profiles and request forms while exchange history keeps its title
And open requests on the deleted listing close and their Seekers are alerted without a reason
```

### T-8 — Review a returned loan

**Covers:** AC-22, plus AC-20 and AC-21 for the review form

**Touches:** MarketConnect.Domain/Exchange.cs (`ReviewEligible`), MarketConnect.Data/ReviewWorkflow.cs, Pages/Exchanges/Review.cshtml(.cs) and the review link in Pages/Exchanges/Details.cshtml:96. The `ItemCondition` column already exists from T-1.

**Ownership:** Implementation Agent-Assisted · Tests Scenario Review

**Complexity / confidence:** M / High

**Rationale:** Reputation is a public trust signal, and the publication sweep starts handling items. M8's review code is direct precedent, and the new rules are additive.

**Tests:** M9-8 · LoanReviewTests alongside PrivateReviewTests, PrivateReviewPageTests, ReviewPublicationTests, ReputationTests and ReviewAttributionTests

**Depends on:** T-4 for returned loans. T-1 for the column and switch.

**Design constraints:**
- Make `ReviewEligible` admit Completed item exchanges with `EndedAt`. Replace each produce filter in ReviewWorkflow (lines 100, 386, 431, 478 and 519) with the same rule, so load, submit, reminder and publication agree.
- Item reviews: the Seeker may add `ItemCondition` and never `Quality`. Produce reviews: never `ItemCondition`. The Sharer: neither. Reject a forbidden score with M8's error pattern and save nothing.
- Label the item form score "Condition of the item (optional)", and keep every produce word off the item form.
- Average `ItemCondition` separately in the reputation aggregate as "Condition of items lent". Leave "Quality and condition of produce" unchanged.
- Show "Review exchange" on Details for Completed items under the same switch.
- Leave the 14-day window, reminders, publication and Former member attribution unchanged.

**Assisted review point:** Show a profile with both produce and item reviews, with two separate averages. Show a forged `Quality` post on an item review, and an open loan's review URL. Stop if an item review can publish before both are in or the deadline passes.

**Models and thinking effort:**

| Harness | Implementation | Effort | Test writing | Effort |
|---|---|---|---|---|
| Claude Code | Claude Sonnet 5.5 | medium | Claude Sonnet 5.5 | low |
| Codex CLI | gpt-6.1-sol | medium | gpt-6-luna | high |
| Antigravity | Gemini 3.8 Flash (Medium) | medium | Gemini 3.8 Flash (Low) | low |

**US-0064 / T-8 handoff:**
- Apply the shared instructions.
- **Read first:** MarketConnect.Domain/Exchange.cs (`ExchangeRules` review members), SharingReview.cs, ReviewWorkflow.cs, Pages/Exchanges/Review.cshtml(.cs), Pages/Exchanges/Details.cshtml:90-100, PrivateReviewTests.cs, ReviewPublicationTests.cs and ReputationTests.cs.
- **Out of scope:** Review timing, publication rules, Sharer criteria and any change to produce reviews.

**AC-22 — Review a returned loan**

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

**AC-20 and AC-21 (review form):** Only the two parties can open or post the review. The form keeps M8's labels, focus and narrow-screen behaviour.

## Completion

- Record merged task evidence, discovered tests and reviewed assertions against every live criterion in [traceability](traceability.md).
- Run verified Sync on a clean checkout of the merged default-branch SHA, with `Features:Handover` on. Include lend.e2e.cjs, an item review in the browser run, the fake-clock overdue run across a DST boundary, the suspended-party browser checks, manual keyboard and narrow-screen evidence, and real M2 deletion for AC-18.
- Missing, skipped, failing or stale required evidence precludes Done.

## Gaps and observations

| Item | Evidence needed | Affects | Blocking |
|---|---|---|---|
| M8 merge | M8 is committed at `7ce0a73` on feature/us-0063-collect but not merged to main. Branch from that tip and rebase after the merge. Its traceability has not been synced. | All | No |
| Release | Loans stay behind the development-only handover switch. Turning it on for real users is an MVP release decision. | All | No |
| M2 integration | Real deletion refusal and release with [US-0057](../02-account/story.md). Check listing soft delete against M2 erasure. | T-1 (AC-18), T-7 | Blocks AC-18 closure and an incompatible T-7 schema |
| M7 suspension tests | Existing tests assert that suspension closes every active exchange. Narrow them to non-loan states rather than deleting them. | T-1, T-5 | No |
| Legacy item terms | Items agreed without a return-by date cannot start a loan. Check for such rows during T-1. | T-1 | No |
| Model names in the M8 plan | M8 names models that appear in no local matrix. This plan uses the planner matrix snapshot of 2026-10-31. | All | No |
| Observation: availability filter | US-012 AC1 (M3) lists an availability filter that does not exist yet. T-2 adds "Available now only", which also serves that criterion. Recheck M3 coverage separately. | T-2 | No |

## Verification summary

- This is planning only. Eight tasks cover all 22 criteria at revision 2: seven Agent-Assisted and one Human Tight-Loop, all with Scenario Review.
- Revision 2 re-grounded every task on committed M8 and kept valid revision 1 content. T-1, T-3, T-4, T-5 and T-7 changed references or constraints, and T-8 is new.
- Diagrams follow the Mermaid safety rules.
- No production changes, live schema inspection or runtime verification were made.
- Model availability in individual accounts is unverified.

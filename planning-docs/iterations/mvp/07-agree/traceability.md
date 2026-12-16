# US-0062 — Exchange traceability

[Story](story.md) revision 2 · [Plan](implementation-plan.md) revision 2 · **Implemented, awaiting review** · 16 December 2026

Generated snapshot at planning time. Inspected local `main` at `86a7f8b`. Only `planning-docs/iterations/mvp/02-account*` was dirty. The remote default branch wasn't fetched. This snapshot comes from the plan only. No tests or git evidence for this story exist yet, and tests were not run.

## Task evidence

| Task | Deliverable | Dependencies | Implementation commit or PR | Merge evidence | State |
|---|---|---|---|---|---|
| T-1 | Exchange schema, accept, hold, `/Exchanges` read views | M6 | Commits 4b9df6e, 20d95cd, b67a64c and 0dc1f40 on `feature/us-0062-agree`: schema, accept and hold, the Accept confirm step, on-hold notes, `/Exchanges` list and exchange page, the Activity `Exchange` target, the nav link and the held status on My listings. `ExchangeTests` (10 tests, 18 cases) and the T-1 tests in `ExchangePageTests` (14 tests, 19 cases) pass, covering M7-1 to M7-3 | Not merged | Implemented |
| T-2 | Conversation, proposals, agreed terms and changes | T-1 | Commits fb55048, f1df9af and 93e8117 on `feature/us-0062-agree`. `ExchangeTermsTests` (13 tests, 26 cases) and the T-2 tests in `ExchangePageTests` (11 tests, 15 cases) pass, covering M7-4 to M7-6. Coverage of the T-2 code is 96.9% of lines and 91.7% of branches. Approved at Scenario Review: messages don't check or bump the exchange version, and a newer message replaces the unseen message alert so it moves to the top of Activity | Not merged | Implemented |
| T-3 | Abandon, cancel with reason, review rule | T-2 | Commit b6fdcd2 on `feature/us-0062-agree`: `EndAsync` and the end control with its confirm step. `ExchangeEndTests` (7 tests, 9 cases), `ExchangeRulesTests` (1 test, 5 cases) and the T-3 tests in `ExchangePageTests` (3 tests) pass, covering M7-7 to M7-9. Coverage of the changed exchange code is 96.5% of lines and 94.1% of branches. The end confirm offers "Keep the exchange" to back out, and a proposal withdrawn by ending has no separate line | Not merged | Implemented |
| T-4 | Closure on suspension or listing removal, composite notifier, clock | T-3 | Commit fd56fec on `feature/us-0062-agree`: `CloseForMemberAsync` and `SweepAsync`, `ExchangeSuspensionNotifier` and `CompositeSuspensionNotifier` registered in the staff host, `ExchangeClock` in the member host, and the neutral "no longer active" display on the exchange page. `ExchangeClockTests` (7 tests, 9 cases), `ClosedExchangeIsReadOnlyAndGivesNoReason`, and the updated `SuspensionNotifierRegistrationTests` (2 tests) pass, covering M7-10 and M7-11. Coverage of the closure code is 96% of lines and 79% of branches. The uncovered branch is the recheck under the lock that finds nothing left to close. Both parties are alerted when the listing is removed, and the alerts give no reason | Not merged | Implemented |
| T-5 | Conversation reports and audited Moderator access | T-2 (link after T-3) | Commit 1746769 on `feature/us-0062-agree`: `/report/conversation/{exchangeId}` for parties only, the "Report this conversation" link, `OpenConversationAsync` with the claim and involvement checks, content in the case detail only after that Moderator's `ConversationOpened` entry with a `ConversationViewed` entry per render, the case page's conversation section and "Conversation access" list, and warn and escalate on conversation cases (including the Administrator's escalation queue). `ConversationReportTests` (7 tests), the T-5 tests in `ExchangePageTests` (2 tests) and `ConversationCasePageTests` (4 tests) pass, covering M7-12 and M7-13. Every new line runs except the case page's 409 when opening is refused, which the workflow tests cover. **Awaiting sign-off:** the access rules and audit assertions, and two choices made in implementation: a counter-report by the reported Member joins the same case, and the Administrator decides an escalated conversation case from the Moderator's note without seeing the conversation | Not merged | Implemented, awaiting Scenario Review |
| T-6 | Active exchanges as deletion blockers | T-3 | Commit 7914b3e on `feature/us-0062-agree`: `ExchangeWorkflow.ObligationsForMemberAsync` returns `MemberObligation(Kind, Id, ListingTitle, Counterparty, Path)` for each Negotiating or Agreed exchange in which the Member is either party, oldest first. `ExchangeObligationTests` (3 tests) pass, covering M7-14. M2's eligibility contract isn't built yet, so M2 T-3 confirms or adapts this shape. The "Former member" fallback can't be exercised until M2 erasure removes a profile | Not merged | Implemented |
| T-7 | `agree.e2e.cjs` demonstrations | T-1 to T-5 | On `feature/us-0062-agree` (commit to be recorded at Sync): `agree.e2e.cjs`, registered in `run-profile.cjs` after the request journey. `npm run test:e2e` passes every journey: profile, discovery, verification, moderation, session freshness, US-0061 demos 1 and 2, and US-0062 demos 1 and 2. Demo 2 shows the Moderator access list on the case page, so no SQL helper was needed. AC-8's deletion step is deferred to M2 `US-0057` T-5 | Not merged | Implemented |

## Criteria

| Criterion | Source | Tasks | Planned verification | Status |
|---|---|---|---|---|
| AC-1 | US-014 AC2 | T-1, T-7 | M7-1, M7-2, M7-15 | Implemented |
| AC-2 | US-015 AC1 | T-1, T-2, T-7 | M7-2, M7-4, M7-5, M7-15 | Implemented |
| AC-3 | US-015 AC2 | T-2, T-7 | M7-4, M7-5, M7-15 | Implemented |
| AC-4 | US-015 AC3 | T-2, T-7 | M7-4, M7-5, M7-15 | Implemented |
| AC-5 | US-015 AC4 | T-3, T-7 | M7-7, M7-9, M7-15 | Implemented |
| AC-6 | US-021 AC1 | T-3, T-7 | M7-7, M7-9, M7-15 | Implemented |
| AC-7 | US-021 AC2, US-019 AC2 | T-3, T-7 | M7-7, M7-8, M7-9, M7-15. Recheck in M8 | Implemented |
| AC-8 | US-009 AC2 | T-6 | M7-14. End-to-end manual check after M2 T-5 | Sharing side implemented (M7-14). Blocked end to end on M2 |
| AC-9 | US-043 AC2 | T-5, T-7 | M7-12, M7-13, M7-15 | Implemented, awaiting Scenario Review |
| AC-10 | Hold safeguard | T-1, T-3, T-7 | M7-1, M7-2, M7-7, M7-15 | Implemented |
| AC-11 | Access and concurrency | T-1, T-2, T-3 | M7-1, M7-2, M7-4, M7-7 | Implemented |
| AC-12 | Suspension and removal | T-4, T-7 | M7-10, M7-11, M7-15 | Implemented |
| AC-13 | Storage failure | T-1 to T-4 | M7-3, M7-6, M7-9, M7-10 | Implemented |

## Verification

On 16 December 2026, on `feature/us-0062-agree`: `dotnet build MarketConnect.slnx` succeeded. `MarketConnect.App.Tests` passed 322 of 322. `MarketConnect.Admin.Tests` passed 1023 of 1023, run after the App suite and not alongside it. `npm run test:e2e` passed every journey. Coverage was measured per task with dotnet-coverage. Remaining gaps are concurrency backstops, the recheck under a lock that finds nothing to close, and the "Former member" fallbacks, which need M2 erasure. The keyboard and screen-reader pass in the plan's manual checks hasn't been done.

### Review follow-up, 16 December 2026

- `227cefd` separates reports by reported member, protects held listings from concurrent edits and preserves the original unit. The additive `ExchangeSafeguards` migration uses the current listing unit for existing exchanges. Previously combined reports need manual review.
- `5883ce4` blocks actions on removed listings before the sweep, validates produce quantities, keeps retry forms available during outages, corrects held labels and radio styling, and marks only the viewer's displayed message alert as seen.

The solution built successfully. All 342 app tests and 1,023 admin tests passed on a sequential rerun after a SQL container startup failure and an IdentityServer teardown failure. All automated browser journeys passed. The AC-8 deletion step remains deferred to M2.

The app suite measured the following coverage with Coverlet. The counts show covered lines or branches over total lines or branches.

| File | Lines | Branches |
|---|---:|---:|
| ExchangeWorkflow.cs | 325/335 | 162/172 |
| ModerationWorkflow.cs | 701/776 | 163/192 |
| RequestWorkflow.cs | 309/324 | 109/116 |
| Exchanges/Details.cshtml.cs | 139/140 | 95/107 |
| Exchanges/Details.cshtml | 172/174 | 255/306 |
| Listings/Edit.cshtml.cs | 166/171 | 102/126 |

## Drift

None yet.

## Follow-up checks

1. AC-8 end to end once M2 `US-0057` T-5 ships the deletion page.
2. M8: cancel after one handover confirmation, refuse after both (`US-021 AC3`), and the review rule against the real review form.
3. M2 erasure: former-member attribution on exchange pages and conversations (`US-009 AC3`).

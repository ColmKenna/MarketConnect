# US-0064 — Traceability

Generated evidence snapshot · **In progress** · [Story](story.md) requirements_revision 2 · [Plan](implementation-plan.md) planned_against_revision 2

## Evidence scope

- Inspected `a75446c` on feature/us-0064-lend, on 17 December 2026 at 16:25 Dublin time.
- The worktree is clean apart from `MarketConnect.App.Tests/collect.e2e.cjs`, which differs only in line endings.
- Local main and `origin/main` are both at `112721a`. Remote freshness is unknown, because no fetch was made for this sync.
- M8 (US-0063) is now in main: `7ce0a73` is an ancestor of `112721a`.
- **None of the US-0064 commits is in main.** No PR exists and nothing has been pushed.

## Runtime verification

Verified Sync has not run, because there is no merged default-branch SHA to verify. All results below are **prior evidence from the feature branch**, recorded during implementation on 17 December 2026. None was re-run for this sync.

| Check | Tree | Command | Result |
|---|---|---|---|
| App tests, full | `81507ec`, plus the final deletion test at `c96883c` | `dotnet test MarketConnect.App.Tests --no-build` | 481 of 481 at `81507ec`, then ListingDeletionTests 8 of 8 at `c96883c` (482 in all). One class per full run failed in 1 ms at Testcontainers start, a different class each time, and passed when rerun alone. |
| Admin tests, full | `81507ec` | `dotnet test MarketConnect.Admin.Tests --no-build` | 1023 of 1023 |
| Suspension pages after the `/Suspended` notice | `a75446c` | `dotnet test MarketConnect.App.Tests --filter "FullyQualifiedName~LoanSuspensionTests\|FullyQualifiedName~SessionFreshnessTests\|FullyQualifiedName~Suspension"` | 36 of 36 |
| Browser journeys | `a75446c` | `node run-profile.cjs` with `Features__Handover=true` | Exit 0. All earlier journeys passed, plus US-0064 lendAndReturn, itemReview, deleteListing and suspendedLender. |
| EF model | `c488b24` | `dotnet ef migrations has-pending-model-changes` | No pending changes. Migrations `20261217144215_ItemLoans` and `20261217151503_ListingDeletion`. |
| Coverage | `81507ec` | `dotnet-coverage collect -f cobertura` over the App suite | 96.4% line and 87.7% branch for the changed classes. ListingWorkflow, Discovery, SuspendedModel and ExchangeSuspensionNotifier are at 100%. The remaining gaps are storage-failure and concurrency catches, plus the "can't be deleted" notice on My listings. |

**Story filter:** `dotnet test MarketConnect.App.Tests --filter "Story=US-0064"`. Add `&AC=AC-n` for one criterion. Story-qualify the AC filter, because US-0063's HandoverPageTests and PrivateReviewTests reuse the same AC numbers.

## Criteria

Tests are the xUnit methods tagged `[Trait("Story", "US-0064")]` and the matching `[Trait("AC", …)]`. "Browser" means a step of lend.e2e.cjs, called from agree.e2e.cjs. I reviewed the assertions against the current wording of each criterion.

| ID | Behaviour | Tasks | Tests | State |
|---|---|---|---|---|
| AC-1 | Confirm an item handover deliberately | T-1 | LoanTests.SecondItemConfirmationStartsTheLoanFromTheFrozenReturnByDate · LoanPageTests.ItemHandoverUsesRoleWordingAndShowsTheReturnByDate, SwitchOffHidesItemHandoverAndRejectsDirectSubmission · browser lendAndReturn | Implemented, not merged |
| AC-2 | Start the loan | T-1 | LoanTests.SecondItemConfirmationStartsTheLoanFromTheFrozenReturnByDate, LoanCannotBeCancelledOrRenegotiated, LoanStartingAfterItsDueDateStartsOverdueWithoutASeparateReminder, ConcurrentSecondConfirmationsStartOneLoan · LoanPageTests.LoanPageShowsTheDueDateAndOffersNoCancellation · browser lendAndReturn | Implemented, not merged |
| AC-3 | Show the item as on loan | T-2 | LoanPageTests.ListingProfileAndMyListingsShowOnlyTheDueDate · browser lendAndReturn | Implemented, not merged |
| AC-4 | Mark on-loan items in search | T-2 | LoanPageTests.SearchMarksOnLoanItemsAndAvailableNowLeavesThemOut · browser lendAndReturn | Implemented, not merged |
| AC-5 | Delete a listing only when nothing holds it | T-7 | ListingDeletionTests: HeldListingIsNotDeletedAndSaysWhy, ReturnedItemIsDeletedAndLeavesSearchAndRequestsWhileHistoryKeepsTheTitle, DeletionAndAcceptanceRaceLeavesOneWinner, StaleOtherOwnersAndClosedListingsAreRefused, MyListingsShowsTheReasonDuringALoanThenDeletesAfterAConfirmStep, ForgedAndStaleDeletePostsChangeNothing · browser lendAndReturn and deleteListing | Implemented, not merged |
| AC-6 | Edit during a loan | T-6 | LoanPageTests.SharerEditsTheDescriptionDuringALoanWhileTitleAndAvailabilityStayLocked · ExchangePageTests.HeldListingBlocksEditsUntilReleased (M7 lock, unchanged) · browser lendAndReturn | Implemented, not merged. See observation 1. |
| AC-7 | See what I hold | T-2 | LoanPageTests.ExchangesListBorrowedAndLentOutLoansSoonestDueFirst · browser lendAndReturn | Implemented, not merged |
| AC-8 | Remind before the due date | T-3 | LoanClockTests.RemindsOnTheDueDateAndFlagsOverdueAtMidnightOnce, AfterDowntimeTheStaleReminderIsSkippedAndOverdueFlagsOnce | Implemented, not merged |
| AC-9 | Flag overdue at midnight | T-3 | LoanClockTests.RemindsOnTheDueDateAndFlagsOverdueAtMidnightOnce, OverdueStartsAtIrishMidnightAcrossTheSpringClockChange, AfterDowntimeTheStaleReminderIsSkippedAndOverdueFlagsOnce, RequestFormAndActivityExplainTheOverdueLoan | Implemented, not merged. The DST run is a fake-clock .NET test, not a browser run. |
| AC-10 | Block requests while overdue | T-3 | LoanClockTests.OverdueSeekerCannotRequestUntilTheLoanIsResolved, RequestFormAndActivityExplainTheOverdueLoan | Implemented, not merged |
| AC-11 | Extend the due date | T-4 | LoanTests.SharerExtendsWithinBoundsAndTheSeekerIsTold, ExtendingAnOverdueLoanClearsTheFlagAndRearmsTheClock · LoanPageTests.EachPartySeesOnlyTheirLoanActions, ExtensionShowsRejectedDatesAndThenTheNewDueDate · browser lendAndReturn | Implemented, not merged |
| AC-12 | Confirm return | T-4, T-8 | LoanTests.SharerConfirmsTheReturnAndTheItemCanBeLentAgain · LoanPageTests.EachPartySeesOnlyTheirLoanActions, ReportThenConfirmReturnThroughInlineSteps · browser lendAndReturn | Implemented, not merged |
| AC-13 | Report a return | T-4 | LoanTests.SeekerReportsAReturnOnceWithoutClosingTheLoan · LoanPageTests.EachPartySeesOnlyTheirLoanActions, ReportThenConfirmReturnThroughInlineSteps · browser lendAndReturn | Implemented, not merged |
| AC-14 | Never escalate automatically | T-3 | LoanClockTests.OverdueLoanNeverEscalates | Implemented, not merged |
| AC-15 | Suspend the borrower | T-1, T-5 | LoanSuspensionTests.SuspendedBorrowerReachesOnlyTheirOwnLoan, LenderIsToldTheLoanContinuesAndCanStillExtendAndConfirmReturn, HandoverReminderSkipsAPendingItemWithASuspendedParty, ReinstatementRestoresNormalAccess · LoanTests.SuspensionDoesNotCloseAnItemThatMayHaveChangedHands | Implemented, not merged. No browser check yet: the browser journey suspends only the lender. |
| AC-16 | Suspend the lender | T-1, T-5 | LoanSuspensionTests.SuspendedLenderKeepsTheirLoanAndTheListingStaysHiddenAfterReturn · LoanTests.SuspensionDoesNotCloseAnItemThatMayHaveChangedHands, ListingRemovalDuringALoanLeavesTheLoanOpen · browser suspendedLender, through the real staff suspension | Implemented, not merged |
| AC-17 | Keep a pending item handover through suspension | T-5 | LoanSuspensionTests.PendingItemHandoverContinuesThroughSuspension, SuspendedPartyGetsNoTermsActionsOrRemindersAndUnconfirmedItemsStillClose · LoanTests.SuspensionDoesNotCloseAnItemThatMayHaveChangedHands, SuspensionStillClosesUnconfirmedItemsAndPendingProduce | Implemented, not merged |
| AC-18 | Block account deletion during a loan | T-1 | LoanTests.LoanIsAnOutstandingObligationForBothParties, SharerConfirmsTheReturnAndTheItemCanBeLentAgain (obligation released) | **Partial.** The obligation is listed and released. The real refusal needs M2's deletion page (US-0057 T-5), which isn't built. |
| AC-19 | Resolve races and failures | T-4, T-7 | LoanTests.ExtendAndReturnFromTwoTabsCommitOnce, ExtendingAnOverdueLoanClearsTheFlagAndRearmsTheClock, ConcurrentSecondConfirmationsStartOneLoan (tagged AC-2) · ListingDeletionTests.DeletionAndAcceptanceRaceLeavesOneWinner | Implemented, not merged |
| AC-20 | Protect the loan | T-1, T-4, T-5, T-7, T-8 | LoanTests.OnlyThePartiesCanConfirmAnItemHandover · LoanPageTests.OthersCannotSeeTheLoan, EachPartySeesOnlyTheirLoanActions, SwitchOffRejectsLoanActions, ListingProfileAndMyListingsShowOnlyTheDueDate · LoanSuspensionTests.SuspendedBorrowerReachesOnlyTheirOwnLoan · ListingDeletionTests.MyListingsShowsTheReasonDuringALoanThenDeletesAfterAConfirmStep, ForgedAndStaleDeletePostsChangeNothing · LoanReviewTests.ItemReviewFormAsksForConditionAndNeverMentionsProduce | Implemented, not merged |
| AC-21 | Support mobile and keyboard use | T-2, T-4, T-8 | LoanPageTests.ReportThenConfirmReturnThroughInlineSteps · LoanReviewTests.ItemReviewFormAsksForConditionAndNeverMentionsProduce · browser lendAndReturn (handover by keyboard at 375 px, no horizontal scroll) | **Partial.** Manual keyboard, focus-visibility and touch-target evidence isn't recorded. Extend and confirm return aren't driven by keyboard in the browser. |
| AC-22 | Review a returned loan | T-8 | LoanReviewTests: ReturnedLoanReviewsPublishTogetherWithTheSeekersConditionScore, ForbiddenScoreIsRejectedAndSavesNothing, LoanStillOpenOrCancelledCannotBeReviewed, LoneItemReviewIsRemindedAndPublishedAtTheDeadlineFromTheReturn, ProfileAveragesConditionOfItemsLentApartFromProduceQuality, ItemReviewFormAsksForConditionAndNeverMentionsProduce, ItemReviewsReturnNotFoundWithoutTheHandoverSwitchAndToStrangers · browser itemReview | Implemented, not merged |

**Supporting regression changes to M8 tests:**
- HandoverPageTests no longer expects item handovers to be refused.
- PrivateReviewTests.DeniesEveryExchangeExceptCompletedProduce drops its forced "item" case.
- Both changes are intended by M9 and recorded in their commits.

## Tasks

| Task | Outcome | State | Commits | Merged |
|---|---|---|---|---|
| T-1 | Start the loan on item handover | Implemented | `94d4a69` | No |
| T-2 | Show loans where people look | Implemented | `d270bd4` | No |
| T-3 | Remind, flag overdue and block requests | Implemented | `f6f8150` | No |
| T-4 | Extend, report and confirm return | Implemented | `e20246a` | No |
| T-5 | Keep loans going through suspension (Human Tight-Loop) | Implemented, **awaiting the human review the plan requires** | `81507ec`, plus the `/Suspended` notice in `a75446c` | No |
| T-6 | Edit a listing during a loan | Implemented | `679c579` | No |
| T-7 | Delete a listing when nothing holds it | Implemented | `c488b24`, `c96883c` | No |
| T-8 | Review a returned loan | Implemented | `fa909c1` | No |
| Browser | lend.e2e.cjs, called from agree.e2e.cjs | Implemented | `a75446c` | No |

The commits use the `feat(US-0064): T-n …` subject convention instead of trailers.

## Drift and observations

1. **AC-6, the title during a loan.**
   - The edit page also keeps the title read-only during a loan, and refuses a forged title change.
   - AC-6 lists the description, photographs and pickup area as editable, and doesn't mention the title.
   - The reason: exchange history and alerts name the listing by its title.
   - Confirm this choice, or amend AC-6 through a requirements edit.
2. **Deletion scope.** Beyond AC-5's text:
   - A listing that is collected, under moderation or hidden by a suspension can't be deleted.
   - A deleted listing disappears from My listings.
3. **Suspended-access tests.** `RequestSite.SessionHeader` opts a test client into a member session, so the suspension middleware runs in .NET tests. Without it, the middleware never ran for the shared test sign-in.
4. **Solution map.** The [M9 supplement](../solution-map.md#m9-planning-supplement) was scanned at `7ce0a73`, and its watched files have changed since. Rescan before re-planning. Sync doesn't rewrite it.
5. **Test infrastructure.** Testcontainers start-up fails in 1 ms for one random class per full App run. This is unrelated to US-0064 and is a candidate for test-infrastructure debt.
6. **Planned test classes.** The plan proposed extending SharingProfileTests, DiscoveryTests, RequestTests, ExchangeClockTests, SuspensionTests and ExchangeObligationTests. The evidence is in the new Loan* and ListingDeletion classes instead. No criterion lost coverage.

## Next verification

- Get the human review of T-5, then push and merge.
- Run verified Sync on a clean checkout of the merged main SHA with `Features__Handover=true`:
  - the story filter;
  - the full App and Admin suites;
  - `node run-profile.cjs`.
- Still needed for Done:
  - **AC-18:** the real M2 deletion refusal.
  - **AC-21:** recorded manual keyboard, focus and narrow-screen evidence.
  - **AC-15:** optionally, a suspended borrower in the browser.
- This snapshot can become stale.

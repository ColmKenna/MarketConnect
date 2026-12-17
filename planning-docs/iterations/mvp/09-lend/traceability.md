# US-0064 — Traceability

Generated planning snapshot · **Planned** · [Story](story.md) requirements_revision 2 · [Plan](implementation-plan.md) planned_against_revision 2

## Evidence scope

- `7ce0a73` on feature/us-0063-collect, inspected on 17 December 2026 at 12:50 Dublin time. M8 is committed there, on local main `1fd444d`, and is not merged to main.
- Remote freshness is unknown. The worktree holds only planning edits.

## Runtime verification

There is no verification target yet. Projects, test commands, filters, discovery and pass, fail and skip counts are N/A because implementation has not started.

- Nothing was run: no build, browser check, coverage or manual check.
- A local history search for US-0064 found no commits.
- No PR or merge evidence is recorded.

## Criteria

All criteria are **Not started**. Each row describes the required proof. No M9 production location, discovered test, reviewed assertion or result is claimed for any row.

| ID | Behaviour | Tasks | Proposed tests and levels | Remaining proof |
|---|---|---|---|---|
| AC-1 | Confirm an item handover deliberately | T-1 | LoanTests, HandoverTests, HandoverPageTests · SQL, page, browser | Item wording, return-by date in step, pending state, M8 freeze, switch off |
| AC-2 | Start the loan | T-1 | LoanTests, HandoverTests · SQL, page | Due date from frozen terms, both alerts, cancellation refused, past due date |
| AC-3 | Show the item as on loan | T-2 | LoanPageTests, DiscoveryPageTests, SharingProfileTests · page, browser | Marker on details, profile and My listings, no borrower leak |
| AC-4 | Mark on-loan items in search | T-2 | LoanPageTests, DiscoveryTests · SQL, page, browser | Distance order, Available now only, pre-handover holds still hidden |
| AC-5 | Delete a listing only when nothing holds it | T-7 | ListingDeletionTests, RequestClockTests · SQL, page, browser | Disabled reason, refused post, deletion after return, request closure, history title |
| AC-6 | Edit during a loan | T-6 | LoanPageTests, ExchangePageTests · page, browser | Editable text and photos, read-only fields, forged post, M7 lock before handover |
| AC-7 | See what I hold | T-2 | LoanPageTests, ExchangePageTests · page, browser | Ordering, overdue first, Lent out, empty state |
| AC-8 | Remind before the due date | T-3 | LoanClockTests, ExchangeClockTests · unit, SQL | Irish-time threshold, one reminder, late start, re-arm and suppression |
| AC-9 | Flag overdue at midnight | T-3 | LoanClockTests, ActivityNavigationTests · unit, SQL, page | 23:59 and 00:00, one alert each, persistent pinned notice, DST |
| AC-10 | Block requests while overdue | T-3 | LoanClockTests, RequestTests, RequestPageTests · SQL, page | Form explanation, stale form refusal, unblocked after resolution |
| AC-11 | Extend the due date | T-4 | LoanTests, LoanPageTests · SQL, page | Date bounds, flag clearing, Seeker alert, no Seeker action |
| AC-12 | Confirm return | T-4, T-8 | LoanTests, LoanPageTests, LoanReviewTests · SQL, page, browser | Completed, hold release, `EndedAt` at return, no `CollectedAt`, relending |
| AC-13 | Report a return | T-4 | LoanTests, LoanPageTests · SQL, page | One record and alert, loan unchanged |
| AC-14 | Never escalate automatically | T-3 | LoanClockTests · SQL | No effects after 30 days, no claim option |
| AC-15 | Suspend the borrower | T-1, T-5 | LoanTests, LoanSuspensionTests, SuspensionTests · SQL, page, browser | No closure, Sharer alert, wind-down pages only |
| AC-16 | Suspend the lender | T-1, T-5 | LoanTests, LoanSuspensionTests, SuspensionTests · SQL, page, browser | No closure, Seeker alert, Sharer actions through wind-down, listing hidden |
| AC-17 | Keep a pending item handover through suspension | T-5 | LoanSuspensionTests · SQL, page | Pending item kept, unconfirmed item and produce unchanged |
| AC-18 | Block account deletion during a loan | T-1 | ExchangeObligationTests, LoanTests · SQL, cross-story browser | Obligation listed and released. Real M2 refusal open. |
| AC-19 | Resolve races and failures | T-4 | LoanTests · SQL, page | Two-tab races, clock race, rollback and retry |
| AC-20 | Protect the loan | T-1, T-4, T-5, T-8 | LoanTests, LoanPageTests, LoanSuspensionTests · SQL, page | Visitor, unrelated Member, wrong party, suspended scope |
| AC-21 | Support mobile and keyboard use | T-2, T-4, T-8 | LoanPageTests, lend.e2e.cjs · browser, manual | Text status, focus, touch targets, repeated taps |
| AC-22 | Review a returned loan | T-8 | LoanReviewTests, PrivateReviewTests, ReviewPublicationTests, ReputationTests · SQL, page, browser | Eligibility, item form wording, forbidden scores, publication, separate profile average, switch off |

## Tasks

| Task | Outcome | Dependencies | State | Commit or PR | Merged |
|---|---|---|---|---|---|
| T-1 | Start the loan on item handover | M8 committed at `7ce0a73` | Not started | None found | Unverified |
| T-2 | Show loans where people look | T-1 | Not started | None found | Unverified |
| T-3 | Remind, flag overdue and block requests | T-1 | Not started | None found | Unverified |
| T-4 | Extend, report and confirm return | T-1, T-3 | Not started | None found | Unverified |
| T-5 | Keep loans going through suspension | T-1, T-4 | Not started | None found | Unverified |
| T-6 | Edit a listing during a loan | T-1 | Not started | None found | Unverified |
| T-7 | Delete a listing when nothing holds it | T-1, after T-6 in the listing lane | Not started | None found | Unverified |
| T-8 | Review a returned loan | T-4 | Not started | None found | Unverified |

## Drift and next verification

- Revision 2 adds AC-22 and T-8. No criteria were withdrawn and no tasks were superseded.
- Tag, discovery and test-level drift remain unverified.
- Confirm the M8 merge and the M2 dependency independently.
- After implementation, refresh against the merged branch. Record exact commands, counts, coverage gaps, manual results and remaining failures.
- This snapshot can become stale.

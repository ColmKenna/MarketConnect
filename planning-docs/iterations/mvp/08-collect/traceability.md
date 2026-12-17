# US-0063 — Traceability

Generated planning snapshot · **Planned** · [Story](story.md) requirements_revision 2 · [Plan](implementation-plan.md) planned_against_revision 2

Local main `1fd444d6982580acce744407de4023b017b36090`, 17 December 2026 at 09:21 Dublin time. Cached origin/main `c8daa8183ed8ab9ef3246e15cec2e2ba8f9cb6eb` is behind local main. Remote freshness unknown. Worktree contains planning edits including unrelated M2 and M7 documents. No production drift since the [M8 scan](../solution-map.md#m8-planning-supplement).

**Runtime verification** · No verification target. Projects, test commands, filters, discovery and pass/fail/skip counts are N/A because implementation has not started. No build, browser, coverage or manual execution. Local history search for US-0063 found no commits. No PR or merge evidence recorded.

## Criteria

All criteria are **Not started**. Each row describes required proof. No M8 production location, discovered test, reviewed assertion or result is claimed for any row. Existing M7 fixtures and tests are regression candidates in the [test matrix](implementation-plan.md#test-plan). Matrix levels describe planned suites. Record exact methods and assertion locations on Sync.

| ID | Behaviour | Tasks | Proposed tests and levels | Remaining proof |
|---|---|---|---|---|
| AC-1 | Confirm deliberately | T-1 | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests (HandoverTests) | Both wordings, warning, safe back and focus |
| AC-2 | Wait for the other person | T-1 | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests (HandoverTests) | Both orders, correct names, hold and one alert |
| AC-3 | Remind once | T-1 | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests (HandoverTests) | 24-hour threshold, no repeat or stale reminder |
| AC-4 | Cancel while waiting | T-2 | ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests (CollectionCompletionTests) | Reason, alert, released hold and review denial |
| AC-5 | Complete once | T-2 | ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests (CollectionCompletionTests) | Permanent closure, no loan or obligation and stale action refusal |
| AC-6 | Resolve races and failures | T-2 | ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests (CollectionCompletionTests) | Rollback, replay and one terminal outcome |
| AC-7 | Protect the exchange | T-1, T-2, T-3 | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests (HandoverTests) · ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests (CollectionCompletionTests) · ExchangeRulesTests, ExchangePageTests, RequestPageTests (PrivateReviewTests) | Unauthorised reads and writes, suspension and item rejection |
| AC-8 | Ask only relevant questions | T-3 | ExchangeRulesTests, ExchangePageTests, RequestPageTests (PrivateReviewTests) | Role fields, deadline and attribution notice |
| AC-9 | Validate and recover | T-3 | ExchangeRulesTests, ExchangePageTests, RequestPageTests (PrivateReviewTests) | Bounds, preserved input and retry |
| AC-10 | Restrict review authorship | T-3 | ExchangeRulesTests, ExchangePageTests, RequestPageTests (PrivateReviewTests) | Unique author, forbidden edits and all incomplete states |
| AC-11 | Keep the first review private | T-3, T-4, T-5 | ExchangeRulesTests, ExchangePageTests, RequestPageTests (PrivateReviewTests) · ExchangeClockTests, RequestClockTests (ReviewPublicationTests) · DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs (ReputationTests) | Private edit without payload or aggregate leak |
| AC-12 | Publish together | T-4, T-5 | ExchangeClockTests, RequestClockTests (ReviewPublicationTests) · DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs (ReputationTests) | Simultaneous release and one contribution each |
| AC-13 | Remind at 48 hours remaining | T-4 | ExchangeClockTests, RequestClockTests (ReviewPublicationTests) | Day 12 recipient selection and suppression |
| AC-14 | Close submissions at the deadline | T-4 | ExchangeClockTests, RequestClockTests (ReviewPublicationTests) | Exact cutoff, delayed sweep and empty window |
| AC-15 | Edit after publication | T-5 | DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs (ReputationTests) | Post-deadline edit replaces old scores and shows date |
| AC-16 | Show reputation by audience | T-5 | DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs (ReputationTests) | Public aggregate, private profile, omitted scores and empty state |
| AC-17 | Respect deletion | T-6 | SharingProfileTests, profile.e2e.cjs (ReviewAttributionTests) | Missing-profile fixture plus real M2 deletion and retained score |
| AC-18 | Support mobile and keyboard use | T-1, T-3, T-5 | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests (HandoverTests) · ExchangeRulesTests, ExchangePageTests, RequestPageTests (PrivateReviewTests) · DiscoveryPageTests, SharingProfileTests, discover.e2e.cjs (ReputationTests) | Browser and recorded keyboard, touch and status checks |
| AC-19 | Freeze the agreed terms | T-1, T-2 | ExchangeTermsTests, ExchangeClockTests, ExchangePageTests (HandoverTests) · ExchangeEndTests, ExchangeObligationTests, DiscoveryTests, RequestTests (CollectionCompletionTests) | Pending withdrawal, stale changes, changed terms race and cancellation |

## Tasks

| Task | Outcome | Dependencies | State | Commit or PR | Merged |
|---|---|---|---|---|---|
| T-1 | Confirm collection and freeze terms | None | Not started | None found | Unverified |
| T-2 | Complete produce and close the listing atomically | T-1 for the frozen agreement | Not started | None found | Unverified |
| T-3 | Submit private role-specific reviews | T-2 for the completion instant and parties | Not started | None found | Unverified |
| T-4 | Publish together or at the deadline | T-3 for review storage and author checks | Not started | None found | Unverified |
| T-5 | Edit published feedback and show reputation | T-3 and T-4 for author checks and published-only reads | Not started | None found | Unverified |
| T-6 | Preserve attribution after account erasure | T-5 for profile projection. M2 for real erasure evidence | Not started | None found | Unverified |

## Drift and next verification

Revision 2 adds AC-19 and preserves AC-1 through AC-18. No withdrawn criteria or superseded tasks. Tag, discovery and test-level drift remain unverified. Confirm the M2 dependency independently. Refresh after implementation against the merged branch and record exact commands, counts, coverage gaps, manual results and remaining failures. This snapshot can become stale.

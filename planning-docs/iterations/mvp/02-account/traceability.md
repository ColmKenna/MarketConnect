# US-0057 — Traceability

Generated planning snapshot · 2026-12-15 10:29 local · **Planned** · [Story](story.md) requirements_revision 1 · [Plan](implementation-plan.md) planned_against_revision 1

Inspected clean local default branch main `cb403629ce4d36658a50c0f77c77cac64fe42c0e` before documentation edits. Cached origin/main `c8daa81` is behind local main. Remote freshness unknown. No verification target. Build, discovery, tests and browser checks not run during planning. Commands and filters executed for verification, discovered counts, passed, failed and skipped counts are all N/A. No US-0057 implementation commits identified in local history.

## Criteria

All rows are **Not started**. Names and levels below are proposed. No M2 implementation location, discovered test, reviewed assertion or result is recorded for any row. See the [test plan](implementation-plan.md#test-plan) for M1 regression baselines. Do not count those as M2 evidence.

| ID | Source or extension | Behaviour | Tasks | Planned evidence | Remaining proof |
|---|---|---|---|---|---|
| AC-1 | US-054 AC1 | Request a link privately | T-2 | MemberReset (Admin unit + SQL integration and App browser) | Same public response and correct inbox eligibility |
| AC-2 | US-054 AC2 | Choose a valid password | T-2 | MemberReset (Admin unit + SQL integration and App browser) | Policy parity, field errors and mobile form |
| AC-3 | US-054 AC3 | End every old session | T-1, T-2 | SessionFreshness (Admin + App integration and browser), MemberReset (Admin unit + SQL integration and App browser) | Two browsers, delayed callback and fresh login |
| AC-4 | US-054 AC4 | Replace an unusable link | T-2 | MemberReset (Admin unit + SQL integration and App browser) | Expiry, race and replay |
| AC-5 | M1 continuity | Keep confirmation separate | T-2 | MemberReset (Admin unit + SQL integration and App browser) | Confirmation and lockout preserved |
| AC-6 | Recovery failure | Recover from interruption | T-2 | MemberReset (Admin unit + SQL integration and App browser) | Mail retry and credential rollback |
| AC-7 | US-009 AC1 | Leave permanently | T-3, T-4, T-5 | SharingErasure (App SQL integration), ClosureRecovery (Admin SQL integration + cross-host fault tests), DeleteMyAccount (Admin + App integration and browser) | Both stores, no profile and retained history later |
| AC-8 | US-009 AC3 | Protect former identity | T-3, T-4 | SharingErasure (App SQL integration), ClosureRecovery (Admin SQL integration + cross-host fault tests) | Old URL now, Former member on M7–M9 surfaces later |
| AC-9 | US-009 AC4 | Confirm completed erasure | T-4, T-5 | ClosureRecovery (Admin SQL integration + cross-host fault tests), DeleteMyAccount (Admin + App integration and browser) | Timing, mail ordering and temporary recipient purge |
| AC-10 | Deletion safeguard | Back out or fail proof | T-5 | DeleteMyAccount (Admin + App integration and browser) | Cancellation, subject binding, expiry and keyboard checks |
| AC-11 | Deletion failure | Distinguish refusal from pending work | T-3, T-4, T-5 | SharingErasure (App SQL integration), ClosureRecovery (Admin SQL integration + cross-host fault tests), DeleteMyAccount (Admin + App integration and browser) | Pre-commit rollback and durable restart |

## Tasks

| Task | Depends on | Matrix | Commit or PR | Merged | State |
|---|---|---|---|---|---|
| T-1 · Reject every stale member session | None | V1 | None recorded | No evidence | Not started |
| T-2 · Recover access from an emailed link | T-1 | V2 | None recorded | No evidence | Not started |
| T-3 · Erase an eligible sharing profile exactly once | T-1 | V3 | None recorded | No evidence | Not started |
| T-4 · Close access now and finish erasure after interruptions | T-1, T-2, T-3 | V4 | None recorded | No evidence | Not started |
| T-5 · Let a Member confirm or cancel permanent deletion | T-4 | V5 | None recorded | No evidence | Not started |

## Drift and follow-up

Seven [upstream checks](../02-account.md) plus four supporting scenarios. US-009 AC2 belongs to M7. Retain the [shared checks](../README.md#shared-checks) for attribution and outstanding obligations. No superseded tasks or withdrawn criteria. Tags, test levels and changes outside the touch map remain unverified. At Sync record actual test names, assertions, code paths, merged references, exact commands, counts and tested SHA. Record the approved timing and retention decisions before claiming completion.

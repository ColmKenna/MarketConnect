# US-0056 — Traceability

Generated planning snapshot · 2026-12-14 · [Story](story.md) revision 1 · [Plan](implementation-plan.md) revision 1 · **Planned**

Local main `438a5b3b73ba` with untracked planning documents. Remote freshness unknown. No verification target, build or tests run because this is initial planning. Discovery, results, reviewed assertions and merged implementation references are unknown for every row. None of the planned test names below is claimed as existing evidence.

## Criteria

Source numbers refer to the [M1 checklist](../01-join.md). The task numbers also identify [test matrix](implementation-plan.md#test-plan) rows, e.g. T-3 uses M3. Every row still needs implementation paths, actual test IDs, assertion review and results.

| Local ID | Upstream | Behaviour | Task | Planned test and level | Outstanding evidence |
|---|---|---|---|---|---|
| AC-1 | US-051 AC1 | Register with a name I control | T-1 | RegistrationForm (Unit + integration) | Not started. Check manual name edits and mobile layout. |
| AC-2 | US-002 AC4, US-002 AC5 | Consent before creation | T-1, T-2 | RegistrationForm (Unit + integration) and RegistrationDelivery (SQL) | Not started. Prove consent rollback. |
| AC-3 | US-051 AC4, US-051 AC5 | Correct mistakes | T-1 | RegistrationForm (Unit + integration) | Not started. Keyboard corrections. |
| AC-4 | US-051 AC2 | Join once | T-2 | RegistrationDelivery (SQL integration + mail capture) | Not started. Run matrix and inspect assertions. |
| AC-5 | US-051 AC3, US-002 AC2 | Recover discreetly | T-2 | RegistrationDelivery (SQL integration + mail capture) | Not started. Repeat with M2 recovery. |
| AC-6 | US-052 AC1 | Confirm on another device | T-3 | ConfirmationLifecycle (Integration + controlled clock) | Not started. Open on a second device. |
| AC-7 | US-052 AC2, US-052 AC3 | Recover from a stale link | T-3 | ConfirmationLifecycle (Integration + controlled clock) | Not started. Run matrix and inspect assertions. |
| AC-8 | US-052 AC4, US-053 AC4 | Replace only after password proof | T-3 | ConfirmationLifecycle (Integration + controlled clock) | Not started. Repeat after M2 reset. |
| AC-9 | US-053 AC1, US-053 AC2, US-046 AC1 | Return after sign-in | T-4 | MemberSignIn (Integration + two-host browser) | Not started. Repeat against T-6 profile and M6 listing. |
| AC-10 | US-053 AC3 | Limit failed attempts | T-4 | MemberSignIn (Integration + two-host browser) | Not started. Run matrix and inspect assertions. |
| AC-11 | US-053 AC5, US-055 AC2, US-055 AC3 | Expire both sessions | T-5 | SessionBoundaries (Integration + browser) | Not started. Run matrix and inspect assertions. |
| AC-12 | US-055 AC1 | Leave safely | T-5 | SessionBoundaries (Integration + browser) | Not started. Repeat on profile page. |
| AC-13 | US-002 AC1, US-002 AC3 | Start sharing | T-6 | ProfileBoundary (SQL integration + browser) | Not started. Check M3 browsing, M4 status and M6 request. |
| AC-14 | New | Separate owner and reader views | T-6 | ProfileBoundary (SQL integration + browser) | Not started. Run matrix and inspect assertions. |
| AC-15 | New | Control visibility | T-7 | PrivacyPreference (Unit + SQL integration + browser) | Not started. Repeat with M3 listings, M8 reviews and future optional content. |
| AC-16 | US-046 AC2 | Protect another Member’s preference | T-7 | PrivacyPreference (Unit + SQL integration + browser) | Not started. Recheck each new protected action. |
| AC-17 | New | Recover from interrupted registration | T-2 | RegistrationDelivery (SQL integration + mail capture) | Not started. Run matrix and inspect assertions. |
| AC-18 | New | Retry profile setup | T-6 | ProfileBoundary (SQL integration + browser) | Not started. Run matrix and inspect assertions. |
| AC-19 | New | Avoid false saves | T-7 | PrivacyPreference (Unit + SQL integration + browser) | Not started. Run matrix and inspect assertions. |

## Tasks

| Task | Depends on | Status | Commit or PR | Merged |
|---|---|---|---|---|
| T-1 Choose a profile name and correct registration errors | None | Not started | None recorded | Unverified |
| T-2 Create one account and deliver the right private instructions | T-1 | Not started | None recorded | Unverified |
| T-3 Confirm once and replace a link safely | T-2 | Not started | None recorded | Unverified |
| T-4 Sign in and return to a protected member destination | T-3, T-2 | Not started | None recorded | Unverified |
| T-5 Remember a session and sign out across both hosts | T-4 | Not started | None recorded | Unverified |
| T-6 Land on home with one private profile | T-5, T-4 | Not started | None recorded | Unverified |
| T-7 Change privacy and audit denied writes | T-6 | Not started | None recorded | Unverified |

## Drift and verification

The approved US-052 AC1 outcome requires explicit sign-in. US-052 AC4 now requires password proof. Apply [story](story.md) AC-6 and AC-8 during review even while the source checklist retains its earlier wording. M2 owns password reset. The original shared checks stay open.

No test-tag audit, level comparison or merged-history verification performed. On Sync record default branch, SHA, worktree state, exact commands, test projects, discovery and pass/fail/skip counts, manual evidence and outstanding discrepancies. Never treat Admin page rendering as proof of member authentication.

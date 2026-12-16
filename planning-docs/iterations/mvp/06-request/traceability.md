# US-0061 — Request traceability

[Story](story.md) revision 1 · [Plan](implementation-plan.md) revision 1 · **Planned** · 16 December 2026

Generated snapshot. It was collected on 2026-12-16 from the plan only, at local `main` `60c05fe` (M5 `US-0060` merged). Default-branch freshness against a remote is unknown and wasn't fetched. No M6 application code or tests exist yet. Tests not run.

## Task evidence

| Task | Deliverable | Dependencies | Implementation commit or PR | Merge evidence | State |
|---|---|---|---|---|---|
| T-1 | Request schema, submit, party views, alerts, `/Requests` | M5 | Pending | Pending | Planned |
| T-2 | Sharer review summary and decline | T-1 | Pending | Pending | Planned |
| T-3 | Nudge, keep open, expiry, pinned Activity block | T-2 | Pending | Pending | Planned |
| T-4 | Material-change alerts, closure sweep, suspension notifier | T-3 | Pending | Pending | Planned |
| T-5 | Join prompt and return after sign-in or registration | T-1 | Pending | Pending | Planned |
| T-6 | `request.e2e.cjs` demonstrations | T-1 to T-5 | Pending | Pending | Planned |

## Criteria

| Criterion | Source | Tasks | Planned verification | Status |
|---|---|---|---|---|
| AC-1 | US-003 AC1 | T-5, T-6 | M6-11, M6-13 | Not started |
| AC-2 | US-003 AC2 | T-5, T-6 | M6-11, M6-12, M6-13 | Not started |
| AC-3 | US-013 AC1 | T-1, T-6 | M6-1, M6-2, M6-13 | Not started |
| AC-4 | US-013 AC4 | T-1, T-3 | M6-1, M6-6 | Not started |
| AC-5 | US-013 AC5 | T-3, T-6 | M6-6, M6-13 plus the seeded manual check | Not started |
| AC-6 | US-014 AC1 | T-2, T-6 | M6-4, M6-13 | Not started |
| AC-7 | US-014 AC3 | T-2, T-6 | M6-4, M6-13 | Not started |
| AC-8 | US-014 AC4 | T-3 | M6-6 | Not started |
| AC-9 | US-008 AC4 | T-3, T-6 | M6-7, M6-13 | Not started |
| AC-10 | US-016 AC2 | T-4, T-6 | M6-8, M6-13 | Not started |
| AC-11 | US-013 AC3 | T-1, T-6 | M6-1, M6-13 | Not started |
| AC-12 | Access safeguard | T-1, T-2 | M6-1, M6-2, M6-4 | Not started |
| AC-13 | Closure and M5 hook | T-4 | M6-9, M6-10 | Not started |
| AC-14 | Storage failure | T-1, T-2, T-3 | M6-3, M6-5, M6-6 | Not started |

## Drift

None. No implementation references exist yet.

## Deployment and follow-up checks

1. Apply the M6 migration on `MarketConnectDb` after `20261216111939_ModerationFoundation` before serving either host.
2. Confirm that `MarketConnect.Admin` resolves the request suspension notifier rather than `NoCounterparties`.
3. Repeat request submission with an overdue loan in M9 (`US-013 AC2`), and add acceptance when M7 lands (`US-014 AC2`).

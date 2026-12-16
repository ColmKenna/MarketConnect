# US-0060 — Moderation traceability

[Story](story.md) revision 1 · [Plan](implementation-plan.md) revision 1 · **Planned** · 16 December 2026

Planned on branch `feature/us-0060-moderate` from local `main` at `2a191dc` (with M4 `US-0059` merged). No M5 application code or tests have been implemented yet.

## Task evidence

| Task | Deliverable | Dependencies | Implementation commit or PR | Merge evidence | State |
|---|---|---|---|---|---|
| T-1 | Schema, listing moderation states, generalized Activity and retention options | M1, M3, M4 | Pending | Pending | Planned |
| T-2 | Grant and revoke Moderator authority with durable audit | T-1 | Pending | Pending | Planned |
| T-3 | Report a listing or Member profile with repeat grouping | T-1 | Pending | Pending | Planned |
| T-4 | Moderation queue, 15-minute claim, severity triage and dismissal | T-1, T-2, T-3 | Pending | Pending | Planned |
| T-5 | Uphold listing and Member reports (permanent/soft removal, resubmission, warning, escalation) | T-4 | Pending | Pending | Planned |
| T-6 | Administrator suspension, restricted `/Suspended` experience and reinstatement | T-1, T-5 | Pending | Pending | Planned |
| T-7 | Generalized Activity alert navigation and M5 browser verification | T-5, T-6 | Pending | Pending | Planned |

## Criteria

| Criterion | Source | Tasks | Planned verification | Status |
|---|---|---|---|---|
| AC-1 | US-006 AC1 | T-3 | `ModerationTests` (report validation, self-report/Visitor rejection) + `moderate.e2e.cjs` | Planned |
| AC-2 | US-006 AC3 | T-3 | `ModerationTests` (repeat report grouping + concurrent first-report race) + `moderate.e2e.cjs` | Planned |
| AC-3 | US-043 AC1 | T-4 | `ModerationTests` (grouped queue projection, self-exclusion, empty state) + `moderate.e2e.cjs` | Planned |
| AC-4 | US-043 AC3 | T-4 | `ModerationTests` (15-min claim lock/expiry, severity reorder `Critical > High > Medium > Unassigned > Low`) + `moderate.e2e.cjs` | Planned |
| AC-5 | US-043 AC4, US-006 AC2 | T-4 | `ModerationTests` (dismissal reason, multi-reporter alerts, 7-yr history) + `moderate.e2e.cjs` | Planned |
| AC-6 | US-044 AC1, US-006 AC2 | T-5 | `ModerationTests` (permanent vs soft removal, discovery exclusion, edit & resubmit loop) + `moderate.e2e.cjs` | Planned |
| AC-7 | US-044 AC2, US-006 AC2 | T-5, T-6 | `ModerationTests` (formal warning vs escalation handoff, final reporter notification) + `moderate.e2e.cjs` | Planned |
| AC-8 | US-044 AC3, US-048 AC4 | T-1, T-4, T-5, T-6 | `ModerationTests` (`RetainUntilUtc` 7-yr defaults, staff history views, audit failure rollback) | Planned |
| AC-9 | US-048 AC1 | T-6 | `ModerationTests` (mandatory reason, non-self, `SuspensionHidden`, `/Suspended` enforcement) + `moderate.e2e.cjs` | Planned |
| AC-10 | US-048 AC4 | T-6 | `ModerationTests` (selective restore preserving paused/expired/removed, 7-yr history retained) + `moderate.e2e.cjs` | Planned |
| AC-11 | US-008 AC3 | T-1, T-7 | `ModerationTests` + `moderate.e2e.cjs` (direct navigation from `/Activity` to every target, no 404 on removed listing, M4 regression) | Planned |
| AC-12 | Staff isolation & resilience | T-2, T-4, T-6 | `AdminAuthorizationIntegrationTests` + `ModerationTests` (`Moderator` vs `SysAdmin` isolation, revocation, audit rollback) | Planned |

## Deployment and follow-up checks

1. Apply the M5 EF Core migration on `MarketConnectDb` after `20261216094033_MemberVerification` before serving either host.
2. Configure `Moderation:CaseRetentionYears` (default `7`), `Moderation:SuspensionRetentionYears` (default `7`), and `Moderation:SupportContactUrl` before production deployment.
3. Grant `Moderator` authority to designated staff via `/Admin/Moderators`; keep `SysAdmin` duties separate from routine moderation triage.
4. Repeat suspension and Activity navigation checks as M6 (requests), M7 (private conversations & conversation reporting), M9 (active loan return during suspension), and Iteration 3 (project commitments) land.

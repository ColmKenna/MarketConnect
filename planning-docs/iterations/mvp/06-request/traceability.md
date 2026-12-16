# US-0061 — Request traceability

[Story](story.md) revision 1 · [Plan](implementation-plan.md) revision 1 · **Merged locally** · 16 December 2026

Verified on `feature/us-0061-request` at `1111ee0`. The branch started from local `main` at `60c05fe`, after M5 (`US-0060`) merged. This record is committed on the branch, and the branch is fast-forwarded into local `main` with it. Nothing has been pushed, and the remote default branch wasn't fetched.

## Task evidence

| Task | Deliverable | Dependencies | Implementation commit or PR | Merge evidence | State |
|---|---|---|---|---|---|
| T-1 | Request schema, submit, party views, alerts, `/Requests` | M5 | `5382e91` | Local fast-forward of `main` | Merged locally |
| T-2 | Sharer review summary and decline | T-1 | `abc62c0` | Local fast-forward of `main` | Merged locally |
| T-3 | Nudge, keep open, expiry, pinned Activity block | T-2 | `230c753` | Local fast-forward of `main` | Merged locally |
| T-4 | Material-change alerts, closure sweep, suspension notifier | T-3 | `e1fefea` | Local fast-forward of `main` | Merged locally |
| T-5 | Join prompt and return after sign-in or registration | T-1 | `061ed53` | Local fast-forward of `main` | Merged locally |
| T-6 | `request.e2e.cjs` demonstrations | T-1 to T-5 | `1111ee0` | Local fast-forward of `main` | Merged locally |

## Criteria

| Criterion | Source | Tasks | Verification | Status |
|---|---|---|---|---|
| AC-1 | US-003 AC1 | T-5, T-6 | `JoinPageTests`, `JoinReturnTests`, `request.e2e.cjs` demo 1 | Passed on branch |
| AC-2 | US-003 AC2 | T-5, T-6 | `JoinPageTests`, `JoinReturnTests`, `BackToBrowsingLinkTests` (Admin), `request.e2e.cjs` demo 1 | Passed on branch |
| AC-3 | US-013 AC1 | T-1, T-6 | `RequestTests`, `RequestPageTests`, `request.e2e.cjs` demo 1 | Passed on branch |
| AC-4 | US-013 AC4 | T-1, T-3 | `RequestTests`, `RequestClockTests` | Passed on branch |
| AC-5 | US-013 AC5 | T-3, T-6 | `RequestClockTests`, `request.e2e.cjs` demo 2 (seeded near-expiry request, nudged by the real clock) | Passed on branch |
| AC-6 | US-014 AC1 | T-2, T-6 | `RequestPageTests`, `request.e2e.cjs` demo 1 | Passed on branch |
| AC-7 | US-014 AC3 | T-2, T-6 | `RequestTests`, `request.e2e.cjs` demo 2 | Passed on branch |
| AC-8 | US-014 AC4 | T-3 | `RequestClockTests`, `request.e2e.cjs` demo 2 | Passed on branch |
| AC-9 | US-008 AC4 | T-3, T-6 | `RequestPageTests`, `request.e2e.cjs` demo 2 | Passed on branch |
| AC-10 | US-016 AC2 | T-4, T-6 | `RequestChangeTests` (through the real listing editor), `request.e2e.cjs` demo 1 | Passed on branch |
| AC-11 | US-013 AC3 | T-1, T-6 | `RequestTests`, `request.e2e.cjs` demo 1 | Passed on branch |
| AC-12 | Access safeguard | T-1, T-2 | `RequestTests`, `RequestPageTests`, `request.e2e.cjs` demo 2 (paused listing) | Passed on branch |
| AC-13 | Closure and M5 hook | T-4 | `RequestClockTests` (closure sweep, notifier), `SuspensionNotifierRegistrationTests` (Admin) | Passed on branch |
| AC-14 | Storage failure | T-1 to T-4 | `RequestPageTests`, `RequestClockTests`, `RequestChangeTests` | Passed on branch |

## Verification

- `dotnet build MarketConnect.slnx` reported no warnings or errors.
- Both suites passed in Debug: 208 App tests and 1,019 Admin tests.
- The browser suite (`npm run test:e2e`) passed both M6 demonstrations and the existing profile, Discovery, Verification, Moderation and session freshness journeys. Screenshots are in `artifacts/request/`, which git ignores.
- Coverage of the request code changed in T-4 was 96.5% of lines and 89% of branches. The only uncovered lines are concurrency catches from T-1 to T-3. `JoinReturn` and the `/Join` page had 100% line and 93% branch coverage.
- Planned test names that were consolidated:
  - The material-change tests are in `RequestChangeTests`.
  - The closure and notifier tests are in `RequestClockTests`.
  - M6-12 is the `BackToBrowsingLinkTests` theory in `MarketConnect.Admin.Tests`.
- `JoinPageTests` shares the `RequestPageTests` host and database (`RequestSiteCollection`), so the App suite starts no more SQL Server containers than before.

## Drift

- **Sign in on `/Join`.** The plan made *Sign in* a link to the request form. As agreed during implementation, it goes through `/Join?handler=SignIn`, which also sets the return cookie and then redirects to the form. A Visitor who switches to registration from the sign-in page therefore still comes back to the request form.
- **Closure trigger.** `SuspensionAdministration` calls the notifier, which closes a suspended Member's requests straight away. The request clock closes any it missed, and any request on a listing that becomes unrequestable, within about a minute.

## Deployment and follow-up checks

1. Apply the M6 migration `20261216155153_ListingRequests` on `MarketConnectDb` after `20261216111939_ModerationFoundation` before serving either host.
2. Confirm that `MarketConnect.Admin` resolves `RequestSuspensionNotifier` rather than `NoCounterparties`. `SuspensionNotifierRegistrationTests` checks this.
3. The return cookie is `SameSite=Lax`. It arrives with the sign-in callback only while the identity host and the member app share a site, as they do locally. If production serves them from different registrable domains, a newly registered Member lands on the home page instead of the request form. That deployment would need `SameSite=None` or a query response mode.
4. Repeat request submission with an overdue loan in M9 (`US-013 AC2`). Add acceptance when M7 lands (`US-014 AC2`).
5. M2 erasure (`US-0057`) must close open requests and anonymise purpose text. This is still open from planning.

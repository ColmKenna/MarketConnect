# US-0059 — Verification traceability

[Story](story.md) revision 1 · [Plan](implementation-plan.md) revision 1 · **In progress** · 16 December 2026

All eight tasks are implemented on `feature/us-0059-verify` at `127f89ab33d0783f09edc3eadc39ac1bbdce2657`, based on local main `4651e66`. Awaiting merge and verification on main. M2 remains separate.

## Task evidence

| Task | Deliverable | Dependencies | Implementation commit or PR | Merge evidence | State |
|---|---|---|---|---|---|
| T-1 | Separate residential locality from discovery | M1, M3 | 127f89a | Pending | Implemented |
| T-2 | Grant and revoke review authority | M1 | 127f89a | Pending | Implemented |
| T-3 | Submit and withdraw private evidence | T-1 | 127f89a | Pending | Implemented |
| T-4 | Review an exclusive case in a protected viewer | T-2, T-3 | 127f89a | Pending | Implemented |
| T-5 | Decide once, erase evidence and show history | T-4 | 127f89a | Pending | Implemented |
| T-6 | Declare a move and verify the new address | T-5 | 127f89a | Pending | Implemented |
| T-7 | Correct an unverified registered name | T-5 | 127f89a | Pending | Implemented |
| T-8 | Show private activity, counts and overdue alerts | T-5, T-6, T-7 | 127f89a | Pending | Implemented |

## Criteria

The 28 planned checks are grouped into executable tests and browser journeys below. SQL tests use disposable databases. The ten new tests are in [VerificationTests.cs](../../../../MarketConnect.App.Tests/VerificationTests.cs). Browser assertions live in [verify.e2e.cjs](../../../../MarketConnect.App.Tests/verify.e2e.cjs) and [discover.e2e.cjs](../../../../MarketConnect.App.Tests/discover.e2e.cjs).

| Criterion | Tasks | Branch evidence |
|---|---|---|
| AC-1 | T-3 | IndependentReceiptsAndConcurrentSubmissions and verify.e2e.cjs submit separate identity and address evidence and show independent receipts. |
| AC-2 | T-3 | EvidenceLimits rejects empty, excessive, oversized, malformed and unreadable files. OnlyRenderedPagesSurviveAnUpload converts synthetic JPEG, PNG and PDF files to JPEG pages. |
| AC-3 | T-3 | IndependentReceiptsAndConcurrentSubmissions races two database contexts. Invalid locality and failed session checks create no extra case. Rendering precedes the transaction. |
| AC-4 | T-1, T-6 | UpgradeDiscoveryProfiles runs the M3 schema forward, blocks ambiguous approvals and preserves search and dismissal with no residence. discover.e2e.cjs changes the default after publishing. |
| AC-5 | T-1, T-6 | ProfileShowsPausedUntilExpiryAndOnlyOwnerCanToggle checks no residence and an explicit residence. discover.e2e.cjs checks the distinct Member and pickup distances. |
| AC-6 | T-6 | MoveDuringReviewAndProtectApprovedName checks independent identity, previous status, replacement dates and stale claims. verify.e2e.cjs confirms a same-town move. |
| AC-7 | T-2, T-4 | GrantMatrixClaimRaceAndActiveRenewal denies self assignment, self review, wrong issuer and revoked access. verify.e2e.cjs denies the general administrator and clears the viewer on revocation. |
| AC-8 | T-4 | IndependentReceiptsAndConcurrentSubmissions and GrantMatrixClaimRaceAndActiveRenewal check receipt ordering, competing reviewers, renewal, exact expiry and exit. |
| AC-9 | T-5 | MoveDuringReviewAndProtectApprovedName checks both dated approvals. verify.e2e.cjs approves a PDF-backed case and checks its visibility. |
| AC-10 | T-1, T-5, T-6 | ReaderProjectionContainsExactlyThePermittedCurrentFields checks both privacy modes. The discovery and verification browser journeys inspect Visitor and Member output. |
| AC-11 | T-5 | WeekendAgeingRejectionAndResubmission checks invalid reasons, Other, retained notes and a fresh clock. verify.e2e.cjs checks the private reason link. |
| AC-12 | T-4, T-5 | AuditFailureRollsBackPurgeAndCompetingDecisionsCommitOnce prevents reads when audit fails. The browser decodes rendered pages behind a claim. |
| AC-13 | T-5 | AuditFailureRollsBackPurgeAndCompetingDecisionsCommitOnce races approval against rejection and checks one outcome, one unseen entry and zero pages. |
| AC-14 | T-4, T-8 | WeekendAgeingRejectionAndResubmission advances a fake clock through Sunday at 48 hours and one second later, then repeats the scan. |
| AC-15 | T-3, T-4, T-6 | IndependentReceiptsAndConcurrentSubmissions checks ownership, immediate deletion and stale reads. verify.e2e.cjs observes the open viewer clear. |
| AC-16 | T-8 | verify.e2e.cjs checks seen withdrawals, unseen outcomes, links and privacy. WeekendAgeingRejectionAndResubmission checks no duplicate alerts. |
| AC-17 | T-8 | DisplayedOnly verifies 23 unseen, 20 displayed, one concurrent arrival, a forged receipt, replay and the older page. |
| AC-18 | T-7 | verify.e2e.cjs corrects a name with both cases pending, signs in again and checks both withdrawals. FailedPurgeRollsBackNameAndBothCases checks rollback. |
| AC-19 | T-7 | MoveDuringReviewAndProtectApprovedName denies changes after a move. verify.e2e.cjs checks wrong password and the direct support-only page. |
| AC-20 | T-3, T-5, T-7, T-8 | FailedPurgeRollsBackNameAndBothCases and AuditFailureRollsBackPurgeAndCompetingDecisionsCommitOnce inject SQL failures and check recovery. Activity shares the transaction. |

## Verification on the branch

- Rider solution build succeeded with no reported problems. Roslyn scanned nine projects with zero errors and warnings. Rider excluded the planning documents and Directory.Packages.props. The package XML parsed, the solution restored and Git whitespace checks passed.
- `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build` reported no differences. The upgrade test used disposable SQL Server. No Identity schema change was needed.
- `dotnet test MarketConnect.slnx --no-build --list-tests` discovered all ten VerificationTests. The complete run used `dotnet test MarketConnect.slnx --no-build --logger trx --collect:"XPlat Code Coverage" --results-directory artifacts/m4clean`. **1,053 passed, 0 failed, 0 skipped** across 994 Admin and 59 App tests. An earlier run concurrent with instrumented browsers failed in MemberSessionIssuanceTests teardown when Duende TokenCleanupHost stopped before starting.
- From MarketConnect.App.Tests, `npm ci`, `npm run install:browser` and `npm run test:e2e` passed. The final instrumented run via `dotnet-coverage collect -f cobertura -o ../artifacts/m4browser.xml "node run-profile.cjs"` passed profile, discovery, verification and two-browser session freshness. Verification used separate Member, staff administrator and reviewer sessions, synthetic files and a real disposable database. Two-reviewer races used SQL tests.
- See the local ignored report `artifacts/m4-coverage.md` for line and branch counts and missed lines by file, separately for Coverlet and browser instrumentation. The workflow exercised 186/190 lines and 19/22 branch outcomes in the test suite. Browser tests exercised the cross-host UI and name correction. Remaining gaps include invalid input combinations, unsupported platforms, worker outage logging and deployment configuration failures. AppHost orchestration was outside these runners.

## Deployment and recovery

1. Apply the sharing migration before serving either host. Reconcile any legacy true verification flags with independent records before conversion. Keep both database catalogs on the same SQL Server instance. The Identity host requires access to MarketConnectDb, including a transaction spanning the catalogs for name correction. A session version change invalidates prior Member credentials. Recheck account closure when M2 ships.
2. Use a separate staff account and grant Verification Reviewer from `/Admin/Reviewers`. Open `/Verification` on the staff host for review. Reviewers assess document validity manually. Address evidence uses the inclusive three-calendar-month window ending on the submission date in Dublin. Identity must remain valid on the review date.
3. Development is for synthetic uploads. Outside Development, leave `Verification:StorageApproved` off until the evidence store, database and log backups, replica retention, upload buffering, crash dumps and restore procedures have been validated. Files use a 10 MiB limit, a 32 megapixel image limit, 30 pages per PDF and a 64 MiB total rendered budget. Only JPEG renderings enter EvidencePage. The viewer requires an authenticated claim, audits reads before delivery and checks access every five seconds. Screenshots cannot be prevented.
4. A terminal transition deletes all case images and commits the record, audit and activity together. On failure reload the case before retrying. Failed transactions roll back. After withdrawal or a decision the live store has no evidence rows. Backup erasure and production support routing remain deployment checks. The review clock scans once per minute and catches up on restart.
5. The branch has no merge evidence. Repeat the verification on main after integration. A separate human accessibility walkthrough and live deployment data checks were outside this automated run.

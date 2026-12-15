# US-0058 — Traceability

Generated 2026-12-15 18:28 Dublin · **Done** · [Story](story.md) requirements_revision 1 · [Plan](implementation-plan.md) planned_against_revision 1

All six tasks merged into local `main` by fast-forward from `d7415e1` to `68745dfddff93ded15259578d7d4a8a63ba89034`. The implementation commit `40e238c46ddcbb87dedf300e50c8417ee4a5260f` is an ancestor. The only intervening changes were M3 documentation. The status update follows verification and changes no application code.

## Evidence scope

The verification target was a clean checkout of local `main` at `68745dfddff93ded15259578d7d4a8a63ba89034`. The working tree was clean before and after the checks. M2 changes remained in a separate checkout. Cached origin/main was `c8daa8183ed8ab9ef3246e15cec2e2ba8f9cb6eb`. Remote freshness is unknown. No fetch or push was performed.

| Command from the clean repository root | Result |
|---|---|
| `dotnet build MarketConnect.slnx -v:q` | Restore and build passed with zero warnings and errors. |
| `dotnet test MarketConnect.slnx --no-build --logger "trx" --collect:"XPlat Code Coverage" --results-directory artifacts/verified -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[MarketConnect.App]*,[MarketConnect.Domain]*,[MarketConnect.Data]*"` | No test filter. Admin 991/991 and App 49/49 passed. Total 1,040 discovered and executed, zero failures or skips. All 23 Discovery cases passed. |
| `npm --prefix MarketConnect.App.Tests ci --no-audit --no-fund`, `npm --prefix MarketConnect.App.Tests run install:browser`, `npm --prefix MarketConnect.App.Tests run test:e2e` | All three journeys passed with disposable SQL Server and Mailpit. Profile, US-0058 Discovery and two-browser session freshness. |
| `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build` | No model drift. Migration exercised in disposable databases. |
| `git diff --check d7415e1 HEAD` | Passed. |

Prior evidence on 2026-12-15 at 18:23 covered the feature branch before merge. The initial solution run passed 991 Admin and 46 App cases. Three more App cases were added. After correcting missing route data in a test fixture the App retry passed 49/49. The clean merged run above supersedes that evidence.

## Criteria

All 15 rows passed on the merged revision. Each named test was matched to a passing TRX result. Page names refer to MarketConnect.App/Pages, services to MarketConnect.App. See MarketConnect.App.Tests/DiscoveryTests.cs for unit and SQL-backed handler checks, DiscoveryPageTests.cs for the HTTP response test and discover.e2e.cjs for browser assertions. Names below supersede proposed test names in the plan.

| ID | Tasks | Implementation | Evidence | Assertion |
|---|---|---|---|---|
| AC-1 | T-1, T-6 | Location, Profile | SettingsRejectUnknownTownsAndRememberDismissalAfterRemoval | A dismissed prompt stays dismissed after a new request and clearing the location. |
| AC-2 | T-1, T-5, T-6 | Discover, Location | TemporarySearchDoesNotReplaceSavedLocationOrDismissal | The stored Maynooth location survives a Celbridge search. |
| AC-3 | T-2 | Listings/Edit | FilterBeforePagingAndKeepPickupIndependent | Changing profile locality leaves the selected pickup unchanged. |
| AC-4 | T-3 | Listings/Edit, OfferEditor | ProduceRequiresValidQuantityAndDate | Four units, positive quantities, date boundaries and optional photos. |
| AC-5 | T-2, T-3, T-4 | OfferEditor, Listings/Photo | ContactTextInvalidPhotosAndMetadataAreExcluded, StagedPhotosRemainPrivateAndCannotBeReusedByAnotherMember | Reject contacts and unreadable photos, strip metadata and deny draft access. |
| AC-6 | T-2, T-3, T-4 | Listings/Edit | ReviewCannotTransferOrPublishDifferentContentAndRetryIsSafe | Changed content or owner requires a fresh review. Repeated publication creates one row. |
| AC-7 | T-2, T-3, T-4 | Listings/Edit | FailedNewPublicationLeavesNoPublicRecordAndCanRetry, FailedDirectEditKeepsInputAndExpiredOfferCannotBeRestored | Injected write failure preserves previous public state. Retry succeeds. |
| AC-8 | T-4, T-6 | Listings/Mine, Profile | ProfileShowsPausedUntilExpiryAndOnlyOwnerCanToggle | Pause omits a result and retains a labelled profile offer. Browser restores it. |
| AC-9 | T-3, T-4, T-6 | Discovery, Listings/Mine | IrishMidnightEndsBothAvailableAndPausedOffers | Irish midnight in June and December hides paused and active produce. |
| AC-10 | T-5 | Discover, Discovery | FilterBeforePagingAndKeepPickupIndependent | Combined title or description and kind filter. Changing origin reverses order. |
| AC-11 | T-5 | Listings/Details, _Offer | PublicResponsesExposeOnlyApprovedFieldsAndKeepSearchState | Raw Visitor responses exclude owner identity keys, trust details and home locality. |
| AC-12 | T-5 | Discover | QuietInvalidAndFailedSearchHaveDifferentOutcomes, PublicResponsesExposeOnlyApprovedFieldsAndKeepSearchState | Preserve filters on widening. No further widening at 100 km. |
| AC-13 | T-6 | Profile, _Offer | TemporarySearchDoesNotReplaceSavedLocationOrDismissal, ProfileShowsPausedUntilExpiryAndOnlyOwnerCanToggle | Browser shows same-area pickup separately from Member distance and checks Member-only links. |
| AC-14 | T-5, T-6 | Listings/Details, Listings/Photo | PhotosAndDetailsRecheckVisibilityOnEveryVisit, QuietInvalidAndFailedSearchHaveDifferentOutcomes | Recheck old links after expiry, distinguish quiet, invalid and retryable failure. |
| AC-15 | T-2, T-4 | Listings/Edit, Listings/Mine | ReviewCannotTransferOrPublishDifferentContentAndRetryIsSafe, ProfileShowsPausedUntilExpiryAndOnlyOwnerCanToggle | Foreign mutation refused and denial audited. Existing session tests cover revocation. |

## Task evidence

| Task | Outcome | Depends on | Commit | State |
|---|---|---|---|---|
| T-1 | Save a locality and remember dismissal | M1 profile and access | 40e238c | Merged and verified |
| T-2 | Publish an item after Visitor preview | T-1 | 40e238c | Merged and verified |
| T-3 | Publish produce and expire it on Irish dates | T-2 | 40e238c | Merged and verified |
| T-4 | Edit, pause and restore owned offers | T-3 | 40e238c | Merged and verified |
| T-5 | Find nearby listings as a Visitor or Member | T-4 | 40e238c | Merged and verified |
| T-6 | Show Member trust and profile offers | T-5 | 40e238c | Merged and verified |

## Verification limits

- Coverlet reports 564/670 lines and 321/555 branches across changed hand-written production files with reported sequence points, excluding generated migrations. Separate Playwright processes exercised editing and My listings views outside that instrumentation. Pagination, cleanup retry, some invalid submissions and failure paths remain partially covered. The ignored local report artifacts/m3-68745df/verified/coverage-summary.txt lists gaps by file and line.
- Reviewed the Visitor layout at 375 pixels and the Member comparison. Browser assertions cover keyboard search, overflow, prompt dismissal, staging, preview, publication, pause, restoration and direct quantity edits. Full accessibility audit and sustained-load testing remain outside this run.
- ProfileErasureCascadesToPublishedAndDraftPhotos proves SQL cleanup on profile deletion. Repeat against the complete M2 closure workflow when available. Trust changes, requests, reviews, loans and additional kinds retain their [deferred checks](../README.md#shared-checks).
- Rider did not associate these files with its current solution. CLI builds, Roslyn diagnostics, Node syntax checks, SQL tests and browser runs supplied verification. The clean CLI and browser results above establish completion of the agreed M3 scope.

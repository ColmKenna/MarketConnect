# US-0058 — Traceability

Generated 2026-12-15 18:23 Dublin · **In progress** · [Story](story.md) requirements_revision 1 · [Plan](implementation-plan.md) planned_against_revision 1

All six tasks are implemented and tested locally on `feature/us-0058-discover`. The story remains In progress under the merged-evidence rule. No merge or remote publication performed.

## Evidence scope

Implementation commit `40e238c46ddcbb87dedf300e50c8417ee4a5260f`. Tests ran against the working files before commit with separate pending planning edits. Local main remained at `d7415e14ef4f7f8832861893be909ad67dc355af`, cached origin/main at `c8daa8183ed8ab9ef3246e15cec2e2ba8f9cb6eb`. Remote freshness unknown. No clean default-branch verification.

| Command from repository root | Result |
|---|---|
| `dotnet build MarketConnect.slnx --no-restore -v:q` | Final build passed with zero warnings and errors. |
| `dotnet test MarketConnect.slnx --no-restore --collect:"XPlat Code Coverage" --results-directory artifacts/discover/coverage -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Include="[MarketConnect.App]*,[MarketConnect.Domain]*,[MarketConnect.Data]*"` | Admin 991/991 and App 46/46 passed before three more App cases. No skips. |
| `dotnet test MarketConnect.App.Tests/MarketConnect.App.Tests.csproj --no-restore --collect:"XPlat Code Coverage" --results-directory artifacts/discover/retry` | Latest App run 49 discovered and passed, zero failed or skipped. Supersedes 46. Fixed missing RouteData in the settings test fixture after a 48/49 run. |
| `npm --prefix MarketConnect.App.Tests run test:e2e` | Profile, Discovery and two-browser session freshness journeys passed with disposable SQL Server and Mailpit. |
| `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build` | No model drift. Migration exercised in disposable databases. |

## Criteria

Each row passed locally. Page names refer to MarketConnect.App/Pages, services to MarketConnect.App. See MarketConnect.App.Tests/DiscoveryTests.cs for unit and SQL-backed handler checks, DiscoveryPageTests.cs for the HTTP response test and discover.e2e.cjs for browser assertions. Names below supersede proposed test names in the plan.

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
| T-1 | Save a locality and remember dismissal | M1 profile and access | 40e238c | Passed locally, unmerged |
| T-2 | Publish an item after Visitor preview | T-1 | 40e238c | Passed locally, unmerged |
| T-3 | Publish produce and expire it on Irish dates | T-2 | 40e238c | Passed locally, unmerged |
| T-4 | Edit, pause and restore owned offers | T-3 | 40e238c | Passed locally, unmerged |
| T-5 | Find nearby listings as a Visitor or Member | T-4 | 40e238c | Passed locally, unmerged |
| T-6 | Show Member trust and profile offers | T-5 | 40e238c | Passed locally, unmerged |

## Verification limits

- Coverlet reports 564/670 lines and 321/555 branches across changed hand-written production files with reported sequence points, excluding generated migrations. Separate Playwright processes exercised editing and My listings views outside that instrumentation. Pagination, cleanup retry, some invalid submissions and failure paths remain partially covered. The ignored local report artifacts/discover/coverage-summary.txt lists gaps by file and line.
- Reviewed the Visitor layout at 375 pixels and the Member comparison. Browser assertions cover keyboard search, overflow, prompt dismissal, staging, preview, publication, pause, restoration and direct quantity edits. Full accessibility audit and sustained-load testing remain outside this run.
- ProfileErasureCascadesToPublishedAndDraftPhotos proves SQL cleanup on profile deletion. Repeat against the complete M2 closure workflow when available. Trust changes, requests, reviews, loans and additional kinds retain their [deferred checks](../README.md#shared-checks).
- Rider did not associate these files with its current solution. CLI builds, Roslyn diagnostics, Node syntax checks, SQL tests and browser runs supplied verification. Reverify after merge before marking Done.

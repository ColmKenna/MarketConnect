# US-0062 — Accept, negotiate or cancel an exchange — Implementation plan

**Story:** [US-0062](story.md) · [Traceability](traceability.md) · [Original M7 checklist](../07-agree.md)
**planned_against_revision:** 2
**Generated:** 2026-12-16 Dublin · **Status:** Planned
**Scan:** MarketConnect, local `main` at `86a7f8b` (M6 `US-0061` T-1 to T-6 and its evidence merged).
- Dirty paths: only `planning-docs/iterations/mvp/02-account*`, which this story doesn't watch.
- Reused map sections after pointer checks: `root`, `aspire`, `identity`, `tests`, `conventions`.
- Rescanned the requests area, moderation reporting, the suspension notifier and the account-deletion state, because M6 changed watched paths after the `60c05fe` supplement.
- Static inspection only. No build, test or database run.

## Overall model pairing

Source: Aspire Story Planner model matrix snapshot dated 2026-10-31, read 2026-12-16. Effort means Claude effort, Codex reasoning effort or Antigravity thinking level. Confirm availability in the harness before running. These are recommendations only and change no session configuration.

**Human Tight-Loop pairing and assertion review (T-1, T-5):**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6-astra` | `high` | `gpt-6-astra` | `high` |
| Antigravity | Gemini 4 Argon (High) | `high` | Gemini 4 Argon (High) | `high` |

**Agent-Assisted implementation and scenario design (T-2, T-3, T-4, T-6):**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Agent-Autonomous browser verification (T-7):** same as the Agent-Assisted table.

Launch examples: `claude --model claude-opus-5-5 --effort high`, `codex -m gpt-6.1-sol` with `model_reasoning_effort = "medium"`.

## Story and decisions

See [story.md](story.md) for personas, Gherkin criteria AC-1 to AC-13 and the Activity audience table. The decisions that shape implementation:

- **Exchange model:** `Exchange`, `TermsProposal` and `ExchangeMessage` in `MarketConnectDb`, all added by T-1's single migration.
  - Exchange states: Negotiating 0, Agreed 1, Abandoned 2, Cancelled 3, Closed 4. M8 adds handover states and must extend the "active" set.
  - A filtered unique index allows one active exchange per listing (`State IN (0, 1)`). A unique index on `RequestId` allows one exchange per request.
  - A filtered unique index allows one Pending proposal per exchange.
- **Hold:** a listing is held while an active exchange exists for it.
  - The hold isn't `Paused` and isn't part of `ListingVisibility.WhereCurrent`, so M6's request sweep leaves waiting requests open.
  - Search, the request form, the join prompt and `RequestWorkflow.SubmitAsync` treat a held listing as unavailable through one `ListingVisibility.WhereRequestable` rule.
  - The listing details page stays visible to everyone and shows "Held for an exchange", plus "Expected back by {date}" from the agreed return-by date when there is one (revision 2).
- **Acceptance:** `RequestWorkflow.AcceptAsync` moves the request to `Accepted` and inserts the exchange and both alerts in one transaction, under `UPDLOCK` on the request and listing.
- **Terms:**
  - Handover on: today to +90 days.
  - Return by: required for items, on or after handover.
  - Quantity: for produce with a quantity, greater than 0 and no more than the listed amount.
  - In return: optional, up to 200 characters.
  - One Pending proposal at a time. A newer proposal replaces it, the proposer can withdraw it, and only the counterparty can accept or decline.
  - Agreed terms change only when a change proposal is accepted.
- **Ending:**
  - *Abandon* while Negotiating, with an optional reason.
  - *Cancel* once Agreed, with a required reason (Plans changed, No longer available, Couldn't agree on arrangements, Other) and optional detail up to 300 characters, shown to the counterparty.
  - Both release the hold and make the exchange read-only.
  - `ExchangeRules.ReviewsPermitted(state)` is true only for the M8 Completed state.
- **Closure:** suspension of either party, or the listing being moderation-removed, soft-removed or suspension-hidden, closes active exchanges.
  - The admin host's notifier becomes a composite of the existing request notifier and a new exchange notifier.
  - A new `ExchangeClock` (or an extension of `RequestClock`) heals misses and handles listing removal.
- **Conversation reports:**
  - `/Report/conversation/{exchangeId}` is available to parties only.
  - `ModerationWorkflow.SubmitReportAsync` accepts `ReportSubjectKind.Conversation`, with the subject owner set to the counterparty.
  - The admin case page hides content until a claimed, uninvolved Moderator opens it. `ModerationAudit` records `ConversationOpened` and each `ConversationViewed`.
  - Warn and escalate work for conversation cases.
- **Deletion blockers:** `ExchangeWorkflow.ObligationsForMemberAsync(memberId)` lists active exchanges for M2's eligibility contract.
- **Other stories:** no requirement changes. Cross-story items (the M2 closure-pending interlock, former-member attribution) are recorded in Gaps.

## Journey flow

```mermaid
flowchart TD
    Req["Sharer opens an open request (T-1)"] --> Acc["Accept request, confirm step (T-1)"]
    Acc --> Held{"Listing already held by another exchange?"}
    Held -->|"Yes"| Blocked["Explain, offer decline, request unchanged (T-1)"]
    Held -->|"No"| Open["Exchange Negotiating, listing held, Seeker alerted (T-1)"]
    Open --> Conv["Exchange page: conversation and terms panel (T-2)"]
    Conv --> Propose["Either party proposes terms (T-2)"]
    Propose --> Respond{"Counterparty responds"}
    Respond -->|"Accept"| Agreed["Agreed terms recorded, visible to both (T-2)"]
    Respond -->|"Decline, withdraw or counter-proposal"| Conv
    Agreed --> Change["Either party proposes a change (T-2)"]
    Change --> ChangeResp{"Other party responds"}
    ChangeResp -->|"Accept"| Agreed
    ChangeResp -->|"Decline or withdraw"| Stands["Original agreed terms stand (T-2)"]
    Stands --> Agreed
    Conv -->|"Abandon"| Abandoned["Abandoned, alert, listing released, no reviews (T-3)"]
    Agreed -->|"Cancel with reason"| Cancelled["Cancelled, alert with reason, listing released, no reviews (T-3)"]
    Agreed --> M8["Handover arrives in M8"]
    Conv -->|"Report conversation"| Report["Moderation case, conversation subject (T-5)"]
    Report --> ModOpen["Moderator opens conversation, access audited (T-5)"]
    Open -->|"Party suspended or listing removed"| Closed["Closed as no longer active, neutral alert (T-4)"]
    Open -.->|"Deletion eligibility check"| Blockers["Listed as an obligation for M2 (T-6)"]
```

## Interaction sequence

```mermaid
sequenceDiagram
    participant Sh as Sharer browser
    participant Sk as Seeker browser
    participant App as MarketConnect.App pages
    participant Req as RequestWorkflow (observed)
    participant Ex as ExchangeWorkflow (proposed)
    participant Db as MarketConnectDb
    participant Clock as ExchangeClock (proposed)
    participant Sus as SuspensionAdministration (observed)
    participant Adm as Moderation Case page (observed)
    participant Mod as Moderator browser
    Sh->>App: POST Requests/Details accept with request version
    App->>Req: AcceptAsync
    Req->>Db: UPDLOCK request and listing, check open, Sharer, version, listing current, not held
    alt Expired, closed, changed or held
        Req-->>App: RequestActionOutcome
        App-->>Sh: Message, request unchanged
    else Accepted
        Req->>Db: Request Accepted, insert Exchange, two ActivityEntry rows, commit
        App-->>Sh: Redirect to /Exchanges/{id}
    end
    Sk->>App: GET /Exchanges/{id}
    App->>Ex: LoadForPartyAsync, otherwise 404
    Sk->>App: POST message or proposal
    App->>Ex: SendMessageAsync or ProposeAsync
    Ex->>Db: Lock exchange, check active and party, insert, replace pending, alert
    Sh->>App: POST accept proposal with proposal id and exchange version
    App->>Ex: RespondAsync
    Ex->>Db: Pending and counterparty - set agreed terms, Agreed, alert proposer
    opt End
        Sk->>App: POST abandon or cancel with reason
        App->>Ex: EndAsync
        Ex->>Db: Abandoned or Cancelled, hold released by state, alert counterparty
    end
    Sus->>Ex: Composite notifier after a suspension commits
    Ex->>Db: Close the member's active exchanges, neutral alerts
    loop Every minute
        Clock->>Ex: SweepAsync
        Ex->>Db: Close exchanges for suspended parties or removed listings, each once
    end
    Mod->>Adm: POST OpenConversation with claim token
    Adm->>Db: Check claim and involvement, write ModerationAudit ConversationOpened
    Adm-->>Mod: Messages and terms history, ConversationViewed audited per GET
```

## Solution context

Observed at local `main` `86a7f8b`. Proposed additions don't exist yet and follow M5 and M6 conventions.

| Project / path | Status | Evidence / proposed role |
|---|---|---|
| `MarketConnect.Domain/ListingRequest.cs` | Observed | `RequestState.Accepted = 4` is reserved. `RequestRules` is the constants precedent |
| `MarketConnect.Domain/Exchange.cs` | Proposed new | `Exchange`, `ExchangeState`, `ExchangeEndReason`, `ExchangeCloseCause`, `TermsProposal`, `ProposalState`, `ExchangeMessage`, `ExchangeRules` (limits, `ReviewsPermitted`) |
| `MarketConnect.Domain/Verification.cs` | Observed | `ActivityTarget` values 0–7. Add `Exchange = 8` |
| `MarketConnect.Domain/Moderation.cs` | Observed | `ReportSubjectKind.Conversation = 2` already exists. `ModerationAudit` has `Action`, `CaseId`, `TargetProfileId` and `Detail`, with no retention field |
| `MarketConnect.Data/MarketConnectDbContext.cs` | Observed | Add three DbSets, the indexes described above, a `Version` concurrency token on `Exchange`, and `NoAction` FKs to `Profiles`, `Listings` and `ListingRequests` |
| `MarketConnect.Data/Migrations/` | Observed | Latest is `20261216155153_ListingRequests`. T-1 adds one migration, proposed name `Exchanges` |
| `MarketConnect.Data/RequestWorkflow.cs` | Observed | `Atomic`, `LockRequestAsync`, `Resolved`, `DeclineAsync` precedent. Add `AcceptAsync` and the `Held` outcome. `SubmitAsync` refuses held listings as `Unavailable` |
| `MarketConnect.Data/ExchangeWorkflow.cs` | Proposed new | Party load and list, messages, proposals, responses, end, close, sweep. Partial files following `ModerationWorkflow.Suspensions.cs`: `ExchangeWorkflow.Obligations.cs` (T-6) |
| `MarketConnect.Data/ListingVisibility.cs` | Observed | `WhereCurrent(today)` stays unchanged. Add a separate held-listing filter, proposed `WhereUnheld(db)` |
| `MarketConnect.App/Discovery.cs` | Observed | `Current` and searches use `!x.Paused` (lines 56, 62). Add the unheld filter to public search and details, not to the owner's `Mine` list |
| `MarketConnect.Data/RequestSuspensionNotifier.cs`, `MarketConnect.Admin/Program.cs:36` | Observed | One `ICounterpartySuspensionNotifier` registration today. T-4 adds `ExchangeSuspensionNotifier` and a composite |
| `MarketConnect.App/RequestClock.cs`, `MarketConnect.App/Program.cs:14` | Observed | One-minute hosted clock. T-4 adds the exchange sweep, either as a second clock or a second call in the same tick |
| `MarketConnect.App/Pages/Requests/Details.cshtml(.cs)` | Observed | Decline confirm-by-link pattern (`confirmDecline`). Add Accept with the same pattern, the "On hold" note and the exchange link |
| `MarketConnect.App/Pages/Exchanges/Index.cshtml(.cs)`, `Details.cshtml(.cs)` | Proposed new | Exchange list and the exchange page (header, terms panel, conversation, end control, report link) |
| `MarketConnect.App/Pages/ActivityDetail.cshtml.cs`, `Pages/_Layout.cshtml:46` | Observed | `case ActivityTarget.Request` routing and the "Requests" nav link. Add `Exchange` |
| `MarketConnect.App/Pages/Listings/Mine.cshtml(.cs)` | Observed | Add a "Held for an exchange" status |
| `MarketConnect.App/Pages/Report.cshtml.cs` | Observed | `TryParseKind` handles `listing` and `profile` only. `LoadSubjectAsync` branches by kind. Add `conversation` for parties |
| `MarketConnect.Data/ModerationWorkflow.cs` | Observed | `SubmitReportAsync` (line 128) rejects kinds other than Listing and Profile. `Audit()` (line 39), `IsInvolved`, `GetCaseDetailAsync` (line 321) with the claim token. `LockEscalationAsync` in `ModerationWorkflow.Suspensions.cs` requires `SubjectKind.Profile` |
| `MarketConnect.Admin/Pages/Moderation/Case.cshtml(.cs)` | Observed | Claim, pulse, release and outcome handlers. Add `OnPostOpenConversationAsync` and the gated conversation section |
| `MarketConnect.App.Tests` | Observed | `ProfileDatabase` SQL fixture (`RequestTests.cs:9`), `FakeTimeProvider`, `RequestSiteCollection` shared host for page tests, storage-failure precedent in `RequestPageTests`, `ModerationTests.cs`, `SuspensionTests.cs`, Playwright via `run-profile.cjs` |
| `MarketConnect.Admin.Tests` | Observed | `Moderation/ModeratorAdministrationTests.cs`, `AdminAuthorizationIntegrationTests`, `SuspensionNotifierRegistrationTests` |

Conventions: xUnit `[Trait("Story", "US-0062")]` and method-level `[Trait("AC", "AC-n")]`. Commit subjects follow `feat(US-0062): T-n <summary>`. The user's global instructions forbid attribution trailers.

## Test plan

Domain failures are results, not exceptions. Access is tested through the real Razor Pages pipeline. Time rules use `FakeTimeProvider`. Every SQL test uses the real SQL Server fixture.

| Row | ACs | Class | Test (name) | Type | Project | Why this level | Task |
|---|---|---|---|---|---|---|---|
| M7-1 | AC-1, AC-10, AC-11 | Success + domain | `ExchangeTests.AcceptOpensNegotiatingExchangeHoldsListingAndAlertsSeeker`, `AcceptRefusesResolvedRequests` (theory: expired, declined, closed, accepted), `AcceptRefusedWhenListingOrPartyGone`, `AcceptAllowedOnPausedListing`, `AcceptRefusedWhileListingHeld`, `ConcurrentAcceptancesOpenOneExchange`, `OnlySharerCanAccept`, `HeldListingExcludedFromDiscoveryAndNewRequests`, `HeldListingKeepsOtherRequestsOpenThroughSweep` | Integration (SQL) | `MarketConnect.App.Tests` | The filtered unique index, locking and the M6 sweep interaction need the real provider | T-1 |
| M7-2 | AC-1, AC-2, AC-10, AC-11 | Success + access | `ExchangePageTests.SharerAcceptsThroughConfirmStepAndLandsOnExchange`, `NonPartyGets404ForExchange`, `AcceptAlertOpensExchange`, `ExchangesIndexListsActiveFirst`, `MineShowsHeldStatus`, `WaitingSeekerSeesOnHoldNote`, `HeldListingDetailsShowNoticeWithoutRequestAction` (theory: Visitor, party, other Member), `HeldItemDetailsShowAgreedReturnDate`, `PausedListingDetailsStayUnavailable`, `SharerSeesHeldMessageInsteadOfAccept`, `PartyNameFallsBackToFormerMember` | Integration (HTTP) | `MarketConnect.App.Tests` | Authorization lives in folder conventions and page wiring | T-1 |
| M7-3 | AC-13 | Exceptional | `ExchangePageTests.AcceptShowsRetryWhenStorageFails` | Integration (HTTP, broken connection) | `MarketConnect.App.Tests` | Fault at the database boundary, `RequestPageTests` precedent | T-1 |
| M7-4 | AC-2, AC-3, AC-4, AC-11 | Success + domain | `ExchangeTermsTests.MessageStoredAndCounterpartyAlertedOncePerExchange`, `ProposalValidation` (theory: item without Return by, Return by before handover, handover past +90 days, produce quantity 0 or above listed, In return over 200), `CounterProposalReplacesPending`, `AcceptingProposalRecordsAgreedTerms`, `ChangeToAgreedTermsPendingUntilAccepted`, `DeclinedOrWithdrawnChangeLeavesAgreedTerms`, `ReplacedProposalCannotBeAccepted`, `ProposerCannotRespondToOwnProposal`, `ConcurrentAcceptAndCounterResolveToOne` | Integration (SQL) | `MarketConnect.App.Tests` | Proposal state, the one-pending index and the version token | T-2 |
| M7-5 | AC-2, AC-3, AC-4 | Success | `ExchangePageTests.ConversationRendersOrderedWithAuthorAndTime`, `ProposalFormPrefilledFromRequest`, `TermsPanelShowsAgreedTermsAndProposedChangeInText`, `ContactDetailsAllowedInMessages`, `OnlyCounterpartySeesAcceptAndDecline` | Integration (HTTP, AngleSharp) | `MarketConnect.App.Tests` | Rendered states and per-party actions | T-2 |
| M7-6 | AC-13 | Exceptional | `ExchangePageTests.MessageAndProposalShowRetryAndKeepInputWhenStorageFails` | Integration (HTTP) | `MarketConnect.App.Tests` | Fault at the database boundary | T-2 |
| M7-7 | AC-5, AC-6, AC-7, AC-10, AC-11 | Success + domain | `ExchangeEndTests.AbandonWhileNegotiatingReleasesHoldAndAlerts`, `CancelRequiresReasonOnceAgreed`, `CancelReleasesHoldAndAlertsWithReason`, `AbandonOnlyBeforeAgreementCancelOnlyAfter`, `EndedExchangeRefusesActions`, `ReleasedListingAllowsAcceptingAnotherRequest`, `PausedListingStaysPausedAfterRelease` | Integration (SQL) | `MarketConnect.App.Tests` | State transitions with the hold release | T-3 |
| M7-8 | AC-7 | Domain | `ExchangeRulesTests.ReviewsPermittedOnlyWhenCompleted` (theory over every `ExchangeState`) | Unit | `MarketConnect.App.Tests` | Pure rule. Rechecked in M8 | T-3 |
| M7-9 | AC-5, AC-6, AC-7, AC-13 | Success + exceptional | `ExchangePageTests.EndControlUsesConfirmStepAndLabelsByState`, `EndedExchangeIsReadOnlyWithoutReviewOption`, `CancelShowsRetryAndKeepsReasonWhenStorageFails` | Integration (HTTP) | `MarketConnect.App.Tests` | Rendered states and the fault boundary | T-3 |
| M7-10 | AC-12, AC-13 | Domain + exceptional | `ExchangeClockTests.SuspensionClosesActiveExchangesInBothRoles`, `ListingRemovalClosesExchange` (theory: moderation-removed, soft-removed, suspension-hidden), `SpoilByDoesNotCloseAgreedExchange`, `NotifierAndSweepCloseOnce`, `ClosureAlertsAreNeutral`, `SweepFailureIsLoggedAndSendsNoDuplicates` | Integration (SQL, `FakeTimeProvider`) | `MarketConnect.App.Tests` | Cross-host closure and idempotency | T-4 |
| M7-11 | AC-12 | Wiring | `SuspensionNotifierRegistrationTests.AdminResolvesCompositeThatClosesRequestsAndExchanges` (update existing) | Integration (host) | `MarketConnect.Admin.Tests` | DI wiring on the staff host | T-4 |
| M7-12 | AC-9 | Success + access | `ConversationReportTests.OnlyPartiesCanReportConversation`, `ReportsGroupByExchangeWithCounterpartyAsSubject`, `ContentHiddenUntilOpened`, `OpeningRequiresCurrentClaimAndUninvolvedModerator`, `OpenAndEachViewWriteAudit`, `ConversationCaseSupportsDismissWarnAndEscalate` | Integration (SQL) | `MarketConnect.App.Tests` (next to `ModerationTests`) | Access to private content and audit rows need real transactions | T-5 |
| M7-13 | AC-9 | Access | `ConversationCasePageTests.CaseShowsReportWithoutContentBeforeOpening`, `OpenRevealsMessagesAndTerms`, `NonModeratorForbidden`; App `ExchangePageTests.ReportLinkOnlyForParties`, `ReportPageAcceptsConversationKindForParties` | Integration (HTTP, AngleSharp) | `MarketConnect.Admin.Tests` (proposed `Moderation/ConversationCasePageTests.cs`), `MarketConnect.App.Tests` | Staff page wiring and member report page | T-5 |
| M7-14 | AC-8 | Domain | `ExchangeObligationTests.ActiveExchangesAreBlockersForBothParties`, `EndedExchangesAndOpenRequestsAreNotBlockers`, `BlockerCarriesTitleCounterpartyAndLink` | Integration (SQL) | `MarketConnect.App.Tests` | Eligibility input must match real state | T-6 |
| M7-15 | AC-1–AC-7, AC-9, AC-10, AC-12 | Journey | `agree.e2e.cjs` demos 1 and 2 | E2E (Playwright) | `MarketConnect.App.Tests` | Two-person cross-page journey and staff host | T-7 |

Reused regression evidence: `RequestTests`, `RequestPageTests`, `RequestClockTests`, `RequestChangeTests`, `DiscoveryTests`, `DiscoveryPageTests`, `ActivityNavigationTests`, `ModerationTests`, `SuspensionTests`, `AdminAuthorizationIntegrationTests`, `request.e2e.cjs`, `moderate.e2e.cjs`.

**Manual checks:**
- AC-8 end to end (deletion refused with the listed blocker) waits for M2 T-5. Record the result in traceability when that ships.
- Keyboard and screen-reader pass on the exchange page: the conversation list, the terms panel with a proposed change, the end control, and the Moderator's open-conversation step.

---

## Tasks and order

**Lanes:**
- **Lane A:** T-1, then T-2, then T-3, then T-4. They share `ExchangeWorkflow.cs`, `Exchanges/Details` and the clock, so they run in sequence.
- **Lane B:** T-5 after T-2, alongside T-3 and T-4. It works in `Report.cshtml.cs`, `ModerationWorkflow` and the admin case page. Its only lane A surface is the "Report this conversation" link on `Exchanges/Details.cshtml`. Add that link after T-3 merges, or rebase onto it.
- **Lane C:** T-6 after T-3. It adds `ExchangeWorkflow.Obligations.cs` as a separate partial file, so it doesn't contend with T-4.
- T-7 runs last.
- Only T-1 adds a migration.

---

### T-1 — Accept a request and open a held exchange

**Covers:** AC-1, AC-2 (party-only read view), AC-10, AC-11 (acceptance and party access), AC-13 (accept). Prerequisite schema for T-2 to T-6.
**Touches:**
- Proposed: `MarketConnect.Domain/Exchange.cs`, the `Exchanges` migration, `MarketConnect.Data/ExchangeWorkflow.cs` (load, list), `MarketConnect.App/Pages/Exchanges/Index.cshtml(.cs)`, `Pages/Exchanges/Details.cshtml(.cs)` (header and read-only view), a party-name helper (proposed `MarketConnect.App/ExchangeDisplay.cs`, following `RequestDisplay.cs`), `MarketConnect.App.Tests/ExchangeTests.cs`, `ExchangePageTests.cs`.
- Observed: `MarketConnect.Domain/Verification.cs`, `MarketConnect.Data/MarketConnectDbContext.cs`, `MarketConnect.Data/RequestWorkflow.cs`, `MarketConnect.Data/ListingVisibility.cs`, `MarketConnect.App/Discovery.cs`, `MarketConnect.App/Program.cs`, `Pages/Requests/Details.cshtml(.cs)`, `Pages/Listings/Details.cshtml.cs`, `Pages/Listings/Mine.cshtml(.cs)`, `Pages/ActivityDetail.cshtml.cs`, `Pages/_Layout.cshtml`.

**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** L / High
**Rationale:** Security sensitivity is High. The task introduces a new ownership predicate (who may see and act on an exchange), the one-active-exchange rule under concurrency, and a hold that changes what discovery and request submission show. `RequestWorkflow` is a direct precedent, so confidence is High.
**Tests:** M7-1, M7-2, M7-3, plus regression `RequestTests`, `RequestPageTests`, `RequestClockTests`, `DiscoveryTests`, `DiscoveryPageTests`, `ActivityNavigationTests`
**Depends on:** M6 merged (`86a7f8b`)
**Design constraints:**
- Schema: create all three tables now so later tasks need no migration.
  - `Exchange` holds `Id`, `RequestId` (unique), `ListingId`, `SeekerId`, `SharerId`, `State`, `OpenedAt`, `AgreedProposalId?`, `AgreedAt?`, `EndedAt?`, `EndedById?`, `EndReason?`, `EndDetail` (≤300), `CloseCause?`, and `Version` (concurrency).
  - `TermsProposal` holds `Id`, `ExchangeId`, `ProposedById`, `HandoverOn`, `ReturnBy?`, `Quantity?`, `InReturn` (≤200), `IsChange`, `State` (Pending, Accepted, Declined, Withdrawn, Replaced), `CreatedAt`, and `RespondedAt?`.
  - `ExchangeMessage` holds `Id`, `ExchangeId`, `AuthorId`, `Body` (≤2000), and `SentAt`.
  - Indexes: filtered unique `(ListingId) WHERE State IN (0,1)`, filtered unique `(ExchangeId) WHERE State = 0` on proposals, plus `(SeekerId, State)`, `(SharerId, State)` and `(ExchangeId, SentAt)`.
- `AcceptAsync(sharerId, requestId, version)`:
  - Lock the request, check that the caller is the Sharer, run `Resolved` and check the version.
  - Lock the listing, require `WhereCurrent`. A paused listing may be accepted.
  - Require no active exchange on the listing.
  - Set `State = Accepted` and `ResolvedAt`, and insert the exchange as Negotiating.
  - Add an unseen Seeker alert `{Sharer} accepted your request for “{title}”` and a seen Sharer receipt `You accepted {Seeker}'s request for “{title}”`, both with Target `Exchange`.
  - A unique-index violation returns the new `Held` outcome.
- Hold:
  - Search, the request form and the join prompt exclude listings with an active exchange (`WhereRequestable`).
  - Listing details show a held listing to everyone with the held notice in place of the Request action. `ExchangeWorkflow.HoldAsync` supplies the agreed return-by date. Paused listings still show "no longer available".
  - Accepting a request on a paused listing is allowed.
  - `SubmitAsync` returns `Unavailable` for a held listing.
  - `Mine` shows "Held for an exchange".
  - The M6 sweep's `WhereCurrent` stays unchanged.
- Request page:
  - The Sharer sees "Accept request" using the decline confirm pattern, with copy that says the listing is held and other requests stay open. When the listing is held by another exchange, the Sharer sees "Ladder is held for another exchange" and no Accept action.
  - Waiting Seekers see the on-hold note.
  - Accepted requests link to the exchange.
- `/Exchanges/{id}`: parties only, everyone else gets 404. `/Exchanges` lists active exchanges first, then ended ones by most recent, capped like `RequestWorkflow.ListLimit`.
- Party names render through one helper that returns "Former member" when the profile is missing.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6-astra` | `high` | `gpt-6-astra` | `high` |
| Antigravity | Gemini 4 Argon (High) | `high` | Gemini 4 Argon (High) | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** The party predicate, the one-active-exchange rule under concurrency, and the hold's effect on discovery and M6's sweep are access and correctness boundaries that T-2 to T-6 inherit.
- **Verifiable increments:**
  1. **Schema:** add the domain types, `ActivityTarget.Exchange`, the DbContext mapping and the migration. Verify with `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build` and the existing migration upgrade test in `ModerationTests`.
  2. **Workflow:** add `AcceptAsync`, the held-listing filter, `ExchangeWorkflow.LoadForPartyAsync` and `ListForMemberAsync`. **Scenario Review:** agree the M7-1 scenarios, especially `HeldListingKeepsOtherRequestsOpenThroughSweep`, before writing them. Then write them.
  3. **Pages:** add Accept on `Requests/Details`, the on-hold and held-by-another states, the `Exchanges` index and read-only detail, Activity routing, the nav link and the `Mine` status. Write M7-2 and M7-3, catching storage failures as `RequestPageTests` does.
- **Delegable sliver (Exchanges index markup):** once the M7-2 access tests pass, delegate `Exchanges/Index.cshtml` markup. Scope: markup only, with no change to page-model authorization. Verify with `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"`.

  | Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
  |---|---|---|---|---|
  | Claude Code | `claude-sonnet-5-5` | `low` | `claude-sonnet-5-5` | `low` |
  | Codex CLI | `gpt-6-luna` | `high` | `gpt-6-luna` | `high` |
  | Antigravity | Gemini 3.8 Flash (Low) | `low` | Gemini 3.8 Flash (Low) | `low` |

- **Verification:** `dotnet build MarketConnect.slnx`, the pending-model-changes check above, `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"`, then the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`.
- **Stop conditions:** Stop if the baseline request or discovery tests fail, if the multi-state filtered index can't be expressed for SQL Server, or if excluding held listings from discovery changes the owner's own listing views.
- **Provisional commit:** `feat(US-0062): T-1 accept requests and open held exchanges`

---

### T-2 — Converse and agree terms

**Covers:** AC-2 (messages and proposals), AC-3, AC-4, AC-11 (stale and own proposals), AC-13 (message and proposal actions)
**Touches:** `MarketConnect.Data/ExchangeWorkflow.cs`, `MarketConnect.App/Pages/Exchanges/Details.cshtml(.cs)`, `MarketConnect.App/ExchangeDisplay.cs`, proposed `MarketConnect.App.Tests/ExchangeTermsTests.cs`, `ExchangePageTests.cs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Scenario Review**
**Complexity / confidence:** L / High
**Rationale:** The task reuses T-1's party predicate without changing it, so security is Medium. The proposal state machine (replace, withdraw, respond, change after agreement, races) makes the oracle Medium. The rules themselves are settled in the story.
**Tests:** M7-4, M7-5, M7-6, plus regression M7-1 and M7-2
**Depends on:** T-1
**Design constraints:**
- `SendMessageAsync(memberId, exchangeId, body)`: 1–2,000 characters, trimmed, active exchanges only, contact details allowed.
- Message alert: one unseen `New messages from {name}` alert per recipient per exchange. If an unseen one exists for that exchange and recipient, replace it with a new one, so it moves to the top of Activity, which is ordered by id (Scenario Review).
- `ProposeAsync(memberId, exchangeId, terms, exchangeVersion)`:
  - Validates the terms rules.
  - Any Pending proposal becomes Replaced.
  - `IsChange` is true when the exchange is Agreed.
  - Alerts the counterparty with `{name} proposed terms for “{title}”` or `{name} proposed a change to the terms for “{title}”`.
- `RespondAsync(memberId, proposalId, accept, exchangeVersion)`:
  - Counterparty only, and the proposal must still be Pending, otherwise "This proposal was replaced. Check the latest terms."
  - Accept sets `AgreedProposalId` and `AgreedAt`, and `State = Agreed` on the first agreement. It alerts the proposer with `{name} agreed the terms for “{title}”`.
  - Decline alerts the proposer with `{name} declined your proposed terms for “{title}”`.
- `WithdrawAsync(memberId, proposalId)`: proposer only, no alert.
- Every action runs in `Atomic` with `UPDLOCK` on the exchange. Proposals, responses and withdrawals bump the exchange `Version`. Messages don't check or bump it, so chatting never makes an open proposal form stale (Scenario Review).
- Page layout:
  - Header (listing, counterparty, state), then the terms panel ("Agreed terms" and any "Proposed change" with text diffs such as "Return by: 21 Dec → 23 Dec", or "No terms agreed yet"), then the conversation as an ordered list, then the message form.
  - The proposal form is pre-filled from the request on first use and from the agreed terms for a change.
  - Proposal events render as system lines in the conversation.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0062`, task `T-2`, projects `MarketConnect.Data` and `MarketConnect.App`. On the exchange page, both parties exchange messages and structured term proposals, agree terms, and propose changes that only take effect when the other party accepts. Models: as in the table above.
- **Acceptance criteria:** read AC-2, AC-3, AC-4, AC-11 and AC-13 in `planning-docs/iterations/mvp/07-agree/story.md`. In short:
  - Either party messages and proposes. The counterparty gets one unseen message alert per exchange.
  - Accepting a proposal records agreed terms that both see.
  - A change to agreed terms is shown as pending, and the agreed terms stand until the other party accepts it.
  - Replaced, withdrawn or own proposals can't be accepted.
  - Storage failure shows a retry with input kept and stores nothing.
- **Experience intent:** The page's primary job is to make "what we've agreed" unmistakable. Agreed terms come first and are labelled in text, a proposed change sits beside them with the differences spelled out, and the conversation follows. Proposal accept and decline are buttons visible only to the counterparty.
- **Read first:** `MarketConnect.Data/RequestWorkflow.cs` (`Atomic`, `LockRequestAsync`, `Validate`), `MarketConnect.Data/ExchangeWorkflow.cs` and `MarketConnect.Domain/Exchange.cs` from T-1, `MarketConnect.App/Pages/Requests/Details.cshtml(.cs)` (forms, version hidden field, failure state), `MarketConnect.App/RequestDisplay.cs` (date formatting), `MarketConnect.App.Tests/RequestTests.cs`, `RequestPageTests.cs`.
- **Scope:** Permitted: the files in Touches. Exclude abandon and cancel (T-3), closure (T-4), reports (T-5), migrations and `Program.cs` authorization. If a schema change seems necessary, stop.
- **Steps and tests:**
  1. Baseline the M7-1 and M7-2 tests.
  2. **Scenario Review:** present M7-4 scenarios with concrete dates (handover 20 Dec, return 21 Dec, change to 23 Dec) and the race case. Wait for approval.
  3. Implement the workflow methods, then the page.
  4. Write M7-4 to M7-6 with `[Trait("Story","US-0062")]` and AC traits.
- **Review point:** after the workflow and M7-4 pass, present the rendered terms panel for "agreed, no change", "agreed with proposed change" and "negotiating, pending proposal" as HTML from M7-5 or screenshots, plus the proposal result matrix. The human confirms the wording and the replace and withdraw behaviour.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"` and the full `MarketConnect.App.Tests`.
- **Stop conditions:** Stop if agreeing terms seems to need the listing state changed, or if the message alert can't be de-duplicated without a schema change.
- **Completion:** Report the changed files and test results. Commit as `feat(US-0062): T-2 add exchange conversation and term agreement` only when the user asks.

---

### T-3 — Abandon or cancel an exchange

**Covers:** AC-5, AC-6, AC-7, AC-10 (release lets the Sharer accept another request), AC-11 (ended exchanges refuse actions), AC-13 (end)
**Touches:** `MarketConnect.Data/ExchangeWorkflow.cs`, `MarketConnect.Domain/Exchange.cs` (`ExchangeRules.ReviewsPermitted`), `MarketConnect.App/Pages/Exchanges/Details.cshtml(.cs)`, proposed `MarketConnect.App.Tests/ExchangeEndTests.cs`, `ExchangeRulesTests.cs`, `ExchangePageTests.cs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Delegated**
**Complexity / confidence:** M / High
**Rationale:** Security is Medium because the task reuses the party predicate. Release changes what discovery shows (blast radius Medium). The reasons, states and copy are settled by AC-5 to AC-7.
**Tests:** M7-7, M7-8, M7-9, plus regression M7-1 to M7-6
**Depends on:** T-2
**Design constraints:**
- `EndAsync(memberId, exchangeId, reason?, detail?, exchangeVersion)`, either party:
  - Negotiating becomes Abandoned. The reason is optional.
  - Agreed becomes Cancelled. A reason is required: Plans changed, No longer available, Couldn't agree on arrangements, or Other. Detail is optional, up to 300 characters.
  - Sets `EndedAt` and `EndedById`. Any Pending proposal becomes Withdrawn.
  - The hold is released by state alone. `Paused` is untouched.
- Alerts to the counterparty:
  - `{name} ended the negotiation for “{title}”`
  - `{name} cancelled the exchange for “{title}”: {reason}`
- Ended exchanges are read-only. Messages, proposals and responses return "This exchange has ended".
- `ExchangeRules.ReviewsPermitted(ExchangeState)` returns false for every M7 state. M8 adds Completed.
- No review link or form is rendered.
- The end control follows the `confirmDecline` pattern on `Requests/Details`:
  - It's labelled "Abandon negotiation" or "Cancel exchange" according to state.
  - The confirm section explains that the listing is released and the other party is told.
  - The reason is a radio group, and the detail is a textarea.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6-luna` | `high` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0062`, task `T-3`. Either party can end an exchange before handover: abandon while negotiating, or cancel with a reason once agreed. The counterparty is alerted, the listing is released, and no review is possible. Models: as in the table above.
- **Acceptance criteria:** AC-5, AC-6, AC-7, AC-10 (release), AC-11 (ended) and AC-13 in `planning-docs/iterations/mvp/07-agree/story.md`. In short:
  - Abandon closes a negotiation, alerts and releases.
  - Cancel needs a reason, alerts with it and releases. The listing reappears unless paused.
  - No review is offered or permitted on any non-Completed exchange.
  - After release, the Sharer can accept another request.
  - Ended exchanges refuse actions.
  - Storage failure shows a retry with the reason kept.
- **Experience intent:** Ending is deliberate but not hidden. There is one control whose label matches the state, a confirm step saying what happens next, and a reason the other party will read.
- **Read first:** `MarketConnect.App/Pages/Requests/Details.cshtml(.cs)` (`ConfirmDecline` pattern), `MarketConnect.Data/ExchangeWorkflow.cs`, `MarketConnect.Domain/Exchange.cs`, `MarketConnect.App.Tests/ExchangeTests.cs`, `ExchangePageTests.cs`.
- **Scope:** Permitted: the files in Touches. Exclude closure by suspension or removal (T-4), reports (T-5), obligations (T-6) and migrations. Don't change `Paused` or `ListingVisibility.WhereCurrent`.
- **Steps and tests:**
  1. Baseline the T-1 and T-2 tests.
  2. Implement `EndAsync` and `ReviewsPermitted`, then the end control and the read-only rendering.
  3. Write M7-7 to M7-9 with Story and AC traits.
- **Review point:** present the abandon and cancel confirm sections, the ended-exchange view and the alert texts (screenshots or HTML). The human confirms the copy and that the reason is shown to the counterparty.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"` and the full `MarketConnect.App.Tests`.
- **Stop conditions:** Stop if releasing the hold seems to need a listing field change, or if cancellation seems to need a rule about handover (that is M8).
- **Completion:** Report the changed files and test results. Commit as `feat(US-0062): T-3 abandon or cancel exchanges` only when the user asks.

---

### T-4 — Close exchanges on suspension or listing removal

**Covers:** AC-12, AC-13 (clock)
**Touches:**
- `MarketConnect.Data/ExchangeWorkflow.cs` (`SweepAsync`, `CloseForMemberAsync`).
- Proposed `MarketConnect.Data/ExchangeSuspensionNotifier.cs` and `CompositeSuspensionNotifier.cs`.
- `MarketConnect.Admin/Program.cs` (registration).
- `MarketConnect.App/RequestClock.cs` or proposed `MarketConnect.App/ExchangeClock.cs`, and `MarketConnect.App/Program.cs`.
- Proposed `MarketConnect.App.Tests/ExchangeClockTests.cs`.
- `MarketConnect.Admin.Tests` `SuspensionNotifierRegistrationTests`.

**Ownership:** Implementation **Agent-Assisted**; Tests **Delegated**
**Complexity / confidence:** M / High
**Rationale:** M6's `RequestSuspensionNotifier`, `CloseForMemberAsync` and `SweepAsync` are exact precedents. The staff host DI change gives a Medium blast radius. AC-12 settles the oracle.
**Tests:** M7-10, M7-11, plus regression `RequestClockTests`, `SuspensionTests`, `SuspensionNotifierRegistrationTests`
**Depends on:** T-3
**Design constraints:**
- Closure applies when a party is suspended, or the listing has `ModerationStatus != None` or `SuspensionHidden`.
- Spoil-by expiry and `Paused` don't close an exchange.
- Closing sets `State = Closed`, `CloseCause`, `EndedAt`, withdraws any Pending proposal, and bumps `Version`.
- Alerts go only to unsuspended parties, as `Your exchange for “{title}” is no longer active`. On listing removal, both parties get the alert.
- The composite notifier calls the request notifier and then the exchange notifier, logging each failure separately.
- The sweep runs each minute in its own `Atomic` per exchange under `UPDLOCK`, and is idempotent with the notifier.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6-luna` | `high` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0062`, task `T-4`. Active exchanges close as "no longer active" when either party is suspended or the listing is removed or hidden. The remaining party is alerted neutrally, and closure happens once whether the notifier or the clock gets there first. Models: as in the table above.
- **Acceptance criteria:** AC-12 and AC-13 (clock line) in `planning-docs/iterations/mvp/07-agree/story.md`.
- **Experience intent:** The remaining party learns the arrangement is off without learning why. The exchange page shows "No longer active" and is read-only.
- **Read first:**
  - `MarketConnect.Data/RequestWorkflow.cs` (`SweepAsync`, `CloseForMemberAsync`, `TryCloseAsync`) and `MarketConnect.Data/RequestSuspensionNotifier.cs`.
  - `MarketConnect.Data/ModerationWorkflow.Suspensions.cs` (`ICounterpartySuspensionNotifier`) and `MarketConnect.Admin/Program.cs:36`.
  - `MarketConnect.App/RequestClock.cs`.
  - `MarketConnect.App.Tests/RequestClockTests.cs` and `MarketConnect.Admin.Tests` `SuspensionNotifierRegistrationTests`.
- **Scope:** Permitted: the files in Touches. Exclude page changes beyond the existing read-only rendering, moderation case logic and migrations. Don't change `SuspensionAdministration` or when it calls the notifier.
- **Steps and tests:**
  1. Baseline `RequestClockTests`, `SuspensionTests` and the registration test.
  2. Implement closure, the notifier, the composite and the clock.
  3. Update the registration test to assert that the composite resolves and closes both requests and exchanges.
  4. Write M7-10 with Story and AC traits.
- **Review point:** present the M7-10 results, the updated registration test and the alert texts. The human confirms that both parties are alerted on listing removal and that the alerts are neutral.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"`, then the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`.
- **Stop conditions:** Stop if the composite changes the order or failure handling of M6 request closure, or if a schema change seems necessary.
- **Completion:** Report the changed files and test results. Commit as `feat(US-0062): T-4 close exchanges on suspension or listing removal` only when the user asks.

---

### T-5 — Report a conversation and audit Moderator access

**Covers:** AC-9
**Touches:**
- `MarketConnect.App/Pages/Report.cshtml(.cs)` and `Pages/Exchanges/Details.cshtml` (report link).
- `MarketConnect.Data/ModerationWorkflow.cs` (`SubmitReportAsync`, new `OpenConversationAsync`, `GetConversationAsync`) and `ModerationWorkflow.Suspensions.cs` (`LockEscalationAsync` accepts Conversation).
- `MarketConnect.Admin/Pages/Moderation/Case.cshtml(.cs)`.
- Proposed `MarketConnect.App.Tests/ConversationReportTests.cs` and `MarketConnect.Admin.Tests/Moderation/ConversationCasePageTests.cs`.

**Ownership:** Implementation **Human Tight-Loop**; Tests **Scenario Review**
**Complexity / confidence:** M / High
**Rationale:** Security sensitivity is High. The task grants staff access to private Member content and must audit every view. It also extends who can report what and which case kinds can be escalated. M5's claim and `Audit()` patterns keep confidence High.
**Tests:** M7-12, M7-13, plus regression `ModerationTests`, `SuspensionTests`, `AdminAuthorizationIntegrationTests`
**Depends on:** T-2 (conversation content exists). Add the report link after T-3 merges.
**Design constraints:**
- Reporting:
  - `/Report/conversation/{exchangeId}` loads only when the viewer is a party. Everyone else gets 404.
  - The reported Member (`SubjectOwnerId`) is the counterparty, and the subject is the exchange.
  - Reports group by `(Conversation, exchangeId)`.
  - Ended exchanges can still be reported.
- Opening:
  - The case page shows the reports, with content hidden.
  - "Open conversation for investigation" is a POST requiring a current claim token and an uninvolved Moderator (`IsInvolved`).
  - It writes `ModerationAudit { Action = "ConversationOpened", CaseId, TargetProfileId = reported Member, Detail = exchange id }`.
  - Each later GET that renders content writes `ConversationViewed`.
  - Content means all messages and every proposal with its state.
  - Access is per Moderator per case. Another Moderator must open it themselves.
- Outcomes:
  - Dismiss and warn reuse the profile-case paths against `SubjectOwnerId`.
  - `LockEscalationAsync` accepts Conversation cases whose `SubjectOwnerId` is the Member being suspended.
- Parties get no notice that the conversation was opened. The reporter gets the normal M5 outcome alerts.
- `ModerationAudit` rows are never purged by retention.

**Models and thinking effort**

| Harness | Implementation / pairing model | Effort / thinking | Test writing / review model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-opus-5-5` | `high` | `claude-opus-5-5` | `high` |
| Codex CLI | `gpt-6-astra` | `high` | `gpt-6-astra` | `high` |
| Antigravity | Gemini 4 Argon (High) | `high` | Gemini 4 Argon (High) | `high` |

**Human Tight-Loop package**
- **Why human involvement is required:** This is the only path by which staff read private Member messages. The reveal gate, the involvement exclusion, the per-view audit and the escalation change for conversation cases are access rules that need a human to sign them off.
- **Verifiable increments:**
  1. **Reporting:** extend `TryParseKind`, `LoadSubjectAsync` and `SubmitReportAsync` for parties only, and add the report link. **Scenario Review:** agree the M7-12 reporting and grouping scenarios. Write them, along with the App half of M7-13.
  2. **Gated access:** add `OpenConversationAsync` and `GetConversationAsync` with the claim and involvement checks and the audit rows, plus the Case page section. **Scenario Review:** agree the audit assertions (one `ConversationOpened`, then one `ConversationViewed` per content GET, nothing for a refused attempt). Write M7-12 access and audit tests and the Admin half of M7-13.
  3. **Outcomes:** allow warn and escalate on conversation cases, and prove the full path with `ConversationCaseSupportsDismissWarnAndEscalate`.
- **Delegable sliver (Case page markup):** after increment 2's tests pass, delegate the conversation section's markup on `Case.cshtml` (ordered message list, proposal history, text state labels). Scope: markup only, with no change to handlers or checks. Verify with `dotnet test MarketConnect.Admin.Tests --filter "Story=US-0062"`.

  | Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
  |---|---|---|---|---|
  | Claude Code | `claude-sonnet-5-5` | `low` | `claude-sonnet-5-5` | `low` |
  | Codex CLI | `gpt-6-luna` | `high` | `gpt-6-luna` | `high` |
  | Antigravity | Gemini 3.8 Flash (Low) | `low` | Gemini 3.8 Flash (Low) | `low` |

- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"`, `dotnet test MarketConnect.Admin.Tests --filter "Story=US-0062"`, then both full suites.
- **Stop conditions:** Stop if `ModerationAudit` turns out to be purged by any retention job, if the claim model can't bind access to one Moderator, or if escalation for conversation cases needs a change to `SuspensionAdministration`'s rules.
- **Provisional commit:** `feat(US-0062): T-5 report conversations with audited Moderator access`

---

### T-6 — Supply active exchanges as account-deletion blockers

**Covers:** AC-8 at the Sharing boundary. Consumers: M2 `US-0057` T-3 (eligibility contract) and T-5 (refusal page).
**Touches:** proposed `MarketConnect.Data/ExchangeWorkflow.Obligations.cs` and `MarketConnect.App.Tests/ExchangeObligationTests.cs`
**Ownership:** Implementation **Agent-Assisted**; Tests **Delegated**
**Complexity / confidence:** S / Medium
**Rationale:** A wrong answer would let deletion proceed past an active exchange, so security is Medium. The contract shape belongs to M2 and isn't built yet, which is why confidence is Medium. The scenarios themselves are clear.
**Tests:** M7-14
**Depends on:** T-3 (end states). Doesn't depend on M2.
**Design constraints:**
- `ObligationsForMemberAsync(memberId)` returns each active exchange (Negotiating or Agreed) where the Member is either party.
- Each entry has the kind `Exchange`, the listing title, the counterparty's profile name (via the former-member helper) and the exchange path.
- Ended exchanges and open requests are excluded.
- Read-only, so it uses no lock. M2 T-3 owns the binding interlock against concurrent acceptance.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `low` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6-luna` | `high` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Low) | `low` |

**Handoff prompt (Agent-Assisted)**
- **Context and goal:** Story `US-0062`, task `T-6`. Sharing can list a Member's active exchanges as named, linked obligations, ready for M2's deletion eligibility check. Models: as in the table above.
- **Acceptance criteria:** AC-8 in `planning-docs/iterations/mvp/07-agree/story.md`.
- **Read first:** `MarketConnect.Data/ExchangeWorkflow.cs`, `MarketConnect.Domain/Exchange.cs`, `planning-docs/iterations/mvp/02-account/implementation-plan.md` (T-3 step 1 and the gap "Future history and blockers").
- **Scope:** Permitted: the two files in Touches. Don't build M2's contract, endpoint or page. Don't change exchange states.
- **Steps and tests:** Implement the query with a small result record. Write M7-14 with Story and AC traits.
- **Review point:** present the result record and the M7-14 results. The human confirms that the shape matches what M2 T-3 expects, or records the adaptation M2 will need.
- **Verification:** `dotnet build MarketConnect.slnx`, `dotnet test MarketConnect.App.Tests --filter "Story=US-0062&AC=AC-8"`.
- **Stop conditions:** Stop if M2 T-3 has already merged a contract this shape doesn't fit. Implement against that contract instead, and report it.
- **Completion:** Report the changed files and test results. Commit as `feat(US-0062): T-6 list active exchanges as deletion blockers` only when the user asks.

---

### T-7 — M7 browser demonstration

**Covers:** End-to-end evidence for AC-1 to AC-7, AC-9, AC-10 and AC-12 (suspension). AC-8's deletion step waits for M2 T-5.
**Touches:** proposed `MarketConnect.App.Tests/agree.e2e.cjs`, `MarketConnect.App.Tests/run-profile.cjs` (register the script)
**Ownership:** Implementation **Agent-Autonomous**; Tests **Delegated**
**Complexity / confidence:** M / High
**Rationale:** The task is test-only, with the `request.e2e.cjs` and `moderate.e2e.cjs` precedents and the two-host harness in `run-profile.cjs`. All dimensions are Low.
**Tests:** M7-15, plus regression on all existing e2e scripts
**Depends on:** T-1 to T-5
**Design constraints:** Use only real UI paths on both hosts. Seed Members, a listing and requests through the same helpers `request.e2e.cjs` uses.

**Models and thinking effort**

| Harness | Implementation model | Effort / thinking | Test-writing model | Effort / thinking |
|---|---|---|---|---|
| Claude Code | `claude-sonnet-5-5` | `medium` | `claude-sonnet-5-5` | `medium` |
| Codex CLI | `gpt-6.1-sol` | `medium` | `gpt-6.1-sol` | `medium` |
| Antigravity | Gemini 3.8 Flash (Medium) | `medium` | Gemini 3.8 Flash (Medium) | `medium` |

**Handoff prompt (Agent-Autonomous)**
- **Context and goal:** Story `US-0062`, task `T-7`. Add `agree.e2e.cjs`, which runs the two M7 demonstrations against disposable hosts. Models: as in the table above.
- **Acceptance criteria:** AC-1 to AC-7, AC-9, AC-10 and AC-12 in `planning-docs/iterations/mvp/07-agree/story.md`.
- **Read first:** `MarketConnect.App.Tests/run-profile.cjs`, `request.e2e.cjs`, `moderate.e2e.cjs`, `planning-docs/iterations/mvp/07-agree.md` (Demonstration).
- **Scope:**
  - Demo 1:
    1. The Sharer accepts a request.
    2. The Seeker follows the alert to the exchange.
    3. They exchange messages. The Seeker proposes terms and the Sharer accepts.
    4. The Sharer proposes a change, and both views still show the original agreed terms.
    5. The Seeker accepts the change.
    6. A second Seeker's request shows "On hold", and discovery no longer lists the listing.
  - Demo 2:
    1. Abandon one negotiation and check the alert and the released listing.
    2. On another agreed exchange, cancel with a reason, then check the alert, the reason and the listing back in discovery, and that no review option appears.
    3. Report a conversation.
    4. As a Moderator on the staff host, claim the case, confirm the content is hidden, open it, and check that the case history or audit view records the access.
    5. Suspend a party and confirm the counterparty sees "no longer active".
  - Record AC-8's deletion step as deferred to M2 T-5.
  - Permitted: the two files in Touches. Don't modify application code. Report gaps instead.
- **Verification:** from `MarketConnect.App.Tests`, run `dotnet build ../MarketConnect.slnx` then `npm run test:e2e`. This needs Docker for SQL Server and Mailpit.
- **Stop conditions:** Stop and report if a demonstration step fails because of application behaviour, or if the audit record isn't visible through any staff page. In that case, assert it through the test SQL helper and report the gap.
- **Completion:** Report the scripts, the run output and any failures. Commit as `test(US-0062): T-7 add M7 browser demonstration` only on request.

---

## Completion

Apply `story-folder.md` §7:
1. T-1 to T-7 are merged, with all `Story=US-0062` tests, the full `MarketConnect.App.Tests` and `MarketConnect.Admin.Tests`, and every e2e script passing on a clean checkout of the merged default-branch SHA. There are no pending EF model changes.
2. Measure line and branch coverage for `ExchangeWorkflow*.cs`, the notifiers, the clock, the new page models and the moderation changes with `dotnet-coverage` into a git-ignored folder. Add tests for any uncovered rule branches.
3. Record these manual checks in traceability:
   - A keyboard and screen-reader pass on `/Exchanges/{id}` and the Moderator's conversation section.
   - AC-8 end to end once M2 T-5 ships. Until then, AC-8 stays open and the story can reach at most Implementation complete with that gap named.
4. Recheck these later shared checks when M8 lands: cancelling after one handover confirmation and refusing after both (`US-021 AC3`), and the review rule against the real review form (`US-019 AC2`).

## Gaps and observations

| Item | Assumption / evidence needed | Affected task | Blocking? |
|---|---|---|---|
| M2 eligibility contract | M2 T-3 defines it. T-6 supplies a Sharing query to wrap | T-6 | No. AC-8 stays open until M2 T-5 |
| Closure-pending interlock | M2's plan asks for an interlock before the first accepted exchange. `AcceptAsync` should refuse a Member whose closure is pending once M2 T-4 adds that state. Recorded for US-0057, not changed here | Observation | No |
| Former-member attribution | The helper falls back when a profile is missing. M2's erasure representation may need a different check | T-1 | No |
| Audit visibility for Moderators | `ModerationAudit` may not be shown on any staff page. T-7 falls back to a SQL assertion | T-5, T-7 | No |
| Listing deletion | The member app has no listing deletion. Any future delete must respect holds | Observation | No |
| Stalled negotiations | No timeout. Either party can abandon | Observation | No |
| M8 active states | M8's handover states must join the one-active-exchange index and `ObligationsForMemberAsync` | Observation for M8 | No |
| Index status drift | The README index shows US-0060 and US-0061 as Planned although both are merged locally. A Sync should refresh them | Observation | No |

## Verification summary

- **Identity and revisions:** `US-0062`, `requirements_revision: 1`, `planned_against_revision: 1`. The ID and slug were unallocated before writing.
- **Coverage:** all 10 source criteria map to AC-1 to AC-9. AC-10 to AC-13 cover safeguards. Every AC has tasks and test rows (M7-1 to M7-15). AC-8's end-to-end step is a recorded dependency on M2 T-5.
- **Diagrams:** the flowchart and sequence diagram are in story.md and this plan, follow the Mermaid safety rules (no semicolons, no `#`, quoted flowchart labels, simple IDs), and match the tasks and touch map.
- **Tiers and models:** every task and sliver has concrete models and effort for Claude Code, Codex CLI and Antigravity.
- **Grounding:** observed paths were checked at `86a7f8b`. Proposed paths are labelled. No application code was changed during planning.
- **Unverified:** no build or test was run during planning.

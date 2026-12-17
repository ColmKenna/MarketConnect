# US-0062 — Code Review Remediation Plan

**Story:** [US-0062](story.md) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)
**Branch:** `feature/us-0062-agree` (reviewed against `main` at `86a7f8b`)
**Created:** 2026-12-16 · **Status:** Planned

---

## Summary of Findings & Execution Order

| ID | Severity | Finding | Primary Projects | Schema Change? |
|---|---|---|---|---|
| **R-1** | High | Counter-reports on a conversation attach to the first reporter's case (`SubjectOwnerId` mismatch), preventing action against the second party and misrouting sanctions/notifications | `MarketConnect.Data`, `MarketConnect.App.Tests` | Yes (index on `ModerationCases`) |
| **R-2** | High | Editing a held listing mutates live produce units on `Agreed` terms and bypasses active-exchange Seeker alerts | `MarketConnect.App`, `MarketConnect.App.Tests` | No |
| **R-3** | Medium | `ExchangeWorkflow.ActAsync` allows actions on moderation-removed listings before the 1-minute sweep, throws if the caller's profile row is missing, and `SendMessageAsync` validates before checking access/state | `MarketConnect.Data`, `MarketConnect.App.Tests` | No |
| **R-4** | Medium | Produce proposal `Quantity` validation misses 3-decimal scale, upper-bound, and whole-unit rules enforced by `OfferEditor` | `MarketConnect.Data`, `MarketConnect.App`, `MarketConnect.App.Tests` | No |
| **R-5** | Medium | Storage-failure fallback on `Exchanges/Details` drops user input when the reload query also fails (`Exchange == null`) | `MarketConnect.App`, `MarketConnect.App.Tests` | No |
| **R-6** | Low | Held listings still display `"Available"` status badges on `Listings/Details`, `Listings/Mine`, and `/profiles/{id}`; `_Layout.cshtml` stretches radio buttons to `100%` width; direct `/Exchanges/Details` visits leave message alerts unseen | `MarketConnect.App`, `MarketConnect.Data`, `MarketConnect.App.Tests` | No |

**Recommended execution sequence:**
1. **R-1** first (updates the DbContext index and branch migration).
2. **R-3** and **R-4** next (pure `ExchangeWorkflow` + form validation hardening).
3. **R-2** and **R-5** next (Razor Pages guardrails and storage-failure fallback).
4. **R-6** last (UI/CSS polish and optional seen-alert sync), followed by full App, Admin, coverage, and Playwright E2E verification.

---

## Detailed Remediation Tasks

### R-1 (High) — Scope open moderation cases by `(SubjectKind, SubjectId, SubjectOwnerId)`

**Problem**
`ModerationCases` enforces a filtered unique index on `(SubjectKind, SubjectId) WHERE [State] IN (0, 1, 7)`, and `ModerationWorkflow.SubmitReportAsync` attaches any new report for that conversation to `existing` without checking `existing.SubjectOwnerId == subjectOwnerId`. Because a conversation has two parties, whoever reports *first* fixes `SubjectOwnerId` to the other party:
- A preemptive bogus report by Party B locks `SubjectOwnerId` to Party A.
- Party A's subsequent report against Party B (`Report.cshtml` shows `Your conversation with <Party B>`) attaches to the case **against Party A**.
- Moderators cannot warn or escalate Party B from that case, and upholding the case sanctions Party A while also sending Party A `"Your report was upheld and action was taken."`

**Plan**
1. **EF Core mapping (`MarketConnect.Data/MarketConnectDbContext.cs`):**
   - Change `modCases.HasIndex(x => new { x.SubjectKind, x.SubjectId }).IsUnique().HasFilter("[State] IN (0, 1, 7)");`
     to `modCases.HasIndex(x => new { x.SubjectKind, x.SubjectId, x.SubjectOwnerId }).IsUnique().HasFilter("[State] IN (0, 1, 7)");`.
   - For `Listing` and `Profile` cases, `SubjectOwnerId` is uniquely determined by `(SubjectKind, SubjectId)`, so single-case grouping is unchanged. For `Conversation` cases, reports against Party A and reports against Party B form separate cases, while duplicate reports against the same party still group together.
2. **Migration (`MarketConnect.Data/Migrations/`):**
   - Since `feature/us-0062-agree` has not merged to `main`, fold the index replacement (`DropIndex` on `IX_ModerationCases_SubjectKind_SubjectId` and `CreateIndex` on `IX_ModerationCases_SubjectKind_SubjectId_SubjectOwnerId` with `Down` restoring the previous index) into `20261216185842_Exchanges` and update the model snapshot (preserving the single-migration-per-story convention).
   - Verify with `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build`.
3. **Workflow (`MarketConnect.Data/ModerationWorkflow.cs`):**
   - In `SubmitReportAsync`, include `x.SubjectOwnerId == subjectOwnerId` in the `existing` open-case query.
   - Verify `IsInvolved` (`item.SubjectOwnerId == pid || item.Reports.Any(r => r.ReporterProfileId == pid)`) and `SuspensionAdministration.Escalations` still exclude both parties when either holds a staff role (they do: one party is `SubjectOwnerId` and the other is `ReporterProfileId`).
4. **Tests (`MarketConnect.App.Tests/ConversationReportTests.cs`, `ModerationTests.cs`):**
   - Update `ReportsGroupByExchangeWithCounterpartyAsSubject`:
     - Repeated reports by Niamh on the same exchange attach to the same case (`SubjectOwnerId == Dara.Id`).
     - A counter-report by Dara on the same exchange opens a **distinct** case (`SubjectOwnerId == Niamh.Id`).
   - Add a test proving that warning/escalating Dara's case warns/suspends Dara and sends `"Your report was upheld..."` only to Niamh (never to Dara), even when Dara has filed a counter-report.
   - Run the migration upgrade test in `ModerationTests`.

---

### R-2 (High) — Block listing edits while a listing is held for an active exchange

**Problem**
While a listing is held (`Negotiating` or `Agreed`), `/Listings/Mine` and `/Listings/Edit` still allow editing `Title`, `Description`, `PickupId`, `Quantity`, `Unit`, and `SpoilBy`. Because `TermsProposal` does not snapshot `Unit` and `ExchangeWorkflow.Summaries()` reads `l.Unit` live, changing `Unit` mutates already-`Agreed` terms without counterparty acceptance (`US-015 AC3`), and `RequestWorkflow.QueueChangeAlertsAsync` only alerts `RequestState.Open` requests rather than the active exchange's Seeker.

**Plan**
1. **Owner listings view (`MarketConnect.App/Pages/Listings/Mine.cshtml`):**
   - When `Model.HeldIds.Contains(offer.Id)` is true, hide the `<a asp-page="Edit" ...>Edit</a>` link (keeping the `Mark unavailable` / `Make available` pause button, since `Paused` remains independent of holds per story §4) and show concise helper copy if needed (e.g., `Held for an exchange · Exchanges`).
2. **Edit page model (`MarketConnect.App/Pages/Listings/Edit.cshtml.cs`):**
   - Inject `ExchangeWorkflow` (or query `db.Exchanges.Where(ExchangeRules.IsActive)`).
   - In `OnGetAsync(Guid? id, ...)`: when `id != null` and an active exchange holds `offer.Id`, set `TempData["Notice"] = "This listing can't be edited while held for an exchange."` and `return RedirectToPage("Mine");`.
   - In `OnPostAsync(Guid? id, ...)`: before saving edits to an existing listing (`prior != null`), acquire `UPDLOCK` on the `Listings` row (or check `db.Exchanges.Where(ExchangeRules.IsActive).AnyAsync(e => e.ListingId == prior.Id, ct)` inside a transaction locking the listing row, matching `RequestWorkflow.AcceptAsync` lock ordering) and redirect to `Mine` with `"This listing can't be edited while held for an exchange."` if held.
3. **Tests (`MarketConnect.App.Tests/ExchangePageTests.cs`):**
   - Verify `/Listings/Mine` hides `Edit` while held, while still allowing pause/unpause.
   - Verify `GET /Listings/Edit/{id}` and `POST /Listings/Edit/{id}` refuse edits while held, leave `Listing` fields and `Agreed` terms unchanged, and allow edits again once the exchange ends.

---

### R-3 (Medium) — Harden `ExchangeWorkflow.ActAsync` and `SendMessageAsync` ordering

**Problem**
1. `ExchangeWorkflow.ActAsync` checks `parties.Any(p => p.Suspended)` immediately, and queries `db.Listings`, but ignores `l.ModerationStatus != ListingModerationStatus.None || l.SuspensionHidden`. Until `ExchangeClock.SweepAsync` runs (up to 60s after `UpholdListingAsync`), parties can message, propose, or accept terms on a removed listing.
2. `ActAsync` checks `parties.Count != 2` to return `ExchangeActionOutcome.NoLongerActive` when a profile is missing, then calls `parties.Single(p => p.Id == memberId).ProfileName`, throwing `InvalidOperationException` if `memberId` is the missing profile.
3. `SendMessageAsync` runs `ValidateMessage(body)` *before* `ActAsync`, returning `Invalid` instead of `Ended` / `NotFound` / `NoLongerActive` when invalid input is posted to an ended exchange or by a non-party.

**Plan**
1. **`ActAsync` (`MarketConnect.Data/ExchangeWorkflow.cs`):**
   - Query `var listing = await db.Listings.Where(l => l.Id == exchange.ListingId).Select(l => new { l.Title, Removed = l.ModerationStatus != ListingModerationStatus.None || l.SuspensionHidden }).SingleAsync(ct);`.
   - Set `refusal` to `ExchangeActionOutcome.Ended` when `!ExchangeRules.ActiveStates.Contains(exchange.State)`, else `ExchangeActionOutcome.NoLongerActive` when `listing.Removed || parties.Count != 2 || parties.Any(p => p.Suspended)`, else `null`.
   - Compute `actorName` safely via `parties.SingleOrDefault(p => p.Id == memberId)?.ProfileName ?? ExchangeRules.FormerMember`.
2. **`SendMessageAsync` (`MarketConnect.Data/ExchangeWorkflow.cs`):**
   - Move `ValidateMessage(body)` inside `Atomic` *after* `ActAsync` and `acting.Refusal` (matching `ProposeAsync` and `EndAsync`).
3. **Tests (`MarketConnect.App.Tests/ExchangeTermsTests.cs`, `ExchangePageTests.Terms.cs`):**
   - Verify `SendMessageAsync`, `ProposeAsync`, `RespondAsync`, `WithdrawAsync`, and `EndAsync` return `NoLongerActive` immediately when the listing is `ModerationRemoved`, `SoftRemoved`, or `SuspensionHidden` (before `SweepAsync` runs), and when the caller's `SharingProfile` row is absent.
   - Verify posting a blank/overlong message to an ended exchange redirects with `"This exchange has ended."` rather than rendering a `200 OK` page with a hidden validation summary.

---

### R-4 (Medium) — Align produce `Quantity` validation with `OfferEditor` and SQL `decimal(12,3)`

**Problem**
`TermsProposal.Quantity` uses `decimal(12, 3)`. Currently `ValidateTerms` accepts `0.0001m` (which SQL Server rounds to `0.000`, storing `0 kg`), accepts fractional `"individual items"` / `"bunches"`, and lacks an upper bound when `listedQuantity` is `null` (causing values `>= 10^9` to throw a SQL arithmetic overflow reported as `503 Service Unavailable`). `Details.cshtml` also sets `min="0" step="any"`.

**Plan**
1. **`ValidateTerms` (`MarketConnect.Data/ExchangeWorkflow.cs`):**
   - Define `public const decimal MaxQuantity = 999_999_999.999m;` in `ExchangeRules` (and reuse in `OfferEditor` if appropriate).
   - For `OfferKind.Produce`:
     - When `listedQuantity is { } listed`: require `input.Quantity is { } q && q > 0 && q <= listed`.
     - When `listedQuantity is null` and `input.Quantity is { } q`: require `q > 0 && q <= ExchangeRules.MaxQuantity` (otherwise `"Enter a quantity more than 0 and up to 999,999,999.999, or leave it blank."`).
     - Whenever `input.Quantity is { > 0 } validQty`:
       - Require `decimal.Round(validQty, 3) == validQty` (`"Use up to three decimal places for the quantity."`).
       - When `unit is "individual items" or "bunches"`, require `validQty % 1 == 0` (`"Use a whole number for individual items and bunches."`).
2. **Proposal form markup (`MarketConnect.App/Pages/Exchanges/Details.cshtml`):**
   - Compute `bool wholeQuantity = exchange.ListingUnit is "individual items" or "bunches";`.
   - Set `step="@(wholeQuantity ? "1" : "0.001")"`, `min="@(wholeQuantity ? "1" : "0.001")"`, and `max="@((exchange.ListingQuantity ?? ExchangeRules.MaxQuantity).ToString("0.###", CultureInfo.InvariantCulture))"`.
3. **Tests (`MarketConnect.App.Tests/ExchangeTermsTests.cs`, `ExchangePageTests.Terms.cs`):**
   - Add theory cases for `0.0001m`, `1.2345m`, `1.5m` bunches/individual items, and `1_000_000_000m` on a produce listing without `listedQuantity`.
   - Assert updated `min`/`step`/`max` attributes in `ProposalFormPrefilledFromRequest`.

---

### R-5 (Medium) — Preserve user input and retry form on `Exchanges/Details` when reload also fails (`AC-13`)

**Problem**
When a database outage fails both the POST write and the fallback `LoadAsync` read in `DetailsModel.ActAsync`, `Exchange` is `null`. `Exchanges/Details.cshtml` lines 9–15 currently short-circuit with `return;` and a GET `Reload the exchange` link, discarding `Body`, proposal fields, or `EndReason`/`EndDetail` (diverging from `AC-13` and M6's `Listings/Request.cshtml`).

**Plan**
1. **Fallback retry rendering (`MarketConnect.App/Pages/Exchanges/Details.cshtml`):**
   - When `Model.Exchange is null`:
     - Show `<h1>Exchange</h1>` and `<p role="alert">We couldn't save that. Try again.</p>`.
     - Render a retry `<form method="post">` matching `Model.FailedAction` with `asp-route-id="@RouteData.Values["id"]"`:
       - `ExchangeAction.Message`: `asp-page-handler="Message"`, `<label asp-for="Body">`, `<textarea asp-for="Body">`, `<button type="submit">Try again</button>`.
       - `ExchangeAction.Propose`: `asp-page-handler="Propose"`, hidden `Version`, `HandoverOn`, `ReturnBy`, `Quantity`, and `InReturn` inputs bound to the posted values, plus `<button type="submit">Try again</button>`.
       - `ExchangeAction.Accept` / `ExchangeAction.Decline`: `asp-page-handler="Respond"`, hidden `ProposalId`, hidden `accept` (`true`/`false`), `<button type="submit">Try again</button>`.
       - `ExchangeAction.Withdraw`: `asp-page-handler="Withdraw"`, hidden `ProposalId`, `<button type="submit">Try again</button>`.
       - `ExchangeAction.End`: `asp-page-handler="End"`, hidden `Version`, `EndReason` radio group, `EndDetail` textarea, `<button type="submit">Try again</button>`.
     - Keep `<a asp-page="/Exchanges/Details" asp-route-id="@RouteData.Values["id"]">Reload the exchange</a>` below as a secondary escape hatch.
   - Also tighten line 139's button label condition from `Model.SaveFailed` to `Model.SaveFailed && Model.FailedAction == ExchangeAction.Propose`.
2. **Tests (`MarketConnect.App.Tests/ExchangePageTests.Terms.cs`, `ExchangePageTests.End.cs`):**
   - Add an integration test using a `DbCommandInterceptor` (failing both `SaveChangesAsync` and `SELECT` queries after `EnsureAsync`) for `Message`, `Propose`, `Accept`, and `End`, asserting HTTP `503`, `Model.Exchange == null`, and rendered HTML containing the preserved user input inside a retry POST form.

---

### R-6 (Low / Polish) — Held status badges, radio input CSS, and exchange message alert `Seen` handling

**Plan**
1. **Radio button CSS (`MarketConnect.App/Pages/_Layout.cshtml`):**
   - Update line 21 from `input:not([type=checkbox]), textarea, select` to `input:not([type=checkbox]):not([type=radio]), textarea, select`.
   - Update line 27 from `input[type=checkbox]` to `input[type=checkbox], input[type=radio]` so radio buttons on `Exchanges/Details`, `Listings/Request`, and `Report` align inline with their labels instead of stretching across `100%` width.
2. **Consistent held status labels (`OfferView`, `_Offer.cshtml`, `Listings/Details.cshtml.cs`, `Listings/Mine.cshtml`, `Profile.cshtml`):**
   - Add `bool Held = false` to `OfferView` (or pass `Hold != null` on `Listings/Details`, and load held listing IDs for the profile owner in `Profile.cshtml` / `Discovery`).
   - In `_Offer.cshtml` and `Listings/Mine.cshtml`, when a non-paused current listing is held, display `"Held for an exchange"` (or `"Held"`) in place of `"Available"` in the `@offer.Kind · ...` status summary so cards never claim `"Item · Available"` right above `"Held for an exchange"` or on `/profiles/{id}`.
3. **Mark unseen message alerts as `Seen` when opening `/Exchanges/Details/{id}` (`ExchangeWorkflow`, `Exchanges/Details.cshtml.cs`):**
   - Add `MarkMessagesSeenAsync(Guid memberId, Guid exchangeId, CancellationToken ct)` on `ExchangeWorkflow` executing a targeted update:
     ```csharp
     await db.Set<ActivityEntry>()
         .Where(a => a.OwnerId == memberId && !a.Seen && a.Target == ActivityTarget.Exchange &&
                     a.TargetId == exchangeId && a.Summary != null &&
                     a.Summary.StartsWith(MessageAlertPrefix))
         .ExecuteUpdateAsync(set => set.SetProperty(a => a.Seen, true), ct);
     ```
   - Call it from `DetailsModel.OnGetAsync` after `LoadAsync` succeeds (catching `ProfilePrivacy.IsStorageFailure` and logging a warning so a transient write issue never blocks reading the exchange). This satisfies `AC-2` (`"one unseen 'New messages from <name>' alert per exchange until they open it"`) whether the party navigates from `/Activity` or `/Exchanges`.
4. **Tests:**
   - Assert `/Listings/Details/{id}`, `/Listings/Mine`, and `/profiles/{id}` do not show `"Item · Available"` while held.
   - Assert `GET /Exchanges/Details/{id}` marks the viewer's unseen `"New messages from ..."` alert for that exchange (and not other alerts or the counterparty's alerts) as `Seen = true`.

---

## Verification Checklist

1. **IDE diagnostics:** Run Rider `get_file_problems` (`errorsOnly: true`) on every modified `.cs` and `.cshtml` file, and `get_project_problems` across the solution.
2. **EF Core model check:**
   `dotnet ef migrations has-pending-model-changes --project MarketConnect.Data --startup-project MarketConnect.App --context MarketConnectDbContext --no-build`
3. **Build & test suites:**
   - `dotnet build MarketConnect.slnx`
   - `dotnet test MarketConnect.App.Tests --filter "Story=US-0062"`
   - `dotnet test MarketConnect.App.Tests`
   - `dotnet test MarketConnect.Admin.Tests` (run sequentially after `MarketConnect.App.Tests`)
4. **Code coverage (filtered to touched production classes):**
   - Collect coverage with `dotnet-coverage` into a git-ignored temp directory and summarize with `reportgenerator` (`-assemblyfilters:"-*Tests*"`) to verify line and branch coverage on `ExchangeWorkflow`, `ModerationWorkflow`, `DetailsModel`, and `EditModel`.
5. **End-to-end browser journeys:**
   - Run `npm run test:e2e` in `MarketConnect.App.Tests` (verifying `agree.e2e.cjs` alongside earlier journeys, including visually confirming radio button layout and held status labels).
6. **Traceability update:**
   - Update [traceability.md](traceability.md) with the remediation commits, updated test counts, and coverage numbers.

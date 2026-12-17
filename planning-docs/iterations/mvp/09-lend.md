# M9 — Lend, extend and return an item

[MVP plan](README.md) · [M8 · Complete a produce collection and review it](08-collect.md) · [Full MVP](../00-mvp.md)

[US-0064 · Approved UX and scenarios](09-lend/story.md) · [Implementation plan](09-lend/implementation-plan.md) · [Traceability](09-lend/traceability.md)

Loans survive suspension through wind-down access to the loan only. The Seeker can report a return, but only the Sharer closes the loan. Listing deletion is new and is refused, with its reason, while any exchange holds the listing. Returned loans open reviews with a separate item-condition score, and loans share M8's development-only handover switch.

**A borrower can see what is due and a Sharer can recover the item, close the loan and lend it again.**

## Starting point

M8 supplies handover and reviews. Apply the agreed return date only after both confirmations. Keep the listing, loan, activity and staff views consistent.

## Demonstration

1. Borrow a tool. Check its expected return date, unfiltered search result and locked fields. Try deleting the listing and cancelling the exchange. Compare several due dates, the 24-hour reminder and the overdue state at midnight.
2. Check both alerts, refusal of a new request and refusal of account deletion. Have the Sharer extend the date or confirm return. Suspend each party in separate runs and complete a return. Verify availability and reviews after closure.

## Checks across increments

Repeat the original MVP walkthrough for both produce and tools. Recheck account deletion after return, editing during a loan, overdue alert persistence, and completion despite suspension. No automatic claim is raised.

## Acceptance checklist

The original criteria below retain their source wording. [M9 refinements](09-lend/story.md#5-user-stories) govern delivery. On-loan items appear in search but can't be requested. Editing is allowed during a loan, with availability and the due date locked.

14 criteria · L relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-017](../00-mvp.md#us-017) · Two-party handover confirmation and loan clock

- [ ] **AC2** **Given** the exchange is for a returnable lent item, **When** both parties confirm handover, **Then** the agreed return date becomes the active loan due date and the loan clock starts.

### [US-011](../00-mvp.md#us-011) · List an item for lending

- [ ] **AC3** **Given** my listed item is currently out on an active loan, **When** any Member views the listing, **Then** it is shown as unavailable together with the expected return date.
- [ ] **AC4** **Given** my listed item is currently out on an active loan, **When** I attempt to delete the listing, **Then** deletion is refused until the active loan is closed.

### [US-012](../00-mvp.md#us-012) · Search listings by proximity and kind

- [ ] **AC3** **Given** a matching listing is currently out on loan, **When** it appears in unfiltered search results, **Then** it is clearly marked as unavailable.

### [US-016](../00-mvp.md#us-016) · Edit a listing

- [ ] **AC3** **Given** my listing currently has an active loan in progress, **When** I edit the listing, **Then** the availability status and loan due-date fields are locked and cannot be edited through the listing form.

### [US-018](../00-mvp.md#us-018) · See what I hold and when it is due

- [ ] **AC1** **Given** I have one or more active borrowed items, **When** I view my borrowed items overview, **Then** all active loans are listed showing the item, the Sharer, and the due date, ordered with the soonest due date first.
- [ ] **AC2** **Given** an active loan I hold is approaching its due date, **When** the reminder threshold (default 24 hours before the due date per `Q24`) is reached, **Then** I receive an in-app notification reminding me of the upcoming return.
- [ ] **AC3** **Given** an active loan I hold passes its due date without return confirmation, **When** I view my loans or activity, **Then** the loan is prominently flagged as overdue and the platform consequences (such as blocking new requests per `US-013`) are explained.

### [US-013](../00-mvp.md#us-013) · Request a listing

- [ ] **AC2** **Given** I currently hold an overdue loan on another exchange, **When** I attempt to submit a new listing request, **Then** the request is prevented and I am told I must resolve my overdue loan first.

### [US-020](../00-mvp.md#us-020) · Confirm return, overdue flag and Sharer-side extension

- [ ] **AC1** **Given** my item is out on an active loan, **When** I confirm that the item has been returned in acceptable condition, **Then** the loan closes, the item listing becomes available again, and both parties are unlocked to leave reviews.
- [ ] **AC2** **Given** an active loan's due date passes without my return confirmation, **When** midnight on the due date passes, **Then** both the Seeker and I are alerted and the loan is flagged as overdue.
- [ ] **AC3** **Given** a loan is flagged as overdue (D-09), **When** I view the overdue loan options, **Then** I may confirm return, extend the due date, or (once `US-023` / `US-14` ships) raise a claim, and the platform never escalates the overdue loan automatically without my action.

### [US-048](../00-mvp.md#us-048) · Suspend or reinstate a Member

- [ ] **AC2** **Given** I suspend a Member who currently holds an active borrowed item as a Seeker, **When** the suspension takes effect, **Then** the active loan continues to be tracked and the Sharer remains able to confirm return or raise a claim (`US-023` / `US-14`).
- [ ] **AC3** **Given** I suspend a Member who currently has an item lent out as a Sharer (G-24), **When** the suspension takes effect, **Then** the borrowing Seeker is alerted, retains a communication/confirmation path to return the item, and the loan continues to be tracked to closure.

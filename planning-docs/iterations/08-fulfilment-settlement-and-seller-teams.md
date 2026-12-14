# Iteration 8 — Fulfilment, settlement and seller teams

[Roadmap](README.md) · [Iteration 7](07-marketplace-checkout.md) · [Iteration 9](09-customer-home-and-local-news.md) · [Coverage](coverage.md)

**Sellers can fulfil orders, settle invoices and resolve returns with buyers.**

13 stories · 64 acceptance criteria · XL estimated effort

Requires placed orders, invoices and role access. Review in two passes, first order and invoice outcomes, then affiliation and dashboards. Recheck dashboard data as later journeys become available.

## Walkthrough

1. Accept a Salesperson affiliation and list for one Wholesaler. Compare active dashboards and revoke access. Exercise expired and converted carts separately.
2. Follow an order through dispatch and delivery. Record payments and a void, check overdue handling, then contrast a cancellation with a post-dispatch return and credit note.
3. Raise a dispute within 14 days of delivery, check overdue escalation pauses and compare seller resolution with Moderator adjudication. Repeat from a guest link. Compare anonymous trade ratings with named sharing reviews.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-111](#us-111) · Salesperson Lists a Product on Behalf of Wholesaler — Should\* · M
- [ ] [US-076](#us-076) · Record Payment Against an Invoice — Must\* · L
- [ ] [US-077](#us-077) · Handle Overdue Invoices — Must\* · M
- [ ] [US-078](#us-078) · Seller Manages Order Fulfilment — Must\* · L
- [ ] [US-088](#us-088) · Rate a Completed Transaction — Should\* · M
- [ ] [US-089](#us-089) · Cart Expiry Reactivation — Should\* · M
- [ ] [US-090](#us-090) · Resume from a Converted Cart — Should\* · M
- [ ] [US-079](#us-079) · Wholesaler Home Dashboard — Must\* · L
- [ ] [US-091](#us-091) · Retailer Home Dashboard — Must\* · L
- [ ] [US-140](#us-140) · Salesperson Home Dashboard — Must · M
- [ ] [US-141](#us-141) · Request, Accept, and Terminate Salesperson Affiliation — Must · L
- [ ] [US-142](#us-142) · Resolve a Commercial Order Dispute — Must · L
- [ ] [US-143](#us-143) · Issue a Credit Note and Process Post-Dispatch Returns — Must · L

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-144](07-marketplace-checkout.md#us-144) AC3 | [US-078](08-fulfilment-settlement-and-seller-teams.md#us-078) · Seller Manages Order Fulfilment | Iteration 8 |
| [US-144](07-marketplace-checkout.md#us-144) AC3 | [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) · Resolve a Commercial Order Dispute | Iteration 8 |
| [US-071](06-discovery-and-seller-onboarding.md#us-071) AC8 | [US-079](08-fulfilment-settlement-and-seller-teams.md#us-079) · Wholesaler Home Dashboard | Iteration 8 |
| [US-071](06-discovery-and-seller-onboarding.md#us-071) AC8 | [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) · Salesperson Home Dashboard | Iteration 8 |
| [US-072](06-discovery-and-seller-onboarding.md#us-072) AC1 | [US-091](08-fulfilment-settlement-and-seller-teams.md#us-091) · Retailer Home Dashboard | Iteration 8 |
| [US-073](06-discovery-and-seller-onboarding.md#us-073) AC1 | [US-079](08-fulfilment-settlement-and-seller-teams.md#us-079) · Wholesaler Home Dashboard | Iteration 8 |
| [US-073](06-discovery-and-seller-onboarding.md#us-073) AC2 | [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) · Salesperson Home Dashboard | Iteration 8 |
| [US-075](07-marketplace-checkout.md#us-075) AC4 | [US-143](08-fulfilment-settlement-and-seller-teams.md#us-143) · Issue a Credit Note and Process Post-Dispatch Returns | Iteration 8 |
| [US-075](07-marketplace-checkout.md#us-075) AC4 | [US-076](08-fulfilment-settlement-and-seller-teams.md#us-076) · Record Payment Against an Invoice | Iteration 8 |
| [US-087](07-marketplace-checkout.md#us-087) AC2 | [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) · Resolve a Commercial Order Dispute | Iteration 8 |
| [US-087](07-marketplace-checkout.md#us-087) AC5 | [US-078](08-fulfilment-settlement-and-seller-teams.md#us-078) · Seller Manages Order Fulfilment | Iteration 8 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) AC1 | [US-109](11-group-decisions-and-delivery.md#us-109) · Group Order Fulfilment Coordination | Iteration 11 |
| [US-091](08-fulfilment-settlement-and-seller-teams.md#us-091) AC1 | [US-092](12-retailer-meetings-and-outreach.md#us-092) · Retailer Responds to a Meeting Request | Iteration 12 |
| [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) AC3 | [US-114](12-retailer-meetings-and-outreach.md#us-114) · Log Post-Meeting Notes and Outcomes | Iteration 12 |
| [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) AC3 | [US-136](14-assisted-and-direct-trade-orders.md#us-136) · Reject or Query an Order with Reason | Iteration 14 |
| [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) AC4 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC2 | [US-112](12-retailer-meetings-and-outreach.md#us-112) · Send Meeting Request to Retailer | Iteration 12 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC2 | [US-131](13-territories-visits-and-opportunities.md#us-131) · Assign Salesperson to Territory | Iteration 13 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC4 | [US-112](12-retailer-meetings-and-outreach.md#us-112) · Send Meeting Request to Retailer | Iteration 12 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC4 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-111

**Salesperson Lists a Product on Behalf of Wholesaler** · [Source](../marketconnect_product_elaboration.md#L1224)

Delivery #83 · Source: CD-010 · Stage: Iteration 8

**As a** Salesperson linked to one or more Wholesalers, **I want** to add and edit products in my linked Wholesaler's catalogue, **so that** I can support catalogue management for the Wholesaler(s) I represent.

*(Amended by Decision Q7: a Salesperson can be affiliated with multiple Wholesalers and manages one selected Wholesaler's catalogue at a time.)*


- **AC1** **Given** I am a Salesperson with an active affiliation to one or more Wholesalers, **When** I select one of my linked Wholesalers, **Then** I can create new product listings and edit existing listings strictly within that selected Wholesaler's catalogue, one catalogue at a time.
- **AC2** **Given** I create and publish a product listing on behalf of a linked Wholesaler, **When** the listing is saved, **Then** it is published under the Wholesaler's public seller identity while my Salesperson identity is recorded as the creator in the audit log.
- **AC3** **Given** I am a Salesperson with zero active Wholesaler affiliations, **When** I view my navigation and workspace, **Then** no catalogue management options are shown to me.
- **AC4** **Given** I am a Salesperson affiliated with Wholesaler A but not Wholesaler B, **When** I attempt to access or modify Wholesaler B's catalogue, **Then** access is denied and the attempt is permanently recorded in the security audit log.
- **AC5** **Given** my affiliation with a specific Wholesaler is terminated (`US-141`), **When** the termination takes effect, **Then** my catalogue management access for that Wholesaler is immediately revoked (while my access to any other still-affiliated Wholesalers remains intact) and all listings I created remain owned by the Wholesaler.

### US-076

**Record Payment Against an Invoice** · [Source](../marketconnect_product_elaboration.md#L786)

Delivery #84 · Source: CT-005 · Stage: Iteration 8

**As a** Wholesaler (or Seller), **I want** to manually record when payment has been received against an outstanding invoice, **so that** the invoice status is updated and both parties have an accurate record.


- **AC1** **Given** I am the issuing seller viewing an `UNPAID`, `PARTIALLY PAID`, or `OVERDUE` invoice, **When** I open the record-payment form, **Then** the form captures payment amount (capped at the remaining unpaid invoice balance), payment date (future dates rejected), payment method, optional payment reference, and optional notes.
- **AC2** **Given** I record a payment equal to the full remaining balance of an invoice, **When** I save the payment record, **Then** the invoice status updates to `PAID`, the buyer's outstanding credit balance with me is reduced by that amount, and a payment receipt notification (and remittance confirmation per `US-075`) is sent to the buyer.
- **AC3** **Given** I record a payment that is less than the full remaining balance of an invoice, **When** I save the payment record, **Then** the invoice status updates to `PARTIALLY PAID` showing the updated remaining balance, and the buyer is notified.
- **AC4** **Given** one or more payments have been recorded against an invoice, **When** either the buyer or I view the invoice detail page, **Then** the full chronological payment history is visible.
- **AC5** **Given** I recorded a payment against an invoice within the last 24 hours, **When** I choose to void that payment entry with a mandatory reason, **Then** the payment is voided, the invoice balance and status revert accordingly, and the void entry with its reason is permanently retained in the audit log.
- **AC6** **Given** a user who is not the issuing seller (such as the buyer or another seller) views an invoice, **When** they access the invoice detail, **Then** they are prevented from recording or voiding payments against that invoice.

### US-077

**Handle Overdue Invoices** · [Source](../marketconnect_product_elaboration.md#L797)

Delivery #85 · Source: CT-006 · Stage: Iteration 8

**As a** Wholesaler (or Seller) and platform, **I want** invoices that pass their due date to be automatically flagged overdue with escalating notifications, **so that** outstanding payments are actively surfaced.


- **AC1** **Given** an invoice is in `UNPAID` or `PARTIALLY PAID` status and its linked order is not `DISPUTED` (`US-142` / `Q18`), **When** midnight on the invoice due date passes without full payment, **Then** the invoice status automatically transitions to `OVERDUE` and both the buyer and the issuing seller are notified via in-app and email notifications.
- **AC2** **Given** an invoice remains in `OVERDUE` status for 7 days past its due date, **When** the 7-day escalation check runs, **Then** an escalation notification is sent to the seller suggesting they consider placing the buyer's credit account `On Hold` (`US-074`).
- **AC3** **Given** an invoice remains in `OVERDUE` status for 30 days past its due date, **When** the 30-day escalation check runs, **Then** the buyer's account is automatically flagged as `At Risk` in the seller's buyer list.
- **AC4** **Given** an `OVERDUE` invoice belongs to a buyer flagged as `At Risk`, **When** full payment is recorded against all overdue invoices for that buyer (`US-076`), **Then** the `OVERDUE` flag is cleared on the invoice and the buyer's `At Risk` status automatically reverts.
- **AC5** **Given** I am viewing my Seller Invoice Dashboard, **When** the dashboard renders, **Then** I can filter invoices by status (`UNPAID`, `PARTIALLY PAID`, `PAID`, `OVERDUE`, `VOID`) with live count badges shown for each status.

### US-078

**Seller Manages Order Fulfilment** · [Source](../marketconnect_product_elaboration.md#L807)

Delivery #86 · Source: CT-008 · Stage: Iteration 8

**As a** Wholesaler (or Seller), **I want** to update the fulfilment status of received orders and provide tracking to buyers, **so that** buyers are kept informed and I maintain an accurate dispatch record.


- **AC1** **Given** I have received a `PLACED` order, **When** I manage its fulfilment lifecycle, **Then** I can progress the order status sequentially through `PLACED`, `PROCESSING`, `DISPATCHED`, and `DELIVERED`.
- **AC2** **Given** I transition an order to `PROCESSING`, **When** the status change is saved, **Then** the buyer is notified; and when I transition the order to `DISPATCHED`, I am prompted to enter a required estimated delivery date plus optional tracking reference and courier name, and the buyer is notified with those dispatch details.
- **AC3** **Given** I transition an order to `DELIVERED`, **When** the status change is saved, **Then** the buyer is notified and a 14-day window opens during which the buyer can confirm receipt or raise a fulfilment dispute.
- **AC4** **Given** an order is in `PLACED` or `PROCESSING` status (prior to `DISPATCHED`), **When** I cancel the order with a mandatory cancellation reason, **Then** the order transitions to `CANCELLED`, the associated invoice is marked `VOID`, and all reserved inventory (`quantityReserved`) for that order is released back to available stock.
- **AC5** **Given** an order has already reached `DISPATCHED` or `DELIVERED` status, **When** I attempt to cancel the order, **Then** cancellation is blocked and I am instructed to arrange a return or credit note (`US-143`) instead.
- **AC6** **Given** a buyer raises a dispute on a `DELIVERED` order within the 14-day window (`US-087`), **When** the dispute is submitted, **Then** the order transitions to `DISPUTED` status visible to both the buyer and me and enters the dispute resolution workflow (`US-142`).

### US-088

**Rate a Completed Transaction** · [Source](../marketconnect_product_elaboration.md#L954)

Delivery #87 · Source: CT-009 · Stage: Iteration 8

**As a** Retailer (or any commercial buyer or seller following a completed order), **I want** to leave a rating and brief review of my counterpart, **so that** trust signals accumulate for future participants.

*(Per Decision Q4: commerce ratings stay anonymous and are shown separately from named sharing reviews (`US-019`) on the same profile.)*


- **AC1** **Given** a commercial order has reached `Complete` status (receipt confirmed, 14-day post-delivery dispute window elapsed without dispute, or dispute resolved per `US-142`), **When** completion is recorded, **Then** a rating prompt is sent to both the buyer and the seller.
- **AC2** **Given** I open the rating form for a completed commercial order within 30 days of completion, **When** the form renders, **Then** it requires a 1-to-5 star rating and accepts an optional text review (up to 500 characters) and optional category tags.
- **AC3** **Given** I submit a rating and review for a commercial transaction (Decision Q4), **When** the rating is published, **Then** it contributes to the counterpart's public aggregate commercial star score and is attributed only by my role and transaction month—never revealing my personal or business name—and is displayed in a separate commercial ratings section distinct from named community sharing reviews (`US-019`).
- **AC4** **Given** I have already submitted a rating for a specific completed order, **When** I attempt to submit a second rating for the same order, **Then** the duplicate rating submission is blocked.
- **AC5** **Given** 30 days have passed since an order completed without my submitting a rating, **When** I view the rating prompt, **Then** the prompt has expired and can no longer be submitted; and if a published review is reported by a user, it is flagged for Moderator review (`US-043`).

### US-089

**Cart Expiry Reactivation** · [Source](../marketconnect_product_elaboration.md#L965)

Delivery #88 · Source: CA-029 · Stage: Iteration 8

**As a** Retailer (or buyer in any role), **I want** to reactivate an expired cart, **so that** I can resume a purchase I started earlier without losing my selections, while being made aware of any price or availability changes.


- **AC1** **Given** my cart has reached its `expiresAt` timestamp (default 7 days of inactivity per `Q24`) and transitioned to `EXPIRED` state (within the 30-day `hardExpiryAt` window per `Q24`), **When** I interact with the expired cart, **Then** I am offered a one-click reactivation option which returns the cart status to `ACTIVE` with a fresh `expiresAt` timestamp and retains my line items.
- **AC2** **Given** I trigger cart reactivation, **When** the reactivation process executes, **Then** every line item in the cart is re-validated against current unit price, current stock availability, and product-level constraints (such as MOQ or delisting).
- **AC3** **Given** the reactivation re-check detects one or more changes across my line items, **When** reactivation completes, **Then** a blocking modal (`US-050`) is presented summarising all detected changes grouped by type (price changes, stock changes, delistings) that I must acknowledge before proceeding into the cart.
- **AC4** **Given** the reactivation re-check detects zero changes to prices, stock, or listing status, **When** reactivation completes, **Then** I am taken directly into my reactivated `ACTIVE` cart in its standard state with no modal or toast interruption.
- **AC5** **Given** my cart has remained `EXPIRED` beyond the 30-day `hardExpiryAt` window, **When** I attempt to reactivate it, **Then** reactivation is refused and I am offered a one-click option to clone the items into a brand-new cart instead (`US-090`).

### US-090

**Resume from a Converted Cart** · [Source](../marketconnect_product_elaboration.md#L975)

Delivery #89 · Source: CA-030 · Stage: Iteration 8

**As a** Retailer (or buyer in any role), **I want** to easily start a new order based on a previously checked-out cart, **so that** I can reorder familiar items without rebuilding the cart from scratch.


- **AC1** **Given** a prior cart of mine is in `CONVERTED` state (having already been checked out into an order), **When** I interact with that converted cart, **Then** a modal asks whether I would like to start a new order by cloning the items from the prior cart.
- **AC2** **Given** I confirm the prompt to start a new order from the converted cart, **When** the clone operation runs, **Then** a new `ACTIVE` cart is created, each line item from the source cart is copied subject to current availability and current role-appropriate pricing, and I am navigated into the new cart for review.
- **AC3** **Given** the source `CONVERTED` cart contained one or more items that are now delisted or have insufficient available stock, **When** the clone operation completes, **Then** the new `ACTIVE` cart includes only still-available items (with quantities reduced to available stock where necessary) and a modal or banner informs me of the excluded or reduced items.
- **AC4** **Given** the start-new-order modal is displayed on a `CONVERTED` cart, **When** I decline or dismiss the offer, **Then** the modal closes and I am routed to a clean, non-disruptive surface (such as `My Orders`) rather than left stranded on the converted cart.
- **AC5** **Given** a clone operation from a `CONVERTED` cart completes, **When** I inspect my order history, **Then** the original `CONVERTED` cart and all Orders/Invoices generated from it remain completely unchanged (the clone operation is strictly read-only against the source).

### US-079

**Wholesaler Home Dashboard** · [Source](../marketconnect_product_elaboration.md#L834)

Delivery #90 · Source: US-D02 · Stage: Iteration 8

**As a** Wholesaler with a completed business profile, **I want** an operational home dashboard surfacing pending orders, low-stock alerts, affiliation requests, and monthly sales awareness metrics, **so that** I can immediately act on bottlenecks and monitor commercial performance `(inferred)`.


- **AC1** **Given** I land on my active Wholesaler Home Dashboard, **When** the Pending Orders attention panel renders, **Then** it displays the true total count of pending orders in its header, lists up to the 5 oldest pending orders showing order number, buyer name, order total, and status, and provides a "View all" link.
- **AC2** **Given** I am viewing my Wholesaler Home Dashboard, **When** the Low Stock Alerts attention panel renders, **Then** it displays the true total count of low-stock products in its header, lists up to the 5 most-depleted products showing current stock, threshold, and a direct link to edit inventory (`US-068`), and provides a "View all" link.
- **AC3** **Given** I am viewing my Wholesaler Home Dashboard (with Salesperson affiliation requests enabled per SA-9 and `US-141`), **When** the Affiliation Requests attention panel renders, **Then** it displays the true total count of pending affiliation requests in its header and lists up to the 5 newest requests with inline Approve and Decline actions.
- **AC4** **Given** I am viewing my Wholesaler Home Dashboard on a standard desktop viewport, **When** the attention zone renders, **Then** the three attention panels (Pending Orders, Low Stock Alerts, Affiliation Requests) sit side by side in three equal-width columns and are visible without vertical scrolling.
- **AC5** **Given** I am viewing my Wholesaler Home Dashboard on a mobile viewport, **When** the attention zone renders, **Then** the three attention panels stack vertically in the exact order: Pending Orders, Low Stock Alerts, Affiliation Requests.
- **AC6** **Given** I am viewing the awareness zone below the attention zone on my Wholesaler Home Dashboard, **When** the awareness widgets render, **Then** they display "Revenue This Month" with a month-over-month percentage indicator and "Top-selling products this month" (listing up to 5 products), while the third awareness widget slot remains reserved and unrendered.
- **AC7** **Given** any of the three attention panels has zero active items `(inferred)`, **When** that panel renders, **Then** it displays a clear zero-count badge and calm empty-state copy within its column rather than collapsing the three-column layout `(inferred)`.

### US-091

**Retailer Home Dashboard** · [Source](../marketconnect_product_elaboration.md#L985)

Delivery #91 · Source: US-D03 · Stage: Iteration 8

**As a** Retailer, **I want** a state-adaptive home dashboard that prioritises urgent pending actions (such as Salesperson meeting requests) or in-transit orders at the top and surfaces Suggested Wholesalers below, **so that** I can handle time-sensitive tasks immediately and discover new wholesale suppliers `(inferred)`.


- **AC1** **Given** I land on my Retailer Home Dashboard, **When** incoming Salesperson meeting requests (`US-092`) or other pending retailer action items exist, **Then** they feed directly into the state-adaptive top zone rather than rendering in a separate standalone meeting widget.
- **AC2** **Given** I have one or more pending action items, **When** the state-adaptive top zone renders, **Then** it displays the single highest-priority pending action item inline together with a `+N more pending` affordance to view the rest.
- **AC3** **Given** I have zero pending action items but have one or more wholesale orders currently in transit (`DISPATCHED`), **When** the state-adaptive top zone renders, **Then** it tracks and displays the most recent in-transit order with direct click-through to the order detail (`US-087`).
- **AC4** **Given** I have neither pending action items nor orders in transit, **When** the Retailer Home Dashboard renders, **Then** the top zone displays a concise welcome message and the discovery zone below becomes the primary visual focus.
- **AC5** **Given** the Retailer Home Dashboard renders in any state, **When** the discovery zone loads below the top zone, **Then** it displays the Suggested Wholesalers surface (including only profile-complete Wholesalers per `US-072`).
- **AC6** **Given** I view the left navigation rail on my Retailer Home Dashboard, **When** the rail renders, **Then** it contains the 4 operational entries `Browse`, `My Orders`, `Meetings`, and `My Catalogue`, with no `Cart` entry in the rail (`US-061`).

### US-140

**Salesperson Home Dashboard** · [Source](../marketconnect_product_elaboration.md#L1206)

Source: US-D04 · Stage: Iteration 8

**As a** Salesperson with a completed profile (`profileComplete=true`), **I want** an operational home dashboard and 4-entry left navigation rail surfacing today's schedule, overdue post-meeting logs, and active pipeline/territory priorities, **so that** I can manage daily field sales activity across all my affiliated Wholesalers.


- **AC1** **Given** I authenticate as a Salesperson with `emailVerified=true` and `profileComplete=true`, **When** post-login routing executes (`US-073`), **Then** I land on the active-state Salesperson Home Dashboard rather than the stub dashboard (`US-071`).
- **AC2** **Given** I am viewing my active Salesperson Home Dashboard, **When** the left navigation rail renders (`US-061`), **Then** it contains exactly 4 operational entries: `Calendar`, `Pipeline`, `Locations`, and `Catalogue` (with `Affiliations` accessible from my account menu or top-bar status).
- **AC3** **Given** I have `CONFIRMED` meetings scheduled today, meetings in `AWAITING LOG` status (`US-114`), or pending Wholesaler order queries (`US-136`), **When** the top attention zone renders, **Then** those items are surfaced ordered by urgency with direct links to prepare, log outcomes, or reply.
- **AC4** **Given** I am viewing the awareness zone below the attention zone, **When** the awareness widgets render, **Then** they display my active pipeline value by stage (filterable by affiliated Wholesaler) and my recent assisted orders awaiting Wholesaler Admin approval (`US-122`), or calm empty states if I have zero active affiliations.

### US-141

**Request, Accept, and Terminate Salesperson Affiliation** · [Source](../marketconnect_product_elaboration.md#L1215)

Stage: Iteration 8

**As a** Salesperson or Wholesaler Admin, **I want** a structured workflow to request, approve, decline, or terminate an affiliation between a Salesperson and a Wholesaler, **so that** representation rights are explicit and offboarding cleanly handles in-flight work.


- **AC1** **Given** I am a Salesperson with a completed profile, **When** I search for a profile-complete Wholesaler and submit an affiliation request (with an optional note), **Then** a `PENDING` affiliation request appears in that Wholesaler's `Affiliation Requests` attention panel (`US-079`).
- **AC2** **Given** I am a Wholesaler Admin reviewing a `PENDING` affiliation request (`US-079`), **When** I click `Approve`, **Then** the affiliation becomes `ACTIVE`, the Salesperson is notified, and the Salesperson gains scoped access to my catalogue (`US-111`), outreach (`US-112`), and assigned territories (`US-131`); whereas if I click `Decline`, the request closes and the Salesperson is notified.
- **AC3** **Given** an `ACTIVE` affiliation exists between a Wholesaler and a Salesperson, **When** either the Wholesaler Admin or the Salesperson terminates the affiliation with confirmation, **Then** catalogue, Location, and outreach access for that Wholesaler is revoked immediately (`US-111`), territory and primary Location assignments for that Wholesaler are unlinked (notifying the Wholesaler Admin to reassign), and all historical `ProductListings`, `PostMeetingLogs`, `Visits`, and `Orders` remain owned by the Wholesaler.
- **AC4** **Given** a terminated Salesperson had `PENDING` meeting requests (`US-112`) or `Pending Wholesaler Approval` orders (`US-122`) for that Wholesaler, **When** termination completes, **Then** `PENDING` meeting requests are cancelled (notifying affected Retailers) while already-submitted `Pending Wholesaler Approval` orders remain in the Wholesaler Admin's queue for decision.

### US-142

**Resolve a Commercial Order Dispute** · [Source](../marketconnect_product_elaboration.md#L818)

Stage: Iteration 8 · Decision: Q18

**As a** commercial Seller or Buyer on a `DISPUTED` order, **I want** a clear resolution workflow (with Moderator escalation if deadlocked), **so that** disputed deliveries reach a binding outcome and associated invoices are settled or adjusted accurately.


- **AC1** **Given** a Buyer raises a dispute within 14 days of `DELIVERED` (`US-078`, `US-087`, `US-109`), **When** the order enters `DISPUTED` status, **Then** the Buyer must select a dispute reason (damaged, short delivery, wrong item, non-delivery) with supporting details, the Seller is notified, and automated `OVERDUE` escalation (`US-077`) on the linked invoice is paused until resolution.
- **AC2** **Given** an order is in `DISPUTED` status, **When** the Seller proposes a resolution (full credit note, partial credit note, replacement dispatch, or dispute rejection with evidence), **Then** the Buyer is notified and can accept the resolution to close the dispute or escalate to a `Moderator`.
- **AC3** **Given** the Buyer accepts a Seller resolution (or a `Moderator` adjudicates an escalated dispute), **When** the resolution is recorded, **Then** any directed credit note (`US-143`) is automatically issued against the invoice, the order transitions to `COMPLETE` (or `CANCELLED` on full credit), invoice overdue tracking resumes on any remaining unpaid balance, and commercial rating prompts (`US-088`) are unlocked.

### US-143

**Issue a Credit Note and Process Post-Dispatch Returns** · [Source](../marketconnect_product_elaboration.md#L826)

Stage: Iteration 8

**As a** Seller (Wholesaler or Retailer), **I want** to issue a full or partial credit note against an issued invoice for returns, shortages, or dispute resolutions, **so that** VAT records, remaining invoice balances, and buyer credit usage remain legally accurate.


- **AC1** **Given** I am the issuing Seller viewing an `UNPAID`, `PARTIALLY PAID`, `OVERDUE`, or `PAID` invoice (`US-075`), **When** I issue a credit note specifying the credited line items or amount (capped at the invoice total minus prior credit notes) and a mandatory reason, **Then** a uniquely numbered Credit Note document with proportional VAT adjustment is generated, linked to the original invoice, and emailed to the Buyer.
- **AC2** **Given** a credit note is issued against an unpaid or partially paid invoice, **When** it is saved, **Then** the invoice's `remainingBalance` and the Buyer's `creditUsed` (`US-074`) decrease by the credited amount; if `remainingBalance` reaches zero, the invoice status updates to `PAID` (or `CREDITED`/`VOID` for a full pre-payment credit).
- **AC3** **Given** a credit note is issued against a `PAID` invoice (or exceeds the unpaid balance), **When** it is saved, **Then** the resulting credit balance is recorded on the Buyer's account ledger with that Seller for refund or offset against future invoices.

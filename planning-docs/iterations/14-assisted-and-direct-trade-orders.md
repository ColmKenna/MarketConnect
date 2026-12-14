# Iteration 14 — Assisted and direct trade orders

[Roadmap](README.md) · [Iteration 13](13-territories-visits-and-opportunities.md) · [Coverage](coverage.md)

**Registered trade buyers and Salespeople can submit orders for Wholesaler approval.**

13 stories · 48 acceptance criteria · L estimated effort

Requires linked Locations, visits, account terms, stock and the existing invoice and fulfilment flows. Check ordinary marketplace checkout separately from registered account approval.

## Walkthrough

1. Set up an individual credit account and use a linked Location Buyer. Compare account pricing and minimums across catalogues. Place an assisted order, assist a buyer placing their own and compare self-service and individual orders.
2. Inspect channel labels and attribution in the unified queue. Query one order and reply. Reject another with a reason and check history without an invoice. Change stock or credit before attempting approval.
3. Approve an eligible order, check simultaneous reservation and credit use, then follow invoice and fulfilment. Reconcile visit attribution, account status, team activity and Location frequency and value reports.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-122](#us-122) · Place an Order on Behalf of a Customer/Location — Should\* · L
- [ ] [US-123](#us-123) · Assist a Customer Placing Their Own Order — Should\* · M
- [ ] [US-124](#us-124) · Work Across Multiple Wholesaler Catalogues — Should\* · M
- [ ] [US-125](#us-125) · Location Buyer Browses Wholesaler Catalogue — Should\* · M
- [ ] [US-126](#us-126) · Location Buyer Places a Direct Order — Should\* · M
- [ ] [US-127](#us-127) · Individual Customer Places a Direct Order — Should\* · M
- [ ] [US-128](#us-128) · Location Buyer Views Order History and Account Status — Should\* · M
- [ ] [US-134](#us-134) · Wholesaler Admin Approves Orders (Both Channels) — Should\* · L
- [ ] [US-135](#us-135) · View Unified Order Pipeline with Channel Origin — Should\* · M
- [ ] [US-136](#us-136) · Reject or Query an Order with Reason — Should\* · M
- [ ] [US-137](#us-137) · Salesperson Activity Summary for Wholesaler Admin — Should\* · M
- [ ] [US-138](#us-138) · Location Order Frequency and Value Report — Should\* · M
- [ ] [US-146](#us-146) · Onboard Direct Individual Customer Credit Accounts — Should · S

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-126](14-assisted-and-direct-trade-orders.md#us-126) · Location Buyer Places a Direct Order | Iteration 14 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-127](14-assisted-and-direct-trade-orders.md#us-127) · Individual Customer Places a Direct Order | Iteration 14 |
| [US-075](07-marketplace-checkout.md#us-075) AC1 | [US-134](14-assisted-and-direct-trade-orders.md#us-134) · Wholesaler Admin Approves Orders (Both Channels) | Iteration 14 |
| [US-086](07-marketplace-checkout.md#us-086) AC4 | [US-126](14-assisted-and-direct-trade-orders.md#us-126) · Location Buyer Places a Direct Order | Iteration 14 |
| [US-086](07-marketplace-checkout.md#us-086) AC4 | [US-127](14-assisted-and-direct-trade-orders.md#us-127) · Individual Customer Places a Direct Order | Iteration 14 |
| [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) AC3 | [US-136](14-assisted-and-direct-trade-orders.md#us-136) · Reject or Query an Order with Reason | Iteration 14 |
| [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) AC4 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC4 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-120](13-territories-visits-and-opportunities.md#us-120) AC3 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-120](13-territories-visits-and-opportunities.md#us-120) AC3 | [US-123](14-assisted-and-direct-trade-orders.md#us-123) · Assist a Customer Placing Their Own Order | Iteration 14 |
| [US-120](13-territories-visits-and-opportunities.md#us-120) AC4 | [US-137](14-assisted-and-direct-trade-orders.md#us-137) · Salesperson Activity Summary for Wholesaler Admin | Iteration 14 |
| [US-145](13-territories-visits-and-opportunities.md#us-145) AC2 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-145](13-territories-visits-and-opportunities.md#us-145) AC2 | [US-125](14-assisted-and-direct-trade-orders.md#us-125) · Location Buyer Browses Wholesaler Catalogue | Iteration 14 |
| [US-145](13-territories-visits-and-opportunities.md#us-145) AC3 | [US-125](14-assisted-and-direct-trade-orders.md#us-125) · Location Buyer Browses Wholesaler Catalogue | Iteration 14 |
| [US-145](13-territories-visits-and-opportunities.md#us-145) AC3 | [US-126](14-assisted-and-direct-trade-orders.md#us-126) · Location Buyer Places a Direct Order | Iteration 14 |
| [US-145](13-territories-visits-and-opportunities.md#us-145) AC3 | [US-128](14-assisted-and-direct-trade-orders.md#us-128) · Location Buyer Views Order History and Account Status | Iteration 14 |
| [US-133](13-territories-visits-and-opportunities.md#us-133) AC2 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-122

**Place an Order on Behalf of a Customer/Location** · [Source](../marketconnect_product_elaboration.md#L1338)

Delivery #127 · Source: ST-009 · Stage: Iteration 14

**As a** Salesperson in the field, **I want** to build and submit an order on behalf of a customer Location from my affiliated Wholesaler's catalogue, **so that** the customer's restock order is captured immediately and routed for Wholesaler Admin approval `(inferred)`.

*(Per Decisions Q8, Q12, Q17: orders placed on behalf of a registered Location are soft-checked for stock and credit at submission and held in `Pending Wholesaler Approval`; hard stock reservation and credit consumption occur atomically upon Admin approval.)*


- **AC1** **Given** I am affiliated with multiple Wholesalers and initiate an assisted order for a Location, **When** the order flow starts, **Then** I am prompted to select which single affiliated Wholesaler's catalogue I am ordering from first (`US-124`), and I can browse products, enter quantities, and review the order exclusively from that Wholesaler's catalogue.
- **AC2** **Given** I submit an order on behalf of a Location that meets the Wholesaler's minimum order value (`US-148`) and passes soft stock/credit validation (`Q17`), **When** the submission completes (Decisions Q8, Q12), **Then** the order is created against that Wholesaler's account only with channel origin `Assisted`, attributed to me as the placing Salesperson on behalf of the Location, and placed in `Pending Wholesaler Approval` status.
- **AC3** **Given** my assisted order on behalf of a Location is submitted, **When** the order enters `Pending Wholesaler Approval`, **Then** an on-screen confirmation with the order reference is shown to me, the Location/Customer is notified that an order was placed on their behalf, and the Wholesaler Admin is notified to review and approve the order (`US-134`).
- **AC4** **Given** I submit an assisted order for a Location that is outside my primary assigned territory, **When** the order is saved, **Then** the order submits normally and is flagged as `Out of Territory` in the Wholesaler's order pipeline (`US-133`, `US-135`).
- **AC5** **Given** the Location asks for a product that is not in the selected Wholesaler's catalogue during order capture, **When** I search for the missing product, **Then** a not-in-catalogue message is shown with an option to record the item as a visit follow-up note (`US-120`).
- **AC6** **Given** the total value of the assisted order I am building is below the Wholesaler's configured minimum order value, **When** I attempt to submit the order, **Then** submission is prevented with a clear error message stating the minimum order value requirement.

### US-123

**Assist a Customer Placing Their Own Order** · [Source](../marketconnect_product_elaboration.md#L1350)

Delivery #128 · Source: ST-010 · Stage: Iteration 14

**As a** Salesperson conducting an active visit with a Customer or Location Buyer, **I want** a self-service order placed by the customer during my visit to be linked to my visit log as an assisted visit order, **so that** my field sales contribution is accurately attributed `(inferred)`.


- **AC1** **Given** I have an active visit session open for a Location (`US-120`) and the Customer/Location Buyer submits their own order during that visit, **When** the order is linked to the active visit, **Then** the order's channel origin is recorded as `Direct - Assisted Visit` and the order reference is automatically attached to my visit log.
- **AC2** **Given** an order has been submitted with channel origin `Direct - Assisted Visit`, **When** the Wholesaler Admin views the approval queue (`US-134`) or order pipeline (`US-135`), **Then** the order displays the origin `Direct - Assisted Visit` together with my name as the assisting Salesperson.
- **AC3** **Given** a Location Buyer or Customer places a direct order independently when no Salesperson visit is active (`US-126`, `US-127`), **When** the order is recorded, **Then** its channel origin is set to `Direct - Self-Service` (or `Direct - Individual Customer`) with zero Salesperson attribution.

### US-124

**Work Across Multiple Wholesaler Catalogues** · [Source](../marketconnect_product_elaboration.md#L1358)

Delivery #129 · Source: ST-011 · Stage: Iteration 14

**As a** Salesperson affiliated with multiple Wholesalers, **I want** a unified view of my Locations and visits while keeping each order strictly scoped to a single selected Wholesaler catalogue, **so that** I can represent multiple suppliers during a single customer visit without mixing catalogues on one order `(inferred)`.


- **AC1** **Given** I am affiliated with two or more Wholesalers, **When** I view my Locations list (`US-119`) and visit activity, **Then** I see a combined view across all my affiliated Wholesalers with each Location clearly labelled with its associated Wholesaler(s).
- **AC2** **Given** I start placing an assisted order (`US-122`) during a visit, **When** I initiate the order, **Then** I am prompted to select a single Wholesaler first, and only that selected Wholesaler's catalogue products are visible or addable to the order (mixing products from another Wholesaler into the same order is prevented).
- **AC3** **Given** I have just submitted an assisted order for Wholesaler A during an active customer visit, **When** the order confirmation renders, **Then** I can immediately start a second order for Wholesaler B within the same visit session.
- **AC4** **Given** I place two separate orders for Wholesaler A and Wholesaler B during the same customer visit, **When** both orders are submitted, **Then** both orders are linked to the same visit log (`US-120`) while each order routes exclusively to its respective Wholesaler's admin approval queue (`US-134`).

### US-125

**Location Buyer Browses Wholesaler Catalogue** · [Source](../marketconnect_product_elaboration.md#L1371)

Delivery #130 · Source: ST-012 · Stage: Iteration 14

**As a** Location Buyer, **I want** to browse the product catalogues of the Wholesaler(s) my Location is registered with and see my account-specific pricing, **so that** I can select restock items accurately `(inferred)`.


- **AC1** **Given** my Location is registered with one or more Wholesalers (`US-145`), **When** I open the catalogue browser, **Then** I see the products of my selected assigned Wholesaler displaying product name, description, my Location's account-specific unit price (where configured, otherwise standard role price), and unit of measure.
- **AC2** **Given** I am browsing my assigned Wholesaler's catalogue, **When** I enter a search keyword or select a category filter, **Then** the catalogue filters to matching products from that Wholesaler.
- **AC3** **Given** my Location is registered with more than one Wholesaler, **When** I use the Wholesaler catalogue switcher, **Then** I can toggle cleanly between each assigned Wholesaler's catalogue, and products from two different Wholesalers can never be mixed into a single direct channel order.
- **AC4** **Given** a product in my assigned Wholesaler's catalogue is currently out of stock or unavailable, **When** the catalogue renders, **Then** the product is either hidden or clearly labelled `Unavailable` and cannot be added to my order.

### US-126

**Location Buyer Places a Direct Order** · [Source](../marketconnect_product_elaboration.md#L1380)

Delivery #131 · Source: ST-013 · Stage: Iteration 14

**As a** Location Buyer, **I want** to submit a direct self-service order on account to my assigned Wholesaler, **so that** my Location can replenish stock subject to Wholesaler Admin approval `(inferred)`.

*(Per Decisions Q8, Q12, Q17: soft-validated at submission; stock reserved and credit consumed upon Wholesaler Admin approval.)*


- **AC1** **Given** I have selected available products from my assigned Wholesaler's catalogue (`US-125`) meeting the Wholesaler's minimum order value (`US-148`) and passing soft stock/credit validation (`Q17`), **When** I submit the order (Decisions Q8, Q12), **Then** the order is created with channel origin `Direct - Self-Service`, payment method `Pay on Account`, and status `Pending Wholesaler Approval`, an on-screen confirmation with the order reference is displayed, and the Wholesaler Admin is notified for approval (`US-134`).
- **AC2** **Given** my direct order is in `Pending Wholesaler Approval`, **When** the Wholesaler Admin approves the order (`US-134`), **Then** I receive an approval notification, my Location's account status reflects the new credit usage, and the order transitions to `PLACED` (triggering invoice generation per `US-075`).
- **AC3** **Given** my direct order is in `Pending Wholesaler Approval`, **When** the Wholesaler Admin rejects the order with a mandatory reason (`US-134`, `US-136`), **Then** the order status updates to `Rejected`, I receive a rejection notification containing the reason, and the rejection reason remains viewable in my order history (`US-128`).
- **AC4** **Given** the order total I am attempting to submit is below the Wholesaler's minimum order value, **When** I attempt to submit the order, **Then** submission is prevented with a validation message stating the minimum order value.
- **AC5** **Given** my Location has a primary Salesperson assigned (`US-132`), **When** my `Direct - Self-Service` order is submitted, **Then** the primary Salesperson can view the direct order in my Location's order history (`US-121`).

### US-127

**Individual Customer Places a Direct Order** · [Source](../marketconnect_product_elaboration.md#L1391)

Delivery #132 · Source: ST-014 · Stage: Iteration 14

**As a** Customer (holding a direct registered Individual Customer account with a Wholesaler via `US-146`), **I want** to browse the catalogue scoped to my account and place a direct order on account, **so that** I can order directly from the Wholesaler subject to their approval `(inferred)`.

*(Per Decisions Q8, Q12, Q17: direct orders from a Wholesaler's registered Individual Customer require Wholesaler Admin approval; general marketplace Customers use standard checkout `US-086` / `CT-002`.)*


- **AC1** **Given** I hold a registered Individual Customer credit account with a Wholesaler (`US-146`), **When** I open their direct ordering portal, **Then** the catalogue is displayed scoped to my account and pricing.
- **AC2** **Given** I submit a direct order from my Individual Customer account passing soft stock/credit validation (`Q17`), **When** the order is saved (Decisions Q8, Q12), **Then** the order is created with channel origin `Direct - Individual Customer`, payment method `Pay on Account`, and status `Pending Wholesaler Approval`, with zero Salesperson attribution.
- **AC3** **Given** I have submitted my `Direct - Individual Customer` order, **When** the submission completes, **Then** I receive an order reference and confirmation notification, and the Wholesaler Admin sees the order in the approval queue with origin `Direct - Individual Customer` (`US-134`).
- **AC4** **Given** my `Direct - Individual Customer` order is reviewed by the Wholesaler Admin (`US-134`), **When** the Admin approves the order, **Then** I am notified and the order is confirmed (`PLACED`); whereas if the Admin rejects the order, I am notified with the mandatory rejection reason.

### US-128

**Location Buyer Views Order History and Account Status** · [Source](../marketconnect_product_elaboration.md#L1401)

Delivery #133 · Source: ST-015 · Stage: Iteration 14

**As a** Location Buyer, **I want** to view my Location's complete order history and current credit account status, **so that** I can track pending approvals, past deliveries, and available credit before ordering `(inferred)`.


- **AC1** **Given** I navigate to `My Orders` as a Location Buyer, **When** the order list loads, **Then** it displays all orders for my Location showing order date, order reference, channel origin (`Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`), current status, and order total, and supports filtering by order status or date range.
- **AC2** **Given** I select an order from `My Orders`, **When** the order detail view opens, **Then** it displays the full line items, quantities, unit prices, order total, and any rejection reason or query messages (`US-136`).
- **AC3** **Given** I navigate to my `Account Status` view, **When** the page loads, **Then** it displays my Location's configured credit limit, credit currently used, remaining available credit, and a summary of outstanding unpaid orders/invoices.

### US-134

**Wholesaler Admin Approves Orders (Both Channels)** · [Source](../marketconnect_product_elaboration.md#L1477)

Delivery #134 · Source: ST-016 · Stage: Iteration 14

**As a** Wholesaler (Wholesaler Admin), **I want** a unified approval queue to approve, reject, or query pending orders from both Assisted and Direct account channels, **so that** credit-account orders are vetted before becoming binding invoiced orders `(inferred)`.

*(Per Decisions Q8, Q17: approving an order re-validates stock and credit, atomically reserves `quantityReserved` and consumes `creditUsed`, transitions the order to `PLACED`, and triggers invoice generation via `US-075` and fulfilment via `US-078`; a rejected order is never invoiced.)*


- **AC1** **Given** assisted orders (`US-122`) and direct account orders (`US-126`, `US-127`) have been submitted to my Wholesaler account, **When** I open the Order Approval Queue, **Then** all `Pending Wholesaler Approval` (and `Pending - Queried`) orders from both channels appear in one unified list displaying order reference, customer/Location, channel origin label, attributed Salesperson (where applicable), order total, and date, with filters for origin, Salesperson, Location, and date range.
- **AC2** **Given** I review a pending order in the approval queue and click `Approve` (Decisions Q8, Q17), **When** stock and credit re-validation succeed, **Then** `quantityReserved` is reserved and `creditUsed` is updated atomically, the order status updates to `Approved` / `PLACED`, invoice generation (`US-075`) and fulfilment (`US-078`) are triggered, the Customer/Location is notified of approval, and the placing/assisting Salesperson is also notified if the order was `Assisted` or `Direct - Assisted Visit`; if stock or credit is insufficient at approval time, approval is blocked with a clear reason so I can query or reject the order.
- **AC3** **Given** I review a pending order in the approval queue and choose to `Reject` it with a mandatory reason (`US-136`), **When** the rejection is saved, **Then** the order status updates to `Rejected` (never generating an invoice), the Customer/Location is notified with the rejection reason, and the associated Salesperson is notified where applicable.
- **AC4** **Given** I need clarification before deciding on a pending order, **When** I submit a `Query` message on the order (`US-136`), **Then** my message is sent to the Customer/Location and (where applicable) the Salesperson, and the order status transitions to `Pending - Queried` until a final approval or rejection decision is made.

### US-135

**View Unified Order Pipeline with Channel Origin** · [Source](../marketconnect_product_elaboration.md#L1487)

Delivery #135 · Source: ST-017 · Stage: Iteration 14

**As a** Wholesaler (Wholesaler Admin), **I want** a unified order pipeline view showing every order with its standardized channel origin label, **so that** I can track volume across self-service, salesperson-assisted, and individual customer channels `(inferred)`.


- **AC1** **Given** I open the Unified Order Pipeline view, **When** the table renders, **Then** all orders for my Wholesaler are listed showing order reference, buying party (Location/Customer/Retailer), standardized channel origin label, attributed Salesperson, current status, total value, and order date.
- **AC2** **Given** any order is displayed in the pipeline or anywhere across the platform, **When** its channel origin label is rendered, **Then** it uses strictly one of the four standardized origin labels consistently: `Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`, or `Direct - Individual Customer` (alongside standard marketplace orders where applicable).
- **AC3** **Given** I am viewing the Unified Order Pipeline, **When** I apply the origin filter or trigger an export, **Then** I can filter the pipeline by channel origin type and export all visible columns for the filtered dataset to a structured export file.

### US-136

**Reject or Query an Order with Reason** · [Source](../marketconnect_product_elaboration.md#L1495)

Delivery #136 · Source: ST-018 · Stage: Iteration 14

**As a** Wholesaler (Wholesaler Admin), **I want** mandatory rejection reasons and two-way query threads on pending channel orders, **so that** customers and salespeople understand why an order was held or declined and can resolve questions before rejection `(inferred)`.


- **AC1** **Given** I am rejecting a pending order in the approval queue (`US-134`), **When** I attempt to confirm the rejection without entering a rejection reason, **Then** the rejection is blocked with a validation error requiring a reason.
- **AC2** **Given** I confirm an order rejection with a valid reason, **When** the Customer/Location or the associated Salesperson views the order in their order history (`US-121`, `US-128`), **Then** the rejection reason is displayed alongside the `Rejected` status.
- **AC3** **Given** I have raised a query on a pending order (`US-134`) placing it in `Pending - Queried` status, **When** the Customer/Location or Salesperson submits a reply to the query, **Then** the reply is captured in the order's query thread, visible to all parties on the order, and sends a notification to me as Wholesaler Admin while the order remains in `Pending - Queried` status.
- **AC4** **Given** an order is in `Pending - Queried` status after a query exchange, **When** I subsequently approve or reject the order, **Then** the order status updates to `Approved`/`PLACED` or `Rejected` and all parties on the order are notified.

### US-137

**Salesperson Activity Summary for Wholesaler Admin** · [Source](../marketconnect_product_elaboration.md#L1504)

Delivery #137 · Source: ST-019 · Stage: Iteration 14

**As a** Wholesaler (Wholesaler Admin), **I want** a side-by-side summary comparing my affiliated Salespeople across visits, assisted orders, order value, unique Locations visited, and out-of-territory activity, **so that** I can evaluate field sales productivity over any date range `(inferred)`.


- **AC1** **Given** I open the Salesperson Activity Summary report and select a date range, **When** the summary table renders, **Then** all Salespeople affiliated with my Wholesaler are compared side by side showing total visits logged, assisted orders placed, total assisted order value, count of unique Locations visited, and out-of-territory (`OOT`) visit/order count for that period.
- **AC2** **Given** I change the selected date range filter on the Salesperson Activity Summary, **When** the filter applies, **Then** all per-Salesperson metrics recalculate and update immediately for the new period.
- **AC3** **Given** I click on a specific Salesperson row in the summary table, **When** the drill-down view opens, **Then** I am taken directly into that Salesperson's chronological visit log (`US-120`) for my Wholesaler.

### US-138

**Location Order Frequency and Value Report** · [Source](../marketconnect_product_elaboration.md#L1512)

Delivery #138 · Source: ST-020 · Stage: Iteration 14

**As a** Wholesaler (Wholesaler Admin), **I want** a report analysing order frequency, total order value, last order date, and channel breakdown per customer Location, **so that** I can identify top accounts and re-engage Locations that have not ordered recently `(inferred)`.


- **AC1** **Given** I open the Location Order Frequency and Value Report, **When** the report table loads, **Then** it lists all customer Locations registered with my Wholesaler showing Location name, county, primary assigned Salesperson, total order count, total order value, last order date, and a breakdown of orders by channel origin (`Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`).
- **AC2** **Given** I want to identify inactive accounts, **When** I activate the "No order in the last 30 days" filter, **Then** the table filters to show only Locations whose last order date is more than 30 days ago (or that have never ordered).
- **AC3** **Given** I am viewing the Location Order Frequency and Value Report, **When** I sort by total order value or trigger an export, **Then** the table sorts by total order value descending and can be exported in full as a structured export file.

### US-146

**Onboard Direct Individual Customer Credit Accounts** · [Source](../marketconnect_product_elaboration.md#L1422)

Stage: Iteration 14

**As a** Wholesaler Admin, **I want** to approve or register an Individual `Customer` for a direct trade account with my business, **so that** authorised individual accounts can place `Direct - Individual Customer` orders on account (`US-127`).


- **AC1** **Given** I am a Wholesaler Admin managing direct accounts, **When** I invite an email address (or approve an existing `Customer` account) as a registered `Direct - Individual Customer` and configure their credit limit and payment terms (`US-074`), **Then** that Customer gains access to my direct ordering portal (`US-127`) with any configured account-specific pricing.
- **AC2** **Given** I revoke or place `On Hold` a registered `Direct - Individual Customer` account (`US-074`), **When** the status updates, **Then** the Customer can no longer submit `Direct - Individual Customer` orders to my Wholesaler account while retaining read access to their order and invoice history.

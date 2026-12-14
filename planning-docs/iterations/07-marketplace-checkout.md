# Iteration 7 — Marketplace checkout

[Roadmap](README.md) · [Iteration 6](06-discovery-and-seller-onboarding.md) · [Iteration 8](08-fulfilment-settlement-and-seller-teams.md) · [Coverage](coverage.md)

**A buyer can place a multi-seller order and receive separate seller invoices.**

8 stories · 40 acceptance criteria · XL estimated effort

Requires catalogue, shipping, stock, role pricing and provider payment. Configure terms before checkout. Verify the guest link through delivery and disputes in 8.

## Walkthrough

1. Set seller credit terms. Put products from two sellers in one cart. Check subtotals, shipping, changed prices, delivery address and the grand total before placing the order.
2. Verify one placed order and VAT invoice per seller, reserved units and buyer history. Repeat as a Guest at Customer prices with inline address, email and upfront payment. Follow the secure link to paid documents.
3. Delist a line, reduce its stock or exceed one credit limit in separate runs. Check recovery and absence of partial placement. The credit case is inferred. Check that acknowledgements, persistent line changes and blocking errors use the specified feedback patterns.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-085](#us-085) · Add Products to Cart — Must\* · M
- [ ] [US-074](#us-074) · Seller Configures Credit Terms and Limits — Must\* · L
- [ ] [US-086](#us-086) · Place an Order via Invoice Checkout — Must\* · L
- [ ] [US-075](#us-075) · Invoice Generation and Delivery — Must\* · L
- [ ] [US-087](#us-087) · View Order History and Status — Must\* · M
- [ ] [US-004](#us-004) · Inline Address Capture during Checkout — Should\* · L
- [ ] [US-050](#us-050) · Checkout Communication Taxonomy — Should\* · M
- [ ] [US-144](#us-144) · Guest Buyer Checkout Payment and Order Access — Should · M

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC1 | [US-086](07-marketplace-checkout.md#us-086) · Place an Order via Invoice Checkout | Iteration 7 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC2 | [US-086](07-marketplace-checkout.md#us-086) · Place an Order via Invoice Checkout | Iteration 7 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-144](07-marketplace-checkout.md#us-144) AC3 | [US-078](08-fulfilment-settlement-and-seller-teams.md#us-078) · Seller Manages Order Fulfilment | Iteration 8 |
| [US-144](07-marketplace-checkout.md#us-144) AC3 | [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) · Resolve a Commercial Order Dispute | Iteration 8 |
| [US-075](07-marketplace-checkout.md#us-075) AC1 | [US-134](14-assisted-and-direct-trade-orders.md#us-134) · Wholesaler Admin Approves Orders (Both Channels) | Iteration 14 |
| [US-075](07-marketplace-checkout.md#us-075) AC4 | [US-143](08-fulfilment-settlement-and-seller-teams.md#us-143) · Issue a Credit Note and Process Post-Dispatch Returns | Iteration 8 |
| [US-075](07-marketplace-checkout.md#us-075) AC4 | [US-076](08-fulfilment-settlement-and-seller-teams.md#us-076) · Record Payment Against an Invoice | Iteration 8 |
| [US-086](07-marketplace-checkout.md#us-086) AC4 | [US-126](14-assisted-and-direct-trade-orders.md#us-126) · Location Buyer Places a Direct Order | Iteration 14 |
| [US-086](07-marketplace-checkout.md#us-086) AC4 | [US-127](14-assisted-and-direct-trade-orders.md#us-127) · Individual Customer Places a Direct Order | Iteration 14 |
| [US-087](07-marketplace-checkout.md#us-087) AC2 | [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) · Resolve a Commercial Order Dispute | Iteration 8 |
| [US-087](07-marketplace-checkout.md#us-087) AC5 | [US-078](08-fulfilment-settlement-and-seller-teams.md#us-078) · Seller Manages Order Fulfilment | Iteration 8 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-085

**Add Products to Cart** · [Source](../marketconnect_product_elaboration.md#L920)

Delivery #76 · Source: CT-001 · Stage: Iteration 7

**As a** Retailer (or Wholesaler, Salesperson, or Customer acting as a buyer), **I want** to add products to a cart and review my selections before ordering, **so that** I can consolidate items before committing.

*(Amended by Decision Q13: a single cart and checkout may span multiple sellers, grouped by seller with a subtotal for each.)*


- **AC1** **Given** I am on a product detail page (`US-084`), **When** I enter a quantity meeting or exceeding the product's minimum order quantity (MOQ) and click `Add to Cart`, **Then** the item is added to my active role's cart; whereas if I enter a quantity below the MOQ, the action is rejected with an inline error.
- **AC2** **Given** I have added products from one or more sellers to my cart, **When** I view my cart, **Then** items are grouped by seller and each line item displays product details, an editable quantity field, my role-appropriate unit price (automatically recalculating volume tier discounts as quantity changes), line total, per-seller subtotal, and that seller's configured payment terms (`US-074`).
- **AC3** **Given** my cart contains items from multiple sellers (Decision Q13), **When** I proceed to checkout, **Then** the cart supports multi-seller checkout in a single submission rather than restricting me to one seller at a time.
- **AC4** **Given** an item already in my cart subsequently goes Out of Stock or is deactivated/delisted by the seller, **When** I view my cart, **Then** the affected line item is visually flagged with an inline marker (`US-050`) and excluded from the payable cart subtotals.

### US-074

**Seller Configures Credit Terms and Limits** · [Source](../marketconnect_product_elaboration.md#L765)

Delivery #77 · Source: CT-004 · Stage: Iteration 7

**As a** Wholesaler (or Seller offering credit accounts), **I want** to configure payment terms and credit limits for the buyers I trade with, **so that** I can manage credit exposure and set clear payment expectations.


- **AC1** **Given** I navigate to my Payment & Credit Settings as a Seller, **When** I configure default credit settings, **Then** I can set a default payment term (`Due on Receipt`, `Net 7`, `Net 14`, `Net 30`, or `Net 60`) and an optional default credit limit.
- **AC2** **Given** I select a specific buyer account I trade with, **When** I configure buyer-specific overrides, **Then** I can set a custom payment term, an individual credit limit, and an account status (`Active`, `On Hold`, or `Blocked`) for that buyer.
- **AC3** **Given** I have set a buyer's account status to `On Hold`, **When** that buyer attempts to place a new order with me, **Then** the order is blocked and the buyer sees a message instructing them to contact the seller.
- **AC4** **Given** I have set a buyer's account status to `Blocked`, **When** that buyer searches or browses the marketplace, **Then** all of my product listings are hidden from that buyer entirely.
- **AC5** **Given** I view my buyers list in Payment & Credit Settings, **When** the list loads, **Then** I can see the outstanding balance, unpaid invoice count, and oldest unpaid invoice date for each buyer.
- **AC6** **Given** I have not configured custom default payment terms, **When** an order is placed with me, **Then** the platform default of `Net 30` applies, and any subsequent changes I make to credit limits apply prospectively only to future orders.

### US-086

**Place an Order via Invoice Checkout** · [Source](../marketconnect_product_elaboration.md#L930)

Delivery #78 · Source: CT-002 · Stage: Iteration 7

**As a** Retailer (or buyer in any role), **I want** to confirm my order details, delivery address, and payment terms through a checkout process, **so that** a formal order is placed and an invoice is triggered.

*(Amended by Decisions Q8, Q12, Q13, Q15, Q22 and the `US-026` amendment criteria AC-026-12 through AC-026-16.)*


- **AC1** **Given** I navigate to checkout from my cart, **When** the checkout screen renders, **Then** it displays an itemised summary grouped by seller (with per-seller subheading, per-seller subtotal, and per-seller shipping per `US-148` plus a single grand total per AC-026-14), my pre-filled editable delivery address (or inline capture trigger per `US-004`), an optional requested delivery date, each seller's payment terms with calculated invoice due date (or upfront payment for Guest Buyers per `US-144`), and an optional buyer order reference.
- **AC2** **Given** my cart contains zero actionable items (AC-026-13), **When** the cart or checkout view renders, **Then** the `Place Order` button is rendered in a disabled state and cannot be triggered.
- **AC3** **Given** a cart item's current unit price at checkout differs from the price at which it was originally added to the cart (AC-026-12), **When** the cart or checkout renders, **Then** a durable inline price-change indicator is displayed directly beneath the affected line item showing the new unit price, persisting until I place the order or modify the cart.
- **AC4** **Given** all items are in stock, deliverable to my address (`US-148`), and within my available credit limits for each seller, **When** I click `Place Order` (Decision Q13, Q8, Q12), **Then** one `PLACED` order is created per seller (never held for admin approval unless placed via the registered Location/Customer direct channel in `US-126`/`US-127`), inventory (`quantityReserved`) is reserved for each item, each seller is notified, and one invoice per seller is automatically generated (`US-075`).
- **AC5** **Given** my order total for any seller in the checkout submission exceeds my available credit limit with that seller (`US-074`), **When** I attempt to place the order (Decision Q13 `(inferred)`), **Then** the entire submission is blocked with a specific error naming the seller whose credit limit was exceeded and no orders are created.
- **AC6** **Given** my cart contains a product that has been delisted by its seller (AC-026-15), **When** I attempt to press `Place Order`, **Then** the submission is rejected with a blocking modal naming the delisted product, communicating its permanent unavailability, and offering a recovery action that returns me to the cart with the delisted item removed.
- **AC7** **Given** any line item in my cart has a requested quantity exceeding the seller's currently available stock (AC-026-16 / BR-026-005), **When** I attempt to press `Place Order`, **Then** no orders or invoices are created (all-or-nothing), and a blocking modal names the product, requested quantity, and available quantity with a recovery action that returns me to the cart with that line item's quantity reduced to the available amount rather than removed.
- **AC8** **Given** an order is facilitated by a Salesperson on behalf of a Retailer, **When** the order is placed, **Then** the order and invoice are recorded under the Retailer's account with the Salesperson recorded as the facilitator.

### US-075

**Invoice Generation and Delivery** · [Source](../marketconnect_product_elaboration.md#L776)

Delivery #79 · Source: CT-003 · Stage: Iteration 7

**As a** Wholesaler (or Seller), **I want** the platform to automatically generate a formatted invoice when an order is placed, **so that** my buyer receives an accurate invoice without manual effort.

*(Amended by Decision Q13: one invoice is generated per seller for a multi-seller checkout submission. Amended by Decision Q21: supports per-product VAT rates and optional buyer VAT numbers for non-VAT-registered Customers.)*


- **AC1** **Given** an order transitions to `PLACED` status (either directly at checkout per `US-086`/`US-144` or upon Wholesaler Admin approval per `US-134`), **When** invoice generation triggers, **Then** one formatted invoice per seller is automatically generated containing a unique invoice number, invoice date, calculated due date, seller details (including seller VAT number), buyer details (including `buyerVatNumber` where registered), itemised line table with per-line VAT rates, subtotal, VAT amount, grand total, buyer order reference, payment instructions, and an initial status of `UNPAID` (or `PAID` for upfront-paid Guest/Buying Group orders).
- **AC2** **Given** an invoice has been automatically generated for a `PLACED` order, **When** delivery executes, **Then** the invoice is emailed as a downloadable document to the buyer and made accessible in both the buyer's and seller's dashboards (or via the Guest tracking link per `US-144`).
- **AC3** **Given** VAT is calculated on an invoice (`Q21`), **When** the line items and totals are computed, **Then** VAT is applied at each product's configured `vatRate` (defaulting to 23% for Ireland).
- **AC4** **Given** an invoice has been issued, **When** the seller issues a credit note (`US-143`) against the invoice or records full payment (`US-076`), **Then** the credit note is recorded against the invoice, and upon full payment a remittance confirmation document is automatically generated and emailed to the buyer.

### US-087

**View Order History and Status** · [Source](../marketconnect_product_elaboration.md#L944)

Delivery #80 · Source: CT-007 · Stage: Iteration 7

**As a** Retailer (acting as buyer or seller, or any buyer/seller role), **I want** to view a complete history of all orders placed or received with current status and invoice access, **so that** I can track fulfilment and manage outstanding payments.


- **AC1** **Given** I navigate to `My Orders` as a buyer, **When** the page loads, **Then** it displays a paginated list (25 orders per page) showing each order's ID, order date, seller name, total value, order fulfilment status, invoice status, and a direct invoice download link.
- **AC2** **Given** I open the order detail view for one of my orders, **When** the detail page loads, **Then** it displays the full itemised line summary, delivery details, fulfilment timeline, invoice and payment history, and—if the order is in `DELIVERED` status and within 14 days of delivery—an active `Raise a Dispute` action (`US-142`).
- **AC3** **Given** I navigate to `Orders Received` as a seller, **When** the page loads, **Then** it lists all received orders showing buyer name, order total, fulfilment status, invoice status, and days until due (or days overdue).
- **AC4** **Given** I am viewing either `My Orders` or `Orders Received`, **When** I apply search or filter controls, **Then** I can filter the list by date range, counterparty (buyer or seller) name, order status, and invoice status.
- **AC5** **Given** an order has been cancelled prior to dispatch (`US-078`), **When** I view that order in history or detail, **Then** it displays the `CANCELLED` order status, the mandatory cancellation reason, and a `VOID` invoice status.

### US-004

**Inline Address Capture during Checkout** · [Source](../marketconnect_product_elaboration.md#L60)

Delivery #81 · Source: CA-031 · Stage: Iteration 7

**As a** Guest Buyer (or registered buyer without a saved delivery address on file) placing an order, **I want** to provide a delivery address inline during checkout when none is on file, **so that** I can complete my order without leaving the checkout flow.


- **AC1** **Given** the buyer is on the checkout page with no delivery address associated with the cart, **When** the buyer presses Place Order, **Then** a modal is presented requesting the delivery address inline and the order is not submitted until a valid address is provided.
- **AC2** **Given** the buyer has provided a valid address in the inline modal, **When** they confirm the address, **Then** the address is associated with the cart and the order placement flow resumes automatically without requiring a second Place Order press.
- **AC3** **Given** the buyer is registered (not a guest), **When** the inline address modal renders, **Then** a "Save as my default address" option is presented.
- **AC4** **Given** the buyer is a Guest Buyer, **When** the inline address modal renders, **Then** no "Save as my default address" option is shown and the address applies to this order only.
- **AC5** **Given** the inline address modal is open, **When** the buyer cancels the modal, **Then** the modal closes, no address is associated, the order is not submitted, and the buyer remains on the checkout page.
- **AC6** **Given** the buyer is entering an address inline, **When** they submit the address form, **Then** the validation rules match those defined in the standard address management flow.

### US-050

**Checkout Communication Taxonomy** · [Source](../marketconnect_product_elaboration.md#L482)

Delivery #82 · Source: CA-032 · Stage: Iteration 7

**As an** Administrator (Product / Platform Governance), **I want** a consistent communication taxonomy enforced across checkout and cart flows, **so that** buyers learn the meaning of each feedback type once and rely on it everywhere.


- **AC1** **Given** a system action completes during cart or checkout operations, **When** a toast notification is displayed, **Then** it is used strictly for transient acknowledgement and never carries the sole copy of important information—any important detail is simultaneously present on a durable surface.
- **AC2** **Given** a per-item state or change occurs in the cart or checkout (such as a unit price change, quantity reduction, or delisted-product flag), **When** feedback is rendered, **Then** an inline marker attached directly to the affected line item is displayed and persists until the underlying state changes.
- **AC3** **Given** a blocking error, a bundle of changes requiring deliberate review, or an inline capture flow occurs, **When** feedback is rendered, **Then** a modal is presented that requires the buyer to engage and act before continuing.
- **AC4** **Given** any specific change type (such as a price change) occurs anywhere across cart and checkout flows, **When** the platform communicates that change, **Then** it uses one and only one of the three patterns (toast, inline marker, or modal) consistently across every surface.

### US-144

**Guest Buyer Checkout Payment and Order Access** · [Source](../marketconnect_product_elaboration.md#L71)

Stage: Iteration 7 · Decision: Q15

**As a** Guest Buyer completing a single-order checkout (`US-004`), **I want** to complete payment without a credit account and receive order/invoice tracking via email, **so that** I can buy once without registering while sellers take zero unverified credit risk.


- **AC1** **Given** I am an unauthenticated Guest Buyer browsing the catalogue and checkout, **When** unit prices are displayed, **Then** I see standard `Customer`-role pricing (`US-064`) and cannot place orders on `Net` credit terms (`US-074`).
- **AC2** **Given** I am on the checkout page as a Guest Buyer, **When** I provide my inline delivery address (`US-004`), email address, and complete upfront payment via the Payment Provider, **Then** one `PLACED` order and `PAID` receipt/invoice per seller are generated (`US-075`).
- **AC3** **Given** my Guest Buyer order is placed, **When** confirmation is emailed to my provided email address, **Then** the email contains a secure, time-limited order tracking link allowing me to view fulfilment status (`US-078`), download my invoice, or raise a 14-day delivery dispute (`US-142`) without creating an account.

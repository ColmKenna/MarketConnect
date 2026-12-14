# Iteration 11 — Group decisions and delivery

[Roadmap](README.md) · [Iteration 10](10-buying-groups-and-seller-offers.md) · [Iteration 12](12-retailer-meetings-and-outreach.md) · [Coverage](coverage.md)

**Members can choose an offer, settle individually and receive a consolidated purchase.**

5 stories · 24 acceptance criteria · L estimated effort

Requires group offers, provider payments, invoicing, fulfilment and disputes. Confirm committed volume and settlement before sending the consolidated order.

## Walkthrough

1. Find a suggested group and compare offers. Test a tied vote and the lower-price rule, a single offer with a 48-hour decision window and no offers.
2. Run the five-day commitment window. Exclude a non-responder and check the options if volume drops. Settle each commitment upfront or via a Due on Receipt invoice before release.
3. Check each member sees only their own invoice. Follow the consolidated manifest, delivery tracking and a dispute for just one portion. Record payments individually and check completion and ratings.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-106](#us-106) · Platform-Suggested Group Matching — Should\* · M
- [ ] [US-107](#us-107) · Group Members Review and Vote on Seller Offers — Should\* · M
- [ ] [US-108](#us-108) · Confirm Individual Commitment — Should\* · L
- [ ] [US-109](#us-109) · Group Order Fulfilment Coordination — Should\* · L
- [ ] [US-110](#us-110) · Group Purchase Invoice Integration — Should\* · L

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) AC1 | [US-109](11-group-decisions-and-delivery.md#us-109) · Group Order Fulfilment Coordination | Iteration 11 |
| [US-080](10-buying-groups-and-seller-offers.md#us-080) AC3 | [US-107](11-group-decisions-and-delivery.md#us-107) · Group Members Review and Vote on Seller Offers | Iteration 11 |
| [US-100](09-customer-home-and-local-news.md#us-100) AC4 | [US-106](11-group-decisions-and-delivery.md#us-106) · Platform-Suggested Group Matching | Iteration 11 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-106

**Platform-Suggested Group Matching** · [Source](../marketconnect_product_elaboration.md#L1152)

Delivery #106 · Source: GP-003 · Stage: Iteration 11

**As a** Customer, **I want** to receive platform suggestions for relevant buying groups, **so that** I can discover and join groups without needing a direct invitation link.


- **AC1** **Given** I have interacted with at least 3 products or categories and I browse or purchase in a category that has active `FORMING` buying groups, **When** my discovery or dashboard surface renders, **Then** up to 5 matching `FORMING` buying groups are suggested to me along with a plain-English match reason for each.
- **AC2** **Given** multiple Customers share aligned product/category browsing interests in an area where no active `FORMING` buying group yet exists, **When** the matching engine evaluates my discovery surface, **Then** a one-click prompt is displayed inviting me to initiate a new buying group for that interest.
- **AC3** **Given** a suggested buying group is displayed to me, **When** I dismiss the suggestion, **Then** that buying group is permanently excluded from my future group suggestions.
- **AC4** **Given** I am a newly registered Customer who has interacted with fewer than 3 products or categories, **When** my discovery surfaces render, **Then** personalised group-matching suggestions are not displayed until I reach the 3-interaction threshold.
- **AC5** **Given** a buying group is currently included in my active suggestions list, **When** that group transitions out of `FORMING` status (to `NEGOTIATING`, `EXPIRED`, or `DISSOLVED`), **Then** the suggestion is automatically removed from my suggestions list.

### US-107

**Group Members Review and Vote on Seller Offers** · [Source](../marketconnect_product_elaboration.md#L1162)

Delivery #107 · Source: GP-007 · Stage: Iteration 11

**As a** Customer (buying group member in `NEGOTIATING` status), **I want** to review all seller offers and vote for my preferred option, **so that** the group collectively selects the best deal.


- **AC1** **Given** my buying group is in `NEGOTIATING` status and has received two or more seller offers (`US-080`), **When** I open the offer comparison view, **Then** a side-by-side comparison table displays each offer's seller name/rating, unit price, estimated individual cost, minimum/maximum quantity constraints, delivery timeline, and an indicator of whether it meets the group's target price.
- **AC2** **Given** voting is open on multiple seller offers, **When** I cast or change my vote prior to the voting deadline, **Then** my vote is recorded and the group initiator can view the live vote tally.
- **AC3** **Given** two or more seller offers are being voted on and the voting deadline is reached, **When** the tally is finalised, **Then** the offer with the highest number of votes is selected as the winning offer, with any tie automatically broken in favour of the offer with the lowest unit price (a rule disclosed to all members before voting closes).
- **AC4** **Given** a buying group receives exactly one seller offer by the seller response deadline, **When** offer review opens, **Then** competitive multi-offer voting is bypassed and each member is given a 48-hour individual accept/reject window.
- **AC5** **Given** zero seller offers have been received or accepted when the deadline passes, **When** the deadline check runs, **Then** the group is prompted to extend the deadline, adjust the target price, or dissolve the group (`US-104`).

### US-108

**Confirm Individual Commitment** · [Source](../marketconnect_product_elaboration.md#L1172)

Delivery #108 · Source: GP-008 · Stage: Iteration 11

**As a** Customer (buying group member in `COMMITTED` status), **I want** to confirm my individual order quantity and delivery address, **so that** the collective order can be finalised.

*(Amended per Decision Q20: consumer Buying Group members complete upfront payment via the Payment Provider or settle a `Due on Receipt` invoice before the consolidated order is released.)*


- **AC1** **Given** a winning seller offer has been selected (`US-107`) and the buying group transitions to `COMMITTED` status, **When** I open the commitment panel, **Then** it displays the accepted offer details, my pre-filled individual quantity, my individual total cost, my delivery address selection, and a 5-day commitment countdown timer.
- **AC2** **Given** the 5-day commitment window is open, **When** I confirm my individual quantity, delivery address, and upfront payment via the Payment Provider (or `Due on Receipt` settlement per `Q20`), **Then** my binding commitment is recorded and my individual invoice (`US-110`) is generated.
- **AC3** **Given** a buying group member fails to confirm and settle their individual commitment before the 5-day countdown expires, **When** the deadline passes, **Then** that member is automatically excluded from the group order and forfeits their place.
- **AC4** **Given** one or more members fail to confirm by the 5-day deadline and their exclusion reduces the group's combined committed quantity below the winning seller's minimum order quantity (MOQ), **When** the shortfall is detected at the deadline, **Then** both the remaining committed group members and the winning seller are notified and presented with options to honour the offer at the lower volume, renegotiate terms, or withdraw without penalty (with full refund of any upfront payment).

### US-109

**Group Order Fulfilment Coordination** · [Source](../marketconnect_product_elaboration.md#L1182)

Delivery #109 · Source: GP-009 · Stage: Iteration 11

**As a** Customer (committed buying group member), **I want** the platform to coordinate delivery of my portion of a group order, **so that** I receive my goods without managing logistics with the seller directly.


- **AC1** **Given** all participating group members have confirmed their individual commitments (`US-108`) and payment/invoice setup is complete, **When** the collective order is finalised, **Then** a consolidated group order with per-member delivery manifests is transmitted to the winning seller and the buying group status transitions to `FULFILLED`.
- **AC2** **Given** a consolidated group order has been sent to the winning seller, **When** the seller processes the order, **Then** the seller updates fulfilment status sequentially through `Processing`, `Dispatched`, and `Delivered` (`US-078`).
- **AC3** **Given** the seller transitions a member's portion (or the consolidated group order) to `Dispatched`, **When** the dispatch update is saved, **Then** each committed member receives a notification containing their estimated delivery date and tracking reference.
- **AC4** **Given** the group order has been marked `Delivered`, **When** all committed members confirm receipt or the 14-day post-delivery dispute window passes without any dispute, **Then** the group order transitions to `Complete` and a commercial rating prompt (`US-088`) is sent to each participating member and the seller.
- **AC5** **Given** my portion of a `Delivered` group order is damaged, incomplete, or missing, **When** I raise a dispute within 14 days of delivery, **Then** the platform logs my dispute against my portion, notifies the seller, and enters the commercial dispute resolution flow (`US-142`).

### US-110

**Group Purchase Invoice Integration** · [Source](../marketconnect_product_elaboration.md#L1192)

Delivery #110 · Source: CT-010 · Stage: Iteration 11

**As a** Customer (committed buying group member) and winning Seller, **I want** individual invoices generated per group member following a confirmed group order, **so that** each buyer receives a legally accurate invoice at the negotiated group price.


- **AC1** **Given** a consolidated group order is confirmed (`US-109`), **When** invoice generation executes, **Then** the platform generates one separate individual invoice per committed group member containing that member's committed quantity, the negotiated group unit price, individual VAT (`Q21`) and total, seller details, and `PAID` / `Due on Receipt` status (`Q20`).
- **AC2** **Given** individual member invoices have been generated for a group order, **When** members view their email or `My Orders` history (`US-087`), **Then** each member receives and sees only their own invoice badged with a `Group Purchase` indicator and can never view another group member's invoice.
- **AC3** **Given** I am the winning Seller viewing `Orders Received` for a group purchase, **When** I view the consolidated group order entry, **Then** it displays the combined total quantity, total order value, total count of member invoices, and a `View Member Invoices` action to inspect each individual member invoice.
- **AC4** **Given** individual member invoices have been issued for a group order on `Due on Receipt` terms, **When** any individual member's invoice passes its due date unpaid, **Then** overdue flags and escalations (`US-077`) apply independently to that specific member's invoice without affecting other members of the group.
- **AC5** **Given** I am the winning Seller recording manual payments received against group purchase invoices, **When** I record payment (`US-076`), **Then** I record payment individually against each member's invoice (no bulk mark-all-paid action is provided in the initial release).

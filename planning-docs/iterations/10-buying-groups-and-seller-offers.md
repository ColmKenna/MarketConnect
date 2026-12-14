# Iteration 10 — Buying groups and seller offers

[Roadmap](README.md) · [Iteration 9](09-customer-home-and-local-news.md) · [Iteration 11](11-group-decisions-and-delivery.md) · [Coverage](coverage.md)

**Customers can pool demand and receive a seller response.**

6 stories · 29 acceptance criteria · M estimated effort

Requires customers, catalogue and seller access. Establish membership before discussion and requests. Stop the main walkthrough at offers until 11.

## Walkthrough

1. Create a group, invite another Customer and join. Compare member discussion with what an outsider can see.
2. Submit the pooled request to sellers. Have one seller respond and check the members receive the offer notification.
3. Compare expiry, dissolution and restrictions from negotiation onwards. Verify invitation expiry and the option to start again. Check archival 30 days after expiry or dissolution.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-101](#us-101) · Initiate a Buying Group — Should\* · M
- [ ] [US-102](#us-102) · Join an Existing Buying Group — Should\* · M
- [ ] [US-103](#us-103) · Group Member Communication Space — Should\* · M
- [ ] [US-104](#us-104) · Submit Bulk Purchase Request to Sellers — Should\* · L
- [ ] [US-080](#us-080) · Seller Receives and Responds to Group Purchase Request — Should\* · M
- [ ] [US-105](#us-105) · Group Lifecycle Management — Should\* · M

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-080](10-buying-groups-and-seller-offers.md#us-080) AC3 | [US-107](11-group-decisions-and-delivery.md#us-107) · Group Members Review and Vote on Seller Offers | Iteration 11 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-101

**Initiate a Buying Group** · [Source](../marketconnect_product_elaboration.md#L1103)

Delivery #100 · Source: GP-001 · Stage: Iteration 10

**As a** Customer, **I want** to initiate a buying group around a product category or specific product, **so that** I can recruit buyers and access wholesale pricing collectively.


- **AC1** **Given** I am an authenticated Customer opening the create-buying-group form, **When** I complete the form, **Then** it requires a group name, focus (specific product or product category), target member size (minimum 2), geographic scope, and recruitment deadline (minimum 3 days, maximum 90 days).
- **AC2** **Given** I submit valid buying group creation details, **When** the group is saved, **Then** the buying group is created in `FORMING` status and generates a unique shareable invitation link.
- **AC3** **Given** I have initiated a category-focused buying group that is in `FORMING` status, **When** members join and view the group, **Then** members can indicate their preferred specific products within that category during the `FORMING` stage.
- **AC4** **Given** I enter a target member size below 2 or a deadline shorter than 3 days (or longer than 90 days), **When** I attempt to submit the group creation form, **Then** the submission is rejected with clear validation errors.

### US-102

**Join an Existing Buying Group** · [Source](../marketconnect_product_elaboration.md#L1112)

Delivery #101 · Source: GP-002 · Stage: Iteration 10

**As a** Customer, **I want** to join a buying group via invitation link or platform discovery, **so that** I can participate without organising a group myself.


- **AC1** **Given** I follow a buying group invitation link or select a group from discovery, **When** the group landing view loads, **Then** the group's focus, target size, current member count, geographic scope, and deadline are displayed before I commit to joining.
- **AC2** **Given** a buying group is in `FORMING` status and I am an authenticated Customer, **When** I confirm joining the group, **Then** I am added as a group member, the member count increments by one, I receive a confirmation notification, and I am granted access to the group's shared communication space (`US-103`).
- **AC3** **Given** I am not signed in and I click an invitation link to join a buying group, **When** I attempt to join, **Then** I am redirected to the login page and automatically returned to the buying group join flow after authenticating.
- **AC4** **Given** a buying group has already transitioned to `NEGOTIATING` or a later lifecycle status, **When** I attempt to join the group, **Then** joining is blocked and a message states that the group is no longer accepting new members.
- **AC5** **Given** a buying group in `FORMING` status requires one additional member to reach its target size, **When** I join the group and the target size is met, **Then** the group atomically transitions from `FORMING` to `NEGOTIATING` status (`US-104`).

### US-103

**Group Member Communication Space** · [Source](../marketconnect_product_elaboration.md#L1122)

Delivery #102 · Source: GP-004 · Stage: Iteration 10

**As a** Customer (buying group member), **I want** to access a shared communication space within my buying group, **so that** I can coordinate preferences and track progress.


- **AC1** **Given** I am a member of a buying group that is in `FORMING`, `NEGOTIATING`, or `COMMITTED` status, **When** I open the group page, **Then** the shared communication feed is visible and available for posting messages.
- **AC2** **Given** messages are posted in the buying group communication feed, **When** any group member views a message, **Then** it displays only the poster's first name, member-since date, and message timestamp without exposing full personal account or contact details.
- **AC3** **Given** I newly join a buying group that already has communication history, **When** I open the feed, **Then** I can read all prior messages, and messages posted by the group creator display a distinct `Group Organiser` label.
- **AC4** **Given** key buying group lifecycle events occur (such as target size reached, seller offer received, or voting opened), **When** the event is recorded, **Then** the platform automatically posts a system event message into the group communication feed.
- **AC5** **Given** a buying group transitions to `EXPIRED` or `FULFILLED` status, **When** group members view the communication space, **Then** the message feed is preserved in read-only mode and new posts are disabled.

### US-104

**Submit Bulk Purchase Request to Sellers** · [Source](../marketconnect_product_elaboration.md#L1132)

Delivery #103 · Source: GP-005 · Stage: Iteration 10

**As a** Customer (buying group initiator or member, via platform-triggered workflow), **I want** a bulk purchase request submitted to relevant sellers when the group transitions from `FORMING` to `NEGOTIATING`, **so that** the group receives competitive offers simultaneously.


- **AC1** **Given** a buying group transitions from `FORMING` to `NEGOTIATING`, **When** the transition completes, **Then** the platform automatically dispatches a bulk purchase request to all eligible sellers containing the combined quantity, geographic scope, optional target price, and a 7-day seller response deadline.
- **AC2** **Given** the buying group is focused on a specific product, **When** eligible sellers are selected for the bulk purchase request, **Then** the request targets the listing seller(s) of that product as well as other active sellers offering products in the same subcategory.
- **AC3** **Given** the buying group is focused on a product category, **When** eligible sellers are selected for the bulk purchase request, **Then** the request targets all profile-complete sellers with active listings in that category.
- **AC4** **Given** a buying group is still in `FORMING` status with at least 2 members but below its target size, **When** the group initiator chooses to trigger an early bulk purchase request, **Then** a warning regarding reduced negotiating power is displayed and, upon confirmation, the group transitions to `NEGOTIATING` and dispatches the bulk request.
- **AC5** **Given** a bulk purchase request has been sent to eligible sellers, **When** the 7-day response deadline passes for any seller who has not responded, **Then** that seller is automatically marked `No Response`; and if zero seller offers were received overall, the group is prompted to extend the deadline, adjust the target price, or dissolve the group.

### US-080

**Seller Receives and Responds to Group Purchase Request** · [Source](../marketconnect_product_elaboration.md#L854)

Delivery #104 · Source: GP-006 · Stage: Iteration 10

**As a** Wholesaler or Retailer, **I want** to receive group purchase requests and submit a customised offer, **so that** I can win larger-volume orders by competing on price.


- **AC1** **Given** a buying group has transitioned to `NEGOTIATING` and targeted my seller account (`US-104` / `GP-005`), **When** I open my Group Requests dashboard, **Then** each request displays the target product or category, combined total quantity, target unit price, geographic scope, member count, response deadline, and my current inventory level.
- **AC2** **Given** I choose to respond to an open group purchase request, **When** I complete and submit the offer form, **Then** the form captures my proposed unit price, minimum and maximum quantity, delivery timeline, offer expiry date, and optional notes.
- **AC3** **Given** I submit a valid offer against a group purchase request, **When** the offer is saved, **Then** all members of the buying group receive a notification and my offer appears in the group's side-by-side offer comparison view (`US-107` / `GP-007`).
- **AC4** **Given** I have already submitted an offer to a buying group and the group's voting deadline has not yet passed, **When** I revise and resubmit my offer, **Then** the updated offer replaces my prior terms and the buying group is notified of the revision.
- **AC5** **Given** I do not wish to bid on a group purchase request in my queue, **When** I decline the request with an optional reason, **Then** the request is removed from my active queue.

### US-105

**Group Lifecycle Management** · [Source](../marketconnect_product_elaboration.md#L1142)

Delivery #105 · Source: GP-010 · Stage: Iteration 10

**As a** Customer (group initiator) and platform, **I want** groups failing to reach their target to expire automatically and initiators to be able to dissolve forming groups voluntarily, **so that** inactive groups do not persist indefinitely.


- **AC1** **Given** a buying group is in `FORMING` status, **When** its recruitment deadline passes without reaching its target size (or early trigger), **Then** the group automatically transitions to `EXPIRED` status, all group members are notified, and the shareable invitation link is deactivated.
- **AC2** **Given** I am the initiator of a buying group currently in `FORMING` status, **When** I choose to voluntarily dissolve the group, **Then** the group transitions to `DISSOLVED` status and all current members are notified.
- **AC3** **Given** a buying group has already transitioned to `NEGOTIATING` or a later status, **When** the group initiator attempts to unilaterally dissolve the group, **Then** self-service dissolution is blocked and the initiator is directed to contact platform support.
- **AC4** **Given** a buying group has been in `EXPIRED` or `DISSOLVED` status for 30 days, **When** the 30-day retention window elapses, **Then** the group is automatically moved to archived state.
- **AC5** **Given** a `FORMING` buying group expires and sends expiry notifications to its members, **When** the initiator or a member views the expiry notification, **Then** it includes a one-click action to start a new buying group pre-populated with the same settings.

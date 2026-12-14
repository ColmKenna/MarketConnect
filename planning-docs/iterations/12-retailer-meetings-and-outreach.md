# Iteration 12 — Retailer meetings and outreach

[Roadmap](README.md) · [Iteration 11](11-group-decisions-and-delivery.md) · [Iteration 13](13-territories-visits-and-opportunities.md) · [Coverage](coverage.md)

**A Salesperson can arrange, prepare for and record a Retailer meeting.**

7 stories · 31 acceptance criteria · M estimated effort

Requires affiliations, product detail and order history. Establish the represented Wholesaler before showing intelligence or accepting outreach.

## Walkthrough

1. Represent two Wholesalers. Send a request for one of them, respond as the Retailer and compare the combined calendar with the named Wholesaler on each entry.
2. Prepare using the selected Wholesaler’s history. Reference an active product, open the Retailer’s message and reply. Log notes and the outcome after the meeting.
3. Try a product and notes belonging to the other Wholesaler. Check team isolation and the effects of ending the affiliation. Revisit meeting prompts on both dashboards.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-112](#us-112) · Send Meeting Request to Retailer — Should\* · M
- [ ] [US-092](#us-092) · Retailer Responds to a Meeting Request — Should\* · M
- [ ] [US-113](#us-113) · Salesperson Calendar and Schedule Management — Should\* · L
- [ ] [US-114](#us-114) · Log Post-Meeting Notes and Outcomes — Should\* · M
- [ ] [US-115](#us-115) · Access Pre-Meeting Retailer Intelligence — Should\* · M
- [ ] [US-116](#us-116) · Reference a Product During Outreach — Should\* · M
- [ ] [US-152](#us-152) · View and Respond to Salesperson Product Outreach Messages — Should · M

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-084](06-discovery-and-seller-onboarding.md#us-084) AC5 | [US-116](12-retailer-meetings-and-outreach.md#us-116) · Reference a Product During Outreach | Iteration 12 |
| [US-091](08-fulfilment-settlement-and-seller-teams.md#us-091) AC1 | [US-092](12-retailer-meetings-and-outreach.md#us-092) · Retailer Responds to a Meeting Request | Iteration 12 |
| [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) AC3 | [US-114](12-retailer-meetings-and-outreach.md#us-114) · Log Post-Meeting Notes and Outcomes | Iteration 12 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC2 | [US-112](12-retailer-meetings-and-outreach.md#us-112) · Send Meeting Request to Retailer | Iteration 12 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC4 | [US-112](12-retailer-meetings-and-outreach.md#us-112) · Send Meeting Request to Retailer | Iteration 12 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-114](12-retailer-meetings-and-outreach.md#us-114) AC3 | [US-117](13-territories-visits-and-opportunities.md#us-117) · Manage Opportunity Pipeline | Iteration 13 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-112

**Send Meeting Request to Retailer** · [Source](../marketconnect_product_elaboration.md#L1235)

Delivery #111 · Source: SE-001 · Stage: Iteration 12

**As a** Salesperson linked to a Wholesaler, **I want** to send a structured meeting request to a Retailer, **so that** I can schedule visits to introduce products and drive orders.

*(Amended by Decision Q7: each meeting request is sent on behalf of one named Wholesaler, shown to the Retailer.)*


- **AC1** **Given** I am a Salesperson affiliated with at least one Wholesaler, **When** I complete the meeting request form for a Retailer, **Then** the form requires the single named Wholesaler I am representing for this meeting (Decision Q7), a proposed future date and time (past dates rejected), duration, location type (in-person or virtual), and an agenda summary (up to 500 characters), plus up to 3 optional product references (`US-116`).
- **AC2** **Given** I submit a valid meeting request to a Retailer, **When** the request is saved, **Then** a `PENDING` meeting record is created displaying the represented Wholesaler to the Retailer, the Retailer is notified via in-app and email notifications (`US-037`), and a pending entry is added to my Salesperson calendar (`US-113`).
- **AC3** **Given** I have sent a meeting request that is still in `PENDING` status, **When** I choose to cancel the request with an optional reason, **Then** the request is cancelled and removed from the Retailer's pending queue.
- **AC4** **Given** I enter a proposed meeting date and time that overlaps an existing `CONFIRMED` meeting on my calendar, **When** I attempt to submit the request, **Then** a schedule-conflict warning is displayed, allowing me to proceed only if I explicitly confirm the overlap.
- **AC5** **Given** I am a Salesperson with no active Wholesaler affiliation, **When** I attempt to send a meeting request to a Retailer, **Then** the action is blocked.

### US-092

**Retailer Responds to a Meeting Request** · [Source](../marketconnect_product_elaboration.md#L996)

Delivery #112 · Source: SE-002 · Stage: Iteration 12

**As a** Retailer, **I want** to accept, decline, or propose an alternative time for Salesperson meeting requests, **so that** I maintain control over my schedule.


- **AC1** **Given** one or more Salespeople have sent me meeting requests (`US-112` / `SE-001`), **When** I open my Meeting Requests dashboard, **Then** all `PENDING` requests are listed showing the Salesperson's name, the represented Wholesaler's name, proposed date/time and duration, location type, agenda summary, and up to 3 referenced product thumbnails.
- **AC2** **Given** I am reviewing a `PENDING` meeting request, **When** I accept the request, **Then** the meeting status transitions to `CONFIRMED`, the Salesperson is notified, and the meeting is added to my Retailer calendar.
- **AC3** **Given** I am reviewing a `PENDING` meeting request, **When** I decline the request with an optional reason, **Then** the meeting status transitions to `DECLINED` and the Salesperson is notified along with any reason provided.
- **AC4** **Given** I want to meet with the Salesperson but cannot make the proposed time, **When** I propose an alternative date/time, **Then** the request transitions to `RESCHEDULING` with a counter-proposal sent to the Salesperson, up to a maximum of 3 rescheduling rounds before automatic expiry.
- **AC5** **Given** a meeting request remains in `PENDING` status without a response from me for 7 days, **When** the 7-day window elapses, **Then** the request automatically expires (`EXPIRED`) and both the Salesperson and I are notified.

### US-113

**Salesperson Calendar and Schedule Management** · [Source](../marketconnect_product_elaboration.md#L1246)

Delivery #113 · Source: SE-003 · Stage: Iteration 12

**As a** Salesperson, **I want** a visual calendar consolidating all meetings, confirmed visits, and follow-up tasks across all Wholesalers I represent, **so that** I can manage time effectively and avoid conflicts.

*(Amended by Decision Q7: the calendar combines all of the Salesperson's affiliated Wholesalers, with each entry tagged with its Wholesaler.)*


- **AC1** **Given** I open my Salesperson calendar in week or month view (Decision Q7), **When** the calendar renders, **Then** it consolidates all my meetings across all of my affiliated Wholesalers—tagging each entry with its specific Wholesaler—and visually distinguishes `PENDING` meetings (dashed border) from `CONFIRMED` meetings (solid fill, colour-coded by Retailer).
- **AC2** **Given** I have multiple `CONFIRMED` meetings scheduled in the same geographic region within a week, **When** I view the calendar in week view, **Then** those regional clusters are visually flagged as a `Territory Group`.
- **AC3** **Given** a Retailer proposes a rescheduled meeting time (`US-092`) that overlaps an existing `CONFIRMED` meeting on my calendar, **When** I review the reschedule proposal, **Then** a conflict warning is displayed and the platform prevents automatic acceptance.
- **AC4** **Given** I want to reserve personal or administrative time on my schedule, **When** I create a `Blocked Time` entry on my calendar, **Then** the blocked slot is saved and my calendar updates in real time whenever Retailers respond to meeting requests.
- **AC5** **Given** I am viewing my Salesperson calendar, **When** I apply a location/region filter, **Then** the calendar view filters to show only meetings within the specified geographic area.

### US-114

**Log Post-Meeting Notes and Outcomes** · [Source](../marketconnect_product_elaboration.md#L1257)

Delivery #114 · Source: SE-005 · Stage: Iteration 12

**As a** Salesperson following a completed meeting, **I want** to log structured notes, record the outcome, and schedule follow-up actions, **so that** my pipeline stays accurate and no agreed actions are lost.

*(Amended by Decision Q7: a meeting log belongs strictly to the Wholesaler the meeting was conducted for and is shared only with that Wholesaler's team.)*


- **AC1** **Given** the scheduled end time of a `CONFIRMED` meeting has passed, **When** the meeting time elapses, **Then** the meeting status automatically transitions to `AWAITING LOG` and triggers a reminder if no log is submitted within 48 hours.
- **AC2** **Given** I open the post-meeting log form for a meeting in `AWAITING LOG` status, **When** I complete the form, **Then** it requires an attendance outcome (`Completed`, `No Show`, or `Cancelled`) and an overall result (`Positive`, `Neutral`, or `Negative`), and accepts optional structured notes, products discussed, product interest levels, an order-placed indicator, and follow-up tasks.
- **AC3** **Given** I save a post-meeting log (Decision Q7), **When** the log is persisted, **Then** it is scoped strictly to the Wholesaler the meeting was held for, updates the corresponding opportunity in the pipeline (`US-117`), creates any specified follow-up calendar tasks (`US-113`), and becomes visible in future pre-meeting briefings (`US-115`) for that Wholesaler's sales team only.
- **AC4** **Given** I record the meeting attendance outcome as `No Show`, **When** the log is saved, **Then** the platform automatically prompts me with an option to send a reschedule request to the Retailer.
- **AC5** **Given** I have saved a post-meeting log, **When** I view the log within 7 days of creation, **Then** I can edit the log with all edits recorded in the audit trail; and once 7 days have elapsed, the log becomes permanently read-only.

### US-115

**Access Pre-Meeting Retailer Intelligence** · [Source](../marketconnect_product_elaboration.md#L1268)

Delivery #115 · Source: SE-004 · Stage: Iteration 12

**As a** Salesperson with a `CONFIRMED` meeting, **I want** to review a Retailer's profile, purchase history, notes, and open opportunities scoped to the Wholesaler I am representing, **so that** I arrive prepared with a personalised proposal.

*(Amended by Decision Q7: purchase history and team logs are strictly scoped to the Wholesaler the meeting is for.)*


- **AC1** **Given** I have a `CONFIRMED` meeting with a Retailer on behalf of a specific Wholesaler (Decision Q7), **When** I open the `Prepare for Meeting` briefing panel, **Then** it displays the Retailer's business profile, their purchase history scoped exclusively to that Wholesaler, all previous post-meeting logs recorded by that Wholesaler's sales team (`US-114`), open opportunities for that Wholesaler, and any products referenced in the meeting request.
- **AC2** **Given** the Retailer has zero prior orders and zero prior meeting logs with the represented Wholesaler, **When** the `Prepare for Meeting` panel renders, **Then** it displays a clear `New prospect` indicator rather than blank sections.
- **AC3** **Given** other Salespeople on the same Wholesaler's team have recorded post-meeting logs for this Retailer, **When** those notes appear in my briefing panel, **Then** they are attributed by the colleague's first name and role only.
- **AC4** **Given** I am preparing for my meeting in the briefing panel, **When** I add private pre-meeting preparation notes (up to 1,000 characters), **Then** those private notes are saved and remain visible exclusively to me.

### US-116

**Reference a Product During Outreach** · [Source](../marketconnect_product_elaboration.md#L1278)

Delivery #116 · Source: SE-007 · Stage: Iteration 12

**As a** Salesperson, **I want** to reference specific products from my linked Wholesaler's catalogue in meeting requests and direct outreach, **so that** Retailers can evaluate products before agreeing to a meeting.

*(Amended by Decision Q7: referenced products must come from the active catalogue of the specific Wholesaler the meeting request or outreach is for.)*


- **AC1** **Given** I am composing a meeting request (`US-112`) on behalf of a selected Wholesaler (Decision Q7), **When** I attach product references, **Then** I can attach up to 3 active products exclusively from that Wholesaler's catalogue, with each reference displaying the product name, primary thumbnail, and Retailer-tier unit price.
- **AC2** **Given** a Retailer views a meeting request or outreach message containing referenced products, **When** the references render, **Then** each product appears as a clickable card/thumbnail linking directly to its product detail page (`US-084`).
- **AC3** **Given** a product referenced in an earlier meeting request or message is subsequently deactivated or goes Out of Stock, **When** the Retailer views the reference, **Then** it displays a `Currently Unavailable` badge.
- **AC4** **Given** I am viewing a product detail page belonging to a Wholesaler I am affiliated with (`US-084`), **When** I select the `Share with Retailer` / `Propose to Retailer` action, **Then** the product is sent as a structured direct message to the selected Retailer's outreach inbox (`US-152`) along with an optional note.

### US-152

**View and Respond to Salesperson Product Outreach Messages** · [Source](../marketconnect_product_elaboration.md#L1006)

Stage: Iteration 12

**As a** Retailer, **I want** an inbox for structured product proposals shared by Salespeople (`US-116`), **so that** I can review proposed items, reply directly, or convert a proposal into a meeting or cart item.


- **AC1** **Given** an affiliated Salesperson uses `Share with Retailer` / `Propose to Retailer` (`US-116`), **When** the outreach message is delivered, **Then** I receive an in-app alert (`US-008`) and the message appears in my Retailer outreach inbox displaying the Salesperson's name, represented Wholesaler, optional note, and clickable product card(s).
- **AC2** **Given** I open a received outreach message, **When** I reply, dismiss, or click a referenced product card, **Then** my reply notifies the Salesperson within the thread, or clicking the product card navigates directly to the product detail page (`US-084`) showing my Retailer-tier pricing.
- **AC3** **Given** the sending Salesperson's affiliation with that Wholesaler is subsequently terminated (`US-141`), **When** I view the existing outreach thread, **Then** the historical thread becomes read-only and indicates the Salesperson no longer represents that Wholesaler.

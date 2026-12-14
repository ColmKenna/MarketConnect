# Iteration 13 — Territories, visits and opportunities

[Roadmap](README.md) · [Iteration 12](12-retailer-meetings-and-outreach.md) · [Iteration 14](14-assisted-and-direct-trade-orders.md) · [Coverage](coverage.md)

**A Wholesaler can assign accounts and review where its sales team works.**

11 stories · 50 acceptance criteria · L estimated effort

Requires affiliated staff and meeting history. Create Locations before assignments. Verify orders linked to visits and channel metrics with 14.

## Walkthrough

1. Provision a Location and link its buyer. Create a territory, assign a Salesperson and add an explicit exception outside it. Compare the Salesperson’s own assignments.
2. Review order history before a visit, log the visit and inspect the out-of-territory report. Remove a territory assignment and check which explicit access remains.
3. Follow a meeting outcome into the seven-stage pipeline. Compare the Salesperson’s combined view with a single Wholesaler’s team report. Check overdue follow-ups without automatically closing cold opportunities.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-117](#us-117) · Manage Opportunity Pipeline — Should\* · L
- [ ] [US-129](#us-129) · Wholesaler Views Sales Team Activity Reports — Should\* · L
- [ ] [US-130](#us-130) · Create and Manage Territories — Should\* · M
- [ ] [US-131](#us-131) · Assign Salesperson to Territory — Should\* · M
- [ ] [US-132](#us-132) · Assign Salesperson to Specific Locations — Should\* · M
- [ ] [US-118](#us-118) · Salesperson Self-Manages Location Assignments — Should\* · M
- [ ] [US-133](#us-133) · View Out-of-Territory Activity Report — Should\* · M
- [ ] [US-119](#us-119) · View Assigned Locations and Territory — Should\* · M
- [ ] [US-120](#us-120) · Log a Visit Against a Location — Should\* · M
- [ ] [US-121](#us-121) · View Location Order History Before a Visit — Should\* · M
- [ ] [US-145](#us-145) · Create and Manage Trade Locations and Location Buyers — Must · L

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-064](05-seller-catalogue-and-stock.md#us-064) AC1 | [US-145](13-territories-visits-and-opportunities.md#us-145) · Create and Manage Trade Locations and Location Buyers | Iteration 13 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-145](13-territories-visits-and-opportunities.md#us-145) · Create and Manage Trade Locations and Location Buyers | Iteration 13 |
| [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) AC2 | [US-131](13-territories-visits-and-opportunities.md#us-131) · Assign Salesperson to Territory | Iteration 13 |
| [US-114](12-retailer-meetings-and-outreach.md#us-114) AC3 | [US-117](13-territories-visits-and-opportunities.md#us-117) · Manage Opportunity Pipeline | Iteration 13 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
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

### US-117

**Manage Opportunity Pipeline** · [Source](../marketconnect_product_elaboration.md#L1288)

Delivery #117 · Source: SE-006 · Stage: Iteration 13

**As a** Salesperson, **I want** to view and manage a pipeline of sales opportunities across all Retailers and affiliated Wholesalers, **so that** I can prioritise outreach and ensure no prospect goes cold.

*(Amended by Decision Q7: the pipeline combines all of the Salesperson's affiliated Wholesalers, with each opportunity tagged with its Wholesaler.)*


- **AC1** **Given** I open my Opportunity Pipeline view (Decision Q7), **When** the pipeline board renders, **Then** it displays all of my active opportunities across all my affiliated Wholesalers—tagging each opportunity card with its specific Wholesaler—organised across 7 stages: `Prospecting`, `Contacted`, `Meeting Scheduled`, `Meeting Held`, `Proposal Sent`, `Order Placed`, and `Closed Lost`.
- **AC2** **Given** an opportunity is active in my pipeline, **When** a corresponding platform event occurs (such as scheduling a meeting, logging a held meeting, or placing an order) or when I manually move the opportunity card to a new stage, **Then** the opportunity stage updates and the transition is recorded in the audit trail.
- **AC3** **Given** I click on an opportunity card in my pipeline, **When** the opportunity detail view opens, **Then** it displays the full stage transition history, associated meetings and outcomes, follow-up tasks, products discussed, and linked order values.
- **AC4** **Given** an active opportunity has had zero recorded activity for 30 consecutive days, **When** the 30-day inactivity threshold is reached, **Then** the opportunity is visually flagged as `Gone Cold` and is never automatically closed by the platform.
- **AC5** **Given** I want to add a new Retailer to my pipeline or close an unsuccessful opportunity, **When** I search the platform to add a Retailer, **Then** the Retailer is added to the `Prospecting` stage for the selected Wholesaler; and when I move any opportunity to `Closed Lost`, providing a close reason is mandatory.

### US-129

**Wholesaler Views Sales Team Activity Reports** · [Source](../marketconnect_product_elaboration.md#L1429)

Delivery #118 · Source: SE-008 · Stage: Iteration 13

**As a** Wholesaler (Wholesaler Admin), **I want** to view aggregated reports on my sales team's meeting activity, pipeline, and territory coverage scoped to my business, **so that** I can make informed resource allocation and coaching decisions.

*(Amended by Decision Q7: reports show strictly activity conducted on this Wholesaler's behalf.)*


- **AC1** **Given** I open my Sales Team Activity Reports dashboard as a Wholesaler Admin (Decision Q7), **When** the overview renders for a selected date period, **Then** it displays metrics exclusively for activity conducted on my Wholesaler's behalf: counts of meetings requested, confirmed, held, and no-shows; pipeline stage summary; meetings-to-orders conversion rate; top 5 most-discussed products; and a `Closed Lost` reason breakdown.
- **AC2** **Given** I select an individual affiliated Salesperson from the report overview, **When** the Salesperson drill-down view loads, **Then** it displays that Salesperson's metrics, meeting logs (`US-114`), opportunity pipeline (`US-117`), overdue follow-up tasks, and order values strictly for my Wholesaler.
- **AC3** **Given** I switch to the Territory Coverage view in the report dashboard, **When** the coverage view renders, **Then** it displays confirmed meetings grouped by geographic region and highlights regions with zero recent sales activity.
- **AC4** **Given** I am viewing an affiliated Salesperson's record in my Wholesaler dashboard, **When** I add a coaching note, **Then** the note is saved privately and is visible exclusively to Wholesaler Admin users of my business.
- **AC5** **Given** I have selected a date range on the Sales Team Activity Reports dashboard, **When** I trigger an export, **Then** a structured export file containing all activity data for my Wholesaler within that date range is downloaded.
- **AC6** **Given** one or more affiliated Salespeople have `CONFIRMED` meetings whose scheduled time has passed without a logged post-meeting outcome (`US-114`), **When** my report dashboard renders, **Then** those Salespeople are surfaced in an `Attention Required` section.

### US-130

**Create and Manage Territories** · [Source](../marketconnect_product_elaboration.md#L1441)

Delivery #119 · Source: ST-001 · Stage: Iteration 13

**As a** Wholesaler (Wholesaler Admin), **I want** to create, edit, and deactivate geographic sales territories defined by counties or regions, **so that** I can structure field sales coverage across my market `(inferred)`.


- **AC1** **Given** I am a Wholesaler Admin on the Territory Management screen, **When** I enter a unique territory name, description, and geographic area (selecting one or more counties/regions from a predefined list) and save, **Then** the territory is created and immediately visible in my active territory list.
- **AC2** **Given** I edit the name, description, or county/region area of an existing territory and save, **When** the update completes, **Then** the changes are reflected immediately and all Salespeople currently assigned to that territory (`US-131`) are notified of the change.
- **AC3** **Given** I attempt to create or rename a territory using a territory name that already exists within my Wholesaler account, **When** I submit the form, **Then** the duplicate territory name is rejected with a clear validation message.
- **AC4** **Given** I choose to deactivate a territory that has zero active Salesperson assignments, **When** I confirm deactivation, **Then** the territory is removed from active views while being retained in historical visit and order records.
- **AC5** **Given** a territory still has one or more active Salesperson assignments (`US-131`), **When** I attempt to deactivate the territory, **Then** deactivation is prevented and I am informed that active Salesperson assignments must be removed or reassigned first.

### US-131

**Assign Salesperson to Territory** · [Source](../marketconnect_product_elaboration.md#L1451)

Delivery #120 · Source: ST-002 · Stage: Iteration 13

**As a** Wholesaler (Wholesaler Admin), **I want** to assign and unassign affiliated Salespeople to one or more sales territories, **so that** each Salesperson knows their primary coverage area `(inferred)`.


- **AC1** **Given** I select an affiliated Salesperson and assign them to an active territory (`US-130`), **When** the assignment is saved, **Then** the Salesperson is linked to that territory, sees it as their primary coverage area (`US-119`), and the assignment change is recorded in the audit log.
- **AC2** **Given** a Salesperson is already assigned to one territory, **When** I assign a second territory to the same Salesperson, **Then** the second territory assignment is saved alongside the first and the Salesperson sees both territories in their workspace.
- **AC3** **Given** a territory already has an assigned Salesperson, **When** I assign an additional Salesperson to that same territory, **Then** both Salespeople hold the territory simultaneously (territories are non-exclusive).
- **AC4** **Given** a Salesperson is currently assigned to a territory, **When** I select `Remove Assignment`, **Then** the Salesperson is unlinked from the territory, the change is audit-logged, and the Salesperson loses territory-derived access to Locations within that territory unless those Locations remain explicitly assigned to them at the individual Location level (`US-132`).

### US-132

**Assign Salesperson to Specific Locations** · [Source](../marketconnect_product_elaboration.md#L1460)

Delivery #121 · Source: ST-003 · Stage: Iteration 13

**As a** Wholesaler (Wholesaler Admin), **I want** to assign an affiliated Salesperson as the primary contact for specific customer Locations (including Locations outside their primary territory), **so that** account ownership is clear for every trade Location `(inferred)`.


- **AC1** **Given** I am managing a customer Location registered under my Wholesaler account, **When** I open the primary Salesperson selector, **Then** any Salesperson actively affiliated with my Wholesaler can be selected and saved as the primary contact for that Location.
- **AC2** **Given** a Location already has a primary Salesperson assigned, **When** I assign a different affiliated Salesperson as the new primary contact, **Then** the new assignment replaces the previous primary assignment and the previously assigned Salesperson is notified of their unassignment.
- **AC3** **Given** I assign a Salesperson to a specific Location that lies outside their assigned primary territory (`US-131`), **When** the assignment is saved, **Then** the out-of-territory Location assignment is permitted and saved, and the Location appears on that Salesperson's list (`US-119`) flagged as `Outside your primary territory` alongside all other assigned Locations.

### US-118

**Salesperson Self-Manages Location Assignments** · [Source](../marketconnect_product_elaboration.md#L1299)

Delivery #122 · Source: ST-004 · Stage: Iteration 13

**As a** Salesperson, **I want** to add and remove customer Locations on my active call list across my affiliated Wholesalers, **so that** I can proactively service new or changing accounts in the field while keeping Wholesaler Admins informed `(inferred)`.


- **AC1** **Given** I am searching for trade Locations to add to my active call list, **When** I execute a Location search, **Then** only Locations belonging to Wholesalers I am actively affiliated with are searchable and returned.
- **AC2** **Given** I select a Location within my assigned primary territory and add it to my active list, **When** the assignment is saved, **Then** the Location appears on my active Locations list and the Wholesaler Admin is notified of the self-assigned addition.
- **AC3** **Given** I select a Location that lies outside my assigned primary territory (`US-130`) and add it to my active list, **When** the assignment is saved, **Then** the assignment is permitted, the Location is flagged as `Outside your primary territory` on my list, and the Wholesaler Admin is notified with an explicit out-of-territory flag.
- **AC4** **Given** I choose to remove a Location from my active list that I previously self-assigned, **When** I confirm removal, **Then** the Location is removed from my active list and the Wholesaler Admin is notified.
- **AC5** **Given** I attempt to remove a Location from my active list that was explicitly assigned to me by a Wholesaler Admin (`US-132`), **When** I initiate removal, **Then** a warning is displayed stating that the Location was Admin-assigned, and if I confirm, the removal proceeds and sends a notification to the Wholesaler Admin.

### US-133

**View Out-of-Territory Activity Report** · [Source](../marketconnect_product_elaboration.md#L1468)

Delivery #123 · Source: ST-005 · Stage: Iteration 13

**As a** Wholesaler (Wholesaler Admin), **I want** a dedicated report of all field visits and orders occurring outside a Salesperson's assigned primary territory, **so that** I can monitor cross-territory boundary activity and adjust territory definitions if needed `(inferred)`.


- **AC1** **Given** I open the Out-of-Territory Activity Report for a selected date range, **When** the report loads, **Then** it lists all out-of-territory visits (`US-120`) showing the Salesperson name, Location name, Location county, visit date, and whether an order resulted.
- **AC2** **Given** out-of-territory orders (`US-122`) were placed during the selected period, **When** the report renders, **Then** each out-of-territory order is highlighted with an `OOT` indicator and displays the Salesperson's assigned primary territory alongside the order Location's county/territory.
- **AC3** **Given** I am viewing the Out-of-Territory Activity Report, **When** I select the export action, **Then** the report is downloaded as a structured export file.
- **AC4** **Given** zero out-of-territory visits or orders occurred during the selected date range, **When** the report loads, **Then** a clear no-activity message is displayed.

### US-119

**View Assigned Locations and Territory** · [Source](../marketconnect_product_elaboration.md#L1309)

Delivery #124 · Source: ST-006 · Stage: Iteration 13

**As a** Salesperson, **I want** a combined list and geographic overview of all my assigned Locations and territory boundaries across the Wholesalers I represent, **so that** I can plan field visits efficiently `(inferred)`.


- **AC1** **Given** I open my `My Locations` view, **When** the list renders, **Then** it combines all Locations assigned to me across all my affiliated Wholesalers into a single list—labelling each Location with its Wholesaler—and displays the Location name, address, county/region, last visit date, last order date, and territory indicator.
- **AC2** **Given** I view the territory overview on `My Locations`, **When** the overview renders, **Then** my assigned primary territory boundary is highlighted and my assigned Locations are displayed as pins positioned inside or outside that boundary.
- **AC3** **Given** I am viewing `My Locations`, **When** I type into the filter bar, **Then** the Location list filters in real time by Location name, county, or postal code (Eircode).
- **AC4** **Given** I have zero Locations currently assigned to me across my affiliated Wholesalers, **When** I open `My Locations`, **Then** a helpful guidance message is displayed explaining how to search and add Locations (`US-118`) or request territory assignment from a Wholesaler Admin.

### US-120

**Log a Visit Against a Location** · [Source](../marketconnect_product_elaboration.md#L1318)

Delivery #125 · Source: ST-007 · Stage: Iteration 13

**As a** Salesperson, **I want** to log field visits against a customer Location and link any order placed during the visit, **so that** visit activity, outcomes, and out-of-territory calls are accurately tracked `(inferred)`.


- **AC1** **Given** I have visited or am visiting a Location, **When** I open the log-visit form for that Location, **Then** I can record the visit date, structured visit notes, and visit outcome, which is persisted against the Location record with my Salesperson identity and timestamp.
- **AC2** **Given** I log a visit with a `No Order` outcome, **When** the visit is saved, **Then** the Location's `Last Visited` date updates immediately and no order is created or implied.
- **AC3** **Given** I log a visit and place an assisted order (`US-122`) or assist the Customer in placing an order (`US-123`) during the same visit session, **When** the order is submitted, **Then** the order is linked directly to the visit record and the visit outcome automatically updates to `Order Placed`.
- **AC4** **Given** I log a visit against a Location that is outside my assigned primary territory, **When** the visit is saved, **Then** the visit is saved with an `Out of Territory` flag that is surfaced to the Wholesaler Admin in activity reports (`US-133`, `US-137`).
- **AC5** **Given** one or more visits have been logged against a Location, **When** authorized users view the Location record, **Then** the complete chronological visit history is displayed.

### US-121

**View Location Order History Before a Visit** · [Source](../marketconnect_product_elaboration.md#L1328)

Delivery #126 · Source: ST-008 · Stage: Iteration 13

**As a** Salesperson preparing for a field call, **I want** to view a Location's past order history scoped to my affiliated Wholesaler(s), **so that** I know what they buy and how their orders originated before walking in `(inferred)`.


- **AC1** **Given** I select an assigned or searchable Location belonging to one of my affiliated Wholesalers, **When** I open the Location's order history view, **Then** past orders placed by or for that Location through my affiliated Wholesaler(s) are listed showing order date, item count/summary, total value, order status, and channel origin label.
- **AC2** **Given** I am viewing a Location's order history, **When** I apply filter controls, **Then** I can filter the order list by date range or product category.
- **AC3** **Given** I select a specific order from the Location's order history list, **When** the order detail view opens, **Then** the full line-item breakdown (products, quantities, unit prices, and line totals) is displayed.
- **AC4** **Given** the Location has placed zero orders with my affiliated Wholesaler(s), **When** I open the Location's order history view, **Then** a clear empty-history message is displayed.
- **AC5** **Given** the Location also trades with other Wholesalers that I am not affiliated with, **When** I view the Location's order history, **Then** only orders placed through my affiliated Wholesaler(s) are shown and orders through other Wholesalers are never exposed.

### US-145

**Create and Manage Trade Locations and Location Buyers** · [Source](../marketconnect_product_elaboration.md#L1413)

Stage: Iteration 13 · Decision: Q16

**As a** Wholesaler Admin, **I want** to create trade `Locations`, configure their territory, credit terms, minimum order value, and account-specific pricing, and invite `Location Buyers`, **so that** field sales and direct Location ordering operate against real customer branches.


- **AC1** **Given** I am a Wholesaler Admin on Location Management, **When** I create a new `Location` with business/branch name, address, county, Eircode, and optional territory (`US-130`), primary Salesperson (`US-132`), and Minimum Order Value (MOV), **Then** the `Location` is persisted under my Wholesaler account and becomes searchable by my affiliated Salespeople (`US-118`).
- **AC2** **Given** a `Location` exists under my Wholesaler account, **When** I configure account-specific unit price overrides for selected products in my catalogue (`US-064`), **Then** those overrides apply exclusively to orders placed by or for that `Location` (`US-122`, `US-125`).
- **AC3** **Given** I invite a buyer email address as a `Location Buyer` for a specific `Location`, **When** the recipient accepts the invitation (registering or signing into their shared-spine `Account`), **Then** their account is linked to that `Location` and gains access to the Location catalogue (`US-125`), direct ordering (`US-126`), and account status views (`US-128`).
- **AC4** **Given** I deactivate a `Location` or revoke a `Location Buyer`'s link, **When** the change is saved, **Then** new orders for that Location/buyer are blocked immediately while historical `Visits`, `Orders`, and `Invoices` remain intact.

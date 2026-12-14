# Iteration 6 — Discovery and seller onboarding

[Roadmap](README.md) · [Iteration 5](05-seller-catalogue-and-stock.md) · [Iteration 7](07-marketplace-checkout.md) · [Coverage](coverage.md)

**Buyers can find eligible products and sellers can see what prevents publication.**

8 stories · 46 acceptance criteria · L estimated effort

Requires products, pricing and inventory. Apply profile eligibility before discovery. Verify completed seller routing against the full dashboards in 8.

## Walkthrough

1. Open an incomplete seller account, inspect its dashboard and follow the profile steps. Compare draft visibility and seller suggestions before and after completion.
2. Search as a Visitor and a signed-in buyer. Browse categories, combine filters including delivery region, and compare the price and availability on results and detail.
3. Subscribe to an unavailable product, replenish it and check the alert. Revisit detail actions for cart in 7, saved retailers in 9 and outreach in 12.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-081](#us-081) · Search the Product Catalogue — Must\* · L
- [ ] [US-082](#us-082) · Filter Search Results — Must\* · L
- [ ] [US-083](#us-083) · Browse Products by Category — Must\* · M
- [ ] [US-084](#us-084) · View a Product Detail Page — Must\* · L
- [ ] [US-071](#us-071) · Stub Dashboard for Incomplete Sellers — Must\* · L
- [ ] [US-072](#us-072) · Profile Completeness as Listing Eligibility — Must\* · L
- [ ] [US-073](#us-073) · Role-Aware Onboarding Routing — Must\* · L
- [ ] [US-151](#us-151) · Register for Out-of-Stock Product Alerts — Should · M

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-056](04-commercial-roles-and-account-controls.md#us-056) AC3 | [US-072](06-discovery-and-seller-onboarding.md#us-072) · Profile Completeness as Listing Eligibility | Iteration 6 |
| [US-065](05-seller-catalogue-and-stock.md#us-065) AC4 | [US-151](06-discovery-and-seller-onboarding.md#us-151) · Register for Out-of-Stock Product Alerts | Iteration 6 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC1 | [US-082](06-discovery-and-seller-onboarding.md#us-082) · Filter Search Results | Iteration 6 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-071](06-discovery-and-seller-onboarding.md#us-071) AC8 | [US-079](08-fulfilment-settlement-and-seller-teams.md#us-079) · Wholesaler Home Dashboard | Iteration 8 |
| [US-071](06-discovery-and-seller-onboarding.md#us-071) AC8 | [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) · Salesperson Home Dashboard | Iteration 8 |
| [US-072](06-discovery-and-seller-onboarding.md#us-072) AC1 | [US-091](08-fulfilment-settlement-and-seller-teams.md#us-091) · Retailer Home Dashboard | Iteration 8 |
| [US-073](06-discovery-and-seller-onboarding.md#us-073) AC1 | [US-079](08-fulfilment-settlement-and-seller-teams.md#us-079) · Wholesaler Home Dashboard | Iteration 8 |
| [US-073](06-discovery-and-seller-onboarding.md#us-073) AC2 | [US-140](08-fulfilment-settlement-and-seller-teams.md#us-140) · Salesperson Home Dashboard | Iteration 8 |
| [US-084](06-discovery-and-seller-onboarding.md#us-084) AC5 | [US-116](12-retailer-meetings-and-outreach.md#us-116) · Reference a Product During Outreach | Iteration 12 |
| [US-084](06-discovery-and-seller-onboarding.md#us-084) AC6 | [US-150](09-customer-home-and-local-news.md#us-150) · Save and Manage Preferred Retailers | Iteration 9 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-081

**Search the Product Catalogue** · [Source](../marketconnect_product_elaboration.md#L868)

Delivery #69 · Source: CD-006 · Stage: Iteration 6

**As a** Retailer (or any user searching the marketplace), **I want** to search the product catalogue using keywords, **so that** I can quickly find relevant products.


- **AC1** **Given** I enter a keyword query into the catalogue search bar, **When** the search executes, **Then** it matches across product name, description, brand, tags, and category name for active listings from profile-complete sellers (`US-072`).
- **AC2** **Given** matching products are found, **When** the search results render, **Then** each result card displays the primary thumbnail, product name, seller name/type/rating, role-appropriate unit price (`US-064`), minimum order quantity (MOQ), and stock status badge.
- **AC3** **Given** my keyword search matches zero products, **When** the results page renders, **Then** a helpful no-results state is shown offering category and browse suggestions.
- **AC4** **Given** matching products include items that are currently Out of Stock, **When** the results render for a Customer, **Then** Out of Stock listings are excluded; whereas when the results render for a Retailer or Wholesaler, Out of Stock listings are included and clearly labelled as Out of Stock.
- **AC5** **Given** search results are displayed, **When** I view or change the sort order, **Then** results sort by relevance by default and can be re-sorted by price, seller rating, or newest listed.

### US-082

**Filter Search Results** · [Source](../marketconnect_product_elaboration.md#L878)

Delivery #70 · Source: CD-007 · Stage: Iteration 6

**As a** Retailer (or buyer in any role), **I want** to apply filters to my search results, **so that** I can narrow results to products matching my purchasing criteria.

*(Includes `US-014` amendment criteria AC-014-7 through AC-014-9.)*


- **AC1** **Given** I am viewing a search or category results page, **When** the page first loads (AC-014-7), **Then** the filter sidebar is collapsed and not visible by default.
- **AC2** **Given** the filter sidebar is collapsed, **When** I click the filter toggle control (AC-014-8), **Then** the sidebar expands displaying all available filter options—seller type, price range (shown first), maximum MOQ, minimum seller rating, category, stock availability, and delivery region (`US-148`)—and clicking the toggle again (AC-014-9) collapses the sidebar.
- **AC3** **Given** I select two or more filters in the filter panel, **When** the filters are applied, **Then** all active filters combine simultaneously using `AND` logic.
- **AC4** **Given** one or more filters are active, **When** the results header renders, **Then** active filters are displayed as individual removable tags so that any single filter can be cleared independently.
- **AC5** **Given** I apply a price range filter, **When** products are evaluated against the range, **Then** the filter compares strictly against the unit price applicable to my currently active role (`US-064`).
- **AC6** **Given** multiple filters are currently active, **When** I select "Clear all filters", **Then** all filters are removed and the full unfiltered result set is restored.

### US-083

**Browse Products by Category** · [Source](../marketconnect_product_elaboration.md#L890)

Delivery #71 · Source: CD-008 · Stage: Iteration 6

**As a** Retailer (or any user), **I want** to browse products through a hierarchical category structure, **so that** I can discover products without a specific search term.


- **AC1** **Given** I open the category navigation view, **When** the top-level categories render, **Then** each top-level category is displayed along with its count of active, discoverable products.
- **AC2** **Given** I select a top-level category, **When** the category page loads, **Then** it displays its child subcategories alongside a paginated listing of active products within that category hierarchy.
- **AC3** **Given** I have navigated into a category or subcategory, **When** the page header renders, **Then** a breadcrumb navigation trail shows my current position in the hierarchy and allows one-click navigation to any parent level.
- **AC4** **Given** I am viewing a category results page, **When** I open and apply filters, **Then** the category page supports the exact same filter controls and behaviour as keyword search results (`US-082`).
- **AC5** **Given** I navigate to a category that currently has zero active products, **When** the page loads, **Then** a helpful empty-category message is displayed with links to related or parent categories.

### US-084

**View a Product Detail Page** · [Source](../marketconnect_product_elaboration.md#L900)

Delivery #72 · Source: CD-009 · Stage: Iteration 6

**As a** Retailer (or any user), **I want** to view a dedicated product detail page with full information, **so that** I can make an informed decision about purchasing or joining a group buy.

*(Includes `US-016` amendment criteria AC-016-7 through AC-016-11.)*


- **AC1** **Given** I navigate to a product detail page on a standard desktop viewport (AC-016-7, AC-016-8), **When** the page body renders, **Then** the product image gallery is the first element visible at the top, and directly below it—visible without scrolling—are displayed in exact order: product name, full description, seller-highlighted key attributes, current role-appropriate price or pricing tiers, stock status, and the primary action button (`Add to Cart`).
- **AC2** **Given** I scroll below the primary above-the-fold content area on the product detail page (AC-016-11), **When** the lower section comes into view, **Then** the full detailed product specifications are revealed.
- **AC3** **Given** I am viewing a Wholesaler product detail page while my active role is Retailer or Wholesaler, **When** the pricing section renders, **Then** I see the complete volume pricing tier table configured for my active role; whereas if my active role is Customer, I see only the unit price applicable to my currently selected quantity.
- **AC4** **Given** the product is `IN_STOCK` (or `LOW_STOCK`), **When** the action controls render, **Then** `Add to Cart` and `Join/Start Group Purchase` actions are enabled; whereas if the product is `OUT_OF_STOCK`, `Add to Cart` is disabled and a `Notify me when available` action (`US-151`) is shown.
- **AC5** **Given** my active role is Salesperson and the product belongs to a Wholesaler I am affiliated with, **When** I view the product detail page, **Then** a `Propose to Retailer` / `Share with Retailer` action (`US-116` / `SE-007`) is displayed.
- **AC6** **Given** I am viewing a product detail page (AC-016-9, AC-016-10), **When** I click the seller's name link, **Then** a popover opens in-place displaying the seller's name, aggregate rating, date joined, a `Save Retailer` action for Customers (`US-150`), and a link to their full seller profile while keeping me on the product detail page; and when I close the popover (by clicking outside or clicking close), the popover dismisses with no loss of scroll position.

### US-071

**Stub Dashboard for Incomplete Sellers** · [Source](../marketconnect_product_elaboration.md#L729)

Delivery #73 · Source: US-D06 · Stage: Iteration 6

**As a** Wholesaler or Salesperson whose profile is not yet complete, **I want** to access the platform with a clear path to completion and the ability to do preparatory work, **so that** I can begin setting up my catalogue while completing my profile without being misleadingly visible to buyers.


- **AC1** **Given** I am a Wholesaler or Salesperson whose `profileComplete` state is `false`, **When** I successfully log in, **Then** I am routed to my dashboard and see the stub dashboard variant rather than the active-state dashboard.
- **AC2** **Given** I am viewing the stub dashboard, **When** the page renders, **Then** a persistent, undismissible banner appears below the top navigation bar with action-framed copy and a call-to-action (CTA) linking to the profile completion checklist.
- **AC3** **Given** I am viewing the stub dashboard, **When** the attention zone renders, **Then** the standard three attention panels are replaced by a single full-width completion checklist panel showing all required profile fields with their individual completion status and a progress indicator.
- **AC4** **Given** I am viewing the stub dashboard, **When** the awareness zone renders, **Then** the "Revenue This Month" and "Top-selling products" widgets render as empty states with mild placeholder copy.
- **AC5** **Given** I am viewing the stub dashboard, **When** I interact with the left navigation rail, **Then** all rail navigation entries (Products, Orders, Customers, Affiliations) are fully functional without restriction.
- **AC6** **Given** I am a Wholesaler with an incomplete profile, **When** I create a product from the stub experience, **Then** the product is created in `DRAFT` state (`US-067`) and is not visible to buyers in search, suggestions, or category browse.
- **AC7** **Given** I click the persistent top banner or its CTA on the stub dashboard, **When** navigation executes, **Then** I am taken to the exact same completion checklist destination that the attention-zone panel surfaces.
- **AC8** **Given** I have completed all required profile fields so that `profileComplete` becomes `true`, **When** the next dashboard page render occurs, **Then** the stub dashboard transitions to the active-state dashboard (`US-079` for Wholesalers, `US-140` for Salespeople): the persistent banner disappears, the attention zone reverts to the standard panels, and draft products become eligible for listing.
- **AC9** **Given** I am a Retailer or Customer whose profile is incomplete, **When** I log in, **Then** I am routed to the active-state dashboard with a non-blocking profile-completion banner rather than the stub dashboard variant.

### US-072

**Profile Completeness as Listing Eligibility** · [Source](../marketconnect_product_elaboration.md#L743)

Delivery #74 · Source: US-D07 · Stage: Iteration 6

**As a** Wholesaler (as constraint owner) and Buyer, **I want** only profile-complete sellers to appear in discovery surfaces, **so that** buyers are never directed toward sellers who cannot yet fulfil orders, and sellers understand that profile completion has direct commercial consequence.


- **AC1** **Given** a Wholesaler has `profileComplete=false`, **When** a Retailer views the Suggested Wholesalers widget (`US-091`), **Then** the incomplete Wholesaler is excluded from the suggestion results.
- **AC2** **Given** a Wholesaler has `profileComplete=false`, **When** any buyer performs a marketplace product search (`US-081`), **Then** products belonging to the incomplete Wholesaler do not appear in search results regardless of the product's own state.
- **AC3** **Given** a Wholesaler has `profileComplete=false`, **When** any buyer browses by category (`US-083`), **Then** the incomplete Wholesaler and their products are not surfaced in category listings.
- **AC4** **Given** a Wholesaler transitions from `profileComplete=false` to `profileComplete=true`, **When** the next discovery query runs, **Then** the now-complete Wholesaler and their active products become eligible for inclusion in suggestions, search, and category browse.
- **AC5** **Given** a Salesperson has `profileComplete=false`, **When** any Salesperson-discovery surface renders, **Then** the incomplete Salesperson is excluded from discovery results.
- **AC6** **Given** a Wholesaler has `profileComplete=false`, **When** they view their own catalogue or dashboard, **Then** they can still view and manage all of their own products including draft products.

### US-073

**Role-Aware Onboarding Routing** · [Source](../marketconnect_product_elaboration.md#L754)

Delivery #75 · Source: US-D09 · Stage: Iteration 6

**As a** newly registered or returning user (Wholesaler, Salesperson, Retailer, or Customer), **I want** to be routed to an appropriate post-login experience based on my role and profile-completion state, **so that** I am not blocked from value but also not given affordances that do not match my actual state.


- **AC1** **Given** I authenticate as a Wholesaler with `emailVerified=true` and `profileComplete=true`, **When** post-login routing executes, **Then** I am routed to the active-state Wholesaler dashboard (`US-079`).
- **AC2** **Given** I authenticate as a Salesperson with `emailVerified=true` and `profileComplete=true`, **When** post-login routing executes, **Then** I am routed to the active-state Salesperson dashboard (`US-140`).
- **AC3** **Given** I authenticate as a Wholesaler or Salesperson with `emailVerified=true` and `profileComplete=false`, **When** post-login routing executes, **Then** I am routed to the stub dashboard (`US-071`).
- **AC4** **Given** I authenticate as a Retailer or Customer with `emailVerified=true` and `profileComplete=false`, **When** post-login routing executes, **Then** I am routed to the active-state dashboard for my role with a non-blocking profile-completion banner.
- **AC5** **Given** I authenticate in any role with `emailVerified=false`, **When** post-login routing executes, **Then** I am routed to the email confirmation prompt (`US-052`) regardless of my profile completeness state.
- **AC6** **Given** my session has expired silently and I re-authenticate, **When** post-login routing executes, **Then** my return destination is honoured per `US-053` (`IA-004`), and if my profile state has changed, the dashboard variant rules above apply whenever I navigate to a dashboard.

### US-151

**Register for Out-of-Stock Product Alerts** · [Source](../marketconnect_product_elaboration.md#L912)

Stage: Iteration 6

**As a** commercial Buyer viewing an `OUT_OF_STOCK` product detail page (`US-084`), **I want** to register for a one-time restock alert, **so that** I am notified automatically when the seller replenishes inventory (`US-065`).


- **AC1** **Given** I am signed in and viewing an `OUT_OF_STOCK` product (`US-084`), **When** I click `Notify me when available`, **Then** my restock subscription is recorded and the button updates to `Alert set (Cancel)`.
- **AC2** **Given** one or more buyers have active restock alerts on an `OUT_OF_STOCK` product, **When** the Seller updates `quantityAvailable` above zero so `stockStatus` leaves `OUT_OF_STOCK` (`US-065`, `US-068`), **Then** subscribed buyers receive a one-time in-app alert (and email if enabled per `US-037`) linking to the product detail page, and their one-time subscription is cleared.
- **AC3** **Given** I have registered for a restock alert, **When** I click `Cancel` before restock occurs, **Then** my subscription is removed and no alert is sent.

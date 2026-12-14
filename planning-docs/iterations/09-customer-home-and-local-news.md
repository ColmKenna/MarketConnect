# Iteration 9 — Customer home and local news

[Roadmap](README.md) · [Iteration 8](08-fulfilment-settlement-and-seller-teams.md) · [Iteration 10](10-buying-groups-and-seller-offers.md) · [Coverage](coverage.md)

**Returning buyers can resume shopping and follow relevant sellers.**

10 stories · 39 acceptance criteria · M estimated effort

Requires seller profiles, discovery and buyer history. Publish updates before checking the feed. Revisit buying group content in 10–11.

## Walkthrough

1. Compare a new Customer home with a returning one. Use the adaptive top zone from US-100 and place US-098 content and the feed beneath it.
2. Explore frequent categories, drill down in place, expand the Top 5 and switch result layouts. Compare prior retailer pins with deliberately saved preferences.
3. Save a retailer from product detail. Publish and manage a local update, check feed eligibility, then remove the preference and test suspension. Check the combined cap of 10 where specified.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-098](#us-098) · Customer Dashboard — Should\* · M
- [ ] [US-099](#us-099) · News Feed — Should\* · M
- [ ] [US-093](#us-093) · Homepage Frequent Categories for Returning Buyers — Should\* · M
- [ ] [US-094](#us-094) · In-place Subcategory Drill-down on Homepage — Should\* · M
- [ ] [US-095](#us-095) · Grid / List View Toggle on Results Page — Should\* · M
- [ ] [US-096](#us-096) · Top N Parent Categories with See-All Expansion — Should\* · L
- [ ] [US-097](#us-097) · Retailer List with Previously-Used Pinned to Top — Should\* · L
- [ ] [US-100](#us-100) · Customer Home Dashboard — Must\* · L
- [ ] [US-149](#us-149) · Publish and Manage Local News Feed Updates — Should · M
- [ ] [US-150](#us-150) · Save and Manage Preferred Retailers — Should · S

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-139](04-commercial-roles-and-account-controls.md#us-139) AC1 | [US-149](09-customer-home-and-local-news.md#us-149) · Publish and Manage Local News Feed Updates | Iteration 9 |
| [US-084](06-discovery-and-seller-onboarding.md#us-084) AC6 | [US-150](09-customer-home-and-local-news.md#us-150) · Save and Manage Preferred Retailers | Iteration 9 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-100](09-customer-home-and-local-news.md#us-100) AC4 | [US-106](11-group-decisions-and-delivery.md#us-106) · Platform-Suggested Group Matching | Iteration 11 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-098

**Customer Dashboard** · [Source](../marketconnect_product_elaboration.md#L1066)

Delivery #92 · Source: US-CX01 · Stage: Iteration 9

**As a** registered Customer, **I want** to see a personalised home dashboard when I log in, **so that** I can quickly orient myself and begin shopping without navigating from scratch.

*(Amended by Decision Q14: the two-column arrangement is superseded by the `US-100` / `US-D05` page structure; this story's content sits beneath the `US-100` state-adaptive top zone.)*


- **AC1** **Given** I am a registered Customer with an email-confirmed account, **When** I authenticate and land on my Customer dashboard, **Then** beneath the state-adaptive top zone (`US-100`) I am presented with a personalised greeting, a prominent search bar, a "Browse by category" chip row, a news feed section (`US-099`), and a tabbed picks-and-saved-retailers panel (`US-150`).
- **AC2** **Given** I have no previous orders and no active cart, **When** my Customer dashboard loads, **Then** the order history access point displays "No orders yet — start shopping" with a browse call-to-action, and the top-chrome cart icon displays a zero count badge.
- **AC3** **Given** I have no purchase history and no personalisation data, **When** my Customer dashboard loads, **Then** the Picks tab displays popular products in my region as a fallback rather than a blank state.
- **AC4** **Given** I am on my Customer dashboard, **When** I view the category chip row, **Then** the row is labelled "Browse by category" and each category chip displays a directional arrow.

### US-099

**News Feed** · [Source](../marketconnect_product_elaboration.md#L1076)

Delivery #93 · Source: US-CX04 · Stage: Iteration 9

**As a** registered Customer, **I want** to see a news feed from local wholesalers and retailers on my dashboard, **so that** I can stay informed about deals, promotions, and new products relevant to me.

*(Amended by Decision Q14: the news feed sits beneath the `US-100` / `US-D05` top zone; populated by `US-149` and `US-150`.)*


- **AC1** **Given** I am on my Customer dashboard, **When** the page loads, **Then** a news feed section is visible below the category chips (beneath the `US-100` top zone), separated from the search zone by a clear visual gap and a labelled section header.
- **AC2** **Given** I am viewing the news feed and it contains more items than fit within its fixed-height container, **When** I scroll inside the news feed container, **Then** the feed scrolls vertically on its own without scrolling or shifting any other element on the page.
- **AC3** **Given** I want to read the complete news feed, **When** I select "View all" on the news feed header, **Then** I am navigated to a dedicated full-page news feed view.
- **AC4** **Given** I have no saved retailers and no regional news items are available for my area, **When** the news feed section loads, **Then** a clear empty-state message is displayed.

### US-093

**Homepage Frequent Categories for Returning Buyers** · [Source](../marketconnect_product_elaboration.md#L1014)

Delivery #94 · Source: US-NEW-001 · Stage: Iteration 9

**As a** returning buyer (Retailer or Customer), **I want** my most-visited categories surfaced first on the homepage, **so that** I can re-enter familiar territory without navigating the full category tree.


- **AC1** **Given** I am a returning buyer with prior purchase or category browsing history, **When** the marketplace homepage loads after login, **Then** up to 5 of my most frequently visited categories are displayed prominently as the primary category section of the page.
- **AC2** **Given** I am a first-time buyer with no prior browsing or purchase history, **When** the marketplace homepage loads, **Then** no frequent-categories section is rendered and the standard full category browser is promoted to the primary position.
- **AC3** **Given** I am a returning buyer who has visited fewer than 5 distinct categories (for example, only 2 categories), **When** the frequent-categories section renders, **Then** only the 2 categories I have actually visited are shown and no placeholder or empty slots are rendered.

### US-094

**In-place Subcategory Drill-down on Homepage** · [Source](../marketconnect_product_elaboration.md#L1022)

Delivery #95 · Source: US-NEW-002 · Stage: Iteration 9

**As a** buyer (Retailer or Customer), **I want** to drill into subcategories without leaving the homepage, **so that** I can navigate the category hierarchy and reach a results page in the fewest possible steps.


- **AC1** **Given** I am viewing the category browser on the homepage, **When** I click a top-level category that contains child subcategories, **Then** the category list is replaced in-place with the subcategories of that parent category, and the first item in the list is a back-navigation link labelled with the parent category name.
- **AC2** **Given** I have drilled into a subcategory list in-place on the homepage, **When** I click the parent category navigation item at the top of the list, **Then** the list returns in-place to the previous parent level.
- **AC3** **Given** I am viewing the category browser on the homepage, **When** I click a category or subcategory that has no child subcategories, **Then** I am navigated directly to the product results page for that category (`US-083`).

### US-095

**Grid / List View Toggle on Results Page** · [Source](../marketconnect_product_elaboration.md#L1030)

Delivery #96 · Source: US-NEW-003 · Stage: Iteration 9

**As a** buyer (Retailer or Customer), **I want** to toggle between grid and list views on the results page, **so that** I can choose the presentation that suits how I browse.


- **AC1** **Given** I navigate to a category or search results page, **When** the page first loads, **Then** product results are displayed in a multi-column grid layout by default.
- **AC2** **Given** I am viewing product results in the grid layout, **When** I click the list view toggle control, **Then** the results are redrawn in a single-column horizontal list layout without losing my active filters or page position.
- **AC3** **Given** I have toggled the results page to list view, **When** I click the grid view toggle control, **Then** the results return to the default grid layout.

### US-096

**Top N Parent Categories with See-All Expansion** · [Source](../marketconnect_product_elaboration.md#L1038)

Delivery #97 · Source: US-NEW-004 · Stage: Iteration 9

**As a** buyer (Retailer or Customer) browsing inventory, **I want** the most relevant parent categories surfaced first in the results sidebar with the option to expand to the full list, **so that** I can scan available categories quickly without being overwhelmed when the catalogue is large.

*(Includes `US-014` amendment criteria AC-014-10 and AC-014-11.)*


- **AC1** **Given** I am viewing the expanded filter sidebar on a results page (AC-014-10), **When** the Categories section renders, **Then** only the Top N parent categories (ranked by global popularity, not personalised; default Top 5 per `BR-NEW-005` / `Q24`) are displayed by default alongside a section-level "See all categories" toggle.
- **AC2** **Given** the Categories section is showing the Top N parent categories, **When** I click "See all categories", **Then** the full untruncated category list expands inline within the sidebar without opening any modal, overlay, or separate page.
- **AC3** **Given** I have expanded the full category list in the sidebar, **When** I select the collapse control, **Then** the section returns to displaying only the Top N parent categories.
- **AC4** **Given** I am viewing either the Top N list or the expanded full category list in the sidebar, **When** I click a parent category, **Then** its subcategories are revealed inline using the in-place drill-down behaviour (`US-094`).
- **AC5** **Given** I have drilled into a parent category's subcategories in the sidebar, **When** the sidebar renders in the drilled-down state, **Then** the parent-level slot budget remains fixed and does not rebalance for the duration of that drill-down session.
- **AC6** **Given** either the Categories section or the Retailers section (`US-097`) has a full list shorter than its baseline Top N slot count (AC-014-11), **When** the sidebar renders, **Then** the other section's visible default item count may expand dynamically up to the combined cap (default 10 per `BR-NEW-005` / `Q24`).

### US-097

**Retailer List with Previously-Used Pinned to Top** · [Source](../marketconnect_product_elaboration.md#L1050)

Delivery #98 · Source: US-NEW-005 · Stage: Iteration 9

**As a** returning buyer (Customer or Retailer), **I want** my previously-used sellers/retailers surfaced at the top of the seller filter, **so that** I can quickly select the counterparties I trust without scanning the full list.

*(Includes `US-014` amendment criteria AC-014-10 and AC-014-11.)*


- **AC1** **Given** I am a returning buyer who has placed at least one previous order, **When** I view the Retailers/Sellers section of the results filter sidebar, **Then** sellers I have previously ordered from are pinned at the top of the list, separated from the remaining sellers by a subtle visual divider.
- **AC2** **Given** my previously-used sellers are pinned above the divider, **When** I view the sellers listed below the divider, **Then** the remaining sellers are ordered alphabetically.
- **AC3** **Given** I am a first-time buyer with no prior order history, **When** I view the Retailers/Sellers section of the sidebar, **Then** a single alphabetical list is displayed with no pinned section and no visual divider.
- **AC4** **Given** the Retailers/Sellers section renders in the sidebar (AC-014-10), **When** it loads by default, **Then** only the Top N entries (default 5 per `Q24`) are displayed alongside a "See all retailers" toggle that expands the full list inline within the sidebar.
- **AC5** **Given** I interact with any entry in the Retailers/Sellers filter section, **When** I select or deselect entries, **Then** standard multi-select checkbox filter behaviour (`US-082`) is preserved.
- **AC6** **Given** I am a returning buyer whose count of previously-used sellers is smaller than the Top N baseline slot budget, **When** the section renders in its collapsed Top N state, **Then** all of my previously-used sellers are shown first above the divider, followed by alphabetical sellers below the divider up to the remaining Top N slot budget (and dynamic slot sharing up to the combined cap of 10 per AC-014-11 / `Q24`).

### US-100

**Customer Home Dashboard** · [Source](../marketconnect_product_elaboration.md#L1093)

Delivery #99 · Source: US-D05 · Stage: Iteration 9

**As a** Customer, **I want** a state-adaptive home dashboard that surfaces urgent buying-group actions or in-transit orders in its top zone and highlights Suggested Buying Groups below, **so that** I never miss a group commitment deadline and can easily discover active group buys `(inferred)`.


- **AC1** **Given** I land on my Customer Home Dashboard and have one or more pending action items (such as a buying group requiring my commitment confirmation, vote, or payment), **When** the state-adaptive top zone renders, **Then** it displays the single highest-priority pending action item inline together with a `+N more pending` affordance.
- **AC2** **Given** I have zero pending action items but have one or more orders currently in transit (`DISPATCHED`), **When** the state-adaptive top zone renders, **Then** it tracks and displays the most recent in-transit order with direct click-through to the order detail.
- **AC3** **Given** I have neither pending action items nor orders in transit, **When** the Customer Home Dashboard loads, **Then** the top zone displays a welcome message and the discovery zone becomes the primary visual focus.
- **AC4** **Given** the Customer Home Dashboard renders in any state, **When** the discovery zone loads below the top zone, **Then** Suggested Buying Groups (`US-106`) is retained as the dominant discovery placement alongside the Customer Dashboard discovery elements (`US-098`, `US-099`).
- **AC5** **Given** I view the left navigation rail on my Customer Home Dashboard, **When** the rail renders, **Then** it contains the 4 operational entries `Browse`, `Buying Groups`, `My Orders`, and `Local Sharing`, with no `Cart` entry in the rail (`US-061`).

### US-149

**Publish and Manage Local News Feed Updates** · [Source](../marketconnect_product_elaboration.md#L846)

Stage: Iteration 9

**As a** profile-complete Seller (Wholesaler or Retailer), **I want** to publish promotional updates, new-arrival notices, and local announcements to the Customer news feed (`US-099`), **so that** local and saved Customers stay informed about my offers.


- **AC1** **Given** I am a Seller with `profileComplete=true`, **When** I create a news feed post with a title, short body, optional linked `ProductListing`, target delivery region, and optional expiry date, **Then** the post appears in the Customer news feed (`US-099`) for Customers who have saved my business (`US-150`) or live in my target region.
- **AC2** **Given** I have published a news feed post, **When** I edit or unpublish/delete the post (or its expiry date passes), **Then** the update or removal is reflected immediately in Customer news feeds.
- **AC3** **Given** a Seller has `profileComplete=false` or is suspended (`US-139`), **When** they attempt to publish a news feed post, **Then** publishing is blocked and any previously published posts are hidden from Customers.

### US-150

**Save and Manage Preferred Retailers** · [Source](../marketconnect_product_elaboration.md#L1086)

Stage: Iteration 9

**As a** Customer, **I want** to save and unsave Retailers and Wholesalers I buy from or like, **so that** their updates appear in my news feed (`US-099`) and I can return to them from my dashboard (`US-098`).


- **AC1** **Given** I am viewing a Seller's profile or seller popover on a product detail page (`US-084`), **When** I click `Save Retailer`, **Then** the Seller is added to my Saved Retailers list on my Customer Dashboard (`US-098`) and their posts (`US-149`) are prioritised in my news feed (`US-099`).
- **AC2** **Given** I have saved one or more Sellers, **When** I click `Unsave` from my dashboard or the Seller's profile, **Then** the Seller is immediately removed from my Saved Retailers list.

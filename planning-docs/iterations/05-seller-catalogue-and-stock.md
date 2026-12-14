# Iteration 5 — Seller catalogue and stock

[Roadmap](README.md) · [Iteration 4](04-commercial-roles-and-account-controls.md) · [Iteration 6](06-discovery-and-seller-onboarding.md) · [Coverage](coverage.md)

**Sellers can prepare products, set prices and control availability.**

10 stories · 54 acceptance criteria · L estimated effort

Requires role permissions and business details. Enforce the publication restriction now. The fuller onboarding experience follows in 6 and buyer-specific Location overrides in 13–14.

## Walkthrough

1. Save a draft with an incomplete profile. Complete the required business details and publish a product with images, category and VAT rate. Compare Wholesaler tiers with Retailer pricing.
2. Set delivery regions, shipping rules and the Wholesaler minimum order value. Set stock and a low-stock threshold, cross it and inspect the inventory panel.
3. Try reducing stock below reserved units. Take stock to zero, replenish and check visibility. Deactivate the product. Repeat with reservations after checkout exists.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-062](#us-062) · Create a Product Listing — Must\* · M
- [ ] [US-063](#us-063) · Manage Product Images — Must\* · M
- [ ] [US-064](#us-064) · Configure Tiered and Role-Based Pricing — Must\* · L
- [ ] [US-065](#us-065) · Manage Inventory Levels and Visibility — Must\* · M
- [ ] [US-066](#us-066) · Edit and Deactivate a Product Listing — Must\* · M
- [ ] [US-067](#us-067) · Draft Product State for Incomplete Sellers — Must\* · L
- [ ] [US-068](#us-068) · Set Available Stock Quantity — Must\* · L
- [ ] [US-069](#us-069) · Set Low-Stock Threshold and Receive Alerts — Must\* · L
- [ ] [US-070](#us-070) · View Inventory Panel for a Product — Must\* · M
- [ ] [US-148](#us-148) · Configure Delivery Regions, Shipping Rules, and Minimum Order Value — Must · M

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-056](04-commercial-roles-and-account-controls.md#us-056) AC3 | [US-067](05-seller-catalogue-and-stock.md#us-067) · Draft Product State for Incomplete Sellers | Iteration 5 |

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-064](05-seller-catalogue-and-stock.md#us-064) AC1 | [US-145](13-territories-visits-and-opportunities.md#us-145) · Create and Manage Trade Locations and Location Buyers | Iteration 13 |
| [US-065](05-seller-catalogue-and-stock.md#us-065) AC4 | [US-151](06-discovery-and-seller-onboarding.md#us-151) · Register for Out-of-Stock Product Alerts | Iteration 6 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC1 | [US-082](06-discovery-and-seller-onboarding.md#us-082) · Filter Search Results | Iteration 6 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC1 | [US-086](07-marketplace-checkout.md#us-086) · Place an Order via Invoice Checkout | Iteration 7 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC2 | [US-086](07-marketplace-checkout.md#us-086) · Place an Order via Invoice Checkout | Iteration 7 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-145](13-territories-visits-and-opportunities.md#us-145) · Create and Manage Trade Locations and Location Buyers | Iteration 13 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-122](14-assisted-and-direct-trade-orders.md#us-122) · Place an Order on Behalf of a Customer/Location | Iteration 14 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-126](14-assisted-and-direct-trade-orders.md#us-126) · Location Buyer Places a Direct Order | Iteration 14 |
| [US-148](05-seller-catalogue-and-stock.md#us-148) AC3 | [US-127](14-assisted-and-direct-trade-orders.md#us-127) · Individual Customer Places a Direct Order | Iteration 14 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-062

**Create a Product Listing** · [Source](../marketconnect_product_elaboration.md#L624)

Delivery #60 · Source: CD-001 · Stage: Iteration 5

**As a** Wholesaler (or Retailer acting as a seller), **I want** to create a new product listing with essential details, **so that** buyers can discover and evaluate my products.


- **AC1** **Given** I am authenticated in a seller role (Wholesaler or Retailer), **When** I open the create product listing form, **Then** the form captures product name, category, description, SKU, unit of measure, minimum order quantity (MOQ), and VAT rate (defaulting to 23% per `Q21`, supporting reduced/zero rates).
- **AC2** **Given** I save a new product listing as a Draft, **When** any buyer searches or browses the marketplace, **Then** the Draft listing is not visible to buyers until I explicitly publish it.
- **AC3** **Given** I have created a product listing without uploading any product image, **When** I attempt to publish the listing, **Then** publishing is blocked with an error stating that at least one product image is required.
- **AC4** **Given** I enter a SKU that already exists on another product listing within my own seller catalogue, **When** I attempt to save the listing, **Then** the duplicate SKU is rejected with a validation error.
- **AC5** **Given** I am selecting a category while creating or editing a listing, **When** no existing category fits my product, **Then** I am able to create a new category freely.

### US-063

**Manage Product Images** · [Source](../marketconnect_product_elaboration.md#L634)

Delivery #61 · Source: CD-002 · Stage: Iteration 5

**As a** Wholesaler (or Retailer acting as a seller), **I want** to upload, reorder, and remove images for my listings, **so that** buyers can see my products clearly.


- **AC1** **Given** I am managing images for one of my product listings, **When** I upload valid image files (JPG, PNG, or WebP format up to 10 MB each), **Then** the images are accepted up to a maximum of 10 images per listing.
- **AC2** **Given** my product listing has multiple uploaded images, **When** I reorder the images, **Then** the new order is saved and the first image in sequence is used as the primary product thumbnail.
- **AC3** **Given** I attempt to upload a file in an unsupported format or larger than 10 MB, **When** the upload is validated, **Then** the file is rejected with a specific error message stating the format or size violation.
- **AC4** **Given** my product listing is currently Published and has only one image remaining, **When** I remove that sole image, **Then** the product listing automatically reverts to Draft status and leaves buyer-facing discovery.

### US-064

**Configure Tiered and Role-Based Pricing** · [Source](../marketconnect_product_elaboration.md#L643)

Delivery #62 · Source: CD-003 · Stage: Iteration 5

**As a** Wholesaler, **I want** to configure multiple pricing tiers based on quantity and buyer role, **so that** different buyer segments see appropriate pricing.


- **AC1** **Given** I am a Wholesaler editing pricing on a product listing, **When** I configure pricing, **Then** I can set a base unit price, volume quantity tiers, and optional role-specific price overrides for all 4 buyer roles (plus per-Location overrides via `US-145`).
- **AC2** **Given** a product listing has role-specific pricing configured, **When** a buyer views the product in search, browse, or detail views, **Then** the buyer sees only the price and tiers applicable to their currently active role and other roles' pricing is never exposed.
- **AC3** **Given** I am configuring volume pricing tiers on a listing, **When** I enter a higher-quantity tier whose unit price is greater than a lower-quantity tier's unit price, **Then** the configuration is rejected at save time with a validation error.
- **AC4** **Given** I configure a promotional price with a start date and end date, **When** the current date is within the promotional window, **Then** the promotional price is displayed with a "Sale" indicator, and standard pricing resumes automatically once the end date passes.
- **AC5** **Given** I am logged in as a Retailer (rather than a Wholesaler) creating or editing a listing, **When** I view the pricing configuration options, **Then** only a standard unit price and an optional sale price are offered—tiered volume pricing and role-based pricing are not available to Retailers.

### US-065

**Manage Inventory Levels and Visibility** · [Source](../marketconnect_product_elaboration.md#L653)

Delivery #63 · Source: CD-004 · Stage: Iteration 5

**As a** Wholesaler (or Retailer acting as a seller), **I want** to update stock levels with low-inventory alerts and auto-visibility management, **so that** buyers are never presented with products I cannot fulfil.


- **AC1** **Given** I am managing inventory for a product listing, **When** I configure inventory settings, **Then** I can set the available stock quantity, a low-stock alert threshold, and an auto-hide toggle.
- **AC2** **Given** I have set a low-stock alert threshold on a listing, **When** available stock falls to or below that threshold, **Then** an in-app notification and (if enabled per `US-037`) an email notification are sent to me.
- **AC3** **Given** I have enabled the auto-hide toggle on a product listing, **When** available stock reaches zero, **Then** the listing is automatically hidden from buyer search results.
- **AC4** **Given** a product listing is currently marked Out of Stock, **When** I restock the available quantity to a value above zero, **Then** the listing status automatically restores to Active and triggers any registered buyer restock alerts (`US-151`).
- **AC5** **Given** I want to temporarily stop selling a product that still has positive stock, **When** I manually set the listing status to Paused, **Then** the listing is hidden from buyers without zeroing out the recorded stock quantity.

### US-066

**Edit and Deactivate a Product Listing** · [Source](../marketconnect_product_elaboration.md#L663)

Delivery #64 · Source: CD-005 · Stage: Iteration 5

**As a** Wholesaler (or Retailer acting as a seller), **I want** to edit any field of an existing listing and deactivate listings I no longer sell, **so that** my catalogue remains accurate without deleting and recreating.


- **AC1** **Given** I own a published product listing, **When** I edit any of its fields and save, **Then** the changes take effect immediately on the published listing.
- **AC2** **Given** I own an active product listing, **When** I change its status to Paused or Draft, **Then** the listing is deactivated from buyer discovery without being deleted.
- **AC3** **Given** I own a product listing that has no open orders against it, **When** I choose to permanently delete the listing and confirm the prompt, **Then** the listing is permanently deleted from my catalogue.
- **AC4** **Given** I own a product listing that has one or more open (unfulfilled and uncancelled) orders, **When** I attempt to permanently delete the listing, **Then** deletion is blocked until all open orders for that listing are fulfilled or cancelled.

### US-067

**Draft Product State for Incomplete Sellers** · [Source](../marketconnect_product_elaboration.md#L672)

Delivery #65 · Source: US-D08 · Stage: Iteration 5

**As a** Wholesaler with an incomplete profile, **I want** to create products stored as drafts while I complete my profile, **so that** I can prepare my catalogue and have products automatically become listable when my profile is complete.


- **AC1** **Given** I am a Wholesaler with an incomplete business profile (`profileComplete=false`), **When** I create a new product, **Then** the product is persisted with state `DRAFT` and does not enter the standard `ACTIVE` listing flow.
- **AC2** **Given** I have created draft products while my profile is incomplete, **When** I view my own product catalogue management page, **Then** the draft products are visible to me with a clear visual `DRAFT` indicator.
- **AC3** **Given** I have draft products under an incomplete profile, **When** any buyer performs a search, category browse, or views a suggestion surface, **Then** my draft products never appear in any buyer-facing surface.
- **AC4** **Given** I have draft products and I complete all required business profile fields so that my profile transitions to `profileComplete=true`, **When** the transition occurs, **Then** my eligible draft products automatically transition to the equivalent of `ACTIVE` in the product lifecycle.
- **AC5** **Given** my business profile is already complete (`profileComplete=true`) and I create a new product, **When** the product is saved, **Then** it follows the standard product lifecycle (`US-062`), as the forced `DRAFT` state is strictly an artefact of profile incompleteness.
- **AC6** **Given** I have draft products and my business profile remains incomplete, **When** I edit any of those draft products, **Then** my edits are saved and the product remains in `DRAFT` state until my profile is completed.

### US-068

**Set Available Stock Quantity** · [Source](../marketconnect_product_elaboration.md#L683)

Delivery #66 · Source: SM-027 · Stage: Iteration 5

**As a** verified Seller (Wholesaler or Retailer), **I want** to set the available stock quantity for one of my products, **so that** buyers only see inventory I can actually fulfil.


- **AC1** **Given** I navigate to the inventory panel for one of my products, **When** I enter a valid new quantity and confirm, **Then** `quantityAvailable` is updated, `lastUpdatedAt` is refreshed, the updated quantity becomes visible on the product listing within 5 seconds, and the `stockStatus` badge reflects the new status immediately.
- **AC2** **Given** `quantityReserved` is 8 on my product, **When** I attempt to set `quantityAvailable` to a value less than 8, **Then** the update is rejected with a modal displaying the current `quantityReserved` value (8) and prompting me to re-enter a valid quantity at or above the reserved floor.
- **AC3** **Given** my product status is `DRAFT`, **When** I enter a valid stock quantity and confirm, **Then** the quantity is saved successfully so that I can pre-position stock before publishing.
- **AC4** **Given** I attempt to submit a stock quantity update for a product that I do not own, **When** the request is processed, **Then** access is denied and no change is persisted.
- **AC5** **Given** I enter a non-numeric value or a negative number into the stock quantity field, **When** validation runs, **Then** the form rejects the input inline and does not submit.
- **AC6** **Given** the quantity-available quick-edit field is active, **When** the field renders, **Then** it enforces a visible minimum floor equal to the current `quantityReserved`, displayed as an inline hint.
- **AC7** **Given** `quantityAvailable` is 0 and no stock quantity has ever been set on the product, **When** I view the inventory panel, **Then** a warning message is displayed: "No stock set — buyers will see this product as out of stock until you add a quantity."
- **AC8** **Given** I submit a valid stock quantity update, **When** the request fails due to a communication or system error, **Then** an inline message or toast is displayed prompting me to try again without interrupting me with a blocking modal.

### US-069

**Set Low-Stock Threshold and Receive Alerts** · [Source](../marketconnect_product_elaboration.md#L696)

Delivery #67 · Source: SM-028 · Stage: Iteration 5

**As a** verified Seller (Wholesaler or Retailer), **I want** to set a low-stock threshold for a product, **so that** I receive an alert before I run out of stock and can reorder in time.


- **AC1** **Given** I am on the inventory panel for one of my products, **When** I update the `lowStockThreshold` value to a positive integer and confirm, **Then** the new threshold is saved and reflected immediately.
- **AC2** **Given** `lowStockThreshold` is set to 20 and my email notifications are enabled, **When** a sale reduces sellable quantity to 20 (at or below the threshold), **Then** `stockStatus` transitions to `LOW_STOCK` and I receive both an in-app notification and an email containing the product name, current sellable quantity, and a direct link to the inventory panel.
- **AC3** **Given** `lowStockThreshold` is set to 20 but my email notifications for low stock are disabled, **When** sellable quantity hits or falls below the threshold, **Then** only an in-app notification fires and no email is sent.
- **AC4** **Given** a product previously crossed into `LOW_STOCK` and was subsequently restocked above the threshold, **When** a later sale again reduces sellable quantity to at or below the threshold, **Then** a new low-stock notification fires.
- **AC5** **Given** `stockStatus` is currently `LOW_STOCK`, **When** I restock the product so that sellable quantity rises above `lowStockThreshold`, **Then** `stockStatus` transitions to `IN_STOCK` and no alert fires for the restock action itself.
- **AC6** **Given** I am editing the low-stock threshold field, **When** I enter `0`, **Then** the input is rejected inline with the message "Low-stock threshold must be at least 1".
- **AC7** **Given** a new product has just been created without an explicit low-stock threshold specified, **When** the product is persisted, **Then** `lowStockThreshold` defaults to `10`.
- **AC8** **Given** I activate the low-stock threshold quick-edit field, **When** the field enters edit mode, **Then** contextual information is surfaced alongside the input showing current sellable quantity, current `stockStatus`, and average sales velocity (units per month).
- **AC9** **Given** I click a link inside a low-stock notification to open the inventory panel, **When** the inventory panel loads, **Then** the `stockStatus` badge reflects the current `LOW_STOCK` state directly with no additional interstitial or modal shown.

### US-070

**View Inventory Panel for a Product** · [Source](../marketconnect_product_elaboration.md#L710)

Delivery #68 · Source: SM-029 · Stage: Iteration 5

**As a** verified Seller (Wholesaler or Retailer), **I want** to view a dedicated inventory panel for one of my products, **so that** I can assess current stock status and take action if needed.

*(Amended per Decision Q23: product variants and auto-calculated incoming stock are deferred to a future iteration and omitted from the initial inventory panel.)*


- **AC1** **Given** I navigate to the inventory panel for one of my products, **When** the page loads, **Then** the header region displays the product name and SKU.
- **AC2** **Given** the inventory panel has loaded, **When** I view the primary inventory surface, **Then** I can see the `stockStatus` badge, `quantityAvailable`, and `quantityReserved` (read-only).
- **AC3** **Given** the inventory panel has loaded, **When** I view the secondary inventory surface, **Then** I can see the `lowStockThreshold` and average sales velocity (units per month).
- **AC4** **Given** I arrived at the inventory panel from my product list, **When** I view the panel navigation controls, **Then** a back navigation control is available that returns me to my product list.
- **AC5** **Given** I attempt to navigate to the inventory panel for a product I do not own, **When** the request is processed, **Then** access is denied and the panel is not displayed.

### US-148

**Configure Delivery Regions, Shipping Rules, and Minimum Order Value** · [Source](../marketconnect_product_elaboration.md#L721)

Stage: Iteration 5 · Decision: Q22

**As a** Seller (Wholesaler or Retailer), **I want** to configure my supported delivery regions, shipping charges, and (for Wholesalers) Minimum Order Value (MOV), **so that** buyers can filter by delivery region (`US-082`), see accurate per-seller shipping at checkout (`US-086`), and respect channel order minimums (`US-122`, `US-126`).


- **AC1** **Given** I am a Seller on my Shipping & Fulfilment Settings page, **When** I select one or more delivery regions (counties/regions) and define shipping rules (flat fee, optional free-shipping threshold, or collection-only), **Then** my active products match buyer delivery-region filters (`US-082`) and calculate per-seller shipping automatically at checkout (`US-086`).
- **AC2** **Given** a buyer's delivery address lies outside my configured delivery regions, **When** the buyer proceeds to checkout (`US-086`), **Then** checkout flags my items as undeliverable to that address and blocks placement until the address changes or my items are removed.
- **AC3** **Given** I am a Wholesaler configuring commercial order rules, **When** I set a default Minimum Order Value (MOV) (and optional per-Location override in `US-145`), **Then** assisted (`US-122`) and direct account (`US-126`, `US-127`) orders below that value are rejected at submission.

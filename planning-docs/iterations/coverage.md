# Story and acceptance coverage

[Roadmap](README.md) · [User types](../marketconnect_product_elaboration.md#L6) · [Glossary](../marketconnect_product_elaboration.md#L1522) · [Entities and relationships](../marketconnect_product_elaboration.md#L1562) · [Candidate contexts](../marketconnect_product_elaboration.md#L1727) · [Decisions](../marketconnect_product_elaboration.md#L1740)

Each source ID maps unchanged to one planned story. Follow its ID to the original record or its title to the stage document. AC1 through the last number are consecutive source bullets within that story. Embedded amendment IDs remain in the text. A stage is a scope assignment, not a completion claim.

Context labels shorten the eight candidate groups in section 6. Per-story grouping is interpretive. Entities follow the explicit links in section 5, with a dagger for suggested associations where no entity cites that story. Source effort and a formal dependency list are **Not specified**. See the stage introductions and cross-stage checks for inferred dependencies.

## Existing splits

No new splits are needed. Both parts below retain their own criteria and the shared rules from the original exchange, review, loan or account.

| Earlier source | MVP | Later scope |
|---|---|---|
| US-06 | Named review US-019 | 1 · Dispute deferral and outcome US-028 |
| US-13 | Return and extension US-020 | 1 · Overdue claim US-029 |
| US-12 | Two confirmations US-017 | 2 · Payment gate US-033 |
| US-33 | Cancellation US-021 | 2 · Paid refund US-034 |
| IA-008 | Protected routes US-046 | 4 · Commercial permissions US-060 |

US-002 and US-051 share registration. US-059 extends US-009. US-100 supplies the page structure for US-098 and US-099. Keep both sets of requirements in each case.

## MVP — Local lending and produce sharing

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-001](../marketconnect_product_elaboration.md#L30) | [Browse local listings without an account](00-mvp.md#us-001) | AC1–3 | Community discovery | MemberProfile, SharingListing | M |
| [US-002](../marketconnect_product_elaboration.md#L38) | [Create an account (Member registration on shared spine)](00-mvp.md#us-002) | AC1–5 | Identity and trust | Account | M |
| [US-003](../marketconnect_product_elaboration.md#L49) | [Be prompted to join at the point of acting](00-mvp.md#us-003) | AC1–2 | Identity and trust | Account† | S |
| [US-005](../marketconnect_product_elaboration.md#L83) | [Verify my identity or address (admin-reviewed)](00-mvp.md#us-005) | AC1–5 | Identity and trust | MemberProfile, VerificationSubmission | M |
| [US-006](../marketconnect_product_elaboration.md#L93) | [Report a listing or a Member](00-mvp.md#us-006) | AC1–3 | Safety and reputation | ModerationReport | M |
| [US-007](../marketconnect_product_elaboration.md#L101) | [List surplus produce](00-mvp.md#us-007) | AC1–3 | Community discovery | SharingListing | M |
| [US-008](../marketconnect_product_elaboration.md#L109) | [View my in-app activity and alerts](00-mvp.md#us-008) | AC1–4 | Identity and trust | InAppAlert | M |
| [US-009](../marketconnect_product_elaboration.md#L118) | [Delete my account](00-mvp.md#us-009) | AC1–4 | Identity and trust | Account | L |
| [US-010](../marketconnect_product_elaboration.md#L128) | [See distance alongside trust signals](00-mvp.md#us-010) | AC1–3 | Community discovery | MemberProfile | M |
| [US-051](../marketconnect_product_elaboration.md#L511) | [Register a New Account](00-mvp.md#us-051) | AC1–5 | Identity and trust | Account | L |
| [US-052](../marketconnect_product_elaboration.md#L522) | [Verify Email Address (Email Confirmed)](00-mvp.md#us-052) | AC1–4 | Identity and trust | Account | M |
| [US-053](../marketconnect_product_elaboration.md#L532) | [Log In to the Platform](00-mvp.md#us-053) | AC1–5 | Identity and trust | Account | M |
| [US-011](../marketconnect_product_elaboration.md#L136) | [List an item for lending](00-mvp.md#us-011) | AC1–4 | Community discovery | SharingListing | M |
| [US-012](../marketconnect_product_elaboration.md#L145) | [Search listings by proximity and kind](00-mvp.md#us-012) | AC1–3 | Community discovery | SharingListing | M |
| [US-013](../marketconnect_product_elaboration.md#L153) | [Request a listing](00-mvp.md#us-013) | AC1–5 | Exchanges and loans | ListingRequest | M |
| [US-014](../marketconnect_product_elaboration.md#L163) | [Respond to a request](00-mvp.md#us-014) | AC1–4 | Exchanges and loans | ListingRequest, Exchange | M |
| [US-015](../marketconnect_product_elaboration.md#L172) | [Negotiate terms in a conversation](00-mvp.md#us-015) | AC1–4 | Exchanges and loans | Exchange | M |
| [US-016](../marketconnect_product_elaboration.md#L181) | [Edit a listing](00-mvp.md#us-016) | AC1–3 | Community discovery | SharingListing | M |
| [US-054](../marketconnect_product_elaboration.md#L542) | [Reset Forgotten Password](00-mvp.md#us-054) | AC1–4 | Identity and trust | Account | M |
| [US-055](../marketconnect_product_elaboration.md#L551) | [Log Out and Session Expiry](00-mvp.md#us-055) | AC1–3 | Identity and trust | Account | M |
| [US-046](../marketconnect_product_elaboration.md#L447) | [Authenticated-route protection and out-of-scope request rejection](00-mvp.md#us-046) | AC1–2 | Identity and trust | Account† | L |
| [US-047](../marketconnect_product_elaboration.md#L455) | [Review the verification queue](00-mvp.md#us-047) | AC1–5 | Identity and trust, Safety and reputation | VerificationSubmission | M |
| [US-048](../marketconnect_product_elaboration.md#L465) | [Suspend or reinstate a Member](00-mvp.md#us-048) | AC1–4 | Identity and trust, Safety and reputation | Loan | M |
| [US-043](../marketconnect_product_elaboration.md#L417) | [Triage a report](00-mvp.md#us-043) | AC1–4 | Safety and reputation | ModerationReport | M |
| [US-044](../marketconnect_product_elaboration.md#L426) | [Resolve a report](00-mvp.md#us-044) | AC1–3 | Safety and reputation | ModerationReport | M |
| [US-017](../marketconnect_product_elaboration.md#L189) | [Two-party handover confirmation and loan clock](00-mvp.md#us-017) | AC1–3 | Exchanges and loans | Exchange, Loan | M |
| [US-018](../marketconnect_product_elaboration.md#L198) | [See what I hold and when it is due](00-mvp.md#us-018) | AC1–3 | Exchanges and loans | Loan | M |
| [US-019](../marketconnect_product_elaboration.md#L206) | [Rate and review a completed exchange (core)](00-mvp.md#us-019) | AC1–3 | Safety and reputation | MemberProfile, SharingReview | M |
| [US-020](../marketconnect_product_elaboration.md#L215) | [Confirm return, overdue flag and Sharer-side extension](00-mvp.md#us-020) | AC1–3 | Exchanges and loans | Loan | M |
| [US-021](../marketconnect_product_elaboration.md#L224) | [Cancel before handover (core)](00-mvp.md#us-021) | AC1–3 | Exchanges and loans | Exchange | M |

## Iteration 1 — Claims and member trust

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-022](../marketconnect_product_elaboration.md#L233) | [Vouch for another Member](01-claims-and-member-trust.md#us-022) | AC1–3 | Identity and trust | Vouch | M |
| [US-023](../marketconnect_product_elaboration.md#L241) | [Report damage, loss, or non-return](01-claims-and-member-trust.md#us-023) | AC1–3 | Exchanges and loans | Claim | M |
| [US-024](../marketconnect_product_elaboration.md#L249) | [Agree a handover method](01-claims-and-member-trust.md#us-024) | AC1–2 | Exchanges and loans | Exchange | S |
| [US-045](../marketconnect_product_elaboration.md#L434) | [Resolve a damage, loss, or non-return claim](01-claims-and-member-trust.md#us-045) | AC1–4 | Exchanges and loans, Safety and reputation | Claim | L |
| [US-025](../marketconnect_product_elaboration.md#L256) | [Extend an active loan by mutual agreement](01-claims-and-member-trust.md#us-025) | AC1–4 | Exchanges and loans | Loan | M |
| [US-026](../marketconnect_product_elaboration.md#L265) | [Export my data](01-claims-and-member-trust.md#us-026) | AC1–3 | Identity and trust | Account† | M |
| [US-027](../marketconnect_product_elaboration.md#L273) | [Block a Member](01-claims-and-member-trust.md#us-027) | AC1–3 | Identity and trust | MemberProfile† | M |
| [US-028](../marketconnect_product_elaboration.md#L281) | [Dispute outcome on profiles and review deferral during disputes](01-claims-and-member-trust.md#us-028) | AC1–2 | Safety and reputation | Claim, SharingReview | S |
| [US-029](../marketconnect_product_elaboration.md#L289) | [Raise a claim from an overdue loan](01-claims-and-member-trust.md#us-029) | AC1 | Exchanges and loans | Loan, Claim | S |

## Iteration 2 — Paid exchanges

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-030](../marketconnect_product_elaboration.md#L296) | [Pay through the platform](02-paid-exchanges.md#us-030) | AC1–5 | Exchanges and loans | SharingPayment | L |
| [US-031](../marketconnect_product_elaboration.md#L306) | [Set up payouts and receive funds](02-paid-exchanges.md#us-031) | AC1–4 | Exchanges and loans | SharingPayment | L |
| [US-032](../marketconnect_product_elaboration.md#L315) | [Refund a payment](02-paid-exchanges.md#us-032) | AC1–4 | Exchanges and loans | SharingPayment | M |
| [US-049](../marketconnect_product_elaboration.md#L474) | [Commission capture on platform payments](02-paid-exchanges.md#us-049) | AC1–3 | Exchanges and loans | SharingPayment | M |
| [US-033](../marketconnect_product_elaboration.md#L324) | [Payment gate on handover confirmation](02-paid-exchanges.md#us-033) | AC1 | Exchanges and loans | Exchange, SharingPayment | S |
| [US-034](../marketconnect_product_elaboration.md#L331) | [Refund on cancelling a paid exchange](02-paid-exchanges.md#us-034) | AC1 | Exchanges and loans | Exchange, SharingPayment | S |

## Iteration 3 — Skills and community projects

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-035](../marketconnect_product_elaboration.md#L338) | [Offer time or skills](03-skills-and-community-projects.md#us-035) | AC1–3 | Community discovery | SharingListing, Exchange | M |
| [US-038](../marketconnect_product_elaboration.md#L367) | [Create a project](03-skills-and-community-projects.md#us-038) | AC1–3 | Community discovery | SharingReview, CommunityProject | M |
| [US-039](../marketconnect_product_elaboration.md#L375) | [Manage volunteer commitments](03-skills-and-community-projects.md#us-039) | AC1–2 | Community discovery | CommunityProject | S |
| [US-040](../marketconnect_product_elaboration.md#L386) | [Find and commit to a project](03-skills-and-community-projects.md#us-040) | AC1–4 | Community discovery | CommunityProject | M |
| [US-041](../marketconnect_product_elaboration.md#L395) | [Withdraw a commitment](03-skills-and-community-projects.md#us-041) | AC1–2 | Community discovery | CommunityProject | S |
| [US-042](../marketconnect_product_elaboration.md#L406) | [Vouch for a newcomer with no history](03-skills-and-community-projects.md#us-042) | AC1–2 | Safety and reputation | Vouch | S |
| [US-036](../marketconnect_product_elaboration.md#L346) | [Register interest in an on-loan item](03-skills-and-community-projects.md#us-036) | AC1–3 | Community discovery | SharingListing | M |
| [US-147](../marketconnect_product_elaboration.md#L499) | [Assign and Revoke Community Champion Status](03-skills-and-community-projects.md#us-147) | AC1–3 | Identity and trust, Safety and reputation | MemberProfile | M |

## Iteration 4 — Commercial roles and account controls

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-037](../marketconnect_product_elaboration.md#L354) | [Email notifications and preferences](04-commercial-roles-and-account-controls.md#us-037) | AC1–4 | Identity and trust | InAppAlert | L |
| [US-056](../marketconnect_product_elaboration.md#L559) | [Select and Assign Roles to Account](04-commercial-roles-and-account-controls.md#us-056) | AC1–5 | Identity and trust | Account, BusinessProfile | L |
| [US-057](../marketconnect_product_elaboration.md#L570) | [Switch Active Role Within a Session](04-commercial-roles-and-account-controls.md#us-057) | AC1–5 | Identity and trust | Account | M |
| [US-058](../marketconnect_product_elaboration.md#L580) | [Manage Account Profile](04-commercial-roles-and-account-controls.md#us-058) | AC1–4 | Identity and trust | Account, BusinessProfile | M |
| [US-059](../marketconnect_product_elaboration.md#L589) | [Deactivate or Close Account](04-commercial-roles-and-account-controls.md#us-059) | AC1–4 | Identity and trust | Account | M |
| [US-060](../marketconnect_product_elaboration.md#L599) | [Commerce role permissions and role-switch propagation](04-commercial-roles-and-account-controls.md#us-060) | AC1–4 | Identity and trust | Account | L |
| [US-061](../marketconnect_product_elaboration.md#L609) | [Authenticated User Navigation Chrome](04-commercial-roles-and-account-controls.md#us-061) | AC1–6 | Identity and trust | InAppAlert | L |
| [US-139](../marketconnect_product_elaboration.md#L491) | [Cascade Member Suspension Across Commercial Roles](04-commercial-roles-and-account-controls.md#us-139) | AC1–3 | Identity and trust, Safety and reputation | Account | M |

## Iteration 5 — Seller catalogue and stock

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-062](../marketconnect_product_elaboration.md#L624) | [Create a Product Listing](05-seller-catalogue-and-stock.md#us-062) | AC1–5 | Catalogue and stock | Category, ProductListing | M |
| [US-063](../marketconnect_product_elaboration.md#L634) | [Manage Product Images](05-seller-catalogue-and-stock.md#us-063) | AC1–4 | Catalogue and stock | ProductListing | M |
| [US-064](../marketconnect_product_elaboration.md#L643) | [Configure Tiered and Role-Based Pricing](05-seller-catalogue-and-stock.md#us-064) | AC1–5 | Catalogue and stock | ProductListing, PricingConfiguration | L |
| [US-065](../marketconnect_product_elaboration.md#L653) | [Manage Inventory Levels and Visibility](05-seller-catalogue-and-stock.md#us-065) | AC1–5 | Catalogue and stock | ProductListing, StockInventory | M |
| [US-066](../marketconnect_product_elaboration.md#L663) | [Edit and Deactivate a Product Listing](05-seller-catalogue-and-stock.md#us-066) | AC1–4 | Catalogue and stock | ProductListing | M |
| [US-067](../marketconnect_product_elaboration.md#L672) | [Draft Product State for Incomplete Sellers](05-seller-catalogue-and-stock.md#us-067) | AC1–6 | Catalogue and stock | ProductListing | L |
| [US-068](../marketconnect_product_elaboration.md#L683) | [Set Available Stock Quantity](05-seller-catalogue-and-stock.md#us-068) | AC1–8 | Catalogue and stock | StockInventory | L |
| [US-069](../marketconnect_product_elaboration.md#L696) | [Set Low-Stock Threshold and Receive Alerts](05-seller-catalogue-and-stock.md#us-069) | AC1–9 | Catalogue and stock | StockInventory | L |
| [US-070](../marketconnect_product_elaboration.md#L710) | [View Inventory Panel for a Product](05-seller-catalogue-and-stock.md#us-070) | AC1–5 | Catalogue and stock | StockInventory | M |
| [US-148](../marketconnect_product_elaboration.md#L721) | [Configure Delivery Regions, Shipping Rules, and Minimum Order Value](05-seller-catalogue-and-stock.md#us-148) | AC1–3 | Identity and trust, Catalogue and stock | BusinessProfile | M |

## Iteration 6 — Discovery and seller onboarding

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-081](../marketconnect_product_elaboration.md#L868) | [Search the Product Catalogue](06-discovery-and-seller-onboarding.md#us-081) | AC1–5 | Catalogue and stock | ProductListing | L |
| [US-082](../marketconnect_product_elaboration.md#L878) | [Filter Search Results](06-discovery-and-seller-onboarding.md#us-082) | AC1–6 | Catalogue and stock | ProductListing | L |
| [US-083](../marketconnect_product_elaboration.md#L890) | [Browse Products by Category](06-discovery-and-seller-onboarding.md#us-083) | AC1–5 | Catalogue and stock | Category, ProductListing | M |
| [US-084](../marketconnect_product_elaboration.md#L900) | [View a Product Detail Page](06-discovery-and-seller-onboarding.md#us-084) | AC1–6 | Catalogue and stock | ProductListing, PricingConfiguration | L |
| [US-071](../marketconnect_product_elaboration.md#L729) | [Stub Dashboard for Incomplete Sellers](06-discovery-and-seller-onboarding.md#us-071) | AC1–9 | Identity and trust | BusinessProfile | L |
| [US-072](../marketconnect_product_elaboration.md#L743) | [Profile Completeness as Listing Eligibility](06-discovery-and-seller-onboarding.md#us-072) | AC1–6 | Identity and trust | BusinessProfile | L |
| [US-073](../marketconnect_product_elaboration.md#L754) | [Role-Aware Onboarding Routing](06-discovery-and-seller-onboarding.md#us-073) | AC1–6 | Identity and trust | BusinessProfile† | L |
| [US-151](../marketconnect_product_elaboration.md#L912) | [Register for Out-of-Stock Product Alerts](06-discovery-and-seller-onboarding.md#us-151) | AC1–3 | Catalogue and stock | ProductListing | M |

## Iteration 7 — Marketplace checkout

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-085](../marketconnect_product_elaboration.md#L920) | [Add Products to Cart](07-marketplace-checkout.md#us-085) | AC1–4 | Commerce and invoices | PricingConfiguration, Cart | M |
| [US-074](../marketconnect_product_elaboration.md#L765) | [Seller Configures Credit Terms and Limits](07-marketplace-checkout.md#us-074) | AC1–6 | Commerce and invoices | BuyerCreditAccount | L |
| [US-086](../marketconnect_product_elaboration.md#L930) | [Place an Order via Invoice Checkout](07-marketplace-checkout.md#us-086) | AC1–8 | Commerce and invoices | BuyerCreditAccount, Cart, Order | L |
| [US-075](../marketconnect_product_elaboration.md#L776) | [Invoice Generation and Delivery](07-marketplace-checkout.md#us-075) | AC1–4 | Commerce and invoices | Invoice, CreditNote | L |
| [US-087](../marketconnect_product_elaboration.md#L944) | [View Order History and Status](07-marketplace-checkout.md#us-087) | AC1–5 | Commerce and invoices | Order, Invoice | M |
| [US-004](../marketconnect_product_elaboration.md#L60) | [Inline Address Capture during Checkout](07-marketplace-checkout.md#us-004) | AC1–6 | Commerce and invoices | Cart | L |
| [US-050](../marketconnect_product_elaboration.md#L482) | [Checkout Communication Taxonomy](07-marketplace-checkout.md#us-050) | AC1–4 | Commerce and invoices | Cart | M |
| [US-144](../marketconnect_product_elaboration.md#L71) | [Guest Buyer Checkout Payment and Order Access](07-marketplace-checkout.md#us-144) | AC1–3 | Commerce and invoices | Order | M |

## Iteration 8 — Fulfilment, settlement and seller teams

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-111](../marketconnect_product_elaboration.md#L1224) | [Salesperson Lists a Product on Behalf of Wholesaler](08-fulfilment-settlement-and-seller-teams.md#us-111) | AC1–5 | Catalogue and stock, Field sales | Affiliation, ProductListing | M |
| [US-076](../marketconnect_product_elaboration.md#L786) | [Record Payment Against an Invoice](08-fulfilment-settlement-and-seller-teams.md#us-076) | AC1–6 | Commerce and invoices | Invoice, InvoicePaymentRecord | L |
| [US-077](../marketconnect_product_elaboration.md#L797) | [Handle Overdue Invoices](08-fulfilment-settlement-and-seller-teams.md#us-077) | AC1–5 | Commerce and invoices | BuyerCreditAccount, Invoice | M |
| [US-078](../marketconnect_product_elaboration.md#L807) | [Seller Manages Order Fulfilment](08-fulfilment-settlement-and-seller-teams.md#us-078) | AC1–6 | Commerce and invoices | Order | L |
| [US-088](../marketconnect_product_elaboration.md#L954) | [Rate a Completed Transaction](08-fulfilment-settlement-and-seller-teams.md#us-088) | AC1–5 | Safety and reputation, Commerce and invoices | MemberProfile, ModerationReport, Order | M |
| [US-089](../marketconnect_product_elaboration.md#L965) | [Cart Expiry Reactivation](08-fulfilment-settlement-and-seller-teams.md#us-089) | AC1–5 | Commerce and invoices | Cart | M |
| [US-090](../marketconnect_product_elaboration.md#L975) | [Resume from a Converted Cart](08-fulfilment-settlement-and-seller-teams.md#us-090) | AC1–5 | Commerce and invoices | Cart | M |
| [US-079](../marketconnect_product_elaboration.md#L834) | [Wholesaler Home Dashboard](08-fulfilment-settlement-and-seller-teams.md#us-079) | AC1–7 | Catalogue and stock, Commerce and invoices | Affiliation, StockInventory | L |
| [US-091](../marketconnect_product_elaboration.md#L985) | [Retailer Home Dashboard](08-fulfilment-settlement-and-seller-teams.md#us-091) | AC1–6 | Commerce and invoices | MeetingRequest | L |
| [US-140](../marketconnect_product_elaboration.md#L1206) | [Salesperson Home Dashboard](08-fulfilment-settlement-and-seller-teams.md#us-140) | AC1–4 | Field sales | Affiliation† | M |
| [US-141](../marketconnect_product_elaboration.md#L1215) | [Request, Accept, and Terminate Salesperson Affiliation](08-fulfilment-settlement-and-seller-teams.md#us-141) | AC1–4 | Identity and trust, Field sales | Affiliation | L |
| [US-142](../marketconnect_product_elaboration.md#L818) | [Resolve a Commercial Order Dispute](08-fulfilment-settlement-and-seller-teams.md#us-142) | AC1–3 | Safety and reputation, Commerce and invoices | Order, OrderDispute | L |
| [US-143](../marketconnect_product_elaboration.md#L826) | [Issue a Credit Note and Process Post-Dispatch Returns](08-fulfilment-settlement-and-seller-teams.md#us-143) | AC1–3 | Commerce and invoices | Invoice, CreditNote | L |

## Iteration 9 — Customer home and local news

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-098](../marketconnect_product_elaboration.md#L1066) | [Customer Dashboard](09-customer-home-and-local-news.md#us-098) | AC1–4 | Catalogue and stock | Account† | M |
| [US-099](../marketconnect_product_elaboration.md#L1076) | [News Feed](09-customer-home-and-local-news.md#us-099) | AC1–4 | Catalogue and stock | NewsFeedPost | M |
| [US-093](../marketconnect_product_elaboration.md#L1014) | [Homepage Frequent Categories for Returning Buyers](09-customer-home-and-local-news.md#us-093) | AC1–3 | Catalogue and stock | Category | M |
| [US-094](../marketconnect_product_elaboration.md#L1022) | [In-place Subcategory Drill-down on Homepage](09-customer-home-and-local-news.md#us-094) | AC1–3 | Catalogue and stock | Category | M |
| [US-095](../marketconnect_product_elaboration.md#L1030) | [Grid / List View Toggle on Results Page](09-customer-home-and-local-news.md#us-095) | AC1–3 | Catalogue and stock | ProductListing† | M |
| [US-096](../marketconnect_product_elaboration.md#L1038) | [Top N Parent Categories with See-All Expansion](09-customer-home-and-local-news.md#us-096) | AC1–6 | Catalogue and stock | Category | L |
| [US-097](../marketconnect_product_elaboration.md#L1050) | [Retailer List with Previously-Used Pinned to Top](09-customer-home-and-local-news.md#us-097) | AC1–6 | Catalogue and stock | Order† | L |
| [US-100](../marketconnect_product_elaboration.md#L1093) | [Customer Home Dashboard](09-customer-home-and-local-news.md#us-100) | AC1–5 | Catalogue and stock, Groups | BuyingGroup | L |
| [US-149](../marketconnect_product_elaboration.md#L846) | [Publish and Manage Local News Feed Updates](09-customer-home-and-local-news.md#us-149) | AC1–3 | Catalogue and stock | NewsFeedPost | M |
| [US-150](../marketconnect_product_elaboration.md#L1086) | [Save and Manage Preferred Retailers](09-customer-home-and-local-news.md#us-150) | AC1–2 | Catalogue and stock | NewsFeedPost | S |

## Iteration 10 — Buying groups and seller offers

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-101](../marketconnect_product_elaboration.md#L1103) | [Initiate a Buying Group](10-buying-groups-and-seller-offers.md#us-101) | AC1–4 | Groups | BuyingGroup | M |
| [US-102](../marketconnect_product_elaboration.md#L1112) | [Join an Existing Buying Group](10-buying-groups-and-seller-offers.md#us-102) | AC1–5 | Groups | BuyingGroup | M |
| [US-103](../marketconnect_product_elaboration.md#L1122) | [Group Member Communication Space](10-buying-groups-and-seller-offers.md#us-103) | AC1–5 | Groups | BuyingGroup | M |
| [US-104](../marketconnect_product_elaboration.md#L1132) | [Submit Bulk Purchase Request to Sellers](10-buying-groups-and-seller-offers.md#us-104) | AC1–5 | Groups | BuyingGroup, SellerGroupOffer | L |
| [US-080](../marketconnect_product_elaboration.md#L854) | [Seller Receives and Responds to Group Purchase Request](10-buying-groups-and-seller-offers.md#us-080) | AC1–5 | Groups | SellerGroupOffer | M |
| [US-105](../marketconnect_product_elaboration.md#L1142) | [Group Lifecycle Management](10-buying-groups-and-seller-offers.md#us-105) | AC1–5 | Groups | BuyingGroup | M |

## Iteration 11 — Group decisions and delivery

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-106](../marketconnect_product_elaboration.md#L1152) | [Platform-Suggested Group Matching](11-group-decisions-and-delivery.md#us-106) | AC1–5 | Groups | BuyingGroup | M |
| [US-107](../marketconnect_product_elaboration.md#L1162) | [Group Members Review and Vote on Seller Offers](11-group-decisions-and-delivery.md#us-107) | AC1–5 | Groups | BuyingGroup, SellerGroupOffer | M |
| [US-108](../marketconnect_product_elaboration.md#L1172) | [Confirm Individual Commitment](11-group-decisions-and-delivery.md#us-108) | AC1–4 | Groups | BuyingGroup, SellerGroupOffer | L |
| [US-109](../marketconnect_product_elaboration.md#L1182) | [Group Order Fulfilment Coordination](11-group-decisions-and-delivery.md#us-109) | AC1–5 | Commerce and invoices, Groups | Order, BuyingGroup | L |
| [US-110](../marketconnect_product_elaboration.md#L1192) | [Group Purchase Invoice Integration](11-group-decisions-and-delivery.md#us-110) | AC1–5 | Commerce and invoices, Groups | Invoice, InvoicePaymentRecord, BuyingGroup | L |

## Iteration 12 — Retailer meetings and outreach

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-112](../marketconnect_product_elaboration.md#L1235) | [Send Meeting Request to Retailer](12-retailer-meetings-and-outreach.md#us-112) | AC1–5 | Field sales | MeetingRequest | M |
| [US-092](../marketconnect_product_elaboration.md#L996) | [Retailer Responds to a Meeting Request](12-retailer-meetings-and-outreach.md#us-092) | AC1–5 | Field sales | MeetingRequest | M |
| [US-113](../marketconnect_product_elaboration.md#L1246) | [Salesperson Calendar and Schedule Management](12-retailer-meetings-and-outreach.md#us-113) | AC1–5 | Field sales | MeetingRequest, Territory | L |
| [US-114](../marketconnect_product_elaboration.md#L1257) | [Log Post-Meeting Notes and Outcomes](12-retailer-meetings-and-outreach.md#us-114) | AC1–5 | Field sales | MeetingRequest, PostMeetingLog, Opportunity | M |
| [US-115](../marketconnect_product_elaboration.md#L1268) | [Access Pre-Meeting Retailer Intelligence](12-retailer-meetings-and-outreach.md#us-115) | AC1–4 | Field sales | MeetingRequest, PostMeetingLog, Opportunity | M |
| [US-116](../marketconnect_product_elaboration.md#L1278) | [Reference a Product During Outreach](12-retailer-meetings-and-outreach.md#us-116) | AC1–4 | Field sales | MeetingRequest, ProductOutreachThread | M |
| [US-152](../marketconnect_product_elaboration.md#L1006) | [View and Respond to Salesperson Product Outreach Messages](12-retailer-meetings-and-outreach.md#us-152) | AC1–3 | Field sales | ProductOutreachThread | M |

## Iteration 13 — Territories, visits and opportunities

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-117](../marketconnect_product_elaboration.md#L1288) | [Manage Opportunity Pipeline](13-territories-visits-and-opportunities.md#us-117) | AC1–5 | Field sales | Opportunity | L |
| [US-129](../marketconnect_product_elaboration.md#L1429) | [Wholesaler Views Sales Team Activity Reports](13-territories-visits-and-opportunities.md#us-129) | AC1–6 | Field sales | MeetingRequest, PostMeetingLog, Opportunity, Territory | L |
| [US-130](../marketconnect_product_elaboration.md#L1441) | [Create and Manage Territories](13-territories-visits-and-opportunities.md#us-130) | AC1–5 | Field sales | Territory | M |
| [US-131](../marketconnect_product_elaboration.md#L1451) | [Assign Salesperson to Territory](13-territories-visits-and-opportunities.md#us-131) | AC1–4 | Field sales | Territory, Location | M |
| [US-132](../marketconnect_product_elaboration.md#L1460) | [Assign Salesperson to Specific Locations](13-territories-visits-and-opportunities.md#us-132) | AC1–3 | Field sales | Territory, Location | M |
| [US-118](../marketconnect_product_elaboration.md#L1299) | [Salesperson Self-Manages Location Assignments](13-territories-visits-and-opportunities.md#us-118) | AC1–5 | Field sales | Territory, Location | M |
| [US-133](../marketconnect_product_elaboration.md#L1468) | [View Out-of-Territory Activity Report](13-territories-visits-and-opportunities.md#us-133) | AC1–4 | Field sales | Territory, Location, Visit | M |
| [US-119](../marketconnect_product_elaboration.md#L1309) | [View Assigned Locations and Territory](13-territories-visits-and-opportunities.md#us-119) | AC1–4 | Field sales | Territory, Location | M |
| [US-120](../marketconnect_product_elaboration.md#L1318) | [Log a Visit Against a Location](13-territories-visits-and-opportunities.md#us-120) | AC1–5 | Field sales | Territory, Location, Visit | M |
| [US-121](../marketconnect_product_elaboration.md#L1328) | [View Location Order History Before a Visit](13-territories-visits-and-opportunities.md#us-121) | AC1–5 | Field sales | Order, Location, Visit | M |
| [US-145](../marketconnect_product_elaboration.md#L1413) | [Create and Manage Trade Locations and Location Buyers](13-territories-visits-and-opportunities.md#us-145) | AC1–4 | Field sales | PricingConfiguration, Location | L |

## Iteration 14 — Assisted and direct trade orders

| Source | Planned story | Criteria | Context | Entities | Estimate |
|---|---|---|---|---|---|
| [US-122](../marketconnect_product_elaboration.md#L1338) | [Place an Order on Behalf of a Customer/Location](14-assisted-and-direct-trade-orders.md#us-122) | AC1–6 | Commerce and invoices, Field sales | Order, Location, Visit | L |
| [US-123](../marketconnect_product_elaboration.md#L1350) | [Assist a Customer Placing Their Own Order](14-assisted-and-direct-trade-orders.md#us-123) | AC1–3 | Commerce and invoices, Field sales | Order, Location, Visit | M |
| [US-124](../marketconnect_product_elaboration.md#L1358) | [Work Across Multiple Wholesaler Catalogues](14-assisted-and-direct-trade-orders.md#us-124) | AC1–4 | Commerce and invoices, Field sales | Order, Location, Visit | M |
| [US-125](../marketconnect_product_elaboration.md#L1371) | [Location Buyer Browses Wholesaler Catalogue](14-assisted-and-direct-trade-orders.md#us-125) | AC1–4 | Catalogue and stock, Commerce and invoices, Field sales | ProductListing, PricingConfiguration, Order, Location | M |
| [US-126](../marketconnect_product_elaboration.md#L1380) | [Location Buyer Places a Direct Order](14-assisted-and-direct-trade-orders.md#us-126) | AC1–5 | Commerce and invoices, Field sales | BuyerCreditAccount, Order, Location | M |
| [US-127](../marketconnect_product_elaboration.md#L1391) | [Individual Customer Places a Direct Order](14-assisted-and-direct-trade-orders.md#us-127) | AC1–4 | Commerce and invoices, Field sales | Order | M |
| [US-128](../marketconnect_product_elaboration.md#L1401) | [Location Buyer Views Order History and Account Status](14-assisted-and-direct-trade-orders.md#us-128) | AC1–3 | Commerce and invoices, Field sales | BuyerCreditAccount, Order, Location | M |
| [US-134](../marketconnect_product_elaboration.md#L1477) | [Wholesaler Admin Approves Orders (Both Channels)](14-assisted-and-direct-trade-orders.md#us-134) | AC1–4 | Commerce and invoices, Field sales | Order, Location | L |
| [US-135](../marketconnect_product_elaboration.md#L1487) | [View Unified Order Pipeline with Channel Origin](14-assisted-and-direct-trade-orders.md#us-135) | AC1–3 | Commerce and invoices, Field sales | Order, Location | M |
| [US-136](../marketconnect_product_elaboration.md#L1495) | [Reject or Query an Order with Reason](14-assisted-and-direct-trade-orders.md#us-136) | AC1–4 | Commerce and invoices, Field sales | Order, Location | M |
| [US-137](../marketconnect_product_elaboration.md#L1504) | [Salesperson Activity Summary for Wholesaler Admin](14-assisted-and-direct-trade-orders.md#us-137) | AC1–3 | Commerce and invoices, Field sales | Order, Location, Visit | M |
| [US-138](../marketconnect_product_elaboration.md#L1512) | [Location Order Frequency and Value Report](14-assisted-and-direct-trade-orders.md#us-138) | AC1–3 | Commerce and invoices, Field sales | Order, Location | M |
| [US-146](../marketconnect_product_elaboration.md#L1422) | [Onboard Direct Individual Customer Credit Accounts](14-assisted-and-direct-trade-orders.md#us-146) | AC1–2 | Commerce and invoices, Field sales | BuyerCreditAccount | S |

## Entity index

First stage means the earliest story cited by that entity in section 5. An earlier mention elsewhere may anticipate the feature.

| Entity | First stage | Source stories |
|---|---|---|
| Account | MVP | [US-002](00-mvp.md#us-002), [US-009](00-mvp.md#us-009), [US-051](00-mvp.md#us-051), [US-052](00-mvp.md#us-052), [US-053](00-mvp.md#us-053), [US-054](00-mvp.md#us-054), [US-055](00-mvp.md#us-055), [US-056](04-commercial-roles-and-account-controls.md#us-056), [US-057](04-commercial-roles-and-account-controls.md#us-057), [US-058](04-commercial-roles-and-account-controls.md#us-058), [US-059](04-commercial-roles-and-account-controls.md#us-059), [US-060](04-commercial-roles-and-account-controls.md#us-060), [US-139](04-commercial-roles-and-account-controls.md#us-139) |
| MemberProfile | MVP | [US-001](00-mvp.md#us-001), [US-005](00-mvp.md#us-005), [US-010](00-mvp.md#us-010), [US-019](00-mvp.md#us-019), [US-088](08-fulfilment-settlement-and-seller-teams.md#us-088), [US-147](03-skills-and-community-projects.md#us-147) |
| VerificationSubmission | MVP | [US-005](00-mvp.md#us-005), [US-047](00-mvp.md#us-047) |
| Vouch | Iteration 1 | [US-022](01-claims-and-member-trust.md#us-022), [US-042](03-skills-and-community-projects.md#us-042) |
| BusinessProfile | Iteration 4 | [US-056](04-commercial-roles-and-account-controls.md#us-056), [US-058](04-commercial-roles-and-account-controls.md#us-058), [US-071](06-discovery-and-seller-onboarding.md#us-071), [US-072](06-discovery-and-seller-onboarding.md#us-072), [US-148](05-seller-catalogue-and-stock.md#us-148) |
| Affiliation | Iteration 8 | [US-079](08-fulfilment-settlement-and-seller-teams.md#us-079), [US-111](08-fulfilment-settlement-and-seller-teams.md#us-111), [US-141](08-fulfilment-settlement-and-seller-teams.md#us-141) |
| InAppAlert | MVP | [US-008](00-mvp.md#us-008), [US-037](04-commercial-roles-and-account-controls.md#us-037), [US-061](04-commercial-roles-and-account-controls.md#us-061) |
| SharingListing | MVP | [US-001](00-mvp.md#us-001), [US-007](00-mvp.md#us-007), [US-011](00-mvp.md#us-011), [US-012](00-mvp.md#us-012), [US-016](00-mvp.md#us-016), [US-035](03-skills-and-community-projects.md#us-035), [US-036](03-skills-and-community-projects.md#us-036) |
| ListingRequest | MVP | [US-013](00-mvp.md#us-013), [US-014](00-mvp.md#us-014) |
| Exchange | MVP | [US-014](00-mvp.md#us-014), [US-015](00-mvp.md#us-015), [US-017](00-mvp.md#us-017), [US-021](00-mvp.md#us-021), [US-024](01-claims-and-member-trust.md#us-024), [US-033](02-paid-exchanges.md#us-033), [US-034](02-paid-exchanges.md#us-034), [US-035](03-skills-and-community-projects.md#us-035) |
| Loan | MVP | [US-017](00-mvp.md#us-017), [US-018](00-mvp.md#us-018), [US-020](00-mvp.md#us-020), [US-025](01-claims-and-member-trust.md#us-025), [US-029](01-claims-and-member-trust.md#us-029), [US-048](00-mvp.md#us-048) |
| Claim | Iteration 1 | [US-023](01-claims-and-member-trust.md#us-023), [US-028](01-claims-and-member-trust.md#us-028), [US-029](01-claims-and-member-trust.md#us-029), [US-045](01-claims-and-member-trust.md#us-045) |
| SharingPayment | Iteration 2 | [US-030](02-paid-exchanges.md#us-030), [US-031](02-paid-exchanges.md#us-031), [US-032](02-paid-exchanges.md#us-032), [US-033](02-paid-exchanges.md#us-033), [US-034](02-paid-exchanges.md#us-034), [US-049](02-paid-exchanges.md#us-049) |
| SharingReview | MVP | [US-019](00-mvp.md#us-019), [US-028](01-claims-and-member-trust.md#us-028), [US-038](03-skills-and-community-projects.md#us-038) |
| CommunityProject | Iteration 3 | [US-038](03-skills-and-community-projects.md#us-038), [US-039](03-skills-and-community-projects.md#us-039), [US-040](03-skills-and-community-projects.md#us-040), [US-041](03-skills-and-community-projects.md#us-041) |
| ModerationReport | MVP | [US-006](00-mvp.md#us-006), [US-043](00-mvp.md#us-043), [US-044](00-mvp.md#us-044), [US-088](08-fulfilment-settlement-and-seller-teams.md#us-088) |
| Category | Iteration 5 | [US-062](05-seller-catalogue-and-stock.md#us-062), [US-083](06-discovery-and-seller-onboarding.md#us-083), [US-093](09-customer-home-and-local-news.md#us-093), [US-094](09-customer-home-and-local-news.md#us-094), [US-096](09-customer-home-and-local-news.md#us-096) |
| ProductListing | Iteration 5 | [US-062](05-seller-catalogue-and-stock.md#us-062), [US-063](05-seller-catalogue-and-stock.md#us-063), [US-064](05-seller-catalogue-and-stock.md#us-064), [US-065](05-seller-catalogue-and-stock.md#us-065), [US-066](05-seller-catalogue-and-stock.md#us-066), [US-067](05-seller-catalogue-and-stock.md#us-067), [US-081](06-discovery-and-seller-onboarding.md#us-081), [US-082](06-discovery-and-seller-onboarding.md#us-082), [US-083](06-discovery-and-seller-onboarding.md#us-083), [US-084](06-discovery-and-seller-onboarding.md#us-084), [US-111](08-fulfilment-settlement-and-seller-teams.md#us-111), [US-125](14-assisted-and-direct-trade-orders.md#us-125), [US-151](06-discovery-and-seller-onboarding.md#us-151) |
| PricingConfiguration | Iteration 5 | [US-064](05-seller-catalogue-and-stock.md#us-064), [US-084](06-discovery-and-seller-onboarding.md#us-084), [US-085](07-marketplace-checkout.md#us-085), [US-125](14-assisted-and-direct-trade-orders.md#us-125), [US-145](13-territories-visits-and-opportunities.md#us-145) |
| StockInventory | Iteration 5 | [US-065](05-seller-catalogue-and-stock.md#us-065), [US-068](05-seller-catalogue-and-stock.md#us-068), [US-069](05-seller-catalogue-and-stock.md#us-069), [US-070](05-seller-catalogue-and-stock.md#us-070), [US-079](08-fulfilment-settlement-and-seller-teams.md#us-079) |
| NewsFeedPost | Iteration 9 | [US-099](09-customer-home-and-local-news.md#us-099), [US-149](09-customer-home-and-local-news.md#us-149), [US-150](09-customer-home-and-local-news.md#us-150) |
| BuyerCreditAccount | Iteration 7 | [US-074](07-marketplace-checkout.md#us-074), [US-077](08-fulfilment-settlement-and-seller-teams.md#us-077), [US-086](07-marketplace-checkout.md#us-086), [US-126](14-assisted-and-direct-trade-orders.md#us-126), [US-128](14-assisted-and-direct-trade-orders.md#us-128), [US-146](14-assisted-and-direct-trade-orders.md#us-146) |
| Cart | Iteration 7 | [US-004](07-marketplace-checkout.md#us-004), [US-050](07-marketplace-checkout.md#us-050), [US-085](07-marketplace-checkout.md#us-085), [US-086](07-marketplace-checkout.md#us-086), [US-089](08-fulfilment-settlement-and-seller-teams.md#us-089), [US-090](08-fulfilment-settlement-and-seller-teams.md#us-090) |
| Order | Iteration 7 | [US-078](08-fulfilment-settlement-and-seller-teams.md#us-078), [US-086](07-marketplace-checkout.md#us-086), [US-087](07-marketplace-checkout.md#us-087), [US-088](08-fulfilment-settlement-and-seller-teams.md#us-088), [US-109](11-group-decisions-and-delivery.md#us-109), [US-121](13-territories-visits-and-opportunities.md#us-121), [US-122](14-assisted-and-direct-trade-orders.md#us-122), [US-123](14-assisted-and-direct-trade-orders.md#us-123), [US-124](14-assisted-and-direct-trade-orders.md#us-124), [US-125](14-assisted-and-direct-trade-orders.md#us-125), [US-126](14-assisted-and-direct-trade-orders.md#us-126), [US-127](14-assisted-and-direct-trade-orders.md#us-127), [US-128](14-assisted-and-direct-trade-orders.md#us-128), [US-134](14-assisted-and-direct-trade-orders.md#us-134), [US-135](14-assisted-and-direct-trade-orders.md#us-135), [US-136](14-assisted-and-direct-trade-orders.md#us-136), [US-137](14-assisted-and-direct-trade-orders.md#us-137), [US-138](14-assisted-and-direct-trade-orders.md#us-138), [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142), [US-144](07-marketplace-checkout.md#us-144) |
| OrderDispute | Iteration 8 | [US-142](08-fulfilment-settlement-and-seller-teams.md#us-142) |
| Invoice | Iteration 7 | [US-075](07-marketplace-checkout.md#us-075), [US-076](08-fulfilment-settlement-and-seller-teams.md#us-076), [US-077](08-fulfilment-settlement-and-seller-teams.md#us-077), [US-087](07-marketplace-checkout.md#us-087), [US-110](11-group-decisions-and-delivery.md#us-110), [US-143](08-fulfilment-settlement-and-seller-teams.md#us-143) |
| CreditNote | Iteration 7 | [US-075](07-marketplace-checkout.md#us-075), [US-143](08-fulfilment-settlement-and-seller-teams.md#us-143) |
| InvoicePaymentRecord | Iteration 8 | [US-076](08-fulfilment-settlement-and-seller-teams.md#us-076), [US-110](11-group-decisions-and-delivery.md#us-110) |
| BuyingGroup | Iteration 9 | [US-100](09-customer-home-and-local-news.md#us-100), [US-101](10-buying-groups-and-seller-offers.md#us-101), [US-102](10-buying-groups-and-seller-offers.md#us-102), [US-103](10-buying-groups-and-seller-offers.md#us-103), [US-104](10-buying-groups-and-seller-offers.md#us-104), [US-105](10-buying-groups-and-seller-offers.md#us-105), [US-106](11-group-decisions-and-delivery.md#us-106), [US-107](11-group-decisions-and-delivery.md#us-107), [US-108](11-group-decisions-and-delivery.md#us-108), [US-109](11-group-decisions-and-delivery.md#us-109), [US-110](11-group-decisions-and-delivery.md#us-110) |
| SellerGroupOffer | Iteration 10 | [US-080](10-buying-groups-and-seller-offers.md#us-080), [US-104](10-buying-groups-and-seller-offers.md#us-104), [US-107](11-group-decisions-and-delivery.md#us-107), [US-108](11-group-decisions-and-delivery.md#us-108) |
| MeetingRequest | Iteration 8 | [US-091](08-fulfilment-settlement-and-seller-teams.md#us-091), [US-092](12-retailer-meetings-and-outreach.md#us-092), [US-112](12-retailer-meetings-and-outreach.md#us-112), [US-113](12-retailer-meetings-and-outreach.md#us-113), [US-114](12-retailer-meetings-and-outreach.md#us-114), [US-115](12-retailer-meetings-and-outreach.md#us-115), [US-116](12-retailer-meetings-and-outreach.md#us-116), [US-129](13-territories-visits-and-opportunities.md#us-129) |
| ProductOutreachThread | Iteration 12 | [US-116](12-retailer-meetings-and-outreach.md#us-116), [US-152](12-retailer-meetings-and-outreach.md#us-152) |
| PostMeetingLog | Iteration 12 | [US-114](12-retailer-meetings-and-outreach.md#us-114), [US-115](12-retailer-meetings-and-outreach.md#us-115), [US-129](13-territories-visits-and-opportunities.md#us-129) |
| Opportunity | Iteration 12 | [US-114](12-retailer-meetings-and-outreach.md#us-114), [US-115](12-retailer-meetings-and-outreach.md#us-115), [US-117](13-territories-visits-and-opportunities.md#us-117), [US-129](13-territories-visits-and-opportunities.md#us-129) |
| Territory | Iteration 12 | [US-113](12-retailer-meetings-and-outreach.md#us-113), [US-118](13-territories-visits-and-opportunities.md#us-118), [US-119](13-territories-visits-and-opportunities.md#us-119), [US-120](13-territories-visits-and-opportunities.md#us-120), [US-129](13-territories-visits-and-opportunities.md#us-129), [US-130](13-territories-visits-and-opportunities.md#us-130), [US-131](13-territories-visits-and-opportunities.md#us-131), [US-132](13-territories-visits-and-opportunities.md#us-132), [US-133](13-territories-visits-and-opportunities.md#us-133) |
| Location | Iteration 13 | [US-118](13-territories-visits-and-opportunities.md#us-118), [US-119](13-territories-visits-and-opportunities.md#us-119), [US-120](13-territories-visits-and-opportunities.md#us-120), [US-121](13-territories-visits-and-opportunities.md#us-121), [US-122](14-assisted-and-direct-trade-orders.md#us-122), [US-123](14-assisted-and-direct-trade-orders.md#us-123), [US-124](14-assisted-and-direct-trade-orders.md#us-124), [US-125](14-assisted-and-direct-trade-orders.md#us-125), [US-126](14-assisted-and-direct-trade-orders.md#us-126), [US-128](14-assisted-and-direct-trade-orders.md#us-128), [US-131](13-territories-visits-and-opportunities.md#us-131), [US-132](13-territories-visits-and-opportunities.md#us-132), [US-133](13-territories-visits-and-opportunities.md#us-133), [US-134](14-assisted-and-direct-trade-orders.md#us-134), [US-135](14-assisted-and-direct-trade-orders.md#us-135), [US-136](14-assisted-and-direct-trade-orders.md#us-136), [US-137](14-assisted-and-direct-trade-orders.md#us-137), [US-138](14-assisted-and-direct-trade-orders.md#us-138), [US-145](13-territories-visits-and-opportunities.md#us-145) |
| Visit | Iteration 13 | [US-120](13-territories-visits-and-opportunities.md#us-120), [US-121](13-territories-visits-and-opportunities.md#us-121), [US-122](14-assisted-and-direct-trade-orders.md#us-122), [US-123](14-assisted-and-direct-trade-orders.md#us-123), [US-124](14-assisted-and-direct-trade-orders.md#us-124), [US-133](13-territories-visits-and-opportunities.md#us-133), [US-137](14-assisted-and-direct-trade-orders.md#us-137) |

## Reconciliation

| Scope | Count |
|---|---:|
| Original stories received / accounted for | 152 / 152 |
| New child stories | 0 |
| Acceptance criteria received / accounted for | 634 / 634 |
| Unassigned story scope | 0 |
| Unassigned acceptance criteria | 0 |
| Known source information intentionally discarded | 0 |

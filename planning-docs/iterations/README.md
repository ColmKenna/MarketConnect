# MarketConnect from MVP to complete

Start with the [MVP walkthrough](00-mvp.md). The first users are neighbours who need to borrow an item or collect surplus produce. A Visitor finds a nearby listing, joins as a Member and requests it. The Sharer accepts, both agree terms and confirm handover, and the Seeker returns a borrowed item. A completed exchange unlocks named reviews. Moderators and Administrators support that journey from the start.

The [product elaboration](../marketconnect_product_elaboration.md) sets the scope and stage of every story. The [coverage index](coverage.md) maps stories, acceptance criteria and entities back to it. The walkthroughs, dependencies and relative effort estimates are planning interpretations. No dates or team capacity were supplied.

## Delivery sequence

| Stage | What people can do | Stories | Criteria | Relative effort and reason |
|---|---|---:|---:|---|
| [MVP](00-mvp.md) | Two neighbours can find one another, agree an exchange and finish it with a named review. | 30 | 109 | XL · A complete exchange needs two participants and staff support. |
| [Iteration 1](01-claims-and-member-trust.md) | Members can resolve a problem loan and control future contact. | 9 | 25 | L · Evidence, timing and contact restrictions interact. |
| [Iteration 2](02-paid-exchanges.md) | A Seeker can pay for an exchange and the Sharer can receive the proceeds. | 6 | 18 | L · Provider outcomes affect both money and exchange status. |
| [Iteration 3](03-skills-and-community-projects.md) | Neighbours can offer help and organise volunteers for a local project. | 8 | 22 | L · Three flows reuse the existing sharing journey. |
| [Iteration 4](04-commercial-roles-and-account-controls.md) | One account can switch commercial roles while retaining its sharing identity. | 8 | 35 | L · Each role changes what a user may see and do. |
| [Iteration 5](05-seller-catalogue-and-stock.md) | Sellers can prepare products, set prices and control availability. | 10 | 54 | L · Pricing, stock and publication share the same product. |
| [Iteration 6](06-discovery-and-seller-onboarding.md) | Buyers can find eligible products and sellers can see what prevents publication. | 8 | 46 | L · Discovery depends on consistent eligibility across several views. |
| [Iteration 7](07-marketplace-checkout.md) | A buyer can place a multi-seller order and receive separate seller invoices. | 8 | 40 | XL · Splitting the submission from stock and invoicing would leave the order outcome untested. |
| [Iteration 8](08-fulfilment-settlement-and-seller-teams.md) | Sellers can fulfil orders, settle invoices and resolve returns with buyers. | 13 | 64 | XL · Order exceptions and three role dashboards make this a larger stage. |
| [Iteration 9](09-customer-home-and-local-news.md) | Returning buyers can resume shopping and follow relevant sellers. | 10 | 39 | M · Most work changes how existing catalogue and history appear. |
| [Iteration 10](10-buying-groups-and-seller-offers.md) | Customers can pool demand and receive a seller response. | 6 | 29 | M · Formation and negotiation have a useful endpoint before money changes hands. |
| [Iteration 11](11-group-decisions-and-delivery.md) | Members can choose an offer, settle individually and receive a consolidated purchase. | 5 | 24 | L · One order must stay consistent with several private invoices. |
| [Iteration 12](12-retailer-meetings-and-outreach.md) | A Salesperson can arrange, prepare for and record a Retailer meeting. | 7 | 31 | M · A shared calendar must preserve separate team records. |
| [Iteration 13](13-territories-visits-and-opportunities.md) | A Wholesaler can assign accounts and review where its sales team works. | 11 | 50 | L · Access can come from several assignments and reports must respect each one. |
| [Iteration 14](14-assisted-and-direct-trade-orders.md) | Registered trade buyers and Salespeople can submit orders for Wholesaler approval. | 13 | 48 | L · Several entry paths converge on one approval decision. |

## How to work through a stage

1. Read the walkthrough and identify the people and earlier outcomes it needs. Treat “requires” as a functional dependency. The numbered sequence otherwise follows the source, without making every earlier feature a prerequisite.
2. Use the checklist to open the acceptance criteria. Numbered deliveries retain their order. Stories without delivery numbers appear last for reference and may be needed first, such as granting Champion status before a Champion vouches.
3. Demonstrate the successful journey and the exceptions. Record any scenario that needs a later feature and return to it in that stage. For example, Iteration 7 can produce a guest invoice, but the dispute path from that same email needs Iteration 8.
4. At the end of Iteration 14, revisit any outstanding scenarios across all stages. Completion means every supplied criterion has been demonstrated, including the earlier checks for later features. The checklists start empty.

S, M, L and XL indicate increasing relative effort. The MVP spans a whole exchange. Iterations 7 and 8 are also large because checkout creates obligations that fulfilment and settlement must honour. Review those stages in separate passes for ordinary transactions and exceptions. Iterations 9, 10 and 12 are narrower and each ends with a distinct customer or seller outcome.

## Rules that carry forward

| From | Keep checking | Source |
|---|---|---|
| MVP | Keep exact addresses private in public discovery. Separate email confirmation from staff verification. Preserve return access during suspension. | US-001, 005, 047, 048, 052 |
| MVP → 1 → 2 | A Sharer chooses whether to escalate an overdue loan. Defer reviews during a claim. Apply a directed refund on paid exchanges. | US-020, 023, 028, 029, 032, 045 |
| MVP → 4 → 8 | Keep transactional email separate from optional notifications. Extend the existing closure flow. Hide suspended sellers while allowing settlement. Keep named sharing reviews separate from anonymous ratings. | US-009, 019, 037, 059, 088, 139 |
| 4 → 13 → 14 | Only four roles are selectable. A Wholesaler links a Location Buyer. Keep access and records scoped to the represented Wholesaler throughout sales work. | Q16, US-056, 114, 115, 129, 141, 145 |
| 5 → 7 → 11 → 14 | Carry product VAT, delivery regions, shipping and applicable order minimums into the relevant orders. Use the product rate, default 23% for Ireland. A non-VAT-registered Customer may omit the VAT number. | Q21–22, US-062, 075, 086, 110, 148 |
| 7 → 8 → 11 | Guest orders use upfront payment. Pause overdue escalation on disputed orders. Settle each group member’s commitment before release. | Q15, Q18, Q20 |
| 7 → 14 | Standard checkout places orders per seller. Registered account channels check stock and credit at submission and commit both together only on approval. | Q17, US-086, 122, 126, 127, 134 |

## Decisions to keep visible

- **Checkout** — US-086 AC5 assumes a single failed seller credit check blocks the whole submission. Confirm that assumption before accepting the multi-seller failure path. The equivalent stock rule is explicit.
- **Timing** — Q24 sets the loan reminder at 24 hours, verification ageing at 48 hours, claim response at 72 hours, report and suspension retention at seven years, cart soft and hard expiry at 7 and 30 days, and the filter defaults at five per section with a combined cap of ten.
- **Commercial launch** — Commission starts at 0% and remains configurable. The [missing information report](../marketconnect_product_elaboration.md#L1756) identifies inferred priorities, story statements and dashboard checks, including US-061 AC6 and US-079 AC7.
- **Scope boundary** — Leave out automatic overdue-loan escalation, bulk marking group invoices paid, a third Wholesaler dashboard awareness zone, product variants, automatically calculated incoming stock and automatic closure of cold opportunities. No later stage is specified for these.

## Light solution context

The [solution](../../MarketConnect.slnx) includes two ASP.NET Core web projects. Use `MarketConnect.App` as the reference for participant journeys and `MarketConnect.Admin` with `MarketConnect.Admin.Services` for staff workflows. Wholesaler Admin is a business role, distinct from platform staff. `MarketConnect.Domain` and `MarketConnect.Data` are the shared points of reference for business rules and records. These are suggested places to look when implementing the stories. The roadmap makes no claim about existing feature coverage.

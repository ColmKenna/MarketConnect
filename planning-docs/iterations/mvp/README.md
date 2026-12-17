# Nine steps to the MarketConnect MVP

[Full MVP requirements](../00-mvp.md) · [Product roadmap](../README.md) · [Story and domain index](../coverage.md)

Start with [M1](01-join.md). Follow one Sharer and one Seeker from first sign-in to a completed exchange. **M3** is the first point where a Visitor can find something real. **M8** completes the first produce collection. **M9** adds the return journey for borrowed items and completes the MVP scope.

These are smaller delivery and demonstration points within the existing MVP. The roadmap’s Iteration 1 still follows M9. Earlier demonstrations cover only the behaviours listed for that step.

## What is already there

The [solution overview](../../../README.md) describes the starting point. [Admin](../../../MarketConnect.Admin/Program.cs) already hosts identity and a protected staff console. [Existing admin tests](../../../MarketConnect.Admin.Tests/Infrastructure/AdminSmokeTests.cs) cover administrative pages. Reuse that foundation and verify the member experience separately, including confirmation, recovery and access restrictions.

The [member app](../../../MarketConnect.App/Program.cs) currently starts the web host and connects to the [application database](../../../MarketConnect.Data/MarketConnectDbContext.cs). Sharing screens, records and rules still need to be introduced. Add them as each journey needs them. Keep account access with the identity service and use the member app for listings, activity and exchanges. Staff verification and moderation are new workflows.

## Delivery order

| Increment | Demonstrable outcome | Criteria | Effort |
|---|---|---:|---|
| [M1 · Join and sign in](01-join.md) | A Visitor can become a Member, reach the sharing home and sign out safely. | 24 | L |
| [M2 · Recover or delete an account](02-account.md) | A Member can regain access or permanently leave while the account has no outstanding obligations. | 7 | M |
| [M3 · Publish and find nearby listings](03-discover.md) | A Sharer can publish an item or produce and another person can find it without learning a private address. | 13 | L |
| [M4 · Verify a Member and notify them](04-verify.md) | A Member can submit evidence, see a decision and correct a rejected submission. | 12 | M |
| [M5 · Report a problem and resolve it](05-moderate.md) | A Member can report a listing or profile and staff can resolve the case and explain the result. | 12 | L |
| [M6 · Request a listing and manage expiry](06-request.md) | A Seeker can ask for a listing and a Sharer can assess or decline the request. Unanswered requests expire. | 11 | M |
| [M7 · Accept, negotiate or cancel](07-agree.md) | Two Members can agree terms privately or end the arrangement before handover. | 10 | L |
| [M8 · Complete a produce collection and review it](08-collect.md) | Two neighbours can finish their first exchange and leave named reviews without starting a loan. | 6 | M |
| [M9 · Lend, extend and return an item](09-lend.md) | A borrower can see what is due and a Sharer can recover the item, close the loan and lend it again. | 14 | L |

The order and M/L estimates are planning judgments. M indicates a focused journey and L involves several people, decisions or changes of state. These sizes reflect the starting solution and workflow complexity. For example, M1 has many checks but can reuse identity infrastructure. M9 has fewer checks and introduces the loan clock and several restrictions.

M2 and M3 can both start after M1. M4 needs an account and uses M3 to demonstrate trust on a real listing. M5 adds staff protection before M6 introduces direct requests. M7 pairs acceptance with private conversation so no accepted request is left without a way to agree or cancel. M8 and M9 share the handover behaviour.

## Shared checks

A criterion has one primary checklist entry. When it covers a later behaviour, leave it open until the relevant follow-up passes. Keep the parent story open until every part is verified. The original MVP supplies the priorities, actors and notes throughout.

| First check | Repeat when the scenario becomes possible |
|---|---|
| M1 · US-002 AC1, US-046, US-053 AC1 | M3 browsing, M6 request after sign-in and return to the listing. Check permissions and auditing on each new protected action, including staff actions. |
| M2 · US-009 AC1, AC3–4 | M7 exchange and conversation history, M8 attributed reviews and M9 closed loans. Test AC2 with an active exchange in M7 and an unreturned loan in M9. |
| M3 · US-001 AC2, US-010 AC1 | M4 verification, M6 request summaries and M8 reputation after a review. Maintain approximate location throughout. |
| M4–M5 · US-008, US-048 AC1 | M6 requests, M7 conversations and active counterparties, M9 overdue alerts and safe returns. Check that opening an urgent alert alone does not clear the condition. |
| M7 · US-015 AC4, US-019 AC2, US-021 AC1–2 | M8 pending, cancelled and completed collections. M9 active and returned loans. Only completed exchanges permit reviews. |
| M8 · US-017 AC1 and AC3, US-021 AC3 | M9 first confirmation must leave the clock stopped. After both confirmations use the return route for a loan. |

### Boundaries inherited from the roadmap

- [Iteration 1](../01-claims-and-member-trust.md) supplies vouch creation and claims. Preserve the vouch displays in US-010 and US-014. Recheck US-009, US-020, US-021 and US-048 with claims then. A Sharer can extend an overdue loan in M9 without adding the later mutual extension workflow.
- [Iteration 3](../03-skills-and-community-projects.md) supplies time and skills listings and project commitments. Retain the kind filter in US-012 and check populated results and the suspension restriction on commitments then.
- Member email confirmation and deletion confirmation belong in the MVP. Optional email preferences and commercial roles stay in [Iteration 4](../04-commercial-roles-and-account-controls.md).

## Story coverage

Each M number identifies a delivery portion of its parent story. For example, US-007 in M3 covers publication and expiry, while M8 covers collection. The checklists reproduce the source criteria and retain their original numbers.

| Original story | Capability | Primary checklist entries |
|---|---|---|
| [US-001](../00-mvp.md#us-001) | Browse local listings without an account | [M3](03-discover.md) AC1, AC2, AC3 |
| [US-002](../00-mvp.md#us-002) | Create an account (Member registration on shared spine) | [M1](01-join.md) AC1, AC2, AC3, AC4, AC5 |
| [US-003](../00-mvp.md#us-003) | Be prompted to join at the point of acting | [M6](06-request.md) AC1, AC2 |
| [US-005](../00-mvp.md#us-005) | Verify my identity or address (admin-reviewed) | [M4](04-verify.md) AC1, AC2, AC3, AC4, AC5 |
| [US-006](../00-mvp.md#us-006) | Report a listing or a Member | [M5](05-moderate.md) AC1, AC2, AC3 |
| [US-007](../00-mvp.md#us-007) | List surplus produce | [M3](03-discover.md) AC1, AC2 · [M8](08-collect.md) AC3 |
| [US-008](../00-mvp.md#us-008) | View my in-app activity and alerts | [M4](04-verify.md) AC1, AC2 · [M5](05-moderate.md) AC3 · [M6](06-request.md) AC4 |
| [US-009](../00-mvp.md#us-009) | Delete my account | [M2](02-account.md) AC1, AC3, AC4 · [M7](07-agree.md) AC2 |
| [US-010](../00-mvp.md#us-010) | See distance alongside trust signals | [M3](03-discover.md) AC1, AC2, AC3 |
| [US-051](../00-mvp.md#us-051) | Register a New Account | [M1](01-join.md) AC1, AC2, AC3, AC4, AC5 |
| [US-052](../00-mvp.md#us-052) | Verify Email Address (Email Confirmed) | [M1](01-join.md) AC1, AC2, AC3, AC4 |
| [US-053](../00-mvp.md#us-053) | Log In to the Platform | [M1](01-join.md) AC1, AC2, AC3, AC4, AC5 |
| [US-011](../00-mvp.md#us-011) | List an item for lending | [M3](03-discover.md) AC1, AC2 · [M9](09-lend.md) AC3, AC4 |
| [US-012](../00-mvp.md#us-012) | Search listings by proximity and kind | [M3](03-discover.md) AC1, AC2 · [M9](09-lend.md) AC3 |
| [US-013](../00-mvp.md#us-013) | Request a listing | [M6](06-request.md) AC1, AC3, AC4, AC5 · [M9](09-lend.md) AC2 |
| [US-014](../00-mvp.md#us-014) | Respond to a request | [M6](06-request.md) AC1, AC3, AC4 · [M7](07-agree.md) AC2 |
| [US-015](../00-mvp.md#us-015) | Negotiate terms in a conversation | [M7](07-agree.md) AC1, AC2, AC3, AC4 |
| [US-016](../00-mvp.md#us-016) | Edit a listing | [M3](03-discover.md) AC1 · [M6](06-request.md) AC2 · [M9](09-lend.md) AC3 |
| [US-054](../00-mvp.md#us-054) | Reset Forgotten Password | [M2](02-account.md) AC1, AC2, AC3, AC4 |
| [US-055](../00-mvp.md#us-055) | Log Out and Session Expiry | [M1](01-join.md) AC1, AC2, AC3 |
| [US-046](../00-mvp.md#us-046) | Authenticated-route protection and out-of-scope request rejection | [M1](01-join.md) AC1, AC2 |
| [US-047](../00-mvp.md#us-047) | Review the verification queue | [M4](04-verify.md) AC1, AC2, AC3, AC4, AC5 |
| [US-048](../00-mvp.md#us-048) | Suspend or reinstate a Member | [M5](05-moderate.md) AC1, AC4 · [M9](09-lend.md) AC2, AC3 |
| [US-043](../00-mvp.md#us-043) | Triage a report | [M5](05-moderate.md) AC1, AC3, AC4 · [M7](07-agree.md) AC2 |
| [US-044](../00-mvp.md#us-044) | Resolve a report | [M5](05-moderate.md) AC1, AC2, AC3 |
| [US-017](../00-mvp.md#us-017) | Two-party handover confirmation and loan clock | [M8](08-collect.md) AC1, AC3 · [M9](09-lend.md) AC2 |
| [US-018](../00-mvp.md#us-018) | See what I hold and when it is due | [M9](09-lend.md) AC1, AC2, AC3 |
| [US-019](../00-mvp.md#us-019) | Rate and review a completed exchange (core) | [M7](07-agree.md) AC2 · [M8](08-collect.md) AC1, AC3 |
| [US-020](../00-mvp.md#us-020) | Confirm return, overdue flag and Sharer-side extension | [M9](09-lend.md) AC1, AC2, AC3 |
| [US-021](../00-mvp.md#us-021) | Cancel before handover (core) | [M7](07-agree.md) AC1, AC2 · [M8](08-collect.md) AC3 |

## Reconciliation

All 30 original stories and 109 acceptance criteria are assigned. 13 stories span multiple checklists, with 28 portions across those stories. No story scope or criteria are unassigned and no source information was intentionally discarded. This is coverage of the plan. Product verification remains open.

## Implementation plans

Local planning IDs group existing checklist entries without adding to the roadmap totals. See [actors](actors.md) and [bounded contexts](bounded-contexts.md).

<!-- aspire-story-planner:index:start -->
| ID | Story | Actor | Status | Bounded context | Updated |
|---|---|---|---|---|---|
| US-0056 | [Join and control my sharing profile](01-join/story.md) · [Plan](01-join/implementation-plan.md) · [Evidence](01-join/traceability.md) | visitor | Planned | identity-access | 2026-12-14 |
| US-0057 | [Recover or delete my account](02-account/story.md) · [Plan](02-account/implementation-plan.md) · [Evidence](02-account/traceability.md) | member | Planned | identity-access | 2026-12-15 |
| US-0058 | [Publish and find nearby listings](03-discover/story.md) · [Plan](03-discover/implementation-plan.md) · [Evidence](03-discover/traceability.md) | member | Done | sharing | 2026-12-15 |
| US-0059 | [Verify a Member and notify them](04-verify/story.md) · [Plan](04-verify/implementation-plan.md) · [Evidence](04-verify/traceability.md) | member | In progress | sharing | 2026-12-16 |
| US-0060 | [Report a problem and resolve it](05-moderate/story.md) · [Plan](05-moderate/implementation-plan.md) · [Evidence](05-moderate/traceability.md) | member | Planned | sharing | 2026-12-16 |
| US-0061 | [Request a listing and manage expiry](06-request/story.md) · [Plan](06-request/implementation-plan.md) · [Evidence](06-request/traceability.md) | member | Planned | sharing | 2026-12-16 |
| US-0062 | [Accept, negotiate or cancel an exchange](07-agree/story.md) · [Plan](07-agree/implementation-plan.md) · [Evidence](07-agree/traceability.md) | member | Planned | sharing | 2026-12-16 |
| US-0063 | [Complete a produce collection and review it](08-collect/story.md) · [Plan](08-collect/implementation-plan.md) · [Evidence](08-collect/traceability.md) | member | Planned | sharing | 2026-12-17 |
| US-0064 | [Lend, extend and return an item](09-lend/story.md) · [Plan](09-lend/implementation-plan.md) · [Evidence](09-lend/traceability.md) | member | In progress | sharing | 2026-12-17 |
<!-- aspire-story-planner:index:end -->

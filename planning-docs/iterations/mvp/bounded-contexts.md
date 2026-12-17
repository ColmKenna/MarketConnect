# MVP bounded contexts

## identity-access — Identity & Access

**Status** Confirmed · **Purpose** Create accounts and control sign-in.
**Evidence** MarketConnect.Admin/Program.cs and MarketConnect.Admin/Pages/Account.
**Language** Account means the identity record. Email confirmation proves inbox access. A session permits authenticated requests.
**Downstream** Sharing consumes the identity contract from [US-0056](01-join/story.md). [US-0057](02-account/story.md) adds recovery, session revocation and account closure. [US-0058](03-discover/story.md) reuses the confirmed session.

For [US-0059](04-verify/story.md), Identity & Access owns the registered full name, password confirmation and reviewer permission. Email confirmation alone grants no verification status.

For [US-0060](05-moderate/story.md), Identity & Access owns `SysAdmin` authority, explicit `Moderator` grant administration, and admin audit infrastructure.

For [US-0061](06-request/story.md), Identity & Access keeps registration and sign-in unchanged. Its member sign-in and registration pages gain a "Back to browsing" link, and the member app consumes a return cookie after sign-in.

## sharing — Sharing

**Status** Confirmed · **Purpose** Let Members participate while controlling profile visibility.
**Evidence** [M1](01-join.md), MarketConnect.App/Program.cs and MarketConnect.Data/MarketConnectDbContext.cs. Sharing owns profile storage and supplies eligibility and erasure acknowledgements for M2.
**Language** Profile name identifies the Member to neighbours. Private profile limits optional content. Verified means staff approval.
**Upstream** Identity & Access, later staff review in M4. **Stories** [US-0056](01-join/story.md), [US-0057](02-account/story.md), [US-0058](03-discover/story.md)

Sharing owns listings and discovery. Each listing keeps its own pickup locality. A temporary search origin does not change the saved profile location.

**M4 extension** · [US-0059](04-verify/story.md) adds independent identity and address approvals, review reservations, private evidence handling and Member activity. From M4, use residential locality for Member distances and default search locality for discovery. A reviewer’s queue claim reserves a case for 15 minutes.

**M5 extension** · [US-0060](05-moderate/story.md) adds listing and profile reporting, grouped moderation cases with 15-minute Moderator claims and severity ordering, permanent vs. soft listing removal (with edit-and-resubmit), formal warnings, `SysAdmin` suspension/reinstatement (restricted `/Suspended` view and `SuspensionHidden` listing visibility), configurable seven-year case and suspension retention, and generalized Activity alert navigation.

**M6 extension** · [US-0061](06-request/story.md) adds listing requests (Open, Declined, Expired, Closed, with Accepted reserved for M7), Seeker-set expiry windows with a 24-hour nudge and seven-day extension, condition-driven pinned Activity alerts, material-change alerts, and closure of requests when a listing becomes unavailable or a party is suspended (implementing the M5 counterparty hook). *Closed* request is distinct from a closed moderation case, and request expiry is distinct from produce spoil-by expiry.

**M7 extension** · [US-0062](07-agree/story.md) adds **exchanges**:
- An exchange opens when a Sharer accepts a request. Its states are Negotiating, Agreed, Abandoned, Cancelled and Closed, and M8 adds the handover states.
- A **hold** is one active exchange per listing. It hides the listing from discovery and new requests while leaving other open requests open. A hold is distinct from `Paused` and from `WhereCurrent` visibility.
- Exchanges carry structured **terms** (handover date, return-by date, quantity, what is given in return). At most one proposal is pending at a time, and a change to agreed terms takes effect only when accepted.
- Exchanges have a private **conversation**. A party abandons before agreement, or cancels with a reason after it. Suspension or listing removal closes the exchange through the M5 counterparty hook.
- Sharing supplies active exchanges to Identity & Access as account-deletion blockers. Moderators read a reported conversation only after an explicit, audited open.
- *Cancelled* exchange (a party's decision after agreement) is distinct from *Closed* exchange (suspension or removal) and from a closed request.

**M8 extension** · [US-0063](08-collect/story.md) adds produce collection and named sharing reviews.

- The first confirmation freezes terms, withdraws pending changes and keeps the hold and cancellation option. Two complete the exchange and close the produce listing without a loan.
- A submitted review is private to its author until both submit or 14 days elapse from completion. Only published ratings contribute to reputation. Publication ends neither ownership nor editing rights.

**M9 extension** · [US-0064](09-lend/story.md) adds **loans** for items:
- Two handover confirmations on an item exchange start an *On loan* exchange. Its due date is the frozen agreed return-by date. The loan holds the listing and blocks account deletion until the Sharer confirms return, which completes the exchange through M8.
- *Overdue* starts at midnight Irish time after the due date. It persists until return or extension, blocks the Seeker's new requests and never escalates automatically. Only the Sharer extends or confirms return. The Seeker's *return report* records the claim and closes nothing.
- Suspension no longer closes a loan or an item exchange with a handover confirmation. The suspended party keeps *wind-down access* to those exchanges only.
- On-loan items appear in search with their expected return date but cannot be requested. Negotiation holds stay hidden.
- A *deleted* listing is the owner's permanent withdrawal. It is refused while any exchange holds the listing, and is distinct from moderation removal and *Paused*.
- A returned loan opens M8 reviews. The borrower's *condition of the item* score has its own reputation average, separate from produce quality.
- The development-only *handover switch* (`Features:Handover`, renamed from M8's setting) gates handover, loans and reviews for both kinds.

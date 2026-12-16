# MVP bounded contexts

## identity-access — Identity & Access

**Status** Confirmed · **Purpose** Create accounts and control sign-in.
**Evidence** MarketConnect.Admin/Program.cs and MarketConnect.Admin/Pages/Account.
**Language** Account means the identity record. Email confirmation proves inbox access. A session permits authenticated requests.
**Downstream** Sharing consumes the identity contract from [US-0056](01-join/story.md). [US-0057](02-account/story.md) adds recovery, session revocation and account closure. [US-0058](03-discover/story.md) reuses the confirmed session.

For [US-0059](04-verify/story.md), Identity & Access owns the registered full name, password confirmation and reviewer permission. Email confirmation alone grants no verification status.

For [US-0060](05-moderate/story.md), Identity & Access owns `SysAdmin` authority, explicit `Moderator` grant administration, and admin audit infrastructure.

## sharing — Sharing

**Status** Confirmed · **Purpose** Let Members participate while controlling profile visibility.
**Evidence** [M1](01-join.md), MarketConnect.App/Program.cs and MarketConnect.Data/MarketConnectDbContext.cs. Sharing owns profile storage and supplies eligibility and erasure acknowledgements for M2.
**Language** Profile name identifies the Member to neighbours. Private profile limits optional content. Verified means staff approval.
**Upstream** Identity & Access, later staff review in M4. **Stories** [US-0056](01-join/story.md), [US-0057](02-account/story.md), [US-0058](03-discover/story.md)

Sharing owns listings and discovery. Each listing keeps its own pickup locality. A temporary search origin does not change the saved profile location.

**M4 extension** · [US-0059](04-verify/story.md) adds independent identity and address approvals, review reservations, private evidence handling and Member activity. From M4, use residential locality for Member distances and default search locality for discovery. A reviewer’s queue claim reserves a case for 15 minutes.

**M5 extension** · [US-0060](05-moderate/story.md) adds listing and profile reporting, grouped moderation cases with 15-minute Moderator claims and severity ordering, permanent vs. soft listing removal (with edit-and-resubmit), formal warnings, `SysAdmin` suspension/reinstatement (restricted `/Suspended` view and `SuspensionHidden` listing visibility), configurable seven-year case and suspension retention, and generalized Activity alert navigation.

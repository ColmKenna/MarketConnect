# MVP bounded contexts

## identity-access — Identity & Access

**Status** Confirmed · **Purpose** Create accounts and control sign-in.
**Evidence** MarketConnect.Admin/Program.cs and MarketConnect.Admin/Pages/Account.
**Language** Account means the identity record. Email confirmation proves inbox access. A session permits authenticated requests.
**Downstream** Sharing consumes the approved identity contract. [US-0056](01-join/story.md) adds the proposed member journey.

For [US-0059](04-verify/story.md), Identity & Access owns the registered full name, password confirmation and reviewer permission. Email confirmation alone grants no verification status.

## sharing — Sharing

**Status** Confirmed · **Purpose** Let Members participate while controlling profile visibility.
**Evidence** [M1](01-join.md), MarketConnect.App/Program.cs and MarketConnect.Data/MarketConnectDbContext.cs. Profile storage is proposed.
**Language** Profile name identifies the Member to neighbours. Private profile limits optional content. Verified means staff approval.
**Upstream** Identity & Access, later staff review in M4. **Stories** [US-0056](01-join/story.md)

**M4 extension** · [US-0059](04-verify/story.md) adds independent identity and address approvals, review reservations, private evidence handling and Member activity. From M4, use residential locality for Member distances and default search locality for discovery. A reviewer’s queue claim reserves a case for 15 minutes.

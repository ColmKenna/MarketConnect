# MVP actors

This register covers [joining](01-join/story.md), [account recovery and deletion](02-account/story.md), [discovery](03-discover/story.md), [verification](04-verify/story.md) , [moderation](05-moderate/story.md), [requests](06-request/story.md) and [exchanges](07-agree/story.md).

## visitor — Visitor

**Status** Active · **Kind** Assignable · **Recognised by** No authenticated member session.
**Evidence** [US-002](../00-mvp.md#us-002) and [US-051](../00-mvp.md#us-051).
**Acts in** identity-access, sharing · **Stories** US-0056, [US-0057](02-account/story.md) (public reset request), [US-0058](03-discover/story.md) (anonymous discovery)

In [US-0061](06-request/story.md), a Visitor who tries to request sees a join prompt and returns to the request form after sign-in or registration in the same browser. Visitors cannot submit requests.

In [US-0059](04-verify/story.md), Visitors receive no verification data. In [US-0060](05-moderate/story.md), Visitors cannot submit reports and never see removed or suspension-hidden listings.

## member — Member

**Status** Active · **Kind** Assignable · **Recognised by** Sharing account with confirmed email and valid session for protected actions. Owner or other reader depends on the target profile.
**Evidence** [M1](01-join.md) and [M2](02-account.md) · **Acts in** identity-access, sharing · **Stories** US-0056, [US-0057](02-account/story.md), [US-0058](03-discover/story.md)

In [US-0063](08-collect/story.md), each party confirms their own side of collection and can submit and edit only their own review. Visitors see the reputation summary. Signed-in Members can read published reviews in either profile mode.

In M3, a Member acts as Sharer for their own listings and Seeker when browsing. Only the owner can manage an offer.

Recovery can start before email confirmation. Deletion requires a confirmed owner session and fresh password proof.

In [US-0059](04-verify/story.md), Members submit their own evidence and read their private history and Activity. Other Members see only approved types, dates and any previous-address qualification.

In [US-0060](05-moderate/story.md), active Members can report other Members' listings or profiles and follow Activity alerts directly to the affected item. Suspended Members remain signed in on a restricted `/Suspended` account view showing their reason and support link, blocked from browsing, listing management and reporting.

In [US-0061](06-request/story.md), an active Member requests other Members' listings as Seeker and reviews or declines requests on their own listings as Sharer. Only the two parties can see a request. Suspended Members cannot request, and their open requests close.

In [US-0062](07-agree/story.md), a Sharer accepts a request to open a private exchange with the Seeker. Only the two parties can see or act on an exchange. Either party can message, propose terms, accept or decline the other's proposal, abandon before agreement or cancel with a reason after it. Suspended Members cannot act, and their active exchanges close.

In [US-0064](09-lend/story.md), each party confirms their own side of an item handover. Only the Sharer extends a loan or confirms return. Only the Seeker reports a return. After return both can review, and only the Seeker rates the item's condition. Visitors and other Members see only that an item is on loan and when it is expected back. A suspended Member keeps wind-down access to their own loans, and to item exchanges with a handover confirmation, from `/Suspended`. That access stops when those exchanges end. Loans with a suspended party no longer close.

## verification-reviewer — Verification Reviewer

**Status** Active · **Kind** Assignable · **Acts in** sharing, identity-access · **Story** [US-0059](04-verify/story.md)

**Recognised by** A current staff session and an explicit Verification Reviewer permission. Exclude own cases and require a current claim for evidence and decisions. **Evidence** [US-047](../00-mvp.md#us-047) and approved M4 AC-7–8. The permission is proposed for implementation.

## moderator — Moderator

**Status** Active · **Kind** Assignable · **Acts in** sharing, identity-access · **Story** [US-0060](05-moderate/story.md)

**Recognised by** A current staff session and an explicit `Moderator` grant (`ModeratorGrant`), separate from `SysAdmin` and `Verification Reviewer`. Excluded from cases where they are the reporter or reported Member, and requires a current 15-minute claim to investigate and resolve a case. **Evidence** [US-043](../00-mvp.md#us-043), [US-044](../00-mvp.md#us-044) and approved M5 AC-3–7, AC-12. Proposed for implementation.

In [US-0062](07-agree/story.md), a Moderator with a current claim on a conversation report, who is not a party, sees the conversation only after explicitly opening it. The opening and every later view are permanently recorded in `ModerationAudit`.

## staff-administrator — Authorised staff administrator

**Status** Active · **Kind** Assignable · **Acts in** identity-access, sharing · **Stories** [US-0059](04-verify/story.md), [US-0060](05-moderate/story.md)

**Recognised by** Staff `SysAdmin` authority to manage `Verification Reviewer` and `Moderator` assignments, and in M5 to suspend or reinstate Members (escalated or direct, non-self) with a mandatory reason. This alone grants no verification evidence access and no moderation queue triage access. **Evidence** `MarketConnect.Admin/Pages/Admin/Roles/Index.cshtml`, `MarketConnect.Admin/ReviewerAdministration.cs`, M4 AC-7 and M5 AC-9–10, AC-12.

In [US-0064](09-lend/story.md), suspending a party to a loan leaves the loan tracked to closure. Staff get no loan-closing action.

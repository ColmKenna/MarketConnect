# MVP actors

This register covers the [Join journey](01-join/story.md) only. Both actors are existing product personas, with no new identity role implied.

## visitor — Visitor

**Status** Active · **Kind** Assignable · **Recognised by** No authenticated member session.
**Evidence** [US-002](../00-mvp.md#us-002) and [US-051](../00-mvp.md#us-051).
**Acts in** identity-access, sharing · **Stories** US-0056

In [US-0059](04-verify/story.md), Visitors receive no verification data.

## member — Member

**Status** Active · **Kind** Assignable · **Recognised by** Sharing account with confirmed email and valid session for protected actions. Owner or other reader depends on the target profile.
**Evidence** [M1](01-join.md) · **Acts in** identity-access, sharing · **Stories** US-0056

In [US-0059](04-verify/story.md), Members submit their own evidence and read their private history and Activity. Other Members see only approved types, dates and any previous-address qualification.

## verification-reviewer — Verification Reviewer

**Status** Active · **Kind** Assignable · **Acts in** sharing, identity-access · **Story** [US-0059](04-verify/story.md)

**Recognised by** A current staff session and an explicit Verification Reviewer permission. Exclude own cases and require a current claim for evidence and decisions. **Evidence** [US-047](../00-mvp.md#us-047) and approved M4 AC-7–8. The permission is proposed for implementation.

## staff-administrator — Authorised staff administrator

**Status** Active · **Kind** Assignable · **Acts in** identity-access · **Story** [US-0059](04-verify/story.md)

**Recognised by** Staff authority to manage reviewer assignments. This alone grants no evidence access. **Evidence** MarketConnect.Admin/Pages/Admin/Roles/Index.cshtml and M4 AC-7. The exact grant mechanism is proposed.

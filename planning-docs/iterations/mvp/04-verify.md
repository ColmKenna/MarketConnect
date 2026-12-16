# M4 — Verify a Member and notify them

[MVP plan](README.md) · [M3 · Publish and find nearby listings](03-discover.md) · [M5 · Report a problem and resolve it](05-moderate.md)

**A Member can submit evidence, see a decision and correct a rejected submission.**

[US-0059 · Approved journey and scenarios](04-verify/story.md) · [Implementation plan](04-verify/implementation-plan.md) · [Traceability](04-verify/traceability.md)

The original criteria below retain their numbering. A move creates an address case awaiting evidence. The staff queue and 48-hour clock start on receipt of complete evidence. Identity and address approvals are independent.

## Starting point

M1 provides the account. M3 gives the decision a visible place on a listing. Add the verification queue to staff work and member activity to the app. Existing identity administration alone cannot award this status.

## Demonstration

1. Submit evidence for two Members. Check oldest-first ordering, ageing after 48 hours and the pending profile. Reject one with a reason and accept the resubmission.
2. Approve the second and check the dated status, alert and unseen count. Change address and complete re-verification. Inspect access history and verify evidence is deleted after each decision.

## Checks across increments

Check that an email-confirmed Member without staff verification can still participate in M6. Carry the activity list and unseen count into every later alert.

## Acceptance checklist

12 criteria · M relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-005](../00-mvp.md#us-005) · Verify my identity or address (admin-reviewed)

- [ ] **AC1** **Given** I am an unverified Member, **When** I submit identity or address evidence for review, **Then** my submission enters the administrator review queue and my profile displays "verification pending".
- [ ] **AC2** **Given** my verification submission is in the queue, **When** an Administrator approves it, **Then** my profile status updates to "Verified" with the date granted and I receive an in-app alert.
- [ ] **AC3** **Given** my verification submission is in the queue, **When** an Administrator rejects it, **Then** my status remains unverified, I am informed of the rejection reason, and I am able to submit new evidence.
- [ ] **AC4** **Given** I am a Verified Member, **When** I change my residential address in my profile, **Then** my visible status changes to "Verified (previous address)" and a re-verification submission is queued for the new address.
- [ ] **AC5** **Given** my status is "Verified (previous address)" and I have submitted new address evidence, **When** an Administrator confirms the new address, **Then** my profile status returns to "Verified".

### [US-047](../00-mvp.md#us-047) · Review the verification queue

- [ ] **AC1** **Given** Members have submitted identity or address verification evidence (`US-005` / `US-04`), **When** I open the verification review queue, **Then** pending submissions are ordered oldest first and first-time verifications are visually distinguished from address re-verifications.
- [ ] **AC2** **Given** I am reviewing a verification submission whose evidence is valid, **When** I approve the submission, **Then** the Member's status updates to Verified per `US-005` and my decision is recorded with my administrator identity and timestamp.
- [ ] **AC3** **Given** I am reviewing a verification submission whose evidence is insufficient or invalid, **When** I reject the submission, **Then** providing a rejection reason is mandatory and that reason is relayed to the Member.
- [ ] **AC4** **Given** a pending verification submission has been waiting longer than the service target window (`OI-01`, default 48 hours per `Q24`), **When** the queue renders, **Then** the submission is flagged as ageing.
- [ ] **AC5** **Given** I record an approval or rejection decision on a verification submission (G-13), **When** the decision is persisted, **Then** the uploaded evidence files are permanently deleted, only the decision outcome and metadata are retained, and every access to the evidence during review is logged.

### [US-008](../00-mvp.md#us-008) · View my in-app activity and alerts

- [ ] **AC1** **Given** platform events concerning my listings, requests, loans, or account occur, **When** I open my in-app activity view, **Then** all alerts concerning me are listed with the newest first.
- [ ] **AC2** **Given** I have new alerts that I have not yet viewed, **When** I look at the activity navigation indicator, **Then** an unseen alert count indicator is displayed until I view them.

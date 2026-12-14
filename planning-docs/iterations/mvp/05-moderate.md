# M5 — Report a problem and resolve it

[MVP plan](README.md) · [M4 · Verify a Member and notify them](04-verify.md) · [M6 · Request a listing and manage expiry](06-request.md)

**A Member can report a listing or profile and staff can resolve the case and explain the result.**

## Starting point

M3 supplies real subjects to report and M4 supplies alerts. Distinguish Moderator decisions from Administrator suspension. Existing admin sign-in and audit facilities are starting points for these separate duties.

## Demonstration

1. Report the same subject twice. Check grouping and severity order. Dismiss one case, remove an upheld listing in another and follow the notifications back to the affected listing where applicable.
2. Warn a Member or escalate for suspension. Require a reason, check hidden listings and reinstate the Member. Inspect case and suspension histories against the seven-year defaults.

## Checks across increments

Repeat alert navigation for requests in M6 and exchanges in M7. Check suspension against every new action as it appears. Private conversation access belongs with M7 and returns during suspension with M9.

## Acceptance checklist

12 criteria · L relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-006](../00-mvp.md#us-006) · Report a listing or a Member

- [ ] **AC1** **Given** I am viewing a listing, a Member profile, or a conversation, **When** I submit a report with a stated reason, **Then** the report is queued for moderation and I receive confirmation that my report was received.
- [ ] **AC2** **Given** I have reported a Member, **When** a Moderator resolves the report, **Then** I am notified of the resolution outcome.
- [ ] **AC3** **Given** an earlier report on the same subject is still open in the moderation queue, **When** I or another Member submit a repeat report on that subject, **Then** the new report is attached to the existing open report rather than creating a duplicate queue entry.

### [US-043](../00-mvp.md#us-043) · Triage a report

- [ ] **AC1** **Given** Members have submitted reports (`US-006` / `US-07`), **When** I view the moderation queue, **Then** each queue item displays the subject, reason, reporter, and age, with multiple reports against the same subject grouped together.
- [ ] **AC3** **Given** I am triaging an open report in the moderation queue, **When** I assign a severity level to the report, **Then** the moderation queue automatically reorders to prioritise higher-severity items.
- [ ] **AC4** **Given** I determine after triage that a report is frivolous or a duplicate, **When** I dismiss the report, **Then** the reporter is alerted and the dismissal is recorded in the case history.

### [US-044](../00-mvp.md#us-044) · Resolve a report

- [ ] **AC1** **Given** I have investigated a report against a listing and upheld it, **When** I resolve the report, **Then** I can remove the listing, the Sharer is alerted with the removal reason, and the reporter is alerted of the resolution.
- [ ] **AC2** **Given** I have investigated a report concerning Member behaviour and upheld it, **When** I resolve the report, **Then** I can record a formal warning against the Member or escalate the case to an Administrator for suspension (`US-048` / `US-27`).
- [ ] **AC3** **Given** any report is resolved (upheld or dismissed), **When** the resolution is saved, **Then** the full case history is retained for the configured retention period (`OI-05`, default 7 years per `Q24`).

### [US-048](../00-mvp.md#us-048) · Suspend or reinstate a Member

- [ ] **AC1** **Given** a Member's behaviour warrants removal, **When** I suspend the Member with a mandatory reason, **Then** all of their active listings are hidden, they are prevented from requesting, conversing, or committing to projects, and their active counterparties are alerted.
- [ ] **AC4** **Given** a Member is currently suspended, **When** I reinstate the Member, **Then** their listings and platform privileges are restored while the historical suspension record is retained internally (`OI-02`, default 7 years per `Q24`).

### [US-008](../00-mvp.md#us-008) · View my in-app activity and alerts

- [ ] **AC3** **Given** I am viewing my activity list, **When** I open a specific alert, **Then** I am navigated directly to the related exchange, listing, or request.

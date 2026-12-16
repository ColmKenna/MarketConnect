# M7 — Accept, negotiate or cancel

[MVP plan](README.md) · [M6 · Request a listing and manage expiry](06-request.md) · [M8 · Complete a produce collection and review it](08-collect.md)

**Two Members can agree terms privately or end the arrangement before handover.**

[US-0062 · UX and scenarios](07-agree/story.md) · [Implementation plan](07-agree/implementation-plan.md) · [Traceability](07-agree/traceability.md)

## Starting point

Requires M6 requests. Open the conversation only when the Sharer accepts. Connect the existing moderation, deletion and suspension rules to the new exchange immediately.

## Demonstration

1. Accept a request. Follow the alert to the exchange, propose terms and change them. Confirm the original agreement stands until the other party accepts the change. Try deleting an account during the exchange.
2. Abandon one negotiation. Cancel another agreed exchange with a reason and check availability and notifications. Neither permits a review. Open a reported conversation as a Moderator and check the permanent access record.

## Checks across increments

Check suspension blocks conversation and alerts counterparties. Recheck former-member attribution after eligible deletion. In M8 try cancelling after only one confirmation, then after both. Verify review restrictions again when reviews are available.

## Acceptance checklist

10 criteria · L relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-014](../00-mvp.md#us-014) · Respond to a request

- [ ] **AC2** **Given** I am reviewing an open request, **When** I accept the request, **Then** an exchange is opened between us and the Seeker is alerted.

### [US-015](../00-mvp.md#us-015) · Negotiate terms in a conversation

- [ ] **AC1** **Given** a Sharer has accepted a Seeker's request, **When** the exchange opens, **Then** a private conversation opens where both parties can exchange messages and submit structured term proposals.
- [ ] **AC2** **Given** one party has proposed exchange terms in the conversation, **When** the counterparty accepts those terms, **Then** the agreed terms are recorded against the exchange and remain visible to both parties.
- [ ] **AC3** **Given** terms have already been agreed on an exchange, **When** either party proposes a change to the agreed terms, **Then** the modified terms do not take effect unless and until the other party explicitly accepts them.
- [ ] **AC4** **Given** an exchange is in negotiation prior to handover, **When** either party abandons the negotiation, **Then** the exchange closes and neither party is permitted to leave a review.

### [US-021](../00-mvp.md#us-021) · Cancel before handover (core)

- [ ] **AC1** **Given** an exchange has agreed terms but handover has not yet been confirmed by both parties, **When** I cancel the exchange and provide a cancellation reason, **Then** the exchange closes as cancelled, the counterparty is alerted, and the listing becomes available again.
- [ ] **AC2** **Given** an exchange has been closed as cancelled before handover, **When** either party views the closed exchange, **Then** no review may be left by either party.

### [US-009](../00-mvp.md#us-009) · Delete my account

- [ ] **AC2** **Given** I have one or more active exchanges, open claims, or unreturned loans, **When** I attempt to delete my account, **Then** deletion is refused and I am shown the specific items that must be closed or resolved first.

### [US-043](../00-mvp.md#us-043) · Triage a report

- [ ] **AC2** **Given** a report concerns a private conversation between Members, **When** I open the conversation report for investigation, **Then** the private conversation content becomes visible to me from that point and my access is permanently logged in the audit trail.

### [US-019](../00-mvp.md#us-019) · Rate and review a completed exchange (core)

- [ ] **AC2** **Given** an exchange is still active, pending, or cancelled (not completed), **When** I attempt to leave a review, **Then** review submission is prevented.

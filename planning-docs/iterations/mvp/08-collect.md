# M8 — Complete a produce collection and review it

[MVP plan](README.md) · [M7 · Accept, negotiate or cancel](07-agree.md) · [M9 · Lend, extend and return an item](09-lend.md)

[US-0063 · Approved UX and scenarios](08-collect/story.md) · [Implementation plan](08-collect/implementation-plan.md) · [Traceability](08-collect/traceability.md)

The first confirmation freezes the agreed terms and withdraws any pending change. Either party can still cancel until the second confirmation.

**Two neighbours can finish their first exchange and leave named reviews without starting a loan.**

## Starting point

M7 supplies agreed terms. Start with produce because collection ends the arrangement. Use the same two confirmations for a borrowed tool in M9.

## Demonstration

1. Agree to collect produce. Confirm as one party and check who is outstanding. Cancel this example before the second confirmation. Repeat with both confirmations and verify the listing closes without a loan.
2. Submit one review and verify that only the author sees it. Submit the other to publish both. Repeat with one review and advance 14 days. Check late submission, editing, duplicates, cancellation and former-member attribution after eligible deletion.

## Checks across increments

Recheck the public reputation summary and private profile. After both confirmations cancellation is unavailable. The return option applies to tools in M9. Produce has no return obligation.

## Acceptance checklist

The original criteria below retain their source wording. [M8 refinements](08-collect/story.md#5-user-stories) govern delivery. Produce completes immediately without a return path. Named reviews publish together or at 14 days, when new submissions close. Authors can still edit.

6 criteria · M relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-017](../00-mvp.md#us-017) · Two-party handover confirmation and loan clock

- [ ] **AC1** **Given** an exchange has agreed terms, **When** both the Sharer and the Seeker confirm that physical handover has taken place, **Then** the exchange status transitions to active.
- [ ] **AC3** **Given** only one party has confirmed handover, **When** the exchange is viewed by either party, **Then** the exchange remains pending handover and both parties are shown whose confirmation is still outstanding.

### [US-007](../00-mvp.md#us-007) · List surplus produce

- [ ] **AC3** **Given** a Seeker collects the surplus produce and handover is confirmed, **When** the exchange completes, **Then** no return loan is created or expected and the produce listing is closed.

### [US-021](../00-mvp.md#us-021) · Cancel before handover (core)

- [ ] **AC3** **Given** handover has already been confirmed on an exchange, **When** I attempt to cancel the exchange, **Then** cancellation is refused and I am directed to the loan return or claim paths.

### [US-019](../00-mvp.md#us-019) · Rate and review a completed exchange (core)

- [ ] **AC1** **Given** an exchange I was party to has completed, **When** I submit a rating and written review of the counterparty, **Then** the review is published on the counterparty's profile attributed with my display name.
- [ ] **AC3** **Given** I have already submitted a review for a completed exchange, **When** I return to the review option for that exchange, **Then** my existing review is shown and can be edited, and I am prevented from creating a second review for the same exchange.

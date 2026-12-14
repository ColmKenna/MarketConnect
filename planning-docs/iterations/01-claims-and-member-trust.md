# Iteration 1 — Claims and member trust

[Roadmap](README.md) · [MVP](00-mvp.md) · [Iteration 2](02-paid-exchanges.md) · [Coverage](coverage.md)

**Members can resolve a problem loan and control future contact.**

9 stories · 25 acceptance criteria · L estimated effort

Requires tracked loans, profiles and staff access. Open the claim before testing review deferral and adjudication. Revisit MVP vouches, cancellation guidance and suspension during a claim.

## Walkthrough

1. Have a Verified Member vouch for a peer. Agree how to hand over an item and propose a new date on the active loan. Compare mutual agreement with the existing Sharer extension.
2. Let the loan become overdue. Have the Sharer open a claim, collect statements and have a Moderator decide it. Check review availability before and after the decision and the outcome on the relevant profile.
3. Leave a Moderator’s information request unanswered past 72 hours and check the Moderator can decide on available evidence. Block a counterparty during an exchange and test both completion and future contact. Export member data.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-022](#us-022) · Vouch for another Member — Should · M
- [ ] [US-023](#us-023) · Report damage, loss, or non-return — Should · M
- [ ] [US-024](#us-024) · Agree a handover method — Should · S
- [ ] [US-045](#us-045) · Resolve a damage, loss, or non-return claim — Should · L
- [ ] [US-025](#us-025) · Extend an active loan by mutual agreement — Should · M
- [ ] [US-026](#us-026) · Export my data — Should · M
- [ ] [US-027](#us-027) · Block a Member — Should · M
- [ ] [US-028](#us-028) · Dispute outcome on profiles and review deferral during disputes — Must · S
- [ ] [US-029](#us-029) · Raise a claim from an overdue loan — Must · S

## Recheck earlier stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-020](00-mvp.md#us-020) AC3 | [US-023](01-claims-and-member-trust.md#us-023) · Report damage, loss, or non-return | Iteration 1 |
| [US-048](00-mvp.md#us-048) AC2 | [US-023](01-claims-and-member-trust.md#us-023) · Report damage, loss, or non-return | Iteration 1 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-022

**Vouch for another Member** · [Source](../marketconnect_product_elaboration.md#L233)

Delivery #31 · Source: US-05 · Stage: Iteration 1

**As a** Member, **I want** to vouch for someone I know and trust, **so that** they can participate before building their own exchange history.


- **AC1** **Given** I am an Administrator-Verified Member (`US-005`), **When** I vouch for another Member, **Then** my vouch appears on their profile attributed to me.
- **AC2** **Given** I have previously vouched for a Member, **When** I withdraw my vouch, **Then** the vouch no longer appears on their profile.
- **AC3** **Given** my own account is not yet Verified (`US-005`), **When** I attempt to vouch for another Member, **Then** the action is blocked and I am told that identity/address verification is required before vouching.

### US-023

**Report damage, loss, or non-return** · [Source](../marketconnect_product_elaboration.md#L241)

Delivery #32 · Source: US-14 · Stage: Iteration 1

**As a** Member (Sharer), **I want** to raise a claim when my item comes back broken or not at all, **so that** it is addressed rather than absorbed silently.


- **AC1** **Given** I am the Sharer on an active or recently closed loan, **When** I raise a damage, loss, or non-return claim, **Then** the exchange is marked as disputed and a Moderator is notified.
- **AC2** **Given** a claim is currently open on an exchange, **When** either party attempts to leave a review for that exchange, **Then** reviewing is deferred until the claim is resolved.
- **AC3** **Given** I have raised a claim against a Seeker, **When** the Seeker accepts responsibility directly within the claim flow, **Then** the agreed outcome is recorded on the exchange and closed without requiring Moderator adjudication.

### US-024

**Agree a handover method** · [Source](../marketconnect_product_elaboration.md#L249)

Delivery #33 · Source: US-19 · Stage: Iteration 1

**As a** Member (Seeker), **I want** to agree how the resource gets from them to me, **so that** collection actually happens.


- **AC1** **Given** an exchange is open between a Sharer and a Seeker, **When** we agree on a handover method, time, and place, **Then** the handover arrangement is recorded on the exchange and visible to both parties.
- **AC2** **Given** a handover arrangement has been recorded, **When** either party updates or changes the arrangement, **Then** the counterparty is immediately notified of the change.

### US-045

**Resolve a damage, loss, or non-return claim** · [Source](../marketconnect_product_elaboration.md#L434)

Delivery #34 · Source: US-30 · Stage: Iteration 1

**As a** Moderator, **I want** to adjudicate claims the parties cannot settle themselves, **so that** disputes end with a recorded outcome rather than festering.


- **AC1** **Given** a damage, loss, or non-return claim (`US-023` / `US-14`) has been escalated to moderation, **When** I open the claim, **Then** the exchange history, agreed terms, conversation messages, and statements from both parties are visible to me.
- **AC2** **Given** I am reviewing an escalated claim and need clarification, **When** I request further information from either or both parties, **Then** their submitted responses are attached directly to the claim record.
- **AC3** **Given** I have reached a decision on an escalated claim, **When** I record the resolution, **Then** the outcome is recorded on the exchange, both parties are alerted, deferred reviews are unlocked (D-10), and the dispute outcome is reflected on the relevant profile(s) (`US-028`).
- **AC4** **Given** I have requested information or a response from a party on an open claim (`OI-03`, default 72 hours per `Q24`), **When** that party remains silent past the stated response window, **Then** I am permitted to resolve the claim based on the available evidence.

### US-025

**Extend an active loan by mutual agreement** · [Source](../marketconnect_product_elaboration.md#L256)

Delivery #35 · Source: US-34 · Stage: Iteration 1

**As a** Member (Seeker holding a borrowed item), **I want** to ask for more time before it is due, **so that** a late return is agreed rather than a breach.


- **AC1** **Given** I hold an active loan, **When** I propose a new return date, **Then** the Sharer is alerted and presented with options to accept or decline the extension.
- **AC2** **Given** I have proposed a loan extension, **When** the Sharer accepts the proposal, **Then** the loan due date is updated for both parties.
- **AC3** **Given** I have proposed a loan extension, **When** the Sharer declines the proposal, **Then** the original due date stands and I am alerted.
- **AC4** **Given** the loan I hold is already flagged as overdue, **When** I propose a new return date and the Sharer accepts it, **Then** the proposal is permitted and the Sharer's acceptance clears the overdue flag.

### US-026

**Export my data** · [Source](../marketconnect_product_elaboration.md#L265)

Delivery #36 · Source: US-38 · Stage: Iteration 1

**As a** Member, **I want** a copy of the personal data the platform holds about me, **so that** my right to data portability is honoured.


- **AC1** **Given** I request a personal data export from my account settings, **When** the export package is ready, **Then** I can download a structured export file containing my profile, listings, exchanges, reviews, and conversations.
- **AC2** **Given** my data export includes conversation histories, **When** the export is generated, **Then** it includes only my own messages and the counterparties' messages sent to me in those conversations.
- **AC3** **Given** my data export has been generated, **When** anyone attempts to access the download link, **Then** it is accessible only to my authenticated account and expires after a limited time window.

### US-027

**Block a Member** · [Source](../marketconnect_product_elaboration.md#L273)

Delivery #37 · Source: US-39 · Stage: Iteration 1

**As a** Member, **I want** to block someone, **so that** they can no longer contact me or request my listings.


- **AC1** **Given** I choose to block another Member, **When** the block is saved, **Then** that Member can no longer message me, request my listings, or commit to my community projects, and they are not notified that they have been blocked.
- **AC2** **Given** I block a Member while an active exchange is already in progress between us, **When** the block is applied, **Then** the existing exchange remains open so it can be completed or closed, after which the block applies fully to all future interactions.
- **AC3** **Given** I have blocked one or more Members, **When** I view my blocked members list, **Then** I can unblock any Member on the list.

### US-028

**Dispute outcome on profiles and review deferral during disputes** · [Source](../marketconnect_product_elaboration.md#L281)

Delivery #38 · Source: US-06B · Stage: Iteration 1

**As a** Member, **I want** to rate the other party after an exchange completes, **so that** future Members can judge whether to trust them.

*(Split from `US-06` Rate and review a completed exchange.)*


- **AC1** **Given** an exchange ended in an unresolved dispute adjudicated by a Moderator (`US-045` / `US-30`), **When** a Member views the profile and ratings of the party found at fault, **Then** the recorded dispute outcome is visible alongside their rating summary.
- **AC2** **Given** a damage, loss, or non-return claim (`US-023` / `US-14`) is open on an exchange (D-10), **When** either party attempts to submit a review, **Then** review submission remains deferred while the dispute is open and becomes available immediately once the dispute is resolved.

### US-029

**Raise a claim from an overdue loan** · [Source](../marketconnect_product_elaboration.md#L289)

Delivery #39 · Source: US-13B · Stage: Iteration 1

**As a** Member (Sharer), **I want** to confirm my item came back or escalate an unreturned overdue loan to a claim, **so that** the loan closes or is formally addressed.

*(Split from `US-13` Confirm return of a lent item.)*


- **AC1** **Given** an active loan of my item has passed its due date and is flagged overdue (D-09), **When** I view the overdue loan actions, **Then** I can choose to confirm return, extend the due date, or raise a formal damage/loss/non-return claim (`US-023` / `US-14`), while the platform never auto-escalates without my choice.

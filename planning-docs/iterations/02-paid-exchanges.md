# Iteration 2 — Paid exchanges

[Roadmap](README.md) · [Iteration 1](01-claims-and-member-trust.md) · [Iteration 3](03-skills-and-community-projects.md) · [Coverage](coverage.md)

**A Seeker can pay for an exchange and the Sharer can receive the proceeds.**

6 stories · 18 acceptance criteria · L estimated effort

Requires agreed exchanges and the claim decision path. Connect payment and payout before checking handover, cancellation and refunds together.

## Walkthrough

1. Agree a paid exchange. Attempt handover before payment, then complete payment and compare gross, platform share and net with commission at the 0% default and with a configured rate.
2. Try a Sharer whose payout setup is incomplete. Follow the held funds through onboarding and check that both parties can see the payment outcome.
3. Cancel a paid exchange before handover and check a full refund. Compare a Moderator-directed partial refund with a failed refund and its recorded status.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-030](#us-030) · Pay through the platform — Should · L
- [ ] [US-031](#us-031) · Set up payouts and receive funds — Should · L
- [ ] [US-032](#us-032) · Refund a payment — Should · M
- [ ] [US-049](#us-049) · Commission capture on platform payments — Could\* · M
- [ ] [US-033](#us-033) · Payment gate on handover confirmation — Must · S
- [ ] [US-034](#us-034) · Refund on cancelling a paid exchange — Must · S

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-030

**Pay through the platform** · [Source](../marketconnect_product_elaboration.md#L296)

Delivery #40 · Source: US-18 · Stage: Iteration 2

**As a** Member (Seeker), **I want** to send agreed money through the platform, **so that** neither of us has to handle cash or trade bank details.


- **AC1** **Given** the agreed terms of an exchange include a monetary amount (D-13), **When** I complete payment via the integrated Payment Provider, **Then** the payment is recorded against the exchange and the Sharer is alerted.
- **AC2** **Given** the agreed terms of an exchange do not include any monetary amount, **When** the exchange progresses to handover, **Then** no payment step is presented to either party.
- **AC3** **Given** the agreed terms include money and I attempt to pay, **When** the payment fails at the Payment Provider, **Then** the exchange remains in the awaiting-payment state and I am able to retry the payment.
- **AC4** **Given** the agreed terms include money (G-05), **When** the payment has not yet completed, **Then** handover confirmation is unavailable to both parties until payment completes.
- **AC5** **Given** a platform payment completes (G-04), **When** the payment record is persisted, **Then** it stores the gross amount, the platform share (0% until D-03 is enabled via `US-049` / `US-43`), and the net amount payable to the Sharer.

### US-031

**Set up payouts and receive funds** · [Source](../marketconnect_product_elaboration.md#L306)

Delivery #41 · Source: US-31 · Stage: Iteration 2

**As a** Member (Sharer), **I want** to receive money paid to me through the platform, **so that** agreed payments actually reach me.


- **AC1** **Given** I have not yet connected a payout account, **When** I enable paid terms on an exchange or receive my first platform payment, **Then** I am prompted to onboard a payout account with the Payment Provider.
- **AC2** **Given** my payout account with the Payment Provider is active, **When** a Seeker completes a payment to me, **Then** the net amount is routed to my payout account on the provider's schedule and the payout is recorded.
- **AC3** **Given** a Seeker pays for an exchange while my payout account onboarding is still incomplete (NFR-01), **When** the Seeker submits payment, **Then** paying remains available to the Seeker and the Payment Provider holds the funds until my onboarding completes.
- **AC4** **Given** a payout transfer to my payout account is attempted, **When** the payout fails, **Then** I am alerted and directed to correct my payout account details.

### US-032

**Refund a payment** · [Source](../marketconnect_product_elaboration.md#L315)

Delivery #42 · Source: US-32 · Stage: Iteration 2

**As a** Member (party to a paid exchange that did not go ahead), **I want** the payment returned, **so that** money follows the outcome of the exchange.


- **AC1** **Given** an exchange has a completed platform payment, **When** the exchange is cancelled before handover (`US-034` / `US-33B`), **Then** a full refund is initiated via the Payment Provider and both parties are alerted.
- **AC2** **Given** a paid exchange is in dispute, **When** a Moderator's claim resolution (`US-045` / `US-30`) directs a full or partial refund, **Then** a refund is initiated for the directed amount and recorded against the exchange.
- **AC3** **Given** a refund has been initiated, **When** the Payment Provider confirms the refund, **Then** the exchange payment record displays the refunded amount and refund date.
- **AC4** **Given** a refund has been initiated, **When** the refund fails at the Payment Provider, **Then** the exchange is flagged and a Moderator is alerted to intervene.

### US-049

**Commission capture on platform payments** · [Source](../marketconnect_product_elaboration.md#L474)

Delivery #43 · Source: US-43 · Stage: Iteration 2

**As an** Administrator (Platform Operator), **I want** a configurable commission deducted from platform payments, **so that** the commission revenue model can be enabled without rework.


- **AC1** **Given** a positive platform commission rate is configured (`D-03` `(inferred)`), **When** a Seeker completes a platform payment (`US-030` / `US-18`), **Then** the platform share is deducted via the Payment Provider split and the Sharer receives the net amount.
- **AC2** **Given** the platform commission rate is configured to zero, **When** a Seeker completes a platform payment, **Then** payout behaviour is identical to the 0% MVP baseline and payment records still explicitly store gross, platform share (0), and net amounts.
- **AC3** **Given** a platform payment with a deducted commission is subsequently refunded (`US-032` / `US-32`), **When** the refund is issued, **Then** the platform commission share is refunded proportionately alongside the Sharer's net share.

### US-033

**Payment gate on handover confirmation** · [Source](../marketconnect_product_elaboration.md#L324)

Delivery #44 · Source: US-12B · Stage: Iteration 2

**As a** Member (Sharer / Seeker), **I want** handover confirmation gated on completed payment when terms include money, **so that** physical handover only occurs after agreed funds are secured.

*(Split from `US-12` Confirm handover.)*


- **AC1** **Given** the agreed terms of an exchange include a monetary amount (G-05), **When** either party views the handover confirmation control before payment has completed, **Then** handover confirmation is disabled and unavailable until the platform payment completes.

### US-034

**Refund on cancelling a paid exchange** · [Source](../marketconnect_product_elaboration.md#L331)

Delivery #45 · Source: US-33B · Stage: Iteration 2

**As a** Member (party to an agreed paid exchange that has not yet been handed over), **I want** my payment automatically refunded if the exchange is cancelled before handover, **so that** I am not out of pocket for a cancelled arrangement.

*(Split from `US-33` Cancel an agreed exchange before handover.)*


- **AC1** **Given** an agreed exchange has a completed platform payment and handover has not yet been confirmed, **When** either party cancels the exchange before handover, **Then** a full refund is automatically initiated in accordance with `US-032` (`US-32`).

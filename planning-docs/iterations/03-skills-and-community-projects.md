# Iteration 3 — Skills and community projects

[Roadmap](README.md) · [Iteration 2](02-paid-exchanges.md) · [Iteration 4](04-commercial-roles-and-account-controls.md) · [Coverage](coverage.md)

**Neighbours can offer help and organise volunteers for a local project.**

8 stories · 22 acceptance criteria · L estimated effort

Requires local discovery, alerts, reviews and vouches. Assign Champion status before testing special vouches. Payments are needed only for paid paths.

## Walkthrough

1. Publish a skill, agree terms and confirm completion on both sides. Check reviews unlock without a loan. Register interest in a borrowed item and return it to trigger alerts.
2. Create a project, fill its places and join the waiting list. Withdraw a commitment and let the first replacement offer expire after 24 hours. Follow the next offer and the organiser’s updated numbers.
3. Compare project cancellation with completion. Have an Administrator designate a Champion, vouch for a newcomer and test withdrawal of that trust on suspension and revocation rules.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-035](#us-035) · Offer time or skills — Could · M
- [ ] [US-038](#us-038) · Create a project — Should · M
- [ ] [US-039](#us-039) · Manage volunteer commitments — Should · S
- [ ] [US-040](#us-040) · Find and commit to a project — Should · M
- [ ] [US-041](#us-041) · Withdraw a commitment — Could · S
- [ ] [US-042](#us-042) · Vouch for a newcomer with no history — Could · S
- [ ] [US-036](#us-036) · Register interest in an on-loan item — Could · M
- [ ] [US-147](#us-147) · Assign and Revoke Community Champion Status — Could · M

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-035

**Offer time or skills** · [Source](../marketconnect_product_elaboration.md#L338)

Delivery #46 · Source: US-10 · Stage: Iteration 3

**As a** Member (Sharer), **I want** to offer my own labour or expertise, **so that** I can contribute where I am useful.


- **AC1** **Given** I am a signed-in Member, **When** I publish a time or skills offer specifying what I offer and my general availability, **Then** the offer becomes discoverable to nearby Seekers and Project Organisers.
- **AC2** **Given** I have an active time or skills offer, **When** I withdraw the offer, **Then** it is immediately removed from search results.
- **AC3** **Given** a time or skills exchange has agreed terms and the agreed help has been delivered, **When** both parties confirm completion of the time/skills exchange, **Then** the exchange closes without creating a return loan and immediately unlocks reviews for both parties (`US-019`).

### US-038

**Create a project** · [Source](../marketconnect_product_elaboration.md#L367)

Delivery #47 · Source: US-21 · Stage: Iteration 3

**As a** Project Organiser, **I want** to describe a collective effort and what help it needs, **so that** enough people commit for it to go ahead.


- **AC1** **Given** I am a signed-in Member, **When** I publish a community project with a description, date, location, and number of volunteers needed, **Then** the project becomes discoverable to nearby Members.
- **AC2** **Given** my community project is open for commitments, **When** the number of committed Volunteers reaches the required number of volunteers needed, **Then** the project is marked as fully subscribed and stops accepting new active commitments.
- **AC3** **Given** my community project's date has passed and the project is closed, **When** the Volunteers and I view the completed project, **Then** both the Volunteers and I as Organiser are able to leave reviews for each other.

### US-039

**Manage volunteer commitments** · [Source](../marketconnect_product_elaboration.md#L375)

Delivery #48 · Source: US-22 · Stage: Iteration 3

**As a** Project Organiser, **I want** to see and manage who has committed, **so that** I know whether the project can go ahead.


- **AC1** **Given** I have created an active community project, **When** I view my project management screen, **Then** I can see each committed Volunteer's display name, reputation summary, and commitment details.
- **AC2** **Given** I have an open community project with committed Volunteers, **When** I cancel the project, **Then** every committed Volunteer is notified and all volunteer commitments are released.

### US-040

**Find and commit to a project** · [Source](../marketconnect_product_elaboration.md#L386)

Delivery #49 · Source: US-23 · Stage: Iteration 3

**As a** Volunteer, **I want** to commit my time to a nearby project, **so that** I contribute to something that matters locally.


- **AC1** **Given** I search for community projects near my location, **When** the results load, **Then** open projects are listed showing their dates and remaining volunteer need.
- **AC2** **Given** an open community project has remaining volunteer need, **When** I commit to the project, **Then** the Project Organiser is notified and the project's remaining volunteer need decreases by one.
- **AC3** **Given** a community project is already fully subscribed, **When** I attempt to commit to it, **Then** I am told the project is full and offered a place on the project's waiting list.
- **AC4** **Given** I am first on a project's waiting list and a committed Volunteer withdraws (`US-041`), **When** the spot opens, **Then** I receive an in-app alert offering a 24-hour window to claim the spot; if I decline or the window expires, the offer cascades automatically to the next Volunteer on the waiting list.

### US-041

**Withdraw a commitment** · [Source](../marketconnect_product_elaboration.md#L395)

Delivery #50 · Source: US-24 · Stage: Iteration 3

**As a** Volunteer, **I want** to withdraw if circumstances change, **so that** the Organiser can find a replacement rather than be surprised.


- **AC1** **Given** I have committed to a community project whose project date is still in the future, **When** I withdraw my commitment, **Then** the Project Organiser is notified, the project's remaining volunteer need increases by one, and waitlist promotion triggers if a waiting list exists (`US-040`).
- **AC2** **Given** I have committed to a community project whose project date has already passed, **When** I attempt to withdraw my commitment, **Then** withdrawal is refused and I am directed to contact the Project Organiser.

### US-042

**Vouch for a newcomer with no history** · [Source](../marketconnect_product_elaboration.md#L406)

Delivery #51 · Source: US-25 · Stage: Iteration 3

**As a** Community Champion, **I want** to vouch for people I know locally who have no exchange history, **so that** the platform is usable before a reputation exists.


- **AC1** **Given** I hold the Community Champion designation (`US-147`) and a local Member has zero completed exchanges, **When** I vouch for that Member, **Then** a Champion vouch is displayed on their profile and visually distinguished from an ordinary Member vouch (`US-022`).
- **AC2** **Given** I have issued a Champion vouch for a Member, **When** that Member is subsequently suspended by an Administrator (`US-048` / `US-27`), **Then** my Champion vouch on their profile is automatically displayed as withdrawn.

### US-036

**Register interest in an on-loan item** · [Source](../marketconnect_product_elaboration.md#L346)

Delivery #52 · Source: US-41 · Stage: Iteration 3

**As a** Member (Seeker), **I want** to register interest in an item that is currently on loan, **so that** I hear when it becomes available instead of checking back.


- **AC1** **Given** I am viewing an item listing that is currently out on loan, **When** I choose to register interest in the item, **Then** my interest is recorded and shown in my activity view.
- **AC2** **Given** one or more Seekers have registered interest in an on-loan item, **When** the active loan closes and the listing becomes available again, **Then** every Member with registered interest receives an in-app alert (`US-008` / `US-36`).
- **AC3** **Given** I have registered interest in an on-loan item, **When** I choose to withdraw my interest, **Then** my interest registration is removed and I will no longer be alerted when the loan closes.

### US-147

**Assign and Revoke Community Champion Status** · [Source](../marketconnect_product_elaboration.md#L499)

Stage: Iteration 3

**As an** Administrator, **I want** to grant or revoke the `Community Champion` designation on verified Member profiles, **so that** only vetted local stewards can issue newcomer Champion vouches (`US-042`).


- **AC1** **Given** a Member holds an active, Administrator-`Verified` profile (`US-005`) with no active suspension, **When** I grant the `Community Champion` designation with an audit note, **Then** `isCommunityChampion` updates to `true`, the Member is notified, and they gain access to issue Champion vouches (`US-042`).
- **AC2** **Given** a Member is not Administrator-`Verified` or is currently suspended, **When** I attempt to grant `Community Champion` status, **Then** the action is blocked with an explanation of the prerequisite.
- **AC3** **Given** an existing `Community Champion` has their designation revoked by an Administrator, **When** revocation is saved with a mandatory reason, **Then** they can no longer issue new Champion vouches while previously issued vouches for non-suspended Members remain valid unless individually withdrawn.

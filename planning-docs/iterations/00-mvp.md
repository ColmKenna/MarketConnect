# MVP — Local lending and produce sharing

[Roadmap](README.md) · [Iteration 1](01-claims-and-member-trust.md) · [Coverage](coverage.md)

**Two neighbours can find one another, agree an exchange and finish it with a named review.**

30 stories · 109 acceptance criteria · XL estimated effort

No prior stage. Pair registration with email and session access, then listings with discovery, requests with responses, and handover with closure. Run verification and moderation alongside those flows.

## Smaller deliverables

[Follow the nine MVP increments](mvp/README.md) from member sign-in through produce collection and loan return. Each increment has a demonstration and a checklist mapped to the criteria below.

## Walkthrough

1. Start with a Sharer editing a tool listing and posting surplus produce. Search from a chosen area as a Visitor. Try requesting the tool, register once, confirm email and return to it.
2. Accept the request, negotiate privately and confirm handover separately. Check the loan clock after each confirmation. Return the tool and review the exchange. Collect the produce and check that no loan appears.
3. Cancel before handover and verify availability returns without reviews. Try requesting with an overdue loan. Report a listing, resolve the report and suspend a participant while preserving a way to return the item.

## Why these stories are in the MVP

The first useful outcome is a returned loan or a completed produce collection. The source also requires safeguards for both people. All 30 MVP stories are Must. A smaller demonstration could cover a loan alone but would omit the required produce and operational journeys.

| Journey | Essential as written | Essential after the source split | What would break if deferred |
|---|---|---|---|
| Find and join | US-001–003, 010, 012, 051–055 | US-046 | Visitors need a private search, a route back to the listing and protected, recoverable access. |
| Establish trust and leave safely | US-005, 006, 009, 043, 044, 047, 048 | — | Members need verification, reporting, a staff decision and a way to leave with outstanding obligations handled. |
| Offer and agree | US-007, 008, 011, 013–016 | — | Both listing kinds need a current offer, an informed response, alerts and agreed terms. |
| Finish or cancel | US-018 | US-017, 019–021 | A loan needs a start, due date and return. Cancellation and review eligibility depend on how the exchange ends. |

### Staff and account checks

- Use one registration flow for US-002 and US-051. Check 18+ assertion, privacy consent and duplicate recovery. Email confirmation permits participation. Only staff review confers Verified status.
- Check ageing at 48 hours, evidence access logging and permanent evidence deletion on decision. Check report and suspension history against the seven-year defaults.
- Check the 24-hour due-soon reminder. An overdue loan blocks new requests and never triggers an automatic claim. Test account deletion with and without open obligations.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-001](#us-001) · Browse local listings without an account — Must · M
- [ ] [US-002](#us-002) · Create an account (Member registration on shared spine) — Must · M
- [ ] [US-003](#us-003) · Be prompted to join at the point of acting — Must · S
- [ ] [US-005](#us-005) · Verify my identity or address (admin-reviewed) — Must · M
- [ ] [US-006](#us-006) · Report a listing or a Member — Must · M
- [ ] [US-007](#us-007) · List surplus produce — Must · M
- [ ] [US-008](#us-008) · View my in-app activity and alerts — Must · M
- [ ] [US-009](#us-009) · Delete my account — Must · L
- [ ] [US-010](#us-010) · See distance alongside trust signals — Must · M
- [ ] [US-051](#us-051) · Register a New Account — Must · L
- [ ] [US-052](#us-052) · Verify Email Address (Email Confirmed) — Must · M
- [ ] [US-053](#us-053) · Log In to the Platform — Must · M
- [ ] [US-011](#us-011) · List an item for lending — Must · M
- [ ] [US-012](#us-012) · Search listings by proximity and kind — Must · M
- [ ] [US-013](#us-013) · Request a listing — Must · M
- [ ] [US-014](#us-014) · Respond to a request — Must · M
- [ ] [US-015](#us-015) · Negotiate terms in a conversation — Must · M
- [ ] [US-016](#us-016) · Edit a listing — Must · M
- [ ] [US-054](#us-054) · Reset Forgotten Password — Must · M
- [ ] [US-055](#us-055) · Log Out and Session Expiry — Must · M
- [ ] [US-046](#us-046) · Authenticated-route protection and out-of-scope request rejection — Must · L
- [ ] [US-047](#us-047) · Review the verification queue — Must · M
- [ ] [US-048](#us-048) · Suspend or reinstate a Member — Must · M
- [ ] [US-043](#us-043) · Triage a report — Must · M
- [ ] [US-044](#us-044) · Resolve a report — Must · M
- [ ] [US-017](#us-017) · Two-party handover confirmation and loan clock — Must · M
- [ ] [US-018](#us-018) · See what I hold and when it is due — Must · M
- [ ] [US-019](#us-019) · Rate and review a completed exchange (core) — Must · M
- [ ] [US-020](#us-020) · Confirm return, overdue flag and Sharer-side extension — Must · M
- [ ] [US-021](#us-021) · Cancel before handover (core) — Must · M

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-020](00-mvp.md#us-020) AC3 | [US-023](01-claims-and-member-trust.md#us-023) · Report damage, loss, or non-return | Iteration 1 |
| [US-048](00-mvp.md#us-048) AC2 | [US-023](01-claims-and-member-trust.md#us-023) · Report damage, loss, or non-return | Iteration 1 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-001

**Browse local listings without an account** · [Source](../marketconnect_product_elaboration.md#L30)

Delivery #1 · Source: US-01 · Stage: MVP

**As a** Visitor, **I want** to see what is being shared near a location I choose, **so that** I can judge whether the platform is worth joining.


- **AC1** **Given** I am not signed in and I enter a location, **When** the listings search executes, **Then** active listings near that location are displayed ordered by distance from the entered location.
- **AC2** **Given** I am viewing local listings as a Visitor, **When** a listing card or detail is displayed, **Then** the Sharer is shown only by display name, reputation summary, and approximate area, and their exact address or contact details are never exposed.
- **AC3** **Given** I am not signed in and I enter a location with no nearby listings, **When** the search completes, **Then** I am told the area is currently quiet and offered an option to search a wider radius.

### US-002

**Create an account (Member registration on shared spine)** · [Source](../marketconnect_product_elaboration.md#L38)

Delivery #2 · Source: US-03 · Stage: MVP

**As a** Visitor, **I want** to register as a Member, **so that** I can list, request, and converse.

*(Note: Per Decision Q1, built with `US-051` / `IA-001` as one unified registration flow that satisfies both stories' criteria.)*


- **AC1** **Given** I am a Visitor on the registration page, **When** I submit all required registration details, **Then** my account is created in an unverified state, I can browse and request listings once email-confirmed, and my unverified status is visible to other Members.
- **AC2** **Given** I am submitting registration details, **When** the details match an existing registered account, **Then** registration is refused without creating a duplicate account and I am offered account recovery options.
- **AC3** **Given** my account has been created but not yet identity/address-verified by an Administrator, **When** another Member views my profile, **Then** a "not-yet-verified" status indicator is displayed on my profile.
- **AC4** **Given** I am completing registration (D-16), **When** I submit the registration form without asserting that I am 18 years of age or older, **Then** registration is blocked until the 18+ age assertion is confirmed.
- **AC5** **Given** I am completing registration (G-12), **When** the form is presented, **Then** the privacy notice is displayed and my explicit privacy consent is recorded before the account is created.

### US-003

**Be prompted to join at the point of acting** · [Source](../marketconnect_product_elaboration.md#L49)

Delivery #3 · Source: US-02 · Stage: MVP

**As a** Visitor, **I want** to be told what registration unlocks when I try to act, **so that** I understand why an account is required.


- **AC1** **Given** I am browsing a listing while signed out, **When** I attempt to request the listing (conversations open strictly post-acceptance per `US-015`), **Then** I am prompted with an explanation of what registration unlocks and, upon completing registration and sign-in, I am returned directly to that listing.
- **AC2** **Given** I have entered a location and applied search filters while signed out and triggered a registration prompt, **When** I abandon or dismiss the registration flow, **Then** I am returned to my browsing view with my previously selected location and filters retained.

### US-005

**Verify my identity or address (admin-reviewed)** · [Source](../marketconnect_product_elaboration.md#L83)

Delivery #4 · Source: US-04 · Stage: MVP

**As a** Member, **I want** to submit evidence of who I am or where I live for admin review, **so that** others are willing to lend me valuable items.


- **AC1** **Given** I am an unverified Member, **When** I submit identity or address evidence for review, **Then** my submission enters the administrator review queue and my profile displays "verification pending".
- **AC2** **Given** my verification submission is in the queue, **When** an Administrator approves it, **Then** my profile status updates to "Verified" with the date granted and I receive an in-app alert.
- **AC3** **Given** my verification submission is in the queue, **When** an Administrator rejects it, **Then** my status remains unverified, I am informed of the rejection reason, and I am able to submit new evidence.
- **AC4** **Given** I am a Verified Member, **When** I change my residential address in my profile, **Then** my visible status changes to "Verified (previous address)" and a re-verification submission is queued for the new address.
- **AC5** **Given** my status is "Verified (previous address)" and I have submitted new address evidence, **When** an Administrator confirms the new address, **Then** my profile status returns to "Verified".

### US-006

**Report a listing or a Member** · [Source](../marketconnect_product_elaboration.md#L93)

Delivery #5 · Source: US-07 · Stage: MVP

**As a** Member, **I want** to report something unsafe, dishonest, or inappropriate, **so that** a Moderator can act on it.


- **AC1** **Given** I am viewing a listing, a Member profile, or a conversation, **When** I submit a report with a stated reason, **Then** the report is queued for moderation and I receive confirmation that my report was received.
- **AC2** **Given** I have reported a Member, **When** a Moderator resolves the report, **Then** I am notified of the resolution outcome.
- **AC3** **Given** an earlier report on the same subject is still open in the moderation queue, **When** I or another Member submit a repeat report on that subject, **Then** the new report is attached to the existing open report rather than creating a duplicate queue entry.

### US-007

**List surplus produce** · [Source](../marketconnect_product_elaboration.md#L101)

Delivery #6 · Source: US-09 · Stage: MVP

**As a** Member (Sharer), **I want** to list a glut of vegetables or berries, **so that** they are eaten locally rather than composted.


- **AC1** **Given** I am a signed-in Member, **When** I publish a surplus produce listing with a quantity and a spoil-by date, **Then** the produce listing becomes discoverable to nearby Seekers.
- **AC2** **Given** my surplus produce listing is active, **When** the spoil-by date passes, **Then** the listing automatically stops appearing in search and browse results.
- **AC3** **Given** a Seeker collects the surplus produce and handover is confirmed, **When** the exchange completes, **Then** no return loan is created or expected and the produce listing is closed.

### US-008

**View my in-app activity and alerts** · [Source](../marketconnect_product_elaboration.md#L109)

Delivery #7 · Source: US-36 · Stage: MVP

**As a** Member, **I want** a single in-app view of everything needing my attention, **so that** requests, loans, and decisions do not go unseen in a product with no email.


- **AC1** **Given** platform events concerning my listings, requests, loans, or account occur, **When** I open my in-app activity view, **Then** all alerts concerning me are listed with the newest first.
- **AC2** **Given** I have new alerts that I have not yet viewed, **When** I look at the activity navigation indicator, **Then** an unseen alert count indicator is displayed until I view them.
- **AC3** **Given** I am viewing my activity list, **When** I open a specific alert, **Then** I am navigated directly to the related exchange, listing, or request.
- **AC4** **Given** an alert represents a time-critical condition (such as an overdue loan or expiring request), **When** it renders in my activity view, **Then** it is visually distinguished from standard alerts and persists prominently until the underlying condition is resolved.

### US-009

**Delete my account** · [Source](../marketconnect_product_elaboration.md#L118)

Delivery #8 · Source: US-37 · Stage: MVP

**As a** Member, **I want** to delete my account, **so that** my personal data is no longer held once I leave.

*(Note: Per Decision Q3, `US-059` / `IA-010` extends this story in Iteration 4 with deactivation and an order/invoice block.)*


- **AC1** **Given** I have no active exchanges, open claims, or unreturned loans, **When** I confirm account deletion, **Then** my account is closed, my personal data is erased, and my past platform contributions (such as reviews) are anonymised.
- **AC2** **Given** I have one or more active exchanges, open claims, or unreturned loans, **When** I attempt to delete my account, **Then** deletion is refused and I am shown the specific items that must be closed or resolved first.
- **AC3** **Given** my account has been deleted, **When** other Members view past exchanges, conversations, or reviews involving me, **Then** I appear only as an anonymised former member.
- **AC4** **Given** my account deletion is accepted, **When** the erasure process completes within the statutory period, **Then** a transactional confirmation email is sent to my former email address (permitted despite D-17).

### US-010

**See distance alongside trust signals** · [Source](../marketconnect_product_elaboration.md#L128)

Delivery #9 · Source: US-40 · Stage: MVP

**As a** Member judging a counterparty, **I want** their distance from me shown wherever I see their trust signals, **so that** proximity informs my decision without gating anyone's access.


- **AC1** **Given** both I and a counterparty have locations set, **When** I view the counterparty's summary on a listing, request, or profile, **Then** their approximate distance from me is displayed alongside their verification status, reputation score, and vouches.
- **AC2** **Given** a counterparty's distance is displayed (BR-01), **When** I view it anywhere on the platform, **Then** the distance is presented only as an approximation and never reveals a precise street address.
- **AC3** **Given** I have not set a location on my profile, **When** I view a counterparty summary, **Then** the distance indicator is omitted and I am prompted once to set my location.

### US-051

**Register a New Account** · [Source](../marketconnect_product_elaboration.md#L511)

Delivery #10 · Source: IA-001 · Stage: MVP

**As a** new user (Visitor becoming a Member), **I want** to register an account using my email and password, **so that** I can access the marketplace and sharing platform and select the role(s) that match my activities.

*(Note: Per Decision Q1, built with `US-002` / `US-03` as one unified registration that meets both stories' criteria.)*


- **AC1** **Given** I am on the registration form, **When** the form renders, **Then** it includes fields for full name, email address, password, and confirm password, along with a mandatory privacy consent checkbox and 18+ age assertion (`US-002`).
- **AC2** **Given** I enter valid registration details and required consents, **When** I submit the registration form, **Then** an unconfirmed account is created and a transactional email confirmation message is triggered to my email address.
- **AC3** **Given** I submit an email address that already belongs to an existing account, **When** the registration request is processed, **Then** the submission is rejected without creating a second account.
- **AC4** **Given** I enter a password that fails complexity rules (minimum 8 characters, at least 1 number, and at least 1 special character), **When** I attempt to submit, **Then** inline validation errors are displayed without clearing the rest of the form fields.
- **AC5** **Given** the password and confirm-password fields do not match, **When** I submit the form, **Then** a clear mismatch error is displayed and submission is blocked.

### US-052

**Verify Email Address (Email Confirmed)** · [Source](../marketconnect_product_elaboration.md#L522)

Delivery #11 · Source: IA-002 · Stage: MVP

**As a** newly registered user (Member), **I want** to confirm my email by clicking a link sent to my inbox, **so that** the platform confirms I own the address and activates my account.

*(Note: Per Decision Q2, this state is called "email confirmed"; "Verified" is reserved for admin-reviewed identity or address in `US-005` / `US-04`. Per Decision Q6, the confirmation email is transactional and is sent at MVP.)*


- **AC1** **Given** I have received a valid, unexpired email confirmation link, **When** I click the link, **Then** my account is marked as email-confirmed (`emailVerified=true`) and I am redirected to role selection (or the sharing home in MVP prior to Iteration 4).
- **AC2** **Given** an email confirmation link is more than 24 hours old, **When** I click the expired link, **Then** I am informed the link has expired and prompted to request a new confirmation email.
- **AC3** **Given** my email address has already been confirmed using a link, **When** I click the already-used link again, **Then** an "already confirmed" message is displayed together with a link to log in.
- **AC4** **Given** I request a resend of the confirmation email, **When** the new email is generated, **Then** all previously issued confirmation links for my account are immediately invalidated, and my account remains blocked from logging in until a valid link is clicked.

### US-053

**Log In to the Platform** · [Source](../marketconnect_product_elaboration.md#L532)

Delivery #12 · Source: IA-004 · Stage: MVP

**As a** registered and email-confirmed user (Member), **I want** to log in using my email and password, **so that** I can access my account and the capabilities available to me.


- **AC1** **Given** I have an email-confirmed account and enter valid email and password credentials, **When** I submit the login form, **Then** my session is authenticated and I am redirected to my active role dashboard (or my return destination if signing in from an authenticated redirect).
- **AC2** **Given** I enter an invalid email or incorrect password, **When** I submit the login form, **Then** a generic authentication error is returned without disclosing which field was incorrect.
- **AC3** **Given** five consecutive failed login attempts occur against my account, **When** the fifth failure is recorded, **Then** a 15-minute account lockout is triggered and a security notification email is sent to my registered email address.
- **AC4** **Given** my account has not yet completed email confirmation (`US-052`), **When** I attempt to log in, **Then** login is blocked and I am presented with an option to resend the confirmation email.
- **AC5** **Given** I log in without selecting "Remember me", **When** I close my browser, **Then** my session expires on browser close; whereas if I select "Remember me", my session persists for up to 30 days.

### US-011

**List an item for lending** · [Source](../marketconnect_product_elaboration.md#L136)

Delivery #13 · Source: US-08 · Stage: MVP

**As a** Member (Sharer), **I want** to list a tool or piece of equipment I rarely use, **so that** it earns its keep instead of sitting in the shed.


- **AC1** **Given** I am a logged-in Member, **When** I publish an item listing with a description, photographs, and a general pickup area, **Then** the item becomes discoverable to nearby Seekers.
- **AC2** **Given** I have an active item listing, **When** I mark the listing as unavailable, **Then** it is removed from search results while remaining visible on my profile.
- **AC3** **Given** my listed item is currently out on an active loan, **When** any Member views the listing, **Then** it is shown as unavailable together with the expected return date.
- **AC4** **Given** my listed item is currently out on an active loan, **When** I attempt to delete the listing, **Then** deletion is refused until the active loan is closed.

### US-012

**Search listings by proximity and kind** · [Source](../marketconnect_product_elaboration.md#L145)

Delivery #14 · Source: US-15 · Stage: MVP

**As a** Member (Seeker), **I want** to find what is available near me, **so that** collecting it is practical.


- **AC1** **Given** I am signed in with a location set, **When** I search listings, **Then** results are ordered by distance and can be filtered by listing kind (item, produce, time/skills) and availability.
- **AC2** **Given** I am viewing search results, **When** I widen the search radius, **Then** more distant listings within the new radius are included along with their approximate distance.
- **AC3** **Given** a matching listing is currently out on loan, **When** it appears in unfiltered search results, **Then** it is clearly marked as unavailable.

### US-013

**Request a listing** · [Source](../marketconnect_product_elaboration.md#L153)

Delivery #15 · Source: US-16 · Stage: MVP

**As a** Member (Seeker), **I want** to ask for something I have found, **so that** I can arrange to use it.


- **AC1** **Given** I am viewing an available listing and have no overdue loans, **When** I submit a request stating my purpose and proposed timing, **Then** the Sharer is alerted and the request appears in my activity view.
- **AC2** **Given** I currently hold an overdue loan on another exchange, **When** I attempt to submit a new listing request, **Then** the request is prevented and I am told I must resolve my overdue loan first.
- **AC3** **Given** I am composing a request for a listing, **When** the listing becomes unavailable before I submit, **Then** I am informed that the listing is no longer available and the request is not created.
- **AC4** **Given** I am submitting a request (D-08), **When** I specify a custom request expiry window, **Then** my Seeker-set expiry window overrides the 7-day default.
- **AC5** **Given** my open request is approaching its expiry window (D-08), **When** the weekly nudge threshold is reached, **Then** I receive a nudge alert and confirming it extends the request expiry by one week.

### US-014

**Respond to a request** · [Source](../marketconnect_product_elaboration.md#L163)

Delivery #16 · Source: US-11 · Stage: MVP

**As a** Member (Sharer), **I want** to accept or decline requests against my listings, **so that** I stay in control of who receives my things.


- **AC1** **Given** I have received a request against one of my listings, **When** I open the request to review it, **Then** the requesting Seeker's verification status, reputation summary, vouches, and approximate distance (`US-010`) are visible.
- **AC2** **Given** I am reviewing an open request, **When** I accept the request, **Then** an exchange is opened between us and the Seeker is alerted.
- **AC3** **Given** I am reviewing an open request, **When** I decline the request, **Then** the Seeker is alerted and my listing remains available to others.
- **AC4** **Given** a request has remained open without a response (D-08), **When** its expiry window (default 7 days, or Seeker-set) passes, **Then** the request automatically expires and the Seeker is alerted.

### US-015

**Negotiate terms in a conversation** · [Source](../marketconnect_product_elaboration.md#L172)

Delivery #17 · Source: US-17 · Stage: MVP

**As a** Member (Seeker / Sharer), **I want** to agree what I give in return, **so that** the exchange is fair and both of us know what was promised.


- **AC1** **Given** a Sharer has accepted a Seeker's request, **When** the exchange opens, **Then** a private conversation opens where both parties can exchange messages and submit structured term proposals.
- **AC2** **Given** one party has proposed exchange terms in the conversation, **When** the counterparty accepts those terms, **Then** the agreed terms are recorded against the exchange and remain visible to both parties.
- **AC3** **Given** terms have already been agreed on an exchange, **When** either party proposes a change to the agreed terms, **Then** the modified terms do not take effect unless and until the other party explicitly accepts them.
- **AC4** **Given** an exchange is in negotiation prior to handover, **When** either party abandons the negotiation, **Then** the exchange closes and neither party is permitted to leave a review.

### US-016

**Edit a listing** · [Source](../marketconnect_product_elaboration.md#L181)

Delivery #18 · Source: US-35 · Stage: MVP

**As a** Member (Sharer), **I want** to correct or update a listing I have published, **so that** it stays accurate without deleting and recreating it.


- **AC1** **Given** I am the owner of a published listing with no active loan lock on the edited fields, **When** I edit the description, photographs, quantity, pickup area, or dates and save, **Then** the updated details are published immediately.
- **AC2** **Given** my listing has open requests from Seekers, **When** I save a material change to the listing, **Then** all Seekers with open requests against that listing are alerted to the change.
- **AC3** **Given** my listing currently has an active loan in progress, **When** I edit the listing, **Then** the availability status and loan due-date fields are locked and cannot be edited through the listing form.

### US-054

**Reset Forgotten Password** · [Source](../marketconnect_product_elaboration.md#L542)

Delivery #19 · Source: IA-006 · Stage: MVP

**As a** registered user (Member) who has forgotten their password, **I want** to request a password reset link via my email, **so that** I can regain access securely without contacting support.


- **AC1** **Given** I am on the forgot-password page, **When** I submit any email address (whether registered on the platform or not), **Then** the page always displays the exact same confirmation message so that account enumeration is prevented.
- **AC2** **Given** I click a valid password reset link from my inbox, **When** the reset page loads, **Then** I am presented with a form that accepts a new password meeting the platform complexity requirements (`US-051`).
- **AC3** **Given** I submit a valid new password on the reset form, **When** the password reset succeeds, **Then** all existing active sessions for my account are immediately invalidated and I am redirected to the login page.
- **AC4** **Given** a password reset link is more than 1 hour old or has already been used to reset a password, **When** I click the link, **Then** the link is rejected with an error prompting me to request a new reset link.

### US-055

**Log Out and Session Expiry** · [Source](../marketconnect_product_elaboration.md#L551)

Delivery #20 · Source: IA-009 · Stage: MVP

**As an** authenticated user (Member), **I want** to explicitly log out and have my session expire when inactive, **so that** my account is protected on shared devices.


- **AC1** **Given** I am logged in on any page, **When** I select the Log Out action, **Then** my session is immediately invalidated and I am redirected to the login page.
- **AC2** **Given** I have an authenticated session (including one with "Remember me" enabled), **When** 30 days of inactivity elapse, **Then** the session automatically expires.
- **AC3** **Given** my session has expired due to inactivity, **When** I next navigate to or interact with an authenticated page, **Then** I am redirected to the login page.

### US-046

**Authenticated-route protection and out-of-scope request rejection** · [Source](../marketconnect_product_elaboration.md#L447)

Delivery #21 · Source: IA-008A · Stage: MVP

**As an** Administrator (Platform Security / Access Control), **I want** the platform to enforce access controls on every authenticated route and reject out-of-scope requests, **so that** unauthenticated or unauthorised users cannot access restricted capabilities.

*(Split from `IA-008` Role-Based Access Control Enforcement.)*


- **AC1** **Given** an unauthenticated user attempts to navigate to any authenticated route, **When** the request is intercepted, **Then** the user is redirected to the login page and automatically returned to the originally requested route after signing in.
- **AC2** **Given** any user submits a request that is out of scope for their current permissions, **When** the platform evaluates the request, **Then** access is denied and the attempt is permanently recorded in the security audit log.

### US-047

**Review the verification queue** · [Source](../marketconnect_product_elaboration.md#L455)

Delivery #22 · Source: US-26 · Stage: MVP

**As an** Administrator, **I want** to review pending verification submissions, **so that** members gain trusted status only when their evidence supports it.


- **AC1** **Given** Members have submitted identity or address verification evidence (`US-005` / `US-04`), **When** I open the verification review queue, **Then** pending submissions are ordered oldest first and first-time verifications are visually distinguished from address re-verifications.
- **AC2** **Given** I am reviewing a verification submission whose evidence is valid, **When** I approve the submission, **Then** the Member's status updates to Verified per `US-005` and my decision is recorded with my administrator identity and timestamp.
- **AC3** **Given** I am reviewing a verification submission whose evidence is insufficient or invalid, **When** I reject the submission, **Then** providing a rejection reason is mandatory and that reason is relayed to the Member.
- **AC4** **Given** a pending verification submission has been waiting longer than the service target window (`OI-01`, default 48 hours per `Q24`), **When** the queue renders, **Then** the submission is flagged as ageing.
- **AC5** **Given** I record an approval or rejection decision on a verification submission (G-13), **When** the decision is persisted, **Then** the uploaded evidence files are permanently deleted, only the decision outcome and metadata are retained, and every access to the evidence during review is logged.

### US-048

**Suspend or reinstate a Member** · [Source](../marketconnect_product_elaboration.md#L465)

Delivery #23 · Source: US-27 · Stage: MVP

**As an** Administrator, **I want** to suspend a member whose behaviour warrants removal from participation, **so that** the rest of the community is protected.


- **AC1** **Given** a Member's behaviour warrants removal, **When** I suspend the Member with a mandatory reason, **Then** all of their active listings are hidden, they are prevented from requesting, conversing, or committing to projects, and their active counterparties are alerted.
- **AC2** **Given** I suspend a Member who currently holds an active borrowed item as a Seeker, **When** the suspension takes effect, **Then** the active loan continues to be tracked and the Sharer remains able to confirm return or raise a claim (`US-023` / `US-14`).
- **AC3** **Given** I suspend a Member who currently has an item lent out as a Sharer (G-24), **When** the suspension takes effect, **Then** the borrowing Seeker is alerted, retains a communication/confirmation path to return the item, and the loan continues to be tracked to closure.
- **AC4** **Given** a Member is currently suspended, **When** I reinstate the Member, **Then** their listings and platform privileges are restored while the historical suspension record is retained internally (`OI-02`, default 7 years per `Q24`).

### US-043

**Triage a report** · [Source](../marketconnect_product_elaboration.md#L417)

Delivery #24 · Source: US-28 · Stage: MVP

**As a** Moderator, **I want** to triage incoming reports, **so that** urgent safety issues are handled first and duplicates don't fragment attention.


- **AC1** **Given** Members have submitted reports (`US-006` / `US-07`), **When** I view the moderation queue, **Then** each queue item displays the subject, reason, reporter, and age, with multiple reports against the same subject grouped together.
- **AC2** **Given** a report concerns a private conversation between Members, **When** I open the conversation report for investigation, **Then** the private conversation content becomes visible to me from that point and my access is permanently logged in the audit trail.
- **AC3** **Given** I am triaging an open report in the moderation queue, **When** I assign a severity level to the report, **Then** the moderation queue automatically reorders to prioritise higher-severity items.
- **AC4** **Given** I determine after triage that a report is frivolous or a duplicate, **When** I dismiss the report, **Then** the reporter is alerted and the dismissal is recorded in the case history.

### US-044

**Resolve a report** · [Source](../marketconnect_product_elaboration.md#L426)

Delivery #25 · Source: US-29 · Stage: MVP

**As a** Moderator, **I want** to act on a substantiated report, **so that** harmful listings or behaviour are removed and the outcome is traceable.


- **AC1** **Given** I have investigated a report against a listing and upheld it, **When** I resolve the report, **Then** I can remove the listing, the Sharer is alerted with the removal reason, and the reporter is alerted of the resolution.
- **AC2** **Given** I have investigated a report concerning Member behaviour and upheld it, **When** I resolve the report, **Then** I can record a formal warning against the Member or escalate the case to an Administrator for suspension (`US-048` / `US-27`).
- **AC3** **Given** any report is resolved (upheld or dismissed), **When** the resolution is saved, **Then** the full case history is retained for the configured retention period (`OI-05`, default 7 years per `Q24`).

### US-017

**Two-party handover confirmation and loan clock** · [Source](../marketconnect_product_elaboration.md#L189)

Delivery #26 · Source: US-12A · Stage: MVP

**As a** Member (Sharer / Seeker), **I want** to record that the resource has physically changed hands, **so that** the exchange reflects reality and any loan clock starts.

*(Split from `US-12` Confirm handover.)*


- **AC1** **Given** an exchange has agreed terms, **When** both the Sharer and the Seeker confirm that physical handover has taken place, **Then** the exchange status transitions to active.
- **AC2** **Given** the exchange is for a returnable lent item, **When** both parties confirm handover, **Then** the agreed return date becomes the active loan due date and the loan clock starts.
- **AC3** **Given** only one party has confirmed handover, **When** the exchange is viewed by either party, **Then** the exchange remains pending handover and both parties are shown whose confirmation is still outstanding.

### US-018

**See what I hold and when it is due** · [Source](../marketconnect_product_elaboration.md#L198)

Delivery #27 · Source: US-20 · Stage: MVP

**As a** Member (Seeker), **I want** an overview of everything I have borrowed, **so that** I return things on time and keep my reputation intact.


- **AC1** **Given** I have one or more active borrowed items, **When** I view my borrowed items overview, **Then** all active loans are listed showing the item, the Sharer, and the due date, ordered with the soonest due date first.
- **AC2** **Given** an active loan I hold is approaching its due date, **When** the reminder threshold (default 24 hours before the due date per `Q24`) is reached, **Then** I receive an in-app notification reminding me of the upcoming return.
- **AC3** **Given** an active loan I hold passes its due date without return confirmation, **When** I view my loans or activity, **Then** the loan is prominently flagged as overdue and the platform consequences (such as blocking new requests per `US-013`) are explained.

### US-019

**Rate and review a completed exchange (core)** · [Source](../marketconnect_product_elaboration.md#L206)

Delivery #28 · Source: US-06A · Stage: MVP

**As a** Member, **I want** to rate the other party after an exchange completes, **so that** future Members can judge whether to trust them.

*(Split from `US-06`; per Decision Q4, sharing reviews are attributed by name and shown separately from anonymous commerce ratings on the same profile.)*


- **AC1** **Given** an exchange I was party to has completed, **When** I submit a rating and written review of the counterparty, **Then** the review is published on the counterparty's profile attributed with my display name.
- **AC2** **Given** an exchange is still active, pending, or cancelled (not completed), **When** I attempt to leave a review, **Then** review submission is prevented.
- **AC3** **Given** I have already submitted a review for a completed exchange, **When** I return to the review option for that exchange, **Then** my existing review is shown and can be edited, and I am prevented from creating a second review for the same exchange.

### US-020

**Confirm return, overdue flag and Sharer-side extension** · [Source](../marketconnect_product_elaboration.md#L215)

Delivery #29 · Source: US-13A · Stage: MVP

**As a** Member (Sharer), **I want** to confirm my item came back, **so that** the loan closes and the item becomes available again.

*(Split from `US-13` Confirm return of a lent item.)*


- **AC1** **Given** my item is out on an active loan, **When** I confirm that the item has been returned in acceptable condition, **Then** the loan closes, the item listing becomes available again, and both parties are unlocked to leave reviews.
- **AC2** **Given** an active loan's due date passes without my return confirmation, **When** midnight on the due date passes, **Then** both the Seeker and I are alerted and the loan is flagged as overdue.
- **AC3** **Given** a loan is flagged as overdue (D-09), **When** I view the overdue loan options, **Then** I may confirm return, extend the due date, or (once `US-023` / `US-14` ships) raise a claim, and the platform never escalates the overdue loan automatically without my action.

### US-021

**Cancel before handover (core)** · [Source](../marketconnect_product_elaboration.md#L224)

Delivery #30 · Source: US-33A · Stage: MVP

**As a** Member (party to an agreed exchange that has not yet been handed over), **I want** to cancel it, **so that** neither of us is bound to an arrangement that no longer works.

*(Split from `US-33` Cancel an agreed exchange before handover.)*


- **AC1** **Given** an exchange has agreed terms but handover has not yet been confirmed by both parties, **When** I cancel the exchange and provide a cancellation reason, **Then** the exchange closes as cancelled, the counterparty is alerted, and the listing becomes available again.
- **AC2** **Given** an exchange has been closed as cancelled before handover, **When** either party views the closed exchange, **Then** no review may be left by either party.
- **AC3** **Given** handover has already been confirmed on an exchange, **When** I attempt to cancel the exchange, **Then** cancellation is refused and I am directed to the loan return or claim paths.

# MarketConnect — Product Elaboration

## 1. Product Summary
**MarketConnect** unifies peer-to-peer community resource sharing with multi-role commercial trade on a single shared identity, trust, and operational web portal. On the community sharing side, local members lend household tools and equipment, share surplus home-grown produce without return expectations, offer time and skills, and organise or volunteer for local community projects—supported by proximity discovery, two-party handover/loan tracking, optional platform-facilitated payments, peer vouching, attributed reviews, and moderation/claim resolution. On the commercial marketplace side, verified businesses and consumers (plus Guest Buyers using upfront payment and inline address capture) trade across four core roles (Wholesaler, Retailer, Salesperson, Customer) plus Wholesaler-provisioned Location Buyers via role-, account-, and volume-tiered catalogues, inventory reservation and low-stock alerting, multi-seller cart checkout on credit terms with automated VAT invoicing and credit notes, collaborative customer buying groups, and field sales territory, visit, pipeline, and assisted/direct channel order approval workflows. Explicitly out of scope are automated platform-initiated escalation of overdue sharing loans, bulk mark-all-paid actions on group purchase member invoices in the initial release, third awareness-zone dashboard widgets for wholesalers, product variants and auto-calculated incoming stock in the initial inventory panel (`Q23`), and automated closure of cold sales pipeline opportunities.

## 2. User Types
| User Type | Description | Primary Goals | Notes |
|---|---|---|---|
| **Visitor** | An unauthenticated person browsing the public-facing portal. | Browse local sharing listings by approximate location, search/browse the public product catalogue, and understand what registration unlocks at the point of acting. | Confirmed (`US-001`–`US-003`). |
| **Guest Buyer** | An unauthenticated or non-registered buyer completing a single-order checkout flow with upfront payment (`Q15`). | Provide a one-off inline delivery address and email during checkout, pay upfront without credit terms, and track order/invoice status via a secure emailed link. | Confirmed (`US-004`, `US-144`). |
| **Member (Sharer / Seeker)** | A registered individual (18+) participating in local peer-to-peer sharing and holding the shared portal account spine. Acts as a **Sharer** when listing items, produce, or skills/time, and as a **Seeker** when requesting, borrowing, or collecting resources. | Authenticate, manage profile/roles/sessions, lend and borrow tools, share surplus produce, negotiate terms, confirm handovers and returns, pay/receive funds on paid exchanges, vouch for peers, and build attributed local reputation. | Confirmed (`US-005`–`US-037`, `US-051`–`US-061`). |
| **Project Organiser** | A Member who creates and coordinates a local collective community effort. | Define project descriptions, dates, and volunteer needs; manage volunteer commitments; cancel if needed; and exchange post-project reviews. | Confirmed (`US-038`–`US-039`). |
| **Volunteer** | A Member who commits time or skills to a local community project. | Discover nearby open projects, commit to help or join a waiting list, withdraw prior to the project date if circumstances change, and review the organiser. | Confirmed (`US-040`–`US-041`). |
| **Community Champion** | A designated trusted local Member (appointed by an Administrator) empowered to vouch for newcomers who have no prior exchange history. | Issue distinct Champion vouches so newcomers can participate immediately, with automatic withdrawal if the newcomer is suspended. | Confirmed (`US-042`, `US-147`). |
| **Wholesaler (Seller / Wholesaler Admin)** | A commercial seller with a completed business profile (name, VAT, address) supplying goods in bulk to Retailers, Locations, and Buying Groups, and managing field sales teams. | Manage product catalogues, tiered/role/account-specific pricing, shipping/MOV rules, and inventory; configure buyer credit limits/terms; approve assisted and direct account orders; issue credit notes and resolve disputes; publish news feed updates; respond to group buy requests; and oversee Locations, sales territories, affiliations, and team reports. | Confirmed (`US-062`–`US-080`, `US-129`–`US-138`, `US-141`–`US-143`, `US-145`–`US-146`, `US-148`–`US-149`). |
| **Retailer (Buyer & Seller)** | A commercial business (with completed VAT and business profile) that buys stock from Wholesalers on credit terms, meets with Salespeople, and sells products to Customers at standard/sale unit prices. | Source wholesale inventory, manage incoming sales meeting requests and product outreach, list retail products via `My Catalogue`, configure shipping, publish news feed updates, fulfil orders, and respond to group purchase requests. | Confirmed (`US-081`–`US-097`, `US-142`, `US-148`–`US-149`, `US-151`–`US-152`). |
| **Salesperson** | A commercial representative optionally affiliated with one or more Wholesalers who manages territories, visits, pipelines, and catalogue/order facilitation. | Request/manage Wholesaler affiliations, use the Salesperson home dashboard, schedule and log Retailer meetings, review pre-meeting intelligence, manage multi-wholesaler opportunity pipelines, visit assigned/self-managed Locations, and place or assist with orders on behalf of Locations/Customers. | Confirmed (`US-111`–`US-124`, `US-140`–`US-141`). |
| **Customer (Individual Buyer / Group Initiator & Member)** | A consumer buyer who purchases from Retailers/Wholesalers, saves preferred retailers, initiates or joins Buying Groups, accesses `Local Sharing` from their rail, or holds a direct registered credit account with a Wholesaler. | Discover and purchase products, register for restock alerts, save retailers, initiate or join Buying Groups to unlock collective wholesale pricing, vote on seller offers, and place direct orders on account where registered. | Confirmed (`US-098`–`US-110`, `US-127`, `US-142`, `US-150`–`US-151`). |
| **Location Buyer** | A buyer capability granted automatically when a Wholesaler Admin invites/links a user account to a specific physical trade `Location` (`Q16`). | Browse assigned Wholesaler catalogues with account-specific pricing, place direct self-service orders on account (subject to Wholesaler Admin approval), collaborate with visiting Salespeople, and track credit usage. | Confirmed (`US-125`–`US-126`, `US-128`, `US-145`). |
| **Moderator** | An operational staff role responsible for triaging and resolving community reports, adjudicating sharing claims, and adjudicating escalated commercial order disputes. | Triage grouped member/listing/conversation reports by severity, remove harmful listings, issue warnings or escalate to Administrators, adjudicate unresolved sharing claims, and adjudicate deadlocked commercial order disputes. | Confirmed (`US-043`–`US-045`, `US-142`). |
| **Administrator (Platform Admin / Operator)** | An operational staff role responsible for identity/address verification review, member suspension/reinstatement (including commercial cascade), Community Champion designation, and platform-level configuration. | Review and approve/reject identity and address verification evidence (with mandatory evidence deletion upon decision), suspend or reinstate members across sharing and commerce, grant/revoke Community Champion status, and configure platform payment commission rates. | Confirmed (`US-046`–`US-050`, `US-139`, `US-147`). |
| **Payment Provider (External Actor)** | An external payment processing service integrated with the portal for sharing exchanges, Guest Buyer orders, and upfront Buying Group commitments. | Process seeker/buyer payments, onboard sharer payout accounts, hold funds when onboarding is incomplete, execute gross/commission/net splits, and process refunds. | Confirmed (`US-030`–`US-032`, `US-049`, `US-108`, `US-144`). |

---

## 3. User Stories

### User Type: Visitor

### US-001 [Delivery #1 | Source: US-01 | Stage: MVP]: Browse local listings without an account — Priority: Must
**As a** Visitor, **I want** to see what is being shared near a location I choose, **so that** I can judge whether the platform is worth joining.

**Acceptance Criteria:**
- **Given** I am not signed in and I enter a location, **When** the listings search executes, **Then** active listings near that location are displayed ordered by distance from the entered location.
- **Given** I am viewing local listings as a Visitor, **When** a listing card or detail is displayed, **Then** the Sharer is shown only by display name, reputation summary, and approximate area, and their exact address or contact details are never exposed.
- **Given** I am not signed in and I enter a location with no nearby listings, **When** the search completes, **Then** I am told the area is currently quiet and offered an option to search a wider radius.

### US-002 [Delivery #2 | Source: US-03 | Stage: MVP]: Create an account (Member registration on shared spine) — Priority: Must
**As a** Visitor, **I want** to register as a Member, **so that** I can list, request, and converse.
*(Note: Per Decision Q1, built with `US-051` / `IA-001` as one unified registration flow that satisfies both stories' criteria.)*

**Acceptance Criteria:**
- **Given** I am a Visitor on the registration page, **When** I submit all required registration details, **Then** my account is created in an unverified state, I can browse and request listings once email-confirmed, and my unverified status is visible to other Members.
- **Given** I am submitting registration details, **When** the details match an existing registered account, **Then** registration is refused without creating a duplicate account and I am offered account recovery options.
- **Given** my account has been created but not yet identity/address-verified by an Administrator, **When** another Member views my profile, **Then** a "not-yet-verified" status indicator is displayed on my profile.
- **Given** I am completing registration (D-16), **When** I submit the registration form without asserting that I am 18 years of age or older, **Then** registration is blocked until the 18+ age assertion is confirmed.
- **Given** I am completing registration (G-12), **When** the form is presented, **Then** the privacy notice is displayed and my explicit privacy consent is recorded before the account is created.

### US-003 [Delivery #3 | Source: US-02 | Stage: MVP]: Be prompted to join at the point of acting — Priority: Must
**As a** Visitor, **I want** to be told what registration unlocks when I try to act, **so that** I understand why an account is required.

**Acceptance Criteria:**
- **Given** I am browsing a listing while signed out, **When** I attempt to request the listing (conversations open strictly post-acceptance per `US-015`), **Then** I am prompted with an explanation of what registration unlocks and, upon completing registration and sign-in, I am returned directly to that listing.
- **Given** I have entered a location and applied search filters while signed out and triggered a registration prompt, **When** I abandon or dismiss the registration flow, **Then** I am returned to my browsing view with my previously selected location and filters retained.

---

### User Type: Guest Buyer

### US-004 [Delivery #81 | Source: CA-031 | Stage: Iteration 7]: Inline Address Capture during Checkout — Priority: Should `(inferred)`
**As a** Guest Buyer (or registered buyer without a saved delivery address on file) placing an order, **I want** to provide a delivery address inline during checkout when none is on file, **so that** I can complete my order without leaving the checkout flow.

**Acceptance Criteria:**
- **Given** the buyer is on the checkout page with no delivery address associated with the cart, **When** the buyer presses Place Order, **Then** a modal is presented requesting the delivery address inline and the order is not submitted until a valid address is provided.
- **Given** the buyer has provided a valid address in the inline modal, **When** they confirm the address, **Then** the address is associated with the cart and the order placement flow resumes automatically without requiring a second Place Order press.
- **Given** the buyer is registered (not a guest), **When** the inline address modal renders, **Then** a "Save as my default address" option is presented.
- **Given** the buyer is a Guest Buyer, **When** the inline address modal renders, **Then** no "Save as my default address" option is shown and the address applies to this order only.
- **Given** the inline address modal is open, **When** the buyer cancels the modal, **Then** the modal closes, no address is associated, the order is not submitted, and the buyer remains on the checkout page.
- **Given** the buyer is entering an address inline, **When** they submit the address form, **Then** the validation rules match those defined in the standard address management flow.

### US-144 [Stage: Iteration 7 | Decision: Q15]: Guest Buyer Checkout Payment and Order Access — Priority: Should
**As a** Guest Buyer completing a single-order checkout (`US-004`), **I want** to complete payment without a credit account and receive order/invoice tracking via email, **so that** I can buy once without registering while sellers take zero unverified credit risk.

**Acceptance Criteria:**
- **Given** I am an unauthenticated Guest Buyer browsing the catalogue and checkout, **When** unit prices are displayed, **Then** I see standard `Customer`-role pricing (`US-064`) and cannot place orders on `Net` credit terms (`US-074`).
- **Given** I am on the checkout page as a Guest Buyer, **When** I provide my inline delivery address (`US-004`), email address, and complete upfront payment via the Payment Provider, **Then** one `PLACED` order and `PAID` receipt/invoice per seller are generated (`US-075`).
- **Given** my Guest Buyer order is placed, **When** confirmation is emailed to my provided email address, **Then** the email contains a secure, time-limited order tracking link allowing me to view fulfilment status (`US-078`), download my invoice, or raise a 14-day delivery dispute (`US-142`) without creating an account.

---

### User Type: Member (Sharer / Seeker & Shared Account Spine)

### US-005 [Delivery #4 | Source: US-04 | Stage: MVP]: Verify my identity or address (admin-reviewed) — Priority: Must
**As a** Member, **I want** to submit evidence of who I am or where I live for admin review, **so that** others are willing to lend me valuable items.

**Acceptance Criteria:**
- **Given** I am an unverified Member, **When** I submit identity or address evidence for review, **Then** my submission enters the administrator review queue and my profile displays "verification pending".
- **Given** my verification submission is in the queue, **When** an Administrator approves it, **Then** my profile status updates to "Verified" with the date granted and I receive an in-app alert.
- **Given** my verification submission is in the queue, **When** an Administrator rejects it, **Then** my status remains unverified, I am informed of the rejection reason, and I am able to submit new evidence.
- **Given** I am a Verified Member, **When** I change my residential address in my profile, **Then** my visible status changes to "Verified (previous address)" and a re-verification submission is queued for the new address.
- **Given** my status is "Verified (previous address)" and I have submitted new address evidence, **When** an Administrator confirms the new address, **Then** my profile status returns to "Verified".

### US-006 [Delivery #5 | Source: US-07 | Stage: MVP]: Report a listing or a Member — Priority: Must
**As a** Member, **I want** to report something unsafe, dishonest, or inappropriate, **so that** a Moderator can act on it.

**Acceptance Criteria:**
- **Given** I am viewing a listing, a Member profile, or a conversation, **When** I submit a report with a stated reason, **Then** the report is queued for moderation and I receive confirmation that my report was received.
- **Given** I have reported a Member, **When** a Moderator resolves the report, **Then** I am notified of the resolution outcome.
- **Given** an earlier report on the same subject is still open in the moderation queue, **When** I or another Member submit a repeat report on that subject, **Then** the new report is attached to the existing open report rather than creating a duplicate queue entry.

### US-007 [Delivery #6 | Source: US-09 | Stage: MVP]: List surplus produce — Priority: Must
**As a** Member (Sharer), **I want** to list a glut of vegetables or berries, **so that** they are eaten locally rather than composted.

**Acceptance Criteria:**
- **Given** I am a signed-in Member, **When** I publish a surplus produce listing with a quantity and a spoil-by date, **Then** the produce listing becomes discoverable to nearby Seekers.
- **Given** my surplus produce listing is active, **When** the spoil-by date passes, **Then** the listing automatically stops appearing in search and browse results.
- **Given** a Seeker collects the surplus produce and handover is confirmed, **When** the exchange completes, **Then** no return loan is created or expected and the produce listing is closed.

### US-008 [Delivery #7 | Source: US-36 | Stage: MVP]: View my in-app activity and alerts — Priority: Must
**As a** Member, **I want** a single in-app view of everything needing my attention, **so that** requests, loans, and decisions do not go unseen in a product with no email.

**Acceptance Criteria:**
- **Given** platform events concerning my listings, requests, loans, or account occur, **When** I open my in-app activity view, **Then** all alerts concerning me are listed with the newest first.
- **Given** I have new alerts that I have not yet viewed, **When** I look at the activity navigation indicator, **Then** an unseen alert count indicator is displayed until I view them.
- **Given** I am viewing my activity list, **When** I open a specific alert, **Then** I am navigated directly to the related exchange, listing, or request.
- **Given** an alert represents a time-critical condition (such as an overdue loan or expiring request), **When** it renders in my activity view, **Then** it is visually distinguished from standard alerts and persists prominently until the underlying condition is resolved.

### US-009 [Delivery #8 | Source: US-37 | Stage: MVP]: Delete my account — Priority: Must
**As a** Member, **I want** to delete my account, **so that** my personal data is no longer held once I leave.
*(Note: Per Decision Q3, `US-059` / `IA-010` extends this story in Iteration 4 with deactivation and an order/invoice block.)*

**Acceptance Criteria:**
- **Given** I have no active exchanges, open claims, or unreturned loans, **When** I confirm account deletion, **Then** my account is closed, my personal data is erased, and my past platform contributions (such as reviews) are anonymised.
- **Given** I have one or more active exchanges, open claims, or unreturned loans, **When** I attempt to delete my account, **Then** deletion is refused and I am shown the specific items that must be closed or resolved first.
- **Given** my account has been deleted, **When** other Members view past exchanges, conversations, or reviews involving me, **Then** I appear only as an anonymised former member.
- **Given** my account deletion is accepted, **When** the erasure process completes within the statutory period, **Then** a transactional confirmation email is sent to my former email address (permitted despite D-17).

### US-010 [Delivery #9 | Source: US-40 | Stage: MVP]: See distance alongside trust signals — Priority: Must
**As a** Member judging a counterparty, **I want** their distance from me shown wherever I see their trust signals, **so that** proximity informs my decision without gating anyone's access.

**Acceptance Criteria:**
- **Given** both I and a counterparty have locations set, **When** I view the counterparty's summary on a listing, request, or profile, **Then** their approximate distance from me is displayed alongside their verification status, reputation score, and vouches.
- **Given** a counterparty's distance is displayed (BR-01), **When** I view it anywhere on the platform, **Then** the distance is presented only as an approximation and never reveals a precise street address.
- **Given** I have not set a location on my profile, **When** I view a counterparty summary, **Then** the distance indicator is omitted and I am prompted once to set my location.

### US-011 [Delivery #13 | Source: US-08 | Stage: MVP]: List an item for lending — Priority: Must
**As a** Member (Sharer), **I want** to list a tool or piece of equipment I rarely use, **so that** it earns its keep instead of sitting in the shed.

**Acceptance Criteria:**
- **Given** I am a logged-in Member, **When** I publish an item listing with a description, photographs, and a general pickup area, **Then** the item becomes discoverable to nearby Seekers.
- **Given** I have an active item listing, **When** I mark the listing as unavailable, **Then** it is removed from search results while remaining visible on my profile.
- **Given** my listed item is currently out on an active loan, **When** any Member views the listing, **Then** it is shown as unavailable together with the expected return date.
- **Given** my listed item is currently out on an active loan, **When** I attempt to delete the listing, **Then** deletion is refused until the active loan is closed.

### US-012 [Delivery #14 | Source: US-15 | Stage: MVP]: Search listings by proximity and kind — Priority: Must
**As a** Member (Seeker), **I want** to find what is available near me, **so that** collecting it is practical.

**Acceptance Criteria:**
- **Given** I am signed in with a location set, **When** I search listings, **Then** results are ordered by distance and can be filtered by listing kind (item, produce, time/skills) and availability.
- **Given** I am viewing search results, **When** I widen the search radius, **Then** more distant listings within the new radius are included along with their approximate distance.
- **Given** a matching listing is currently out on loan, **When** it appears in unfiltered search results, **Then** it is clearly marked as unavailable.

### US-013 [Delivery #15 | Source: US-16 | Stage: MVP]: Request a listing — Priority: Must
**As a** Member (Seeker), **I want** to ask for something I have found, **so that** I can arrange to use it.

**Acceptance Criteria:**
- **Given** I am viewing an available listing and have no overdue loans, **When** I submit a request stating my purpose and proposed timing, **Then** the Sharer is alerted and the request appears in my activity view.
- **Given** I currently hold an overdue loan on another exchange, **When** I attempt to submit a new listing request, **Then** the request is prevented and I am told I must resolve my overdue loan first.
- **Given** I am composing a request for a listing, **When** the listing becomes unavailable before I submit, **Then** I am informed that the listing is no longer available and the request is not created.
- **Given** I am submitting a request (D-08), **When** I specify a custom request expiry window, **Then** my Seeker-set expiry window overrides the 7-day default.
- **Given** my open request is approaching its expiry window (D-08), **When** the weekly nudge threshold is reached, **Then** I receive a nudge alert and confirming it extends the request expiry by one week.

### US-014 [Delivery #16 | Source: US-11 | Stage: MVP]: Respond to a request — Priority: Must
**As a** Member (Sharer), **I want** to accept or decline requests against my listings, **so that** I stay in control of who receives my things.

**Acceptance Criteria:**
- **Given** I have received a request against one of my listings, **When** I open the request to review it, **Then** the requesting Seeker's verification status, reputation summary, vouches, and approximate distance (`US-010`) are visible.
- **Given** I am reviewing an open request, **When** I accept the request, **Then** an exchange is opened between us and the Seeker is alerted.
- **Given** I am reviewing an open request, **When** I decline the request, **Then** the Seeker is alerted and my listing remains available to others.
- **Given** a request has remained open without a response (D-08), **When** its expiry window (default 7 days, or Seeker-set) passes, **Then** the request automatically expires and the Seeker is alerted.

### US-015 [Delivery #17 | Source: US-17 | Stage: MVP]: Negotiate terms in a conversation — Priority: Must
**As a** Member (Seeker / Sharer), **I want** to agree what I give in return, **so that** the exchange is fair and both of us know what was promised.

**Acceptance Criteria:**
- **Given** a Sharer has accepted a Seeker's request, **When** the exchange opens, **Then** a private conversation opens where both parties can exchange messages and submit structured term proposals.
- **Given** one party has proposed exchange terms in the conversation, **When** the counterparty accepts those terms, **Then** the agreed terms are recorded against the exchange and remain visible to both parties.
- **Given** terms have already been agreed on an exchange, **When** either party proposes a change to the agreed terms, **Then** the modified terms do not take effect unless and until the other party explicitly accepts them.
- **Given** an exchange is in negotiation prior to handover, **When** either party abandons the negotiation, **Then** the exchange closes and neither party is permitted to leave a review.

### US-016 [Delivery #18 | Source: US-35 | Stage: MVP]: Edit a listing — Priority: Must
**As a** Member (Sharer), **I want** to correct or update a listing I have published, **so that** it stays accurate without deleting and recreating it.

**Acceptance Criteria:**
- **Given** I am the owner of a published listing with no active loan lock on the edited fields, **When** I edit the description, photographs, quantity, pickup area, or dates and save, **Then** the updated details are published immediately.
- **Given** my listing has open requests from Seekers, **When** I save a material change to the listing, **Then** all Seekers with open requests against that listing are alerted to the change.
- **Given** my listing currently has an active loan in progress, **When** I edit the listing, **Then** the availability status and loan due-date fields are locked and cannot be edited through the listing form.

### US-017 [Delivery #26 | Source: US-12A | Stage: MVP]: Two-party handover confirmation and loan clock — Priority: Must
**As a** Member (Sharer / Seeker), **I want** to record that the resource has physically changed hands, **so that** the exchange reflects reality and any loan clock starts.
*(Split from `US-12` Confirm handover.)*

**Acceptance Criteria:**
- **Given** an exchange has agreed terms, **When** both the Sharer and the Seeker confirm that physical handover has taken place, **Then** the exchange status transitions to active.
- **Given** the exchange is for a returnable lent item, **When** both parties confirm handover, **Then** the agreed return date becomes the active loan due date and the loan clock starts.
- **Given** only one party has confirmed handover, **When** the exchange is viewed by either party, **Then** the exchange remains pending handover and both parties are shown whose confirmation is still outstanding.

### US-018 [Delivery #27 | Source: US-20 | Stage: MVP]: See what I hold and when it is due — Priority: Must
**As a** Member (Seeker), **I want** an overview of everything I have borrowed, **so that** I return things on time and keep my reputation intact.

**Acceptance Criteria:**
- **Given** I have one or more active borrowed items, **When** I view my borrowed items overview, **Then** all active loans are listed showing the item, the Sharer, and the due date, ordered with the soonest due date first.
- **Given** an active loan I hold is approaching its due date, **When** the reminder threshold (default 24 hours before the due date per `Q24`) is reached, **Then** I receive an in-app notification reminding me of the upcoming return.
- **Given** an active loan I hold passes its due date without return confirmation, **When** I view my loans or activity, **Then** the loan is prominently flagged as overdue and the platform consequences (such as blocking new requests per `US-013`) are explained.

### US-019 [Delivery #28 | Source: US-06A | Stage: MVP]: Rate and review a completed exchange (core) — Priority: Must
**As a** Member, **I want** to rate the other party after an exchange completes, **so that** future Members can judge whether to trust them.
*(Split from `US-06`; per Decision Q4, sharing reviews are attributed by name and shown separately from anonymous commerce ratings on the same profile.)*

**Acceptance Criteria:**
- **Given** an exchange I was party to has completed, **When** I submit a rating and written review of the counterparty, **Then** the review is published on the counterparty's profile attributed with my display name.
- **Given** an exchange is still active, pending, or cancelled (not completed), **When** I attempt to leave a review, **Then** review submission is prevented.
- **Given** I have already submitted a review for a completed exchange, **When** I return to the review option for that exchange, **Then** my existing review is shown and can be edited, and I am prevented from creating a second review for the same exchange.

### US-020 [Delivery #29 | Source: US-13A | Stage: MVP]: Confirm return, overdue flag and Sharer-side extension — Priority: Must
**As a** Member (Sharer), **I want** to confirm my item came back, **so that** the loan closes and the item becomes available again.
*(Split from `US-13` Confirm return of a lent item.)*

**Acceptance Criteria:**
- **Given** my item is out on an active loan, **When** I confirm that the item has been returned in acceptable condition, **Then** the loan closes, the item listing becomes available again, and both parties are unlocked to leave reviews.
- **Given** an active loan's due date passes without my return confirmation, **When** midnight on the due date passes, **Then** both the Seeker and I are alerted and the loan is flagged as overdue.
- **Given** a loan is flagged as overdue (D-09), **When** I view the overdue loan options, **Then** I may confirm return, extend the due date, or (once `US-023` / `US-14` ships) raise a claim, and the platform never escalates the overdue loan automatically without my action.

### US-021 [Delivery #30 | Source: US-33A | Stage: MVP]: Cancel before handover (core) — Priority: Must
**As a** Member (party to an agreed exchange that has not yet been handed over), **I want** to cancel it, **so that** neither of us is bound to an arrangement that no longer works.
*(Split from `US-33` Cancel an agreed exchange before handover.)*

**Acceptance Criteria:**
- **Given** an exchange has agreed terms but handover has not yet been confirmed by both parties, **When** I cancel the exchange and provide a cancellation reason, **Then** the exchange closes as cancelled, the counterparty is alerted, and the listing becomes available again.
- **Given** an exchange has been closed as cancelled before handover, **When** either party views the closed exchange, **Then** no review may be left by either party.
- **Given** handover has already been confirmed on an exchange, **When** I attempt to cancel the exchange, **Then** cancellation is refused and I am directed to the loan return or claim paths.

### US-022 [Delivery #31 | Source: US-05 | Stage: Iteration 1]: Vouch for another Member — Priority: Should
**As a** Member, **I want** to vouch for someone I know and trust, **so that** they can participate before building their own exchange history.

**Acceptance Criteria:**
- **Given** I am an Administrator-Verified Member (`US-005`), **When** I vouch for another Member, **Then** my vouch appears on their profile attributed to me.
- **Given** I have previously vouched for a Member, **When** I withdraw my vouch, **Then** the vouch no longer appears on their profile.
- **Given** my own account is not yet Verified (`US-005`), **When** I attempt to vouch for another Member, **Then** the action is blocked and I am told that identity/address verification is required before vouching.

### US-023 [Delivery #32 | Source: US-14 | Stage: Iteration 1]: Report damage, loss, or non-return — Priority: Should
**As a** Member (Sharer), **I want** to raise a claim when my item comes back broken or not at all, **so that** it is addressed rather than absorbed silently.

**Acceptance Criteria:**
- **Given** I am the Sharer on an active or recently closed loan, **When** I raise a damage, loss, or non-return claim, **Then** the exchange is marked as disputed and a Moderator is notified.
- **Given** a claim is currently open on an exchange, **When** either party attempts to leave a review for that exchange, **Then** reviewing is deferred until the claim is resolved.
- **Given** I have raised a claim against a Seeker, **When** the Seeker accepts responsibility directly within the claim flow, **Then** the agreed outcome is recorded on the exchange and closed without requiring Moderator adjudication.

### US-024 [Delivery #33 | Source: US-19 | Stage: Iteration 1]: Agree a handover method — Priority: Should
**As a** Member (Seeker), **I want** to agree how the resource gets from them to me, **so that** collection actually happens.

**Acceptance Criteria:**
- **Given** an exchange is open between a Sharer and a Seeker, **When** we agree on a handover method, time, and place, **Then** the handover arrangement is recorded on the exchange and visible to both parties.
- **Given** a handover arrangement has been recorded, **When** either party updates or changes the arrangement, **Then** the counterparty is immediately notified of the change.

### US-025 [Delivery #35 | Source: US-34 | Stage: Iteration 1]: Extend an active loan by mutual agreement — Priority: Should
**As a** Member (Seeker holding a borrowed item), **I want** to ask for more time before it is due, **so that** a late return is agreed rather than a breach.

**Acceptance Criteria:**
- **Given** I hold an active loan, **When** I propose a new return date, **Then** the Sharer is alerted and presented with options to accept or decline the extension.
- **Given** I have proposed a loan extension, **When** the Sharer accepts the proposal, **Then** the loan due date is updated for both parties.
- **Given** I have proposed a loan extension, **When** the Sharer declines the proposal, **Then** the original due date stands and I am alerted.
- **Given** the loan I hold is already flagged as overdue, **When** I propose a new return date and the Sharer accepts it, **Then** the proposal is permitted and the Sharer's acceptance clears the overdue flag.

### US-026 [Delivery #36 | Source: US-38 | Stage: Iteration 1]: Export my data — Priority: Should
**As a** Member, **I want** a copy of the personal data the platform holds about me, **so that** my right to data portability is honoured.

**Acceptance Criteria:**
- **Given** I request a personal data export from my account settings, **When** the export package is ready, **Then** I can download a structured export file containing my profile, listings, exchanges, reviews, and conversations.
- **Given** my data export includes conversation histories, **When** the export is generated, **Then** it includes only my own messages and the counterparties' messages sent to me in those conversations.
- **Given** my data export has been generated, **When** anyone attempts to access the download link, **Then** it is accessible only to my authenticated account and expires after a limited time window.

### US-027 [Delivery #37 | Source: US-39 | Stage: Iteration 1]: Block a Member — Priority: Should
**As a** Member, **I want** to block someone, **so that** they can no longer contact me or request my listings.

**Acceptance Criteria:**
- **Given** I choose to block another Member, **When** the block is saved, **Then** that Member can no longer message me, request my listings, or commit to my community projects, and they are not notified that they have been blocked.
- **Given** I block a Member while an active exchange is already in progress between us, **When** the block is applied, **Then** the existing exchange remains open so it can be completed or closed, after which the block applies fully to all future interactions.
- **Given** I have blocked one or more Members, **When** I view my blocked members list, **Then** I can unblock any Member on the list.

### US-028 [Delivery #38 | Source: US-06B | Stage: Iteration 1]: Dispute outcome on profiles and review deferral during disputes — Priority: Must
**As a** Member, **I want** to rate the other party after an exchange completes, **so that** future Members can judge whether to trust them.
*(Split from `US-06` Rate and review a completed exchange.)*

**Acceptance Criteria:**
- **Given** an exchange ended in an unresolved dispute adjudicated by a Moderator (`US-045` / `US-30`), **When** a Member views the profile and ratings of the party found at fault, **Then** the recorded dispute outcome is visible alongside their rating summary.
- **Given** a damage, loss, or non-return claim (`US-023` / `US-14`) is open on an exchange (D-10), **When** either party attempts to submit a review, **Then** review submission remains deferred while the dispute is open and becomes available immediately once the dispute is resolved.

### US-029 [Delivery #39 | Source: US-13B | Stage: Iteration 1]: Raise a claim from an overdue loan — Priority: Must
**As a** Member (Sharer), **I want** to confirm my item came back or escalate an unreturned overdue loan to a claim, **so that** the loan closes or is formally addressed.
*(Split from `US-13` Confirm return of a lent item.)*

**Acceptance Criteria:**
- **Given** an active loan of my item has passed its due date and is flagged overdue (D-09), **When** I view the overdue loan actions, **Then** I can choose to confirm return, extend the due date, or raise a formal damage/loss/non-return claim (`US-023` / `US-14`), while the platform never auto-escalates without my choice.

### US-030 [Delivery #40 | Source: US-18 | Stage: Iteration 2]: Pay through the platform — Priority: Should
**As a** Member (Seeker), **I want** to send agreed money through the platform, **so that** neither of us has to handle cash or trade bank details.

**Acceptance Criteria:**
- **Given** the agreed terms of an exchange include a monetary amount (D-13), **When** I complete payment via the integrated Payment Provider, **Then** the payment is recorded against the exchange and the Sharer is alerted.
- **Given** the agreed terms of an exchange do not include any monetary amount, **When** the exchange progresses to handover, **Then** no payment step is presented to either party.
- **Given** the agreed terms include money and I attempt to pay, **When** the payment fails at the Payment Provider, **Then** the exchange remains in the awaiting-payment state and I am able to retry the payment.
- **Given** the agreed terms include money (G-05), **When** the payment has not yet completed, **Then** handover confirmation is unavailable to both parties until payment completes.
- **Given** a platform payment completes (G-04), **When** the payment record is persisted, **Then** it stores the gross amount, the platform share (0% until D-03 is enabled via `US-049` / `US-43`), and the net amount payable to the Sharer.

### US-031 [Delivery #41 | Source: US-31 | Stage: Iteration 2]: Set up payouts and receive funds — Priority: Should
**As a** Member (Sharer), **I want** to receive money paid to me through the platform, **so that** agreed payments actually reach me.

**Acceptance Criteria:**
- **Given** I have not yet connected a payout account, **When** I enable paid terms on an exchange or receive my first platform payment, **Then** I am prompted to onboard a payout account with the Payment Provider.
- **Given** my payout account with the Payment Provider is active, **When** a Seeker completes a payment to me, **Then** the net amount is routed to my payout account on the provider's schedule and the payout is recorded.
- **Given** a Seeker pays for an exchange while my payout account onboarding is still incomplete (NFR-01), **When** the Seeker submits payment, **Then** paying remains available to the Seeker and the Payment Provider holds the funds until my onboarding completes.
- **Given** a payout transfer to my payout account is attempted, **When** the payout fails, **Then** I am alerted and directed to correct my payout account details.

### US-032 [Delivery #42 | Source: US-32 | Stage: Iteration 2]: Refund a payment — Priority: Should
**As a** Member (party to a paid exchange that did not go ahead), **I want** the payment returned, **so that** money follows the outcome of the exchange.

**Acceptance Criteria:**
- **Given** an exchange has a completed platform payment, **When** the exchange is cancelled before handover (`US-034` / `US-33B`), **Then** a full refund is initiated via the Payment Provider and both parties are alerted.
- **Given** a paid exchange is in dispute, **When** a Moderator's claim resolution (`US-045` / `US-30`) directs a full or partial refund, **Then** a refund is initiated for the directed amount and recorded against the exchange.
- **Given** a refund has been initiated, **When** the Payment Provider confirms the refund, **Then** the exchange payment record displays the refunded amount and refund date.
- **Given** a refund has been initiated, **When** the refund fails at the Payment Provider, **Then** the exchange is flagged and a Moderator is alerted to intervene.

### US-033 [Delivery #44 | Source: US-12B | Stage: Iteration 2]: Payment gate on handover confirmation — Priority: Must
**As a** Member (Sharer / Seeker), **I want** handover confirmation gated on completed payment when terms include money, **so that** physical handover only occurs after agreed funds are secured.
*(Split from `US-12` Confirm handover.)*

**Acceptance Criteria:**
- **Given** the agreed terms of an exchange include a monetary amount (G-05), **When** either party views the handover confirmation control before payment has completed, **Then** handover confirmation is disabled and unavailable until the platform payment completes.

### US-034 [Delivery #45 | Source: US-33B | Stage: Iteration 2]: Refund on cancelling a paid exchange — Priority: Must
**As a** Member (party to an agreed paid exchange that has not yet been handed over), **I want** my payment automatically refunded if the exchange is cancelled before handover, **so that** I am not out of pocket for a cancelled arrangement.
*(Split from `US-33` Cancel an agreed exchange before handover.)*

**Acceptance Criteria:**
- **Given** an agreed exchange has a completed platform payment and handover has not yet been confirmed, **When** either party cancels the exchange before handover, **Then** a full refund is automatically initiated in accordance with `US-032` (`US-32`).

### US-035 [Delivery #46 | Source: US-10 | Stage: Iteration 3]: Offer time or skills — Priority: Could
**As a** Member (Sharer), **I want** to offer my own labour or expertise, **so that** I can contribute where I am useful.

**Acceptance Criteria:**
- **Given** I am a signed-in Member, **When** I publish a time or skills offer specifying what I offer and my general availability, **Then** the offer becomes discoverable to nearby Seekers and Project Organisers.
- **Given** I have an active time or skills offer, **When** I withdraw the offer, **Then** it is immediately removed from search results.
- **Given** a time or skills exchange has agreed terms and the agreed help has been delivered, **When** both parties confirm completion of the time/skills exchange, **Then** the exchange closes without creating a return loan and immediately unlocks reviews for both parties (`US-019`).

### US-036 [Delivery #52 | Source: US-41 | Stage: Iteration 3]: Register interest in an on-loan item — Priority: Could
**As a** Member (Seeker), **I want** to register interest in an item that is currently on loan, **so that** I hear when it becomes available instead of checking back.

**Acceptance Criteria:**
- **Given** I am viewing an item listing that is currently out on loan, **When** I choose to register interest in the item, **Then** my interest is recorded and shown in my activity view.
- **Given** one or more Seekers have registered interest in an on-loan item, **When** the active loan closes and the listing becomes available again, **Then** every Member with registered interest receives an in-app alert (`US-008` / `US-36`).
- **Given** I have registered interest in an on-loan item, **When** I choose to withdraw my interest, **Then** my interest registration is removed and I will no longer be alerted when the loan closes.

### US-037 [Delivery #53 | Source: US-42 | Stage: Iteration 4]: Email notifications and preferences — Priority: Should `(inferred)`
**As a** Member, **I want** important events emailed to me with control over what I receive, **so that** time-critical matters reach me when I am not in the app.

**Acceptance Criteria:**
- **Given** an in-app alert is generated for my account and email notifications are enabled for that alert category, **When** the alert triggers, **Then** a corresponding email notification is sent to my registered email address.
- **Given** I am viewing my notification preferences, **When** I toggle individual optional notification categories, **Then** each optional category can be enabled or disabled independently.
- **Given** a mandatory service or security event occurs (G-09), **When** the platform dispatches the message, **Then** the service email is sent regardless of my optional notification preferences and cannot be disabled.
- **Given** the platform dispatches any non-service email, **When** recipient eligibility is checked, **Then** the email complies strictly with the privacy and marketing consent recorded at registration (`US-002` / `US-03`).

---

### User Type: Project Organiser

### US-038 [Delivery #47 | Source: US-21 | Stage: Iteration 3]: Create a project — Priority: Should
**As a** Project Organiser, **I want** to describe a collective effort and what help it needs, **so that** enough people commit for it to go ahead.

**Acceptance Criteria:**
- **Given** I am a signed-in Member, **When** I publish a community project with a description, date, location, and number of volunteers needed, **Then** the project becomes discoverable to nearby Members.
- **Given** my community project is open for commitments, **When** the number of committed Volunteers reaches the required number of volunteers needed, **Then** the project is marked as fully subscribed and stops accepting new active commitments.
- **Given** my community project's date has passed and the project is closed, **When** the Volunteers and I view the completed project, **Then** both the Volunteers and I as Organiser are able to leave reviews for each other.

### US-039 [Delivery #48 | Source: US-22 | Stage: Iteration 3]: Manage volunteer commitments — Priority: Should
**As a** Project Organiser, **I want** to see and manage who has committed, **so that** I know whether the project can go ahead.

**Acceptance Criteria:**
- **Given** I have created an active community project, **When** I view my project management screen, **Then** I can see each committed Volunteer's display name, reputation summary, and commitment details.
- **Given** I have an open community project with committed Volunteers, **When** I cancel the project, **Then** every committed Volunteer is notified and all volunteer commitments are released.

---

### User Type: Volunteer

### US-040 [Delivery #49 | Source: US-23 | Stage: Iteration 3]: Find and commit to a project — Priority: Should
**As a** Volunteer, **I want** to commit my time to a nearby project, **so that** I contribute to something that matters locally.

**Acceptance Criteria:**
- **Given** I search for community projects near my location, **When** the results load, **Then** open projects are listed showing their dates and remaining volunteer need.
- **Given** an open community project has remaining volunteer need, **When** I commit to the project, **Then** the Project Organiser is notified and the project's remaining volunteer need decreases by one.
- **Given** a community project is already fully subscribed, **When** I attempt to commit to it, **Then** I am told the project is full and offered a place on the project's waiting list.
- **Given** I am first on a project's waiting list and a committed Volunteer withdraws (`US-041`), **When** the spot opens, **Then** I receive an in-app alert offering a 24-hour window to claim the spot; if I decline or the window expires, the offer cascades automatically to the next Volunteer on the waiting list.

### US-041 [Delivery #50 | Source: US-24 | Stage: Iteration 3]: Withdraw a commitment — Priority: Could
**As a** Volunteer, **I want** to withdraw if circumstances change, **so that** the Organiser can find a replacement rather than be surprised.

**Acceptance Criteria:**
- **Given** I have committed to a community project whose project date is still in the future, **When** I withdraw my commitment, **Then** the Project Organiser is notified, the project's remaining volunteer need increases by one, and waitlist promotion triggers if a waiting list exists (`US-040`).
- **Given** I have committed to a community project whose project date has already passed, **When** I attempt to withdraw my commitment, **Then** withdrawal is refused and I am directed to contact the Project Organiser.

---

### User Type: Community Champion

### US-042 [Delivery #51 | Source: US-25 | Stage: Iteration 3]: Vouch for a newcomer with no history — Priority: Could
**As a** Community Champion, **I want** to vouch for people I know locally who have no exchange history, **so that** the platform is usable before a reputation exists.

**Acceptance Criteria:**
- **Given** I hold the Community Champion designation (`US-147`) and a local Member has zero completed exchanges, **When** I vouch for that Member, **Then** a Champion vouch is displayed on their profile and visually distinguished from an ordinary Member vouch (`US-022`).
- **Given** I have issued a Champion vouch for a Member, **When** that Member is subsequently suspended by an Administrator (`US-048` / `US-27`), **Then** my Champion vouch on their profile is automatically displayed as withdrawn.

---

### User Type: Moderator

### US-043 [Delivery #24 | Source: US-28 | Stage: MVP]: Triage a report — Priority: Must
**As a** Moderator, **I want** to triage incoming reports, **so that** urgent safety issues are handled first and duplicates don't fragment attention.

**Acceptance Criteria:**
- **Given** Members have submitted reports (`US-006` / `US-07`), **When** I view the moderation queue, **Then** each queue item displays the subject, reason, reporter, and age, with multiple reports against the same subject grouped together.
- **Given** a report concerns a private conversation between Members, **When** I open the conversation report for investigation, **Then** the private conversation content becomes visible to me from that point and my access is permanently logged in the audit trail.
- **Given** I am triaging an open report in the moderation queue, **When** I assign a severity level to the report, **Then** the moderation queue automatically reorders to prioritise higher-severity items.
- **Given** I determine after triage that a report is frivolous or a duplicate, **When** I dismiss the report, **Then** the reporter is alerted and the dismissal is recorded in the case history.

### US-044 [Delivery #25 | Source: US-29 | Stage: MVP]: Resolve a report — Priority: Must
**As a** Moderator, **I want** to act on a substantiated report, **so that** harmful listings or behaviour are removed and the outcome is traceable.

**Acceptance Criteria:**
- **Given** I have investigated a report against a listing and upheld it, **When** I resolve the report, **Then** I can remove the listing, the Sharer is alerted with the removal reason, and the reporter is alerted of the resolution.
- **Given** I have investigated a report concerning Member behaviour and upheld it, **When** I resolve the report, **Then** I can record a formal warning against the Member or escalate the case to an Administrator for suspension (`US-048` / `US-27`).
- **Given** any report is resolved (upheld or dismissed), **When** the resolution is saved, **Then** the full case history is retained for the configured retention period (`OI-05`, default 7 years per `Q24`).

### US-045 [Delivery #34 | Source: US-30 | Stage: Iteration 1]: Resolve a damage, loss, or non-return claim — Priority: Should
**As a** Moderator, **I want** to adjudicate claims the parties cannot settle themselves, **so that** disputes end with a recorded outcome rather than festering.

**Acceptance Criteria:**
- **Given** a damage, loss, or non-return claim (`US-023` / `US-14`) has been escalated to moderation, **When** I open the claim, **Then** the exchange history, agreed terms, conversation messages, and statements from both parties are visible to me.
- **Given** I am reviewing an escalated claim and need clarification, **When** I request further information from either or both parties, **Then** their submitted responses are attached directly to the claim record.
- **Given** I have reached a decision on an escalated claim, **When** I record the resolution, **Then** the outcome is recorded on the exchange, both parties are alerted, deferred reviews are unlocked (D-10), and the dispute outcome is reflected on the relevant profile(s) (`US-028`).
- **Given** I have requested information or a response from a party on an open claim (`OI-03`, default 72 hours per `Q24`), **When** that party remains silent past the stated response window, **Then** I am permitted to resolve the claim based on the available evidence.

---

### User Type: Administrator (Platform Admin / Operator)

### US-046 [Delivery #21 | Source: IA-008A | Stage: MVP]: Authenticated-route protection and out-of-scope request rejection — Priority: Must
**As an** Administrator (Platform Security / Access Control), **I want** the platform to enforce access controls on every authenticated route and reject out-of-scope requests, **so that** unauthenticated or unauthorised users cannot access restricted capabilities.
*(Split from `IA-008` Role-Based Access Control Enforcement.)*

**Acceptance Criteria:**
- **Given** an unauthenticated user attempts to navigate to any authenticated route, **When** the request is intercepted, **Then** the user is redirected to the login page and automatically returned to the originally requested route after signing in.
- **Given** any user submits a request that is out of scope for their current permissions, **When** the platform evaluates the request, **Then** access is denied and the attempt is permanently recorded in the security audit log.

### US-047 [Delivery #22 | Source: US-26 | Stage: MVP]: Review the verification queue — Priority: Must
**As an** Administrator, **I want** to review pending verification submissions, **so that** members gain trusted status only when their evidence supports it.

**Acceptance Criteria:**
- **Given** Members have submitted identity or address verification evidence (`US-005` / `US-04`), **When** I open the verification review queue, **Then** pending submissions are ordered oldest first and first-time verifications are visually distinguished from address re-verifications.
- **Given** I am reviewing a verification submission whose evidence is valid, **When** I approve the submission, **Then** the Member's status updates to Verified per `US-005` and my decision is recorded with my administrator identity and timestamp.
- **Given** I am reviewing a verification submission whose evidence is insufficient or invalid, **When** I reject the submission, **Then** providing a rejection reason is mandatory and that reason is relayed to the Member.
- **Given** a pending verification submission has been waiting longer than the service target window (`OI-01`, default 48 hours per `Q24`), **When** the queue renders, **Then** the submission is flagged as ageing.
- **Given** I record an approval or rejection decision on a verification submission (G-13), **When** the decision is persisted, **Then** the uploaded evidence files are permanently deleted, only the decision outcome and metadata are retained, and every access to the evidence during review is logged.

### US-048 [Delivery #23 | Source: US-27 | Stage: MVP]: Suspend or reinstate a Member — Priority: Must
**As an** Administrator, **I want** to suspend a member whose behaviour warrants removal from participation, **so that** the rest of the community is protected.

**Acceptance Criteria:**
- **Given** a Member's behaviour warrants removal, **When** I suspend the Member with a mandatory reason, **Then** all of their active listings are hidden, they are prevented from requesting, conversing, or committing to projects, and their active counterparties are alerted.
- **Given** I suspend a Member who currently holds an active borrowed item as a Seeker, **When** the suspension takes effect, **Then** the active loan continues to be tracked and the Sharer remains able to confirm return or raise a claim (`US-023` / `US-14`).
- **Given** I suspend a Member who currently has an item lent out as a Sharer (G-24), **When** the suspension takes effect, **Then** the borrowing Seeker is alerted, retains a communication/confirmation path to return the item, and the loan continues to be tracked to closure.
- **Given** a Member is currently suspended, **When** I reinstate the Member, **Then** their listings and platform privileges are restored while the historical suspension record is retained internally (`OI-02`, default 7 years per `Q24`).

### US-049 [Delivery #43 | Source: US-43 | Stage: Iteration 2]: Commission capture on platform payments — Priority: Could `(inferred)`
**As an** Administrator (Platform Operator), **I want** a configurable commission deducted from platform payments, **so that** the commission revenue model can be enabled without rework.

**Acceptance Criteria:**
- **Given** a positive platform commission rate is configured (`D-03` `(inferred)`), **When** a Seeker completes a platform payment (`US-030` / `US-18`), **Then** the platform share is deducted via the Payment Provider split and the Sharer receives the net amount.
- **Given** the platform commission rate is configured to zero, **When** a Seeker completes a platform payment, **Then** payout behaviour is identical to the 0% MVP baseline and payment records still explicitly store gross, platform share (0), and net amounts.
- **Given** a platform payment with a deducted commission is subsequently refunded (`US-032` / `US-32`), **When** the refund is issued, **Then** the platform commission share is refunded proportionately alongside the Sharer's net share.

### US-050 [Delivery #82 | Source: CA-032 | Stage: Iteration 7]: Checkout Communication Taxonomy — Priority: Should `(inferred)`
**As an** Administrator (Product / Platform Governance), **I want** a consistent communication taxonomy enforced across checkout and cart flows, **so that** buyers learn the meaning of each feedback type once and rely on it everywhere.

**Acceptance Criteria:**
- **Given** a system action completes during cart or checkout operations, **When** a toast notification is displayed, **Then** it is used strictly for transient acknowledgement and never carries the sole copy of important information—any important detail is simultaneously present on a durable surface.
- **Given** a per-item state or change occurs in the cart or checkout (such as a unit price change, quantity reduction, or delisted-product flag), **When** feedback is rendered, **Then** an inline marker attached directly to the affected line item is displayed and persists until the underlying state changes.
- **Given** a blocking error, a bundle of changes requiring deliberate review, or an inline capture flow occurs, **When** feedback is rendered, **Then** a modal is presented that requires the buyer to engage and act before continuing.
- **Given** any specific change type (such as a price change) occurs anywhere across cart and checkout flows, **When** the platform communicates that change, **Then** it uses one and only one of the three patterns (toast, inline marker, or modal) consistently across every surface.

### US-139 [Stage: Iteration 4 | Decision: Q19]: Cascade Member Suspension Across Commercial Roles — Priority: Must
**As an** Administrator, **I want** suspending a Member (`US-048`) to also restrict their commercial marketplace activity without stranding in-flight orders or invoices, **so that** suspended accounts cannot continue trading on the commercial side of the shared spine.

**Acceptance Criteria:**
- **Given** a Member holding one or more commercial roles (`Wholesaler`, `Retailer`, `Salesperson`, `Customer`) is suspended (`US-048`), **When** the suspension takes effect, **Then** all of their published `ProductListings` and news feed posts (`US-149`) are hidden from discovery, their `Salesperson` affiliations are temporarily suspended, and they are blocked from placing new orders, submitting group bids, or joining/initiating `BuyingGroups`.
- **Given** a suspended user has open `Orders` (`PLACED`, `PROCESSING`, `DISPATCHED`) or unpaid `Invoices`, **When** the suspension takes effect, **Then** existing orders and invoices remain open so counterparties can complete fulfilment, record payment, or raise a dispute, and affected counterparties are notified.
- **Given** a suspended user is subsequently reinstated (`US-048`), **When** reinstatement completes, **Then** their commercial role access is restored, while previously hidden `ProductListings` remain `PAUSED` until the seller explicitly reactivates them.

### US-147 [Stage: Iteration 3]: Assign and Revoke Community Champion Status — Priority: Could
**As an** Administrator, **I want** to grant or revoke the `Community Champion` designation on verified Member profiles, **so that** only vetted local stewards can issue newcomer Champion vouches (`US-042`).

**Acceptance Criteria:**
- **Given** a Member holds an active, Administrator-`Verified` profile (`US-005`) with no active suspension, **When** I grant the `Community Champion` designation with an audit note, **Then** `isCommunityChampion` updates to `true`, the Member is notified, and they gain access to issue Champion vouches (`US-042`).
- **Given** a Member is not Administrator-`Verified` or is currently suspended, **When** I attempt to grant `Community Champion` status, **Then** the action is blocked with an explanation of the prerequisite.
- **Given** an existing `Community Champion` has their designation revoked by an Administrator, **When** revocation is saved with a mandatory reason, **Then** they can no longer issue new Champion vouches while previously issued vouches for non-suspended Members remain valid unless individually withdrawn.

---

### User Type: Member (Shared Account Spine, Commercial Role Selection & Navigation Chrome)

### US-051 [Delivery #10 | Source: IA-001 | Stage: MVP]: Register a New Account — Priority: Must
**As a** new user (Visitor becoming a Member), **I want** to register an account using my email and password, **so that** I can access the marketplace and sharing platform and select the role(s) that match my activities.
*(Note: Per Decision Q1, built with `US-002` / `US-03` as one unified registration that meets both stories' criteria.)*

**Acceptance Criteria:**
- **Given** I am on the registration form, **When** the form renders, **Then** it includes fields for full name, email address, password, and confirm password, along with a mandatory privacy consent checkbox and 18+ age assertion (`US-002`).
- **Given** I enter valid registration details and required consents, **When** I submit the registration form, **Then** an unconfirmed account is created and a transactional email confirmation message is triggered to my email address.
- **Given** I submit an email address that already belongs to an existing account, **When** the registration request is processed, **Then** the submission is rejected without creating a second account.
- **Given** I enter a password that fails complexity rules (minimum 8 characters, at least 1 number, and at least 1 special character), **When** I attempt to submit, **Then** inline validation errors are displayed without clearing the rest of the form fields.
- **Given** the password and confirm-password fields do not match, **When** I submit the form, **Then** a clear mismatch error is displayed and submission is blocked.

### US-052 [Delivery #11 | Source: IA-002 | Stage: MVP]: Verify Email Address (Email Confirmed) — Priority: Must
**As a** newly registered user (Member), **I want** to confirm my email by clicking a link sent to my inbox, **so that** the platform confirms I own the address and activates my account.
*(Note: Per Decision Q2, this state is called "email confirmed"; "Verified" is reserved for admin-reviewed identity or address in `US-005` / `US-04`. Per Decision Q6, the confirmation email is transactional and is sent at MVP.)*

**Acceptance Criteria:**
- **Given** I have received a valid, unexpired email confirmation link, **When** I click the link, **Then** my account is marked as email-confirmed (`emailVerified=true`) and I am redirected to role selection (or the sharing home in MVP prior to Iteration 4).
- **Given** an email confirmation link is more than 24 hours old, **When** I click the expired link, **Then** I am informed the link has expired and prompted to request a new confirmation email.
- **Given** my email address has already been confirmed using a link, **When** I click the already-used link again, **Then** an "already confirmed" message is displayed together with a link to log in.
- **Given** I request a resend of the confirmation email, **When** the new email is generated, **Then** all previously issued confirmation links for my account are immediately invalidated, and my account remains blocked from logging in until a valid link is clicked.

### US-053 [Delivery #12 | Source: IA-004 | Stage: MVP]: Log In to the Platform — Priority: Must
**As a** registered and email-confirmed user (Member), **I want** to log in using my email and password, **so that** I can access my account and the capabilities available to me.

**Acceptance Criteria:**
- **Given** I have an email-confirmed account and enter valid email and password credentials, **When** I submit the login form, **Then** my session is authenticated and I am redirected to my active role dashboard (or my return destination if signing in from an authenticated redirect).
- **Given** I enter an invalid email or incorrect password, **When** I submit the login form, **Then** a generic authentication error is returned without disclosing which field was incorrect.
- **Given** five consecutive failed login attempts occur against my account, **When** the fifth failure is recorded, **Then** a 15-minute account lockout is triggered and a security notification email is sent to my registered email address.
- **Given** my account has not yet completed email confirmation (`US-052`), **When** I attempt to log in, **Then** login is blocked and I am presented with an option to resend the confirmation email.
- **Given** I log in without selecting "Remember me", **When** I close my browser, **Then** my session expires on browser close; whereas if I select "Remember me", my session persists for up to 30 days.

### US-054 [Delivery #19 | Source: IA-006 | Stage: MVP]: Reset Forgotten Password — Priority: Must
**As a** registered user (Member) who has forgotten their password, **I want** to request a password reset link via my email, **so that** I can regain access securely without contacting support.

**Acceptance Criteria:**
- **Given** I am on the forgot-password page, **When** I submit any email address (whether registered on the platform or not), **Then** the page always displays the exact same confirmation message so that account enumeration is prevented.
- **Given** I click a valid password reset link from my inbox, **When** the reset page loads, **Then** I am presented with a form that accepts a new password meeting the platform complexity requirements (`US-051`).
- **Given** I submit a valid new password on the reset form, **When** the password reset succeeds, **Then** all existing active sessions for my account are immediately invalidated and I am redirected to the login page.
- **Given** a password reset link is more than 1 hour old or has already been used to reset a password, **When** I click the link, **Then** the link is rejected with an error prompting me to request a new reset link.

### US-055 [Delivery #20 | Source: IA-009 | Stage: MVP]: Log Out and Session Expiry — Priority: Must
**As an** authenticated user (Member), **I want** to explicitly log out and have my session expire when inactive, **so that** my account is protected on shared devices.

**Acceptance Criteria:**
- **Given** I am logged in on any page, **When** I select the Log Out action, **Then** my session is immediately invalidated and I am redirected to the login page.
- **Given** I have an authenticated session (including one with "Remember me" enabled), **When** 30 days of inactivity elapse, **Then** the session automatically expires.
- **Given** my session has expired due to inactivity, **When** I next navigate to or interact with an authenticated page, **Then** I am redirected to the login page.

### US-056 [Delivery #54 | Source: IA-003 | Stage: Iteration 4]: Select and Assign Roles to Account — Priority: Must `(inferred)`
**As an** email-confirmed user (Member), **I want** to select one or more commercial roles (Wholesaler, Retailer, Salesperson, Customer), **so that** the platform surfaces capabilities relevant to my commercial activities.
*(Amended by Decision Q7: the Salesperson role prompts for optional affiliation with one or more Wholesalers. Per Decision Q16, `Location Buyer` is not self-selectable here—it is granted automatically when a Wholesaler Admin links an account to a `Location` via `US-145`.)*

**Acceptance Criteria:**
- **Given** I have confirmed my email address, **When** I reach the role selection screen, **Then** I see all 4 commercial roles (Wholesaler, Retailer, Salesperson, Customer) with plain-English descriptions of each.
- **Given** I am selecting roles on the role selection screen, **When** I select multiple roles, **Then** I am required to designate one of my selected roles as my default active role for the session.
- **Given** I have selected the Wholesaler or Retailer role, **When** I seek full commercial access (discoverability and active listing eligibility), **Then** I must complete my business profile (business name, VAT number, and business address) before full commercial access is unlocked (`US-067`, `US-072`).
- **Given** I select the Salesperson role, **When** the role setup flow runs, **Then** I am prompted for optional affiliation with one or more Wholesalers; whereas if I select Customer, I proceed directly to the marketplace home.
- **Given** I have already completed initial role selection, **When** I navigate to Account Settings later, **Then** I can add additional commercial roles to my account at any time.

### US-057 [Delivery #55 | Source: IA-005 | Stage: Iteration 4]: Switch Active Role Within a Session — Priority: Must `(inferred)`
**As a** multi-role user (Member holding two or more commercial roles), **I want** to switch my active role within a single session, **so that** I can perform actions under different roles without re-authenticating.

**Acceptance Criteria:**
- **Given** my account holds two or more commercial roles, **When** I view the navigation header chrome (`US-061`), **Then** a role switcher control is available to me.
- **Given** I open the role switcher and select a different assigned role, **When** the switch executes, **Then** my dashboard and navigation rail immediately refresh to reflect the newly selected role's capabilities.
- **Given** I have built session context under my current role (such as an active cart or search filters), **When** I switch to another role and subsequently switch back to the original role within the session, **Then** my per-role session context is preserved and restored.
- **Given** my account holds only a single role, **When** the navigation header renders, **Then** the role switcher control is not displayed.
- **Given** I am in the middle of an uncommitted transaction flow (such as checkout or form submission), **When** I attempt to switch my active role, **Then** a warning is displayed requiring my explicit confirmation before switching.

### US-058 [Delivery #56 | Source: IA-007 | Stage: Iteration 4]: Manage Account Profile — Priority: Must `(inferred)`
**As an** authenticated user (Member), **I want** to view and update my account profile and business details, **so that** my information remains accurate.

**Acceptance Criteria:**
- **Given** I navigate to my Profile page, **When** the page loads, **Then** it displays and allows editing of my full name, email address, and role-specific business details (business name, VAT number, business address).
- **Given** I edit my email address on my Profile page and save, **When** the update is submitted, **Then** re-confirmation of the new email address is required before the new address takes effect on my account.
- **Given** I edit my role-specific business profile details and save, **When** the changes are persisted, **Then** an audit entry with a timestamp is recorded for the business profile change.
- **Given** I want to change my account password from my Profile or Account Settings page, **When** I submit a new password, **Then** I must first provide my current password for verification before the change is accepted.

### US-059 [Delivery #57 | Source: IA-010 | Stage: Iteration 4]: Deactivate or Close Account — Priority: Must `(inferred)`
**As an** authenticated user (Member), **I want** to deactivate or permanently close my account, **so that** I can stop using the platform with my data handled correctly.
*(Note: Per Decision Q3, extends `US-009` / `US-37` rather than creating a second way to leave.)*

**Acceptance Criteria:**
- **Given** I choose to temporarily deactivate my account, **When** deactivation is confirmed, **Then** my profile and listings are hidden from the platform immediately while my data is retained for 90 days before permanent deletion.
- **Given** I choose to permanently close my account, **When** I initiate closure, **Then** a confirmation step is presented warning me about permanent data loss and anonymisation (`US-009`).
- **Given** I have active commercial orders, outstanding unpaid invoices, active sharing exchanges, open claims, or unreturned loans, **When** I attempt to permanently close my account, **Then** closure is blocked and I am shown all open orders, invoices, exchanges, claims, or loans that must be resolved first.
- **Given** all blocking items are resolved and I confirm permanent account closure, **When** the closure completes, **Then** I receive a transactional confirmation email and the closed account can never be reactivated.

### US-060 [Delivery #58 | Source: IA-008B | Stage: Iteration 4]: Commerce role permissions and role-switch propagation — Priority: Must `(inferred)`
**As an** authenticated multi-role user (or platform enforcing role-based access control), **I want** access controls enforced strictly according to my currently active commercial role on every request, **so that** role-specific boundaries are respected immediately across all screens and operations.
*(Split from `IA-008` Role-Based Access Control Enforcement.)*

**Acceptance Criteria:**
- **Given** my active role is Customer, **When** I attempt to access any Wholesaler-only screen or operation, **Then** access is denied.
- **Given** my active role is Salesperson, **When** I attempt to access Group Purchasing negotiation tools, **Then** access is denied.
- **Given** I switch my active role within a session (`US-057`), **When** any subsequent navigation or action is performed, **Then** the new active role's permissions are enforced immediately without requiring re-login.
- **Given** any authenticated user makes an out-of-scope request for their active role, **When** access is denied, **Then** the rejection is permanently recorded in the security audit log.

### US-061 [Delivery #59 | Source: US-D01 | Stage: Iteration 4]: Authenticated User Navigation Chrome — Priority: Must `(inferred)`
**As an** authenticated user (Member in any active role), **I want** a consistent top navigation bar and role-specific left operational rail, **so that** I can switch roles, access notifications, search within my role context, and navigate my core workflows without clutter `(inferred)`.

**Acceptance Criteria:**
- **Given** I am logged into the platform in any role, **When** the top navigation chrome renders, **Then** it displays a single unified account control featuring a role-coded visual indicator, and opening its panel presents my identity, Switch account/role (`US-057`), My Profile (`US-058`), Account Settings, and Sign Out (`US-055`).
- **Given** I am viewing the top navigation chrome, **When** my active role changes or loads, **Then** the global search bar placeholder text adapts dynamically to reflect my active role's search scope.
- **Given** I click the Notifications icon in the top navigation chrome, **When** the dropdown opens, **Then** it displays my recent notifications along with a "See all" link to my full activity/notifications view (`US-008`).
- **Given** I view the left navigation rail in any active role, **When** the rail renders, **Then** it contains strictly role-specific operational entries (4 entries per role), while My Profile and Account Settings are accessible exclusively via the top-right account control.
- **Given** my active role is Retailer or Customer, **When** the left navigation rail and top chrome render, **Then** there is no Cart entry in the left rail and the top-chrome cart icon serves as the sole cart entry point.
- **Given** I navigate between operational screens within my active role `(inferred)`, **When** each screen loads, **Then** the currently active left-rail entry is visually highlighted and the top navigation chrome remains persistent across views `(inferred)`.

---

### User Type: Wholesaler (Seller / Wholesaler Admin)

### US-062 [Delivery #60 | Source: CD-001 | Stage: Iteration 5]: Create a Product Listing — Priority: Must `(inferred)`
**As a** Wholesaler (or Retailer acting as a seller), **I want** to create a new product listing with essential details, **so that** buyers can discover and evaluate my products.

**Acceptance Criteria:**
- **Given** I am authenticated in a seller role (Wholesaler or Retailer), **When** I open the create product listing form, **Then** the form captures product name, category, description, SKU, unit of measure, minimum order quantity (MOQ), and VAT rate (defaulting to 23% per `Q21`, supporting reduced/zero rates).
- **Given** I save a new product listing as a Draft, **When** any buyer searches or browses the marketplace, **Then** the Draft listing is not visible to buyers until I explicitly publish it.
- **Given** I have created a product listing without uploading any product image, **When** I attempt to publish the listing, **Then** publishing is blocked with an error stating that at least one product image is required.
- **Given** I enter a SKU that already exists on another product listing within my own seller catalogue, **When** I attempt to save the listing, **Then** the duplicate SKU is rejected with a validation error.
- **Given** I am selecting a category while creating or editing a listing, **When** no existing category fits my product, **Then** I am able to create a new category freely.

### US-063 [Delivery #61 | Source: CD-002 | Stage: Iteration 5]: Manage Product Images — Priority: Must `(inferred)`
**As a** Wholesaler (or Retailer acting as a seller), **I want** to upload, reorder, and remove images for my listings, **so that** buyers can see my products clearly.

**Acceptance Criteria:**
- **Given** I am managing images for one of my product listings, **When** I upload valid image files (JPG, PNG, or WebP format up to 10 MB each), **Then** the images are accepted up to a maximum of 10 images per listing.
- **Given** my product listing has multiple uploaded images, **When** I reorder the images, **Then** the new order is saved and the first image in sequence is used as the primary product thumbnail.
- **Given** I attempt to upload a file in an unsupported format or larger than 10 MB, **When** the upload is validated, **Then** the file is rejected with a specific error message stating the format or size violation.
- **Given** my product listing is currently Published and has only one image remaining, **When** I remove that sole image, **Then** the product listing automatically reverts to Draft status and leaves buyer-facing discovery.

### US-064 [Delivery #62 | Source: CD-003 | Stage: Iteration 5]: Configure Tiered and Role-Based Pricing — Priority: Must `(inferred)`
**As a** Wholesaler, **I want** to configure multiple pricing tiers based on quantity and buyer role, **so that** different buyer segments see appropriate pricing.

**Acceptance Criteria:**
- **Given** I am a Wholesaler editing pricing on a product listing, **When** I configure pricing, **Then** I can set a base unit price, volume quantity tiers, and optional role-specific price overrides for all 4 buyer roles (plus per-Location overrides via `US-145`).
- **Given** a product listing has role-specific pricing configured, **When** a buyer views the product in search, browse, or detail views, **Then** the buyer sees only the price and tiers applicable to their currently active role and other roles' pricing is never exposed.
- **Given** I am configuring volume pricing tiers on a listing, **When** I enter a higher-quantity tier whose unit price is greater than a lower-quantity tier's unit price, **Then** the configuration is rejected at save time with a validation error.
- **Given** I configure a promotional price with a start date and end date, **When** the current date is within the promotional window, **Then** the promotional price is displayed with a "Sale" indicator, and standard pricing resumes automatically once the end date passes.
- **Given** I am logged in as a Retailer (rather than a Wholesaler) creating or editing a listing, **When** I view the pricing configuration options, **Then** only a standard unit price and an optional sale price are offered—tiered volume pricing and role-based pricing are not available to Retailers.

### US-065 [Delivery #63 | Source: CD-004 | Stage: Iteration 5]: Manage Inventory Levels and Visibility — Priority: Must `(inferred)`
**As a** Wholesaler (or Retailer acting as a seller), **I want** to update stock levels with low-inventory alerts and auto-visibility management, **so that** buyers are never presented with products I cannot fulfil.

**Acceptance Criteria:**
- **Given** I am managing inventory for a product listing, **When** I configure inventory settings, **Then** I can set the available stock quantity, a low-stock alert threshold, and an auto-hide toggle.
- **Given** I have set a low-stock alert threshold on a listing, **When** available stock falls to or below that threshold, **Then** an in-app notification and (if enabled per `US-037`) an email notification are sent to me.
- **Given** I have enabled the auto-hide toggle on a product listing, **When** available stock reaches zero, **Then** the listing is automatically hidden from buyer search results.
- **Given** a product listing is currently marked Out of Stock, **When** I restock the available quantity to a value above zero, **Then** the listing status automatically restores to Active and triggers any registered buyer restock alerts (`US-151`).
- **Given** I want to temporarily stop selling a product that still has positive stock, **When** I manually set the listing status to Paused, **Then** the listing is hidden from buyers without zeroing out the recorded stock quantity.

### US-066 [Delivery #64 | Source: CD-005 | Stage: Iteration 5]: Edit and Deactivate a Product Listing — Priority: Must `(inferred)`
**As a** Wholesaler (or Retailer acting as a seller), **I want** to edit any field of an existing listing and deactivate listings I no longer sell, **so that** my catalogue remains accurate without deleting and recreating.

**Acceptance Criteria:**
- **Given** I own a published product listing, **When** I edit any of its fields and save, **Then** the changes take effect immediately on the published listing.
- **Given** I own an active product listing, **When** I change its status to Paused or Draft, **Then** the listing is deactivated from buyer discovery without being deleted.
- **Given** I own a product listing that has no open orders against it, **When** I choose to permanently delete the listing and confirm the prompt, **Then** the listing is permanently deleted from my catalogue.
- **Given** I own a product listing that has one or more open (unfulfilled and uncancelled) orders, **When** I attempt to permanently delete the listing, **Then** deletion is blocked until all open orders for that listing are fulfilled or cancelled.

### US-067 [Delivery #65 | Source: US-D08 | Stage: Iteration 5]: Draft Product State for Incomplete Sellers — Priority: Must `(inferred)`
**As a** Wholesaler with an incomplete profile, **I want** to create products stored as drafts while I complete my profile, **so that** I can prepare my catalogue and have products automatically become listable when my profile is complete.

**Acceptance Criteria:**
- **Given** I am a Wholesaler with an incomplete business profile (`profileComplete=false`), **When** I create a new product, **Then** the product is persisted with state `DRAFT` and does not enter the standard `ACTIVE` listing flow.
- **Given** I have created draft products while my profile is incomplete, **When** I view my own product catalogue management page, **Then** the draft products are visible to me with a clear visual `DRAFT` indicator.
- **Given** I have draft products under an incomplete profile, **When** any buyer performs a search, category browse, or views a suggestion surface, **Then** my draft products never appear in any buyer-facing surface.
- **Given** I have draft products and I complete all required business profile fields so that my profile transitions to `profileComplete=true`, **When** the transition occurs, **Then** my eligible draft products automatically transition to the equivalent of `ACTIVE` in the product lifecycle.
- **Given** my business profile is already complete (`profileComplete=true`) and I create a new product, **When** the product is saved, **Then** it follows the standard product lifecycle (`US-062`), as the forced `DRAFT` state is strictly an artefact of profile incompleteness.
- **Given** I have draft products and my business profile remains incomplete, **When** I edit any of those draft products, **Then** my edits are saved and the product remains in `DRAFT` state until my profile is completed.

### US-068 [Delivery #66 | Source: SM-027 | Stage: Iteration 5]: Set Available Stock Quantity — Priority: Must `(inferred)`
**As a** verified Seller (Wholesaler or Retailer), **I want** to set the available stock quantity for one of my products, **so that** buyers only see inventory I can actually fulfil.

**Acceptance Criteria:**
- **Given** I navigate to the inventory panel for one of my products, **When** I enter a valid new quantity and confirm, **Then** `quantityAvailable` is updated, `lastUpdatedAt` is refreshed, the updated quantity becomes visible on the product listing within 5 seconds, and the `stockStatus` badge reflects the new status immediately.
- **Given** `quantityReserved` is 8 on my product, **When** I attempt to set `quantityAvailable` to a value less than 8, **Then** the update is rejected with a modal displaying the current `quantityReserved` value (8) and prompting me to re-enter a valid quantity at or above the reserved floor.
- **Given** my product status is `DRAFT`, **When** I enter a valid stock quantity and confirm, **Then** the quantity is saved successfully so that I can pre-position stock before publishing.
- **Given** I attempt to submit a stock quantity update for a product that I do not own, **When** the request is processed, **Then** access is denied and no change is persisted.
- **Given** I enter a non-numeric value or a negative number into the stock quantity field, **When** validation runs, **Then** the form rejects the input inline and does not submit.
- **Given** the quantity-available quick-edit field is active, **When** the field renders, **Then** it enforces a visible minimum floor equal to the current `quantityReserved`, displayed as an inline hint.
- **Given** `quantityAvailable` is 0 and no stock quantity has ever been set on the product, **When** I view the inventory panel, **Then** a warning message is displayed: "No stock set — buyers will see this product as out of stock until you add a quantity."
- **Given** I submit a valid stock quantity update, **When** the request fails due to a communication or system error, **Then** an inline message or toast is displayed prompting me to try again without interrupting me with a blocking modal.

### US-069 [Delivery #67 | Source: SM-028 | Stage: Iteration 5]: Set Low-Stock Threshold and Receive Alerts — Priority: Must `(inferred)`
**As a** verified Seller (Wholesaler or Retailer), **I want** to set a low-stock threshold for a product, **so that** I receive an alert before I run out of stock and can reorder in time.

**Acceptance Criteria:**
- **Given** I am on the inventory panel for one of my products, **When** I update the `lowStockThreshold` value to a positive integer and confirm, **Then** the new threshold is saved and reflected immediately.
- **Given** `lowStockThreshold` is set to 20 and my email notifications are enabled, **When** a sale reduces sellable quantity to 20 (at or below the threshold), **Then** `stockStatus` transitions to `LOW_STOCK` and I receive both an in-app notification and an email containing the product name, current sellable quantity, and a direct link to the inventory panel.
- **Given** `lowStockThreshold` is set to 20 but my email notifications for low stock are disabled, **When** sellable quantity hits or falls below the threshold, **Then** only an in-app notification fires and no email is sent.
- **Given** a product previously crossed into `LOW_STOCK` and was subsequently restocked above the threshold, **When** a later sale again reduces sellable quantity to at or below the threshold, **Then** a new low-stock notification fires.
- **Given** `stockStatus` is currently `LOW_STOCK`, **When** I restock the product so that sellable quantity rises above `lowStockThreshold`, **Then** `stockStatus` transitions to `IN_STOCK` and no alert fires for the restock action itself.
- **Given** I am editing the low-stock threshold field, **When** I enter `0`, **Then** the input is rejected inline with the message "Low-stock threshold must be at least 1".
- **Given** a new product has just been created without an explicit low-stock threshold specified, **When** the product is persisted, **Then** `lowStockThreshold` defaults to `10`.
- **Given** I activate the low-stock threshold quick-edit field, **When** the field enters edit mode, **Then** contextual information is surfaced alongside the input showing current sellable quantity, current `stockStatus`, and average sales velocity (units per month).
- **Given** I click a link inside a low-stock notification to open the inventory panel, **When** the inventory panel loads, **Then** the `stockStatus` badge reflects the current `LOW_STOCK` state directly with no additional interstitial or modal shown.

### US-070 [Delivery #68 | Source: SM-029 | Stage: Iteration 5]: View Inventory Panel for a Product — Priority: Must `(inferred)`
**As a** verified Seller (Wholesaler or Retailer), **I want** to view a dedicated inventory panel for one of my products, **so that** I can assess current stock status and take action if needed.
*(Amended per Decision Q23: product variants and auto-calculated incoming stock are deferred to a future iteration and omitted from the initial inventory panel.)*

**Acceptance Criteria:**
- **Given** I navigate to the inventory panel for one of my products, **When** the page loads, **Then** the header region displays the product name and SKU.
- **Given** the inventory panel has loaded, **When** I view the primary inventory surface, **Then** I can see the `stockStatus` badge, `quantityAvailable`, and `quantityReserved` (read-only).
- **Given** the inventory panel has loaded, **When** I view the secondary inventory surface, **Then** I can see the `lowStockThreshold` and average sales velocity (units per month).
- **Given** I arrived at the inventory panel from my product list, **When** I view the panel navigation controls, **Then** a back navigation control is available that returns me to my product list.
- **Given** I attempt to navigate to the inventory panel for a product I do not own, **When** the request is processed, **Then** access is denied and the panel is not displayed.

### US-148 [Stage: Iteration 5 | Decision: Q22]: Configure Delivery Regions, Shipping Rules, and Minimum Order Value — Priority: Must
**As a** Seller (Wholesaler or Retailer), **I want** to configure my supported delivery regions, shipping charges, and (for Wholesalers) Minimum Order Value (MOV), **so that** buyers can filter by delivery region (`US-082`), see accurate per-seller shipping at checkout (`US-086`), and respect channel order minimums (`US-122`, `US-126`).

**Acceptance Criteria:**
- **Given** I am a Seller on my Shipping & Fulfilment Settings page, **When** I select one or more delivery regions (counties/regions) and define shipping rules (flat fee, optional free-shipping threshold, or collection-only), **Then** my active products match buyer delivery-region filters (`US-082`) and calculate per-seller shipping automatically at checkout (`US-086`).
- **Given** a buyer's delivery address lies outside my configured delivery regions, **When** the buyer proceeds to checkout (`US-086`), **Then** checkout flags my items as undeliverable to that address and blocks placement until the address changes or my items are removed.
- **Given** I am a Wholesaler configuring commercial order rules, **When** I set a default Minimum Order Value (MOV) (and optional per-Location override in `US-145`), **Then** assisted (`US-122`) and direct account (`US-126`, `US-127`) orders below that value are rejected at submission.

### US-071 [Delivery #73 | Source: US-D06 | Stage: Iteration 6]: Stub Dashboard for Incomplete Sellers — Priority: Must `(inferred)`
**As a** Wholesaler or Salesperson whose profile is not yet complete, **I want** to access the platform with a clear path to completion and the ability to do preparatory work, **so that** I can begin setting up my catalogue while completing my profile without being misleadingly visible to buyers.

**Acceptance Criteria:**
- **Given** I am a Wholesaler or Salesperson whose `profileComplete` state is `false`, **When** I successfully log in, **Then** I am routed to my dashboard and see the stub dashboard variant rather than the active-state dashboard.
- **Given** I am viewing the stub dashboard, **When** the page renders, **Then** a persistent, undismissible banner appears below the top navigation bar with action-framed copy and a call-to-action (CTA) linking to the profile completion checklist.
- **Given** I am viewing the stub dashboard, **When** the attention zone renders, **Then** the standard three attention panels are replaced by a single full-width completion checklist panel showing all required profile fields with their individual completion status and a progress indicator.
- **Given** I am viewing the stub dashboard, **When** the awareness zone renders, **Then** the "Revenue This Month" and "Top-selling products" widgets render as empty states with mild placeholder copy.
- **Given** I am viewing the stub dashboard, **When** I interact with the left navigation rail, **Then** all rail navigation entries (Products, Orders, Customers, Affiliations) are fully functional without restriction.
- **Given** I am a Wholesaler with an incomplete profile, **When** I create a product from the stub experience, **Then** the product is created in `DRAFT` state (`US-067`) and is not visible to buyers in search, suggestions, or category browse.
- **Given** I click the persistent top banner or its CTA on the stub dashboard, **When** navigation executes, **Then** I am taken to the exact same completion checklist destination that the attention-zone panel surfaces.
- **Given** I have completed all required profile fields so that `profileComplete` becomes `true`, **When** the next dashboard page render occurs, **Then** the stub dashboard transitions to the active-state dashboard (`US-079` for Wholesalers, `US-140` for Salespeople): the persistent banner disappears, the attention zone reverts to the standard panels, and draft products become eligible for listing.
- **Given** I am a Retailer or Customer whose profile is incomplete, **When** I log in, **Then** I am routed to the active-state dashboard with a non-blocking profile-completion banner rather than the stub dashboard variant.

### US-072 [Delivery #74 | Source: US-D07 | Stage: Iteration 6]: Profile Completeness as Listing Eligibility — Priority: Must `(inferred)`
**As a** Wholesaler (as constraint owner) and Buyer, **I want** only profile-complete sellers to appear in discovery surfaces, **so that** buyers are never directed toward sellers who cannot yet fulfil orders, and sellers understand that profile completion has direct commercial consequence.

**Acceptance Criteria:**
- **Given** a Wholesaler has `profileComplete=false`, **When** a Retailer views the Suggested Wholesalers widget (`US-091`), **Then** the incomplete Wholesaler is excluded from the suggestion results.
- **Given** a Wholesaler has `profileComplete=false`, **When** any buyer performs a marketplace product search (`US-081`), **Then** products belonging to the incomplete Wholesaler do not appear in search results regardless of the product's own state.
- **Given** a Wholesaler has `profileComplete=false`, **When** any buyer browses by category (`US-083`), **Then** the incomplete Wholesaler and their products are not surfaced in category listings.
- **Given** a Wholesaler transitions from `profileComplete=false` to `profileComplete=true`, **When** the next discovery query runs, **Then** the now-complete Wholesaler and their active products become eligible for inclusion in suggestions, search, and category browse.
- **Given** a Salesperson has `profileComplete=false`, **When** any Salesperson-discovery surface renders, **Then** the incomplete Salesperson is excluded from discovery results.
- **Given** a Wholesaler has `profileComplete=false`, **When** they view their own catalogue or dashboard, **Then** they can still view and manage all of their own products including draft products.

### US-073 [Delivery #75 | Source: US-D09 | Stage: Iteration 6]: Role-Aware Onboarding Routing — Priority: Must `(inferred)`
**As a** newly registered or returning user (Wholesaler, Salesperson, Retailer, or Customer), **I want** to be routed to an appropriate post-login experience based on my role and profile-completion state, **so that** I am not blocked from value but also not given affordances that do not match my actual state.

**Acceptance Criteria:**
- **Given** I authenticate as a Wholesaler with `emailVerified=true` and `profileComplete=true`, **When** post-login routing executes, **Then** I am routed to the active-state Wholesaler dashboard (`US-079`).
- **Given** I authenticate as a Salesperson with `emailVerified=true` and `profileComplete=true`, **When** post-login routing executes, **Then** I am routed to the active-state Salesperson dashboard (`US-140`).
- **Given** I authenticate as a Wholesaler or Salesperson with `emailVerified=true` and `profileComplete=false`, **When** post-login routing executes, **Then** I am routed to the stub dashboard (`US-071`).
- **Given** I authenticate as a Retailer or Customer with `emailVerified=true` and `profileComplete=false`, **When** post-login routing executes, **Then** I am routed to the active-state dashboard for my role with a non-blocking profile-completion banner.
- **Given** I authenticate in any role with `emailVerified=false`, **When** post-login routing executes, **Then** I am routed to the email confirmation prompt (`US-052`) regardless of my profile completeness state.
- **Given** my session has expired silently and I re-authenticate, **When** post-login routing executes, **Then** my return destination is honoured per `US-053` (`IA-004`), and if my profile state has changed, the dashboard variant rules above apply whenever I navigate to a dashboard.

### US-074 [Delivery #77 | Source: CT-004 | Stage: Iteration 7]: Seller Configures Credit Terms and Limits — Priority: Must `(inferred)`
**As a** Wholesaler (or Seller offering credit accounts), **I want** to configure payment terms and credit limits for the buyers I trade with, **so that** I can manage credit exposure and set clear payment expectations.

**Acceptance Criteria:**
- **Given** I navigate to my Payment & Credit Settings as a Seller, **When** I configure default credit settings, **Then** I can set a default payment term (`Due on Receipt`, `Net 7`, `Net 14`, `Net 30`, or `Net 60`) and an optional default credit limit.
- **Given** I select a specific buyer account I trade with, **When** I configure buyer-specific overrides, **Then** I can set a custom payment term, an individual credit limit, and an account status (`Active`, `On Hold`, or `Blocked`) for that buyer.
- **Given** I have set a buyer's account status to `On Hold`, **When** that buyer attempts to place a new order with me, **Then** the order is blocked and the buyer sees a message instructing them to contact the seller.
- **Given** I have set a buyer's account status to `Blocked`, **When** that buyer searches or browses the marketplace, **Then** all of my product listings are hidden from that buyer entirely.
- **Given** I view my buyers list in Payment & Credit Settings, **When** the list loads, **Then** I can see the outstanding balance, unpaid invoice count, and oldest unpaid invoice date for each buyer.
- **Given** I have not configured custom default payment terms, **When** an order is placed with me, **Then** the platform default of `Net 30` applies, and any subsequent changes I make to credit limits apply prospectively only to future orders.

### US-075 [Delivery #79 | Source: CT-003 | Stage: Iteration 7]: Invoice Generation and Delivery — Priority: Must `(inferred)`
**As a** Wholesaler (or Seller), **I want** the platform to automatically generate a formatted invoice when an order is placed, **so that** my buyer receives an accurate invoice without manual effort.
*(Amended by Decision Q13: one invoice is generated per seller for a multi-seller checkout submission. Amended by Decision Q21: supports per-product VAT rates and optional buyer VAT numbers for non-VAT-registered Customers.)*

**Acceptance Criteria:**
- **Given** an order transitions to `PLACED` status (either directly at checkout per `US-086`/`US-144` or upon Wholesaler Admin approval per `US-134`), **When** invoice generation triggers, **Then** one formatted invoice per seller is automatically generated containing a unique invoice number, invoice date, calculated due date, seller details (including seller VAT number), buyer details (including `buyerVatNumber` where registered), itemised line table with per-line VAT rates, subtotal, VAT amount, grand total, buyer order reference, payment instructions, and an initial status of `UNPAID` (or `PAID` for upfront-paid Guest/Buying Group orders).
- **Given** an invoice has been automatically generated for a `PLACED` order, **When** delivery executes, **Then** the invoice is emailed as a downloadable document to the buyer and made accessible in both the buyer's and seller's dashboards (or via the Guest tracking link per `US-144`).
- **Given** VAT is calculated on an invoice (`Q21`), **When** the line items and totals are computed, **Then** VAT is applied at each product's configured `vatRate` (defaulting to 23% for Ireland).
- **Given** an invoice has been issued, **When** the seller issues a credit note (`US-143`) against the invoice or records full payment (`US-076`), **Then** the credit note is recorded against the invoice, and upon full payment a remittance confirmation document is automatically generated and emailed to the buyer.

### US-076 [Delivery #84 | Source: CT-005 | Stage: Iteration 8]: Record Payment Against an Invoice — Priority: Must `(inferred)`
**As a** Wholesaler (or Seller), **I want** to manually record when payment has been received against an outstanding invoice, **so that** the invoice status is updated and both parties have an accurate record.

**Acceptance Criteria:**
- **Given** I am the issuing seller viewing an `UNPAID`, `PARTIALLY PAID`, or `OVERDUE` invoice, **When** I open the record-payment form, **Then** the form captures payment amount (capped at the remaining unpaid invoice balance), payment date (future dates rejected), payment method, optional payment reference, and optional notes.
- **Given** I record a payment equal to the full remaining balance of an invoice, **When** I save the payment record, **Then** the invoice status updates to `PAID`, the buyer's outstanding credit balance with me is reduced by that amount, and a payment receipt notification (and remittance confirmation per `US-075`) is sent to the buyer.
- **Given** I record a payment that is less than the full remaining balance of an invoice, **When** I save the payment record, **Then** the invoice status updates to `PARTIALLY PAID` showing the updated remaining balance, and the buyer is notified.
- **Given** one or more payments have been recorded against an invoice, **When** either the buyer or I view the invoice detail page, **Then** the full chronological payment history is visible.
- **Given** I recorded a payment against an invoice within the last 24 hours, **When** I choose to void that payment entry with a mandatory reason, **Then** the payment is voided, the invoice balance and status revert accordingly, and the void entry with its reason is permanently retained in the audit log.
- **Given** a user who is not the issuing seller (such as the buyer or another seller) views an invoice, **When** they access the invoice detail, **Then** they are prevented from recording or voiding payments against that invoice.

### US-077 [Delivery #85 | Source: CT-006 | Stage: Iteration 8]: Handle Overdue Invoices — Priority: Must `(inferred)`
**As a** Wholesaler (or Seller) and platform, **I want** invoices that pass their due date to be automatically flagged overdue with escalating notifications, **so that** outstanding payments are actively surfaced.

**Acceptance Criteria:**
- **Given** an invoice is in `UNPAID` or `PARTIALLY PAID` status and its linked order is not `DISPUTED` (`US-142` / `Q18`), **When** midnight on the invoice due date passes without full payment, **Then** the invoice status automatically transitions to `OVERDUE` and both the buyer and the issuing seller are notified via in-app and email notifications.
- **Given** an invoice remains in `OVERDUE` status for 7 days past its due date, **When** the 7-day escalation check runs, **Then** an escalation notification is sent to the seller suggesting they consider placing the buyer's credit account `On Hold` (`US-074`).
- **Given** an invoice remains in `OVERDUE` status for 30 days past its due date, **When** the 30-day escalation check runs, **Then** the buyer's account is automatically flagged as `At Risk` in the seller's buyer list.
- **Given** an `OVERDUE` invoice belongs to a buyer flagged as `At Risk`, **When** full payment is recorded against all overdue invoices for that buyer (`US-076`), **Then** the `OVERDUE` flag is cleared on the invoice and the buyer's `At Risk` status automatically reverts.
- **Given** I am viewing my Seller Invoice Dashboard, **When** the dashboard renders, **Then** I can filter invoices by status (`UNPAID`, `PARTIALLY PAID`, `PAID`, `OVERDUE`, `VOID`) with live count badges shown for each status.

### US-078 [Delivery #86 | Source: CT-008 | Stage: Iteration 8]: Seller Manages Order Fulfilment — Priority: Must `(inferred)`
**As a** Wholesaler (or Seller), **I want** to update the fulfilment status of received orders and provide tracking to buyers, **so that** buyers are kept informed and I maintain an accurate dispatch record.

**Acceptance Criteria:**
- **Given** I have received a `PLACED` order, **When** I manage its fulfilment lifecycle, **Then** I can progress the order status sequentially through `PLACED`, `PROCESSING`, `DISPATCHED`, and `DELIVERED`.
- **Given** I transition an order to `PROCESSING`, **When** the status change is saved, **Then** the buyer is notified; and when I transition the order to `DISPATCHED`, I am prompted to enter a required estimated delivery date plus optional tracking reference and courier name, and the buyer is notified with those dispatch details.
- **Given** I transition an order to `DELIVERED`, **When** the status change is saved, **Then** the buyer is notified and a 14-day window opens during which the buyer can confirm receipt or raise a fulfilment dispute.
- **Given** an order is in `PLACED` or `PROCESSING` status (prior to `DISPATCHED`), **When** I cancel the order with a mandatory cancellation reason, **Then** the order transitions to `CANCELLED`, the associated invoice is marked `VOID`, and all reserved inventory (`quantityReserved`) for that order is released back to available stock.
- **Given** an order has already reached `DISPATCHED` or `DELIVERED` status, **When** I attempt to cancel the order, **Then** cancellation is blocked and I am instructed to arrange a return or credit note (`US-143`) instead.
- **Given** a buyer raises a dispute on a `DELIVERED` order within the 14-day window (`US-087`), **When** the dispute is submitted, **Then** the order transitions to `DISPUTED` status visible to both the buyer and me and enters the dispute resolution workflow (`US-142`).

### US-142 [Stage: Iteration 8 | Decision: Q18]: Resolve a Commercial Order Dispute — Priority: Must
**As a** commercial Seller or Buyer on a `DISPUTED` order, **I want** a clear resolution workflow (with Moderator escalation if deadlocked), **so that** disputed deliveries reach a binding outcome and associated invoices are settled or adjusted accurately.

**Acceptance Criteria:**
- **Given** a Buyer raises a dispute within 14 days of `DELIVERED` (`US-078`, `US-087`, `US-109`), **When** the order enters `DISPUTED` status, **Then** the Buyer must select a dispute reason (damaged, short delivery, wrong item, non-delivery) with supporting details, the Seller is notified, and automated `OVERDUE` escalation (`US-077`) on the linked invoice is paused until resolution.
- **Given** an order is in `DISPUTED` status, **When** the Seller proposes a resolution (full credit note, partial credit note, replacement dispatch, or dispute rejection with evidence), **Then** the Buyer is notified and can accept the resolution to close the dispute or escalate to a `Moderator`.
- **Given** the Buyer accepts a Seller resolution (or a `Moderator` adjudicates an escalated dispute), **When** the resolution is recorded, **Then** any directed credit note (`US-143`) is automatically issued against the invoice, the order transitions to `COMPLETE` (or `CANCELLED` on full credit), invoice overdue tracking resumes on any remaining unpaid balance, and commercial rating prompts (`US-088`) are unlocked.

### US-143 [Stage: Iteration 8]: Issue a Credit Note and Process Post-Dispatch Returns — Priority: Must
**As a** Seller (Wholesaler or Retailer), **I want** to issue a full or partial credit note against an issued invoice for returns, shortages, or dispute resolutions, **so that** VAT records, remaining invoice balances, and buyer credit usage remain legally accurate.

**Acceptance Criteria:**
- **Given** I am the issuing Seller viewing an `UNPAID`, `PARTIALLY PAID`, `OVERDUE`, or `PAID` invoice (`US-075`), **When** I issue a credit note specifying the credited line items or amount (capped at the invoice total minus prior credit notes) and a mandatory reason, **Then** a uniquely numbered Credit Note document with proportional VAT adjustment is generated, linked to the original invoice, and emailed to the Buyer.
- **Given** a credit note is issued against an unpaid or partially paid invoice, **When** it is saved, **Then** the invoice's `remainingBalance` and the Buyer's `creditUsed` (`US-074`) decrease by the credited amount; if `remainingBalance` reaches zero, the invoice status updates to `PAID` (or `CREDITED`/`VOID` for a full pre-payment credit).
- **Given** a credit note is issued against a `PAID` invoice (or exceeds the unpaid balance), **When** it is saved, **Then** the resulting credit balance is recorded on the Buyer's account ledger with that Seller for refund or offset against future invoices.

### US-079 [Delivery #90 | Source: US-D02 | Stage: Iteration 8]: Wholesaler Home Dashboard — Priority: Must `(inferred)`
**As a** Wholesaler with a completed business profile, **I want** an operational home dashboard surfacing pending orders, low-stock alerts, affiliation requests, and monthly sales awareness metrics, **so that** I can immediately act on bottlenecks and monitor commercial performance `(inferred)`.

**Acceptance Criteria:**
- **Given** I land on my active Wholesaler Home Dashboard, **When** the Pending Orders attention panel renders, **Then** it displays the true total count of pending orders in its header, lists up to the 5 oldest pending orders showing order number, buyer name, order total, and status, and provides a "View all" link.
- **Given** I am viewing my Wholesaler Home Dashboard, **When** the Low Stock Alerts attention panel renders, **Then** it displays the true total count of low-stock products in its header, lists up to the 5 most-depleted products showing current stock, threshold, and a direct link to edit inventory (`US-068`), and provides a "View all" link.
- **Given** I am viewing my Wholesaler Home Dashboard (with Salesperson affiliation requests enabled per SA-9 and `US-141`), **When** the Affiliation Requests attention panel renders, **Then** it displays the true total count of pending affiliation requests in its header and lists up to the 5 newest requests with inline Approve and Decline actions.
- **Given** I am viewing my Wholesaler Home Dashboard on a standard desktop viewport, **When** the attention zone renders, **Then** the three attention panels (Pending Orders, Low Stock Alerts, Affiliation Requests) sit side by side in three equal-width columns and are visible without vertical scrolling.
- **Given** I am viewing my Wholesaler Home Dashboard on a mobile viewport, **When** the attention zone renders, **Then** the three attention panels stack vertically in the exact order: Pending Orders, Low Stock Alerts, Affiliation Requests.
- **Given** I am viewing the awareness zone below the attention zone on my Wholesaler Home Dashboard, **When** the awareness widgets render, **Then** they display "Revenue This Month" with a month-over-month percentage indicator and "Top-selling products this month" (listing up to 5 products), while the third awareness widget slot remains reserved and unrendered.
- **Given** any of the three attention panels has zero active items `(inferred)`, **When** that panel renders, **Then** it displays a clear zero-count badge and calm empty-state copy within its column rather than collapsing the three-column layout `(inferred)`.

### US-149 [Stage: Iteration 9]: Publish and Manage Local News Feed Updates — Priority: Should
**As a** profile-complete Seller (Wholesaler or Retailer), **I want** to publish promotional updates, new-arrival notices, and local announcements to the Customer news feed (`US-099`), **so that** local and saved Customers stay informed about my offers.

**Acceptance Criteria:**
- **Given** I am a Seller with `profileComplete=true`, **When** I create a news feed post with a title, short body, optional linked `ProductListing`, target delivery region, and optional expiry date, **Then** the post appears in the Customer news feed (`US-099`) for Customers who have saved my business (`US-150`) or live in my target region.
- **Given** I have published a news feed post, **When** I edit or unpublish/delete the post (or its expiry date passes), **Then** the update or removal is reflected immediately in Customer news feeds.
- **Given** a Seller has `profileComplete=false` or is suspended (`US-139`), **When** they attempt to publish a news feed post, **Then** publishing is blocked and any previously published posts are hidden from Customers.

### US-080 [Delivery #104 | Source: GP-006 | Stage: Iteration 10]: Seller Receives and Responds to Group Purchase Request — Priority: Should `(inferred)`
**As a** Wholesaler or Retailer, **I want** to receive group purchase requests and submit a customised offer, **so that** I can win larger-volume orders by competing on price.

**Acceptance Criteria:**
- **Given** a buying group has transitioned to `NEGOTIATING` and targeted my seller account (`US-104` / `GP-005`), **When** I open my Group Requests dashboard, **Then** each request displays the target product or category, combined total quantity, target unit price, geographic scope, member count, response deadline, and my current inventory level.
- **Given** I choose to respond to an open group purchase request, **When** I complete and submit the offer form, **Then** the form captures my proposed unit price, minimum and maximum quantity, delivery timeline, offer expiry date, and optional notes.
- **Given** I submit a valid offer against a group purchase request, **When** the offer is saved, **Then** all members of the buying group receive a notification and my offer appears in the group's side-by-side offer comparison view (`US-107` / `GP-007`).
- **Given** I have already submitted an offer to a buying group and the group's voting deadline has not yet passed, **When** I revise and resubmit my offer, **Then** the updated offer replaces my prior terms and the buying group is notified of the revision.
- **Given** I do not wish to bid on a group purchase request in my queue, **When** I decline the request with an optional reason, **Then** the request is removed from my active queue.

---

### User Type: Retailer (Buyer & Seller)

### US-081 [Delivery #69 | Source: CD-006 | Stage: Iteration 6]: Search the Product Catalogue — Priority: Must `(inferred)`
**As a** Retailer (or any user searching the marketplace), **I want** to search the product catalogue using keywords, **so that** I can quickly find relevant products.

**Acceptance Criteria:**
- **Given** I enter a keyword query into the catalogue search bar, **When** the search executes, **Then** it matches across product name, description, brand, tags, and category name for active listings from profile-complete sellers (`US-072`).
- **Given** matching products are found, **When** the search results render, **Then** each result card displays the primary thumbnail, product name, seller name/type/rating, role-appropriate unit price (`US-064`), minimum order quantity (MOQ), and stock status badge.
- **Given** my keyword search matches zero products, **When** the results page renders, **Then** a helpful no-results state is shown offering category and browse suggestions.
- **Given** matching products include items that are currently Out of Stock, **When** the results render for a Customer, **Then** Out of Stock listings are excluded; whereas when the results render for a Retailer or Wholesaler, Out of Stock listings are included and clearly labelled as Out of Stock.
- **Given** search results are displayed, **When** I view or change the sort order, **Then** results sort by relevance by default and can be re-sorted by price, seller rating, or newest listed.

### US-082 [Delivery #70 | Source: CD-007 | Stage: Iteration 6]: Filter Search Results — Priority: Must `(inferred)`
**As a** Retailer (or buyer in any role), **I want** to apply filters to my search results, **so that** I can narrow results to products matching my purchasing criteria.
*(Includes `US-014` amendment criteria AC-014-7 through AC-014-9.)*

**Acceptance Criteria:**
- **Given** I am viewing a search or category results page, **When** the page first loads (AC-014-7), **Then** the filter sidebar is collapsed and not visible by default.
- **Given** the filter sidebar is collapsed, **When** I click the filter toggle control (AC-014-8), **Then** the sidebar expands displaying all available filter options—seller type, price range (shown first), maximum MOQ, minimum seller rating, category, stock availability, and delivery region (`US-148`)—and clicking the toggle again (AC-014-9) collapses the sidebar.
- **Given** I select two or more filters in the filter panel, **When** the filters are applied, **Then** all active filters combine simultaneously using `AND` logic.
- **Given** one or more filters are active, **When** the results header renders, **Then** active filters are displayed as individual removable tags so that any single filter can be cleared independently.
- **Given** I apply a price range filter, **When** products are evaluated against the range, **Then** the filter compares strictly against the unit price applicable to my currently active role (`US-064`).
- **Given** multiple filters are currently active, **When** I select "Clear all filters", **Then** all filters are removed and the full unfiltered result set is restored.

### US-083 [Delivery #71 | Source: CD-008 | Stage: Iteration 6]: Browse Products by Category — Priority: Must `(inferred)`
**As a** Retailer (or any user), **I want** to browse products through a hierarchical category structure, **so that** I can discover products without a specific search term.

**Acceptance Criteria:**
- **Given** I open the category navigation view, **When** the top-level categories render, **Then** each top-level category is displayed along with its count of active, discoverable products.
- **Given** I select a top-level category, **When** the category page loads, **Then** it displays its child subcategories alongside a paginated listing of active products within that category hierarchy.
- **Given** I have navigated into a category or subcategory, **When** the page header renders, **Then** a breadcrumb navigation trail shows my current position in the hierarchy and allows one-click navigation to any parent level.
- **Given** I am viewing a category results page, **When** I open and apply filters, **Then** the category page supports the exact same filter controls and behaviour as keyword search results (`US-082`).
- **Given** I navigate to a category that currently has zero active products, **When** the page loads, **Then** a helpful empty-category message is displayed with links to related or parent categories.

### US-084 [Delivery #72 | Source: CD-009 | Stage: Iteration 6]: View a Product Detail Page — Priority: Must `(inferred)`
**As a** Retailer (or any user), **I want** to view a dedicated product detail page with full information, **so that** I can make an informed decision about purchasing or joining a group buy.
*(Includes `US-016` amendment criteria AC-016-7 through AC-016-11.)*

**Acceptance Criteria:**
- **Given** I navigate to a product detail page on a standard desktop viewport (AC-016-7, AC-016-8), **When** the page body renders, **Then** the product image gallery is the first element visible at the top, and directly below it—visible without scrolling—are displayed in exact order: product name, full description, seller-highlighted key attributes, current role-appropriate price or pricing tiers, stock status, and the primary action button (`Add to Cart`).
- **Given** I scroll below the primary above-the-fold content area on the product detail page (AC-016-11), **When** the lower section comes into view, **Then** the full detailed product specifications are revealed.
- **Given** I am viewing a Wholesaler product detail page while my active role is Retailer or Wholesaler, **When** the pricing section renders, **Then** I see the complete volume pricing tier table configured for my active role; whereas if my active role is Customer, I see only the unit price applicable to my currently selected quantity.
- **Given** the product is `IN_STOCK` (or `LOW_STOCK`), **When** the action controls render, **Then** `Add to Cart` and `Join/Start Group Purchase` actions are enabled; whereas if the product is `OUT_OF_STOCK`, `Add to Cart` is disabled and a `Notify me when available` action (`US-151`) is shown.
- **Given** my active role is Salesperson and the product belongs to a Wholesaler I am affiliated with, **When** I view the product detail page, **Then** a `Propose to Retailer` / `Share with Retailer` action (`US-116` / `SE-007`) is displayed.
- **Given** I am viewing a product detail page (AC-016-9, AC-016-10), **When** I click the seller's name link, **Then** a popover opens in-place displaying the seller's name, aggregate rating, date joined, a `Save Retailer` action for Customers (`US-150`), and a link to their full seller profile while keeping me on the product detail page; and when I close the popover (by clicking outside or clicking close), the popover dismisses with no loss of scroll position.

### US-151 [Stage: Iteration 6]: Register for Out-of-Stock Product Alerts — Priority: Should
**As a** commercial Buyer viewing an `OUT_OF_STOCK` product detail page (`US-084`), **I want** to register for a one-time restock alert, **so that** I am notified automatically when the seller replenishes inventory (`US-065`).

**Acceptance Criteria:**
- **Given** I am signed in and viewing an `OUT_OF_STOCK` product (`US-084`), **When** I click `Notify me when available`, **Then** my restock subscription is recorded and the button updates to `Alert set (Cancel)`.
- **Given** one or more buyers have active restock alerts on an `OUT_OF_STOCK` product, **When** the Seller updates `quantityAvailable` above zero so `stockStatus` leaves `OUT_OF_STOCK` (`US-065`, `US-068`), **Then** subscribed buyers receive a one-time in-app alert (and email if enabled per `US-037`) linking to the product detail page, and their one-time subscription is cleared.
- **Given** I have registered for a restock alert, **When** I click `Cancel` before restock occurs, **Then** my subscription is removed and no alert is sent.

### US-085 [Delivery #76 | Source: CT-001 | Stage: Iteration 7]: Add Products to Cart — Priority: Must `(inferred)`
**As a** Retailer (or Wholesaler, Salesperson, or Customer acting as a buyer), **I want** to add products to a cart and review my selections before ordering, **so that** I can consolidate items before committing.
*(Amended by Decision Q13: a single cart and checkout may span multiple sellers, grouped by seller with a subtotal for each.)*

**Acceptance Criteria:**
- **Given** I am on a product detail page (`US-084`), **When** I enter a quantity meeting or exceeding the product's minimum order quantity (MOQ) and click `Add to Cart`, **Then** the item is added to my active role's cart; whereas if I enter a quantity below the MOQ, the action is rejected with an inline error.
- **Given** I have added products from one or more sellers to my cart, **When** I view my cart, **Then** items are grouped by seller and each line item displays product details, an editable quantity field, my role-appropriate unit price (automatically recalculating volume tier discounts as quantity changes), line total, per-seller subtotal, and that seller's configured payment terms (`US-074`).
- **Given** my cart contains items from multiple sellers (Decision Q13), **When** I proceed to checkout, **Then** the cart supports multi-seller checkout in a single submission rather than restricting me to one seller at a time.
- **Given** an item already in my cart subsequently goes Out of Stock or is deactivated/delisted by the seller, **When** I view my cart, **Then** the affected line item is visually flagged with an inline marker (`US-050`) and excluded from the payable cart subtotals.

### US-086 [Delivery #78 | Source: CT-002 | Stage: Iteration 7]: Place an Order via Invoice Checkout — Priority: Must `(inferred)`
**As a** Retailer (or buyer in any role), **I want** to confirm my order details, delivery address, and payment terms through a checkout process, **so that** a formal order is placed and an invoice is triggered.
*(Amended by Decisions Q8, Q12, Q13, Q15, Q22 and the `US-026` amendment criteria AC-026-12 through AC-026-16.)*

**Acceptance Criteria:**
- **Given** I navigate to checkout from my cart, **When** the checkout screen renders, **Then** it displays an itemised summary grouped by seller (with per-seller subheading, per-seller subtotal, and per-seller shipping per `US-148` plus a single grand total per AC-026-14), my pre-filled editable delivery address (or inline capture trigger per `US-004`), an optional requested delivery date, each seller's payment terms with calculated invoice due date (or upfront payment for Guest Buyers per `US-144`), and an optional buyer order reference.
- **Given** my cart contains zero actionable items (AC-026-13), **When** the cart or checkout view renders, **Then** the `Place Order` button is rendered in a disabled state and cannot be triggered.
- **Given** a cart item's current unit price at checkout differs from the price at which it was originally added to the cart (AC-026-12), **When** the cart or checkout renders, **Then** a durable inline price-change indicator is displayed directly beneath the affected line item showing the new unit price, persisting until I place the order or modify the cart.
- **Given** all items are in stock, deliverable to my address (`US-148`), and within my available credit limits for each seller, **When** I click `Place Order` (Decision Q13, Q8, Q12), **Then** one `PLACED` order is created per seller (never held for admin approval unless placed via the registered Location/Customer direct channel in `US-126`/`US-127`), inventory (`quantityReserved`) is reserved for each item, each seller is notified, and one invoice per seller is automatically generated (`US-075`).
- **Given** my order total for any seller in the checkout submission exceeds my available credit limit with that seller (`US-074`), **When** I attempt to place the order (Decision Q13 `(inferred)`), **Then** the entire submission is blocked with a specific error naming the seller whose credit limit was exceeded and no orders are created.
- **Given** my cart contains a product that has been delisted by its seller (AC-026-15), **When** I attempt to press `Place Order`, **Then** the submission is rejected with a blocking modal naming the delisted product, communicating its permanent unavailability, and offering a recovery action that returns me to the cart with the delisted item removed.
- **Given** any line item in my cart has a requested quantity exceeding the seller's currently available stock (AC-026-16 / BR-026-005), **When** I attempt to press `Place Order`, **Then** no orders or invoices are created (all-or-nothing), and a blocking modal names the product, requested quantity, and available quantity with a recovery action that returns me to the cart with that line item's quantity reduced to the available amount rather than removed.
- **Given** an order is facilitated by a Salesperson on behalf of a Retailer, **When** the order is placed, **Then** the order and invoice are recorded under the Retailer's account with the Salesperson recorded as the facilitator.

### US-087 [Delivery #80 | Source: CT-007 | Stage: Iteration 7]: View Order History and Status — Priority: Must `(inferred)`
**As a** Retailer (acting as buyer or seller, or any buyer/seller role), **I want** to view a complete history of all orders placed or received with current status and invoice access, **so that** I can track fulfilment and manage outstanding payments.

**Acceptance Criteria:**
- **Given** I navigate to `My Orders` as a buyer, **When** the page loads, **Then** it displays a paginated list (25 orders per page) showing each order's ID, order date, seller name, total value, order fulfilment status, invoice status, and a direct invoice download link.
- **Given** I open the order detail view for one of my orders, **When** the detail page loads, **Then** it displays the full itemised line summary, delivery details, fulfilment timeline, invoice and payment history, and—if the order is in `DELIVERED` status and within 14 days of delivery—an active `Raise a Dispute` action (`US-142`).
- **Given** I navigate to `Orders Received` as a seller, **When** the page loads, **Then** it lists all received orders showing buyer name, order total, fulfilment status, invoice status, and days until due (or days overdue).
- **Given** I am viewing either `My Orders` or `Orders Received`, **When** I apply search or filter controls, **Then** I can filter the list by date range, counterparty (buyer or seller) name, order status, and invoice status.
- **Given** an order has been cancelled prior to dispatch (`US-078`), **When** I view that order in history or detail, **Then** it displays the `CANCELLED` order status, the mandatory cancellation reason, and a `VOID` invoice status.

### US-088 [Delivery #87 | Source: CT-009 | Stage: Iteration 8]: Rate a Completed Transaction — Priority: Should `(inferred)`
**As a** Retailer (or any commercial buyer or seller following a completed order), **I want** to leave a rating and brief review of my counterpart, **so that** trust signals accumulate for future participants.
*(Per Decision Q4: commerce ratings stay anonymous and are shown separately from named sharing reviews (`US-019`) on the same profile.)*

**Acceptance Criteria:**
- **Given** a commercial order has reached `Complete` status (receipt confirmed, 14-day post-delivery dispute window elapsed without dispute, or dispute resolved per `US-142`), **When** completion is recorded, **Then** a rating prompt is sent to both the buyer and the seller.
- **Given** I open the rating form for a completed commercial order within 30 days of completion, **When** the form renders, **Then** it requires a 1-to-5 star rating and accepts an optional text review (up to 500 characters) and optional category tags.
- **Given** I submit a rating and review for a commercial transaction (Decision Q4), **When** the rating is published, **Then** it contributes to the counterpart's public aggregate commercial star score and is attributed only by my role and transaction month—never revealing my personal or business name—and is displayed in a separate commercial ratings section distinct from named community sharing reviews (`US-019`).
- **Given** I have already submitted a rating for a specific completed order, **When** I attempt to submit a second rating for the same order, **Then** the duplicate rating submission is blocked.
- **Given** 30 days have passed since an order completed without my submitting a rating, **When** I view the rating prompt, **Then** the prompt has expired and can no longer be submitted; and if a published review is reported by a user, it is flagged for Moderator review (`US-043`).

### US-089 [Delivery #88 | Source: CA-029 | Stage: Iteration 8]: Cart Expiry Reactivation — Priority: Should `(inferred)`
**As a** Retailer (or buyer in any role), **I want** to reactivate an expired cart, **so that** I can resume a purchase I started earlier without losing my selections, while being made aware of any price or availability changes.

**Acceptance Criteria:**
- **Given** my cart has reached its `expiresAt` timestamp (default 7 days of inactivity per `Q24`) and transitioned to `EXPIRED` state (within the 30-day `hardExpiryAt` window per `Q24`), **When** I interact with the expired cart, **Then** I am offered a one-click reactivation option which returns the cart status to `ACTIVE` with a fresh `expiresAt` timestamp and retains my line items.
- **Given** I trigger cart reactivation, **When** the reactivation process executes, **Then** every line item in the cart is re-validated against current unit price, current stock availability, and product-level constraints (such as MOQ or delisting).
- **Given** the reactivation re-check detects one or more changes across my line items, **When** reactivation completes, **Then** a blocking modal (`US-050`) is presented summarising all detected changes grouped by type (price changes, stock changes, delistings) that I must acknowledge before proceeding into the cart.
- **Given** the reactivation re-check detects zero changes to prices, stock, or listing status, **When** reactivation completes, **Then** I am taken directly into my reactivated `ACTIVE` cart in its standard state with no modal or toast interruption.
- **Given** my cart has remained `EXPIRED` beyond the 30-day `hardExpiryAt` window, **When** I attempt to reactivate it, **Then** reactivation is refused and I am offered a one-click option to clone the items into a brand-new cart instead (`US-090`).

### US-090 [Delivery #89 | Source: CA-030 | Stage: Iteration 8]: Resume from a Converted Cart — Priority: Should `(inferred)`
**As a** Retailer (or buyer in any role), **I want** to easily start a new order based on a previously checked-out cart, **so that** I can reorder familiar items without rebuilding the cart from scratch.

**Acceptance Criteria:**
- **Given** a prior cart of mine is in `CONVERTED` state (having already been checked out into an order), **When** I interact with that converted cart, **Then** a modal asks whether I would like to start a new order by cloning the items from the prior cart.
- **Given** I confirm the prompt to start a new order from the converted cart, **When** the clone operation runs, **Then** a new `ACTIVE` cart is created, each line item from the source cart is copied subject to current availability and current role-appropriate pricing, and I am navigated into the new cart for review.
- **Given** the source `CONVERTED` cart contained one or more items that are now delisted or have insufficient available stock, **When** the clone operation completes, **Then** the new `ACTIVE` cart includes only still-available items (with quantities reduced to available stock where necessary) and a modal or banner informs me of the excluded or reduced items.
- **Given** the start-new-order modal is displayed on a `CONVERTED` cart, **When** I decline or dismiss the offer, **Then** the modal closes and I am routed to a clean, non-disruptive surface (such as `My Orders`) rather than left stranded on the converted cart.
- **Given** a clone operation from a `CONVERTED` cart completes, **When** I inspect my order history, **Then** the original `CONVERTED` cart and all Orders/Invoices generated from it remain completely unchanged (the clone operation is strictly read-only against the source).

### US-091 [Delivery #91 | Source: US-D03 | Stage: Iteration 8]: Retailer Home Dashboard — Priority: Must `(inferred)`
**As a** Retailer, **I want** a state-adaptive home dashboard that prioritises urgent pending actions (such as Salesperson meeting requests) or in-transit orders at the top and surfaces Suggested Wholesalers below, **so that** I can handle time-sensitive tasks immediately and discover new wholesale suppliers `(inferred)`.

**Acceptance Criteria:**
- **Given** I land on my Retailer Home Dashboard, **When** incoming Salesperson meeting requests (`US-092`) or other pending retailer action items exist, **Then** they feed directly into the state-adaptive top zone rather than rendering in a separate standalone meeting widget.
- **Given** I have one or more pending action items, **When** the state-adaptive top zone renders, **Then** it displays the single highest-priority pending action item inline together with a `+N more pending` affordance to view the rest.
- **Given** I have zero pending action items but have one or more wholesale orders currently in transit (`DISPATCHED`), **When** the state-adaptive top zone renders, **Then** it tracks and displays the most recent in-transit order with direct click-through to the order detail (`US-087`).
- **Given** I have neither pending action items nor orders in transit, **When** the Retailer Home Dashboard renders, **Then** the top zone displays a concise welcome message and the discovery zone below becomes the primary visual focus.
- **Given** the Retailer Home Dashboard renders in any state, **When** the discovery zone loads below the top zone, **Then** it displays the Suggested Wholesalers surface (including only profile-complete Wholesalers per `US-072`).
- **Given** I view the left navigation rail on my Retailer Home Dashboard, **When** the rail renders, **Then** it contains the 4 operational entries `Browse`, `My Orders`, `Meetings`, and `My Catalogue`, with no `Cart` entry in the rail (`US-061`).

### US-092 [Delivery #112 | Source: SE-002 | Stage: Iteration 12]: Retailer Responds to a Meeting Request — Priority: Should `(inferred)`
**As a** Retailer, **I want** to accept, decline, or propose an alternative time for Salesperson meeting requests, **so that** I maintain control over my schedule.

**Acceptance Criteria:**
- **Given** one or more Salespeople have sent me meeting requests (`US-112` / `SE-001`), **When** I open my Meeting Requests dashboard, **Then** all `PENDING` requests are listed showing the Salesperson's name, the represented Wholesaler's name, proposed date/time and duration, location type, agenda summary, and up to 3 referenced product thumbnails.
- **Given** I am reviewing a `PENDING` meeting request, **When** I accept the request, **Then** the meeting status transitions to `CONFIRMED`, the Salesperson is notified, and the meeting is added to my Retailer calendar.
- **Given** I am reviewing a `PENDING` meeting request, **When** I decline the request with an optional reason, **Then** the meeting status transitions to `DECLINED` and the Salesperson is notified along with any reason provided.
- **Given** I want to meet with the Salesperson but cannot make the proposed time, **When** I propose an alternative date/time, **Then** the request transitions to `RESCHEDULING` with a counter-proposal sent to the Salesperson, up to a maximum of 3 rescheduling rounds before automatic expiry.
- **Given** a meeting request remains in `PENDING` status without a response from me for 7 days, **When** the 7-day window elapses, **Then** the request automatically expires (`EXPIRED`) and both the Salesperson and I are notified.

### US-152 [Stage: Iteration 12]: View and Respond to Salesperson Product Outreach Messages — Priority: Should
**As a** Retailer, **I want** an inbox for structured product proposals shared by Salespeople (`US-116`), **so that** I can review proposed items, reply directly, or convert a proposal into a meeting or cart item.

**Acceptance Criteria:**
- **Given** an affiliated Salesperson uses `Share with Retailer` / `Propose to Retailer` (`US-116`), **When** the outreach message is delivered, **Then** I receive an in-app alert (`US-008`) and the message appears in my Retailer outreach inbox displaying the Salesperson's name, represented Wholesaler, optional note, and clickable product card(s).
- **Given** I open a received outreach message, **When** I reply, dismiss, or click a referenced product card, **Then** my reply notifies the Salesperson within the thread, or clicking the product card navigates directly to the product detail page (`US-084`) showing my Retailer-tier pricing.
- **Given** the sending Salesperson's affiliation with that Wholesaler is subsequently terminated (`US-141`), **When** I view the existing outreach thread, **Then** the historical thread becomes read-only and indicates the Salesperson no longer represents that Wholesaler.

### US-093 [Delivery #94 | Source: US-NEW-001 | Stage: Iteration 9]: Homepage Frequent Categories for Returning Buyers — Priority: Should `(inferred)`
**As a** returning buyer (Retailer or Customer), **I want** my most-visited categories surfaced first on the homepage, **so that** I can re-enter familiar territory without navigating the full category tree.

**Acceptance Criteria:**
- **Given** I am a returning buyer with prior purchase or category browsing history, **When** the marketplace homepage loads after login, **Then** up to 5 of my most frequently visited categories are displayed prominently as the primary category section of the page.
- **Given** I am a first-time buyer with no prior browsing or purchase history, **When** the marketplace homepage loads, **Then** no frequent-categories section is rendered and the standard full category browser is promoted to the primary position.
- **Given** I am a returning buyer who has visited fewer than 5 distinct categories (for example, only 2 categories), **When** the frequent-categories section renders, **Then** only the 2 categories I have actually visited are shown and no placeholder or empty slots are rendered.

### US-094 [Delivery #95 | Source: US-NEW-002 | Stage: Iteration 9]: In-place Subcategory Drill-down on Homepage — Priority: Should `(inferred)`
**As a** buyer (Retailer or Customer), **I want** to drill into subcategories without leaving the homepage, **so that** I can navigate the category hierarchy and reach a results page in the fewest possible steps.

**Acceptance Criteria:**
- **Given** I am viewing the category browser on the homepage, **When** I click a top-level category that contains child subcategories, **Then** the category list is replaced in-place with the subcategories of that parent category, and the first item in the list is a back-navigation link labelled with the parent category name.
- **Given** I have drilled into a subcategory list in-place on the homepage, **When** I click the parent category navigation item at the top of the list, **Then** the list returns in-place to the previous parent level.
- **Given** I am viewing the category browser on the homepage, **When** I click a category or subcategory that has no child subcategories, **Then** I am navigated directly to the product results page for that category (`US-083`).

### US-095 [Delivery #96 | Source: US-NEW-003 | Stage: Iteration 9]: Grid / List View Toggle on Results Page — Priority: Should `(inferred)`
**As a** buyer (Retailer or Customer), **I want** to toggle between grid and list views on the results page, **so that** I can choose the presentation that suits how I browse.

**Acceptance Criteria:**
- **Given** I navigate to a category or search results page, **When** the page first loads, **Then** product results are displayed in a multi-column grid layout by default.
- **Given** I am viewing product results in the grid layout, **When** I click the list view toggle control, **Then** the results are redrawn in a single-column horizontal list layout without losing my active filters or page position.
- **Given** I have toggled the results page to list view, **When** I click the grid view toggle control, **Then** the results return to the default grid layout.

### US-096 [Delivery #97 | Source: US-NEW-004 | Stage: Iteration 9]: Top N Parent Categories with See-All Expansion — Priority: Should `(inferred)`
**As a** buyer (Retailer or Customer) browsing inventory, **I want** the most relevant parent categories surfaced first in the results sidebar with the option to expand to the full list, **so that** I can scan available categories quickly without being overwhelmed when the catalogue is large.
*(Includes `US-014` amendment criteria AC-014-10 and AC-014-11.)*

**Acceptance Criteria:**
- **Given** I am viewing the expanded filter sidebar on a results page (AC-014-10), **When** the Categories section renders, **Then** only the Top N parent categories (ranked by global popularity, not personalised; default Top 5 per `BR-NEW-005` / `Q24`) are displayed by default alongside a section-level "See all categories" toggle.
- **Given** the Categories section is showing the Top N parent categories, **When** I click "See all categories", **Then** the full untruncated category list expands inline within the sidebar without opening any modal, overlay, or separate page.
- **Given** I have expanded the full category list in the sidebar, **When** I select the collapse control, **Then** the section returns to displaying only the Top N parent categories.
- **Given** I am viewing either the Top N list or the expanded full category list in the sidebar, **When** I click a parent category, **Then** its subcategories are revealed inline using the in-place drill-down behaviour (`US-094`).
- **Given** I have drilled into a parent category's subcategories in the sidebar, **When** the sidebar renders in the drilled-down state, **Then** the parent-level slot budget remains fixed and does not rebalance for the duration of that drill-down session.
- **Given** either the Categories section or the Retailers section (`US-097`) has a full list shorter than its baseline Top N slot count (AC-014-11), **When** the sidebar renders, **Then** the other section's visible default item count may expand dynamically up to the combined cap (default 10 per `BR-NEW-005` / `Q24`).

### US-097 [Delivery #98 | Source: US-NEW-005 | Stage: Iteration 9]: Retailer List with Previously-Used Pinned to Top — Priority: Should `(inferred)`
**As a** returning buyer (Customer or Retailer), **I want** my previously-used sellers/retailers surfaced at the top of the seller filter, **so that** I can quickly select the counterparties I trust without scanning the full list.
*(Includes `US-014` amendment criteria AC-014-10 and AC-014-11.)*

**Acceptance Criteria:**
- **Given** I am a returning buyer who has placed at least one previous order, **When** I view the Retailers/Sellers section of the results filter sidebar, **Then** sellers I have previously ordered from are pinned at the top of the list, separated from the remaining sellers by a subtle visual divider.
- **Given** my previously-used sellers are pinned above the divider, **When** I view the sellers listed below the divider, **Then** the remaining sellers are ordered alphabetically.
- **Given** I am a first-time buyer with no prior order history, **When** I view the Retailers/Sellers section of the sidebar, **Then** a single alphabetical list is displayed with no pinned section and no visual divider.
- **Given** the Retailers/Sellers section renders in the sidebar (AC-014-10), **When** it loads by default, **Then** only the Top N entries (default 5 per `Q24`) are displayed alongside a "See all retailers" toggle that expands the full list inline within the sidebar.
- **Given** I interact with any entry in the Retailers/Sellers filter section, **When** I select or deselect entries, **Then** standard multi-select checkbox filter behaviour (`US-082`) is preserved.
- **Given** I am a returning buyer whose count of previously-used sellers is smaller than the Top N baseline slot budget, **When** the section renders in its collapsed Top N state, **Then** all of my previously-used sellers are shown first above the divider, followed by alphabetical sellers below the divider up to the remaining Top N slot budget (and dynamic slot sharing up to the combined cap of 10 per AC-014-11 / `Q24`).

---

### User Type: Customer (Individual Buyer / Group Initiator & Member)

### US-098 [Delivery #92 | Source: US-CX01 | Stage: Iteration 9]: Customer Dashboard — Priority: Should `(inferred)`
**As a** registered Customer, **I want** to see a personalised home dashboard when I log in, **so that** I can quickly orient myself and begin shopping without navigating from scratch.
*(Amended by Decision Q14: the two-column arrangement is superseded by the `US-100` / `US-D05` page structure; this story's content sits beneath the `US-100` state-adaptive top zone.)*

**Acceptance Criteria:**
- **Given** I am a registered Customer with an email-confirmed account, **When** I authenticate and land on my Customer dashboard, **Then** beneath the state-adaptive top zone (`US-100`) I am presented with a personalised greeting, a prominent search bar, a "Browse by category" chip row, a news feed section (`US-099`), and a tabbed picks-and-saved-retailers panel (`US-150`).
- **Given** I have no previous orders and no active cart, **When** my Customer dashboard loads, **Then** the order history access point displays "No orders yet — start shopping" with a browse call-to-action, and the top-chrome cart icon displays a zero count badge.
- **Given** I have no purchase history and no personalisation data, **When** my Customer dashboard loads, **Then** the Picks tab displays popular products in my region as a fallback rather than a blank state.
- **Given** I am on my Customer dashboard, **When** I view the category chip row, **Then** the row is labelled "Browse by category" and each category chip displays a directional arrow.

### US-099 [Delivery #93 | Source: US-CX04 | Stage: Iteration 9]: News Feed — Priority: Should `(inferred)`
**As a** registered Customer, **I want** to see a news feed from local wholesalers and retailers on my dashboard, **so that** I can stay informed about deals, promotions, and new products relevant to me.
*(Amended by Decision Q14: the news feed sits beneath the `US-100` / `US-D05` top zone; populated by `US-149` and `US-150`.)*

**Acceptance Criteria:**
- **Given** I am on my Customer dashboard, **When** the page loads, **Then** a news feed section is visible below the category chips (beneath the `US-100` top zone), separated from the search zone by a clear visual gap and a labelled section header.
- **Given** I am viewing the news feed and it contains more items than fit within its fixed-height container, **When** I scroll inside the news feed container, **Then** the feed scrolls vertically on its own without scrolling or shifting any other element on the page.
- **Given** I want to read the complete news feed, **When** I select "View all" on the news feed header, **Then** I am navigated to a dedicated full-page news feed view.
- **Given** I have no saved retailers and no regional news items are available for my area, **When** the news feed section loads, **Then** a clear empty-state message is displayed.

### US-150 [Stage: Iteration 9]: Save and Manage Preferred Retailers — Priority: Should
**As a** Customer, **I want** to save and unsave Retailers and Wholesalers I buy from or like, **so that** their updates appear in my news feed (`US-099`) and I can return to them from my dashboard (`US-098`).

**Acceptance Criteria:**
- **Given** I am viewing a Seller's profile or seller popover on a product detail page (`US-084`), **When** I click `Save Retailer`, **Then** the Seller is added to my Saved Retailers list on my Customer Dashboard (`US-098`) and their posts (`US-149`) are prioritised in my news feed (`US-099`).
- **Given** I have saved one or more Sellers, **When** I click `Unsave` from my dashboard or the Seller's profile, **Then** the Seller is immediately removed from my Saved Retailers list.

### US-100 [Delivery #99 | Source: US-D05 | Stage: Iteration 9]: Customer Home Dashboard — Priority: Must `(inferred)`
**As a** Customer, **I want** a state-adaptive home dashboard that surfaces urgent buying-group actions or in-transit orders in its top zone and highlights Suggested Buying Groups below, **so that** I never miss a group commitment deadline and can easily discover active group buys `(inferred)`.

**Acceptance Criteria:**
- **Given** I land on my Customer Home Dashboard and have one or more pending action items (such as a buying group requiring my commitment confirmation, vote, or payment), **When** the state-adaptive top zone renders, **Then** it displays the single highest-priority pending action item inline together with a `+N more pending` affordance.
- **Given** I have zero pending action items but have one or more orders currently in transit (`DISPATCHED`), **When** the state-adaptive top zone renders, **Then** it tracks and displays the most recent in-transit order with direct click-through to the order detail.
- **Given** I have neither pending action items nor orders in transit, **When** the Customer Home Dashboard loads, **Then** the top zone displays a welcome message and the discovery zone becomes the primary visual focus.
- **Given** the Customer Home Dashboard renders in any state, **When** the discovery zone loads below the top zone, **Then** Suggested Buying Groups (`US-106`) is retained as the dominant discovery placement alongside the Customer Dashboard discovery elements (`US-098`, `US-099`).
- **Given** I view the left navigation rail on my Customer Home Dashboard, **When** the rail renders, **Then** it contains the 4 operational entries `Browse`, `Buying Groups`, `My Orders`, and `Local Sharing`, with no `Cart` entry in the rail (`US-061`).

### US-101 [Delivery #100 | Source: GP-001 | Stage: Iteration 10]: Initiate a Buying Group — Priority: Should `(inferred)`
**As a** Customer, **I want** to initiate a buying group around a product category or specific product, **so that** I can recruit buyers and access wholesale pricing collectively.

**Acceptance Criteria:**
- **Given** I am an authenticated Customer opening the create-buying-group form, **When** I complete the form, **Then** it requires a group name, focus (specific product or product category), target member size (minimum 2), geographic scope, and recruitment deadline (minimum 3 days, maximum 90 days).
- **Given** I submit valid buying group creation details, **When** the group is saved, **Then** the buying group is created in `FORMING` status and generates a unique shareable invitation link.
- **Given** I have initiated a category-focused buying group that is in `FORMING` status, **When** members join and view the group, **Then** members can indicate their preferred specific products within that category during the `FORMING` stage.
- **Given** I enter a target member size below 2 or a deadline shorter than 3 days (or longer than 90 days), **When** I attempt to submit the group creation form, **Then** the submission is rejected with clear validation errors.

### US-102 [Delivery #101 | Source: GP-002 | Stage: Iteration 10]: Join an Existing Buying Group — Priority: Should `(inferred)`
**As a** Customer, **I want** to join a buying group via invitation link or platform discovery, **so that** I can participate without organising a group myself.

**Acceptance Criteria:**
- **Given** I follow a buying group invitation link or select a group from discovery, **When** the group landing view loads, **Then** the group's focus, target size, current member count, geographic scope, and deadline are displayed before I commit to joining.
- **Given** a buying group is in `FORMING` status and I am an authenticated Customer, **When** I confirm joining the group, **Then** I am added as a group member, the member count increments by one, I receive a confirmation notification, and I am granted access to the group's shared communication space (`US-103`).
- **Given** I am not signed in and I click an invitation link to join a buying group, **When** I attempt to join, **Then** I am redirected to the login page and automatically returned to the buying group join flow after authenticating.
- **Given** a buying group has already transitioned to `NEGOTIATING` or a later lifecycle status, **When** I attempt to join the group, **Then** joining is blocked and a message states that the group is no longer accepting new members.
- **Given** a buying group in `FORMING` status requires one additional member to reach its target size, **When** I join the group and the target size is met, **Then** the group atomically transitions from `FORMING` to `NEGOTIATING` status (`US-104`).

### US-103 [Delivery #102 | Source: GP-004 | Stage: Iteration 10]: Group Member Communication Space — Priority: Should `(inferred)`
**As a** Customer (buying group member), **I want** to access a shared communication space within my buying group, **so that** I can coordinate preferences and track progress.

**Acceptance Criteria:**
- **Given** I am a member of a buying group that is in `FORMING`, `NEGOTIATING`, or `COMMITTED` status, **When** I open the group page, **Then** the shared communication feed is visible and available for posting messages.
- **Given** messages are posted in the buying group communication feed, **When** any group member views a message, **Then** it displays only the poster's first name, member-since date, and message timestamp without exposing full personal account or contact details.
- **Given** I newly join a buying group that already has communication history, **When** I open the feed, **Then** I can read all prior messages, and messages posted by the group creator display a distinct `Group Organiser` label.
- **Given** key buying group lifecycle events occur (such as target size reached, seller offer received, or voting opened), **When** the event is recorded, **Then** the platform automatically posts a system event message into the group communication feed.
- **Given** a buying group transitions to `EXPIRED` or `FULFILLED` status, **When** group members view the communication space, **Then** the message feed is preserved in read-only mode and new posts are disabled.

### US-104 [Delivery #103 | Source: GP-005 | Stage: Iteration 10]: Submit Bulk Purchase Request to Sellers — Priority: Should `(inferred)`
**As a** Customer (buying group initiator or member, via platform-triggered workflow), **I want** a bulk purchase request submitted to relevant sellers when the group transitions from `FORMING` to `NEGOTIATING`, **so that** the group receives competitive offers simultaneously.

**Acceptance Criteria:**
- **Given** a buying group transitions from `FORMING` to `NEGOTIATING`, **When** the transition completes, **Then** the platform automatically dispatches a bulk purchase request to all eligible sellers containing the combined quantity, geographic scope, optional target price, and a 7-day seller response deadline.
- **Given** the buying group is focused on a specific product, **When** eligible sellers are selected for the bulk purchase request, **Then** the request targets the listing seller(s) of that product as well as other active sellers offering products in the same subcategory.
- **Given** the buying group is focused on a product category, **When** eligible sellers are selected for the bulk purchase request, **Then** the request targets all profile-complete sellers with active listings in that category.
- **Given** a buying group is still in `FORMING` status with at least 2 members but below its target size, **When** the group initiator chooses to trigger an early bulk purchase request, **Then** a warning regarding reduced negotiating power is displayed and, upon confirmation, the group transitions to `NEGOTIATING` and dispatches the bulk request.
- **Given** a bulk purchase request has been sent to eligible sellers, **When** the 7-day response deadline passes for any seller who has not responded, **Then** that seller is automatically marked `No Response`; and if zero seller offers were received overall, the group is prompted to extend the deadline, adjust the target price, or dissolve the group.

### US-105 [Delivery #105 | Source: GP-010 | Stage: Iteration 10]: Group Lifecycle Management — Priority: Should `(inferred)`
**As a** Customer (group initiator) and platform, **I want** groups failing to reach their target to expire automatically and initiators to be able to dissolve forming groups voluntarily, **so that** inactive groups do not persist indefinitely.

**Acceptance Criteria:**
- **Given** a buying group is in `FORMING` status, **When** its recruitment deadline passes without reaching its target size (or early trigger), **Then** the group automatically transitions to `EXPIRED` status, all group members are notified, and the shareable invitation link is deactivated.
- **Given** I am the initiator of a buying group currently in `FORMING` status, **When** I choose to voluntarily dissolve the group, **Then** the group transitions to `DISSOLVED` status and all current members are notified.
- **Given** a buying group has already transitioned to `NEGOTIATING` or a later status, **When** the group initiator attempts to unilaterally dissolve the group, **Then** self-service dissolution is blocked and the initiator is directed to contact platform support.
- **Given** a buying group has been in `EXPIRED` or `DISSOLVED` status for 30 days, **When** the 30-day retention window elapses, **Then** the group is automatically moved to archived state.
- **Given** a `FORMING` buying group expires and sends expiry notifications to its members, **When** the initiator or a member views the expiry notification, **Then** it includes a one-click action to start a new buying group pre-populated with the same settings.

### US-106 [Delivery #106 | Source: GP-003 | Stage: Iteration 11]: Platform-Suggested Group Matching — Priority: Should `(inferred)`
**As a** Customer, **I want** to receive platform suggestions for relevant buying groups, **so that** I can discover and join groups without needing a direct invitation link.

**Acceptance Criteria:**
- **Given** I have interacted with at least 3 products or categories and I browse or purchase in a category that has active `FORMING` buying groups, **When** my discovery or dashboard surface renders, **Then** up to 5 matching `FORMING` buying groups are suggested to me along with a plain-English match reason for each.
- **Given** multiple Customers share aligned product/category browsing interests in an area where no active `FORMING` buying group yet exists, **When** the matching engine evaluates my discovery surface, **Then** a one-click prompt is displayed inviting me to initiate a new buying group for that interest.
- **Given** a suggested buying group is displayed to me, **When** I dismiss the suggestion, **Then** that buying group is permanently excluded from my future group suggestions.
- **Given** I am a newly registered Customer who has interacted with fewer than 3 products or categories, **When** my discovery surfaces render, **Then** personalised group-matching suggestions are not displayed until I reach the 3-interaction threshold.
- **Given** a buying group is currently included in my active suggestions list, **When** that group transitions out of `FORMING` status (to `NEGOTIATING`, `EXPIRED`, or `DISSOLVED`), **Then** the suggestion is automatically removed from my suggestions list.

### US-107 [Delivery #107 | Source: GP-007 | Stage: Iteration 11]: Group Members Review and Vote on Seller Offers — Priority: Should `(inferred)`
**As a** Customer (buying group member in `NEGOTIATING` status), **I want** to review all seller offers and vote for my preferred option, **so that** the group collectively selects the best deal.

**Acceptance Criteria:**
- **Given** my buying group is in `NEGOTIATING` status and has received two or more seller offers (`US-080`), **When** I open the offer comparison view, **Then** a side-by-side comparison table displays each offer's seller name/rating, unit price, estimated individual cost, minimum/maximum quantity constraints, delivery timeline, and an indicator of whether it meets the group's target price.
- **Given** voting is open on multiple seller offers, **When** I cast or change my vote prior to the voting deadline, **Then** my vote is recorded and the group initiator can view the live vote tally.
- **Given** two or more seller offers are being voted on and the voting deadline is reached, **When** the tally is finalised, **Then** the offer with the highest number of votes is selected as the winning offer, with any tie automatically broken in favour of the offer with the lowest unit price (a rule disclosed to all members before voting closes).
- **Given** a buying group receives exactly one seller offer by the seller response deadline, **When** offer review opens, **Then** competitive multi-offer voting is bypassed and each member is given a 48-hour individual accept/reject window.
- **Given** zero seller offers have been received or accepted when the deadline passes, **When** the deadline check runs, **Then** the group is prompted to extend the deadline, adjust the target price, or dissolve the group (`US-104`).

### US-108 [Delivery #108 | Source: GP-008 | Stage: Iteration 11]: Confirm Individual Commitment — Priority: Should `(inferred)`
**As a** Customer (buying group member in `COMMITTED` status), **I want** to confirm my individual order quantity and delivery address, **so that** the collective order can be finalised.
*(Amended per Decision Q20: consumer Buying Group members complete upfront payment via the Payment Provider or settle a `Due on Receipt` invoice before the consolidated order is released.)*

**Acceptance Criteria:**
- **Given** a winning seller offer has been selected (`US-107`) and the buying group transitions to `COMMITTED` status, **When** I open the commitment panel, **Then** it displays the accepted offer details, my pre-filled individual quantity, my individual total cost, my delivery address selection, and a 5-day commitment countdown timer.
- **Given** the 5-day commitment window is open, **When** I confirm my individual quantity, delivery address, and upfront payment via the Payment Provider (or `Due on Receipt` settlement per `Q20`), **Then** my binding commitment is recorded and my individual invoice (`US-110`) is generated.
- **Given** a buying group member fails to confirm and settle their individual commitment before the 5-day countdown expires, **When** the deadline passes, **Then** that member is automatically excluded from the group order and forfeits their place.
- **Given** one or more members fail to confirm by the 5-day deadline and their exclusion reduces the group's combined committed quantity below the winning seller's minimum order quantity (MOQ), **When** the shortfall is detected at the deadline, **Then** both the remaining committed group members and the winning seller are notified and presented with options to honour the offer at the lower volume, renegotiate terms, or withdraw without penalty (with full refund of any upfront payment).

### US-109 [Delivery #109 | Source: GP-009 | Stage: Iteration 11]: Group Order Fulfilment Coordination — Priority: Should `(inferred)`
**As a** Customer (committed buying group member), **I want** the platform to coordinate delivery of my portion of a group order, **so that** I receive my goods without managing logistics with the seller directly.

**Acceptance Criteria:**
- **Given** all participating group members have confirmed their individual commitments (`US-108`) and payment/invoice setup is complete, **When** the collective order is finalised, **Then** a consolidated group order with per-member delivery manifests is transmitted to the winning seller and the buying group status transitions to `FULFILLED`.
- **Given** a consolidated group order has been sent to the winning seller, **When** the seller processes the order, **Then** the seller updates fulfilment status sequentially through `Processing`, `Dispatched`, and `Delivered` (`US-078`).
- **Given** the seller transitions a member's portion (or the consolidated group order) to `Dispatched`, **When** the dispatch update is saved, **Then** each committed member receives a notification containing their estimated delivery date and tracking reference.
- **Given** the group order has been marked `Delivered`, **When** all committed members confirm receipt or the 14-day post-delivery dispute window passes without any dispute, **Then** the group order transitions to `Complete` and a commercial rating prompt (`US-088`) is sent to each participating member and the seller.
- **Given** my portion of a `Delivered` group order is damaged, incomplete, or missing, **When** I raise a dispute within 14 days of delivery, **Then** the platform logs my dispute against my portion, notifies the seller, and enters the commercial dispute resolution flow (`US-142`).

### US-110 [Delivery #110 | Source: CT-010 | Stage: Iteration 11]: Group Purchase Invoice Integration — Priority: Should `(inferred)`
**As a** Customer (committed buying group member) and winning Seller, **I want** individual invoices generated per group member following a confirmed group order, **so that** each buyer receives a legally accurate invoice at the negotiated group price.

**Acceptance Criteria:**
- **Given** a consolidated group order is confirmed (`US-109`), **When** invoice generation executes, **Then** the platform generates one separate individual invoice per committed group member containing that member's committed quantity, the negotiated group unit price, individual VAT (`Q21`) and total, seller details, and `PAID` / `Due on Receipt` status (`Q20`).
- **Given** individual member invoices have been generated for a group order, **When** members view their email or `My Orders` history (`US-087`), **Then** each member receives and sees only their own invoice badged with a `Group Purchase` indicator and can never view another group member's invoice.
- **Given** I am the winning Seller viewing `Orders Received` for a group purchase, **When** I view the consolidated group order entry, **Then** it displays the combined total quantity, total order value, total count of member invoices, and a `View Member Invoices` action to inspect each individual member invoice.
- **Given** individual member invoices have been issued for a group order on `Due on Receipt` terms, **When** any individual member's invoice passes its due date unpaid, **Then** overdue flags and escalations (`US-077`) apply independently to that specific member's invoice without affecting other members of the group.
- **Given** I am the winning Seller recording manual payments received against group purchase invoices, **When** I record payment (`US-076`), **Then** I record payment individually against each member's invoice (no bulk mark-all-paid action is provided in the initial release).

---

### User Type: Salesperson

### US-140 [Source: US-D04 | Stage: Iteration 8]: Salesperson Home Dashboard — Priority: Must
**As a** Salesperson with a completed profile (`profileComplete=true`), **I want** an operational home dashboard and 4-entry left navigation rail surfacing today's schedule, overdue post-meeting logs, and active pipeline/territory priorities, **so that** I can manage daily field sales activity across all my affiliated Wholesalers.

**Acceptance Criteria:**
- **Given** I authenticate as a Salesperson with `emailVerified=true` and `profileComplete=true`, **When** post-login routing executes (`US-073`), **Then** I land on the active-state Salesperson Home Dashboard rather than the stub dashboard (`US-071`).
- **Given** I am viewing my active Salesperson Home Dashboard, **When** the left navigation rail renders (`US-061`), **Then** it contains exactly 4 operational entries: `Calendar`, `Pipeline`, `Locations`, and `Catalogue` (with `Affiliations` accessible from my account menu or top-bar status).
- **Given** I have `CONFIRMED` meetings scheduled today, meetings in `AWAITING LOG` status (`US-114`), or pending Wholesaler order queries (`US-136`), **When** the top attention zone renders, **Then** those items are surfaced ordered by urgency with direct links to prepare, log outcomes, or reply.
- **Given** I am viewing the awareness zone below the attention zone, **When** the awareness widgets render, **Then** they display my active pipeline value by stage (filterable by affiliated Wholesaler) and my recent assisted orders awaiting Wholesaler Admin approval (`US-122`), or calm empty states if I have zero active affiliations.

### US-141 [Stage: Iteration 8]: Request, Accept, and Terminate Salesperson Affiliation — Priority: Must
**As a** Salesperson or Wholesaler Admin, **I want** a structured workflow to request, approve, decline, or terminate an affiliation between a Salesperson and a Wholesaler, **so that** representation rights are explicit and offboarding cleanly handles in-flight work.

**Acceptance Criteria:**
- **Given** I am a Salesperson with a completed profile, **When** I search for a profile-complete Wholesaler and submit an affiliation request (with an optional note), **Then** a `PENDING` affiliation request appears in that Wholesaler's `Affiliation Requests` attention panel (`US-079`).
- **Given** I am a Wholesaler Admin reviewing a `PENDING` affiliation request (`US-079`), **When** I click `Approve`, **Then** the affiliation becomes `ACTIVE`, the Salesperson is notified, and the Salesperson gains scoped access to my catalogue (`US-111`), outreach (`US-112`), and assigned territories (`US-131`); whereas if I click `Decline`, the request closes and the Salesperson is notified.
- **Given** an `ACTIVE` affiliation exists between a Wholesaler and a Salesperson, **When** either the Wholesaler Admin or the Salesperson terminates the affiliation with confirmation, **Then** catalogue, Location, and outreach access for that Wholesaler is revoked immediately (`US-111`), territory and primary Location assignments for that Wholesaler are unlinked (notifying the Wholesaler Admin to reassign), and all historical `ProductListings`, `PostMeetingLogs`, `Visits`, and `Orders` remain owned by the Wholesaler.
- **Given** a terminated Salesperson had `PENDING` meeting requests (`US-112`) or `Pending Wholesaler Approval` orders (`US-122`) for that Wholesaler, **When** termination completes, **Then** `PENDING` meeting requests are cancelled (notifying affected Retailers) while already-submitted `Pending Wholesaler Approval` orders remain in the Wholesaler Admin's queue for decision.

### US-111 [Delivery #83 | Source: CD-010 | Stage: Iteration 8]: Salesperson Lists a Product on Behalf of Wholesaler — Priority: Should `(inferred)`
**As a** Salesperson linked to one or more Wholesalers, **I want** to add and edit products in my linked Wholesaler's catalogue, **so that** I can support catalogue management for the Wholesaler(s) I represent.
*(Amended by Decision Q7: a Salesperson can be affiliated with multiple Wholesalers and manages one selected Wholesaler's catalogue at a time.)*

**Acceptance Criteria:**
- **Given** I am a Salesperson with an active affiliation to one or more Wholesalers, **When** I select one of my linked Wholesalers, **Then** I can create new product listings and edit existing listings strictly within that selected Wholesaler's catalogue, one catalogue at a time.
- **Given** I create and publish a product listing on behalf of a linked Wholesaler, **When** the listing is saved, **Then** it is published under the Wholesaler's public seller identity while my Salesperson identity is recorded as the creator in the audit log.
- **Given** I am a Salesperson with zero active Wholesaler affiliations, **When** I view my navigation and workspace, **Then** no catalogue management options are shown to me.
- **Given** I am a Salesperson affiliated with Wholesaler A but not Wholesaler B, **When** I attempt to access or modify Wholesaler B's catalogue, **Then** access is denied and the attempt is permanently recorded in the security audit log.
- **Given** my affiliation with a specific Wholesaler is terminated (`US-141`), **When** the termination takes effect, **Then** my catalogue management access for that Wholesaler is immediately revoked (while my access to any other still-affiliated Wholesalers remains intact) and all listings I created remain owned by the Wholesaler.

### US-112 [Delivery #111 | Source: SE-001 | Stage: Iteration 12]: Send Meeting Request to Retailer — Priority: Should `(inferred)`
**As a** Salesperson linked to a Wholesaler, **I want** to send a structured meeting request to a Retailer, **so that** I can schedule visits to introduce products and drive orders.
*(Amended by Decision Q7: each meeting request is sent on behalf of one named Wholesaler, shown to the Retailer.)*

**Acceptance Criteria:**
- **Given** I am a Salesperson affiliated with at least one Wholesaler, **When** I complete the meeting request form for a Retailer, **Then** the form requires the single named Wholesaler I am representing for this meeting (Decision Q7), a proposed future date and time (past dates rejected), duration, location type (in-person or virtual), and an agenda summary (up to 500 characters), plus up to 3 optional product references (`US-116`).
- **Given** I submit a valid meeting request to a Retailer, **When** the request is saved, **Then** a `PENDING` meeting record is created displaying the represented Wholesaler to the Retailer, the Retailer is notified via in-app and email notifications (`US-037`), and a pending entry is added to my Salesperson calendar (`US-113`).
- **Given** I have sent a meeting request that is still in `PENDING` status, **When** I choose to cancel the request with an optional reason, **Then** the request is cancelled and removed from the Retailer's pending queue.
- **Given** I enter a proposed meeting date and time that overlaps an existing `CONFIRMED` meeting on my calendar, **When** I attempt to submit the request, **Then** a schedule-conflict warning is displayed, allowing me to proceed only if I explicitly confirm the overlap.
- **Given** I am a Salesperson with no active Wholesaler affiliation, **When** I attempt to send a meeting request to a Retailer, **Then** the action is blocked.

### US-113 [Delivery #113 | Source: SE-003 | Stage: Iteration 12]: Salesperson Calendar and Schedule Management — Priority: Should `(inferred)`
**As a** Salesperson, **I want** a visual calendar consolidating all meetings, confirmed visits, and follow-up tasks across all Wholesalers I represent, **so that** I can manage time effectively and avoid conflicts.
*(Amended by Decision Q7: the calendar combines all of the Salesperson's affiliated Wholesalers, with each entry tagged with its Wholesaler.)*

**Acceptance Criteria:**
- **Given** I open my Salesperson calendar in week or month view (Decision Q7), **When** the calendar renders, **Then** it consolidates all my meetings across all of my affiliated Wholesalers—tagging each entry with its specific Wholesaler—and visually distinguishes `PENDING` meetings (dashed border) from `CONFIRMED` meetings (solid fill, colour-coded by Retailer).
- **Given** I have multiple `CONFIRMED` meetings scheduled in the same geographic region within a week, **When** I view the calendar in week view, **Then** those regional clusters are visually flagged as a `Territory Group`.
- **Given** a Retailer proposes a rescheduled meeting time (`US-092`) that overlaps an existing `CONFIRMED` meeting on my calendar, **When** I review the reschedule proposal, **Then** a conflict warning is displayed and the platform prevents automatic acceptance.
- **Given** I want to reserve personal or administrative time on my schedule, **When** I create a `Blocked Time` entry on my calendar, **Then** the blocked slot is saved and my calendar updates in real time whenever Retailers respond to meeting requests.
- **Given** I am viewing my Salesperson calendar, **When** I apply a location/region filter, **Then** the calendar view filters to show only meetings within the specified geographic area.

### US-114 [Delivery #114 | Source: SE-005 | Stage: Iteration 12]: Log Post-Meeting Notes and Outcomes — Priority: Should `(inferred)`
**As a** Salesperson following a completed meeting, **I want** to log structured notes, record the outcome, and schedule follow-up actions, **so that** my pipeline stays accurate and no agreed actions are lost.
*(Amended by Decision Q7: a meeting log belongs strictly to the Wholesaler the meeting was conducted for and is shared only with that Wholesaler's team.)*

**Acceptance Criteria:**
- **Given** the scheduled end time of a `CONFIRMED` meeting has passed, **When** the meeting time elapses, **Then** the meeting status automatically transitions to `AWAITING LOG` and triggers a reminder if no log is submitted within 48 hours.
- **Given** I open the post-meeting log form for a meeting in `AWAITING LOG` status, **When** I complete the form, **Then** it requires an attendance outcome (`Completed`, `No Show`, or `Cancelled`) and an overall result (`Positive`, `Neutral`, or `Negative`), and accepts optional structured notes, products discussed, product interest levels, an order-placed indicator, and follow-up tasks.
- **Given** I save a post-meeting log (Decision Q7), **When** the log is persisted, **Then** it is scoped strictly to the Wholesaler the meeting was held for, updates the corresponding opportunity in the pipeline (`US-117`), creates any specified follow-up calendar tasks (`US-113`), and becomes visible in future pre-meeting briefings (`US-115`) for that Wholesaler's sales team only.
- **Given** I record the meeting attendance outcome as `No Show`, **When** the log is saved, **Then** the platform automatically prompts me with an option to send a reschedule request to the Retailer.
- **Given** I have saved a post-meeting log, **When** I view the log within 7 days of creation, **Then** I can edit the log with all edits recorded in the audit trail; and once 7 days have elapsed, the log becomes permanently read-only.

### US-115 [Delivery #115 | Source: SE-004 | Stage: Iteration 12]: Access Pre-Meeting Retailer Intelligence — Priority: Should `(inferred)`
**As a** Salesperson with a `CONFIRMED` meeting, **I want** to review a Retailer's profile, purchase history, notes, and open opportunities scoped to the Wholesaler I am representing, **so that** I arrive prepared with a personalised proposal.
*(Amended by Decision Q7: purchase history and team logs are strictly scoped to the Wholesaler the meeting is for.)*

**Acceptance Criteria:**
- **Given** I have a `CONFIRMED` meeting with a Retailer on behalf of a specific Wholesaler (Decision Q7), **When** I open the `Prepare for Meeting` briefing panel, **Then** it displays the Retailer's business profile, their purchase history scoped exclusively to that Wholesaler, all previous post-meeting logs recorded by that Wholesaler's sales team (`US-114`), open opportunities for that Wholesaler, and any products referenced in the meeting request.
- **Given** the Retailer has zero prior orders and zero prior meeting logs with the represented Wholesaler, **When** the `Prepare for Meeting` panel renders, **Then** it displays a clear `New prospect` indicator rather than blank sections.
- **Given** other Salespeople on the same Wholesaler's team have recorded post-meeting logs for this Retailer, **When** those notes appear in my briefing panel, **Then** they are attributed by the colleague's first name and role only.
- **Given** I am preparing for my meeting in the briefing panel, **When** I add private pre-meeting preparation notes (up to 1,000 characters), **Then** those private notes are saved and remain visible exclusively to me.

### US-116 [Delivery #116 | Source: SE-007 | Stage: Iteration 12]: Reference a Product During Outreach — Priority: Should `(inferred)`
**As a** Salesperson, **I want** to reference specific products from my linked Wholesaler's catalogue in meeting requests and direct outreach, **so that** Retailers can evaluate products before agreeing to a meeting.
*(Amended by Decision Q7: referenced products must come from the active catalogue of the specific Wholesaler the meeting request or outreach is for.)*

**Acceptance Criteria:**
- **Given** I am composing a meeting request (`US-112`) on behalf of a selected Wholesaler (Decision Q7), **When** I attach product references, **Then** I can attach up to 3 active products exclusively from that Wholesaler's catalogue, with each reference displaying the product name, primary thumbnail, and Retailer-tier unit price.
- **Given** a Retailer views a meeting request or outreach message containing referenced products, **When** the references render, **Then** each product appears as a clickable card/thumbnail linking directly to its product detail page (`US-084`).
- **Given** a product referenced in an earlier meeting request or message is subsequently deactivated or goes Out of Stock, **When** the Retailer views the reference, **Then** it displays a `Currently Unavailable` badge.
- **Given** I am viewing a product detail page belonging to a Wholesaler I am affiliated with (`US-084`), **When** I select the `Share with Retailer` / `Propose to Retailer` action, **Then** the product is sent as a structured direct message to the selected Retailer's outreach inbox (`US-152`) along with an optional note.

### US-117 [Delivery #117 | Source: SE-006 | Stage: Iteration 13]: Manage Opportunity Pipeline — Priority: Should `(inferred)`
**As a** Salesperson, **I want** to view and manage a pipeline of sales opportunities across all Retailers and affiliated Wholesalers, **so that** I can prioritise outreach and ensure no prospect goes cold.
*(Amended by Decision Q7: the pipeline combines all of the Salesperson's affiliated Wholesalers, with each opportunity tagged with its Wholesaler.)*

**Acceptance Criteria:**
- **Given** I open my Opportunity Pipeline view (Decision Q7), **When** the pipeline board renders, **Then** it displays all of my active opportunities across all my affiliated Wholesalers—tagging each opportunity card with its specific Wholesaler—organised across 7 stages: `Prospecting`, `Contacted`, `Meeting Scheduled`, `Meeting Held`, `Proposal Sent`, `Order Placed`, and `Closed Lost`.
- **Given** an opportunity is active in my pipeline, **When** a corresponding platform event occurs (such as scheduling a meeting, logging a held meeting, or placing an order) or when I manually move the opportunity card to a new stage, **Then** the opportunity stage updates and the transition is recorded in the audit trail.
- **Given** I click on an opportunity card in my pipeline, **When** the opportunity detail view opens, **Then** it displays the full stage transition history, associated meetings and outcomes, follow-up tasks, products discussed, and linked order values.
- **Given** an active opportunity has had zero recorded activity for 30 consecutive days, **When** the 30-day inactivity threshold is reached, **Then** the opportunity is visually flagged as `Gone Cold` and is never automatically closed by the platform.
- **Given** I want to add a new Retailer to my pipeline or close an unsuccessful opportunity, **When** I search the platform to add a Retailer, **Then** the Retailer is added to the `Prospecting` stage for the selected Wholesaler; and when I move any opportunity to `Closed Lost`, providing a close reason is mandatory.

### US-118 [Delivery #122 | Source: ST-004 | Stage: Iteration 13]: Salesperson Self-Manages Location Assignments — Priority: Should `(inferred)`
**As a** Salesperson, **I want** to add and remove customer Locations on my active call list across my affiliated Wholesalers, **so that** I can proactively service new or changing accounts in the field while keeping Wholesaler Admins informed `(inferred)`.

**Acceptance Criteria:**
- **Given** I am searching for trade Locations to add to my active call list, **When** I execute a Location search, **Then** only Locations belonging to Wholesalers I am actively affiliated with are searchable and returned.
- **Given** I select a Location within my assigned primary territory and add it to my active list, **When** the assignment is saved, **Then** the Location appears on my active Locations list and the Wholesaler Admin is notified of the self-assigned addition.
- **Given** I select a Location that lies outside my assigned primary territory (`US-130`) and add it to my active list, **When** the assignment is saved, **Then** the assignment is permitted, the Location is flagged as `Outside your primary territory` on my list, and the Wholesaler Admin is notified with an explicit out-of-territory flag.
- **Given** I choose to remove a Location from my active list that I previously self-assigned, **When** I confirm removal, **Then** the Location is removed from my active list and the Wholesaler Admin is notified.
- **Given** I attempt to remove a Location from my active list that was explicitly assigned to me by a Wholesaler Admin (`US-132`), **When** I initiate removal, **Then** a warning is displayed stating that the Location was Admin-assigned, and if I confirm, the removal proceeds and sends a notification to the Wholesaler Admin.

### US-119 [Delivery #124 | Source: ST-006 | Stage: Iteration 13]: View Assigned Locations and Territory — Priority: Should `(inferred)`
**As a** Salesperson, **I want** a combined list and geographic overview of all my assigned Locations and territory boundaries across the Wholesalers I represent, **so that** I can plan field visits efficiently `(inferred)`.

**Acceptance Criteria:**
- **Given** I open my `My Locations` view, **When** the list renders, **Then** it combines all Locations assigned to me across all my affiliated Wholesalers into a single list—labelling each Location with its Wholesaler—and displays the Location name, address, county/region, last visit date, last order date, and territory indicator.
- **Given** I view the territory overview on `My Locations`, **When** the overview renders, **Then** my assigned primary territory boundary is highlighted and my assigned Locations are displayed as pins positioned inside or outside that boundary.
- **Given** I am viewing `My Locations`, **When** I type into the filter bar, **Then** the Location list filters in real time by Location name, county, or postal code (Eircode).
- **Given** I have zero Locations currently assigned to me across my affiliated Wholesalers, **When** I open `My Locations`, **Then** a helpful guidance message is displayed explaining how to search and add Locations (`US-118`) or request territory assignment from a Wholesaler Admin.

### US-120 [Delivery #125 | Source: ST-007 | Stage: Iteration 13]: Log a Visit Against a Location — Priority: Should `(inferred)`
**As a** Salesperson, **I want** to log field visits against a customer Location and link any order placed during the visit, **so that** visit activity, outcomes, and out-of-territory calls are accurately tracked `(inferred)`.

**Acceptance Criteria:**
- **Given** I have visited or am visiting a Location, **When** I open the log-visit form for that Location, **Then** I can record the visit date, structured visit notes, and visit outcome, which is persisted against the Location record with my Salesperson identity and timestamp.
- **Given** I log a visit with a `No Order` outcome, **When** the visit is saved, **Then** the Location's `Last Visited` date updates immediately and no order is created or implied.
- **Given** I log a visit and place an assisted order (`US-122`) or assist the Customer in placing an order (`US-123`) during the same visit session, **When** the order is submitted, **Then** the order is linked directly to the visit record and the visit outcome automatically updates to `Order Placed`.
- **Given** I log a visit against a Location that is outside my assigned primary territory, **When** the visit is saved, **Then** the visit is saved with an `Out of Territory` flag that is surfaced to the Wholesaler Admin in activity reports (`US-133`, `US-137`).
- **Given** one or more visits have been logged against a Location, **When** authorized users view the Location record, **Then** the complete chronological visit history is displayed.

### US-121 [Delivery #126 | Source: ST-008 | Stage: Iteration 13]: View Location Order History Before a Visit — Priority: Should `(inferred)`
**As a** Salesperson preparing for a field call, **I want** to view a Location's past order history scoped to my affiliated Wholesaler(s), **so that** I know what they buy and how their orders originated before walking in `(inferred)`.

**Acceptance Criteria:**
- **Given** I select an assigned or searchable Location belonging to one of my affiliated Wholesalers, **When** I open the Location's order history view, **Then** past orders placed by or for that Location through my affiliated Wholesaler(s) are listed showing order date, item count/summary, total value, order status, and channel origin label.
- **Given** I am viewing a Location's order history, **When** I apply filter controls, **Then** I can filter the order list by date range or product category.
- **Given** I select a specific order from the Location's order history list, **When** the order detail view opens, **Then** the full line-item breakdown (products, quantities, unit prices, and line totals) is displayed.
- **Given** the Location has placed zero orders with my affiliated Wholesaler(s), **When** I open the Location's order history view, **Then** a clear empty-history message is displayed.
- **Given** the Location also trades with other Wholesalers that I am not affiliated with, **When** I view the Location's order history, **Then** only orders placed through my affiliated Wholesaler(s) are shown and orders through other Wholesalers are never exposed.

### US-122 [Delivery #127 | Source: ST-009 | Stage: Iteration 14]: Place an Order on Behalf of a Customer/Location — Priority: Should `(inferred)`
**As a** Salesperson in the field, **I want** to build and submit an order on behalf of a customer Location from my affiliated Wholesaler's catalogue, **so that** the customer's restock order is captured immediately and routed for Wholesaler Admin approval `(inferred)`.
*(Per Decisions Q8, Q12, Q17: orders placed on behalf of a registered Location are soft-checked for stock and credit at submission and held in `Pending Wholesaler Approval`; hard stock reservation and credit consumption occur atomically upon Admin approval.)*

**Acceptance Criteria:**
- **Given** I am affiliated with multiple Wholesalers and initiate an assisted order for a Location, **When** the order flow starts, **Then** I am prompted to select which single affiliated Wholesaler's catalogue I am ordering from first (`US-124`), and I can browse products, enter quantities, and review the order exclusively from that Wholesaler's catalogue.
- **Given** I submit an order on behalf of a Location that meets the Wholesaler's minimum order value (`US-148`) and passes soft stock/credit validation (`Q17`), **When** the submission completes (Decisions Q8, Q12), **Then** the order is created against that Wholesaler's account only with channel origin `Assisted`, attributed to me as the placing Salesperson on behalf of the Location, and placed in `Pending Wholesaler Approval` status.
- **Given** my assisted order on behalf of a Location is submitted, **When** the order enters `Pending Wholesaler Approval`, **Then** an on-screen confirmation with the order reference is shown to me, the Location/Customer is notified that an order was placed on their behalf, and the Wholesaler Admin is notified to review and approve the order (`US-134`).
- **Given** I submit an assisted order for a Location that is outside my primary assigned territory, **When** the order is saved, **Then** the order submits normally and is flagged as `Out of Territory` in the Wholesaler's order pipeline (`US-133`, `US-135`).
- **Given** the Location asks for a product that is not in the selected Wholesaler's catalogue during order capture, **When** I search for the missing product, **Then** a not-in-catalogue message is shown with an option to record the item as a visit follow-up note (`US-120`).
- **Given** the total value of the assisted order I am building is below the Wholesaler's configured minimum order value, **When** I attempt to submit the order, **Then** submission is prevented with a clear error message stating the minimum order value requirement.

### US-123 [Delivery #128 | Source: ST-010 | Stage: Iteration 14]: Assist a Customer Placing Their Own Order — Priority: Should `(inferred)`
**As a** Salesperson conducting an active visit with a Customer or Location Buyer, **I want** a self-service order placed by the customer during my visit to be linked to my visit log as an assisted visit order, **so that** my field sales contribution is accurately attributed `(inferred)`.

**Acceptance Criteria:**
- **Given** I have an active visit session open for a Location (`US-120`) and the Customer/Location Buyer submits their own order during that visit, **When** the order is linked to the active visit, **Then** the order's channel origin is recorded as `Direct - Assisted Visit` and the order reference is automatically attached to my visit log.
- **Given** an order has been submitted with channel origin `Direct - Assisted Visit`, **When** the Wholesaler Admin views the approval queue (`US-134`) or order pipeline (`US-135`), **Then** the order displays the origin `Direct - Assisted Visit` together with my name as the assisting Salesperson.
- **Given** a Location Buyer or Customer places a direct order independently when no Salesperson visit is active (`US-126`, `US-127`), **When** the order is recorded, **Then** its channel origin is set to `Direct - Self-Service` (or `Direct - Individual Customer`) with zero Salesperson attribution.

### US-124 [Delivery #129 | Source: ST-011 | Stage: Iteration 14]: Work Across Multiple Wholesaler Catalogues — Priority: Should `(inferred)`
**As a** Salesperson affiliated with multiple Wholesalers, **I want** a unified view of my Locations and visits while keeping each order strictly scoped to a single selected Wholesaler catalogue, **so that** I can represent multiple suppliers during a single customer visit without mixing catalogues on one order `(inferred)`.

**Acceptance Criteria:**
- **Given** I am affiliated with two or more Wholesalers, **When** I view my Locations list (`US-119`) and visit activity, **Then** I see a combined view across all my affiliated Wholesalers with each Location clearly labelled with its associated Wholesaler(s).
- **Given** I start placing an assisted order (`US-122`) during a visit, **When** I initiate the order, **Then** I am prompted to select a single Wholesaler first, and only that selected Wholesaler's catalogue products are visible or addable to the order (mixing products from another Wholesaler into the same order is prevented).
- **Given** I have just submitted an assisted order for Wholesaler A during an active customer visit, **When** the order confirmation renders, **Then** I can immediately start a second order for Wholesaler B within the same visit session.
- **Given** I place two separate orders for Wholesaler A and Wholesaler B during the same customer visit, **When** both orders are submitted, **Then** both orders are linked to the same visit log (`US-120`) while each order routes exclusively to its respective Wholesaler's admin approval queue (`US-134`).

---

### User Type: Location Buyer

### US-125 [Delivery #130 | Source: ST-012 | Stage: Iteration 14]: Location Buyer Browses Wholesaler Catalogue — Priority: Should `(inferred)`
**As a** Location Buyer, **I want** to browse the product catalogues of the Wholesaler(s) my Location is registered with and see my account-specific pricing, **so that** I can select restock items accurately `(inferred)`.

**Acceptance Criteria:**
- **Given** my Location is registered with one or more Wholesalers (`US-145`), **When** I open the catalogue browser, **Then** I see the products of my selected assigned Wholesaler displaying product name, description, my Location's account-specific unit price (where configured, otherwise standard role price), and unit of measure.
- **Given** I am browsing my assigned Wholesaler's catalogue, **When** I enter a search keyword or select a category filter, **Then** the catalogue filters to matching products from that Wholesaler.
- **Given** my Location is registered with more than one Wholesaler, **When** I use the Wholesaler catalogue switcher, **Then** I can toggle cleanly between each assigned Wholesaler's catalogue, and products from two different Wholesalers can never be mixed into a single direct channel order.
- **Given** a product in my assigned Wholesaler's catalogue is currently out of stock or unavailable, **When** the catalogue renders, **Then** the product is either hidden or clearly labelled `Unavailable` and cannot be added to my order.

### US-126 [Delivery #131 | Source: ST-013 | Stage: Iteration 14]: Location Buyer Places a Direct Order — Priority: Should `(inferred)`
**As a** Location Buyer, **I want** to submit a direct self-service order on account to my assigned Wholesaler, **so that** my Location can replenish stock subject to Wholesaler Admin approval `(inferred)`.
*(Per Decisions Q8, Q12, Q17: soft-validated at submission; stock reserved and credit consumed upon Wholesaler Admin approval.)*

**Acceptance Criteria:**
- **Given** I have selected available products from my assigned Wholesaler's catalogue (`US-125`) meeting the Wholesaler's minimum order value (`US-148`) and passing soft stock/credit validation (`Q17`), **When** I submit the order (Decisions Q8, Q12), **Then** the order is created with channel origin `Direct - Self-Service`, payment method `Pay on Account`, and status `Pending Wholesaler Approval`, an on-screen confirmation with the order reference is displayed, and the Wholesaler Admin is notified for approval (`US-134`).
- **Given** my direct order is in `Pending Wholesaler Approval`, **When** the Wholesaler Admin approves the order (`US-134`), **Then** I receive an approval notification, my Location's account status reflects the new credit usage, and the order transitions to `PLACED` (triggering invoice generation per `US-075`).
- **Given** my direct order is in `Pending Wholesaler Approval`, **When** the Wholesaler Admin rejects the order with a mandatory reason (`US-134`, `US-136`), **Then** the order status updates to `Rejected`, I receive a rejection notification containing the reason, and the rejection reason remains viewable in my order history (`US-128`).
- **Given** the order total I am attempting to submit is below the Wholesaler's minimum order value, **When** I attempt to submit the order, **Then** submission is prevented with a validation message stating the minimum order value.
- **Given** my Location has a primary Salesperson assigned (`US-132`), **When** my `Direct - Self-Service` order is submitted, **Then** the primary Salesperson can view the direct order in my Location's order history (`US-121`).

### US-127 [Delivery #132 | Source: ST-014 | Stage: Iteration 14]: Individual Customer Places a Direct Order — Priority: Should `(inferred)`
**As a** Customer (holding a direct registered Individual Customer account with a Wholesaler via `US-146`), **I want** to browse the catalogue scoped to my account and place a direct order on account, **so that** I can order directly from the Wholesaler subject to their approval `(inferred)`.
*(Per Decisions Q8, Q12, Q17: direct orders from a Wholesaler's registered Individual Customer require Wholesaler Admin approval; general marketplace Customers use standard checkout `US-086` / `CT-002`.)*

**Acceptance Criteria:**
- **Given** I hold a registered Individual Customer credit account with a Wholesaler (`US-146`), **When** I open their direct ordering portal, **Then** the catalogue is displayed scoped to my account and pricing.
- **Given** I submit a direct order from my Individual Customer account passing soft stock/credit validation (`Q17`), **When** the order is saved (Decisions Q8, Q12), **Then** the order is created with channel origin `Direct - Individual Customer`, payment method `Pay on Account`, and status `Pending Wholesaler Approval`, with zero Salesperson attribution.
- **Given** I have submitted my `Direct - Individual Customer` order, **When** the submission completes, **Then** I receive an order reference and confirmation notification, and the Wholesaler Admin sees the order in the approval queue with origin `Direct - Individual Customer` (`US-134`).
- **Given** my `Direct - Individual Customer` order is reviewed by the Wholesaler Admin (`US-134`), **When** the Admin approves the order, **Then** I am notified and the order is confirmed (`PLACED`); whereas if the Admin rejects the order, I am notified with the mandatory rejection reason.

### US-128 [Delivery #133 | Source: ST-015 | Stage: Iteration 14]: Location Buyer Views Order History and Account Status — Priority: Should `(inferred)`
**As a** Location Buyer, **I want** to view my Location's complete order history and current credit account status, **so that** I can track pending approvals, past deliveries, and available credit before ordering `(inferred)`.

**Acceptance Criteria:**
- **Given** I navigate to `My Orders` as a Location Buyer, **When** the order list loads, **Then** it displays all orders for my Location showing order date, order reference, channel origin (`Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`), current status, and order total, and supports filtering by order status or date range.
- **Given** I select an order from `My Orders`, **When** the order detail view opens, **Then** it displays the full line items, quantities, unit prices, order total, and any rejection reason or query messages (`US-136`).
- **Given** I navigate to my `Account Status` view, **When** the page loads, **Then** it displays my Location's configured credit limit, credit currently used, remaining available credit, and a summary of outstanding unpaid orders/invoices.

---

### User Type: Wholesaler (Wholesaler Admin — Sales Management, Locations, Territories & Channel Order Approvals)

### US-145 [Stage: Iteration 13 | Decision: Q16]: Create and Manage Trade Locations and Location Buyers — Priority: Must
**As a** Wholesaler Admin, **I want** to create trade `Locations`, configure their territory, credit terms, minimum order value, and account-specific pricing, and invite `Location Buyers`, **so that** field sales and direct Location ordering operate against real customer branches.

**Acceptance Criteria:**
- **Given** I am a Wholesaler Admin on Location Management, **When** I create a new `Location` with business/branch name, address, county, Eircode, and optional territory (`US-130`), primary Salesperson (`US-132`), and Minimum Order Value (MOV), **Then** the `Location` is persisted under my Wholesaler account and becomes searchable by my affiliated Salespeople (`US-118`).
- **Given** a `Location` exists under my Wholesaler account, **When** I configure account-specific unit price overrides for selected products in my catalogue (`US-064`), **Then** those overrides apply exclusively to orders placed by or for that `Location` (`US-122`, `US-125`).
- **Given** I invite a buyer email address as a `Location Buyer` for a specific `Location`, **When** the recipient accepts the invitation (registering or signing into their shared-spine `Account`), **Then** their account is linked to that `Location` and gains access to the Location catalogue (`US-125`), direct ordering (`US-126`), and account status views (`US-128`).
- **Given** I deactivate a `Location` or revoke a `Location Buyer`'s link, **When** the change is saved, **Then** new orders for that Location/buyer are blocked immediately while historical `Visits`, `Orders`, and `Invoices` remain intact.

### US-146 [Stage: Iteration 14]: Onboard Direct Individual Customer Credit Accounts — Priority: Should
**As a** Wholesaler Admin, **I want** to approve or register an Individual `Customer` for a direct trade account with my business, **so that** authorised individual accounts can place `Direct - Individual Customer` orders on account (`US-127`).

**Acceptance Criteria:**
- **Given** I am a Wholesaler Admin managing direct accounts, **When** I invite an email address (or approve an existing `Customer` account) as a registered `Direct - Individual Customer` and configure their credit limit and payment terms (`US-074`), **Then** that Customer gains access to my direct ordering portal (`US-127`) with any configured account-specific pricing.
- **Given** I revoke or place `On Hold` a registered `Direct - Individual Customer` account (`US-074`), **When** the status updates, **Then** the Customer can no longer submit `Direct - Individual Customer` orders to my Wholesaler account while retaining read access to their order and invoice history.

### US-129 [Delivery #118 | Source: SE-008 | Stage: Iteration 13]: Wholesaler Views Sales Team Activity Reports — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** to view aggregated reports on my sales team's meeting activity, pipeline, and territory coverage scoped to my business, **so that** I can make informed resource allocation and coaching decisions.
*(Amended by Decision Q7: reports show strictly activity conducted on this Wholesaler's behalf.)*

**Acceptance Criteria:**
- **Given** I open my Sales Team Activity Reports dashboard as a Wholesaler Admin (Decision Q7), **When** the overview renders for a selected date period, **Then** it displays metrics exclusively for activity conducted on my Wholesaler's behalf: counts of meetings requested, confirmed, held, and no-shows; pipeline stage summary; meetings-to-orders conversion rate; top 5 most-discussed products; and a `Closed Lost` reason breakdown.
- **Given** I select an individual affiliated Salesperson from the report overview, **When** the Salesperson drill-down view loads, **Then** it displays that Salesperson's metrics, meeting logs (`US-114`), opportunity pipeline (`US-117`), overdue follow-up tasks, and order values strictly for my Wholesaler.
- **Given** I switch to the Territory Coverage view in the report dashboard, **When** the coverage view renders, **Then** it displays confirmed meetings grouped by geographic region and highlights regions with zero recent sales activity.
- **Given** I am viewing an affiliated Salesperson's record in my Wholesaler dashboard, **When** I add a coaching note, **Then** the note is saved privately and is visible exclusively to Wholesaler Admin users of my business.
- **Given** I have selected a date range on the Sales Team Activity Reports dashboard, **When** I trigger an export, **Then** a structured export file containing all activity data for my Wholesaler within that date range is downloaded.
- **Given** one or more affiliated Salespeople have `CONFIRMED` meetings whose scheduled time has passed without a logged post-meeting outcome (`US-114`), **When** my report dashboard renders, **Then** those Salespeople are surfaced in an `Attention Required` section.

### US-130 [Delivery #119 | Source: ST-001 | Stage: Iteration 13]: Create and Manage Territories — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** to create, edit, and deactivate geographic sales territories defined by counties or regions, **so that** I can structure field sales coverage across my market `(inferred)`.

**Acceptance Criteria:**
- **Given** I am a Wholesaler Admin on the Territory Management screen, **When** I enter a unique territory name, description, and geographic area (selecting one or more counties/regions from a predefined list) and save, **Then** the territory is created and immediately visible in my active territory list.
- **Given** I edit the name, description, or county/region area of an existing territory and save, **When** the update completes, **Then** the changes are reflected immediately and all Salespeople currently assigned to that territory (`US-131`) are notified of the change.
- **Given** I attempt to create or rename a territory using a territory name that already exists within my Wholesaler account, **When** I submit the form, **Then** the duplicate territory name is rejected with a clear validation message.
- **Given** I choose to deactivate a territory that has zero active Salesperson assignments, **When** I confirm deactivation, **Then** the territory is removed from active views while being retained in historical visit and order records.
- **Given** a territory still has one or more active Salesperson assignments (`US-131`), **When** I attempt to deactivate the territory, **Then** deactivation is prevented and I am informed that active Salesperson assignments must be removed or reassigned first.

### US-131 [Delivery #120 | Source: ST-002 | Stage: Iteration 13]: Assign Salesperson to Territory — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** to assign and unassign affiliated Salespeople to one or more sales territories, **so that** each Salesperson knows their primary coverage area `(inferred)`.

**Acceptance Criteria:**
- **Given** I select an affiliated Salesperson and assign them to an active territory (`US-130`), **When** the assignment is saved, **Then** the Salesperson is linked to that territory, sees it as their primary coverage area (`US-119`), and the assignment change is recorded in the audit log.
- **Given** a Salesperson is already assigned to one territory, **When** I assign a second territory to the same Salesperson, **Then** the second territory assignment is saved alongside the first and the Salesperson sees both territories in their workspace.
- **Given** a territory already has an assigned Salesperson, **When** I assign an additional Salesperson to that same territory, **Then** both Salespeople hold the territory simultaneously (territories are non-exclusive).
- **Given** a Salesperson is currently assigned to a territory, **When** I select `Remove Assignment`, **Then** the Salesperson is unlinked from the territory, the change is audit-logged, and the Salesperson loses territory-derived access to Locations within that territory unless those Locations remain explicitly assigned to them at the individual Location level (`US-132`).

### US-132 [Delivery #121 | Source: ST-003 | Stage: Iteration 13]: Assign Salesperson to Specific Locations — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** to assign an affiliated Salesperson as the primary contact for specific customer Locations (including Locations outside their primary territory), **so that** account ownership is clear for every trade Location `(inferred)`.

**Acceptance Criteria:**
- **Given** I am managing a customer Location registered under my Wholesaler account, **When** I open the primary Salesperson selector, **Then** any Salesperson actively affiliated with my Wholesaler can be selected and saved as the primary contact for that Location.
- **Given** a Location already has a primary Salesperson assigned, **When** I assign a different affiliated Salesperson as the new primary contact, **Then** the new assignment replaces the previous primary assignment and the previously assigned Salesperson is notified of their unassignment.
- **Given** I assign a Salesperson to a specific Location that lies outside their assigned primary territory (`US-131`), **When** the assignment is saved, **Then** the out-of-territory Location assignment is permitted and saved, and the Location appears on that Salesperson's list (`US-119`) flagged as `Outside your primary territory` alongside all other assigned Locations.

### US-133 [Delivery #123 | Source: ST-005 | Stage: Iteration 13]: View Out-of-Territory Activity Report — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** a dedicated report of all field visits and orders occurring outside a Salesperson's assigned primary territory, **so that** I can monitor cross-territory boundary activity and adjust territory definitions if needed `(inferred)`.

**Acceptance Criteria:**
- **Given** I open the Out-of-Territory Activity Report for a selected date range, **When** the report loads, **Then** it lists all out-of-territory visits (`US-120`) showing the Salesperson name, Location name, Location county, visit date, and whether an order resulted.
- **Given** out-of-territory orders (`US-122`) were placed during the selected period, **When** the report renders, **Then** each out-of-territory order is highlighted with an `OOT` indicator and displays the Salesperson's assigned primary territory alongside the order Location's county/territory.
- **Given** I am viewing the Out-of-Territory Activity Report, **When** I select the export action, **Then** the report is downloaded as a structured export file.
- **Given** zero out-of-territory visits or orders occurred during the selected date range, **When** the report loads, **Then** a clear no-activity message is displayed.

### US-134 [Delivery #134 | Source: ST-016 | Stage: Iteration 14]: Wholesaler Admin Approves Orders (Both Channels) — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** a unified approval queue to approve, reject, or query pending orders from both Assisted and Direct account channels, **so that** credit-account orders are vetted before becoming binding invoiced orders `(inferred)`.
*(Per Decisions Q8, Q17: approving an order re-validates stock and credit, atomically reserves `quantityReserved` and consumes `creditUsed`, transitions the order to `PLACED`, and triggers invoice generation via `US-075` and fulfilment via `US-078`; a rejected order is never invoiced.)*

**Acceptance Criteria:**
- **Given** assisted orders (`US-122`) and direct account orders (`US-126`, `US-127`) have been submitted to my Wholesaler account, **When** I open the Order Approval Queue, **Then** all `Pending Wholesaler Approval` (and `Pending - Queried`) orders from both channels appear in one unified list displaying order reference, customer/Location, channel origin label, attributed Salesperson (where applicable), order total, and date, with filters for origin, Salesperson, Location, and date range.
- **Given** I review a pending order in the approval queue and click `Approve` (Decisions Q8, Q17), **When** stock and credit re-validation succeed, **Then** `quantityReserved` is reserved and `creditUsed` is updated atomically, the order status updates to `Approved` / `PLACED`, invoice generation (`US-075`) and fulfilment (`US-078`) are triggered, the Customer/Location is notified of approval, and the placing/assisting Salesperson is also notified if the order was `Assisted` or `Direct - Assisted Visit`; if stock or credit is insufficient at approval time, approval is blocked with a clear reason so I can query or reject the order.
- **Given** I review a pending order in the approval queue and choose to `Reject` it with a mandatory reason (`US-136`), **When** the rejection is saved, **Then** the order status updates to `Rejected` (never generating an invoice), the Customer/Location is notified with the rejection reason, and the associated Salesperson is notified where applicable.
- **Given** I need clarification before deciding on a pending order, **When** I submit a `Query` message on the order (`US-136`), **Then** my message is sent to the Customer/Location and (where applicable) the Salesperson, and the order status transitions to `Pending - Queried` until a final approval or rejection decision is made.

### US-135 [Delivery #135 | Source: ST-017 | Stage: Iteration 14]: View Unified Order Pipeline with Channel Origin — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** a unified order pipeline view showing every order with its standardized channel origin label, **so that** I can track volume across self-service, salesperson-assisted, and individual customer channels `(inferred)`.

**Acceptance Criteria:**
- **Given** I open the Unified Order Pipeline view, **When** the table renders, **Then** all orders for my Wholesaler are listed showing order reference, buying party (Location/Customer/Retailer), standardized channel origin label, attributed Salesperson, current status, total value, and order date.
- **Given** any order is displayed in the pipeline or anywhere across the platform, **When** its channel origin label is rendered, **Then** it uses strictly one of the four standardized origin labels consistently: `Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`, or `Direct - Individual Customer` (alongside standard marketplace orders where applicable).
- **Given** I am viewing the Unified Order Pipeline, **When** I apply the origin filter or trigger an export, **Then** I can filter the pipeline by channel origin type and export all visible columns for the filtered dataset to a structured export file.

### US-136 [Delivery #136 | Source: ST-018 | Stage: Iteration 14]: Reject or Query an Order with Reason — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** mandatory rejection reasons and two-way query threads on pending channel orders, **so that** customers and salespeople understand why an order was held or declined and can resolve questions before rejection `(inferred)`.

**Acceptance Criteria:**
- **Given** I am rejecting a pending order in the approval queue (`US-134`), **When** I attempt to confirm the rejection without entering a rejection reason, **Then** the rejection is blocked with a validation error requiring a reason.
- **Given** I confirm an order rejection with a valid reason, **When** the Customer/Location or the associated Salesperson views the order in their order history (`US-121`, `US-128`), **Then** the rejection reason is displayed alongside the `Rejected` status.
- **Given** I have raised a query on a pending order (`US-134`) placing it in `Pending - Queried` status, **When** the Customer/Location or Salesperson submits a reply to the query, **Then** the reply is captured in the order's query thread, visible to all parties on the order, and sends a notification to me as Wholesaler Admin while the order remains in `Pending - Queried` status.
- **Given** an order is in `Pending - Queried` status after a query exchange, **When** I subsequently approve or reject the order, **Then** the order status updates to `Approved`/`PLACED` or `Rejected` and all parties on the order are notified.

### US-137 [Delivery #137 | Source: ST-019 | Stage: Iteration 14]: Salesperson Activity Summary for Wholesaler Admin — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** a side-by-side summary comparing my affiliated Salespeople across visits, assisted orders, order value, unique Locations visited, and out-of-territory activity, **so that** I can evaluate field sales productivity over any date range `(inferred)`.

**Acceptance Criteria:**
- **Given** I open the Salesperson Activity Summary report and select a date range, **When** the summary table renders, **Then** all Salespeople affiliated with my Wholesaler are compared side by side showing total visits logged, assisted orders placed, total assisted order value, count of unique Locations visited, and out-of-territory (`OOT`) visit/order count for that period.
- **Given** I change the selected date range filter on the Salesperson Activity Summary, **When** the filter applies, **Then** all per-Salesperson metrics recalculate and update immediately for the new period.
- **Given** I click on a specific Salesperson row in the summary table, **When** the drill-down view opens, **Then** I am taken directly into that Salesperson's chronological visit log (`US-120`) for my Wholesaler.

### US-138 [Delivery #138 | Source: ST-020 | Stage: Iteration 14]: Location Order Frequency and Value Report — Priority: Should `(inferred)`
**As a** Wholesaler (Wholesaler Admin), **I want** a report analysing order frequency, total order value, last order date, and channel breakdown per customer Location, **so that** I can identify top accounts and re-engage Locations that have not ordered recently `(inferred)`.

**Acceptance Criteria:**
- **Given** I open the Location Order Frequency and Value Report, **When** the report table loads, **Then** it lists all customer Locations registered with my Wholesaler showing Location name, county, primary assigned Salesperson, total order count, total order value, last order date, and a breakdown of orders by channel origin (`Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`).
- **Given** I want to identify inactive accounts, **When** I activate the "No order in the last 30 days" filter, **Then** the table filters to show only Locations whose last order date is more than 30 days ago (or that have never ordered).
- **Given** I am viewing the Location Order Frequency and Value Report, **When** I sort by total order value or trigger an export, **Then** the table sorts by total order value descending and can be exported in full as a structured export file.

---

## 4. Domain Language (Ubiquitous Language Glossary)

| Term | Definition | Appears In (story IDs) |
|---|---|---|
| **Account** | The unified user credential, consent, and identity record on the shared spine supporting both community sharing (`Member`) and commercial marketplace roles. | `US-002`, `US-009`, `US-051`–`US-060`, `US-139` |
| **Active Role** | The single commercial role (`Wholesaler`, `Retailer`, `Salesperson`, or `Customer`) currently selected in a multi-role user's session, governing navigation, pricing visibility, and permissions. | `US-053`, `US-056`, `US-057`, `US-060`, `US-061`, `US-064` |
| **Affiliation** | A formal, request/approve/terminable link between a `Salesperson` and one or more `Wholesalers` enabling the Salesperson to represent that Wholesaler in meetings, catalogues, visits, and assisted orders. | `US-056`, `US-079`, `US-111`–`US-117`, `US-124`, `US-141` |
| **Approximate Location / Distance** | A privacy-preserving geographic representation showing a Member's general area and approximate distance to counterparties without ever disclosing an exact street address (`BR-01`). | `US-001`, `US-010`, `US-011`, `US-012`, `US-014` |
| **At Risk Flag** | An automated risk indicator applied to a commercial buyer's credit account with a seller when an invoice remains `OVERDUE` for 30 days. | `US-077` |
| **Attention Zone / Awareness Zone** | The two primary visual zones on a commercial home dashboard: the top **Attention Zone** surfaces urgent operational queues (or a profile completion checklist on a Stub Dashboard), while the lower **Awareness Zone** displays summary metrics. | `US-071`, `US-079`, `US-091`, `US-100`, `US-140` |
| **Bulk Purchase Request** | An automated solicitation dispatched to eligible sellers when a `Buying Group` transitions from `FORMING` to `NEGOTIATING`, specifying combined quantity, geographic scope, target price, and a 7-day response deadline. | `US-080`, `US-104` |
| **Buying Group** | A collective of 2 or more `Customers` pooling demand around a product or category through lifecycle states `FORMING`, `NEGOTIATING`, `COMMITTED`, `FULFILLED`, `EXPIRED`, and `DISSOLVED` to secure wholesale pricing. | `US-100`–`US-110` |
| **Cart Lifecycle States** | The progression of a buyer's shopping cart through `ACTIVE`, `EXPIRED` (after 7 days inactivity; reactivatable within 30 days with price/stock re-validation), and `CONVERTED` (checked out into orders, clonable into a new cart). | `US-085`, `US-086`, `US-089`, `US-090` |
| **Champion Vouch** | A distinct trust endorsement issued by an Administrator-designated `Community Champion` for a newcomer Member who has zero prior exchange history; automatically shown as withdrawn if the recipient is suspended. | `US-042`, `US-147` |
| **Channel Origin** | One of four standardized labels recording how a commercial territory/account order originated: `Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`, or `Direct - Individual Customer`. | `US-121`–`US-128`, `US-134`, `US-135`, `US-138` |
| **Checkout Communication Taxonomy** | The platform standard governing buyer feedback across cart and checkout: **Toasts** (transient acknowledgements only), **Inline Markers** (durable per-line-item state changes such as price changes), and **Modals** (blocking conditions, batch change reviews, or inline address capture). | `US-004`, `US-050`, `US-085`, `US-086`, `US-089` |
| **Claim (Sharing Dispute)** | A formal report of damage, loss, or non-return raised by a `Sharer` on an active or recently closed `Loan`, marking the `Exchange` as disputed, deferring reviews, and routing to a `Moderator` if not settled between the parties. | `US-009`, `US-020`, `US-023`, `US-028`, `US-029`, `US-032`, `US-045` |
| **Commercial Order Dispute** | A post-delivery dispute raised by a buyer within 14 days of `DELIVERED`, pausing invoice overdue escalation (`Q18`) and resolving via Seller proposal (credit note/replacement) or Moderator adjudication. | `US-077`, `US-078`, `US-087`, `US-109`, `US-142` |
| **Credit Limit & Payment Terms** | Seller-configured financial controls per buyer (or seller default, with platform default `Net 30`) specifying when invoices fall due (`Due on Receipt`, `Net 7/14/30/60`), maximum credit exposure, and buyer account status (`Active`, `On Hold`, `Blocked`). | `US-074`, `US-075`, `US-085`, `US-086`, `US-126`, `US-128`, `US-146` |
| **Credit Note** | A uniquely numbered financial adjustment document issued by a Seller against an existing `Invoice` for returns, shortages, or dispute resolutions, proportionally adjusting VAT, `remainingBalance`, and buyer `creditUsed`. | `US-075`, `US-078`, `US-142`, `US-143` |
| **Email Confirmed (`emailVerified`)** | The account state achieved when a user clicks a valid 24-hour confirmation link sent to their email address (`IA-002`); distinct from Administrator-reviewed identity/address `Verified` status (`US-005`, Decision Q2). | `US-051`–`US-053`, `US-073` |
| **Exchange** | An agreed peer-to-peer sharing transaction between a `Sharer` and a `Seeker` initiated when a `Request` is accepted, progressing through term negotiation, optional platform payment, two-party handover confirmation, and completion or cancellation. | `US-008`, `US-009`, `US-014`, `US-015`, `US-017`, `US-019`, `US-021`, `US-023`, `US-024`, `US-028`, `US-030`–`US-035` |
| **Gone Cold Flag** | An indicator applied to a `Salesperson`'s pipeline `Opportunity` when 30 days pass with zero recorded activity, without ever auto-closing the opportunity. | `US-117` |
| **Handover Confirmation** | The two-party confirmation by both `Sharer` and `Seeker` that a shared item or resource has physically changed hands, activating the `Exchange` and starting the `Loan` due-date clock (gated on completed payment when terms include money). | `US-007`, `US-017`, `US-021`, `US-030`, `US-033` |
| **Loan** | A time-bound borrowing obligation created when a returnable `Item Listing` completes two-party `Handover Confirmation`, tracked via a due date, reminders, mutual extensions, return confirmation, or `Overdue` flagging. | `US-009`, `US-011`, `US-013`, `US-016`–`US-018`, `US-020`, `US-023`, `US-025`, `US-029`, `US-036`, `US-048` |
| **Location** | A registered physical trade premises or customer branch provisioned under a `Wholesaler` (`US-145`), assigned to a geographic `Territory` and/or primary `Salesperson`, and capable of placing or receiving `Assisted` and `Direct - Self-Service` orders. | `US-118`–`US-126`, `US-128`, `US-131`–`US-138`, `US-145` |
| **Minimum Order Quantity (MOQ) / Minimum Order Value (MOV)** | The minimum unit quantity required to add a product listing to a cart or win a group buy (`MOQ`), and the Seller-configured minimum monetary total required to submit a direct or assisted channel order (`MOV`, `US-148`). | `US-062`, `US-081`, `US-082`, `US-084`, `US-085`, `US-107`, `US-108`, `US-122`, `US-126`, `US-145`, `US-148` |
| **Out of Territory (OOT)** | A flag applied to a `Location` assignment, field `Visit`, or `Assisted Order` when a `Salesperson` operates outside their Wholesaler-assigned primary `Territory`. | `US-118`, `US-120`, `US-122`, `US-132`, `US-133`, `US-137` |
| **Pending Wholesaler Approval / Pending - Queried** | The holding state for `Assisted`, `Direct - Assisted Visit`, `Direct - Self-Service`, and `Direct - Individual Customer` orders awaiting a `Wholesaler Admin` decision to approve (atomically reserving stock/credit, transitioning to `PLACED`, and generating an `Invoice`), reject with a mandatory reason, or query (`Pending - Queried`). | `US-122`, `US-126`, `US-127`, `US-134`, `US-136` |
| **Profile Completeness (`profileComplete`)** | The state indicating whether a commercial actor (specifically a `Wholesaler` or `Salesperson`) has completed all mandatory business profile fields (business name, VAT number, address); gates buyer-facing discovery eligibility and active product listing (`DRAFT` vs. `ACTIVE`). | `US-056`, `US-067`, `US-071`–`US-073`, `US-140`, `US-149` |
| **Reserved Stock (`quantityReserved`)** | The portion of a product's inventory locked by `PLACED` orders that have not yet been fulfilled or cancelled; acts as a hard minimum floor below which a Seller cannot manually reduce `quantityAvailable`. | `US-068`, `US-070`, `US-078`, `US-086`, `US-134` |
| **Slot Budget (Top N)** | The fixed default display allocation (Top 5, combined cap 10 per `BR-NEW-005` / `Q24`) for Categories and Retailers in the search/browse filter sidebar before inline "See all" expansion, supporting dynamic slot sharing when one list is shorter than its baseline. | `US-096`, `US-097` |
| **Stub Dashboard** | The onboarding dashboard variant shown to `Wholesalers` and `Salespeople` with `profileComplete=false`, featuring a persistent completion banner, a full-width profile completion checklist in the attention zone, and full left-rail access for preparatory work. | `US-071`, `US-073` |
| **Surplus Produce Listing** | A non-returnable community sharing listing for perishable home-grown food with a quantity and a spoil-by date after which it automatically leaves discovery results. | `US-007` |
| **Territory** | A named geographic area composed of predefined counties or regions created by a `Wholesaler Admin` and assigned non-exclusively to one or more `Salespeople`. | `US-113`, `US-118`–`US-120`, `US-129`–`US-133` |
| **Verified (Identity / Address Verified)** | The high-trust `Member` status granted only when an `Administrator` reviews and approves submitted identity or residential address evidence (and deletes the raw evidence files upon decision per `G-13`); distinct from `Email Confirmed` (`Decision Q2`). | `US-002`, `US-005`, `US-010`, `US-014`, `US-022`, `US-047`, `US-147` |
| **Vouch** | A public, revocable peer endorsement on a `Member`'s profile issued by an Administrator-`Verified` Member (`US-022`) or a `Community Champion` (`US-042`). | `US-010`, `US-014`, `US-022`, `US-042` |

---

## 5. Domain Entities & Relationships

### Core Spine, Identity & Trust Entities
- **`Account`** — The shared-spine authentication and lifecycle record for a registered user (`US-002`, `US-009`, `US-051`–`US-060`, `US-139`).
  - *Key attributes:* `accountId`, `fullName`, `email`, `credentials`, `emailVerified`, `ageAsserted18Plus`, `privacyConsentTimestamp`, `accountState`, `defaultRole`, `activeRole`, `lockoutUntil`
  - *Relationships:* Has one `MemberProfile`; has many `BusinessProfiles`; has many `InAppAlerts`; optionally linked to one or more `Locations` as a `Location Buyer` (`US-145`).
- **`MemberProfile`** — The community sharing and public reputation profile of an `Account` (`US-001`, `US-005`, `US-010`, `US-019`, `US-088`, `US-147`).
  - *Key attributes:* `memberId`, `displayName`, `approximateLocation`, `verificationStatus`, `verifiedGrantedAt`, `isCommunityChampion`, `sharingRatingSummary`, `commerceRatingSummary`
  - *Relationships:* Belongs to one `Account`; has many `VerificationSubmissions`; has many received and issued `Vouches`; has many `SharingListings`.
- **`VerificationSubmission`** — A Member's submission of identity or address evidence for Administrator review (`US-005`, `US-047`).
  - *Key attributes:* `submissionId`, `submissionType`, `submittedAt`, `evidenceMetadata`, `decisionStatus`, `rejectionReason`, `decidedByAdminId`, `decidedAt`, `isAgeing`
  - *Relationships:* Belongs to one `MemberProfile`.
- **`Vouch`** — A peer trust endorsement issued by a Verified Member or Community Champion (`US-022`, `US-042`).
  - *Key attributes:* `vouchId`, `vouchType`, `status`, `createdAt`, `withdrawnAt`
  - *Relationships:* Issued by one `MemberProfile` (Voucher); received by one `MemberProfile` (Vouchee).
- **`BusinessProfile`** — The commercial identity, role, shipping/MOV configuration, and eligibility record for Wholesaler, Retailer, and Salesperson roles (`US-056`, `US-058`, `US-071`, `US-072`, `US-148`).
  - *Key attributes:* `businessProfileId`, `roleType`, `businessName`, `vatNumber`, `businessAddress`, `deliveryRegions`, `shippingRules`, `defaultMinimumOrderValue`, `profileComplete`, `lastUpdatedAt`
  - *Relationships:* Belongs to one `Account`; links `Salesperson` and `Wholesaler` via `Affiliation`; publishes `NewsFeedPosts`.
- **`Affiliation`** — The formal representation link between a `Salesperson` and a `Wholesaler` (`US-079`, `US-111`, `US-141`).
  - *Key attributes:* `affiliationId`, `status` (`PENDING`, `ACTIVE`, `DECLINED`, `TERMINATED`, `SUSPENDED`), `requestedAt`, `decidedAt`, `terminatedAt`
  - *Relationships:* Links one `Salesperson` (`BusinessProfile`) to one `Wholesaler` (`BusinessProfile`).
- **`InAppAlert`** — An actionable notification or activity view item for a user (`US-008`, `US-037`, `US-061`).
  - *Key attributes:* `alertId`, `category`, `isTimeCritical`, `isServiceMessage`, `seenStatus`, `targetReferenceType`, `targetReferenceId`, `createdAt`, `resolvedAt`
  - *Relationships:* Belongs to one `Account`.

### Local Sharing, Exchanges, Projects & Moderation Entities
- **`SharingListing`** — A community resource offered by a Sharer: lent item, surplus produce, or time/skills offer (`US-001`, `US-007`, `US-011`, `US-012`, `US-016`, `US-035`, `US-036`).
  - *Key attributes:* `listingId`, `listingKind`, `title`, `description`, `photographs`, `pickupAreaApproximate`, `quantity`, `spoilByDate`, `availabilityDescription`, `availabilityStatus`
  - *Relationships:* Belongs to one `MemberProfile` (Sharer); has many `ListingRequests`; has many `Exchanges`.
- **`ListingRequest`** — A Seeker's request to borrow or collect a `SharingListing` (`US-013`, `US-014`).
  - *Key attributes:* `requestId`, `purpose`, `proposedTiming`, `expiryWindowDate`, `status`, `createdAt`
  - *Relationships:* Belongs to one `SharingListing`; initiated by one `MemberProfile` (Seeker); when accepted, opens one `Exchange`.
- **`Exchange`** — An agreed sharing arrangement and negotiation space between a Sharer and a Seeker (`US-014`, `US-015`, `US-017`, `US-021`, `US-024`, `US-033`–`US-035`).
  - *Key attributes:* `exchangeId`, `status`, `agreedTerms`, `handoverMethod`, `handoverTime`, `handoverPlace`, `sharerHandoverConfirmed`, `seekerHandoverConfirmed`, `cancellationReason`
  - *Relationships:* Links one `SharingListing`, one `Sharer`, and one `Seeker`; optionally has one `Loan`; optionally has one `SharingPayment`; optionally has one `Claim`; has up to two `SharingReviews`.
- **`Loan`** — The active borrowing tracker for a returnable `SharingListing` (`US-017`, `US-018`, `US-020`, `US-025`, `US-029`, `US-048`).
  - *Key attributes:* `loanId`, `dueDate`, `proposedExtensionDate`, `extensionStatus`, `isOverdue`, `returnedConfirmedAt`
  - *Relationships:* Belongs to one `Exchange`.
- **`Claim`** — A formal damage, loss, or non-return dispute raised against a `Loan` / `Exchange` (`US-023`, `US-028`, `US-029`, `US-045`).
  - *Key attributes:* `claimId`, `claimType`, `sharerStatement`, `seekerStatement`, `seekerAcceptedResponsibility`, `status`, `resolutionOutcome`, `directedRefundAmount`, `resolvedByModeratorId`, `resolvedAt`
  - *Relationships:* Belongs to one `Exchange`; adjudicated by one `Moderator` (`Account`).
- **`SharingPayment`** — A platform-processed monetary payment and payout/refund record for a paid `Exchange` (`US-030`–`US-034`, `US-049`).
  - *Key attributes:* `paymentId`, `grossAmount`, `commissionRate`, `platformShareAmount`, `netSharerAmount`, `paymentStatus`, `payoutStatus`, `refundedAmount`, `refundedAt`
  - *Relationships:* Belongs to one `Exchange`; processed via external `PaymentProvider`.
- **`SharingReview`** — An attributed peer rating and review left after a completed `Exchange` or `CommunityProject` (`US-019`, `US-028`, `US-038`).
  - *Key attributes:* `reviewId`, `ratingStars`, `reviewText`, `disputeOutcomeNote`, `publishedAt`, `lastEditedAt`
  - *Relationships:* Belongs to one `Exchange` (or `CommunityProject`); authored by one `MemberProfile`; targets one `MemberProfile`.
- **`CommunityProject`** — A local collective volunteer initiative organised by a `Project Organiser` (`US-038`–`US-041`).
  - *Key attributes:* `projectId`, `description`, `projectDate`, `location`, `volunteersNeededCount`, `remainingNeedCount`, `waitlistEntries`, `status`
  - *Relationships:* Organised by one `MemberProfile`; has many `VolunteerCommitments`; has many `SharingReviews`.
- **`ModerationReport`** — A report raised by a Member against a listing, Member profile, conversation, or commercial review (`US-006`, `US-043`, `US-044`, `US-088`).
  - *Key attributes:* `reportId`, `subjectType`, `subjectId`, `reasons`, `severity`, `status`, `resolutionAction`, `caseHistory`
  - *Relationships:* Submitted by one or more `MemberProfiles` (grouped by subject); triaged and resolved by one `Moderator`.

### Commercial Catalogue, Stock, Cart, Order, Dispute & Invoice Entities
- **`Category`** — A hierarchical product classification node in the marketplace catalogue (`US-062`, `US-083`, `US-093`, `US-094`, `US-096`).
  - *Key attributes:* `categoryId`, `name`, `parentCategoryId`, `globalPopularityRank`, `activeProductCount`
  - *Relationships:* Optionally belongs to one parent `Category`; has many child `Categories`; has many `ProductListings`.
- **`ProductListing`** — A commercial product offered by a `Wholesaler` or `Retailer` (`US-062`–`US-067`, `US-081`–`US-084`, `US-111`, `US-125`, `US-151`).
  - *Key attributes:* `productId`, `sku`, `name`, `description`, `brand`, `tags`, `keyAttributes`, `specifications`, `images`, `unitOfMeasure`, `minimumOrderQuantity`, `vatRate`, `listingStatus`, `autoHideOnZeroStock`, `createdBySalespersonId`
  - *Relationships:* Belongs to one Seller (`BusinessProfile`); belongs to one `Category`; has one `PricingConfiguration`; has one `StockInventory`; has many `RestockAlertSubscriptions`.
- **`PricingConfiguration`** — The role-based, volume-tiered, account-specific, and promotional pricing rules for a `ProductListing` (`US-064`, `US-084`, `US-085`, `US-125`, `US-145`).
  - *Key attributes:* `pricingId`, `baseUnitPrice`, `volumeTiers`, `roleOverrides`, `accountSpecificOverrides`, `promotionalPrice`, `promoStartDate`, `promoEndDate`
  - *Relationships:* Belongs to one `ProductListing`.
- **`StockInventory`** — The real-time stock availability, reservation floor, and low-stock alerting state for a `ProductListing` (`US-065`, `US-068`–`US-070`, `US-079`).
  - *Key attributes:* `inventoryId`, `quantityAvailable`, `quantityReserved`, `lowStockThreshold`, `stockStatus`, `averageMonthlySalesVelocity`, `lastUpdatedAt`
  - *Relationships:* Belongs to one `ProductListing`.
- **`NewsFeedPost`** — A local promotional or announcement update published by a Seller for Customers (`US-099`, `US-149`, `US-150`).
  - *Key attributes:* `postId`, `title`, `body`, `targetRegion`, `linkedProductId`, `publishedAt`, `expiresAt`, `status`
  - *Relationships:* Published by one Seller (`BusinessProfile`); optionally references one `ProductListing`.
- **`BuyerCreditAccount`** — The credit limit, payment terms, and standing configured by a Seller for a specific Buyer (`US-074`, `US-077`, `US-086`, `US-126`, `US-128`, `US-146`).
  - *Key attributes:* `creditAccountId`, `paymentTerms`, `creditLimit`, `creditUsed`, `accountStatus`, `isAtRisk`
  - *Relationships:* Configured by one Seller (`BusinessProfile`) for one Buyer (`Account` or `Location`).
- **`Cart`** — A buyer's role-scoped shopping container consolidating items across one or more sellers (`US-004`, `US-050`, `US-085`, `US-086`, `US-089`, `US-090`).
  - *Key attributes:* `cartId`, `roleScope`, `cartState`, `lineItems`, `expiresAt`, `hardExpiryAt`, `deliveryAddress`
  - *Relationships:* Belongs to one Buyer (`Account` or `Guest Buyer`); converts into one or more `Orders`.
- **`Order`** — A commercial purchase order placed with a single Seller via marketplace checkout, Guest upfront checkout, a buying group, or an assisted/direct territory channel (`US-078`, `US-086`–`US-088`, `US-109`, `US-121`–`US-128`, `US-134`–`US-138`, `US-142`, `US-144`).
  - *Key attributes:* `orderId`, `orderReference`, `channelOrigin`, `orderStatus`, `lineItems`, `subtotal`, `shippingAmount`, `vatAmount`, `grandTotal`, `deliveryAddress`, `requestedDeliveryDate`, `estimatedDeliveryDate`, `trackingReference`, `courierName`, `cancellationReason`, `rejectionReason`, `queryThread`, `isOutOfTerritory`, `guestAccessToken`
  - *Relationships:* Placed by one Buyer (`Account`, `Location`, or `Guest Buyer`); fulfilled by one Seller (`BusinessProfile`); optionally facilitated/placed by one `Salesperson`; optionally linked to one `Visit` or one `BuyingGroup`; optionally has one `OrderDispute`; generates one `Invoice` (or many member `Invoices` for a group order).
- **`OrderDispute`** — A post-delivery commercial dispute raised within 14 days of `DELIVERED` (`US-142`).
  - *Key attributes:* `disputeId`, `reason`, `buyerEvidence`, `sellerProposal`, `status`, `escalatedToModeratorId`, `resolutionOutcome`, `resolvedAt`
  - *Relationships:* Belongs to one `Order`; optionally triggers one `CreditNote`.
- **`Invoice`** — A formal VAT tax invoice generated when an `Order` reaches `PLACED` status (`US-075`–`US-077`, `US-087`, `US-110`, `US-143`).
  - *Key attributes:* `invoiceId`, `invoiceNumber`, `invoiceDate`, `dueDate`, `sellerVatNumber`, `buyerVatNumber`, `subtotal`, `vatAmount`, `totalAmount`, `remainingBalance`, `invoiceStatus`, `isOverduePaused`, `isGroupPurchaseInvoice`, `documentReference`, `remittanceDocumentReference`
  - *Relationships:* Belongs to one `Order`; has many `InvoicePaymentRecords`; has many `CreditNotes`.
- **`CreditNote`** — A financial adjustment document linked to an `Invoice` (`US-075`, `US-143`).
  - *Key attributes:* `creditNoteId`, `creditNoteNumber`, `creditedAmount`, `vatAdjustment`, `reason`, `issuedAt`, `documentReference`
  - *Relationships:* Belongs to one `Invoice`.
- **`InvoicePaymentRecord`** — A manual payment or void entry recorded by the issuing Seller against an `Invoice` (`US-076`, `US-110`).
  - *Key attributes:* `paymentRecordId`, `amount`, `paymentDate`, `paymentMethod`, `reference`, `notes`, `isVoided`, `voidReason`, `voidedAt`
  - *Relationships:* Belongs to one `Invoice`.

### Group Purchasing, Field Sales & Territory Entities
- **`BuyingGroup`** — A collaborative customer purchasing group pooling volume to negotiate with sellers (`US-100`–`US-110`).
  - *Key attributes:* `groupId`, `name`, `focusType`, `targetSize`, `currentMemberCount`, `geographicScope`, `recruitmentDeadline`, `invitationLinkToken`, `groupStatus`, `communicationMessages`, `memberCommitments`
  - *Relationships:* Initiated by one `Customer` (`Account`); receives many `SellerGroupOffers`; generates one consolidated `Order`.
- **`SellerGroupOffer`** — A seller's customized bid in response to a `BuyingGroup`'s `BulkPurchaseRequest` (`US-080`, `US-104`, `US-107`, `US-108`).
  - *Key attributes:* `offerId`, `unitPrice`, `minQuantity`, `maxQuantity`, `deliveryTimeline`, `offerExpiryDate`, `notes`, `voteCount`, `isWinningOffer`
  - *Relationships:* Belongs to one `BuyingGroup`; submitted by one Seller (`BusinessProfile`).
- **`MeetingRequest`** — A structured sales meeting invitation sent by a `Salesperson` to a `Retailer` on behalf of a specific `Wholesaler` (`US-091`, `US-092`, `US-112`–`US-116`, `US-129`).
  - *Key attributes:* `meetingId`, `proposedDateTime`, `duration`, `locationType`, `agendaSummary`, `status`, `rescheduleRoundCount`, `referencedProducts`, `privatePreMeetingNotes`
  - *Relationships:* Sent by one `Salesperson`; represents one `Wholesaler`; targets one `Retailer`; has one `PostMeetingLog`.
- **`ProductOutreachThread`** — A direct product proposal thread initiated by a `Salesperson` to a `Retailer` (`US-116`, `US-152`).
  - *Key attributes:* `threadId`, `referencedProducts`, `messages`, `isReadOnly`, `createdAt`
  - *Relationships:* Links one `Salesperson`, one `Wholesaler`, and one `Retailer`.
- **`PostMeetingLog`** — The structured outcome and notes recorded by a `Salesperson` after a `MeetingRequest` time passes (`US-114`, `US-115`, `US-129`).
  - *Key attributes:* `meetingLogId`, `attendanceOutcome`, `overallResult`, `notes`, `productsDiscussed`, `orderPlacedIndicator`, `followUpTasks`, `createdAt`, `readOnlyAfterDate`
  - *Relationships:* Belongs to one `MeetingRequest`; scoped to one `Wholesaler`; updates one `Opportunity`.
- **`Opportunity`** — A tracked sales prospect card on a `Salesperson`'s 7-stage pipeline for a specific `Wholesaler` and `Retailer` (`US-114`, `US-115`, `US-117`, `US-129`).
  - *Key attributes:* `opportunityId`, `stage`, `closedLostReason`, `lastActivityAt`, `isGoneCold`
  - *Relationships:* Managed by one `Salesperson`; scoped to one `Wholesaler` and one `Retailer`; links to many `MeetingRequests` and `Orders`.
- **`Territory`** — A geographic sales region defined by a `Wholesaler Admin` (`US-113`, `US-118`–`US-120`, `US-129`–`US-133`).
  - *Key attributes:* `territoryId`, `name`, `description`, `countiesOrRegionsList`, `status`
  - *Relationships:* Belongs to one `Wholesaler`; assigned to many `Salespeople`; contains many `Locations`.
- **`Location`** — A physical customer trade account provisioned under a `Wholesaler` and serviced by field sales (`US-118`–`US-126`, `US-128`, `US-131`–`US-138`, `US-145`).
  - *Key attributes:* `locationId`, `name`, `address`, `county`, `eircode`, `minimumOrderValueOverride`, `lastVisitedDate`, `lastOrderDate`, `isOutOfTerritory`, `status`
  - *Relationships:* Belongs to one or more `Wholesalers`; situated in one `Territory`; has one primary `Salesperson` assignment (and optional self-assigned `Salespeople`); linked to one or more `Location Buyer` `Accounts`; has many `Visits`; has many `Orders`.
- **`Visit`** — A logged field sales call by a `Salesperson` against a `Location` (`US-120`–`US-124`, `US-133`, `US-137`).
  - *Key attributes:* `visitId`, `visitDate`, `notes`, `outcome`, `isOutOfTerritory`, `followUpNotes`, `loggedAt`
  - *Relationships:* Logged by one `Salesperson` against one `Location`; optionally links to one or more `Orders` placed during the visit.

```mermaid
erDiagram
    Account ||--o| MemberProfile : "has sharing profile"
    Account ||--o{ BusinessProfile : "holds commercial roles"
    Account ||--o{ InAppAlert : "receives"
    MemberProfile ||--o{ VerificationSubmission : "submits"
    MemberProfile ||--o{ Vouch : "issues / receives"
    MemberProfile ||--o{ SharingListing : "publishes"
    SharingListing ||--o{ ListingRequest : "receives"
    ListingRequest ||--o| Exchange : "opens"
    Exchange ||--o| Loan : "tracks returnable"
    Exchange ||--o| Claim : "disputed via"
    Exchange ||--o| SharingPayment : "paid via"
    Exchange ||--o{ SharingReview : "rated by"
    MemberProfile ||--o{ CommunityProject : "organises"
    MemberProfile ||--o{ ModerationReport : "submits"
    BusinessProfile ||--o{ Affiliation : "affiliates"
    BusinessProfile ||--o{ NewsFeedPost : "publishes"
    Category ||--o{ ProductListing : "classifies"
    BusinessProfile ||--o{ ProductListing : "sells"
    ProductListing ||--|| PricingConfiguration : "priced by"
    ProductListing ||--|| StockInventory : "stocked in"
    BusinessProfile ||--o{ BuyerCreditAccount : "configures"
    Account ||--o{ Cart : "builds"
    Cart ||--o{ Order : "converts to"
    Order ||--o| OrderDispute : "disputed via"
    Order ||--|| Invoice : "generates"
    Invoice ||--o{ CreditNote : "adjusted by"
    Invoice ||--o{ InvoicePaymentRecord : "settled by"
    Account ||--o{ BuyingGroup : "initiates / joins"
    BuyingGroup ||--o{ SellerGroupOffer : "receives bids"
    BuyingGroup ||--o| Order : "consolidates into"
    BusinessProfile ||--o{ Territory : "defines"
    Territory ||--o{ Location : "covers"
    Location ||--o{ Visit : "visited in"
    Visit ||--o{ Order : "captures assisted"
    BusinessProfile ||--o{ MeetingRequest : "schedules"
    BusinessProfile ||--o{ ProductOutreachThread : "proposes via"
    MeetingRequest ||--o| PostMeetingLog : "logged in"
    BusinessProfile ||--o{ Opportunity : "tracks in pipeline"
```

---

## 6. Candidate Aggregates & Bounded Contexts (Signpost Only)
The domain entities and stories naturally cluster into eight candidate bounded context groups for downstream DDD and architectural design work (signpost only — not elaborated here):
- **Identity, Access & Trust Spine:** Candidate aggregates around `Account` (credentials, sessions, role assignments, active role context, commercial suspension cascade) and `MemberProfile` (identity/address `VerificationSubmission`, `Vouch`, `ChampionVouch`, `BusinessProfile` completeness, `Affiliation`).
- **Community Sharing & Discovery:** Candidate aggregates around `SharingListing` (item, surplus produce, time/skills, `RegisteredInterest`) and `CommunityProject` (`VolunteerCommitment`, waiting list promotion).
- **Sharing Exchange, Loans & Payments:** Candidate aggregate around `Exchange` encapsulating `ListingRequest`, negotiation terms, `HandoverConfirmation`, `Loan`, `Claim`, and `SharingPayment` / refund coordination.
- **Trust & Safety Operations & Reputation:** Candidate aggregates around `ModerationReport` (triage queue, case history), `MemberSuspension`, and dual-track `SharingReview` / `CommercialRating`.
- **Commercial Catalogue & Stock Management:** Candidate aggregates around `ProductListing` (with `PricingConfiguration`, `vatRate`, images, and `RestockAlertSubscription`), `StockInventory` (`quantityAvailable`, `quantityReserved`, `lowStockThreshold`), `NewsFeedPost`, and `Category` hierarchy.
- **Commerce Transactions, Cart, Disputes & Invoicing:** Candidate aggregates around `Cart` (`ACTIVE`/`EXPIRED`/`CONVERTED` lifecycle), `BuyerCreditAccount`, `Order` (fulfilment lifecycle, channel approval state, `OrderDispute`), and `Invoice` (`InvoicePaymentRecord`, `CreditNote`, overdue escalation).
- **Group Purchasing:** Candidate aggregate around `BuyingGroup` (`FORMING` through `FULFILLED`/`ARCHIVED`, `BulkPurchaseRequest`, `SellerGroupOffer` voting, and upfront-settled individual member commitments).
- **Field Sales Enablement & Territory Operations:** Candidate aggregates around `MeetingRequest` (`PostMeetingLog`), `ProductOutreachThread`, `Opportunity` (7-stage pipeline), `Territory`, `Location` (provisioning, assignments, `Order` approval queue), and `Visit`.

---

## 7. Resolved Product Decisions (`Q15`–`Q24`)
| ID | Decision Summary | Applied To |
|---|---|---|
| **Q15** | Guest Buyers pay upfront via the Payment Provider (no `Net` credit terms) at `Customer` pricing and receive a secure emailed tracking/invoice/dispute link. | `US-004`, `US-086`, `US-144` |
| **Q16** | `Location Buyer` is not a 5th self-selectable role; portal access is granted automatically when a Wholesaler Admin invites/links an account to a `Location`. | `US-056`, `US-125`–`US-128`, `US-145` |
| **Q17** | `Pending Wholesaler Approval` orders soft-check stock and credit at submission; hard reservation (`quantityReserved`) and credit consumption (`creditUsed`) execute atomically upon Admin approval. | `US-122`, `US-126`, `US-127`, `US-134` |
| **Q18** | Commercial `DISPUTED` orders resolve via Seller proposal (credit note/replacement) or Moderator adjudication, and pause `OVERDUE` invoice escalation while open. | `US-077`, `US-078`, `US-087`, `US-142` |
| **Q19** | Administrator suspension (`US-048`) cascades across commercial roles (hiding listings/posts, pausing affiliations, blocking new orders) while keeping in-flight orders/invoices open to settlement. | `US-048`, `US-139` |
| **Q20** | Consumer `BuyingGroup` commitments require upfront Payment Provider settlement (or `Due on Receipt` invoice) before the consolidated order is released. | `US-108`, `US-110` |
| **Q21** | Each `ProductListing` carries a configurable `vatRate` (default 23% for Ireland), and `buyerVatNumber` is optional on invoices for non-VAT-registered Customers. | `US-062`, `US-075`, `US-110` |
| **Q22** | Sellers configure delivery regions and shipping rules; Wholesalers configure default (and per-Location) Minimum Order Values (MOV). | `US-082`, `US-086`, `US-122`, `US-126`, `US-145`, `US-148` |
| **Q23** | Product variants and auto-calculated incoming stock are deferred out of the Iteration 5 inventory panel. | `US-070` |
| **Q24** | Concrete defaults locked: cart soft expiry 7 days / hard expiry 30 days (`US-089`); loan due-soon reminder 24h (`US-018`); `OI-01` 48h (`US-047`); `OI-03` 72h (`US-045`); `OI-02`/`OI-05` 7 years (`US-044`, `US-048`); `BR-NEW-005` Top 5 with combined cap 10 (`US-096`, `US-097`). | `US-018`, `US-044`, `US-045`, `US-047`, `US-048`, `US-089`, `US-096`, `US-097` |

---

## Missing Information Report
| # | Gap | Section Affected | Assumption Made | Risk if Wrong |
|---|---|---|---|---|
| 1 | MoSCoW priorities were not explicitly stated in the source backlog for Marketplace Full Edition (`IA-*`, `CD-*`, `SM-*`, `CT-*`, `CA-*`, `US-D*`, `US-CX*`, `US-NEW-*`, `GP-*`, `SE-*`), Sales Territory (`ST-*`), and R2 Sharing stories (`US-37`/`US-42`, `US-49`/`US-43`). | Section 3 (`US-004`, `US-037`, `US-049`, `US-050`, `US-056`–`US-138`) | Assigned MoSCoW priorities `(inferred)` based on stage foundationality: core identity, catalogue, stock, checkout, invoicing, and primary role dashboards marked `Must`; extensions, group buying, field sales, territories, and R2 email notifications marked `Should`; commission capture (`US-049`) marked `Could`. | Downstream release slicing or MVP/iteration scope prioritisation may misalign with commercial launch commitments if a `Should` story is legally or operationally `Must`. |
| 2 | Story statements (`As a / I want / So that`) were omitted in the source document for the rebuilt dashboard stories (`US-D01`, `US-D02`, `US-D03`, `US-D05`) and all 20 Sales Territory stories (`ST-001`–`ST-020`). | Section 3 (`US-061`, `US-079`, `US-091`, `US-100`, `US-118`–`US-128`, `US-130`–`US-138`) | Synthesised user-centric `As a / I want / So that` statements `(inferred)` directly from each story's bounded context, actor, and explicit acceptance criteria. | If an actor's underlying business motivation differs from the inferred goal statement, UX framing or acceptance test focus could be slightly skewed. |
| 3 | Base acceptance criteria were noted as lost in the source document for the rebuilt dashboard stories (`US-D01` / `US-061` and `US-D02` / `US-079`). | Section 3 (`US-061` AC6, `US-079` AC7) | Added baseline behavioural criteria `(inferred)` for active left-rail state persistence (`US-061`) and zero-count empty-state column stability on the Wholesaler attention panels (`US-079`). | Minor UI layout expectations on empty dashboard panels or rail highlighting may require adjustment during UI design. |
| 4 | Multi-seller checkout credit-limit rejection rule (`US-086` / `CT-002` Decision Q13) noted "if any seller's limit is exceeded nothing is placed (assumption to confirm)". | Section 3 (`US-086` AC5) | Retained the all-or-nothing credit check across all sellers in a multi-seller checkout submission `(inferred)` to stay consistent with the all-or-nothing stock rule (`BR-026-005`). | If business stakeholders prefer partial order placement for sellers whose credit limits are not exceeded, checkout failure recovery flows will need to split valid sellers from blocked sellers. |
| 5 | Platform payment commission rate (`D-03` in `US-049`) remains a configurable business parameter with 0% MVP default. | Section 3 (`US-049`) | Retained as a configurable domain parameter (`0%` default at launch) rather than hard-coding a commercial fee percentage. | Commercial fee structure will need to be set by operations before enabling commission capture. |
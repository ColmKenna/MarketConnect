# Iteration 4 — Commercial roles and account controls

[Roadmap](README.md) · [Iteration 3](03-skills-and-community-projects.md) · [Iteration 5](05-seller-catalogue-and-stock.md) · [Coverage](coverage.md)

**One account can switch commercial roles while retaining its sharing identity.**

8 stories · 35 acceptance criteria · L estimated effort

Requires account and suspension controls. Establish permissions before showing role actions. Check seller eligibility again in 5–6, affiliations in 8 and Customer home in 9.

## Walkthrough

1. Select multiple roles, choose a default and switch while signed in. Compare navigation, permissions and profile details. Verify Location Buyer cannot be selected.
2. Try an incomplete seller profile and a Customer account. Check email preferences against mandatory service mail and consent. Compare temporary deactivation with closure.
3. Suspend and reinstate a Member. Repeat as listings, affiliations, orders and posts arrive. Check that suspension prevents new trade while existing obligations can settle.


## Story checklist

Open a story for its original wording and acceptance criteria. Check it off only after all applicable scenarios pass, including any later checks. An asterisk marks an inferred priority. Sizes are planning estimates.

- [ ] [US-037](#us-037) · Email notifications and preferences — Should\* · L
- [ ] [US-056](#us-056) · Select and Assign Roles to Account — Must\* · L
- [ ] [US-057](#us-057) · Switch Active Role Within a Session — Must\* · M
- [ ] [US-058](#us-058) · Manage Account Profile — Must\* · M
- [ ] [US-059](#us-059) · Deactivate or Close Account — Must\* · M
- [ ] [US-060](#us-060) · Commerce role permissions and role-switch propagation — Must\* · L
- [ ] [US-061](#us-061) · Authenticated User Navigation Chrome — Must\* · L
- [ ] [US-139](#us-139) · Cascade Member Suspension Across Commercial Roles — Must · M

## Checks that involve later stories

These scenarios refer to features in another stage. Verify the available behaviour now and revisit the linked part when both features exist. Some references describe exceptions.

| Original scenario | Related story | Recheck in |
|---|---|---|
| [US-139](04-commercial-roles-and-account-controls.md#us-139) AC1 | [US-149](09-customer-home-and-local-news.md#us-149) · Publish and Manage Local News Feed Updates | Iteration 9 |
| [US-056](04-commercial-roles-and-account-controls.md#us-056) AC3 | [US-067](05-seller-catalogue-and-stock.md#us-067) · Draft Product State for Incomplete Sellers | Iteration 5 |
| [US-056](04-commercial-roles-and-account-controls.md#us-056) AC3 | [US-072](06-discovery-and-seller-onboarding.md#us-072) · Profile Completeness as Listing Eligibility | Iteration 6 |

## Acceptance criteria

Numbers follow the source order within each story. The [coverage table](coverage.md) links to the original records.

### US-037

**Email notifications and preferences** · [Source](../marketconnect_product_elaboration.md#L354)

Delivery #53 · Source: US-42 · Stage: Iteration 4

**As a** Member, **I want** important events emailed to me with control over what I receive, **so that** time-critical matters reach me when I am not in the app.


- **AC1** **Given** an in-app alert is generated for my account and email notifications are enabled for that alert category, **When** the alert triggers, **Then** a corresponding email notification is sent to my registered email address.
- **AC2** **Given** I am viewing my notification preferences, **When** I toggle individual optional notification categories, **Then** each optional category can be enabled or disabled independently.
- **AC3** **Given** a mandatory service or security event occurs (G-09), **When** the platform dispatches the message, **Then** the service email is sent regardless of my optional notification preferences and cannot be disabled.
- **AC4** **Given** the platform dispatches any non-service email, **When** recipient eligibility is checked, **Then** the email complies strictly with the privacy and marketing consent recorded at registration (`US-002` / `US-03`).

### US-056

**Select and Assign Roles to Account** · [Source](../marketconnect_product_elaboration.md#L559)

Delivery #54 · Source: IA-003 · Stage: Iteration 4

**As an** email-confirmed user (Member), **I want** to select one or more commercial roles (Wholesaler, Retailer, Salesperson, Customer), **so that** the platform surfaces capabilities relevant to my commercial activities.

*(Amended by Decision Q7: the Salesperson role prompts for optional affiliation with one or more Wholesalers. Per Decision Q16, `Location Buyer` is not self-selectable here—it is granted automatically when a Wholesaler Admin links an account to a `Location` via `US-145`.)*


- **AC1** **Given** I have confirmed my email address, **When** I reach the role selection screen, **Then** I see all 4 commercial roles (Wholesaler, Retailer, Salesperson, Customer) with plain-English descriptions of each.
- **AC2** **Given** I am selecting roles on the role selection screen, **When** I select multiple roles, **Then** I am required to designate one of my selected roles as my default active role for the session.
- **AC3** **Given** I have selected the Wholesaler or Retailer role, **When** I seek full commercial access (discoverability and active listing eligibility), **Then** I must complete my business profile (business name, VAT number, and business address) before full commercial access is unlocked (`US-067`, `US-072`).
- **AC4** **Given** I select the Salesperson role, **When** the role setup flow runs, **Then** I am prompted for optional affiliation with one or more Wholesalers; whereas if I select Customer, I proceed directly to the marketplace home.
- **AC5** **Given** I have already completed initial role selection, **When** I navigate to Account Settings later, **Then** I can add additional commercial roles to my account at any time.

### US-057

**Switch Active Role Within a Session** · [Source](../marketconnect_product_elaboration.md#L570)

Delivery #55 · Source: IA-005 · Stage: Iteration 4

**As a** multi-role user (Member holding two or more commercial roles), **I want** to switch my active role within a single session, **so that** I can perform actions under different roles without re-authenticating.


- **AC1** **Given** my account holds two or more commercial roles, **When** I view the navigation header chrome (`US-061`), **Then** a role switcher control is available to me.
- **AC2** **Given** I open the role switcher and select a different assigned role, **When** the switch executes, **Then** my dashboard and navigation rail immediately refresh to reflect the newly selected role's capabilities.
- **AC3** **Given** I have built session context under my current role (such as an active cart or search filters), **When** I switch to another role and subsequently switch back to the original role within the session, **Then** my per-role session context is preserved and restored.
- **AC4** **Given** my account holds only a single role, **When** the navigation header renders, **Then** the role switcher control is not displayed.
- **AC5** **Given** I am in the middle of an uncommitted transaction flow (such as checkout or form submission), **When** I attempt to switch my active role, **Then** a warning is displayed requiring my explicit confirmation before switching.

### US-058

**Manage Account Profile** · [Source](../marketconnect_product_elaboration.md#L580)

Delivery #56 · Source: IA-007 · Stage: Iteration 4

**As an** authenticated user (Member), **I want** to view and update my account profile and business details, **so that** my information remains accurate.


- **AC1** **Given** I navigate to my Profile page, **When** the page loads, **Then** it displays and allows editing of my full name, email address, and role-specific business details (business name, VAT number, business address).
- **AC2** **Given** I edit my email address on my Profile page and save, **When** the update is submitted, **Then** re-confirmation of the new email address is required before the new address takes effect on my account.
- **AC3** **Given** I edit my role-specific business profile details and save, **When** the changes are persisted, **Then** an audit entry with a timestamp is recorded for the business profile change.
- **AC4** **Given** I want to change my account password from my Profile or Account Settings page, **When** I submit a new password, **Then** I must first provide my current password for verification before the change is accepted.

### US-059

**Deactivate or Close Account** · [Source](../marketconnect_product_elaboration.md#L589)

Delivery #57 · Source: IA-010 · Stage: Iteration 4

**As an** authenticated user (Member), **I want** to deactivate or permanently close my account, **so that** I can stop using the platform with my data handled correctly.

*(Note: Per Decision Q3, extends `US-009` / `US-37` rather than creating a second way to leave.)*


- **AC1** **Given** I choose to temporarily deactivate my account, **When** deactivation is confirmed, **Then** my profile and listings are hidden from the platform immediately while my data is retained for 90 days before permanent deletion.
- **AC2** **Given** I choose to permanently close my account, **When** I initiate closure, **Then** a confirmation step is presented warning me about permanent data loss and anonymisation (`US-009`).
- **AC3** **Given** I have active commercial orders, outstanding unpaid invoices, active sharing exchanges, open claims, or unreturned loans, **When** I attempt to permanently close my account, **Then** closure is blocked and I am shown all open orders, invoices, exchanges, claims, or loans that must be resolved first.
- **AC4** **Given** all blocking items are resolved and I confirm permanent account closure, **When** the closure completes, **Then** I receive a transactional confirmation email and the closed account can never be reactivated.

### US-060

**Commerce role permissions and role-switch propagation** · [Source](../marketconnect_product_elaboration.md#L599)

Delivery #58 · Source: IA-008B · Stage: Iteration 4

**As an** authenticated multi-role user (or platform enforcing role-based access control), **I want** access controls enforced strictly according to my currently active commercial role on every request, **so that** role-specific boundaries are respected immediately across all screens and operations.

*(Split from `IA-008` Role-Based Access Control Enforcement.)*


- **AC1** **Given** my active role is Customer, **When** I attempt to access any Wholesaler-only screen or operation, **Then** access is denied.
- **AC2** **Given** my active role is Salesperson, **When** I attempt to access Group Purchasing negotiation tools, **Then** access is denied.
- **AC3** **Given** I switch my active role within a session (`US-057`), **When** any subsequent navigation or action is performed, **Then** the new active role's permissions are enforced immediately without requiring re-login.
- **AC4** **Given** any authenticated user makes an out-of-scope request for their active role, **When** access is denied, **Then** the rejection is permanently recorded in the security audit log.

### US-061

**Authenticated User Navigation Chrome** · [Source](../marketconnect_product_elaboration.md#L609)

Delivery #59 · Source: US-D01 · Stage: Iteration 4

**As an** authenticated user (Member in any active role), **I want** a consistent top navigation bar and role-specific left operational rail, **so that** I can switch roles, access notifications, search within my role context, and navigate my core workflows without clutter `(inferred)`.


- **AC1** **Given** I am logged into the platform in any role, **When** the top navigation chrome renders, **Then** it displays a single unified account control featuring a role-coded visual indicator, and opening its panel presents my identity, Switch account/role (`US-057`), My Profile (`US-058`), Account Settings, and Sign Out (`US-055`).
- **AC2** **Given** I am viewing the top navigation chrome, **When** my active role changes or loads, **Then** the global search bar placeholder text adapts dynamically to reflect my active role's search scope.
- **AC3** **Given** I click the Notifications icon in the top navigation chrome, **When** the dropdown opens, **Then** it displays my recent notifications along with a "See all" link to my full activity/notifications view (`US-008`).
- **AC4** **Given** I view the left navigation rail in any active role, **When** the rail renders, **Then** it contains strictly role-specific operational entries (4 entries per role), while My Profile and Account Settings are accessible exclusively via the top-right account control.
- **AC5** **Given** my active role is Retailer or Customer, **When** the left navigation rail and top chrome render, **Then** there is no Cart entry in the left rail and the top-chrome cart icon serves as the sole cart entry point.
- **AC6** **Given** I navigate between operational screens within my active role `(inferred)`, **When** each screen loads, **Then** the currently active left-rail entry is visually highlighted and the top navigation chrome remains persistent across views `(inferred)`.

### US-139

**Cascade Member Suspension Across Commercial Roles** · [Source](../marketconnect_product_elaboration.md#L491)

Stage: Iteration 4 · Decision: Q19

**As an** Administrator, **I want** suspending a Member (`US-048`) to also restrict their commercial marketplace activity without stranding in-flight orders or invoices, **so that** suspended accounts cannot continue trading on the commercial side of the shared spine.


- **AC1** **Given** a Member holding one or more commercial roles (`Wholesaler`, `Retailer`, `Salesperson`, `Customer`) is suspended (`US-048`), **When** the suspension takes effect, **Then** all of their published `ProductListings` and news feed posts (`US-149`) are hidden from discovery, their `Salesperson` affiliations are temporarily suspended, and they are blocked from placing new orders, submitting group bids, or joining/initiating `BuyingGroups`.
- **AC2** **Given** a suspended user has open `Orders` (`PLACED`, `PROCESSING`, `DISPATCHED`) or unpaid `Invoices`, **When** the suspension takes effect, **Then** existing orders and invoices remain open so counterparties can complete fulfilment, record payment, or raise a dispute, and affected counterparties are notified.
- **AC3** **Given** a suspended user is subsequently reinstated (`US-048`), **When** reinstatement completes, **Then** their commercial role access is restored, while previously hidden `ProductListings` remain `PAUSED` until the seller explicitly reactivates them.

# M1 — Join and sign in

[MVP plan](README.md) · [M2 · Recover or delete an account](02-account.md)

**A Visitor can become a Member, reach the sharing home and sign out safely.**

## Starting point

Start with the existing identity service. The new work connects it to the member app and gives a Member a sharing profile. Registration is one journey covering both US-002 and US-051.

## Demonstration

1. Register with consent and the age assertion. Try signing in before confirmation. Resend the email, try the old link and use the new one. Check the profile remains unverified.
2. Open a protected destination while signed out. Sign in, check the return destination and sign out. Retry a restricted action under the wrong permissions and check the audit record.

## Checks across increments

Use the sharing home for the first sign-in. Repeat with a real listing in M6. Use a second Member to check profile visibility. Email confirmation alone must allow requests when M6 arrives.

## Acceptance checklist

24 criteria · L relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-051](../00-mvp.md#us-051) · Register a New Account

- [ ] **AC1** **Given** I am on the registration form, **When** the form renders, **Then** it includes fields for full name, email address, password, and confirm password, along with a mandatory privacy consent checkbox and 18+ age assertion (`US-002`).
- [ ] **AC2** **Given** I enter valid registration details and required consents, **When** I submit the registration form, **Then** an unconfirmed account is created and a transactional email confirmation message is triggered to my email address.
- [ ] **AC3** **Given** I submit an email address that already belongs to an existing account, **When** the registration request is processed, **Then** the submission is rejected without creating a second account.
- [ ] **AC4** **Given** I enter a password that fails complexity rules (minimum 8 characters, at least 1 number, and at least 1 special character), **When** I attempt to submit, **Then** inline validation errors are displayed without clearing the rest of the form fields.
- [ ] **AC5** **Given** the password and confirm-password fields do not match, **When** I submit the form, **Then** a clear mismatch error is displayed and submission is blocked.

### [US-002](../00-mvp.md#us-002) · Create an account (Member registration on shared spine)

- [ ] **AC1** **Given** I am a Visitor on the registration page, **When** I submit all required registration details, **Then** my account is created in an unverified state, I can browse and request listings once email-confirmed, and my unverified status is visible to other Members.
- [ ] **AC2** **Given** I am submitting registration details, **When** the details match an existing registered account, **Then** registration is refused without creating a duplicate account and I am offered account recovery options.
- [ ] **AC3** **Given** my account has been created but not yet identity/address-verified by an Administrator, **When** another Member views my profile, **Then** a "not-yet-verified" status indicator is displayed on my profile.
- [ ] **AC4** **Given** I am completing registration (D-16), **When** I submit the registration form without asserting that I am 18 years of age or older, **Then** registration is blocked until the 18+ age assertion is confirmed.
- [ ] **AC5** **Given** I am completing registration (G-12), **When** the form is presented, **Then** the privacy notice is displayed and my explicit privacy consent is recorded before the account is created.

### [US-052](../00-mvp.md#us-052) · Verify Email Address (Email Confirmed)

- [ ] **AC1** **Given** I have received a valid, unexpired email confirmation link, **When** I click the link, **Then** my account is marked as email-confirmed (`emailVerified=true`) and I am redirected to role selection (or the sharing home in MVP prior to Iteration 4).
- [ ] **AC2** **Given** an email confirmation link is more than 24 hours old, **When** I click the expired link, **Then** I am informed the link has expired and prompted to request a new confirmation email.
- [ ] **AC3** **Given** my email address has already been confirmed using a link, **When** I click the already-used link again, **Then** an "already confirmed" message is displayed together with a link to log in.
- [ ] **AC4** **Given** I request a resend of the confirmation email, **When** the new email is generated, **Then** all previously issued confirmation links for my account are immediately invalidated, and my account remains blocked from logging in until a valid link is clicked.

### [US-053](../00-mvp.md#us-053) · Log In to the Platform

- [ ] **AC1** **Given** I have an email-confirmed account and enter valid email and password credentials, **When** I submit the login form, **Then** my session is authenticated and I am redirected to my active role dashboard (or my return destination if signing in from an authenticated redirect).
- [ ] **AC2** **Given** I enter an invalid email or incorrect password, **When** I submit the login form, **Then** a generic authentication error is returned without disclosing which field was incorrect.
- [ ] **AC3** **Given** five consecutive failed login attempts occur against my account, **When** the fifth failure is recorded, **Then** a 15-minute account lockout is triggered and a security notification email is sent to my registered email address.
- [ ] **AC4** **Given** my account has not yet completed email confirmation (`US-052`), **When** I attempt to log in, **Then** login is blocked and I am presented with an option to resend the confirmation email.
- [ ] **AC5** **Given** I log in without selecting "Remember me", **When** I close my browser, **Then** my session expires on browser close; whereas if I select "Remember me", my session persists for up to 30 days.

### [US-046](../00-mvp.md#us-046) · Authenticated-route protection and out-of-scope request rejection

- [ ] **AC1** **Given** an unauthenticated user attempts to navigate to any authenticated route, **When** the request is intercepted, **Then** the user is redirected to the login page and automatically returned to the originally requested route after signing in.
- [ ] **AC2** **Given** any user submits a request that is out of scope for their current permissions, **When** the platform evaluates the request, **Then** access is denied and the attempt is permanently recorded in the security audit log.

### [US-055](../00-mvp.md#us-055) · Log Out and Session Expiry

- [ ] **AC1** **Given** I am logged in on any page, **When** I select the Log Out action, **Then** my session is immediately invalidated and I am redirected to the login page.
- [ ] **AC2** **Given** I have an authenticated session (including one with "Remember me" enabled), **When** 30 days of inactivity elapse, **Then** the session automatically expires.
- [ ] **AC3** **Given** my session has expired due to inactivity, **When** I next navigate to or interact with an authenticated page, **Then** I am redirected to the login page.

# M2 — Recover or delete an account

[MVP plan](README.md) · [M1 · Join and sign in](01-join.md) · [M3 · Publish and find nearby listings](03-discover.md)

**A Member can regain access or permanently leave while the account has no outstanding obligations.**

[US-0057 · UX and scenarios](02-account/story.md) · [Implementation plan](02-account/implementation-plan.md) · [Traceability](02-account/traceability.md)

## Starting point

M1 provides accounts, sessions and transactional mail. Reuse those paths for recovery and closure before Members start leaving a sharing history.

## Demonstration

1. Request resets for known and unknown addresses. Compare the messages. Reset from one browser and check that another signed-in session has ended.
2. Try an expired link and a reused link. Delete an eligible account and check the confirmation reaches its former address after erasure.

## Checks across increments

Only an account without history can be demonstrated fully here. Recheck anonymisation with conversations in M7 and reviews in M8. Enforce the deletion block from the first accepted exchange in M7.

## Acceptance checklist

7 criteria · M relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-054](../00-mvp.md#us-054) · Reset Forgotten Password

- [ ] **AC1** **Given** I am on the forgot-password page, **When** I submit any email address (whether registered on the platform or not), **Then** the page always displays the exact same confirmation message so that account enumeration is prevented.
- [ ] **AC2** **Given** I click a valid password reset link from my inbox, **When** the reset page loads, **Then** I am presented with a form that accepts a new password meeting the platform complexity requirements (`US-051`).
- [ ] **AC3** **Given** I submit a valid new password on the reset form, **When** the password reset succeeds, **Then** all existing active sessions for my account are immediately invalidated and I am redirected to the login page.
- [ ] **AC4** **Given** a password reset link is more than 1 hour old or has already been used to reset a password, **When** I click the link, **Then** the link is rejected with an error prompting me to request a new reset link.

### [US-009](../00-mvp.md#us-009) · Delete my account

- [ ] **AC1** **Given** I have no active exchanges, open claims, or unreturned loans, **When** I confirm account deletion, **Then** my account is closed, my personal data is erased, and my past platform contributions (such as reviews) are anonymised.
- [ ] **AC3** **Given** my account has been deleted, **When** other Members view past exchanges, conversations, or reviews involving me, **Then** I appear only as an anonymised former member.
- [ ] **AC4** **Given** my account deletion is accepted, **When** the erasure process completes within the statutory period, **Then** a transactional confirmation email is sent to my former email address (permitted despite D-17).

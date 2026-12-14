# M6 — Request a listing and manage expiry

[MVP plan](README.md) · [M5 · Report a problem and resolve it](05-moderate.md) · [M7 · Accept, negotiate or cancel](07-agree.md)

**A Seeker can ask for a listing and a Sharer can assess or decline the request. Unanswered requests expire.**

## Starting point

M1 and M3 provide registration and discovery. M4 and M5 supply activity, alert destinations and suspension controls. Finish the request lifecycle before opening private conversations.

## Demonstration

1. Start from a filtered search. Dismiss the join prompt, then repeat and register. Return to the listing and request it with purpose and timing. Check both activity views, trust details and the effect of a material edit.
2. Decline one request. Leave another unanswered, test the seven-day default and a custom window, and accept a weekly nudge. Try submitting after availability changes.

## Checks across increments

Check suspended Members cannot request. Keep expiring alerts prominent until resolved. Acceptance and the private exchange arrive together in M7. Repeat submission with an overdue loan in M9.

## Acceptance checklist

11 criteria · M relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

### [US-003](../00-mvp.md#us-003) · Be prompted to join at the point of acting

- [ ] **AC1** **Given** I am browsing a listing while signed out, **When** I attempt to request the listing (conversations open strictly post-acceptance per `US-015`), **Then** I am prompted with an explanation of what registration unlocks and, upon completing registration and sign-in, I am returned directly to that listing.
- [ ] **AC2** **Given** I have entered a location and applied search filters while signed out and triggered a registration prompt, **When** I abandon or dismiss the registration flow, **Then** I am returned to my browsing view with my previously selected location and filters retained.

### [US-013](../00-mvp.md#us-013) · Request a listing

- [ ] **AC1** **Given** I am viewing an available listing and have no overdue loans, **When** I submit a request stating my purpose and proposed timing, **Then** the Sharer is alerted and the request appears in my activity view.
- [ ] **AC3** **Given** I am composing a request for a listing, **When** the listing becomes unavailable before I submit, **Then** I am informed that the listing is no longer available and the request is not created.
- [ ] **AC4** **Given** I am submitting a request (D-08), **When** I specify a custom request expiry window, **Then** my Seeker-set expiry window overrides the 7-day default.
- [ ] **AC5** **Given** my open request is approaching its expiry window (D-08), **When** the weekly nudge threshold is reached, **Then** I receive a nudge alert and confirming it extends the request expiry by one week.

### [US-014](../00-mvp.md#us-014) · Respond to a request

- [ ] **AC1** **Given** I have received a request against one of my listings, **When** I open the request to review it, **Then** the requesting Seeker's verification status, reputation summary, vouches, and approximate distance (`US-010`) are visible.
- [ ] **AC3** **Given** I am reviewing an open request, **When** I decline the request, **Then** the Seeker is alerted and my listing remains available to others.
- [ ] **AC4** **Given** a request has remained open without a response (D-08), **When** its expiry window (default 7 days, or Seeker-set) passes, **Then** the request automatically expires and the Seeker is alerted.

### [US-008](../00-mvp.md#us-008) · View my in-app activity and alerts

- [ ] **AC4** **Given** an alert represents a time-critical condition (such as an overdue loan or expiring request), **When** it renders in my activity view, **Then** it is visually distinguished from standard alerts and persists prominently until the underlying condition is resolved.

### [US-016](../00-mvp.md#us-016) · Edit a listing

- [ ] **AC2** **Given** my listing has open requests from Seekers, **When** I save a material change to the listing, **Then** all Seekers with open requests against that listing are alerted to the change.

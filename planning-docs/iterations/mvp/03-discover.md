# M3 — Publish and find nearby listings

[MVP plan](README.md) · [M2 · Recover or delete an account](02-account.md) · [M4 · Verify a Member and notify them](04-verify.md)

**A Sharer can publish an item or produce and another person can find it without learning a private address.**

[US-0058 · UX and scenarios](03-discover/story.md) · [Implementation plan](03-discover/implementation-plan.md) · [Traceability](03-discover/traceability.md)

## Starting point

**M3 complete** · [All six tasks and 15 scenarios passed on merged main](03-discover/traceability.md). The three open parent criteria retain follow-up checks for trust data, request summaries and additional filters.

M1 supplies the Sharer and public profile. The member app needs its first listing and search views. Keep location, visibility and expiry rules consistent across both listing types.

## Demonstration

1. Publish a tool and a quantity of produce. Search from two places as a Visitor, widen a quiet search and inspect exactly what the card and detail reveal. Repeat as a Member with and without a location.
2. Change listing details, mark the tool unavailable and let the produce pass its spoil-by date. Compare the public results with the Sharer’s profile.

## Checks across increments

Show verification changes after M4, compare request summaries in M6 and revisit ratings after M8. A manually unavailable item disappears from search. M9 covers the distinct on-loan case.

## Acceptance checklist

13 criteria · L relative effort. Story links open the original requirements and notes. Use the [shared checks](README.md#shared-checks) where a scenario depends on a later feature.

**Approved M3 scope** · Search includes keywords, Items and Produce. US-012 AC1 defers time/skills until supported and availability filtering to M9. The original criteria below remain unchanged.

### [US-007](../00-mvp.md#us-007) · List surplus produce

- [x] **AC1** **Given** I am a signed-in Member, **When** I publish a surplus produce listing with a quantity and a spoil-by date, **Then** the produce listing becomes discoverable to nearby Seekers.
- [x] **AC2** **Given** my surplus produce listing is active, **When** the spoil-by date passes, **Then** the listing automatically stops appearing in search and browse results.

### [US-011](../00-mvp.md#us-011) · List an item for lending

- [x] **AC1** **Given** I am a logged-in Member, **When** I publish an item listing with a description, photographs, and a general pickup area, **Then** the item becomes discoverable to nearby Seekers.
- [x] **AC2** **Given** I have an active item listing, **When** I mark the listing as unavailable, **Then** it is removed from search results while remaining visible on my profile.

### [US-016](../00-mvp.md#us-016) · Edit a listing

- [x] **AC1** **Given** I am the owner of a published listing with no active loan lock on the edited fields, **When** I edit the description, photographs, quantity, pickup area, or dates and save, **Then** the updated details are published immediately.

### [US-001](../00-mvp.md#us-001) · Browse local listings without an account

- [x] **AC1** **Given** I am not signed in and I enter a location, **When** the listings search executes, **Then** active listings near that location are displayed ordered by distance from the entered location.
- [ ] **AC2** **Given** I am viewing local listings as a Visitor, **When** a listing card or detail is displayed, **Then** the Sharer is shown only by display name, reputation summary, and approximate area, and their exact address or contact details are never exposed.
- [x] **AC3** **Given** I am not signed in and I enter a location with no nearby listings, **When** the search completes, **Then** I am told the area is currently quiet and offered an option to search a wider radius.

### [US-012](../00-mvp.md#us-012) · Search listings by proximity and kind

- [ ] **AC1** **Given** I am signed in with a location set, **When** I search listings, **Then** results are ordered by distance and can be filtered by listing kind (item, produce, time/skills) and availability.
- [x] **AC2** **Given** I am viewing search results, **When** I widen the search radius, **Then** more distant listings within the new radius are included along with their approximate distance.

### [US-010](../00-mvp.md#us-010) · See distance alongside trust signals

- [ ] **AC1** **Given** both I and a counterparty have locations set, **When** I view the counterparty's summary on a listing, request, or profile, **Then** their approximate distance from me is displayed alongside their verification status, reputation score, and vouches.
- [x] **AC2** **Given** a counterparty's distance is displayed (BR-01), **When** I view it anywhere on the platform, **Then** the distance is presented only as an approximation and never reveals a precise street address.
- [x] **AC3** **Given** I have not set a location on my profile, **When** I view a counterparty summary, **Then** the distance indicator is omitted and I am prompted once to set my location.

---
id: US-0058
slug: 03-discover
title: Publish and find nearby listings
status: Done
requirements_revision: 1
actor: member
other_actors: [visitor]
bounded_context: sharing
touches: [identity-access]
source_ref: [US-007, US-011, US-016, US-001, US-012, US-010]
created: 2026-12-15
updated: 2026-12-15
---

# Publish and find nearby listings: UX & User Stories

**Generated** 15 December 2026 · **Bounded context** Sharing
**Primary user** Member · **Scope** Publish, manage and find local offers while keeping private details out of public views.

[M3 checklist](../03-discover.md) · [Source stories](../../00-mvp.md) · [Shared checks](../README.md#shared-checks) · [Implementation plan](implementation-plan.md) · [Traceability](traceability.md)

## 1. Bounded Context & Scope

### Bounded context

Sharing owns the profile, the listing and the rules that determine what a neighbour can see.

- **Sharer** — the Member who owns an offer.
- **Seeker** — a person looking for an offer, signed in or browsing as a Visitor.
- **Listing** — an item to lend or surplus produce to share.
- **Locality** — a named town or area with a common centre for distance calculations.
- **Pickup area** — the locality saved on one listing.
- **Search origin** — the locality chosen for this search, initially the saved locality if available.
- **Profile location** — the Member’s optional saved locality for distances between Members.
- **Spoil-by date** — the final Irish calendar day on which produce can be offered.

[Identity & Access](../01-join/story.md) supplies a confirmed Member session. Sharer and Seeker describe participation without new roles. [Account closure](../02-account/story.md) consumes Sharing’s erasure acknowledgement. Later requests and loans consume listing information.

### Scope

- Include Discover, listing detail, create/edit, Visitor preview, My listings and Member profile. Preserve private profile behaviour.
- Exclude permanent removal by the Sharer, precise addresses, GPS entry, requests, loan locks, renewals of expired produce and new trust calculations.
- Defer verification changes to M4, request summaries to M6, reputation changes to M8 and availability filtering and loan distinctions to M9. Add time/skills filtering when that kind exists.
- Assume an approved locality catalogue and private image storage can be supplied. The examples below use controlled distances. No real-world distance is asserted.

## 2. Personas

### Aoife — Member as Sharer

Aoife has a drill and 2.5 kg of apples. She knows where she can meet someone. She wants to check exactly what strangers will see, change her plans quickly and avoid advertising spoiled food.

### Dara — Member as Seeker

Dara normally searches near home but sometimes collects near work. He wants to judge travel and trust independently without accidentally changing his saved location.

### Maeve — Visitor as Seeker

Maeve knows the town she can reach. She wants to see whether joining is worthwhile, inspect an offer without signing in and decide for herself how far to travel.

## 3. Flow Sketch

```mermaid
flowchart TD
    V[Visitor or Member] --> D[Discover]
    D --> S[Select locality, kind, keyword and radius]
    S --> R{Search outcome}
    R -->|Invalid locality or service error| E[Correct or retry with choices retained]
    E --> S
    R -->|Quiet| Q{Below 100 km?}
    Q -->|Yes, offer next radius| S
    Q -->|No, change search| S
    R -->|Matches| C[Cards nearest first]
    C --> L[Listing detail]
    L -->|Gone or back| D
    L -->|Member only| P[Sharer profile]
    M[Member] --> O[Own profile]
    O -->|Save locality| D
    M --> A[My listings]
    A -->|New or editable| F[Create or edit]
    F --> B{Valid fields and photos?}
    B -->|No, retain inputs| F
    B -->|Yes| N{New or sensitive change?}
    N -->|Yes| H[Visitor preview]
    H -->|Revise| F
    H -->|Confirm| W[Check session, ownership and state]
    N -->|No| W
    A -->|Toggle availability| W
    W -->|Denied or expired| X[No change, explain next step]
    W -->|Save failed, retry| F
    W -->|Saved| A
    A -->|Expired produce| Y[Read only, create another listing]
    Y --> F
```

Proposed M3 interactions use the existing app and Sharing database. Catalogue and photo responsibilities are logical participants. Their deployment is undecided.

```mermaid
sequenceDiagram
    actor Owner as Sharer
    participant App as MarketConnect.App
    participant Auth as MemberAuthentication
    participant Places as Localities (proposed)
    participant Images as Photo processing (proposed)
    participant DB as MarketConnectDb
    actor Reader as Visitor or Member
    Owner->>App: Start publication or edit
    App->>Auth: Check confirmed session
    App->>DB: Resolve owner and existing listing if editing
    alt Missing authority
        App-->>Owner: Deny change or offer sign-in
    else Eligible owner
        App->>Places: Resolve pickup locality
        opt New photographs
            App->>Images: Validate and strip metadata privately
        end
        alt Invalid or processing failed
            App-->>Owner: Explain correction or retry
        else Valid
            opt New or sensitive edit
                App-->>Owner: Render Visitor view
                Owner->>App: Confirm reviewed version
            end
            App->>Auth: Recheck session on submit
            App->>DB: Save only if owner, state and review still valid
            alt Committed
                DB-->>App: Updated listing
                App-->>Owner: Show current status in My listings
            else Stale or denied
                App-->>Owner: Explain why no change was made
            else Write failed
                App-->>Owner: Retain edits for retry
            end
        end
    end
    Reader->>App: Search or open detail
    opt Member view requested
        App->>Auth: Establish current Member access
    end
    opt Search
        App->>Places: Resolve temporary or saved origin
    end
    App->>DB: Read eligible listings for this surface and time
    alt Matches
        App-->>Reader: Return only allowed fields and photos
    else Empty or stale
        App-->>Reader: Offer search choices or return to results
    else Lookup or read failure
        App-->>Reader: Keep search and offer retry
    end
```

## 4. Design Decisions

| Decision | Alternative considered | Reason and accepted cost |
|---|---|---|
| Use locality centres and copy the default pickup area at creation | Precise pins or a live profile link | Neighbours can estimate travel without a home address. Rural estimates are coarse and owners must edit existing offers after moving. |
| Let Seekers widen explicitly and search temporarily | Automatic widening or saving | Preserves travel limits and preferences at the cost of an extra action. |
| Adapt one form to the selected kind | Show all fields at once | Keeps irrelevant lending or food questions out of the way. Changing kind before publication requires fresh validation. |
| Require Visitor preview on publication and sensitive edits | Preview every save or leave preview optional | Protects public content while keeping routine stock changes quick. A reminder and preview cannot detect every address in text or pixels. |
| Keep unavailable offers on Member profiles and expired offers owner-only | Delete or automatically renew | Owners can resume lending. Advertising produce after expiry requires fresh publication. |
| Separate public and Member summaries | One summary for everyone | Visitors can judge an offer without gaining profile access. Additional trust information requires sign-in. |

## 5. User Stories

### US-0058: Publish and find nearby listings

| Field | Value |
|---|---|
| Story | As Aoife, a Member, I want to share items and surplus produce with nearby people so they can discover my offers without learning my private address. |
| Priority | Must Have for M3 |
| Status | Done on local main at [68745df](traceability.md). |
| Dependencies | US-0056 profile and access conventions. Coordinate with US-0057 when closure is enabled. |

**Acceptance criteria**

The identifiers below belong to US-0058. The [13 original criteria](../03-discover.md#acceptance-checklist) retain their original wording and numbering. The table maps the M3 portion only.

| Source | M3 scenarios |
|---|---|
| US-007 AC1 / AC2 | AC-4, AC-5, AC-6, AC-7, AC-10 / AC-9 |
| US-011 AC1 / AC2 | AC-3, AC-5, AC-6, AC-7, AC-10 / AC-8, AC-14 |
| US-016 AC1 | AC-3, AC-5, AC-6, AC-7, AC-15 |
| US-001 AC1 / AC2 / AC3 | AC-10 / AC-5, AC-11 / AC-12 |
| US-012 AC1 / AC2 | AC-2, AC-10 / AC-12 |
| US-010 AC1 / AC2 / AC3 | AC-2, AC-13 / AC-3, AC-10, AC-13 / AC-1, AC-2 |

#### Location and publication

**AC-1 · Prompt once**

```gherkin
Given Dara has no saved locality and has never dismissed the location prompt
When he views Aoife’s profile
Then he sees no Member distance and one invitation to set a locality
When he dismisses it and signs in again on another device
Then the invitation stays dismissed and he can still save Maynooth on his own profile
```

**AC-2 · Separate a search from a preference**

```gherkin
Given Dara has saved Maynooth or has no saved locality
When he temporarily searches Celbridge
Then listings use Celbridge and his saved preference remains unchanged
And Member summaries use only saved profile locations
And an unrecognised locality offers correction without replacing a valid choice
```

**AC-3 · Publish an item with an independent pickup area**

```gherkin
Given Aoife has saved Maynooth and starts an item listing
When she reviews the pickup field
Then Maynooth is suggested and she may choose Celbridge instead
When she confirms the Visitor preview of "Drill", "Cordless drill", one photo and Celbridge
Then nearby Seekers can find the drill and My listings shows Available
And changing her profile locality later leaves the drill in Celbridge
And an owner without a saved locality must select a pickup area before publication
```

**AC-4 · Publish produce**

```gherkin
Given the Irish date is 15 December 2026
When Aoife confirms the preview for "Apples", "Cooking apples", Maynooth, 2.5 kg and 15 December 2026 without a photo
Then the offer is discoverable with its quantity, a placeholder and an Expires today warning
And the form also accepts 1 litre, 3 individual items or 2 bunches
And zero, negative or missing quantities, missing units and missing or past dates prevent publication
```

**AC-5 · Prevent accidental disclosure**

```gherkin
Given Aoife is creating or editing an offer and sees privacy reminders beside the description and photos
When she omits a title, description or pickup area, removes the last item photo or enters aoife@example.org or +353 87 123 4567 in the title or description
Then the form identifies the problem and keeps the remaining input without publishing
When a photo is unreadable or processing fails
Then she can replace it or retry and no original becomes public
When a valid photo with GPS metadata is processed
Then preview and published copies contain no embedded metadata, including GPS
```

**AC-6 · Review the exact public version**

```gherkin
Given Aoife creates an offer or changes its title, description, photos or pickup area
When she reaches the mandatory preview
Then she sees the Visitor card and detail with a choice to revise or confirm
And skipping confirmation or changing reviewed content prevents that version going live
When she confirms the current valid version
Then the published view immediately reflects the reviewed content
And changing only quantity, spoil-by date or availability requires no preview
```

**AC-7 · Save safely and retry**

```gherkin
Given 2 kg of apples are published and Aoife changes the quantity to 1 kg
When saving fails
Then Seekers still see 2 kg and Aoife sees her 1 kg edit and a retry action
When retry succeeds
Then Seekers see 1 kg immediately and there is only one offer
And a failed new publication leaves no public listing and keeps the work for retry
```

#### Availability and discovery

**AC-8 · Pause and resume**

```gherkin
Given Aoife has an available drill and unexpired apples
When she marks either offer Unavailable in My listings
Then it leaves search and browse but remains labelled Unavailable on her Member-facing profile and in My listings
And she can edit it without making it available
When she restores availability before any expiry
Then it returns to search and neither state offers permanent removal
```

**AC-9 · Enforce Irish expiry even while paused**

```gherkin
Given apples have a spoil-by date of 30 June 2026
When it is 23:59 in Ireland on 30 June
Then available apples are still discoverable with Expires today
When Irish midnight starts 1 July
Then both available and paused batches disappear from discovery and Member-facing profiles
And only Aoife sees them in My listings marked Expired
And even a previously opened form cannot extend or reactivate them
And she can start a new listing to advertise again
```

**AC-10 · Find nearby offers**

```gherkin
Given Maeve selects Maynooth from locality suggestions or Dara starts with Maynooth saved
And available offers lie at 0, 5, 10 and 11 km from its centre
When either opens the default search
Then the first three appear nearest first within 10 km, with "In your area" for Maynooth and "About 5 km away" for the second
When the Seeker combines Items and "cordless"
Then matching titles and descriptions are included and produce is excluded
And changing to All or Produce applies that choice with distance ordering preserved
And a second origin recalculates both inclusion and order using pickup locality centres
```

**AC-11 · Inspect an offer anonymously**

```gherkin
Given Maeve is signed out and Aoife has Private profile enabled
When Maeve opens a drill card and its detail without registering
Then the card shows the first photo, title, kind, short description, pickup locality and approximate distance
And detail shows all published photos and the full description
And produce shows quantity, unit and spoil-by date on both surfaces with a placeholder when no photo exists
And the only Sharer information is display name, reputation summary and approximate area
And neither response supplies private account fields, contact details, exact addresses, precise coordinates, verification, vouches or a profile link
And direct profile access still requires sign-in
```

**AC-12 · Widen deliberately**

```gherkin
Given Maeve searches for Produce matching "apples" within 10 km and the nearest match lies 18 km away
When the search completes
Then she sees a quiet-area message and an offer to widen to 25 km without automatic expansion
When she selects 25 km, then 50 km, then 100 km
Then each search preserves the locality, keyword and kind and includes matches up to that radius nearest first with approximate distances
And zero matches at 100 km offers a change of locality or filters with no wider option
```

**AC-13 · Compare travel and trust**

```gherkin
Given Dara and Aoife have saved localities 20 km apart and her drill pickup is 5 km from Dara
When Dara views its card and detail as a Member
Then he sees about 5 km for pickup and a link to Aoife’s profile
And her Member summary uses about 20 km alongside verification, reputation and vouches
And pickup and Member distances are clearly distinguished wherever both appear
When either profile lacks a location
Then the Member distance is omitted and no exact address or contact field is disclosed
And empty trust data never implies verification, a rating or a vouch
```

**AC-14 · Recover from stale results and errors**

```gherkin
Given Maeve has a filtered search open
When a listing becomes unavailable or expires before she opens its result
Then she sees that the offer is no longer available and can return to her search
And expired content and photos are withheld from other readers
When locality lookup or search fails
Then she sees a retry action with her choices intact instead of a quiet-area message
And while a search is pending she can tell it is still running
```

**AC-15 · Enforce ownership on every change**

```gherkin
Given Dara is not the owner of Aoife’s drill
When he requests her private preview, attempts to edit it or submits an availability change
Then he receives no private content, no change is saved and protected write denials follow the existing audit convention
When a Visitor attempts publication or Aoife’s session expires before confirmation
Then sign-in is required before publication and no change is made
And a failed session check cannot grant access or commit a pending change
```

**Edge cases addressed** · Keep status text readable without colour, show the selected origin and radius on narrow screens, preserve search choices on return and distinguish retryable failures from empty results. Keep unavailable offers labelled on signed-in profiles. Stale discovery links must never present them as available.

## 6. Requires Clarification

The original planning questions are retained below. The branch uses the [GeoNames Ireland extract](https://download.geonames.org/export/dump/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The embedded catalogue contains 8,276 county-qualified populated places keyed by GeoNames ID. Distances use locality centres with unrounded radius checks, whole kilometres for display and a minimum of 1 km for different localities.

Private SQL storage holds processed JPEGs. Up to five JPEG or PNG uploads of 6 MB and 16 million pixels each are accepted. Drafts expire after two hours. A cleanup job runs every 15 minutes. Kilograms and litres allow three decimal places. Items and bunches are whole quantities. See [verification limits](traceability.md#verification-limits) for remaining release checks.

| Question | Proposed assumption and evidence needed | Impact |
|---|---|---|
| Which localities and centres can be distributed? | Prefer an approved local catalogue with stable identifiers and disambiguating county names. Verify coverage and reuse terms. Use controlled fixtures for tests. | T-1, T-5. Blocks production catalogue selection. |
| Where do photos live? | Evaluate private storage in MarketConnectDb first. Check size limits, processing library, cleanup and retry behaviour before accepting uploads. | T-2, T-3. Blocks production photo handling. |
| How does closure remove new Sharing records? | Verify the M2 erasure path against listings, staged and published photos, locality and prompt state. Confirm no identifying content survives closure. | T-2, T-3. Blocks joint release with closure until proved. |
| What rounding and quantity rules apply? | Propose nearest whole km for display, exact centre distances for inclusion, decimal kg and litres, whole items and bunches. Agree boundary examples before tests. | T-3, T-5. Affects boundary assertions only. |

## 7. Recommended Next Steps

1. Use the [merged verification record](traceability.md) as the M3 baseline.
2. Recheck profile erasure against the complete M2 closure workflow when available.
3. Recheck deferred trust, requests and loan cases at their owning milestones.

### Repository touch map

Paths are relative to the repository root at `d7415e14ef4f`. Additions below are proposals.

| Observed evidence | Proposed responsibility |
|---|---|
| MarketConnect.App/MemberAuthentication.cs and MemberSessionFreshness.cs | Preserve folder-wide protection and freshness checks. Expose only explicit anonymous discovery reads. |
| MarketConnect.App/Pages/Index.cshtml and Profile.cshtml | Add discovery navigation, saved locality and labelled Member offers without exposing owner-only details. |
| MarketConnect.App/Program.cs and ProfileSchema.cs | Reuse SQL registration and migration readiness checks. Add discovery, editing and photo processing in the app. |
| MarketConnect.Domain/SharingProfile.cs and MarketConnect.Data/MarketConnectDbContext.cs | Extend Sharing storage with preferences, listings and lifecycle rules. |
| MarketConnect.App.Tests/SharingProfileTests.cs, MemberSessionFreshnessTests.cs and run-profile.cjs | Retain profile and session regressions. Add SQL, clock, access and browser scenarios. |
| MarketConnect.AppHost/AppHost.cs | Reuse MarketConnectDb. Revisit wiring only if storage needs another resource. |

### Revision history

**M4 transition, 2026-12-15** · [US-0059 AC-4–6 and AC-10](../04-verify/story.md#5-user-stories) govern behaviour from M4 onward. M3 AC-1–3, AC-10 and AC-13 describe the verified M3 baseline. On migration, the old locality becomes the search default only. Require an explicit residence for Member distances, keep pickup independent and show separately dated trust statuses to signed-in Members. Revalidate those assertions in M4. The M3 release evidence and revision remain unchanged.

| Date and time in Dublin | Revision | Change | Plan impact |
|---|---|---|---|
| 2026-12-15 15:57 | 1 | Recorded approved M3 scope and AC-1 through AC-15, including filter deferrals. | Initial decomposition for review. |
| 2026-12-15 16:05 | 1 | Approved six tasks and recorded initial evidence status. | Planned against unchanged requirements. |
| 2026-12-15 18:23 | 1 | T-1 through T-6 implemented at 40e238c and verified locally. | Awaiting merged verification. |
| 2026-12-15 18:28 | 1 | Fast-forwarded main and verified 68745df in a clean checkout. | Done. Requirements unchanged. |

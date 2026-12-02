# Story 3 — Browse Published Thematic Itineraries

> **As a** tourist, **I want** to browse the published thematic itineraries, **so that** I can find visit routes consistent with my interest.

## Acceptance Criteria & Implementation Status

| ID | Condition | Status |
|---|---|---|
| **AC01** | Public/tourist user can browse itineraries without requiring Editor privileges | Planned (no `[Authorize]` on public `GET` catalog endpoint) |
| **AC02** | Only `PUBLISHED` itineraries are returned; `DRAFT` itineraries are never exposed | Repository ready (`IItineraryRepository.GetByStatusAsync(ItineraryStatus.PUBLISHED)` + `IX_Itineraries_Status` index); Service & Controller endpoints not yet added |
| **AC03** | Tourist can filter published itineraries by theme (and optionally geographic area) | Planned (`theme` / `geographicArea` query parameters on `GET /api/itineraries/published`) |
| **AC04** | Selecting a published itinerary returns its details and ordered stops; accessing a `DRAFT` publicly is denied/hidden | Implemented on `GET /api/itineraries/{id}` and `GET /api/itineraries/{id}/stops` (`DRAFT` itineraries return `404` for non-`Editor` callers) |

---

## Sequence Diagram (`GET /api/itineraries/published`)

```mermaid
sequenceDiagram
    actor Tourist as Tourist / Client
    participant Ctrl as ItinerariesController
    participant Svc as ItineraryService
    participant Repo as ItineraryRepository
    participant DB as ItineraryDbContext (SQLite)

    Tourist->>Ctrl: GET /api/itineraries/published?theme=Architecture
    Ctrl->>Svc: GetPublishedAsync(theme, geographicArea)
    Svc->>Repo: GetByStatusAsync(ItineraryStatus.PUBLISHED)
    Repo->>DB: SELECT Itineraries + Stops WHERE Status = 'PUBLISHED'
    DB-->>Repo: Published Itinerary entities (with ordered Stops)
    Repo-->>Svc: IReadOnlyList<Itinerary>
    Svc->>Svc: Filter by theme / geographicArea & map to ItineraryDTO
    Svc-->>Ctrl: IReadOnlyList<ItineraryDTO>
    Ctrl-->>Tourist: 200 OK (JSON array of published itineraries)
```

---

## Current Architecture (S3 Readiness)

| Layer | Current State for S3 | What Remains for S3 |
|---|---|---|
| **Entities & DB** | `ItineraryStatus.PUBLISHED` exists; `Itineraries.Status` is stored as text with index `IX_Itineraries_Status` | No schema changes required |
| **Repository** | `IItineraryRepository.GetByStatusAsync(ItineraryStatus.PUBLISHED)` returns read-only (`AsNoTracking`) published itineraries with ordered stops | Optionally add a parameterized query `GetPublishedAsync(theme, geographicArea)` to filter in SQL instead of in memory |
| **Service** | `ItineraryService` has `GetByIdAsync` and `GetStopsAsync` (no status filtering yet) | Add `GetPublishedAsync(string? theme, string? geographicArea)` and guard `GetByIdAsync` / `GetStopsAsync` for public callers |
| **API / Controller** | `ItinerariesController` exposes `GET /api/itineraries/{id}` and `GET /api/itineraries/{id}/stops` with `CanViewItinerary` `DRAFT` filtering | Add `GET /api/itineraries/published` (`[AllowAnonymous]`) |
| **Security** | `HeaderRoleAuthHandler` + `AppRoles.Viewer` / `AppRoles.Editor`; non-`Editor` callers cannot view `DRAFT`s by ID | No additional security changes needed for S3 |

---

## Endpoints (Target Contract)

### `GET /api/itineraries/published` *(Planned)*
Returns all `PUBLISHED` itineraries, optionally filtered by `theme` and/or `geographicArea`. Accessible publicly without authentication.

- **Query Parameters (optional):**
  - `theme` (string, case-insensitive match, e.g., `Architecture`)
  - `geographicArea` (string, case-insensitive match, e.g., `Rome`)
- **Responses:**
  - `200 OK`: JSON array of `ItineraryDTO` (only `status: 1` / `PUBLISHED`; empty array `[]` if no matches):
    ```json
    [
      {
        "id": 1,
        "title": "Hidden Rome",
        "description": "Backstreet churches and courtyards.",
        "theme": "Architecture",
        "stops": [1, 2],
        "status": 1,
        "createdAt": "2026-11-22T17:00:00Z",
        "updatedAt": "2026-11-22T18:00:00Z",
        "geographicArea": "Rome, Italy"
      }
    ]
    ```

---

### `GET /api/itineraries/{id}` *(Implemented)*
Retrieves a single itinerary and its ordered stop IDs.

- **Behavior:** Returns `200 OK` with `ItineraryDTO` for `PUBLISHED` itineraries (and for `DRAFT` itineraries when the caller has the `Editor` role), or `404 Not Found` (`ApiErrorResponse`) when missing or when a non-`Editor` requests a `DRAFT`.

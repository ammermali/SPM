# Story 4 — Publish Itinerary

> **As an** editor, **I want** to publish an itinerary while keeping the order of the defined fixed stops, **so that** tourists can browse the route I designed.

## Acceptance Criteria Status

| ID | Condition | Status |
|---|---|---|
| **AC01** | Editor can publish a `DRAFT` itinerary that meets publishing preconditions (non-blank `Title` and `Theme`, at least 2 distinct stops) | Implemented (`PATCH /api/itineraries/{id}/publish` → `Itinerary.Publish()`) |
| **AC02** | Publishing transitions status to `PUBLISHED`, records `PublishedAt` (UTC), and preserves the defined stop order | Implemented (`Itinerary.Publish()` + `ItineraryDbContext` UTC conversion + `CK_Itineraries_PublishedAt`) |
| **AC03** | Incomplete or empty drafts are rejected without changing status | Implemented (`400 Bad Request` with `ApiErrorResponse` on missing `Title`/`Theme`, `< 2` stops, or duplicate stops/coordinates) |
| **AC04** | Once `PUBLISHED`, the itinerary is immutable against edits (while deletion remains allowed) | Implemented (`Itinerary.EnsureDraft` and `ItineraryRepository.UpdateAsync` throw `ItineraryStateConflictException` → `409 Conflict` on `AddStop`, `UpdateStop`, `RemoveStop`, `ReorderStops`, and re-`Publish`; `DeleteAsync` remains allowed) |
| **AC05** | Published itineraries and their ordered stops are readable by public callers | Implemented (`GET /api/itineraries/{id}` and `GET /api/itineraries/{id}/stops` return `PUBLISHED` itineraries sorted by `ItineraryStops.Position` without requiring `Editor` role) |

---

## Sequence Diagram (`PATCH /api/itineraries/{id}/publish`)

```mermaid
sequenceDiagram
    actor Editor as Client / Swagger
    participant Auth as HeaderRoleAuth & Policy
    participant Ctrl as ItinerariesController
    participant Svc as ItineraryService
    participant Agg as Itinerary (Aggregate Root)
    participant Repo as ItineraryRepository
    participant DB as ItineraryDbContext (SQLite)

    Editor->>Auth: PATCH /api/itineraries/{id}/publish (X-User-Role)
    alt Missing X-User-Role header
        Auth-->>Editor: 401 Unauthorized
    else Role is not Editor
        Auth-->>Editor: 403 Forbidden (ApiErrorResponse)
    else Role is Editor
        Auth->>Ctrl: Forward request
        Ctrl->>Svc: PublishAsync(id)
        Svc->>Repo: ExecuteInTransactionAsync
        Svc->>Repo: GetByIdAsync(id)
        alt Itinerary not found
            Repo-->>Svc: null
            Svc-->>Ctrl: KeyNotFoundException
            Ctrl-->>Editor: 404 Not Found (ApiErrorResponse)
        else Itinerary found
            Repo-->>Svc: Itinerary (with ordered Stops)
            Svc->>Agg: Publish()
            alt Already PUBLISHED
                Agg-->>Ctrl: ItineraryStateConflictException
                Ctrl-->>Editor: 409 Conflict (ApiErrorResponse)
            else Missing Title, Theme, or fewer than 2 stops
                Agg-->>Ctrl: InvalidOperationException
                Ctrl-->>Editor: 400 Bad Request (ApiErrorResponse)
            else Preconditions satisfied
                Agg->>Agg: Status = PUBLISHED, PublishedAt = UtcNow
                Svc->>Repo: UpdateAsync(itinerary)
                Repo->>DB: SaveChangesAsync() & Commit
                DB-->>Repo: Persisted Itinerary
                Svc-->>Ctrl: ItineraryDTO
                Ctrl-->>Editor: 200 OK (ItineraryDTO)
            end
        end
    end
```

---

## Endpoints

### `PATCH /api/itineraries/{id}/publish`
Validates publishing preconditions and transitions a `DRAFT` itinerary to `PUBLISHED` inside a database transaction.

- **Auth:** `X-User-Role: Editor` (`CanManageItineraries`)
- **Responses:**
  - `200 OK`: `ItineraryDTO` with `status: 1` (`PUBLISHED`), UTC `publishedAt`, and `stops` in `Position` order:
    ```json
    {
      "id": 1,
      "title": "Naples Food",
      "description": "Tour",
      "theme": "Food",
      "stops": [2, 1],
      "status": 1,
      "createdAt": "2026-12-02T17:00:00Z",
      "updatedAt": "2026-12-02T17:15:00Z",
      "publishedAt": "2026-12-02T17:15:00Z",
      "geographicArea": "Naples"
    }
    ```
  - `400 Bad Request`: `ApiErrorResponse` (`error: "ValidationError"`) when `Title`, `Theme`, or `>= 2` stops precondition is not met.
  - `401 Unauthorized`: Missing `X-User-Role` header.
  - `403 Forbidden`: Caller lacks the `Editor` role (`ApiErrorResponse` with `error: "Forbidden"`).
  - `404 Not Found`: Itinerary does not exist (`ApiErrorResponse` with `error: "NotFound"`).
  - `409 Conflict`: Itinerary is already `PUBLISHED` (`ApiErrorResponse` with `error: "Conflict"`).

### Post-Publication Behaviour on Existing Endpoints
- **Write endpoints** (`POST .../stops`, `PUT .../stops/{stopId}`, `DELETE .../stops/{stopId}`, `PATCH .../stops/reorder`, `PATCH .../publish`): Return `409 Conflict` (`ApiErrorResponse`) once the itinerary is `PUBLISHED`.
- **Public read endpoints** (`GET /api/itineraries/{id}`, `GET /api/itineraries/{id}/stops`, `GET /api/itineraries/{id}/stops/{stopId}`): Return `200 OK` with stops sorted by `ItineraryStops.Position` for any caller.

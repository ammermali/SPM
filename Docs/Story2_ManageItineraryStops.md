# Story 2 — Manage Geolocated Itinerary Stops

> **As an** editor, **I want** to add and edit the geolocated fixed stops of an itinerary, **so that** I can identify the places of interest that make up the route.

## Acceptance Criteria Status

| ID | Condition | Status |
|---|---|---|
| **AC01** | For a draft itinerary, the editor can add a stop by specifying at least name, description, and geographic coordinates | Implemented (`POST /api/itineraries/{id}/stops` with `StopRequestDTO`; enforces non-blank `Name`/`Address`, `DRAFT` status, and no duplicate coordinates) |
| **AC02** | The added stop appears in the itinerary's list of stops and on the map representation | Implemented (`GET /api/itineraries/{id}/stops` and `GET /api/itineraries/{id}/stops/{stopId}` return ordered `StopDTO`s with `Latitude`, `Longitude`, and `Address`; `GET /api/itineraries/{id}` includes the ordered stop IDs) |
| **AC03** | The editor can edit a stop's data and see the changes after saving | Implemented (`PUT /api/itineraries/{id}/stops/{stopId}` updates via `Itinerary.EditStop` + `UpdateStopAsync`; if any `PUBLISHED` itinerary shares that stop, the original `Stop1` is preserved for `PUBLISHED` itineraries and an updated clone `Stop2` is applied to all `DRAFT` itineraries) |
| **AC04** | The system rejects coordinates outside the valid ranges (latitude `-90` to `90`; longitude `-180` to `180`) | Implemented via `StopRequestDTO` (`[Range]` + `IValidatableObject`), reused by `ItineraryService`, and enforced by SQLite `CHECK` constraints (`CK_Stops_Latitude`, `CK_Stops_Longitude`) |
| **AC05** | An unauthorized editor cannot modify the itinerary's stops | Implemented (`[Authorize(Policy = CanManageItineraries)]` + explicit `AppRoles.Editor` check returns `403 Forbidden` with `ApiErrorResponse`; missing `X-User-Role` returns `401 Unauthorized`) |

---

## Sequence Diagram (`POST /api/itineraries/{id}/stops` & `PUT /api/itineraries/{id}/stops/{stopId}`)

```mermaid
sequenceDiagram
    actor Editor as Client / Swagger
    participant Auth as HeaderRoleAuth & Policy
    participant Ctrl as ItinerariesController
    participant Svc as ItineraryService
    participant Agg as Itinerary (Aggregate Root)
    participant Repo as ItineraryRepository
    participant DB as ItineraryDbContext (SQLite)

    Editor->>Auth: POST or PUT /api/itineraries/{id}/stops (X-User-Role, StopRequestDTO)
    alt Missing X-User-Role header
        Auth-->>Editor: 401 Unauthorized
    else Role is not Editor
        Auth-->>Editor: 403 Forbidden (ApiErrorResponse)
    else Role is Editor
        Auth->>Ctrl: Forward request
        alt Model validation fails or body is null
            Ctrl-->>Editor: 400 Bad Request (ApiErrorResponse)
        else Valid StopRequestDTO
            Ctrl->>Svc: AddStopAsync / UpdateStopAsync
            Svc->>Repo: GetByIdAsync(id)
            alt Itinerary not found
                Repo-->>Svc: null
                Svc-->>Ctrl: KeyNotFoundException
                Ctrl-->>Editor: 404 Not Found (ApiErrorResponse)
            else Itinerary found
                Repo-->>Svc: Itinerary (with Stops)
                Svc->>Agg: AddStop(stop) or EditStop(stopId, ...)
                alt Itinerary is not DRAFT
                    Agg-->>Ctrl: ItineraryStateConflictException
                    Ctrl-->>Editor: 409 Conflict (ApiErrorResponse)
                else Duplicate coordinates in itinerary
                    Agg-->>Ctrl: InvalidOperationException
                    Ctrl-->>Editor: 400 Bad Request (ApiErrorResponse)
                else Valid domain operation
                    Svc->>Repo: UpdateAsync(itinerary) / UpdateStopAsync(stop)
                    Note over Repo,DB: On edit, if any PUBLISHED itinerary shares Stop1,<br/>Stop1 stays unchanged for PUBLISHED and Stop2 is cloned for DRAFTs
                    Repo->>DB: SaveChangesAsync()
                    DB-->>Repo: Persisted Stop
                    Svc-->>Ctrl: StopDTO
                    Ctrl-->>Editor: 201 Created (POST) or 200 OK (PUT)
                end
            end
        end
    end
```

---

## Endpoints

### `GET /api/itineraries/{id}/stops`
Returns the ordered list of stops (with coordinates) for an itinerary. `DRAFT` itineraries return `404 Not Found` unless `X-User-Role: Editor` is provided.
- **Responses:** `200 OK` (`StopDTO[]`), `404 Not Found` (`ApiErrorResponse`).

### `GET /api/itineraries/{id}/stops/{stopId}`
Returns a single stop belonging to the itinerary. `DRAFT` itineraries return `404 Not Found` for non-`Editor` callers.
- **Responses:** `200 OK` (`StopDTO`), `404 Not Found` (`ApiErrorResponse`).

### `POST /api/itineraries/{id}/stops`
Creates and associates a new geolocated stop with a `DRAFT` itinerary.
- **Auth:** `X-User-Role: Editor` (`CanManageItineraries`)
- **Request Body (`StopRequestDTO`):**
  ```json
  {
    "name": "Trevi Fountain",
    "description": "Baroque fountain in central Rome.",
    "latitude": 41.9009,
    "longitude": 12.4833,
    "address": "Piazza di Trevi, Rome"
  }
  ```
- **Responses:** `201 Created` (`Location: /api/itineraries/{id}/stops/{stopId}`, `StopDTO`), `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`, `409 Conflict`.

### `PUT /api/itineraries/{id}/stops/{stopId}`
Updates an existing stop's attributes and coordinates on a `DRAFT` itinerary. If any `PUBLISHED` itinerary also links that stop, the original stop (`Stop1`) is preserved for `PUBLISHED` itineraries and a new updated clone (`Stop2`) is linked to all `DRAFT` itineraries.
- **Auth:** `X-User-Role: Editor` (`CanManageItineraries`)
- **Request Body:** `StopRequestDTO`
- **Responses:** `200 OK` (`StopDTO`, with the updated stop's `Id`), `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`, `409 Conflict`.

### `DELETE /api/itineraries/{id}/stops/{stopId}`
Unlinks a stop from a `DRAFT` itinerary and compacts remaining `Position` values.
- **Auth:** `X-User-Role: Editor` (`CanManageItineraries`)
- **Responses:** `204 No Content`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`, `409 Conflict`.

### `PATCH /api/itineraries/{id}/stops/reorder`
Reorders all stops currently linked to a `DRAFT` itinerary.
- **Auth:** `X-User-Role: Editor` (`CanManageItineraries`)
- **Request Body (`ReorderStopsDTO`):** `{ "stopIds": [2, 1] }`
- **Responses:** `200 OK` (`StopDTO[]`), `400 Bad Request`, `401 Unauthorized`, `403 Forbidden`, `404 Not Found`, `409 Conflict`.

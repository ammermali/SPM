# Architecture — InteractiveItinerary

## Overview

`InteractiveItinerary` is an ASP.NET Core 8 Web API backed by Entity Framework Core 8 and SQLite, structured as a layered monolith around the `Itinerary` aggregate root.

```mermaid
flowchart TD
    Client["Client / Swagger UI"] --> Auth["HeaderRoleAuthHandler & Authorization Policies"]
    Auth --> Ctrl["ItinerariesController (REST API + ApiErrorResponse)"]
    Ctrl --> Svc["ItineraryService (Application Use Cases & DTO Mapping)"]
    Svc --> Agg["Itinerary Aggregate Root (Domain Rules & State Guards)"]
    Svc --> Repo["ItineraryRepository (EF Core Queries & Transactions)"]
    Repo --> Db["ItineraryDbContext (SQLite + Migrations)"]
```

---

## Layers & Responsibilities

| Layer | Location | Responsibility |
|---|---|---|
| **API / Presentation** | `InteractiveItinerary/Controllers/ItinerariesController.cs` | REST endpoints (`POST`, `GET`, `PUT`, `DELETE`, `PATCH`), role checks, and uniform `ApiErrorResponse` mapping (`400`, `403`, `404`, `409`) |
| **Security (Placeholder)** | `InteractiveItinerary/Security/` | `AppRoles` (`Editor`, `Viewer`), `AuthorizationPolicies` (`CanCreateItinerary`, `CanManageItineraries`), `HeaderRoleAuthHandler` (`X-User-Role` header), and `ApiAuthorizationMiddlewareResultHandler` (JSON `403` responses) |
| **DTOs** | `InteractiveItinerary/DTO/` | Decouples REST contracts from persistence entities (`CreateItineraryDTO`, `ItineraryDTO`, `StopRequestDTO`, `StopDTO`, `ReorderStopsDTO`, `ApiErrorResponse`) |
| **Application Service** | `InteractiveItinerary/Services/` | Orchestrates use cases (`CreateDraftAsync`, `AddStopAsync`, `UpdateStopAsync`, `RemoveStopAsync`, `ReorderStopsAsync`, `PublishAsync`, read queries) and DTO validation |
| **Domain / Aggregate** | `InteractiveItinerary/Entities/`, `Exception/` | `Itinerary` enforces `DRAFT`-only mutations (`ItineraryStateConflictException`), stop uniqueness (by ID and coordinates), and `Publish()` preconditions; `Stop` and `Location` model geolocated places |
| **Repository** | `InteractiveItinerary/Repositories/` | EF Core persistence for `Itinerary` aggregates, ordered `ItineraryStops` joins, shared-stop copy-on-write, and `ExecuteInTransactionAsync` |
| **Persistence / Schema** | `InteractiveItinerary/Data/` | `ItineraryDbContext` (auto UTC `CreatedAt`/`UpdatedAt`, `Position` sync), fluent configurations, `CHECK` constraints, EF Core migrations, and SQLite (`interactiveitinerary.db`) |
| **Tests & CI** | `InteractiveItinerary.Tests/`, `.github/workflows/dotnet-tests.yml` | 88 xUnit unit and `TestServer` integration tests against in-memory SQLite (`TestSqliteDb`, `ApiIntegrationTestBase`), run on every `push` and `pull_request` |

---

## Data Model

`Itinerary` and `Stop` have a **many-to-many** relationship through `ItineraryStops`, which stores each stop's `Position` (0-based route order). `Location` is mapped as an EF Core complex type stored inline in `Stops`.

```mermaid
erDiagram
    Itineraries ||--o{ ItineraryStops : "contains (CASCADE)"
    Stops ||--o{ ItineraryStops : "linked in (RESTRICT)"

    Itineraries {
        int Id PK
        string Title
        string Description
        string Theme
        string Status "DRAFT | PUBLISHED"
        datetime CreatedAt "UTC"
        datetime UpdatedAt "UTC"
        datetime PublishedAt "UTC, nullable"
        string GeographicArea
    }

    ItineraryStops {
        int ItineraryId PK, FK
        int StopId PK, FK
        int Position
    }

    Stops {
        int Id PK
        string Name
        string Description
        double Latitude
        double Longitude
        string Address
    }
```

---

## Key Design Decisions

- **Draft vs. Published Lifecycle:** Every itinerary starts as `DRAFT`. Once `Publish()` succeeds (`Title`, `Theme`, and `>= 2` distinct stops), `Status` becomes `PUBLISHED` with `PublishedAt` set in UTC. All write operations on a `PUBLISHED` itinerary are rejected with `ItineraryStateConflictException` (`409 Conflict`), while deletion remains allowed.
- **Public vs. Editor Visibility:** Non-`Editor` callers can view `PUBLISHED` itineraries and their ordered stops (`GET /api/itineraries/{id}`, `.../stops`, `.../stops/{stopId}`), while `DRAFT` itineraries return `404 Not Found` unless `X-User-Role: Editor` is present.
- **Shared-Stop Copy-on-Write:** Because `Stops` can be shared across itineraries, editing a stop on a `DRAFT` itinerary updates it in place if no `PUBLISHED` itinerary references it; if a `PUBLISHED` itinerary references it, the original `Stop1` is preserved unchanged for `PUBLISHED` itineraries and an updated clone `Stop2` is linked to all `DRAFT` itineraries.
- **Multi-Layer Validation:** Input bounds (`MaxLength`, non-blank strings, `Latitude` in `[-90, 90]`, `Longitude` in `[-180, 180]`) are enforced at DTO model binding, reused in `ItineraryService`, and backed by SQLite `CHECK` constraints.
- **Placeholder Auth:** `HeaderRoleAuthHandler` reads `X-User-Role` for development and testing (including Swagger UI's **Authorize** button) and is isolated in `Security/` so it can be swapped for JWT/Identity without touching controllers or services.

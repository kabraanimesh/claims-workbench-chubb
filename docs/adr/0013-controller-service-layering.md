# ADR 0013 — Controller → Service → Repository layering

**Status:** Accepted — project split amended by [0014](0014-single-backend-project.md): the layers below are now folders of `Claims.Api`; the rules are unchanged.

## Context
Use cases (status change, reserve change, upload, messaging) must be reusable by both the API and the worker,
unit-testable without HTTP or a database, and easy to find. Business logic and queries scattered through
controllers make all three harder.

## Decision
- **`Claims.Api` (controllers)** handles HTTP only: routing, auth attributes, request binding, ETag/
  Idempotency headers, and mapping `Result<T>` to status codes / ProblemDetails. Each action calls **one**
  application service method. Controllers **never communicate with the database** — no `DbContext`, no
  repositories, no EF Core types.
- **`Claims.Application` (services)** holds one service per module (`IClaimService`, `IReserveService`,
  `IDocumentService`, `IMessageService`, `IRepairerService`, `ITimelineService`, `IAuthService`), the DTOs,
  validators and the abstractions it needs (`I*Repository`, `IUnitOfWork`, `IBlobStorage`,
  `INotificationChannel`, `ICurrentUser`, `IClock`). It orchestrates use cases and owns transactions.
- **DB entities live in their own project, `Claims.Models`** (`Entities/`, `Enums/`), one POCO per table,
  with no dependencies and no EF attributes. It is the code-first source of truth for the schema.
- **API/service DTOs are separate** and live in `Claims.Application/Dtos/<Module>/`, apart from
  `Services/`. Controllers and service interfaces only see DTOs; mapping entity → DTO happens in
  `Application/Mapping`.
- **`Claims.Domain`** holds pure rules (`Rules/`: state machine, authority policy, outstanding calc) and
  domain events, operating on `Claims.Models` entities.
- **`Claims.Infrastructure`** implements the abstractions with EF Core/Npgsql, S3 (MinIO) and the stub
  notification channel, and **owns code-first migrations**: `ClaimsDbContext`, one
  `IEntityTypeConfiguration<T>` per entity, a design-time `DbContext` factory, and `Migrations/`. Only
  `Program.cs` (composition root) wires it in.
- Expected failures are returned as `Result<T>` with typed errors (NotFound, Validation, Conflict,
  PreconditionFailed, Forbidden); exceptions only for the unexpected.
- Rules are **enforced** by an architecture test project (NetArchTest), so a controller that injects
  `ClaimsDbContext` fails the build's tests. The tests also fail if a controller or a public service
  interface method uses a type from `Claims.Models`, or if `Claims.Models` references any package
  (e.g. EF Core). An integration test asserts there are no pending model changes, so entities and
  migrations can't drift.

## Alternatives considered
- **Controllers using `DbContext` directly (minimal layering)** — fastest to write, but mixes HTTP, business
  rules and data access; the worker could not reuse use cases.
- **CQRS with MediatR handlers** — clean per-use-case files, but adds a library and indirection; a service
  per module is clearer at this size. Can migrate later if services grow too large.
- **Generic repository over every entity** — leaks query concerns upward; we use purpose-built repositories
  (e.g. `IClaimRepository.GetCaseloadAsync(filter)`) instead.

- **Entities inside `Claims.Domain` (folder only)** — fewer projects, but the dependency-free rule for the
  schema can't be enforced by the compiler, and rules and schema change for different reasons.
- **EF attributes on entities (data annotations)** — less code, but couples the entity project to EF Core
  and splits mapping between attributes and Fluent API.

## Consequences
- More files and interfaces than a minimal API; offset by clear ownership and testability.
- Code-first workflow: change an entity in `Claims.Models` (and its configuration) → `dotnet ef migrations add`
  against `Claims.Infrastructure` → review the generated migration → commit both together.
- Separate DTOs mean explicit mapping code; in return the DB schema can evolve without breaking the API
  contract, and internal fields (password hash, version, storage keys) are never serialised by accident.
- Read-heavy queries (caseload, dashboard) live in repositories and project straight to DTOs to avoid
  loading full aggregates.
- The worker calls the same Application services/handlers as the API, so rules are never duplicated.

# Claims Workbench — Design

> ProtectYou Insurance · Motor & Property claims · Adjuster workbench
> Status: **Agreed design, pre-implementation** · Last updated: 2026-12-13

This document describes *what* we are building and *why*. The step-by-step build order lives in
[IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md); individual technology decisions are recorded as ADRs in
[adr/](adr/).

---

## 1. Problem & users

Claims adjusters across six markets currently work from legacy screens, spreadsheets and email threads.
The Claims Workbench gives them one place to:

1. **Manage their caseload** — see what needs their action now, what is breaching SLA, what is waiting on someone else.
2. **Review a claim** — policy, parties, loss event, insured item, financials, documents, communications, history.
3. **Move a claim through its lifecycle** — controlled status transitions with reasons.
4. **Manage outstanding liability** — set reserves per category, within their authority limit.
5. **Attach documents** — photos, estimates, police reports, invoices.
6. **Communicate with partner repairers** — assign a repairer, send messages, see whether they were delivered.

### Personas in scope

| Persona | In scope this phase | Notes |
|---|---|---|
| **Adjuster** | ✅ Full UI | Primary user. Owns a caseload in one market. |
| **Supervisor** | ⚠️ API only | Approves/rejects reserve changes above an adjuster's authority via role-protected endpoints (usable from Swagger). No supervisor screens yet. |
| Repairer (external) | ❌ | Receives messages asynchronously; no repairer portal. |
| FNOL / intake systems | ❌ | Claims arrive from external portals/APIs or another DB in future; seeded data for now. |

### Explicit non-goals (this phase)

- Claim registration / FNOL UI.
- Supervisor screens and approval queue UI.
- SSO / external identity provider (simple username + password → JWT for now).
- Payments processing (payments are seeded so outstanding liability is realistic).
- Repairer portal / inbound message ingestion.

---

## 2. Architecture

### 2.1 Overview

A **modular monolith** API plus a **separately deployed worker**, sharing one codebase and one PostgreSQL
database. All async work flows through a **transactional outbox**.

```mermaid
flowchart LR
    subgraph Browser
        UI[React SPA<br/>TanStack Query + MUI]
    end

    subgraph Backend [".NET 10 solution"]
        API[Claims.Api<br/>REST + OpenAPI]
        W[Claims.Worker<br/>outbox dispatcher<br/>scheduled jobs]
    end

    PG[(PostgreSQL<br/>claims data · audit_log · outbox)]
    S3[(Object storage<br/>MinIO locally / S3-compatible)]
    SMTP[INotificationChannel<br/>Stub now · email/SMS provider later]

    UI -- HTTPS / JSON + JWT --> API
    API -- EF Core, single transaction:<br/>change + audit + outbox --> PG
    API -- pre-signed / streamed --> S3
    PG -- LISTEN/NOTIFY wake-up --> W
    W -- poll + FOR UPDATE SKIP LOCKED --> PG
    W -- deliver messages --> SMTP
```

### 2.2 Components

| Component | Responsibility | Scales by |
|---|---|---|
| **Claims.Api** | HTTP layer only: thin controllers, auth, request validation, ETag/ProblemDetails mapping. Delegates every use case to an application service and **never touches the database**. Never calls external partners synchronously. | Stateless replicas behind a load balancer. |
| **Claims.Worker** | Consumes outbox events: delivers repairer messages (with retries), creates in-app notifications, runs scheduled jobs (SLA warnings). | Independent replica count. Safe to run N copies thanks to `SKIP LOCKED`. |
| **PostgreSQL** | System of record. Relational core, JSONB for variable/text-heavy data, append-only audit log, outbox. | Managed HA (zone-redundant primary + standby), read replicas for reporting later. |
| **Object storage** | Document binaries. Postgres keeps only metadata + storage key. | Effectively unlimited; lifecycle policies for retention. |
| **Notification channel** | Outbound delivery to repairers behind `INotificationChannel`. This phase: `StubNotificationChannel`, which sends nothing and reports success with a generated provider message id (optional configurable failure rate to demonstrate retries). Later: a real email/SMS provider adapter. | Provider-managed. |

### 2.3 Backend solution layout

The backend uses a strict **Controller → Service → Repository** layering
([ADR 0013](adr/0013-controller-service-layering.md)).

```mermaid
flowchart TB
    C["Claims.Api — Controllers<br/>HTTP only: routing, auth attributes, request binding,<br/>ETag headers, Result → HTTP/ProblemDetails mapping"]
    S["Claims.Application — Services (use cases)<br/>IClaimService, IReserveService, IDocumentService, IMessageService, …<br/>orchestration, authorization rules, transactions via IUnitOfWork"]
    D["Claims.Domain<br/>ClaimStateMachine, ReserveAuthorityPolicy, OutstandingCalculator, domain events"]
    M["Claims.Models<br/>DB entities (one class per table) + enums<br/>code-first source of truth · no dependencies"]
    R["Claims.Infrastructure<br/>EF Core DbContext + Fluent configurations + migrations, repositories,<br/>audit interceptor, outbox, MinIO blob storage, stub notification channel, seeding"]
    PG[(PostgreSQL)]

    C -->|calls service interfaces| S
    S --> D
    D --> M
    S -->|repository / port interfaces| R
    R -->|maps + migrates| M
    R --> PG
    W[Claims.Worker] -->|calls handlers/services| S
```

```
backend/
  ClaimsWorkbench.sln
  src/
    Claims.Api/                       # HTTP layer — never references DbContext or EF Core
      Controllers/
        AuthController.cs             #   POST /auth/login, GET /me
        ClaimsController.cs           #   caseload, detail, transitions, notes, timeline
        ReservesController.cs         #   reserves, supervisor approve/reject
        DocumentsController.cs
        RepairersController.cs        #   repairers, assignments
        MessagesController.cs
        DashboardController.cs        #   phase 2
        NotificationsController.cs    #   phase 2
      Http/                           #   ETag/If-Match filter, Idempotency-Key filter, ResultExtensions (Result → IActionResult)
      Middleware/                     #   Correlation id, exception → ProblemDetails
      Program.cs                      #   Composition root (only place that wires Infrastructure via DI extension)
    Claims.Application/               # Use cases
      Services/                       #   Business logic only — one service per module
        Claims/        IClaimService.cs, ClaimService.cs
        Financials/    IReserveService.cs, ReserveService.cs
        Documents/     IDocumentService.cs, DocumentService.cs
        Partners/      IRepairerService.cs, RepairerService.cs, IMessageService.cs, MessageService.cs,
                       MessageDeliveryHandler.cs (used by worker)
        Audit/         ITimelineService.cs, TimelineService.cs
        Auth/          IAuthService.cs, AuthService.cs
        Notifications/ INotificationService.cs (phase 2)
      Dtos/                           #   API/service request + response contracts — NOT DB entities
        Claims/        ClaimSummaryDto, ClaimDetailDto, TransitionClaimRequest, AddNoteRequest, CaseloadQuery
        Financials/    ReserveSummaryDto, ReserveEntryDto, AdjustReserveRequest, ReserveDecisionRequest
        Documents/     DocumentDto, UploadDocumentRequest
        Partners/      RepairerDto, AssignmentDto, MessageDto, DeliveryAttemptDto, SendMessageRequest
        Audit/         TimelineEntryDto
        Auth/          LoginRequest, LoginResponse, CurrentUserDto
        Common/        PagedResult<T>, MoneyDto
      Validators/                     #   FluentValidation validators for request DTOs
      Mapping/                        #   Entity → DTO mappers (the only place both meet)
      Interfaces/                     #   IClaimRepository, IReserveRepository, …, IUnitOfWork, IBlobStorage,
                                      #   INotificationChannel, ICurrentUser, IClock
      Common/                         #   Result<T>, error types
    Claims.Models/                    # DB entities — separate project, code-first source of truth, NO dependencies
      Entities/                       #   One POCO per table: Claim, Policy, Policyholder, LossEvent, InsuredItem,
                                      #   ClaimParty, ReserveTransaction, Payment, Document, ClaimNote, Repairer,
                                      #   RepairAssignment, Message, MessageDeliveryAttempt, AuditLogEntry,
                                      #   OutboxMessage, Notification, User, Market
      Enums/                          #   ClaimStatus, PendingWith, Priority, LineOfBusiness, ReserveCategory, …
      Common/                         #   Base types: IAuditable (CreatedAt/By, UpdatedAt/By), IVersioned (Version)
    Claims.Domain/                    # Pure business rules over the entities (references Claims.Models only)
      Rules/                          #   ClaimStateMachine, ReserveAuthorityPolicy, OutstandingCalculator
      Events/                         #   Domain events (→ outbox)
    Claims.Infrastructure/            # Implements Application interfaces; owns code-first migrations
      Persistence/
        ClaimsDbContext.cs            #   DbSet<T> for every Claims.Models entity
        ClaimsDbContextFactory.cs     #   IDesignTimeDbContextFactory — `dotnet ef` works without starting the API
        Configurations/               #   IEntityTypeConfiguration<T> per entity (Fluent API — entities stay attribute-free)
        Migrations/                   #   Generated from Claims.Models + Configurations; raw-SQL steps for triggers,
                                      #   partitions, grants, views
        Repositories/
        Interceptors/                 #   AuditInterceptor (timestamps, version bump, audit rows)
        UnitOfWork.cs
      Storage/      S3BlobStorage (MinIO)
      Notifications/ StubNotificationChannel
      Auth/         JwtTokenIssuer, PasswordHasher adapter
      Seeding/
      DependencyInjection.cs          # AddInfrastructure(...)
    Claims.Worker/                    # Generic host: OutboxDispatcher, SlaMonitor → call Application handlers
  tests/
    Claims.Domain.Tests/              # Unit: state machine, authority policy, outstanding calc
    Claims.Application.Tests/         # Unit: services with mocked repositories/ports
    Claims.Architecture.Tests/        # NetArchTest: layering rules below
    Claims.Api.IntegrationTests/      # WebApplicationFactory + Testcontainers PostgreSQL; also asserts
                                      # HasPendingModelChanges() == false (entities and migrations in sync)
```

**Layering rules (enforced by `Claims.Architecture.Tests`)**

| Rule | Why |
|---|---|
| Controllers depend only on `Claims.Application` service interfaces and DTOs — **no `DbContext`, no repositories, no `Microsoft.EntityFrameworkCore`, no `Claims.Infrastructure` types**. | API layer is replaceable and testable; no business logic or data access leaks into HTTP code. |
| A controller action = bind request → call **one** service method → map `Result<T>` to HTTP. No branching on business rules. | Use cases live in one place and are reused by the worker. |
| `Claims.Application` depends on `Claims.Domain`, `Claims.Models` and its own abstractions only — **not on EF Core or Infrastructure**. | Services are unit-testable with fakes; persistence can change. |
| **`Claims.Models` (DB entities) is its own project with no project or package dependencies** — no EF Core, no attributes. Table/column/index mapping lives in `Infrastructure/Persistence/Configurations`. | Code-first: the schema is defined in one place (entities + configurations) and migrations are generated from it. The entity project can be referenced by the API, worker, seeding and future tools without dragging in EF Core. |
| `Claims.Domain` depends only on `Claims.Models`. | Rules (state machine, authority) are pure and trivially testable. |
| **DB entities (`Claims.Models`) and API/service DTOs (`Claims.Application/Dtos`) are separate types.** Controllers and service interfaces accept and return **DTOs only**; entities never leave the Application layer. Mapping happens only in `Application/Mapping`. | Database schema can change without breaking the API contract; no over-posting or accidental exposure of internal fields (e.g. `password_hash`, `version`). |
| Migrations live only in `Claims.Infrastructure/Persistence/Migrations`, generated with `dotnet ef migrations add <Name> --project src/Claims.Infrastructure` (design-time factory, no startup project needed). Applied automatically in Development, by a migration step/job in production. | One reproducible, reviewable history of schema changes. |
| Only `Claims.Infrastructure` references EF Core / Npgsql / S3 SDK. | Single place for I/O. |
| `Program.cs` is the only Api file allowed to reference `Claims.Infrastructure` (to call `AddInfrastructure`). | Composition root. |

**Use case flow (example: change status)**

`ClaimsController.Transition(id, request, If-Match)` → `IClaimService.TransitionAsync(id, toStatus, reason,
expectedVersion)` → loads claim via `IClaimRepository` → `ClaimStateMachine` validates → mutates entity →
`IOutbox.Enqueue(event)` → `IUnitOfWork.SaveChangesAsync(new AuditInfo(action, reason))` (audit rows from the interceptor and outbox rows commit in the same transaction) →
maps the `Claim` entity to a `ClaimDetailDto` → returns `Result<ClaimDetailDto>` → controller maps `Ok` → `200` + new ETag, `NotFound` → `404`,
`Validation` → `400`, `Conflict` → `409`, `PreconditionFailed` → `412`, `Forbidden` → `403`.

Expected business failures travel as `Result<T>` errors; exceptions are reserved for the unexpected and
are turned into `500` ProblemDetails by middleware.

Module folders (Claims, Financials, Documents, Partners, …) in Application/Domain are the seams along which
the monolith would be split later (e.g. Partners → its own service behind a message queue).

### 2.4 Frontend layout

```
frontend/
  src/
    app/            # Router, QueryClient, MUI theme, AppShell, auth guard
    api/            # Generated OpenAPI types, fetch client (JWT, ETag/If-Match, ProblemDetails), query keys
    features/
      auth/         # Login page
      caseload/     # Caseload grid, filters (URL-synced)
      claim/        # Claim workspace: header, tabs, status modal
      financials/   # Reserves tab + reserve modal
      documents/    # Documents tab + upload
      partners/     # Repairer assignment, message thread + delivery status
      activity/     # Timeline from audit log
      dashboard/    # Phase 2
      notifications/# Phase 2: bell, drawer, toasts
    components/     # Shared: StatusChip, Money, SlaBadge, ErrorState, EmptyState, ConfirmDialog
```

### 2.5 State management

| Kind of state | Where it lives | Why |
|---|---|---|
| Server data (claims, reserves, documents, messages) | **TanStack Query** cache | Everything originates in the backend. Query gives caching, staleness control, retries, background refetch and targeted invalidation — no hand-written Redux slices duplicating server state. |
| Caseload filters, sort, page, active tab | **URL search params** | Shareable, survives refresh, back button works. |
| Modal open/closed, form drafts | Local component state / React Hook Form | Short-lived, owned by one component. |
| Auth token + current user | React context (token in memory + sessionStorage) | Small, app-wide, rarely changes. |

Redux was considered and rejected: it would add a second cache of server data with nothing gained.

**Freshness rules**

- `staleTime` 30s for caseload, 15s for claim detail; refetch on window focus.
- After any mutation, invalidate the affected claim's queries (detail, timeline, and the specific tab).
- Messages tab polls every 3s **only while** any message is `Queued`/`Sending`, then stops.
- Concurrency conflicts (`412`) show "This claim was updated by someone else" with a reload action — the
  user's input is preserved in the modal.

---

## 3. Domain model

### 3.1 Claim lifecycle

```mermaid
stateDiagram-v2
    [*] --> Registered
    Registered --> InReview: start review
    InReview --> AwaitingInfo: request info (reason)
    AwaitingInfo --> InReview: info received
    InReview --> Approved: approve (needs approved reserve)
    InReview --> Declined: decline (reason required)
    Approved --> Settled: settle
    Settled --> Closed: close (outstanding = 0)
    Declined --> Closed: close
    Closed --> InReview: reopen (reason required)
```

- The **backend owns** the state machine. `GET /claims/{id}` returns `allowedTransitions` for the
  current user, so the UI never re-implements the rules.
- **Guards**
  - `→ Approved` requires at least one approved reserve and no reserve pending approval.
  - `→ Closed` from `Settled` requires outstanding liability = 0.
  - `→ Declined`, `→ AwaitingInfo`, reopen require a reason.
  - No transition while the claim is pending with the supervisor.
- **SLA = next action due.** `sla_due_at` is set from the priority target (Urgent 2d, High 5d, Normal 10d,
  Low 20d) when the claim is reported and **restarts at every status change**, so a breach means the claim has
  sat in one stage too long. "Due soon" = within 48 hours.

### 3.2 "Pending with" — who must act next

Lifecycle status says *where the claim is*; `pending_with` says *whose move it is*. They are separate fields.

| `pending_with` | Set when | Effect in caseload |
|---|---|---|
| `Adjuster` | Default; after supervisor decision; after info received | In **My actions** |
| `Supervisor` | A reserve change exceeds the adjuster's authority | Moved to **Waiting on others**, read-only actions, banner "Pending with Supervisor" |
| `Claimant` | `→ AwaitingInfo` | Waiting on others |
| `Repairer` | Repairer assigned and estimate awaited | Waiting on others |

### 3.3 Outstanding liability (reserves)

- Reserves are an **append-only ledger** (`reserve_transactions`), one row per change, by category:
  `OwnDamage`, `ThirdPartyProperty`, `ThirdPartyInjury`, `PropertyDamage`, `Expenses`.
- The adjuster enters the **new reserve amount** for a category (how adjusters think); the API stores the delta.
- **Outstanding** per category = Σ *approved* reserve deltas − Σ payments. Never stored as an editable number.
- **Authority check**: if the claim's resulting total incurred (approved reserves + this change) exceeds the
  adjuster's `reserve_authority_limit`, the row is saved as `PendingApproval`, excluded from outstanding,
  and the claim's `pending_with` becomes `Supervisor`. One pending change per category at a time.
- Supervisor approves/rejects via API → row status updated, `pending_with` returns to `Adjuster`,
  audit entry + `ReserveDecided` outbox event (→ in-app notification to the adjuster in phase 2).

### 3.4 Entity–relationship diagram

```mermaid
erDiagram
    MARKET ||--o{ USER : employs
    MARKET ||--o{ POLICY : writes
    MARKET ||--o{ REPAIRER : operates_in
    USER ||--o{ USER : supervises
    POLICYHOLDER ||--o{ POLICY : holds
    POLICY ||--o{ CLAIM : covers
    USER ||--o{ CLAIM : assigned
    CLAIM ||--|| LOSS_EVENT : has
    CLAIM ||--o{ INSURED_ITEM : concerns
    CLAIM ||--o{ CLAIM_PARTY : involves
    CLAIM ||--o{ RESERVE_TRANSACTION : reserves
    CLAIM ||--o{ PAYMENT : pays
    CLAIM ||--o{ DOCUMENT : attaches
    CLAIM ||--o{ CLAIM_NOTE : notes
    CLAIM ||--o{ REPAIR_ASSIGNMENT : assigns
    REPAIRER ||--o{ REPAIR_ASSIGNMENT : receives
    REPAIR_ASSIGNMENT ||--o{ MESSAGE : thread
    MESSAGE ||--o{ MESSAGE_DELIVERY_ATTEMPT : attempts
    CLAIM ||--o{ AUDIT_LOG : history
    USER ||--o{ NOTIFICATION : receives
```

### 3.5 Tables

Conventions: `uuid` primary keys (UUIDv7, time-ordered), `timestamptz` everywhere, money as
`numeric(18,2)` + `char(3)` currency, enums stored as `text` with check constraints, snake_case names.

| Table | Key columns | Notes |
|---|---|---|
| `markets` | `code` PK, `name`, `currency_code`, `time_zone` | Six seeded markets. |
| `users` | `id`, `username` UQ, `display_name`, `email`, `password_hash`, `role` (Adjuster/Supervisor), `market_code`, `reserve_authority_limit`, `supervisor_id` FK, `is_active` | Replaced by IdP subject mapping when SSO arrives. |
| `policyholders` | `id`, `kind` (Person/Company), `full_name`, `email`, `phone`, `address` jsonb | |
| `policies` | `id`, `policy_number` UQ, `policyholder_id`, `line_of_business` (Motor/Property), `market_code`, `effective_from`, `effective_to`, `sum_insured`, `excess`, `currency`, `status`, `coverages` jsonb | Coverage shape differs by product → JSONB. |
| `claims` | `id`, `claim_number` UQ, `source_system`, `external_reference`, **UQ(`source_system`,`external_reference`)**, `policy_id`, `market_code`, `line_of_business`, `status`, `pending_with`, `priority` (Low/Normal/High/Urgent), `assigned_adjuster_id`, `reported_at`, `sla_due_at`, `closed_at`, `created_at`, `updated_at`, **`version`** | `version` = optimistic concurrency token / ETag. Natural key supports idempotent future intake. |
| `loss_events` | `claim_id` PK/FK, `occurred_at`, `cause` (Collision/Theft/Fire/Flood/Storm/Escape of water/Vandalism/Other), `location` jsonb, `description` text, `police_report_ref` | |
| `insured_items` | `id`, `claim_id`, `item_type` (Vehicle/Building/Contents), `details` jsonb | Vehicle (VIN, plate, make, model, year) vs property (address, construction, year built) → JSONB. |
| `claim_parties` | `id`, `claim_id`, `role` (Policyholder/Driver/ThirdParty/Witness), `name`, `contact` jsonb | |
| `reserve_transactions` | `id`, `claim_id`, `category`, `amount_delta`, `resulting_amount`, `currency`, `reason`, `status` (Approved/PendingApproval/Rejected), `requested_by`, `requested_at`, `decided_by`, `decided_at`, `decision_note` | Append-only. Partial unique index: one `PendingApproval` per (claim, category). |
| `payments` | `id`, `claim_id`, `category`, `amount`, `currency`, `payee`, `paid_at`, `reference` | Seeded only this phase. |
| `documents` | `id`, `claim_id`, `category` (Photo/Estimate/Invoice/PoliceReport/Correspondence/Other), `file_name`, `content_type`, `size_bytes`, `storage_key`, `sha256`, `status` (Available/Quarantined), `uploaded_by`, `uploaded_at`, `idempotency_key` UQ, `metadata` jsonb | Binary lives in object storage only. |
| `claim_notes` | `id`, `claim_id`, `body` text, `created_by`, `created_at` | |
| `repairers` | `id`, `name`, `specialism` (Motor/Property/Both), `market_code`, `email`, `phone`, `rating`, `is_active` | |
| `repair_assignments` | `id`, `claim_id`, `repairer_id`, `status` (Assigned/Accepted/InProgress/Completed/Cancelled), `estimate_amount`, `currency`, `assigned_by`, `assigned_at` | |
| `messages` | `id`, `claim_id`, `assignment_id`, `direction` (Outbound/Inbound), `channel` (Email), `subject`, `body`, `status` (Queued/Sending/Delivered/Failed), `attempt_count`, `last_error`, `created_by`, `created_at`, `delivered_at`, `idempotency_key` UQ | Shown on screen with live status. |
| `message_delivery_attempts` | `id`, `message_id`, `attempt_no`, `attempted_at`, `outcome` (Success/TransientFailure/PermanentFailure), `error`, `provider_message_id` | Full delivery history. |
| `audit_log` | `id` bigint identity, `occurred_at`, `actor_id`, `actor_role`, `action`, `entity_type`, `entity_id`, `claim_id`, `correlation_id`, `before` jsonb, `after` jsonb, `prev_hash`, `hash` | **Append-only**, partitioned monthly. See §5. Feeds the Activity timeline. |
| `outbox_messages` | `id`, `type`, `payload` jsonb, `occurred_at`, `available_at`, `processed_at`, `attempts`, `last_error`, `locked_by`, `locked_until` | See §6. |
| `notifications` | `id`, `user_id`, `type`, `title`, `body`, `claim_id`, `created_at`, `read_at` | Phase 2 (notification bar). |

**Derived view** — `claim_financials` (view): per claim and category → `approved_reserve`, `paid`,
`outstanding`, `pending_reserve`. Caseload and dashboard read from it.

**Key indexes** — `claims(assigned_adjuster_id, pending_with, status)`, `claims(sla_due_at) where closed_at is null`,
`claims(market_code, line_of_business)`, trigram GIN on `claim_number`/policyholder name for search,
`outbox_messages(available_at) where processed_at is null`, `audit_log(claim_id, occurred_at)`.

---

## 4. API contract

REST, JSON, versioned under `/api/v1`. The backend publishes the OpenAPI document; the committed
`openapi.json` is the contract and the frontend generates TypeScript types from it (`openapi-typescript`).
Contract drift is caught in review because the generated file changes.

### 4.1 Cross-cutting conventions

| Concern | Convention |
|---|---|
| Auth | `Authorization: Bearer <JWT>`; roles `Adjuster`, `Supervisor`. |
| Errors | RFC 9457 `application/problem+json` with `type`, `title`, `status`, `detail`, `errors` (validation), `traceId`. |
| Concurrency | `GET` claim returns `ETag: "<version>"`. Mutations on a claim require `If-Match`; mismatch → `412 Precondition Failed`; missing → `428`. |
| Idempotency | `POST` for messages and documents require `Idempotency-Key`; a replay returns the original result. |
| Paging | `page`, `pageSize` (max 100) → `{ items, page, pageSize, totalCount }`. |
| Correlation | `X-Correlation-Id` accepted/generated, echoed, written to audit and outbox, logged. |
| Time / money | ISO-8601 UTC; money as `{ amount: "1234.50", currency: "EUR" }` (string amount avoids float loss). |

### 4.2 Endpoints

| Method & path | Purpose | Role |
|---|---|---|
| `POST /auth/login` | Username + password → `{ accessToken, expiresAt, user }` | anonymous |
| `GET /me` | Current user, role, market, authority limit | any |
| `GET /claims` | Caseload. Filters: `view` (myActions/waitingOnOthers/all), `status`, `lineOfBusiness`, `priority`, `slaBreached`, `q`, `sort` | Adjuster |
| `GET /claims/{id}` | Claim detail incl. policy, parties, loss event, items, financial summary, `allowedTransitions`, `pendingWith`; `ETag` | Adjuster |
| `POST /claims/{id}/transitions` | `{ toStatus, reason }` + `If-Match` → updated claim | Adjuster |
| `GET /claims/{id}/timeline` | Audit-derived activity, cursor paged | Adjuster |
| `POST /claims/{id}/notes` | Add note | Adjuster |
| `GET /claims/{id}/reserves` | Per-category summary + ledger | Adjuster |
| `POST /claims/{id}/reserves` | `{ category, newAmount, reason }` + `If-Match` → `{ status: Approved \| PendingApproval }` | Adjuster |
| `POST /reserves/{id}/approve` · `/reject` | `{ note }` | **Supervisor** |
| `GET /claims/{id}/documents` | List metadata | Adjuster |
| `POST /claims/{id}/documents` | multipart upload + `Idempotency-Key` (size/type limits) | Adjuster |
| `GET /documents/{id}/content` | Stream / 302 to short-lived pre-signed URL | Adjuster |
| `GET /repairers` | Filter by `specialism`, `market` | Adjuster |
| `POST /claims/{id}/repair-assignments` | Assign repairer | Adjuster |
| `GET /claims/{id}/messages` | Thread with delivery status + attempts | Adjuster |
| `POST /claims/{id}/messages` | Queue message + `Idempotency-Key` → `202 Accepted`, status `Queued` | Adjuster |
| `POST /messages/{id}/retry` | Re-queue a `Failed` message | Adjuster |
| `GET /dashboard/summary` | KPIs & aggregates (phase 2) | Adjuster |
| `GET /notifications` · `POST /notifications/{id}/read` · `POST /notifications/read-all` | Notification bar (phase 2) | any |
| `GET /health/live` · `/health/ready` | Liveness / readiness (DB, storage) | anonymous |

### 4.3 Sync vs async

| Operation | Mode | Reason |
|---|---|---|
| Read caseload / claim | Sync | Adjuster is waiting; served from Postgres with indexes. |
| Status transition, reserve change, note, assignment | Sync | Must validate and confirm immediately; single DB transaction. |
| Document upload | Sync (stream to storage, then metadata row) | User needs confirmation. Post-processing (virus scan, thumbnailing) is async later. |
| Message to repairer | **Async** (`202`) | External, unreliable partner; must not block or fail the adjuster's action. |
| Notifications, SLA warnings | **Async** | Side effects of other events. |

---

## 5. Audit log

Insurance decisions directly affect customers and are subject to regulatory review, so the audit log is
treated as a first-class, tamper-evident record.

- **Same transaction**: an EF Core `SaveChanges` interceptor writes one `audit_log` row per changed
  aggregate (with `before`/`after` JSONB of changed fields) in the same transaction as the change. No
  change can commit without its audit record. The service names the business action and reason
  (`AuditInfo`); otherwise the action defaults to `<Entity>Created|Updated|Deleted`.
- **Outbox**: services enqueue integration events explicitly through `IOutbox`; the rows are added to the
  same unit of work, so they commit or roll back with the change (verified by an integration test).
- **Append-only**: the application DB role has `INSERT, SELECT` only on `audit_log`; a trigger rejects
  `UPDATE`/`DELETE` even for owners. Migrations run under a separate role.
- **Who**: `actor_id` and `actor_role` come from the verified JWT, never from the request body.
- **Tamper evidence**: `hash = sha256(prev_hash || canonical row)`, chained **per claim** (a global chain
  would serialise all writes). A verification endpoint/job can recompute a claim's chain.
  _Status: the `prev_hash`/`hash` columns exist; chaining is deferred (first item to cut in the plan)._
- **Retention & scale**: monthly range partitions; old partitions can be moved to cheaper storage/archived
  without touching live data.
- **Timeline**: the Activity tab is a read model over `audit_log` — one source of truth for "what happened".

---

## 6. Async processing — outbox & worker

```mermaid
sequenceDiagram
    participant UI
    participant API
    participant PG as PostgreSQL
    participant W as Worker
    participant SMTP as INotificationChannel (stub)

    UI->>API: POST /claims/{id}/messages (Idempotency-Key)
    API->>PG: BEGIN; insert message(Queued) + audit + outbox; NOTIFY outbox; COMMIT
    API-->>UI: 202 { status: Queued }
    PG-->>W: NOTIFY (wake-up)
    W->>PG: SELECT ... FOR UPDATE SKIP LOCKED LIMIT n
    W->>PG: message.status = Sending
    W->>SMTP: send
    alt success
        W->>PG: Delivered + attempt row + processed_at
    else transient failure
        W->>PG: attempt row, available_at = now + backoff
    else attempts exhausted / permanent
        W->>PG: Failed + attempt row + MessageFailed event
    end
    UI->>API: poll GET /messages while Queued/Sending
```

- **Outbox is the source of truth.** `LISTEN/NOTIFY` is only a wake-up hint (it is lost if no listener is
  connected, payloads are small, and it does not survive PgBouncer transaction pooling). The worker also
  polls every few seconds, so a missed notification only adds latency.
- **Concurrency**: `FOR UPDATE SKIP LOCKED` + a lease (`locked_until`) lets any number of worker replicas
  run; a crashed worker's lease expires and the row is retried.
- **Delivery semantics**: at-least-once. Handlers are idempotent (message status checks, provider message id).
- **Retries**: exponential backoff with jitter (e.g. 10s, 30s, 2m, 10m, 30m), max 5 attempts → `Failed`,
  visible to the adjuster with a Retry action.
- **Future**: when a consumer needs to leave the monolith, the worker's dispatcher publishes outbox rows to
  Azure Service Bus / Amazon SQS instead of handling them in-process. Producers do not change.

Event types (initial): `MessageQueued`, `ReserveChangeRequested`, `ReserveDecided`, `ClaimStatusChanged`,
`DocumentUploaded`, `SlaApproaching` (scheduled).

---

## 7. Screens

Built in priority order — core adjuster workflows first, then dashboards and notifications.
"Phase 1" / "Phase 2" in this document are **screen priorities**; they map to implementation plan phases
3–8 and 9–10 respectively.

### Phase 1 — core screens (implementation phases 3–8)

**S0 · Login** — username/password, error state. Minimal.

**S1 · Caseload (`/claims`)** — the adjuster's home.
- Views (tabs): **My actions** (`pending_with = Adjuster`) · **Waiting on others** · **All my claims**.
- MUI DataGrid, server-side paging/sort/filter: Claim no. · LOB icon · Claimant · Status chip ·
  Pending with · Priority · Days open · SLA badge (ok/due soon/breached) · Outstanding (market currency) · Last activity.
- Filters: status, LOB, priority, SLA breached, free-text search. All URL-synced.
- Row click → claim workspace. Keyboard navigable.
- Empty, loading (skeleton) and error states.

**S2 · Claim Workspace (`/claims/:id`)**
- **Sticky header**: claim no., status chip, pending-with banner, priority, SLA countdown, policy no.,
  LOB, market; primary actions driven by `allowedTransitions` (Change status · Adjust reserve · Upload ·
  Message repairer · Add note).
- **Tabs** (URL-synced):
  1. **Overview** — policyholder & parties, policy & coverages, loss event, insured item (vehicle/property card), notes.
  2. **Financials** — per-category reserve / paid / outstanding, pending-approval rows flagged, reserve ledger history.
  3. **Documents** — list with category filter, upload (drag & drop), download/preview.
  4. **Repairer & Messages** — current assignment, assign/change repairer, message thread with delivery
     status chip per message, expandable attempt history, Retry on failed.
  5. **Activity** — timeline from audit log (who, what, when, before → after).
- **Modals**: Change status (reason when required) · Adjust reserve (shows authority limit and "this will
  require supervisor approval" warning) · Upload document · Assign repairer · Compose message · Add note.
- **Conflict handling**: on `412`, modal keeps input, shows "Claim updated by someone else", offers reload.

### Phase 2 — dashboards & notifications (implementation phases 9–10)

**S3 · Dashboard (`/dashboard`)** — personal workload overview.
- KPI tiles: open claims, my actions, SLA breached, due in 48h, total outstanding, pending supervisor approvals.
- Charts: claims by status, ageing buckets, outstanding by category / LOB.
- Each tile deep-links into the caseload with the matching filter.

**Notification bar (app shell)**
- Bell with unread count in the top bar; drawer listing notifications (reserve approved/rejected, message
  failed, SLA approaching), mark read / read all, click → claim.
- Toasts (snackbar) for mutation success/failure across the app.
- Delivery: TanStack Query polling (30s) first; Server-Sent Events as an upgrade.

### Later

Supervisor approvals screen · claim intake/FNOL · repairer portal · reassignment · bulk actions.

---

## 8. Failure handling

| Failure | Handling |
|---|---|
| Two adjusters edit the same claim | ETag/`If-Match` → `412`; UI preserves input, offers reload. |
| Partial writes | One DB transaction for change + audit + outbox. Document upload: blob first, metadata row second; orphaned blobs swept by a cleanup job. |
| Duplicate submits / retries | `Idempotency-Key` + unique constraints on messages and documents. |
| Delivery channel down (simulated via stub failure rate) | Async with backoff; adjuster's action already succeeded; status visible on screen. |
| Worker crash mid-processing | Lease expiry → row re-claimed; idempotent handlers. |
| Slow responses | Server-side paging, indexes, query timeouts; UI skeletons, TanStack retry (GET only, 2x), cancel on navigate. |
| Stale data | Short `staleTime`, refetch on focus, invalidate on mutation, ETag guards writes. |
| Validation errors | `400` ProblemDetails with field errors mapped onto form fields. |
| Unexpected errors | `500` ProblemDetails with `traceId`; UI error boundary with retry; structured logs with correlation id. |

---

## 9. Security (this phase vs production)

| Area | This phase | Production path |
|---|---|---|
| Identity | Username/password (hashed, ASP.NET Identity `PasswordHasher`) → short-lived JWT | Keycloak or Zitadel; OIDC/SAML SSO; API validates IdP-issued JWTs — controller code unchanged |
| Authorization | Role policies + row-level check (adjuster sees own market/caseload) | Same, plus fine-grained claims |
| Documents | Type/size allow-list, server-generated storage keys, short-lived pre-signed URLs | + malware scanning, retention policies |
| Data | Secrets via env vars / user-secrets | Vault / cloud secret manager, TLS everywhere, encryption at rest |

---

## 10. Local runtime

`docker compose up` starts **PostgreSQL 17** and **MinIO** (and optionally the API and worker). No mail
server is needed: message and notification delivery uses a stub channel that only marks items as sent.
API and worker can also run with `dotnet run`; frontend with `npm run dev` (Vite proxy → API).
Migrations and seed data (~300 claims across 6 markets, motor + property, every status, SLA breaches,
pending approvals, failed messages) apply on first start in Development.

---

## 11. Testing strategy

| Level | Tooling | Covers |
|---|---|---|
| Architecture | xUnit + NetArchTest | Layering rules: controllers never depend on EF Core/DbContext/Infrastructure; Application has no EF Core dependency; Domain has no dependencies |
| Unit | xUnit | Domain: state machine transitions & guards, reserve authority rules, outstanding calc, retry backoff, audit hashing. Application: services with fake repositories |
| Integration | WebApplicationFactory + Testcontainers PostgreSQL | API contract, ETag/412, idempotency, audit row written in same transaction, outbox claim with SKIP LOCKED |
| Frontend component | Vitest + React Testing Library + MSW | Caseload filters ↔ URL, status modal incl. 412 path, reserve modal authority warning |
| E2E (stretch) | Playwright | Login → caseload → change status → adjust reserve |

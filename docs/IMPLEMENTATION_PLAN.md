# Claims Workbench — Implementation Plan

> Companion to [DESIGN.md](DESIGN.md) and the [ADRs](adr/README.md). Status: **planned, not started.**

## Guiding principles

1. **Core adjuster screens first** (Caseload, Claim Workspace and its workflows), then **dashboards and the
   notification bar**, then stretch items.
2. **Vertical slices**: each phase ends with something runnable end-to-end (DB → API → UI) and a commit.
3. **Backend rules before UI**: state machine, authority checks, audit and outbox are tested in the backend
   so the UI stays thin (`allowedTransitions` drives buttons).
4. **Commit per step** with conventional messages (`feat(api): …`, `feat(ui): …`, `test: …`, `docs: …`) so
   the history shows the process.
5. **AI Working Journal updated at every phase** — what was asked, what was accepted, what was overridden and why.

## Time budget and cut line

The brief targets 2–3h with a **5h hard cap**. Estimates assume AI-assisted coding.

| Phase | Scope | Est. | Cumulative |
|---|---|---|---|
| 0 | Repo, skeletons, Docker Compose, journal | 0:20 | 0:20 |
| 1 | Database, domain rules, audit/outbox plumbing, seed data | 0:50 | 1:10 |
| 2 | Core API (auth, caseload, claim detail, transitions, notes, timeline) | 0:45 | 1:55 |
| 3 | **Screen: App shell + Login + Caseload** | 0:35 | 2:30 |
| 4 | **Screen: Claim Workspace** — header, Overview, Activity, Change status | 0:40 | 3:10 |
| 5 | Workflow: Financials tab + reserve change with authority limit | 0:25 | 3:35 |
| 6 | Workflow: Documents (MinIO) | 0:25 | 4:00 |
| 7 | Workflow: Repairer assignment + messages + worker delivery | 0:40 | 4:40 |
| 8 | Hardening, README, journal, final ADR touch-ups | 0:20 | **5:00** |
| — | ✂️ **Cut line — hard cap** | | |
| 9 | Dashboard screen | 0:30 | 5:30 |
| 10 | Notification bar (bell, drawer, toasts) | 0:35 | 6:05 |
| 11 | Stretch (see end) | — | — |

**Phases 0–8 already reach the 5h cap.** Phases 9–10 go in only if earlier phases come in under
estimate. Otherwise they are documented as "next" in the README, with the backend pieces they need
(`claim_financials` view, `notifications` table, `ReserveDecided`/`MessageFailed` events) already in place
from earlier phases. If time runs short inside phases 0–8, trim in this order: per-claim audit hash chain →
message attempt-history UI → document preview → Testcontainers integration tests (keep unit tests).

---

## Phase 0 — Repository & skeletons (0:20)

**Tasks**
- `git init`. Add `.gitignore` for .NET, Node and env files. **Exclude the assessment brief `.docx`** from the repo.
- Folder layout: `backend/`, `frontend/`, `contracts/`, `docs/`, `docker-compose.yml`, `README.md`, `AI_JOURNAL.md`.
- `docker-compose.yml`: `postgres:17` (with healthcheck), `minio` + bucket-init job. No mail server (delivery is stubbed).
- .NET solution with the layered projects from DESIGN §2.3: `Claims.Api`, `Claims.Application`,
  `Claims.Models`, `Claims.Domain`, `Claims.Infrastructure`, `Claims.Worker`, plus `Claims.Domain.Tests`,
  `Claims.Application.Tests`, `Claims.Architecture.Tests`, `Claims.Api.IntegrationTests`.
- Project references set so the layering holds: Api → Application (+ Infrastructure only for the composition
  root); Application → Domain + Models; Domain → Models; Models → nothing; Infrastructure → Application +
  Models; Worker → Application + Infrastructure.
- `dotnet-ef` added as a local tool (`dotnet-tools.json`, pinned to 10.x) so migrations work the same on every machine.
- **Architecture tests written first** (NetArchTest): controllers must not depend on EF Core, `DbContext`,
  repositories or Infrastructure; controllers and service interfaces must not expose `Claims.Models` types
  (DTOs only); `Claims.Models` has no package/project dependencies; Application must not depend on EF Core.
- Vite React-TS app with MUI, TanStack Query, React Router, React Hook Form, Zod.
- README skeleton (run steps, decisions → ADR links, known gaps placeholder).

**Done when** `docker compose up -d` is healthy, `dotnet build` passes, `npm run dev` serves a placeholder page.
**Commits**: `chore: scaffold repo, compose, solution and frontend`.

## Phase 1 — Data model, domain rules, plumbing, seed (0:50)

**Tasks** (code-first: entities → configurations → generated migration)
- `Claims.Models/Entities`: one attribute-free POCO per table in DESIGN §3.5; `Claims.Models/Enums`;
  `Claims.Models/Common` base interfaces (`IAuditable`, `IVersioned`).
- `Claims.Infrastructure/Persistence/Configurations`: one `IEntityTypeConfiguration<T>` per entity —
  snake_case names, UUIDv7 keys, JSONB columns, check constraints, indexes, partial unique index for pending
  reserves, `version` concurrency token.
- `ClaimsDbContext` + `ClaimsDbContextFactory` (design-time), then
  `dotnet ef migrations add InitialSchema --project src/Claims.Infrastructure`; review the generated migration.
- Second migration with raw SQL (`migrationBuilder.Sql`) for what EF can't model:
  - `audit_log` monthly partitions
  - the append-only trigger, plus role grants documented in the README
  - the `NOTIFY outbox` trigger on outbox insert
  - the `claim_financials` view
- `Claims.Domain/Rules` (`ClaimStateMachine` with transitions and guards, `ReserveAuthorityPolicy`,
  `OutstandingCalculator`) and `Claims.Domain/Events`.
- `Claims.Application/Interfaces`: repository interfaces, `IUnitOfWork`, `IBlobStorage`,
  `INotificationChannel`, `ICurrentUser`, `IClock`; `Common`: `Result<T>`, error types, `PagedResult<T>`.
- `Claims.Infrastructure/Persistence`: repositories, `UnitOfWork`, and an
  `AuditAndOutboxInterceptor` that writes audit rows (before/after JSONB, actor, correlation id) and collected
  domain events as outbox rows in the same `SaveChanges` transaction. `AddInfrastructure()` DI extension.
- Seeder (Bogus, fixed seed), applied in Development:
  - 6 markets, ~12 adjusters and 3 supervisors with varied authority limits, ~40 repairers
  - ~300 policies and ~300 claims across motor and property, covering every status and `pending_with` value
  - SLA breaches and near-breaches
  - existing reserves and payments
  - some pending approvals
  - message histories, including failed deliveries
  - documents: metadata plus small sample files in MinIO
- **Unit tests**: every allowed and forbidden transition; guards (approve without reserve, close with outstanding);
  authority limit boundary (equal to limit, over limit); outstanding calculation.

**Done when** migrations and seed run on startup, an integration test confirms no pending model changes
(`HasPendingModelChanges()` is false), and unit tests pass.

**As built (deviations):**
- Repository interfaces/implementations move to phase 2, next to the services that use them (no consumers yet).
- Outbox rows are enqueued explicitly by services via `IOutbox` in the unit of work, not collected from domain
  events by the interceptor — simpler and more visible; the interceptor only handles timestamps, version and audit.
- Audit hash chain: columns only; chaining deferred.
- Seeded documents move to phase 6 with the blob storage adapter.
- SLA defined as "next action due": restarts at every status change.
- Integration tests run against a throwaway Postgres container (Testcontainers) — audit/outbox atomicity,
  stale-version rejection, append-only audit, seed invariants, idempotent startup.
**Commits**: `feat(models): db entities and enums`, `feat(db): entity configurations and initial migration`,
`feat(db): raw-sql migration for audit, outbox trigger and views`, `feat(core): claim state machine and reserve rules`,
`feat(infra): repositories, unit of work, audit + outbox interceptor`, `feat(db): deterministic seed data`,
`test(domain): …`, `test(arch): layering rules`.

## Phase 2 — Core API (0:45)

**Structure for every endpoint in this and later phases:** a thin action in `Controllers/*Controller.cs` →
one method on an `I*Service` in `Claims.Application` → repositories/ports in `Claims.Infrastructure`. The
controller only binds the request, passes `If-Match`/`Idempotency-Key` values in, and maps `Result<T>` to
HTTP via `ResultExtensions`. Each service method gets unit tests with fake repositories.

**Tasks**
- Services: `IAuthService`, `IClaimService` (caseload, detail, transition, add note), `ITimelineService`,
  and `IReserveService.ApproveAsync/RejectAsync` in `Application/Services/<Module>/`. Their request/response
  DTOs go in `Application/Dtos/<Module>/`, validators in `Application/Validators/`, and entity → DTO
  mappers in `Application/Mapping/`.
- Controllers: `AuthController`, `ClaimsController`, `ReservesController` (supervisor actions only for now).
- Auth: `POST /auth/login` issues a JWT; `GET /me`. Role policies. Row-level filter so adjusters see only
  their own caseload and market.
- Cross-cutting:
  - ProblemDetails middleware and validation mapping
  - correlation-id middleware
  - ETag/`If-Match` handling (`412`/`428`)
  - `Idempotency-Key` handling
  - health checks
  - Serilog structured logs
- Endpoints:
  - `GET /claims`: views, filters, sort, paging, search
  - `GET /claims/{id}`: returns `allowedTransitions` and an ETag
  - `POST /claims/{id}/transitions`
  - `POST /claims/{id}/notes`
  - `GET /claims/{id}/timeline`
- Supervisor endpoints `POST /reserves/{id}/approve|reject`. They are built here because they are small; the
  reserve endpoints follow in phase 5.
- Export OpenAPI to `contracts/openapi.json`; frontend `npm run gen:api` generates types from it.
- **Integration tests** (Testcontainers):
  - caseload filters
  - a transition writes an audit row in the same transaction
  - a stale `If-Match` gets `412`
  - an adjuster can't read another market's claim

**Done when** Swagger shows the contract and you can log in, list, open and transition a claim.

**As built (deviations):**
- **Restructured to one backend project** at the user's request ([ADR 0014](adr/0014-single-backend-project.md)):
  Application/Domain/Infrastructure are folders of `Claims.Api`; `Claims.Models` and the `Claims.Worker` host stay
  separate. Architecture tests now enforce the layering by namespace. Unit tests merged into `Claims.UnitTests`.
  Folder references to `Claims.Application`/`Claims.Infrastructure` in later phases mean those folders.
- Read side: list screens use query ports (`IClaimQueries`, `ITimelineQueries`) returning flat rows from one SQL
  projection; write side uses repositories returning aggregates.
- Caseload response also returns tab counts; claim detail includes pending reserve changes (supervisors need
  their ids before the phase 5 reserves endpoint exists). Notes are allowed for anyone who can read the claim;
  transitions only for the assigned adjuster. Other markets' claims return 404, not 403.
- `Idempotency-Key` moves to phase 6/7 with the endpoints that need it (uploads, messages).
- Hand-written validators instead of FluentValidation (one less dependency for a handful of rules).
- Added: login rate limiting, timing-safe login for unknown users, secure-by-default authorization (fallback
  policy), `contracts/openapi.json` guarded by a drift test, worker composition test.
**Commits**: `feat(api): auth and cross-cutting middleware`, `feat(api): caseload and claim detail`,
`feat(api): status transitions with ETag`, `test(api): integration tests`, `chore(contracts): export openapi`.

## Phase 3 — Screen: App shell, Login, Caseload (0:35) ⭐

**Tasks**
- MUI theme (compact density, brand palette) and `AppShell`: top bar with user menu and market/currency, left nav.
  Leave a placeholder for the bell (phase 10).
- API client: JWT header, `If-Match` from cached ETag, ProblemDetails parsing, `queryKeys` module.
- Login page with auth guard and redirect.
- **Caseload** (`/claims`):
  - view tabs: My actions / Waiting on others / All
  - DataGrid with server-side paging, sort and filter
  - status, priority and SLA chips; money formatting
  - filters and search synced to the URL
  - skeleton, empty and error states
  - row click opens the claim
- Component tests: filters ↔ URL, error state.

**Done when** an adjuster logs in, sees their seeded caseload, filters it and opens a claim.
**Commits**: `feat(ui): app shell and login`, `feat(ui): caseload grid with URL-synced filters`.

**As built (deviations):**
- No left nav yet: there is one screen. It arrives with the dashboard (phase 9); the top bar carries the app
  name and a user menu (role, market, reserve authority, supervisor, sign out).
- Session: token in memory + `sessionStorage`, auto sign-out at `expiresAt`, any 401 ends the session and the
  login page says it expired. Deliberate sign-out drops `returnTo`, so the next person starts at the caseload;
  `returnTo` only accepts same-app paths (no open redirect). The query cache is cleared on every sign-in/out.
- Screens are lazy-loaded routes (the data grid is ~45% of the bundle) with a route error page that offers a
  reload when a chunk is missing after a release.
- `If-Match`: the client takes an `ifMatch` option and returns the `ETag`; first used by phase 4 mutations.
- Backend fixes found by using the screen: closed claims now sort last by "next action due" (they have none);
  the API serialises numbers strictly, so the contract no longer types integers as `number | string`.
- Search covers claim no., external reference, policy no. and policyholder — not vehicle registration yet.
- Tests: MSW at the network layer, so the real client (headers, problem details, 401) runs in component tests.

## Phase 4 — Screen: Claim Workspace core (0:40) ⭐

**Tasks**
- Route `/claims/:id`:
  - sticky header: number, status, "Pending with" banner, priority, SLA countdown, actions from `allowedTransitions`
  - tab container synced to the URL
- **Overview** tab: policyholder and parties, policy and coverages, loss event, vehicle or property card, notes with an add-note form.
- **Activity** tab: timeline from `/timeline` showing actor, action and before → after.
- **Change status** modal:
  - asks for a reason when required
  - on `412`, keeps the input and shows a conflict banner with reload
  - on success, invalidates the claim's queries
- Component test: status modal success path and the `412` path.

**Done when** the adjuster can review a claim fully and move it through its lifecycle, and the Activity tab shows each change.
**Commits**: `feat(ui): claim workspace header and overview`, `feat(ui): status change modal with conflict handling`,
`feat(ui): activity timeline`.

**As built (deviations):**
- Backend addition: `GET /claims/{id}/notes` (newest first, 200 max) via the read-side query port; `NoteDto` now
  carries `createdBy {id, displayName}` — the detail DTO had no notes and the overview needs them.
- The status dialog changes **the version the user saw when they opened it**, not whatever a background refetch
  brought in since; otherwise a focus refetch could silently turn a conflict into an overwrite. On `412` it keeps
  the reason, disables submit and offers "Reload claim", which refreshes the choices (an option that is no
  longer possible is cleared). Tested, and verified against the real API with a change made from another client.
- Banner states who has the next move (you, supervisor approval with the pending count, claimant, repairer),
  read-only when the claim is someone else's, closed when closed.
- "Add note" in the header switches to Overview and focuses the note field; Ctrl+Enter saves.
- Activity shows the server's summary, actor and role, reason, and the changed fields (before → after) with
  timestamps formatted; "Show older activity" pages with the keyset cursor.
- "Caseload" in the header returns to the list with the filters the user left it with.
- One UI commit instead of three: the page wires the dialog and the timeline together.

## Phase 5 — Workflow: Financials & reserves (0:25)

**Tasks**
- API: `GET/POST /claims/{id}/reserves` (`If-Match`, authority check, `PendingApproval`, `pending_with`).
- **Financials** tab:
  - reserve / paid / outstanding per category, plus totals
  - pending rows flagged "Awaiting supervisor"
  - ledger history
- **Adjust reserve** modal:
  - shows the current amount and the adjuster's authority limit
  - warns live when the change will need supervisor approval
- Tests:
  - integration: an over-limit change moves the claim to "Waiting on others"
  - integration: supervisor approval returns it
  - component: the authority warning appears

**Done when** the adjuster can set reserves, and an over-limit change shows "Pending with Supervisor" and leaves My actions.
**Commits**: `feat(api): reserve ledger endpoints with authority limits`, `feat(ui): financials tab and reserve modal`.

**As built (deviations):**
- `GET /claims/{id}/reserves` returns the ledger (newest first, with requester/decider names) plus what the UI
  needs to offer a change: the categories the line of business can carry (motor: own damage, third-party
  property/injury, expenses; property: property damage instead of own damage), `canChange` with the reason when
  not, and the caller's authority limit when they work the claim. Totals come from the claim detail, as before.
- `POST` returns `{ id, status, claim }` with the claim's new ETag, so the page updates totals and pending-with
  without another round trip. A change within authority leaves the claim row unchanged; the repository still
  bumps its version, so If-Match covers reserves too.
- Reason is required. Closed and declined claims refuse changes. New amount below paid, unchanged, or with more
  than two decimals → `400` on `newAmount`; a second pending change in a category → `409`.
- Fix found on the way: after a supervisor decision the claim went back to the adjuster even when it was
  awaiting the claimant; it now returns to whoever the status says acts next.
- The modal does its arithmetic in whole pence (`lib/money.ts`) so the "needs approval" warning can't be off by
  rounding; the API still decides. "Adjust reserve" is also in the header.

## Phase 6 — Workflow: Documents (0:25)

**Tasks**
- `IBlobStorage` with a MinIO/S3 implementation (AWS SDK S3 client pointed at MinIO).
- API: multipart upload with a type/size allow-list, SHA-256, `Idempotency-Key`; list; download via pre-signed URL.
- Orphan-blob cleanup noted as a worker job (implement if time allows).
- **Documents** tab: category filter, drag-and-drop upload with progress, download, image preview.

**Done when** the adjuster can upload a photo or estimate, see it listed and download it.
**Commits**: `feat(infra): S3-compatible blob storage`, `feat(api): document upload/download`, `feat(ui): documents tab`.

**As built (deviations):**
- Download is `GET /documents/{id}/link?inline=` returning `{ url, expiresAt }` (a 5-minute pre-signed URL)
  instead of a 302: the browser can't send the bearer token from an `<img>` or a download link, so the app asks
  for a link with the token and then uses it directly. `inline` is honoured only for images and PDFs; text and
  e-mail always download, so stored content can't render as a page.
- Allow-list: jpg/jpeg, png, webp, pdf, docx, xlsx, txt, eml, up to 20 MB, and the first bytes must match the
  extension (a renamed `.exe` is refused). The stored content type is the server's, not the browser's; file
  names lose any path and control characters; storage keys are `claims/{claim}/{document}`, never the file name.
- `Idempotency-Key` is required and scoped to the user (stored as `{userId}:{key}`), so one person's key can't
  collide with or reveal another's upload. Replay → `200` with the first document, new → `201`. The UI makes
  one key per file and reuses it on retry.
- Uploads: assigned adjuster only (others read). Blob first, then metadata + audit + `DocumentUploaded` outbox
  event in one transaction; if that fails the blob is deleted. The orphan sweep job is not built (noted).
- Integration tests run a throwaway MinIO container next to PostgreSQL (generic container: the Testcontainers
  MinIO module lags the core version used here).
- No seeded documents: seeding would need blobs in storage as well as rows. Documents start empty.
- Also fixed: a phase 3 caseload test that read the request as soon as the grid appeared, which raced under load.

## Phase 7 — Workflow: Repairers, messages & worker (0:40)

**Tasks**
- API:
  - `GET /repairers`
  - `POST /claims/{id}/repair-assignments`
  - `GET/POST /claims/{id}/messages`: `202` with status `Queued`, plus an outbox row
  - `POST /messages/{id}/retry`
- **Claims.Worker**:
  - `OutboxDispatcher`: LISTEN wake-up plus polling, `FOR UPDATE SKIP LOCKED` with a lease, handler routing
  - `MessageDeliveryHandler`:
    - sends via `INotificationChannel`, implemented by `StubNotificationChannel`: no provider, just returns
      success with a generated provider message id and logs the send
    - status Sending → Delivered/Failed
    - records each attempt
    - backoff with jitter, max 5 attempts
    - emits `MessageFailed`
  - Stub config `Notifications:Stub:FailureRate` (default 0) makes a share of sends fail, to show retries and failures.
- **Repairer & Messages** tab:
  - current assignment; assign/change repairer dialog filtered by specialism and market
  - message thread with a status chip per message
  - expandable attempt history
  - Retry on failed messages
  - polls while any message is in flight
- Tests:
  - integration: two dispatchers don't double-process a row
  - unit: backoff schedule

**Done when** a message moves Queued → Delivered on screen with a logged stub send, and setting the stub failure rate to 1.0 shows retries and then Failed.
**Commits**: `feat(api): repairer assignment and messages`, `feat(worker): outbox dispatcher with SKIP LOCKED`,
`feat(worker): message delivery with retries`, `feat(ui): repairer and messages tab`.

**As built (deviations):**
- The dispatcher lives in `Claims.Api/Infrastructure/Outbox` (`OutboxProcessor` + `OutboxDispatcher`) and the
  worker project only composes it, so integration tests drive the real processor without a host. Rows are claimed
  in one `UPDATE … WHERE id IN (SELECT … FOR UPDATE SKIP LOCKED) RETURNING` with a lease; results are written only
  by the worker that still holds the lease. A handler that throws is retried with backoff and parked after 10 tries.
  Events with no handler yet (status changes, documents, reserve decisions) are marked done.
- Wake-up: the unit of work sends `NOTIFY outbox` after a commit that queued events (a failed NOTIFY is ignored);
  the worker `LISTEN`s and also polls every 5 s, reconnecting the listener if it drops.
- Delivery: one attempt per run. Success → Delivered. A temporary failure → Sending, attempt recorded, outbox row
  rescheduled (base × 1, 3, 12, 60 with ±20% jitter: 10 s, 30 s, 2 min, 10 min by default; `Delivery:RetryBaseDelay`
  is 2 s in Development). A permanent failure or the fifth failure → Failed + `MessageFailed` event (its
  notification handler comes with the notification bell). Status goes Queued → Delivered directly on a first-time
  success; Sending means "retrying".
- `POST /messages` requires `Idempotency-Key`, scoped per user like uploads; a replay returns 200 with the first
  message. Retry resets the attempt count and keeps the history; attempt numbers carry on.
- Assignment: assigned adjuster only, not on closed or declined claims; the repairer must be active, in the claim's
  market and serve its line of business (`Both` serves either). The previous assignment is cancelled in the same
  save. The claim's `PendingWith` is not changed (nothing yet brings an estimate back to move it on).
- `AuditInfo` gained `Details` (copied into the audit row of added entities) so the timeline can say "Repairer
  assigned: name" without a join.
- No If-Match on assignment or messages: they add rows rather than edit the claim, and only the assigned adjuster can
  make them.

## Phase 8 — Hardening & documentation (0:20)

**Tasks**
- Go through every screen for loading, empty and error states. Add a global error boundary.
- `queryClient` defaults: retries on reads only, refetch on window focus.
- README:
  - prerequisites; one-command start (`docker compose up`, `dotnet run` ×2, `npm run dev`)
  - seeded logins
  - architecture summary with ADR links
  - known gaps and next steps
- AI Journal: final reflection on how AI affected pace and quality.
- Re-export OpenAPI and regenerate types; run all tests.

**Done when** a fresh clone runs by following the README.
**Commits**: `fix(ui): error and empty states`, `docs: README, known gaps, journal`.

---

## ✂️ Beyond the cut line — dashboards & notifications

## Phase 9 — Dashboard (0:30)

- API `GET /dashboard/summary`, built from `claim_financials` and caseload aggregates and scoped to the adjuster.
- `/dashboard` screen:
  - KPI tiles: open, my actions, SLA breached, due in 48h, total outstanding, pending approvals
  - charts: claims by status, ageing buckets, outstanding by category/LOB
  - every tile and bar deep-links to the caseload with that filter
- Make the dashboard the post-login landing page; the caseload stays one click away.

**Commits**: `feat(api): dashboard summary`, `feat(ui): dashboard`.

## Phase 10 — Notification bar (0:35)

- Worker handlers create `notifications` rows from `ReserveDecided` and `MessageFailed`, plus an
  `SlaMonitor` scheduled job that raises `SlaApproaching` 24h before the SLA is due.
- API: `GET /notifications` (unread count + list), `POST /notifications/{id}/read`, `read-all`.
- UI:
  - bell with unread badge in the AppShell, polled every 30s
  - drawer listing notifications with mark-read; clicking one opens the claim
  - global snackbar for mutation success/failure across the app

**Commits**: `feat(worker): notification handlers and SLA monitor`, `feat(api): notifications`,
`feat(ui): notification bell, drawer and toasts`.

## Phase 11 — Stretch / next

| Item | Why next |
|---|---|
| Supervisor approvals screen | Completes the reserve workflow in the UI (API already exists). |
| Server-Sent Events for notifications and message status | Replaces polling, so updates arrive immediately. |
| Keycloak/Zitadel SSO (OIDC/SAML) | Production identity ([ADR 0009](adr/0009-authentication.md)). |
| Audit chain verification endpoint/job + periodic hash checkpoint export | Stronger tamper evidence ([ADR 0007](adr/0007-append-only-audit-log.md)). |
| Claim intake API (`POST /claims` idempotent on `source_system`+`external_reference`) / DB sync | External portals feeding the workbench. |
| Real email/SMS provider adapter for `INotificationChannel` (replaces the stub; no other code changes) | Actually reach repairers and adjusters outside the portal. |
| Document malware scan + thumbnails (async handlers) | Production document safety. |
| Broker (Service Bus / SQS) behind the dispatcher | When a module leaves the monolith ([ADR 0006](adr/0006-transactional-outbox.md)). |
| pgvector semantic search over notes/documents | "Find similar claims", fraud signals. |
| Playwright E2E, CI pipeline, container images for API/worker | Delivery maturity. |
| Observability: OpenTelemetry traces/metrics, outbox lag metric | Operating the worker in production. |

---

## Definition of done (every phase)

- Builds and runs locally from the README.
- New backend rules have unit tests; new endpoints have at least one integration test on the main path.
- OpenAPI re-exported and frontend types regenerated if the contract changed.
- UI handles loading, empty and error states for anything new.
- Committed with a meaningful message; AI Journal entry added.

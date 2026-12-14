# AI Working Journal

Running log of how AI (Claude Code, model Claude Opus 5.5) was used on the Claims Workbench: what was
asked, what it proposed, what I accepted, and where I overrode or corrected it — with reasoning.

> Format per entry: **Asked** · **AI proposed** · **Decision** (accepted / modified / overridden) · **Why**

---

## Session 1 — 2026-12-13 · Problem decomposition & technology decisions

### 1. Initial decomposition
- **Asked:** Read the brief; propose frontend, backend, database, workflows, screens and data model. No code yet.
- **AI proposed:** .NET 10 + React/TS + **SQLite**, 8-state claim lifecycle, 6 adjuster workflows, 2 main
  screens + modals, ~13-table data model, header-based mock user, MailHog for email.
- **Decision:** Used as a starting point only; I asked to go through each decision one by one.

### 2. Frontend state management — accepted with my reasoning
- **AI proposed:** React + TS + Vite with TanStack Query.
- **Decision:** Accepted. Explicitly **rejected Redux**: everything the adjuster sees comes from the backend,
  so a client store would duplicate server state. TanStack Query for server state; URL/local state for UI.

### 3. Database — overridden (SQLite → PostgreSQL)
- **AI proposed:** SQLite for zero-install reviewer experience, Postgres as "production target".
- **Decision:** **Overridden.** The tool should be designed as production-ready. PostgreSQL: relational,
  JSONB for text-heavy/variable data, pgvector option later, outbox + audit log in the same transactional
  store, LISTEN/NOTIFY to wake the consumer.
- **AI pushback I accepted:** LISTEN/NOTIFY only as a wake-up hint (lost when no listener, ~8 KB payload,
  breaks with PgBouncer transaction pooling) — outbox table stays source of truth with polling fallback and
  `SKIP LOCKED`. Document binaries must not live in Postgres (hurts backups/HA). pgvector deferred (YAGNI).
  Audit hash chain per claim rather than global (global chain serialises all writes).

### 4. Document storage & cloud — my call
- Blobs in object storage (Azure Blob or S3), metadata in Postgres. **Cloud-agnostic**, MinIO locally
  (AI had recommended Azure).

### 5. Async processing — my call
- Monolith (no microservice need yet) with a **separate worker process** so it scales independently.
  Future: Service Bus / SQS behind the same outbox.

### 6. Authentication — modified
- **AI proposed:** Keycloak locally or a JWT-shaped mock.
- **Decision:** Skip real IdP — not assessed. Simple username/password → JWT; production path is an identity
  service (Keycloak/Zitadel) with SSO via OIDC/SAML.

### 7. Reserve authority & supervisor — modified scope
- Over-limit reserve changes flag to the supervisor and **leave the adjuster's pending list** (AI suggested a
  separate `pending_with` field rather than a lifecycle status — accepted).
- I later **cut supervisor screens** from scope; adjuster sees "pending with supervisor", approvals via API only.

### 8. Repairer communication — my call
- Async via outbox only, independent of the portal; every message logged with visible delivery status.

### 9. Claim intake — my call
- Seeded data (hundreds of varied claims). Real claims will come from external portals/APIs or another DB.

### 10. Mail delivery — overridden (MailHog → stub)
- **AI proposed:** SMTP to MailHog locally.
- **Decision:** **Overridden** — stub channel that only marks mail/notifications as sent. AI added a
  configurable failure rate so retries/failures can still be demonstrated.

### 11. Backend structure — my requirements
- Controller → Service layering; **controllers never talk to the database**. AI added NetArchTest
  architecture tests so the rule is enforced, not just documented.
- DB entities in a **separate project (`Claims.Models`)** for a clean code-first migration workflow.
  AI first interpreted "separate folder" as a folder inside Domain — corrected to a project. Request/response
  types named **DTOs** to avoid two meanings of "Models".

### 12. Planning output
- AI produced DESIGN.md, 13 ADRs and IMPLEMENTATION_PLAN.md.
- **Caught:** AI's own estimate showed phases 0–8 already fill the 5h cap, so dashboards/notifications sit
  beyond a cut line — prioritising core adjuster screens first was my explicit instruction.

---

## Session 2 — 2026-12-13 · Phase 0: scaffolding

- **Asked:** Start phase 0 per the plan.
- **AI did:** git repo, `.gitignore` (assessment `.docx` excluded), Docker Compose (Postgres 17, MinIO + bucket
  init), .NET 10 solution with the agreed layered projects and references, `dotnet-ef` as a local tool,
  architecture tests, Vite React-TS app with MUI / TanStack Query / React Router / RHF / Zod / Vitest / MSW.
- **Caught during scaffolding (AI):**
  - `dotnet tool install dotnet-ef` pulled **v11** while projects target .NET 10 / EF Core 10 → pinned to 10.x.
  - Vite template ships **TypeScript 7**; `openapi-typescript` (our contract → types generator) needs the
    TS 5 compiler JS API, which TS 7's native port doesn't expose → pinned TypeScript 5.9 rather than forcing
    `--legacy-peer-deps`.
  - The template's tsconfig had **no `strict: true`** because TS 7 defaults it on — after pinning TS 5 strict
    mode would have silently been off. Added explicitly (plus `noUncheckedIndexedAccess`).
- **Verification, not trust:** architecture tests were proven to bite by adding a throwaway controller that
  referenced Infrastructure — 2 rules failed as expected; probe deleted, 8/8 pass.
- Smoke run: API serves OpenAPI, worker starts, Vite serves the shell and proxies `/api` to the API.

## Session 3 — 2026-12-13 · Phase 1: data model, domain rules, seed

- **Asked:** Start phase 1.
- **AI did:** 20 code-first entities in `Claims.Models`; Fluent configurations (snake_case, enums as text +
  auto-generated CHECK constraints, JSONB owned types, trigram indexes, partial unique index "one pending reserve
  per category"); generated `InitialSchema` + hand-written raw-SQL migration (partitioned append-only
  `audit_log`, outbox `NOTIFY` trigger, `claim_financials` view); domain rules with 48 unit tests; audit
  interceptor + unit of work + outbox; a deterministic Bogus seeder; Testcontainers integration tests.
- **Verified rather than assumed:** ran `UPDATE`/`DELETE`/`TRUNCATE` against `audit_log` by hand — all rejected
  (now also an integration test). Wrote SQL invariant checks over the seeded data instead of eyeballing it.
- **Caught by those checks (AI's own bugs):**
  - The audit interceptor overwrote `UpdatedAt` on insert, flattening seeded history to "now" → it now respects
    explicit timestamps.
  - 132 of 198 open claims showed as SLA-breached — the SLA clock ran from first report, so any claim older than
    its target was "late" forever. Made a product call: **SLA = next action due**, restarting at each status
    change (documented in DESIGN). Breaches dropped to a realistic 78.
  - One audit row and some retry timestamps landed in the future for claims reported minutes ago → clamped to now.
  - A stale-write test compared a JSONB column with `LIKE` → Postgres rejected it; asserted on correlation id.
- **Deviations from the plan (recorded in IMPLEMENTATION_PLAN):** repositories moved to phase 2 with their
  services; outbox enqueued explicitly via `IOutbox` instead of interceptor-collected domain events; audit hash
  chain deferred (columns exist); seeded documents moved to phase 6 with blob storage.

## Session 4 — 2026-12-14 · Phase 2: core API, then one backend project

- **Asked:** Start phase 2. Mid-phase: **"instead of creating multiple projects per claims.*, create one project
  only for apis and all"** — a reversal of my earlier six-project split. I asked four clarifying questions
  instead of guessing; the user chose: keep `Claims.Models` separate, keep a thin `Claims.Worker` host, enforce
  layering with namespace-based architecture tests, commit after restructuring.
- **AI did:** JWT login + `/me`, caseload (tabs with counts, filters, search, sort, paging), claim detail with
  allowed transitions + ETag, transitions with `If-Match` (428/412), notes, audit-backed timeline with keyset
  paging, supervisor approve/reject; correlation ids, ProblemDetails, health checks, Serilog, login rate limit;
  committed OpenAPI contract + generated frontend types. Then folded Application/Domain/Infrastructure into
  `Claims.Api` (ADR 0014) and rewrote the architecture tests by namespace.
- **Verified rather than assumed:**
  - With one project the compiler no longer keeps layers apart, so I re-proved the architecture tests: a probe
    controller using `ClaimsDbContext` and a domain class using a service broke 4 rules; probes removed.
  - Smoke-ran the restructured API **and** worker, not just the tests — which caught the next bug.
- **Caught (AI's own bugs):**
  - The worker crashed on start: `AddApplication()` now registered the login service, which needs a JWT issuer
    only the API has. Tests never built the worker host. Fixed (worker composes persistence + its own handlers
    only) and added a test that builds the worker with DI validation — proven to fail on the original bug.
  - Error responses went out as `application/json`: a controller-level `[Produces]` overrode
    `application/problem+json`. Caught by an integration test asserting the content type.
  - Supervisors had no way to learn a pending reserve change's id before phase 5 → claim detail now lists
    pending changes (the adjuster's "pending with supervisor" banner needs it anyway).
- **Supply chain:** NuGet flagged high-severity advisories: Serilog.AspNetCore 11 dragged in .NET 11
  System.Text.Json 11.0.0, and JwtBearer pulled Microsoft.Bcl.Cryptography 10.0.2. Pinned Serilog to its 10.x line
  and lifted Bcl.Cryptography to 10.0.16 rather than suppressing the warnings.

## Session 5 — 2026-12-14 · Phase 3: app shell, login, caseload

- **Asked:** move the repo to a separate GitHub account with a personal name/email, then start phase 3.
- **AI did:** rewrote the 15 commits' author to the personal identity (dates, messages and trees verified
  identical), pinned the remote to that account, pushed after the user signed in. Then the frontend: fetch
  client (JWT, `If-Match`, problem details → `ApiError`), session store, login with zod validation, auth guard,
  app shell + user menu, URL-synced caseload (tabs with counts, filters, debounced search, server sort/paging,
  skeleton/empty/error states), 29 component tests with MSW.
- **Verified in a real browser against the running API**, which found five things the tests did not:
  - **Closed claims sorted first** under "next action due" (oldest due dates). Backend fix + an integration test
    shown to fail before the fix.
  - **Tooltips replaced cell text for screen readers** — MUI's tooltip sets `aria-label`, so the policyholder
    cell was announced as "2014 Volkswagen Golf". Switched to `describeChild` and added a test.
  - **Sign-out kept `returnTo`**, so the next person would land on the previous user's claim.
  - **No error page for failed lazy chunks** — React Router's developer page showed during a dev-server reload.
  - The search placeholder promised registration search the API doesn't do; changed the text, logged the gap.
- **Caught (AI's own mistakes):** the generated TS types had every integer as `number | string` because the
  web JSON default accepts numeric strings; made the API strict instead of casting in the UI. The contract test
  located the repo via the build output folder, so it broke when built elsewhere; it now uses the source path.
- **Library drift:** MSW 3 renamed `onUnhandledRequest` to `onUnhandledFrame`, caught by the type check.

## Session 6 — 2026-12-14 · Phase 4: claim workspace

- **Asked:** stop my running processes so the user could run the backend; then "begin phase 4, it looks good".
- **AI did:** header with next-move banner, Overview (loss, insured item, policyholder and parties, policy and
  coverages, notes), Activity timeline, Change status dialog with If-Match; added the missing notes read endpoint
  (notes had a POST but no GET) with author names.
- **Design call surfaced, not buried:** taking the ETag from the live query would let a background refetch move an
  open dialog to a newer version, so a concurrent change would be overwritten without a 412. The dialog pins the
  version it opened with and moves only on an explicit reload — a test simulates exactly that refetch.
- **Verified against the real API:** changed a claim from a second client while the dialog was open → 412,
  reason kept, reload offered only the transitions valid for the new status, retry succeeded, both changes on
  the Activity tab.
- **Caught in the browser (tests passed):**
  - "Add note" from the Activity tab didn't focus the field: the tab switch renders as a router transition, so a
    one-frame delay was a guess. Now the field focuses itself when it mounts with a new request.
  - Activity printed raw ISO timestamps and the audit name `Sla due at`; now formatted and labelled
    "Next action due" like the caseload.
- **Test stability:** the first data-grid render is slow when every test file runs in parallel; raised the wait
  cap (a passing test never waits for it) instead of chasing timings.

## Session 7 — 2026-12-14 · Phase 5: financials and reserves

- **Asked:** why the debugger shows `OperationCanceledException` (answered: aborted duplicate requests from dev-mode
  StrictMode and fast navigation, logged as 499, handled by ASP.NET Core; no change made); then "begin on next phase".
- **AI did:** reserve ledger and change endpoints on top of the existing authority policy; Financials tab with
  per-category figures, totals, pending rows and history; Adjust reserve dialog with a live approval warning.
- **Decisions surfaced:**
  - A change within authority doesn't modify the claim row, so its version wouldn't move and a concurrent change
    could slip past If-Match. The repository marks the version modified when it adds a ledger row.
  - The warning compares in integer pence, not floats; the server stays the authority.
  - Found while writing tests: approving a reserve on a claim awaiting the claimant handed it to the adjuster.
    Now it returns to whoever the status names (test added).
- **Verified against the real API:** £32,000 on a £25,000 authority → warning, "Send for approval", claim pending
  with the supervisor; the supervisor approved through the API → back in My actions, history shows who
  approved and their note.

## Session 8 — 2026-12-14 · Phase 6: documents

- **Asked:** "pls start phase 6".
- **AI did:** S3 storage over MinIO (AWS SDK), upload/list/link endpoints with an allow-list, content sniffing,
  SHA-256 and user-scoped idempotency keys; Documents tab with drag and drop, progress, cancel, retry, category
  filter, image/PDF preview and download.
- **Decisions surfaced:**
  - A link endpoint instead of a redirect, because `<img>` and download links can't carry the bearer token.
  - Only images and PDFs open inline; everything else is sent as an attachment with `nosniff`.
  - Idempotency keys are namespaced by user, so they can't collide across users or confirm someone else's upload.
- **Problems hit:**
  - The Testcontainers MinIO module (4.15) isn't binary-compatible with core 4.17 → generic container.
  - EF couldn't translate ordering after projecting to a record → order before the projection.
  - Node's FormData parser rejects jsdom files in MSW → the fake server reads the multipart body as text.
  - A phase 3 test raced under load (grid visible before its request) → it now waits for the request.
- **Verified against the real API and MinIO:** dropped a PNG and an `.exe` on the drop zone → PNG uploaded and
  listed, `.exe` refused before upload; preview loaded from MinIO; the download link answered with
  `attachment`, the right type and `nosniff`; the timeline shows "Document uploaded".

## Session 9 — 2026-12-14 · Phase 7: repairers, messages and the worker

- **Asked:** "start phase 7".
- **AI did:** repairer list and assignment rules; messages queued with an outbox event (202); the outbox dispatcher
  (`FOR UPDATE SKIP LOCKED`, lease, LISTEN/NOTIFY plus polling); message delivery through a stub channel with
  backoff and jitter, five attempts, `MessageFailed`; Repairer & messages tab with the assign dialog, thread,
  status chips, attempt history, Retry and polling only while a message is in flight.
- **Decisions surfaced:**
  - The dispatcher sits in Infrastructure, not the worker project, so tests can run two of them against Postgres.
  - One delivery attempt per outbox run, rescheduling the same row, rather than new rows per retry.
  - The claim's "pending with" is left alone on assignment, since nothing yet returns an estimate to move it on.
- **Problems hit:**
  - The first test claim was declined, so assignment was refused (correctly); tests now pick an open claim.
  - Cancelled and new assignment audit rows share a timestamp, so their order in the timeline isn't fixed; the
    test checks both are there.
  - The collapsed attempt table was still in the page, duplicating "Delivered"; it now unmounts when closed.
  - The user's own API held the build output, so the check ran a separate build on port 5081 with a second dev
    server (`API_URL` now sets the dev proxy target).
- **Verified against the real API, worker and database:** with the stub failing every send, a new message went
  Queued → "Attempt 2 of 5 failed, retrying" → Failed after 5 attempts with Retry; after restarting the worker with
  sends succeeding, Retry delivered it as attempt 6 with a provider id, and the worker logged the send. Polling stopped
  once nothing was in flight. The assign dialog listed only GB motor repairers with the current one disabled.

---

## Reflections

_(to be completed at the end: AI's impact on pace and quality, where it was wrong, what I'd do differently)_

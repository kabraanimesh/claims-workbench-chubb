# Claims Workbench — ProtectYou Insurance

A unified workbench for motor and property **claims adjusters**: manage a caseload, review claims, move them
through their lifecycle, manage reserves (outstanding liability), attach documents and communicate with
partner repairers.

> Status: **Phase 1 — data model, domain rules and seed data.** See [docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md).

## Stack

| Layer | Choice | Decision record |
|---|---|---|
| Frontend | React + TypeScript + Vite, TanStack Query, MUI + DataGrid | [ADR 0003](docs/adr/0003-frontend-react-tanstack-query.md), [ADR 0004](docs/adr/0004-ui-library-mui.md) |
| Backend | ASP.NET Core (.NET 10), Controller → Service → Repository | [ADR 0002](docs/adr/0002-backend-dotnet.md), [ADR 0013](docs/adr/0013-controller-service-layering.md) |
| Async | Separate worker process, transactional outbox | [ADR 0001](docs/adr/0001-modular-monolith-and-separate-worker.md), [ADR 0006](docs/adr/0006-transactional-outbox.md) |
| Database | PostgreSQL 17 (EF Core code-first) | [ADR 0005](docs/adr/0005-database-postgresql.md) |
| Documents | S3-compatible object storage (MinIO locally) | [ADR 0008](docs/adr/0008-object-storage-for-documents.md) |

Full design: [docs/DESIGN.md](docs/DESIGN.md) · All decisions: [docs/adr](docs/adr/README.md) ·
AI usage: [AI_JOURNAL.md](AI_JOURNAL.md)

## Prerequisites

- .NET SDK 10
- Node.js 20+ (developed on 24)
- Docker Desktop (for PostgreSQL and MinIO)

## Run locally

```bash
# 1. Infrastructure (PostgreSQL + MinIO + bucket)
docker compose up -d

# 2. Backend (from repo root)
dotnet tool restore
dotnet run --project backend/src/Claims.Api        # API; migrates + seeds the DB on first start (Development)
dotnet run --project backend/src/Claims.Worker     # outbox worker (separate terminal)

# 3. Frontend
cd frontend
npm install
npm run dev
```

| Service | URL |
|---|---|
| Frontend | http://localhost:5173 |
| API / Swagger | _added in phase 2_ |
| MinIO console | http://localhost:9001 |

### Seed data

On first start in Development the API applies migrations and seeds deterministic demo data (fixed random
seed, dates relative to today): 6 markets (GB, IE, FR, DE, AU, SG), 42 repairers and 300 motor/property claims
across every status, including SLA breaches, reserves and payments, 25 reserve increases awaiting a supervisor,
repairer message histories (some failed deliveries) and a full audit timeline per claim.
The seeder skips if data already exists. To start fresh:

```bash
docker compose exec postgres psql -U claims_owner -d postgres -c "DROP DATABASE claims WITH (FORCE);" -c "CREATE DATABASE claims;"
```

**Seeded logins** (local demo only) — password for all: `Workbench!2026`

| Username | Role | Market(s) |
|---|---|---|
| `gb.adjuster1`, `gb.adjuster2` | Adjuster (higher / lower reserve authority) | GB |
| `ie.`, `fr.`, `de.`, `au.`, `sg.` + `adjuster1`/`adjuster2` | Adjuster | per prefix |
| `sup.uki` / `sup.continental` / `sup.apac` | Supervisor (API approvals only) | GB+IE / FR+DE / AU+SG |

### Database changes

Entities live in `backend/src/Claims.Models`; mappings in `Claims.Infrastructure/Persistence/Configurations`.
After changing either:

```bash
cd backend
dotnet tool run dotnet-ef migrations add <Name> --project src/Claims.Infrastructure --output-dir Persistence/Migrations
```

A test fails if the model and the migrations drift apart. Objects EF can't model (partitioned append-only
`audit_log`, outbox `NOTIFY` trigger, `claim_financials` view) live in the hand-written
`AuditOutboxAndViews` migration. In production the app would connect as a role with only
`INSERT, SELECT` on `audit_log`, with migrations run by a separate owner role; locally one role is used and
the append-only trigger still blocks `UPDATE`/`DELETE`/`TRUNCATE`.

## Tests

```bash
dotnet test backend/ClaimsWorkbench.slnx   # integration tests start a throwaway Postgres container (Docker required)
cd frontend && npm test
```

## Repository layout

```
backend/     .NET solution (Api, Application, Models, Domain, Infrastructure, Worker + tests)
frontend/    React SPA
contracts/   Committed OpenAPI contract (generated from the API)
docs/        Design, implementation plan, ADRs
```

## Key design decisions

_Summary to be finalised in phase 8 — see [docs/DESIGN.md](docs/DESIGN.md) and the ADRs meanwhile._

## Known gaps & next steps

_To be finalised in phase 8._

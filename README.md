# Claims Workbench — ProtectYou Insurance

A unified workbench for motor and property **claims adjusters**: manage a caseload, review claims, move them
through their lifecycle, manage reserves (outstanding liability), attach documents and communicate with
partner repairers.

> Status: **Phase 0 — scaffolding.** See [docs/IMPLEMENTATION_PLAN.md](docs/IMPLEMENTATION_PLAN.md).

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
dotnet run --project backend/src/Claims.Api        # API + Swagger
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

Seeded logins: _added in phase 1_.

## Tests

```bash
dotnet test backend/ClaimsWorkbench.slnx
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

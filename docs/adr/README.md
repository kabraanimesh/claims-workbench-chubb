# Architecture Decision Records

Lightweight ADRs: context → decision → alternatives → consequences. All accepted 2026-12-13.

| # | Decision |
|---|---|
| [0001](0001-modular-monolith-and-separate-worker.md) | Modular monolith API + separately scaled worker |
| [0002](0002-backend-dotnet.md) | ASP.NET Core on .NET 10 for the backend |
| [0003](0003-frontend-react-tanstack-query.md) | React + TypeScript + Vite, TanStack Query for server state, no Redux |
| [0004](0004-ui-library-mui.md) | MUI + MUI DataGrid |
| [0005](0005-database-postgresql.md) | PostgreSQL as system of record |
| [0006](0006-transactional-outbox.md) | Transactional outbox, LISTEN/NOTIFY as wake-up only |
| [0007](0007-append-only-audit-log.md) | Append-only, tamper-evident audit log |
| [0008](0008-object-storage-for-documents.md) | Document binaries in S3-compatible object storage (MinIO locally) |
| [0009](0009-authentication.md) | Username/password → JWT now; Keycloak/Zitadel SSO later |
| [0010](0010-optimistic-concurrency-etags.md) | Optimistic concurrency via ETag / If-Match |
| [0011](0011-reserve-authority-and-pending-with.md) | Reserve authority limits and the `pending_with` field |
| [0012](0012-api-contract-openapi.md) | Code-first OpenAPI as the committed FE/BE contract |
| [0013](0013-controller-service-layering.md) | Controller → Service → Repository layering; controllers never touch the DB |
| [0014](0014-single-backend-project.md) | One backend project with layers as folders (Models and Worker stay separate) |

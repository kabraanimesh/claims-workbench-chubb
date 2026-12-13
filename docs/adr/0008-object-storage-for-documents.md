# ADR 0008 — Document binaries in S3-compatible object storage

**Status:** Accepted

## Context
Claims accumulate photos, estimates, invoices and reports — large binaries. The design must stay
cloud-agnostic.

## Decision
- Binaries in **object storage** behind an `IBlobStorage` interface; **MinIO** (S3 API) locally.
- Postgres stores only metadata: file name, type, size, SHA-256, storage key, category, uploader, status.
- Downloads via short-lived pre-signed URLs (or streamed through the API).
- Production: any S3-compatible store (AWS S3, MinIO); an Azure Blob implementation of `IBlobStorage` if
  deployed on Azure.

## Alternatives considered
- **Binaries in Postgres (bytea / large objects)** — bloats backups, replication and failover; hurts HA.
- **Local disk** — not shareable across API replicas; not production-shaped.
- **Azure Blob (Azurite) only** — ties the design to one cloud.

## Consequences
- Two-step write (blob, then metadata row) → orphaned blobs possible on failure; a cleanup job removes
  blobs with no metadata row older than N hours.
- Malware scanning and thumbnailing can be added as async outbox handlers (`DocumentUploaded`).

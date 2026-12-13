# ADR 0005 — PostgreSQL as system of record

**Status:** Accepted

## Context
Claims data is inherently relational (policy → claim → reserves/payments/documents/assignments) and needs
ACID transactions: a status change, its audit record and its outbox event must commit together. Data is
also text-heavy (loss descriptions, notes, messages) and some shapes vary by product (vehicle vs property,
coverages). The tool must be production-ready, highly available, and cloud-agnostic.

## Decision
**PostgreSQL 17**, accessed via EF Core (Npgsql).
- Relational core with foreign keys and check constraints.
- **JSONB** for variable-shape data (insured item details, coverages, addresses, audit before/after,
  outbox payloads) — queryable and indexable (GIN).
- Full-text / trigram search for claim and policyholder lookup.
- Hosts the transactional **outbox** and the append-only **audit log** in the same database, so they share
  its transactions and HA.
- **pgvector** available later for semantic search over notes/documents without adding a new datastore.
- Production: managed Postgres with zone-redundant HA + PITR (Azure Database for PostgreSQL Flexible
  Server, Amazon RDS/Aurora, or self-managed Patroni) — keeps us cloud-agnostic.

## Alternatives considered
- **SQLite** — zero-install for reviewers, but no real concurrency, no JSONB/LISTEN-NOTIFY, not a
  production target.
- **SQL Server** — natural .NET pairing (rowversion, temporal tables); licensing cost and weaker JSON/
  extension ecosystem; heavier local container.
- **Document DB (MongoDB/Cosmos)** — flexible schema, but the domain is relational and multi-entity
  transactions are central.

## Consequences
- Local run needs Docker (`docker compose up`); documented in README.
- `LISTEN/NOTIFY` is usable as a wake-up signal for the worker ([0006](0006-transactional-outbox.md)).
- Connection pooling (PgBouncer) in production must be in session mode for the worker's LISTEN connection,
  or the worker uses a direct connection for LISTEN.

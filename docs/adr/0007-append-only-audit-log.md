# ADR 0007 — Append-only, tamper-evident audit log

**Status:** Accepted

## Context
Claim decisions (status, reserves, communications) directly affect consumers and are subject to regulatory
and complaints review. We must be able to prove who changed what, when, and from what to what — and that
the record has not been altered.

## Decision
- An EF Core `SaveChanges` interceptor writes `audit_log` rows **in the same transaction** as every change
  (actor from the verified JWT, action, entity, `before`/`after` JSONB, correlation id).
- **Append-only** enforced in the database: the application role is granted `INSERT, SELECT` only, and a
  trigger rejects `UPDATE`/`DELETE`.
- **Tamper evidence**: each row stores `hash = sha256(prev_hash || canonical row)`, chained **per claim**
  (a global chain would serialise all writes across the system).
- Monthly **range partitioning** for retention/archival.
- The Activity tab in the UI reads from this table — one source of truth.

## Alternatives considered
- **Application logs only** — not queryable per claim, not transactional, easy to lose.
- **Temporal tables / CDC (Debezium)** — captures row changes but not business intent (reason, action
  name) and adds infrastructure.
- **External immutable store (e.g. WORM blob, ledger DB)** — stronger guarantees; a good production
  addition (periodic export of hash checkpoints), not needed to start.

## Consequences
- Every write costs one extra insert; acceptable.
- Schema changes to audited entities don't break history (JSONB snapshots).
- Per-claim chains need a lock on the claim row during write — already held by the optimistic concurrency
  update ([0010](0010-optimistic-concurrency-etags.md)).

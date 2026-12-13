# ADR 0010 — Optimistic concurrency via ETag / If-Match

**Status:** Accepted

## Context
Several actors can change a claim: the assigned adjuster (possibly in two tabs), a supervisor, the worker.
Silent last-write-wins could, for example, close a claim based on stale financials.

## Decision
- `claims.version` (integer) is an EF Core concurrency token, incremented on every change to the claim or
  its child records that affect decisions (status, reserves, assignment).
- `GET /claims/{id}` returns `ETag: "<version>"`. Mutations require `If-Match`; mismatch → `412`,
  missing → `428`.
- The UI keeps the user's input on `412`, explains the conflict and offers to reload.

## Alternatives considered
- **Pessimistic locking / check-out** — blocks colleagues, needs lock expiry handling; poor fit for web UIs.
- **Last-write-wins** — unacceptable for financial and status decisions.

## Consequences
- Clients must send `If-Match` — handled once in the shared API client.
- Conflicts are rare in practice (one adjuster per claim) but handled explicitly.

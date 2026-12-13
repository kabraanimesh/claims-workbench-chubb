# ADR 0011 — Reserve authority limits and the `pending_with` field

**Status:** Accepted

## Context
Outstanding liability is managed through reserves. Adjusters have authority limits; changes above the limit
need supervisor approval. While waiting, the claim should not sit in the adjuster's to-do list. No supervisor
screens are built this phase.

## Decision
- Reserves are an **append-only ledger** per category; outstanding = Σ approved reserves − Σ payments
  (computed, never edited directly).
- A change that takes the claim's total incurred above the adjuster's limit is stored as `PendingApproval`,
  excluded from outstanding, and sets `claims.pending_with = Supervisor`.
- `pending_with` (Adjuster/Supervisor/Claimant/Repairer) is **separate from lifecycle status**: status says
  where the claim is, `pending_with` says whose move it is. The caseload's "My actions" view is
  `pending_with = Adjuster`.
- Supervisors approve/reject through role-protected API endpoints (Swagger) this phase; supervisor UI later.

## Alternatives considered
- **A `PendingApproval` lifecycle status** — conflates two dimensions; the claim would lose its real status
  and need to restore it afterwards.
- **No authority limits** — unrealistic for insurance controls.

## Consequences
- Adjusters see "Pending with Supervisor" on the claim and in "Waiting on others".
- One pending change per category (partial unique index) avoids conflicting approvals.
- Supervisor decisions emit `ReserveDecided` events → in-app notification to the adjuster (phase 2).

# ADR 0006 — Transactional outbox, LISTEN/NOTIFY as wake-up only

**Status:** Accepted

## Context
Messages to repairers, notifications and other side effects must happen reliably after a business change
commits — never lost if a process crashes, never sent for a change that rolled back — and must not make
the adjuster wait on external partners.

## Decision
- The API writes an `outbox_messages` row **in the same transaction** as the business change and its audit row.
- After commit it issues `NOTIFY outbox` as a **wake-up hint**.
- The worker `LISTEN`s and also **polls** every few seconds; it claims work with
  `SELECT … FOR UPDATE SKIP LOCKED` and a lease (`locked_until`), so multiple worker replicas are safe.
- Delivery is **at-least-once**; handlers are idempotent.
- Retries use exponential backoff with jitter; after max attempts the item is marked failed and surfaced
  (e.g. message status `Failed` with a Retry action).

## Alternatives considered
- **LISTEN/NOTIFY as the transport** — notifications are dropped when no listener is connected, payloads
  are capped (~8 KB), and they don't work through PgBouncer transaction pooling. Fine as a hint, not as a
  source of truth.
- **Message broker now (Service Bus / SQS / RabbitMQ)** — extra infrastructure and a dual-write problem
  (DB + broker) unless we still use an outbox. Deferred until a consumer leaves the monolith.
- **Fire-and-forget from the API** — loses work on crash; couples API latency to partners.

## Consequences
- Async latency ≈ milliseconds normally, ≤ poll interval worst case.
- Moving to a broker later = the dispatcher publishes outbox rows to the broker; producers unchanged.
- Outbox table needs housekeeping (delete/archive processed rows after N days).

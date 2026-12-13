# ADR 0001 — Modular monolith API + separately scaled worker

**Status:** Accepted

## Context
The workbench has a handful of closely related capabilities (claims, financials, documents, partner
communication) owned by one team. Some work is asynchronous (messages to repairers, notifications, SLA
checks) and must not block adjusters or depend on external partners being available.

## Decision
- One deployable **API** (`Claims.Api`) organised internally into modules (Claims, Financials, Documents,
  Partners, Audit, Notifications).
- One deployable **worker** (`Claims.Worker`) in the same solution, sharing `Claims.Models`, `Claims.Domain`,
  `Claims.Application` and `Claims.Infrastructure` (layering in [0013](0013-controller-service-layering.md)), run as its **own process** so it scales and restarts independently of the API.

## Alternatives considered
- **Microservices per module** — independent deployability is not needed yet; would add network calls,
  distributed transactions and operational overhead with no current benefit.
- **`BackgroundService` inside the API** — simplest, but every API replica would also be a worker, and API
  load would slow event processing (and vice versa).

## Consequences
- Simple local dev and deployment (two processes, one DB).
- Module folders are the future service boundaries; the outbox ([0006](0006-transactional-outbox.md)) is the
  integration seam, so extracting a module later means pointing the dispatcher at a broker
  (Azure Service Bus / Amazon SQS).
- Workers must be safe to run as N replicas → `FOR UPDATE SKIP LOCKED` + leases.

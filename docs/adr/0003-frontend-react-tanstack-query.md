# ADR 0003 — React + TypeScript + Vite, TanStack Query, no Redux

**Status:** Accepted

## Context
The adjuster UI is an internal, authenticated, data-dense single-page app. Almost all of its state is
**server state** — claims, reserves, documents, messages — that can go stale while the adjuster works,
and that other adjusters/supervisors/the worker can change.

## Decision
- **React + TypeScript**, built with **Vite** (fast dev server start-up and HMR).
- **TanStack Query** owns all server state: caching, `staleTime`, background refetch, refetch on focus,
  retries, and mutation-driven invalidation.
- **No Redux.** UI state lives in the URL (filters, sort, paging, active tab) or in components (modals,
  form drafts). Auth/current user in a small React context.

## Alternatives considered
- **Redux / Redux Toolkit** — would duplicate the server cache in a client store and require hand-written
  loading/error/staleness logic; complexity without benefit when everything comes from the backend.
- **Angular** — strong forms and DI, common in enterprises; heavier setup and slower iteration for this scope.
- **Next.js** — SSR/server components add little to an internal, auth-gated workbench and complicate the
  "separate backend" boundary.

## Consequences
- Data freshness is an explicit, per-query decision (documented in DESIGN §2.5).
- Polling for async status (messages) is a one-line `refetchInterval` that turns off when nothing is in flight.
- Developers must use query keys consistently; a central `queryKeys` module enforces this.

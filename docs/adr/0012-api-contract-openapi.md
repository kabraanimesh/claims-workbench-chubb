# ADR 0012 — Code-first OpenAPI as the committed FE/BE contract

**Status:** Accepted

## Context
Frontend and backend must not drift. The brief asks who defines the contract.

## Decision
- The **backend owns and publishes** the contract: OpenAPI generated from the ASP.NET Core API and
  exported to `contracts/openapi.json`, committed to the repo.
- The frontend generates TypeScript types from that file (`openapi-typescript`) — no hand-written DTOs.
- Contract changes are visible in review as diffs to `openapi.json` and generated types.
- Conventions (ProblemDetails, ETag, Idempotency-Key, paging, money format) are documented in DESIGN §4.1.

## Alternatives considered
- **Contract-first (hand-written YAML, generate server stubs)** — purest consumer-driven approach, but
  slower and duplicative for a single team owning both sides.
- **GraphQL** — flexible reads, but adds complexity around caching, authorization and concurrency headers
  for little gain on a well-defined set of screens.

## Consequences
- A small script (`npm run gen:api`) regenerates types; CI could fail if the committed spec is stale.

# ADR 0014 — One backend project, layers as folders

**Status:** Accepted (amends [0013](0013-controller-service-layering.md) and [0001](0001-modular-monolith-and-separate-worker.md))

## Context
Phases 0–2 split the backend into six projects (`Api`, `Application`, `Domain`, `Infrastructure`, `Models`,
`Worker`) so the compiler would enforce the layering. For a small team and one deployable, that costs
navigation, project-reference plumbing and package-version drift across projects. The layering itself, not the
project boundaries, is what we care about.

## Decision
- **`Claims.Api` holds the whole backend.** The former projects are top-level folders/namespaces:
  `Controllers`/`Http`/`Auth`/`OpenApi` (HTTP), `Application` (services, DTOs, mapping, validation, ports),
  `Domain` (pure rules), `Infrastructure` (EF Core, migrations, seeding, adapters).
- **`Claims.Models` stays a separate, dependency-free project**: entities are the code-first source of truth and
  must not be able to pick up EF Core or attributes.
- **`Claims.Worker` stays a thin host project** referencing `Claims.Api`: the worker is still its own process
  that scales independently (ADR 0001), with one codebase. It composes persistence and its own handlers, not
  the HTTP use cases.
- **Layering is enforced by tests, not the compiler.** `Claims.Architecture.Tests` checks namespaces with
  NetArchTest — every rule from ADR 0013 still holds (controllers never touch EF/repositories/entities,
  Application never references EF/ASP.NET/Infrastructure, Domain depends only on Models, Infrastructure never
  reaches into the HTTP layer). The rules were proven to fail on a deliberate violation.
- Unit tests merge into one `Claims.UnitTests` project (`Domain/`, `Application/` folders).

## Consequences
- One place to look; one set of package versions; migrations run with `--project src/Claims.Api`.
- `internal` no longer separates layers (everything is one assembly), so a violation compiles and is caught
  by the architecture tests in CI rather than by the build. Keeping those tests green is mandatory.
- Splitting a module into its own service later is still along the same seams (namespaces/module folders).

## Alternatives considered
- **Keep six projects** — strongest compile-time guarantees, more ceremony than this codebase needs.
- **Also fold in Models** — rejected: the entity project's "no dependencies" guarantee is cheap and valuable.
- **Run the worker inside the API** — rejected: loses independent scaling (ADR 0001).

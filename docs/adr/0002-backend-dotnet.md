# ADR 0002 — ASP.NET Core on .NET 10

**Status:** Accepted

## Context
The brief allows C#/.NET or Java/Spring Boot. We need a mature REST stack with first-class OpenAPI,
validation, auth, ORM with migrations, and a hosted-worker model.

## Decision
ASP.NET Core on **.NET 10 (LTS)** with controllers, EF Core (Npgsql provider), FluentValidation, built-in
OpenAPI generation and RFC 9457 ProblemDetails. The worker uses the .NET Generic Host.

## Alternatives considered
- **Spring Boot 3 (Java 21)** — equally capable (Spring Data JPA, springdoc, Spring Security). Not chosen
  mainly on team familiarity and a single fast toolchain (`dotnet run`, `dotnet ef`, `dotnet test`).

## Consequences
- API and worker share one solution and one language; EF Core interceptors give a clean hook for
  audit + outbox writes ([0006](0006-transactional-outbox.md), [0007](0007-append-only-audit-log.md)).
- LTS release gives a long support window for a production tool.

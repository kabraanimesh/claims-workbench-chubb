# ADR 0009 — Username/password → JWT now; Keycloak/Zitadel SSO later

**Status:** Accepted

## Context
Authentication is not what this phase is evaluated on, but the audit log needs a **verified** actor and the
supervisor approval endpoints need role checks.

## Decision
- Seeded users with hashed passwords (ASP.NET Core `PasswordHasher`).
- `POST /auth/login` issues a short-lived signed JWT containing user id, role (`Adjuster`/`Supervisor`)
  and market.
- API uses standard JWT bearer authentication and role/policy-based authorization.
- **Production path**: a dedicated identity provider — **Keycloak or Zitadel** — offering SSO via OIDC and
  SAML. The API switches to validating IdP-issued tokens; authorization code is unchanged.

## Alternatives considered
- **Keycloak now** — realistic but ~45 min of setup on something not assessed.
- **Header-based user picker** — fastest, but the audit actor would be unverified, undermining
  [0007](0007-append-only-audit-log.md).

## Consequences
- No refresh tokens, password reset or lockout this phase (known gap).
- Token stored in memory/sessionStorage on the client; acceptable for an internal tool pending SSO.

# ADR 0004 — MUI (Material UI) + MUI DataGrid

**Status:** Accepted

## Context
Adjusters scan hundreds of claims and work in dense forms and tables. We need accessible, keyboard-friendly
components and a capable data grid without spending time on bespoke CSS.

## Decision
`@mui/material` for components and `@mui/x-data-grid` (MIT tier) for the caseload grid, with server-side
paging, sorting and filtering. A custom theme (compact density, brand palette) avoids the default
"Google" look.

## Alternatives considered
- **shadcn/ui + Tailwind + TanStack Table** — lighter and more customisable; more assembly time for a
  production-grade grid.
- **Ant Design** — strong tables/forms; heavier and more opinionated styling.
- **AG Grid** — best-in-class grid; overkill for the free tier's needs, commercial features not required.

## Consequences
- Fast delivery of a consistent, accessible UI.
- Larger bundle than a headless approach; acceptable for an internal desktop-first tool.

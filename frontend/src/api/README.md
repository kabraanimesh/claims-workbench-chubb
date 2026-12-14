# api/

- `schema.d.ts` — **generated** from `contracts/openapi.json` with `npm run gen:api`. Never edit by hand.
- `types.ts` — short names for the generated schema types.
- `client.ts` — fetch wrapper: bearer token, `If-Match`, `ETag` back, problem details → `ApiError`; a 401 ends the session.
- `queryKeys.ts` — every TanStack Query key, so invalidation after a mutation can't miss one.

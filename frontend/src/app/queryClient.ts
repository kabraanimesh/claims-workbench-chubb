import { QueryClient } from '@tanstack/react-query'

// Server state lives in TanStack Query (ADR 0003). Freshness rules per DESIGN §2.5:
// reads retry twice, mutations never retry automatically, data refetches when the window regains focus.
export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        retry: 2,
        refetchOnWindowFocus: true,
      },
      mutations: {
        retry: false,
      },
    },
  })
}

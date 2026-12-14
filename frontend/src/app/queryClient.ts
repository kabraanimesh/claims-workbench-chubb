import { QueryClient } from '@tanstack/react-query'
import { ApiError } from '@/api/client'

// Server state lives in TanStack Query (ADR 0003). Freshness rules per DESIGN §2.5: data refetches when the
// window regains focus; only transient failures (network, 5xx) are retried; mutations never retry on their own.
export function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: true,
        retry: (failureCount, error) => failureCount < 2 && (!(error instanceof ApiError) || error.isTransient),
      },
      mutations: {
        retry: false,
      },
    },
  })
}

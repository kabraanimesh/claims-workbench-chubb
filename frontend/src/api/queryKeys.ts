import type { CaseloadParams } from '@/features/caseload/caseloadParams'

// One place for query keys, so invalidation after a mutation can't miss a cache entry.
// Everything about one claim sits under ['claims', 'detail', id], so one invalidation refreshes all of it.
export const queryKeys = {
  me: ['me'] as const,
  claims: ['claims'] as const,
  caseloads: ['claims', 'list'] as const,
  caseload: (params: CaseloadParams) => ['claims', 'list', params] as const,
  claim: (claimId: string) => ['claims', 'detail', claimId] as const,
  claimNotes: (claimId: string) => ['claims', 'detail', claimId, 'notes'] as const,
  claimTimeline: (claimId: string) => ['claims', 'detail', claimId, 'timeline'] as const,
  claimReserves: (claimId: string) => ['claims', 'detail', claimId, 'reserves'] as const,
}

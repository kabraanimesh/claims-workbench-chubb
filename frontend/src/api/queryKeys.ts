import type { CaseloadParams } from '@/features/caseload/caseloadParams'

// One place for query keys, so invalidation after a mutation can't miss a cache entry.
export const queryKeys = {
  me: ['me'] as const,
  claims: ['claims'] as const,
  caseload: (params: CaseloadParams) => ['claims', 'list', params] as const,
  claim: (claimId: string) => ['claims', 'detail', claimId] as const,
}

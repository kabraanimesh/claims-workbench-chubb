import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiGet, apiRequest } from '@/api/client'
import { queryKeys } from '@/api/queryKeys'
import type { ReserveChangeRequest, ReserveChangeResult, ReserveLedger } from '@/api/types'
import type { VersionedClaim } from '@/features/claim/useClaim'

export function useReserveLedger(claimId: string) {
  return useQuery({
    queryKey: queryKeys.claimReserves(claimId),
    queryFn: ({ signal }) => apiGet<ReserveLedger>(`/claims/${claimId}/reserves`, signal),
    staleTime: 15_000,
  })
}

/** Sets a category's reserve against the claim version the user saw; a 412 means someone changed it since. */
export function useChangeReserve(claimId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ request, etag }: { request: ReserveChangeRequest; etag: string }) => {
      const { data, etag: newEtag } = await apiRequest<ReserveChangeResult>(`/claims/${claimId}/reserves`, {
        method: 'POST',
        body: request,
        ifMatch: etag,
      })
      return { result: data, claim: { claim: data.claim, etag: newEtag ?? `"${data.claim.version}"` } satisfies VersionedClaim }
    },
    onSuccess: async ({ claim }) => {
      // The response carries the updated claim (totals, pending-with, version): show it at once.
      queryClient.setQueryData(queryKeys.claim(claimId), claim)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.claimReserves(claimId) }),
        queryClient.invalidateQueries({ queryKey: queryKeys.claimTimeline(claimId) }),
        queryClient.invalidateQueries({ queryKey: queryKeys.caseloads }),
      ])
    },
  })
}

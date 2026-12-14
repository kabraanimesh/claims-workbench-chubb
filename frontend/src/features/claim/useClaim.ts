import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiGet, apiRequest } from '@/api/client'
import { queryKeys } from '@/api/queryKeys'
import type { AddNoteRequest, ClaimDetail, Note, TimelinePage, TransitionRequest } from '@/api/types'

/** The claim plus the ETag of the version shown, which every change must send back as If-Match. */
export interface VersionedClaim {
  claim: ClaimDetail
  etag: string
}

function versioned(claim: ClaimDetail, etag: string | null): VersionedClaim {
  // The API always sends an ETag for a claim; fall back to the version it carries just in case.
  return { claim, etag: etag ?? `"${claim.version}"` }
}

export function useClaim(claimId: string) {
  return useQuery({
    queryKey: queryKeys.claim(claimId),
    queryFn: async ({ signal }) => {
      const { data, etag } = await apiRequest<ClaimDetail>(`/claims/${claimId}`, { signal })
      return versioned(data, etag)
    },
    staleTime: 15_000,
  })
}

export function useNotes(claimId: string) {
  return useQuery({
    queryKey: queryKeys.claimNotes(claimId),
    queryFn: ({ signal }) => apiGet<Note[]>(`/claims/${claimId}/notes`, signal),
    staleTime: 15_000,
  })
}

const TIMELINE_PAGE_SIZE = 25

export function useTimeline(claimId: string) {
  return useInfiniteQuery({
    queryKey: queryKeys.claimTimeline(claimId),
    queryFn: ({ pageParam, signal }) => {
      const query = new URLSearchParams({ limit: String(TIMELINE_PAGE_SIZE) })
      if (pageParam) query.set('cursor', pageParam)
      return apiGet<TimelinePage>(`/claims/${claimId}/timeline?${query}`, signal)
    },
    initialPageParam: null as string | null,
    getNextPageParam: (page) => page.nextCursor,
    staleTime: 15_000,
  })
}

/** Moves the claim to a new status against the version the user saw; a 412 means someone changed it since. */
export function useTransition(claimId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ request, etag }: { request: TransitionRequest; etag: string }) => {
      const { data, etag: newEtag } = await apiRequest<ClaimDetail>(`/claims/${claimId}/transitions`, {
        method: 'POST',
        body: request,
        ifMatch: etag,
      })
      return versioned(data, newEtag)
    },
    onSuccess: async (updated) => {
      // The response is the new claim: show it at once, then refresh what it affects.
      queryClient.setQueryData(queryKeys.claim(claimId), updated)
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.claimTimeline(claimId) }),
        queryClient.invalidateQueries({ queryKey: queryKeys.caseloads }),
      ])
    },
  })
}

export function useAddNote(claimId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (request: AddNoteRequest) =>
      (await apiRequest<Note>(`/claims/${claimId}/notes`, { method: 'POST', body: request })).data,
    onSuccess: async (note) => {
      queryClient.setQueryData<Note[]>(queryKeys.claimNotes(claimId), (notes) => (notes ? [note, ...notes] : notes))
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.claimNotes(claimId) }),
        queryClient.invalidateQueries({ queryKey: queryKeys.claimTimeline(claimId) }),
      ])
    },
  })
}

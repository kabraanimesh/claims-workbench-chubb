import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { apiGet, apiRequest } from '@/api/client'
import { queryKeys } from '@/api/queryKeys'
import type { ClaimMessage, RepairAssignment, Repairer, RepairerSpecialism, SendMessageRequest } from '@/api/types'

/** While any message is still on its way the thread is refreshed this often; otherwise not at all. */
export const MESSAGE_POLL_MS = 3_000

export const isInFlight = (message: ClaimMessage) => message.status === 'Queued' || message.status === 'Sending'

export function useRepairers(market: string, specialism: RepairerSpecialism, enabled: boolean) {
  return useQuery({
    queryKey: queryKeys.repairers(market, specialism),
    queryFn: ({ signal }) => apiGet<Repairer[]>(`/repairers?${new URLSearchParams({ market, specialism })}`, signal),
    staleTime: 5 * 60_000,
    enabled,
  })
}

export function useAssignRepairer(claimId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (repairerId: string) =>
      (await apiRequest<RepairAssignment>(`/claims/${claimId}/repair-assignments`, { method: 'POST', body: { repairerId } })).data,
    onSuccess: async () => {
      // The claim's current repairer, its timeline and the thread's recipient all change.
      await queryClient.invalidateQueries({ queryKey: queryKeys.claim(claimId) })
    },
  })
}

export function useMessages(claimId: string) {
  return useQuery({
    queryKey: queryKeys.claimMessages(claimId),
    queryFn: ({ signal }) => apiGet<ClaimMessage[]>(`/claims/${claimId}/messages`, signal),
    staleTime: 10_000,
    // Poll only while the worker still has something to deliver, then stop.
    refetchInterval: (query) => (query.state.data?.some(isInFlight) ? MESSAGE_POLL_MS : false),
  })
}

function upsert(messages: ClaimMessage[] | undefined, message: ClaimMessage): ClaimMessage[] {
  const list = messages ?? []
  return list.some((m) => m.id === message.id) ? list.map((m) => (m.id === message.id ? message : m)) : [...list, message]
}

/** Sends with the caller's Idempotency-Key, so a retry of the same send after a lost response can't send twice. */
export function useSendMessage(claimId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async ({ request, idempotencyKey }: { request: SendMessageRequest; idempotencyKey: string }) =>
      (await apiRequest<ClaimMessage>(`/claims/${claimId}/messages`, { method: 'POST', body: request, headers: { 'Idempotency-Key': idempotencyKey } })).data,
    onSuccess: async (message) => {
      queryClient.setQueryData<ClaimMessage[]>(queryKeys.claimMessages(claimId), (current) => upsert(current, message))
      await queryClient.invalidateQueries({ queryKey: queryKeys.claimTimeline(claimId) })
    },
  })
}

export function useRetryMessage(claimId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (messageId: string) => (await apiRequest<ClaimMessage>(`/messages/${messageId}/retry`, { method: 'POST' })).data,
    onSuccess: async (message) => {
      queryClient.setQueryData<ClaimMessage[]>(queryKeys.claimMessages(claimId), (current) => upsert(current, message))
      await queryClient.invalidateQueries({ queryKey: queryKeys.claimTimeline(claimId) })
    },
  })
}

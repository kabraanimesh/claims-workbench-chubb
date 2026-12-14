import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { apiGet } from '@/api/client'
import { queryKeys } from '@/api/queryKeys'
import type { CaseloadPage } from '@/api/types'
import { type CaseloadParams, toApiQuery } from '@/features/caseload/caseloadParams'

export function useCaseload(params: CaseloadParams) {
  return useQuery({
    queryKey: queryKeys.caseload(params),
    queryFn: ({ signal }) => apiGet<CaseloadPage>(`/claims?${toApiQuery(params)}`, signal),
    // Keep the current rows on screen while the next page, sort or filter loads — no flash of empty grid.
    placeholderData: keepPreviousData,
  })
}

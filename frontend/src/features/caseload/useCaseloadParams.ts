import { useCallback, useMemo } from 'react'
import { useSearchParams } from 'react-router'
import {
  type CaseloadParams,
  parseCaseloadParams,
  toSearchParams,
  withChanges,
} from '@/features/caseload/caseloadParams'

/** The caseload's selection, read from and written to the URL. */
export function useCaseloadParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const params = useMemo(() => parseCaseloadParams(searchParams), [searchParams])

  const update = useCallback(
    (changes: Partial<CaseloadParams>, options: { replace?: boolean } = {}) => {
      setSearchParams((current) => toSearchParams(withChanges(parseCaseloadParams(current), changes)), {
        replace: options.replace,
      })
    },
    [setSearchParams],
  )

  return [params, update] as const
}

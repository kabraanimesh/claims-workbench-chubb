import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Skeleton from '@mui/material/Skeleton'
import Tab from '@mui/material/Tab'
import Tabs from '@mui/material/Tabs'
import { useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link as RouterLink, useLocation, useParams, useSearchParams } from 'react-router'
import { ApiError } from '@/api/client'
import { queryKeys } from '@/api/queryKeys'
import { EmptyState } from '@/components/EmptyState'
import { ErrorState } from '@/components/ErrorState'
import { ActivityTab } from '@/features/claim/ActivityTab'
import { ChangeStatusDialog } from '@/features/claim/ChangeStatusDialog'
import { ClaimHeader } from '@/features/claim/ClaimHeader'
import { OverviewTab } from '@/features/claim/OverviewTab'
import { useClaim, type VersionedClaim } from '@/features/claim/useClaim'

// Financials, Documents and Repairer tabs join in phases 5–7.
const TABS = [
  { value: 'overview', label: 'Overview' },
  { value: 'activity', label: 'Activity' },
] as const

type TabValue = (typeof TABS)[number]['value']

function parseTab(value: string | null): TabValue {
  return TABS.find((tab) => tab.value === value)?.value ?? 'overview'
}

/** Where "Caseload" goes back to: the list as the user left it (filters, page), when they came from it. */
function useBackTo() {
  const location = useLocation()
  const from = (location.state as { caseloadSearch?: string } | null)?.caseloadSearch
  return `/claims${from ?? ''}`
}

export function ClaimPage() {
  const { claimId = '' } = useParams()
  const [searchParams, setSearchParams] = useSearchParams()
  const tab = parseTab(searchParams.get('tab'))
  const backTo = useBackTo()
  const queryClient = useQueryClient()
  const claim = useClaim(claimId)
  const [statusDialogFor, setStatusDialogFor] = useState<VersionedClaim | null>(null)
  // Bumped by "Add note"; the note field focuses itself when it sees a new value — also after a tab switch,
  // which React Router renders as a transition, so a fixed delay would be a guess.
  const [noteFocusRequest, setNoteFocusRequest] = useState(0)

  const selectTab = (value: TabValue) =>
    setSearchParams(value === 'overview' ? {} : { tab: value }, { replace: true, state: { caseloadSearch: backTo.slice('/claims'.length) || undefined } })

  const addNote = () => {
    if (tab !== 'overview') selectTab('overview')
    setNoteFocusRequest((n) => n + 1)
  }

  if (claim.isPending) {
    return (
      <Box>
        <Skeleton variant="rounded" height={170} sx={{ mb: 2 }} />
        <Skeleton variant="rounded" height={320} />
      </Box>
    )
  }

  if (claim.isError) {
    if (claim.error instanceof ApiError && claim.error.status === 404) {
      return (
        <EmptyState
          title="Claim not found"
          description="It may not exist, or it belongs to a market you don't have access to."
          action={
            <Button component={RouterLink} to={backTo} variant="outlined">
              Back to caseload
            </Button>
          }
        />
      )
    }
    return <ErrorState title="Could not load this claim" error={claim.error} onRetry={() => void claim.refetch()} />
  }

  const { claim: detail } = claim.data

  return (
    <Box>
      <ClaimHeader
        claim={detail}
        fetchedAt={claim.dataUpdatedAt}
        backTo={backTo}
        onChangeStatus={() => setStatusDialogFor(claim.data)}
        onAddNote={addNote}
      />

      <Tabs value={tab} onChange={(_event, value: TabValue) => selectTab(value)} sx={{ mb: 2, borderBottom: 1, borderColor: 'divider' }}>
        {TABS.map((t) => (
          <Tab key={t.value} value={t.value} label={t.label} />
        ))}
      </Tabs>

      {tab === 'overview' && <OverviewTab claim={detail} noteFocusRequest={noteFocusRequest} />}
      {tab === 'activity' && <ActivityTab claimId={detail.id} />}

      {statusDialogFor && (
        <ChangeStatusDialog
          current={statusDialogFor}
          onClose={() => setStatusDialogFor(null)}
          onReload={async () => {
            await queryClient.invalidateQueries({ queryKey: queryKeys.claim(claimId), exact: true })
            return queryClient.getQueryData<VersionedClaim>(queryKeys.claim(claimId))
          }}
        />
      )}
    </Box>
  )
}

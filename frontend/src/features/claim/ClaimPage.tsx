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
import { formatMoney } from '@/lib/format'
import { ErrorState } from '@/components/ErrorState'
import { ActivityTab } from '@/features/claim/ActivityTab'
import { ChangeStatusDialog } from '@/features/claim/ChangeStatusDialog'
import { DocumentsTab } from '@/features/documents/DocumentsTab'
import { RepairerTab } from '@/features/partners/RepairerTab'
import { ClaimHeader } from '@/features/claim/ClaimHeader'
import { OverviewTab } from '@/features/claim/OverviewTab'
import { useClaim, type VersionedClaim } from '@/features/claim/useClaim'
import { AdjustReserveDialog } from '@/features/financials/AdjustReserveDialog'
import { FinancialsTab, type ReserveNotice } from '@/features/financials/FinancialsTab'
import { useReserveLedger } from '@/features/financials/useReserves'
import type { ReserveCategory } from '@/api/types'
import { reserveCategoryLabels } from '@/components/labels'

const TABS = [
  { value: 'overview', label: 'Overview' },
  { value: 'financials', label: 'Financials' },
  { value: 'documents', label: 'Documents' },
  { value: 'repairer', label: 'Repairer & messages' },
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
  const [reserveDialog, setReserveDialog] = useState<{ base: VersionedClaim; category?: ReserveCategory } | null>(null)
  const [reserveNotice, setReserveNotice] = useState<ReserveNotice | null>(null)
  // Loaded with the page (cached), so the reserve dialog opens with categories and authority to hand.
  const ledger = useReserveLedger(claimId)

  const selectTab = (value: TabValue) =>
    setSearchParams(value === 'overview' ? {} : { tab: value }, { replace: true, state: { caseloadSearch: backTo.slice('/claims'.length) || undefined } })

  const addNote = () => {
    if (tab !== 'overview') selectTab('overview')
    setNoteFocusRequest((n) => n + 1)
  }

  const adjustReserve = (category?: ReserveCategory) => {
    if (!claim.data) return
    if (tab !== 'financials') selectTab('financials')
    setReserveNotice(null)
    setReserveDialog({ base: claim.data, category })
  }

  const reloadClaim = async () => {
    await queryClient.invalidateQueries({ queryKey: queryKeys.claim(claimId), exact: true })
    return queryClient.getQueryData<VersionedClaim>(queryKeys.claim(claimId))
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
        onAdjustReserve={() => adjustReserve()}
      />

      <Tabs value={tab} onChange={(_event, value: TabValue) => selectTab(value)} sx={{ mb: 2, borderBottom: 1, borderColor: 'divider' }}>
        {TABS.map((t) => (
          <Tab key={t.value} value={t.value} label={t.label} />
        ))}
      </Tabs>

      {tab === 'overview' && <OverviewTab claim={detail} noteFocusRequest={noteFocusRequest} />}
      {tab === 'financials' && (
        <FinancialsTab claim={detail} notice={reserveNotice} onDismissNotice={() => setReserveNotice(null)} onAdjust={adjustReserve} />
      )}
      {tab === 'documents' && <DocumentsTab claim={detail} />}
      {tab === 'repairer' && <RepairerTab claim={detail} />}
      {tab === 'activity' && <ActivityTab claimId={detail.id} />}

      {statusDialogFor && (
        <ChangeStatusDialog
          current={statusDialogFor}
          onClose={() => setStatusDialogFor(null)}
          onReload={reloadClaim}
        />
      )}

      {reserveDialog && ledger.data && (
        <AdjustReserveDialog
          current={reserveDialog.base}
          ledger={ledger.data}
          initialCategory={reserveDialog.category}
          onReload={reloadClaim}
          onClose={() => setReserveDialog(null)}
          onDone={(result) => {
            setReserveDialog(null)
            const pending = result.claim.financials.pendingChanges.find((p) => p.id === result.id)
            setReserveNotice(
              result.status === 'PendingApproval'
                ? {
                    severity: 'info',
                    message: `Sent to your supervisor for approval${pending ? `: ${reserveCategoryLabels[pending.category]} to ${formatMoney(pending.requestedAmount)}` : ''}. The claim waits on them until they decide.`,
                  }
                : { severity: 'success', message: 'Reserve updated.' },
            )
          }}
        />
      )}
    </Box>
  )
}

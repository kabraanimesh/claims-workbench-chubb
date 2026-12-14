import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip from '@mui/material/Chip'
import Stack from '@mui/material/Stack'
import Tab from '@mui/material/Tab'
import Tabs from '@mui/material/Tabs'
import Typography from '@mui/material/Typography'
import type { CaseloadView } from '@/api/types'
import { EmptyState } from '@/components/EmptyState'
import { ErrorState } from '@/components/ErrorState'
import { viewLabels } from '@/components/labels'
import { CaseloadFilters } from '@/features/caseload/CaseloadFilters'
import { CaseloadGrid } from '@/features/caseload/CaseloadGrid'
import { hasFilters, VIEWS } from '@/features/caseload/caseloadParams'
import { useCaseload } from '@/features/caseload/useCaseload'
import { useCaseloadParams } from '@/features/caseload/useCaseloadParams'

const emptyMessages: Record<CaseloadView, { title: string; description: string }> = {
  MyActions: { title: 'Nothing needs your action', description: 'Every open claim is waiting on someone else.' },
  WaitingOnOthers: { title: 'Nothing is waiting on others', description: 'No claim is with a claimant, repairer or supervisor.' },
  All: { title: 'No claims assigned to you', description: 'New claims appear here when they are assigned.' },
}

export function CaseloadPage() {
  const [params, update] = useCaseloadParams()
  const caseload = useCaseload(params)
  const counts = caseload.data?.counts
  const isEmpty = caseload.data?.totalCount === 0 && !caseload.isPlaceholderData

  return (
    <Stack sx={{ height: '100%' }}>
      <Typography variant="h1" sx={{ mb: 1 }}>
        My caseload
      </Typography>

      <Tabs value={params.view} onChange={(_event, view: CaseloadView) => update({ view })} sx={{ mb: 2, borderBottom: 1, borderColor: 'divider' }}>
        {VIEWS.map((view) => (
          <Tab
            key={view}
            value={view}
            label={
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                <span>{viewLabels[view]}</span>
                {counts && <Chip label={counts[viewCountKey[view]]} color={view === params.view ? 'primary' : 'default'} />}
              </Stack>
            }
          />
        ))}
      </Tabs>

      <CaseloadFilters params={params} onChange={update} />

      {caseload.isError && !caseload.data ? (
        <ErrorState title="Could not load your caseload" error={caseload.error} onRetry={() => void caseload.refetch()} />
      ) : isEmpty ? (
        hasFilters(params) ? (
          <EmptyState
            title="No claims match these filters"
            description="Try fewer filters or a different search."
            action={
              <Button variant="outlined" onClick={() => update({ status: [], priority: [], lineOfBusiness: null, sla: null, q: '' })}>
                Clear filters
              </Button>
            }
          />
        ) : (
          <EmptyState {...emptyMessages[params.view]} />
        )
      ) : (
        <Box sx={{ height: 'calc(100vh - 250px)', minHeight: 420 }}>
          <CaseloadGrid data={caseload.data} fetchedAt={caseload.dataUpdatedAt} loading={caseload.isFetching} params={params} onChange={update} />
        </Box>
      )}
    </Stack>
  )
}

const viewCountKey = { MyActions: 'myActions', WaitingOnOthers: 'waitingOnOthers', All: 'all' } as const satisfies Record<
  CaseloadView,
  string
>

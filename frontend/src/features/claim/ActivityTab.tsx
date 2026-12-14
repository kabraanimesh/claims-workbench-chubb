import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Skeleton from '@mui/material/Skeleton'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import type { TimelineEntry } from '@/api/types'
import { EmptyState } from '@/components/EmptyState'
import { ErrorState } from '@/components/ErrorState'
import { useTimeline } from '@/features/claim/useClaim'
import { changedFields } from '@/features/claim/timelineChanges'
import { formatDateTime } from '@/lib/format'

function Entry({ entry }: { entry: TimelineEntry }) {
  const changes = changedFields(entry.before, entry.after)
  return (
    <Box component="li" sx={{ position: 'relative', pl: 3, pb: 2.5, listStyle: 'none', '&:last-of-type': { pb: 0 } }}>
      {/* The timeline rail and dot. */}
      <Box aria-hidden sx={{ position: 'absolute', left: 5, top: 6, bottom: -6, borderLeft: 2, borderColor: 'divider' }} />
      <Box aria-hidden sx={{ position: 'absolute', left: 0, top: 4, width: 12, height: 12, borderRadius: '50%', bgcolor: 'primary.main' }} />

      <Typography variant="body2" sx={{ fontWeight: 600 }}>
        {entry.summary}
      </Typography>
      <Typography variant="caption" color="text.secondary" component="div">
        {entry.actor.name}
        {entry.actor.role && entry.actor.role !== 'System' ? ` (${entry.actor.role})` : ''} · <time dateTime={entry.occurredAt}>{formatDateTime(entry.occurredAt)}</time>
      </Typography>
      {entry.reason && (
        <Typography variant="body2" sx={{ mt: 0.5, fontStyle: 'italic', whiteSpace: 'pre-line' }}>
          “{entry.reason}”
        </Typography>
      )}
      {changes.length > 0 && (
        <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: 'max-content 1fr', columnGap: 1.5, rowGap: 0.25, mt: 0.75, mb: 0 }}>
          {changes.map((change) => (
            <Box key={change.field} sx={{ display: 'contents' }}>
              <Typography component="dt" variant="caption" color="text.secondary">
                {change.field}
              </Typography>
              <Typography component="dd" variant="caption" sx={{ m: 0 }}>
                {change.from === null ? change.to : `${change.from} → ${change.to}`}
              </Typography>
            </Box>
          ))}
        </Box>
      )}
    </Box>
  )
}

export function ActivityTab({ claimId }: { claimId: string }) {
  const timeline = useTimeline(claimId)

  if (timeline.isPending) {
    return (
      <Stack spacing={1.5}>
        {[0, 1, 2, 3].map((i) => (
          <Skeleton key={i} height={52} />
        ))}
      </Stack>
    )
  }
  if (timeline.isError) {
    return <ErrorState title="Could not load activity" error={timeline.error} onRetry={() => void timeline.refetch()} />
  }

  const entries = timeline.data.pages.flatMap((page) => page.items)
  if (entries.length === 0) return <EmptyState title="No activity yet" />

  return (
    <Box>
      <Box component="ol" aria-label="Activity" sx={{ m: 0, p: 0 }}>
        {entries.map((entry) => (
          <Entry key={entry.id} entry={entry} />
        ))}
      </Box>
      {timeline.hasNextPage && (
        <Button onClick={() => void timeline.fetchNextPage()} loading={timeline.isFetchingNextPage} sx={{ mt: 2 }}>
          Show older activity
        </Button>
      )}
    </Box>
  )
}

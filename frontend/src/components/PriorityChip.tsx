import Chip from '@mui/material/Chip'
import Typography from '@mui/material/Typography'
import type { ClaimPriority } from '@/api/types'
import { priorityLabels } from '@/components/labels'

// Only the priorities that need attention get colour; the rest stay quiet so they don't compete.
export function PriorityChip({ priority }: { priority: ClaimPriority }) {
  if (priority === 'Urgent') return <Chip label={priorityLabels.Urgent} color="error" />
  if (priority === 'High') return <Chip label={priorityLabels.High} color="warning" variant="outlined" />
  return (
    <Typography variant="body2" color="text.secondary" component="span">
      {priorityLabels[priority]}
    </Typography>
  )
}

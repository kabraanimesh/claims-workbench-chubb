import Chip from '@mui/material/Chip'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import type { SlaState } from '@/api/types'
import { formatDateTime, formatSpan } from '@/lib/format'

interface SlaBadgeProps {
  state: SlaState | null
  dueAt: string
  /** The moment the data was fetched, so every row counts from the same instant. */
  now: number
}

/** Next action due: "3 d overdue", "Due in 20 h", or a quiet "Due in 6 d". */
export function SlaBadge({ state, dueAt, now }: SlaBadgeProps) {
  if (state === null) {
    return (
      <Typography variant="body2" color="text.disabled" component="span">
        —
      </Typography>
    )
  }
  const remaining = Date.parse(dueAt) - now
  const tooltip = `Next action due ${formatDateTime(dueAt)}`

  if (state === 'Breached') {
    return (
      <Tooltip title={tooltip} describeChild>
        <Chip label={`${formatSpan(remaining)} overdue`} color="error" />
      </Tooltip>
    )
  }
  if (state === 'DueSoon') {
    return (
      <Tooltip title={tooltip} describeChild>
        <Chip label={`Due in ${formatSpan(remaining)}`} color="warning" variant="outlined" />
      </Tooltip>
    )
  }
  return (
    <Tooltip title={tooltip} describeChild>
      <Typography variant="body2" color="text.secondary" component="span">
        Due in {formatSpan(remaining)}
      </Typography>
    </Tooltip>
  )
}

import Chip, { type ChipProps } from '@mui/material/Chip'
import type { ClaimStatus } from '@/api/types'
import { statusLabels } from '@/components/labels'

const colors: Record<ClaimStatus, { color: ChipProps['color']; variant: ChipProps['variant'] }> = {
  Registered: { color: 'default', variant: 'filled' },
  InReview: { color: 'info', variant: 'filled' },
  AwaitingInfo: { color: 'warning', variant: 'outlined' },
  Approved: { color: 'success', variant: 'filled' },
  Settled: { color: 'success', variant: 'outlined' },
  Declined: { color: 'error', variant: 'outlined' },
  Closed: { color: 'default', variant: 'outlined' },
}

export function StatusChip({ status }: { status: ClaimStatus }) {
  return <Chip label={statusLabels[status]} {...colors[status]} />
}

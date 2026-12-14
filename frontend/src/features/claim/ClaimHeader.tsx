import ArrowBack from '@mui/icons-material/ArrowBack'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Divider from '@mui/material/Divider'
import Paper from '@mui/material/Paper'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router'
import type { ClaimDetail } from '@/api/types'
import { LineOfBusinessIcon } from '@/components/LineOfBusinessIcon'
import { lineOfBusinessLabels, statusLabels, waitingOnLabels } from '@/components/labels'
import { PriorityChip } from '@/components/PriorityChip'
import { SlaBadge } from '@/components/SlaBadge'
import { StatusChip } from '@/components/StatusChip'
import { formatDate } from '@/lib/format'

interface ClaimHeaderProps {
  claim: ClaimDetail
  fetchedAt: number
  backTo: string
  onChangeStatus: () => void
  onAddNote: () => void
  onAdjustReserve: () => void
}

function Fact({ label, children }: { label: string; children: ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" color="text.secondary" component="div">
        {label}
      </Typography>
      <Typography variant="body2" component="div">
        {children}
      </Typography>
    </Box>
  )
}

/** Who has the next move, said plainly — the first thing an adjuster needs to know. */
function Banner({ claim }: { claim: ClaimDetail }) {
  if (claim.status === 'Closed') {
    return <Alert severity="info">Closed{claim.closedAt ? ` on ${formatDate(claim.closedAt)}` : ''}. No further action.</Alert>
  }
  if (!claim.canEdit) {
    return <Alert severity="info">Read only — this claim is assigned to {claim.assignedAdjuster.displayName}.</Alert>
  }
  if (claim.pendingWith === 'Supervisor') {
    const count = claim.financials.pendingChanges.length
    return (
      <Alert severity="warning">
        Waiting on supervisor approval{count > 0 ? ` of ${count} reserve change${count === 1 ? '' : 's'}` : ''}. The claim
        returns to you when it is decided.
      </Alert>
    )
  }
  if (claim.pendingWith === 'Repairer') {
    const repairer = claim.currentRepair?.repairerName
    return <Alert severity="info">Waiting on {repairer ?? 'the repairer'}.</Alert>
  }
  if (claim.pendingWith === 'Claimant') {
    return <Alert severity="info">Waiting on the claimant for information.</Alert>
  }
  return <Alert severity="success" icon={false}>{waitingOnLabels.Adjuster}: this claim needs your action.</Alert>
}

export function ClaimHeader({ claim, fetchedAt, backTo, onChangeStatus, onAddNote, onAdjustReserve }: ClaimHeaderProps) {
  const canChangeStatus = claim.canEdit && claim.allowedTransitions.some((t) => t.isAllowed)
  // The API has the final word (ledger.canChange); closed and declined claims keep their reserves.
  const canAdjustReserve = claim.canEdit && claim.status !== 'Closed' && claim.status !== 'Declined'

  return (
    <Paper
      variant="outlined"
      component="header"
      aria-label="Claim summary"
      // Sticks under the app bar, so status and actions stay in reach while scrolling a long claim.
      sx={{ position: 'sticky', top: 48, zIndex: (theme) => theme.zIndex.appBar - 1, p: 2, mb: 2 }}
    >
      <Button component={RouterLink} to={backTo} startIcon={<ArrowBack />} size="small" sx={{ mb: 1, ml: -1 }}>
        Caseload
      </Button>

      <Stack direction="row" spacing={2} useFlexGap sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
        <Typography variant="h1" component="h1">
          {claim.claimNumber}
        </Typography>
        <StatusChip status={claim.status} />
        <PriorityChip priority={claim.priority} />
        <SlaBadge state={claim.slaState} dueAt={claim.slaDueAt} now={fetchedAt} />
        <Box sx={{ flex: 1 }} />
        <Button variant="outlined" onClick={onAddNote}>
          Add note
        </Button>
        {canAdjustReserve && (
          <Button variant="outlined" onClick={onAdjustReserve}>
            Adjust reserve
          </Button>
        )}
        <Button
          variant="contained"
          onClick={onChangeStatus}
          disabled={!canChangeStatus}
          title={canChangeStatus ? undefined : `No status change available from ${statusLabels[claim.status]}`}
        >
          Change status
        </Button>
      </Stack>

      <Stack direction="row" spacing={4} useFlexGap divider={<Divider orientation="vertical" flexItem />} sx={{ my: 1.5, flexWrap: 'wrap' }}>
        <Fact label="Line of business">
          <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}>
            <LineOfBusinessIcon lineOfBusiness={claim.lineOfBusiness} />
            <span>{lineOfBusinessLabels[claim.lineOfBusiness]}</span>
          </Stack>
        </Fact>
        <Fact label="Policyholder">{claim.policyholder.fullName}</Fact>
        <Fact label="Policy">{claim.policy.policyNumber}</Fact>
        <Fact label="Market">{claim.marketCode}</Fact>
        <Fact label="Reported">{formatDate(claim.reportedAt)}</Fact>
        <Fact label="Adjuster">{claim.assignedAdjuster.displayName}</Fact>
      </Stack>

      <Banner claim={claim} />
    </Paper>
  )
}

import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Skeleton from '@mui/material/Skeleton'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'
import type { CategoryFinancials, ClaimDetail, Money, ReserveCategory, ReserveEntry, ReserveStatus } from '@/api/types'
import { ErrorState } from '@/components/ErrorState'
import { reserveCategoryLabels, reserveStatusLabels } from '@/components/labels'
import { useReserveLedger } from '@/features/financials/useReserves'
import { formatDateTime, formatMoney } from '@/lib/format'
import { toMinor } from '@/lib/money'

export interface ReserveNotice {
  severity: 'success' | 'info'
  message: string
}

interface FinancialsTabProps {
  claim: ClaimDetail
  notice: ReserveNotice | null
  onDismissNotice: () => void
  onAdjust: (category?: ReserveCategory) => void
}

const statusColor: Record<ReserveStatus, 'success' | 'warning' | 'error'> = {
  Approved: 'success',
  PendingApproval: 'warning',
  Rejected: 'error',
}

function Tile({ label, value, hint }: { label: string; value: string; hint?: ReactNode }) {
  return (
    <Card variant="outlined" sx={{ flex: 1, minWidth: 160 }}>
      <CardContent sx={{ py: 1.5, '&:last-child': { pb: 1.5 } }}>
        <Typography variant="caption" color="text.secondary" component="p">
          {label}
        </Typography>
        <Typography variant="h3" component="p" sx={{ fontSize: '1.25rem', fontWeight: 600 }}>
          {value}
        </Typography>
        {hint}
      </CardContent>
    </Card>
  )
}

function signed(money: Money) {
  const minor = toMinor(money.amount)
  return `${minor > 0 ? '+' : minor < 0 ? '−' : ''}${formatMoney({ ...money, amount: money.amount.replace('-', '') })}`
}

function LedgerRow({ entry }: { entry: ReserveEntry }) {
  return (
    <TableRow>
      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(entry.requestedAt)}</TableCell>
      <TableCell>{reserveCategoryLabels[entry.category]}</TableCell>
      <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
        {signed(entry.change)}
      </TableCell>
      <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums' }}>
        {formatMoney(entry.resultingAmount)}
      </TableCell>
      <TableCell>
        <Chip size="small" variant="outlined" color={statusColor[entry.status]} label={reserveStatusLabels[entry.status]} />
      </TableCell>
      <TableCell>
        <Typography variant="body2">{entry.reason}</Typography>
        <Typography variant="caption" color="text.secondary" component="p">
          {entry.requestedBy.displayName}
          {entry.decidedBy && entry.decidedAt && (
            <>
              {' '}· {entry.status === 'Rejected' ? 'rejected' : 'approved'} by {entry.decidedBy.displayName}, {formatDateTime(entry.decidedAt)}
              {entry.decisionNote && <> — “{entry.decisionNote}”</>}
            </>
          )}
        </Typography>
      </TableCell>
    </TableRow>
  )
}

export function FinancialsTab({ claim, notice, onDismissNotice, onAdjust }: FinancialsTabProps) {
  const ledger = useReserveLedger(claim.id)
  const { financials } = claim
  const currency = financials.approvedReserve.currency
  const zero = { amount: '0.00', currency }

  const categories: CategoryFinancials[] = [
    ...financials.categories,
    ...(ledger.data?.categories ?? [])
      .filter((c) => !financials.categories.some((f) => f.category === c))
      .map((category) => ({ category, approvedReserve: zero, pendingReserve: zero, paid: zero, outstanding: zero })),
  ]
  const canChange = ledger.data?.canChange ?? false

  return (
    <Stack spacing={2}>
      {notice && (
        <Alert severity={notice.severity} onClose={onDismissNotice}>
          {notice.message}
        </Alert>
      )}
      {ledger.data && !ledger.data.canChange && ledger.data.blockedReason && (
        <Alert severity="info">{ledger.data.blockedReason}</Alert>
      )}

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2}>
        <Tile label="Reserve (approved)" value={formatMoney(financials.approvedReserve)} />
        <Tile label="Paid" value={formatMoney(financials.paid)} />
        <Tile label="Outstanding" value={formatMoney(financials.outstanding)} />
        {financials.hasPendingReserve && (
          <Tile
            label="Awaiting supervisor"
            value={signed(financials.pendingReserve)}
            hint={<Typography variant="caption" color="text.secondary">Not counted until approved</Typography>}
          />
        )}
      </Stack>

      <Card variant="outlined" component="section" aria-label="Reserves by category">
        <CardContent>
          <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 1 }}>
            <Typography variant="h2" component="h2">
              Reserves by category
            </Typography>
            <Button variant="contained" onClick={() => onAdjust()} disabled={!canChange}>
              Adjust reserve
            </Button>
          </Stack>
          <Box sx={{ overflowX: 'auto' }}>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Category</TableCell>
                  <TableCell align="right">Reserve</TableCell>
                  <TableCell align="right">Paid</TableCell>
                  <TableCell align="right">Outstanding</TableCell>
                  <TableCell>Pending change</TableCell>
                  <TableCell />
                </TableRow>
              </TableHead>
              <TableBody sx={{ '& td': { fontVariantNumeric: 'tabular-nums' } }}>
                {categories.map((c) => {
                  const pending = financials.pendingChanges.find((p) => p.category === c.category)
                  return (
                    <TableRow key={c.category}>
                      <TableCell component="th" scope="row">
                        {reserveCategoryLabels[c.category]}
                      </TableCell>
                      <TableCell align="right">{formatMoney(c.approvedReserve)}</TableCell>
                      <TableCell align="right">{formatMoney(c.paid)}</TableCell>
                      <TableCell align="right">{formatMoney(c.outstanding)}</TableCell>
                      <TableCell>
                        {pending ? (
                          <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                            <Chip size="small" color="warning" variant="outlined" label="Awaiting supervisor" />
                            <Typography variant="body2" color="text.secondary">
                              to {formatMoney(pending.requestedAmount)}
                            </Typography>
                          </Stack>
                        ) : (
                          '—'
                        )}
                      </TableCell>
                      <TableCell align="right">
                        {canChange && !pending && (
                          <Button size="small" onClick={() => onAdjust(c.category)} aria-label={`Adjust ${reserveCategoryLabels[c.category]} reserve`}>
                            Adjust
                          </Button>
                        )}
                      </TableCell>
                    </TableRow>
                  )
                })}
                {categories.length === 0 && (
                  <TableRow>
                    <TableCell colSpan={6}>No reserves set yet.</TableCell>
                  </TableRow>
                )}
                <TableRow sx={{ '& th, & td': { fontWeight: 600, borderBottom: 0 } }}>
                  <TableCell component="th" scope="row">
                    Total
                  </TableCell>
                  <TableCell align="right">{formatMoney(financials.approvedReserve)}</TableCell>
                  <TableCell align="right">{formatMoney(financials.paid)}</TableCell>
                  <TableCell align="right">{formatMoney(financials.outstanding)}</TableCell>
                  <TableCell colSpan={2} />
                </TableRow>
              </TableBody>
            </Table>
          </Box>
        </CardContent>
      </Card>

      <Card variant="outlined" component="section" aria-label="Reserve history">
        <CardContent>
          <Typography variant="h2" component="h2" gutterBottom>
            Reserve history
          </Typography>
          {ledger.isPending ? (
            <Skeleton variant="rounded" height={120} />
          ) : ledger.isError ? (
            <ErrorState title="Could not load the reserve history" error={ledger.error} onRetry={() => void ledger.refetch()} />
          ) : ledger.data.entries.length === 0 ? (
            <Typography variant="body2" color="text.secondary">
              No reserve changes yet.
            </Typography>
          ) : (
            <Box sx={{ overflowX: 'auto' }}>
              <Table size="small" aria-label="Reserve changes, newest first">
                <TableHead>
                  <TableRow>
                    <TableCell>When</TableCell>
                    <TableCell>Category</TableCell>
                    <TableCell align="right">Change</TableCell>
                    <TableCell align="right">New reserve</TableCell>
                    <TableCell>Status</TableCell>
                    <TableCell>Reason</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {ledger.data.entries.map((entry) => (
                    <LedgerRow key={entry.id} entry={entry} />
                  ))}
                </TableBody>
              </Table>
            </Box>
          )}
        </CardContent>
      </Card>
    </Stack>
  )
}

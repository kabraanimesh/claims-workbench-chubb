import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import InputAdornment from '@mui/material/InputAdornment'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import { ApiError } from '@/api/client'
import type { CategoryFinancials, ReserveCategory, ReserveChangeResult, ReserveLedger } from '@/api/types'
import { reserveCategoryLabels } from '@/components/labels'
import type { VersionedClaim } from '@/features/claim/useClaim'
import { assessReserveChange } from '@/features/financials/reserveChange'
import { useChangeReserve } from '@/features/financials/useReserves'
import { formatMoney } from '@/lib/format'
import { fromMinor, minorToNumber, parseAmountInput } from '@/lib/money'

const MAX_REASON = 1000

interface AdjustReserveDialogProps {
  /** The claim as it was when the dialog opened, and its version. */
  current: VersionedClaim
  ledger: ReserveLedger
  initialCategory?: ReserveCategory
  onReload: () => Promise<VersionedClaim | undefined>
  onDone: (result: ReserveChangeResult) => void
  onClose: () => void
}

function zero(currency: string) {
  return { amount: '0.00', currency }
}

function categoryFigures(claim: VersionedClaim['claim'], category: ReserveCategory): CategoryFinancials {
  const currency = claim.financials.approvedReserve.currency
  return (
    claim.financials.categories.find((c) => c.category === category) ?? {
      category,
      approvedReserve: zero(currency),
      pendingReserve: zero(currency),
      paid: zero(currency),
      outstanding: zero(currency),
    }
  )
}

/**
 * Set one category's reserve to a new total. Mount it only while open. Like the status dialog it changes the
 * version the user opened it with, and it warns live when the change will need the supervisor's approval.
 */
export function AdjustReserveDialog({ current, ledger, initialCategory, onReload, onDone, onClose }: AdjustReserveDialogProps) {
  const [base, setBase] = useState(current)
  const claim = base.claim
  const currency = claim.financials.approvedReserve.currency
  const hasPending = (category: ReserveCategory) => claim.financials.pendingChanges.some((p) => p.category === category)
  const [category, setCategory] = useState<ReserveCategory | ''>(
    () => initialCategory ?? ledger.categories.find((c) => !hasPending(c)) ?? '',
  )
  const [amountText, setAmountText] = useState('')
  const [reason, setReason] = useState('')
  const [touched, setTouched] = useState(false)
  const [reloading, setReloading] = useState(false)
  const change = useChangeReserve(claim.id)

  const figures = category ? categoryFigures(claim, category) : null
  const amountMinor = parseAmountInput(amountText)
  const assessment =
    figures && amountMinor !== null
      ? assessReserveChange({
          categoryReserve: figures.approvedReserve.amount,
          paid: figures.paid.amount,
          approvedTotal: claim.financials.approvedReserve.amount,
          authorityLimit: ledger.authorityLimit?.amount ?? null,
          newAmountMinor: amountMinor,
        })
      : null

  const error = change.error
  const conflict = error instanceof ApiError && error.status === 412
  const fieldErrors = error instanceof ApiError ? error.fieldErrors : {}
  const otherError = error && !conflict && Object.keys(fieldErrors).length === 0 ? error : null
  const categoryPending = category !== '' && hasPending(category)

  const amountProblem =
    amountText.trim() === ''
      ? 'Enter the new reserve for this category.'
      : amountMinor === null
        ? 'Enter an amount, e.g. 12500 or 12500.50.'
        : assessment?.problem === 'below-paid'
          ? `It cannot be lower than what has been paid (${formatMoney(figures!.paid)}).`
          : assessment?.problem === 'no-change'
            ? 'That is the current reserve.'
            : null
  const reasonProblem = reason.trim() === '' ? 'Give a reason for the reserve change.' : null
  const amountError = fieldErrors.newAmount?.[0] ?? (touched ? amountProblem : null)
  const reasonError = fieldErrors.reason?.[0] ?? (touched ? reasonProblem : null)

  const submit = () => {
    setTouched(true)
    if (!category || categoryPending || amountProblem || reasonProblem || amountMinor === null) return
    change.mutate(
      { request: { category, newAmount: minorToNumber(amountMinor), reason: reason.trim() }, etag: base.etag },
      { onSuccess: ({ result }) => onDone(result) },
    )
  }

  const reload = async () => {
    setReloading(true)
    try {
      const latest = await onReload()
      if (latest) setBase(latest)
      change.reset()
    } finally {
      setReloading(false)
    }
  }

  return (
    <Dialog open onClose={change.isPending ? undefined : onClose} fullWidth maxWidth="sm" aria-labelledby="adjust-reserve-title">
      <DialogTitle id="adjust-reserve-title">Adjust reserve</DialogTitle>
      <DialogContent>
        <Stack spacing={2.5} sx={{ pt: 1 }}>
          {conflict && (
            <Alert
              severity="warning"
              action={
                <Button color="inherit" onClick={() => void reload()} loading={reloading}>
                  Reload claim
                </Button>
              }
            >
              Someone else changed this claim after you opened it. Reload to see the latest figures, then try again —
              what you entered is kept.
            </Alert>
          )}
          {otherError && <Alert severity="error">{otherError.message}</Alert>}

          <TextField
            select
            label="Category"
            value={category}
            onChange={(event) => setCategory(event.target.value as ReserveCategory)}
            error={Boolean(fieldErrors.category)}
            helperText={fieldErrors.category?.[0] ?? (categoryPending ? 'A change to this reserve is already awaiting your supervisor.' : undefined)}
          >
            {ledger.categories.map((c) => (
              <MenuItem key={c} value={c} disabled={hasPending(c)}>
                {reserveCategoryLabels[c]}
                {hasPending(c) ? ' — awaiting supervisor' : ''}
              </MenuItem>
            ))}
          </TextField>

          {figures && (
            <Box
              component="dl"
              aria-label="Current figures"
              sx={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 1, m: 0, p: 1.5, bgcolor: 'action.hover', borderRadius: 1 }}
            >
              {[
                ['Current reserve', formatMoney(figures.approvedReserve)],
                ['Paid', formatMoney(figures.paid)],
                ['Your authority', ledger.authorityLimit ? formatMoney(ledger.authorityLimit) : '—'],
              ].map(([label, value]) => (
                <div key={label}>
                  <Typography component="dt" variant="caption" color="text.secondary">
                    {label}
                  </Typography>
                  <Typography component="dd" variant="body2" sx={{ m: 0, fontWeight: 600 }}>
                    {value}
                  </Typography>
                </div>
              ))}
            </Box>
          )}

          <TextField
            label="New reserve"
            required
            value={amountText}
            onChange={(event) => setAmountText(event.target.value)}
            onBlur={() => amountText && setTouched(true)}
            error={Boolean(amountError)}
            helperText={
              amountError ??
              (assessment && !assessment.problem
                ? `${assessment.deltaMinor > 0 ? 'Increase' : 'Decrease'} of ${formatMoney(fromMinor(Math.abs(assessment.deltaMinor), currency))}`
                : 'The category total after this change.')
            }
            slotProps={{
              htmlInput: { inputMode: 'decimal', autoComplete: 'off' },
              input: { startAdornment: <InputAdornment position="start">{currency}</InputAdornment> },
            }}
          />

          {assessment && !assessment.problem && assessment.needsApproval && ledger.authorityLimit && (
            <Alert severity="warning" role="status">
              This takes the claim&apos;s total reserve to {formatMoney(fromMinor(assessment.resultingTotalMinor, currency))}, above
              your authority of {formatMoney(ledger.authorityLimit)}. It will go to your supervisor for approval, and the
              claim will wait on them until they decide.
            </Alert>
          )}

          <TextField
            label="Reason"
            required
            multiline
            minRows={2}
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            error={Boolean(reasonError)}
            helperText={reasonError ?? `${reason.length}/${MAX_REASON}`}
            slotProps={{ htmlInput: { maxLength: MAX_REASON } }}
          />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={change.isPending}>
          Cancel
        </Button>
        <Button variant="contained" onClick={submit} loading={change.isPending} disabled={conflict || categoryPending || !category}>
          {assessment?.needsApproval && !assessment.problem ? 'Send for approval' : 'Set reserve'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}

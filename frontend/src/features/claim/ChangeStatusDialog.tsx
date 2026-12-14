import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import FormControl from '@mui/material/FormControl'
import FormControlLabel from '@mui/material/FormControlLabel'
import FormLabel from '@mui/material/FormLabel'
import Radio from '@mui/material/Radio'
import RadioGroup from '@mui/material/RadioGroup'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import { ApiError } from '@/api/client'
import type { ClaimStatus } from '@/api/types'
import { statusLabels } from '@/components/labels'
import { useTransition, type VersionedClaim } from '@/features/claim/useClaim'

const MAX_REASON = 1000

interface ChangeStatusDialogProps {
  /** The claim as it was when the dialog opened, and its version. */
  current: VersionedClaim
  onReload: () => Promise<VersionedClaim | undefined>
  onClose: () => void
}

/**
 * Mount it only while open (fresh state every time). It changes the version the user saw when they opened it —
 * not whatever a background refetch brought in since — so a concurrent change surfaces as a conflict instead
 * of being silently overwritten.
 */
export function ChangeStatusDialog({ current, onReload, onClose }: ChangeStatusDialogProps) {
  const [base, setBase] = useState(current)
  const transitions = base.claim.allowedTransitions
  const [target, setTarget] = useState<ClaimStatus | null>(() => transitions.find((t) => t.isAllowed)?.to ?? null)
  const [reason, setReason] = useState('')
  const [reasonTouched, setReasonTouched] = useState(false)
  const [reloading, setReloading] = useState(false)
  const transition = useTransition(base.claim.id)

  const selected = transitions.find((t) => t.to === target && t.isAllowed)
  const reasonMissing = Boolean(selected?.requiresReason) && reason.trim() === ''
  const error = transition.error
  const conflict = error instanceof ApiError && error.status === 412
  const serverReasonError = error instanceof ApiError ? (error.fieldErrors.reason?.[0] ?? null) : null
  const otherError = error && !conflict && !serverReasonError ? error : null

  const submit = () => {
    setReasonTouched(true)
    if (!selected || reasonMissing) return
    transition.mutate(
      { request: { toStatus: selected.to, reason: reason.trim() || null }, etag: base.etag },
      { onSuccess: onClose },
    )
  }

  const reload = async () => {
    setReloading(true)
    try {
      const latest = await onReload()
      if (latest) {
        setBase(latest)
        // Keep the choice if it is still possible on the latest version; the reason is always kept.
        if (!latest.claim.allowedTransitions.some((t) => t.to === target && t.isAllowed)) setTarget(null)
      }
      transition.reset()
    } finally {
      setReloading(false)
    }
  }

  return (
    <Dialog open onClose={transition.isPending ? undefined : onClose} fullWidth maxWidth="sm" aria-labelledby="change-status-title">
      <DialogTitle id="change-status-title">Change status</DialogTitle>
      <DialogContent>
        <Stack spacing={2.5} sx={{ pt: 0.5 }}>
          <Typography variant="body2" color="text.secondary">
            Currently <strong>{statusLabels[base.claim.status]}</strong>.
          </Typography>

          {conflict && (
            <Alert
              severity="warning"
              action={
                <Button color="inherit" onClick={() => void reload()} loading={reloading}>
                  Reload claim
                </Button>
              }
            >
              Someone else changed this claim after you opened it. Reload to see the latest version, then try again —
              your reason is kept.
            </Alert>
          )}
          {otherError && <Alert severity="error">{otherError.message}</Alert>}

          {transitions.length === 0 ? (
            <Alert severity="info">No status changes are possible from {statusLabels[base.claim.status]}.</Alert>
          ) : (
            <FormControl>
              <FormLabel id="status-target-label">New status</FormLabel>
              <RadioGroup
                aria-labelledby="status-target-label"
                value={target ?? ''}
                onChange={(event) => setTarget(event.target.value as ClaimStatus)}
              >
                {transitions.map((t) => (
                  <FormControlLabel
                    key={t.to}
                    value={t.to}
                    disabled={!t.isAllowed}
                    control={<Radio size="small" />}
                    label={
                      <span>
                        {t.label} <Typography component="span" variant="body2" color="text.secondary">→ {statusLabels[t.to]}</Typography>
                        {!t.isAllowed && t.blockedReason && (
                          <Typography component="span" variant="caption" color="text.secondary" sx={{ display: 'block' }}>
                            {t.blockedReason}
                          </Typography>
                        )}
                      </span>
                    }
                  />
                ))}
              </RadioGroup>
            </FormControl>
          )}

          <TextField
            label={selected?.requiresReason ? 'Reason' : 'Reason (optional)'}
            required={Boolean(selected?.requiresReason)}
            multiline
            minRows={3}
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            onBlur={() => setReasonTouched(true)}
            error={(reasonTouched && reasonMissing) || Boolean(serverReasonError)}
            helperText={
              serverReasonError ??
              (reasonTouched && reasonMissing ? 'Give a reason for this change.' : `${reason.length}/${MAX_REASON}`)
            }
            slotProps={{ htmlInput: { maxLength: MAX_REASON } }}
          />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={transition.isPending}>
          Cancel
        </Button>
        <Button variant="contained" onClick={submit} loading={transition.isPending} disabled={!selected || conflict}>
          {selected ? selected.label : 'Change status'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}

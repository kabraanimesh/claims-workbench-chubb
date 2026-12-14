import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import List from '@mui/material/List'
import ListItemButton from '@mui/material/ListItemButton'
import ListItemText from '@mui/material/ListItemText'
import Radio from '@mui/material/Radio'
import Rating from '@mui/material/Rating'
import Skeleton from '@mui/material/Skeleton'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import type { ClaimDetail, RepairerSpecialism } from '@/api/types'
import { lineOfBusinessLabels, specialismLabels } from '@/components/labels'
import { useAssignRepairer, useRepairers } from '@/features/partners/usePartners'

interface AssignRepairerDialogProps {
  claim: ClaimDetail
  onDone: (repairerName: string) => void
  onClose: () => void
}

/** Pick a repairer that works in the claim's market and on its line of business. */
export function AssignRepairerDialog({ claim, onDone, onClose }: AssignRepairerDialogProps) {
  const specialism: RepairerSpecialism = claim.lineOfBusiness === 'Motor' ? 'Motor' : 'Property'
  const repairers = useRepairers(claim.marketCode, specialism, true)
  const assign = useAssignRepairer(claim.id)
  const current = claim.currentRepair?.repairerId ?? null
  const [selected, setSelected] = useState<string | null>(null)
  const [search, setSearch] = useState('')

  const term = search.trim().toLowerCase()
  const shown = (repairers.data ?? []).filter((r) => !term || r.name.toLowerCase().includes(term))
  const chosen = repairers.data?.find((r) => r.id === selected)

  const submit = () => {
    if (!chosen) return
    assign.mutate(chosen.id, { onSuccess: () => onDone(chosen.name) })
  }

  return (
    <Dialog open onClose={assign.isPending ? undefined : onClose} fullWidth maxWidth="sm" aria-labelledby="assign-repairer-title">
      <DialogTitle id="assign-repairer-title">{current ? 'Change repairer' : 'Assign repairer'}</DialogTitle>
      <DialogContent>
        <Stack spacing={2}>
          <Typography variant="body2" color="text.secondary">
            {lineOfBusinessLabels[claim.lineOfBusiness]} repairers in {claim.marketCode}, best rated first.
            {current && ' The current assignment is cancelled.'}
          </Typography>
          {assign.error && <Alert severity="error">{assign.error.message}</Alert>}
          <TextField size="small" label="Search by name" value={search} onChange={(event) => setSearch(event.target.value)} />
          {repairers.isPending ? (
            <Skeleton variant="rounded" height={200} />
          ) : repairers.isError ? (
            <Alert severity="error">{repairers.error.message}</Alert>
          ) : shown.length === 0 ? (
            <Typography color="text.secondary">No repairers match.</Typography>
          ) : (
            <List dense aria-label="Repairers" sx={{ maxHeight: 360, overflowY: 'auto', border: 1, borderColor: 'divider', borderRadius: 1 }}>
              {shown.map((r) => {
                const isCurrent = r.id === current
                return (
                  <ListItemButton key={r.id} selected={r.id === selected} disabled={isCurrent} onClick={() => setSelected(r.id)}>
                    <Radio edge="start" checked={r.id === selected} disabled={isCurrent} tabIndex={-1} slotProps={{ input: { 'aria-label': r.name } }} />
                    <ListItemText
                      primary={isCurrent ? `${r.name} (current)` : r.name}
                      secondary={`${specialismLabels[r.specialism]} · ${r.email}${r.phone ? ` · ${r.phone}` : ''}`}
                    />
                    <Rating value={Number(r.rating)} precision={0.1} size="small" readOnly aria-label={`Rated ${r.rating} out of 5`} />
                  </ListItemButton>
                )
              })}
            </List>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={assign.isPending}>
          Cancel
        </Button>
        <Button variant="contained" onClick={submit} loading={assign.isPending} disabled={!chosen}>
          {chosen ? `Assign ${chosen.name}` : 'Assign'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}

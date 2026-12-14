import ExpandMore from '@mui/icons-material/ExpandMore'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Chip, { type ChipProps } from '@mui/material/Chip'
import Collapse from '@mui/material/Collapse'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import type { ClaimMessage, DeliveryOutcome, MessageStatus } from '@/api/types'
import { messageStatusLabels } from '@/components/labels'
import { deliveryNote } from '@/features/partners/deliveryNote'
import { formatDateTime } from '@/lib/format'

const STATUS_COLOR: Record<MessageStatus, ChipProps['color']> = {
  Queued: 'default',
  Sending: 'info',
  Delivered: 'success',
  Failed: 'error',
}

const OUTCOME_LABEL: Record<DeliveryOutcome, string> = {
  Success: 'Delivered',
  TransientFailure: 'Failed (temporary)',
  PermanentFailure: 'Refused',
}

function Attempts({ message }: { message: ClaimMessage }) {
  const [open, setOpen] = useState(false)
  if (message.attempts.length === 0) return null
  const id = `attempts-${message.id}`
  return (
    <Box>
      <Button
        size="small"
        color="inherit"
        onClick={() => setOpen((value) => !value)}
        aria-expanded={open}
        aria-controls={id}
        endIcon={<ExpandMore sx={{ transform: open ? 'rotate(180deg)' : 'none', transition: 'transform 150ms' }} />}
      >
        Delivery attempts ({message.attempts.length})
      </Button>
      <Collapse in={open} id={id} unmountOnExit>
        <Table size="small" aria-label={`Delivery attempts for ${message.subject}`}>
          <TableHead>
            <TableRow>
              <TableCell>#</TableCell>
              <TableCell>When</TableCell>
              <TableCell>Result</TableCell>
              <TableCell>Detail</TableCell>
            </TableRow>
          </TableHead>
          <TableBody>
            {message.attempts.map((a) => (
              <TableRow key={a.attemptNo}>
                <TableCell>{a.attemptNo}</TableCell>
                <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(a.attemptedAt)}</TableCell>
                <TableCell>{OUTCOME_LABEL[a.outcome]}</TableCell>
                <TableCell sx={{ wordBreak: 'break-word' }}>{a.error ?? (a.providerMessageId ? `Provider id ${a.providerMessageId}` : '')}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Collapse>
    </Box>
  )
}

interface MessageThreadProps {
  messages: ClaimMessage[]
  onRetry: (message: ClaimMessage) => void
  retryingId: string | null
}

export function MessageThread({ messages, onRetry, retryingId }: MessageThreadProps) {
  return (
    <Stack component="ol" aria-label="Messages, oldest first" spacing={1.5} sx={{ listStyle: 'none', p: 0, m: 0 }}>
      {messages.map((m) => {
        const inbound = m.direction === 'Inbound'
        const from = inbound ? (m.recipient ?? 'Repairer') : (m.createdBy?.displayName ?? 'Adjuster')
        const to = inbound ? 'you' : (m.recipient ?? 'repairer')
        return (
          <Box
            component="li"
            key={m.id}
            aria-label={m.subject}
            sx={{
              border: 1,
              borderColor: m.status === 'Failed' ? 'error.light' : 'divider',
              borderRadius: 1,
              p: 1.5,
              ml: inbound ? 0 : { sm: 6 },
              mr: inbound ? { sm: 6 } : 0,
              bgcolor: inbound ? 'action.hover' : 'background.paper',
            }}
          >
            <Stack direction="row" spacing={1} sx={{ alignItems: 'baseline', flexWrap: 'wrap' }}>
              <Typography variant="subtitle2" sx={{ flex: 1, minWidth: 0 }}>
                {m.subject}
              </Typography>
              {!inbound && <Chip size="small" label={messageStatusLabels[m.status]} color={STATUS_COLOR[m.status]} variant={m.status === 'Queued' ? 'outlined' : 'filled'} />}
            </Stack>
            <Typography variant="caption" color="text.secondary" component="p">
              {from} to {to} · {formatDateTime(m.createdAt)}
              {!inbound && deliveryNote(m) ? ` · ${deliveryNote(m)}` : ''}
            </Typography>
            <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', mt: 1 }}>
              {m.body}
            </Typography>
            {m.status === 'Failed' && m.lastError && (
              <Alert
                severity="error"
                sx={{ mt: 1 }}
                action={
                  m.canRetry ? (
                    <Button color="inherit" size="small" onClick={() => onRetry(m)} loading={retryingId === m.id}>
                      Retry
                    </Button>
                  ) : undefined
                }
              >
                {m.lastError}
              </Alert>
            )}
            <Attempts message={m} />
          </Box>
        )
      })}
    </Stack>
  )
}

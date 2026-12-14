import Alert from '@mui/material/Alert'
import Button from '@mui/material/Button'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import Skeleton from '@mui/material/Skeleton'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useState, type FormEvent } from 'react'
import { ApiError } from '@/api/client'
import type { ClaimDetail, ClaimMessage } from '@/api/types'
import { EmptyState } from '@/components/EmptyState'
import { ErrorState } from '@/components/ErrorState'
import { assignmentStatusLabels } from '@/components/labels'
import { formatDateTime, formatMoney } from '@/lib/format'
import { AssignRepairerDialog } from '@/features/partners/AssignRepairerDialog'
import { MessageThread } from '@/features/partners/MessageThread'
import { isInFlight, useMessages, useRetryMessage, useSendMessage } from '@/features/partners/usePartners'

const newKey = () => crypto.randomUUID()

function ComposeMessage({ claim }: { claim: ClaimDetail }) {
  const send = useSendMessage(claim.id)
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  // One key per message being written: resending after a lost response reuses it, so the repairer gets it once.
  const [key, setKey] = useState(newKey)
  const fieldErrors = send.error instanceof ApiError ? send.error.fieldErrors : {}
  const otherError = send.error && Object.keys(fieldErrors).length === 0 ? send.error : null

  const submit = (event: FormEvent) => {
    event.preventDefault()
    send.mutate(
      { request: { subject, body }, idempotencyKey: key },
      {
        onSuccess: () => {
          setSubject('')
          setBody('')
          setKey(newKey())
        },
      },
    )
  }

  return (
    <Stack component="form" onSubmit={submit} spacing={1.5} aria-label="New message" noValidate>
      {otherError && <Alert severity="error">{otherError.message}</Alert>}
      <TextField
        size="small"
        label="Subject"
        value={subject}
        onChange={(event) => setSubject(event.target.value)}
        error={Boolean(fieldErrors.subject)}
        helperText={fieldErrors.subject?.[0]}
        slotProps={{ htmlInput: { maxLength: 300 } }}
        required
      />
      <TextField
        label={`Message to ${claim.currentRepair?.repairerName ?? 'the repairer'}`}
        value={body}
        onChange={(event) => setBody(event.target.value)}
        error={Boolean(fieldErrors.body)}
        helperText={fieldErrors.body?.[0] ?? 'Sent by e-mail. Delivery carries on in the background; you can leave this page.'}
        multiline
        minRows={3}
        slotProps={{ htmlInput: { maxLength: 10_000 } }}
        required
      />
      <Stack direction="row" sx={{ justifyContent: 'flex-end' }}>
        <Button type="submit" variant="contained" loading={send.isPending} disabled={!subject.trim() || !body.trim()}>
          Send
        </Button>
      </Stack>
    </Stack>
  )
}

export function RepairerTab({ claim }: { claim: ClaimDetail }) {
  const [assigning, setAssigning] = useState(false)
  const [notice, setNotice] = useState<string | null>(null)
  const messages = useMessages(claim.id)
  const retry = useRetryMessage(claim.id)
  const repair = claim.currentRepair
  const closed = claim.status === 'Closed' || claim.status === 'Declined'
  const canAct = claim.canEdit && !closed

  const onRetry = (message: ClaimMessage) => retry.mutate(message.id)

  return (
    <Stack spacing={2}>
      {notice && (
        <Alert severity="success" onClose={() => setNotice(null)}>
          {notice}
        </Alert>
      )}

      <Card variant="outlined" component="section" aria-label="Repairer">
        <CardContent>
          <Stack direction="row" spacing={2} sx={{ alignItems: 'center', mb: 1 }}>
            <Typography variant="h2" component="h2" sx={{ flex: 1 }}>
              Repairer
            </Typography>
            {canAct && (
              <Button variant="outlined" onClick={() => setAssigning(true)}>
                {repair ? 'Change repairer' : 'Assign repairer'}
              </Button>
            )}
          </Stack>
          {repair ? (
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={{ xs: 1, sm: 4 }}>
              <div>
                <Typography variant="body1" sx={{ fontWeight: 600 }}>
                  {repair.repairerName}
                </Typography>
                <Typography variant="caption" color="text.secondary">
                  Assigned {formatDateTime(repair.assignedAt)}
                </Typography>
              </div>
              <div>
                <Chip size="small" label={assignmentStatusLabels[repair.status]} />
              </div>
              <div>
                <Typography variant="caption" color="text.secondary" component="p">
                  Estimate
                </Typography>
                <Typography variant="body2">{repair.estimate ? formatMoney(repair.estimate) : 'Not received yet'}</Typography>
              </div>
            </Stack>
          ) : (
            <Typography color="text.secondary">
              No repairer assigned.{canAct ? ' Assign one to request an estimate.' : ''}
            </Typography>
          )}
          {claim.canEdit && closed && (
            <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
              This claim is {claim.status.toLowerCase()}, so repairers can't be assigned or messaged.
            </Typography>
          )}
        </CardContent>
      </Card>

      <Card variant="outlined" component="section" aria-label="Messages">
        <CardContent>
          <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mb: 1.5 }}>
            <Typography variant="h2" component="h2" sx={{ flex: 1 }}>
              Messages
            </Typography>
            {messages.data?.some(isInFlight) && (
              <Typography variant="caption" color="text.secondary" role="status">
                Updating delivery status…
              </Typography>
            )}
          </Stack>

          {retry.error && (
            <Alert severity="error" onClose={() => retry.reset()} sx={{ mb: 1.5 }}>
              {retry.error.message}
            </Alert>
          )}

          {messages.isPending ? (
            <Skeleton variant="rounded" height={120} />
          ) : messages.isError ? (
            <ErrorState title="Could not load messages" error={messages.error} onRetry={() => void messages.refetch()} />
          ) : messages.data.length === 0 ? (
            <EmptyState title="No messages yet" description="Messages to and from the repairer appear here with their delivery status." />
          ) : (
            <MessageThread messages={messages.data} onRetry={onRetry} retryingId={retry.isPending ? (retry.variables ?? null) : null} />
          )}

          {canAct && repair && (
            <Stack sx={{ mt: 2 }}>
              <ComposeMessage key={repair.id} claim={claim} />
            </Stack>
          )}
          {!claim.canEdit && (
            <Typography variant="body2" color="text.secondary" sx={{ mt: 2 }}>
              Only {claim.assignedAdjuster.displayName}, the assigned adjuster, can message the repairer.
            </Typography>
          )}
        </CardContent>
      </Card>

      {assigning && (
        <AssignRepairerDialog
          claim={claim}
          onClose={() => setAssigning(false)}
          onDone={(name) => {
            setAssigning(false)
            setNotice(`${name} is now the repairer on this claim.`)
          }}
        />
      )}
    </Stack>
  )
}

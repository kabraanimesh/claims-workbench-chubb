import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import List from '@mui/material/List'
import ListItem from '@mui/material/ListItem'
import Skeleton from '@mui/material/Skeleton'
import Stack from '@mui/material/Stack'
import TextField from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import { useEffect, useRef, useState } from 'react'
import { ApiError } from '@/api/client'
import { ErrorState } from '@/components/ErrorState'
import { useAddNote, useNotes } from '@/features/claim/useClaim'
import { formatDateTime } from '@/lib/format'

const MAX_NOTE = 4000

interface NotesPanelProps {
  claimId: string
  /** Each new non-zero value moves the cursor to the note field (the header's "Add note"). */
  focusRequest?: number
}

export function NotesPanel({ claimId, focusRequest = 0 }: NotesPanelProps) {
  const notes = useNotes(claimId)
  const addNote = useAddNote(claimId)
  const [body, setBody] = useState('')
  const fieldRef = useRef<HTMLTextAreaElement>(null)

  useEffect(() => {
    if (focusRequest === 0) return
    fieldRef.current?.scrollIntoView({ block: 'center', behavior: 'smooth' })
    fieldRef.current?.focus()
  }, [focusRequest])

  const serverError = addNote.error instanceof ApiError ? (addNote.error.fieldErrors.body?.[0] ?? addNote.error.message) : null

  const submit = () => {
    if (!body.trim()) return
    addNote.mutate({ body: body.trim() }, { onSuccess: () => setBody('') })
  }

  return (
    <Stack spacing={2}>
      <Box
        component="form"
        onSubmit={(event) => {
          event.preventDefault()
          submit()
        }}
      >
        <TextField
          inputRef={fieldRef}
          label="Add a note"
          placeholder="Calls, decisions, anything the next person should know"
          multiline
          minRows={2}
          fullWidth
          value={body}
          onChange={(event) => setBody(event.target.value)}
          onKeyDown={(event) => {
            // Ctrl/Cmd+Enter saves, like most note fields.
            if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) submit()
          }}
          error={Boolean(serverError)}
          helperText={serverError ?? `${body.length}/${MAX_NOTE}`}
          slotProps={{ htmlInput: { maxLength: MAX_NOTE } }}
        />
        <Stack direction="row" sx={{ justifyContent: 'flex-end', mt: 1 }}>
          <Button type="submit" variant="contained" loading={addNote.isPending} disabled={!body.trim()}>
            Save note
          </Button>
        </Stack>
      </Box>

      {notes.isPending ? (
        <Stack spacing={1}>
          <Skeleton height={48} />
          <Skeleton height={48} />
        </Stack>
      ) : notes.isError ? (
        <ErrorState title="Could not load notes" error={notes.error} onRetry={() => void notes.refetch()} />
      ) : notes.data.length === 0 ? (
        <Alert severity="info" variant="outlined">
          No notes yet.
        </Alert>
      ) : (
        <List disablePadding aria-label="Notes">
          {notes.data.map((note) => (
            <ListItem key={note.id} disableGutters divider sx={{ display: 'block', py: 1.25 }}>
              <Typography variant="caption" color="text.secondary">
                {note.createdBy.displayName} · {formatDateTime(note.createdAt)}
              </Typography>
              <Typography variant="body2" sx={{ whiteSpace: 'pre-line', overflowWrap: 'anywhere' }}>
                {note.body}
              </Typography>
            </ListItem>
          ))}
        </List>
      )}
    </Stack>
  )
}

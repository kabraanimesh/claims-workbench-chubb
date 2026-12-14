import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Dialog from '@mui/material/Dialog'
import DialogActions from '@mui/material/DialogActions'
import DialogContent from '@mui/material/DialogContent'
import DialogTitle from '@mui/material/DialogTitle'
import Skeleton from '@mui/material/Skeleton'
import { useQuery } from '@tanstack/react-query'
import type { ClaimDocument } from '@/api/types'
import { getDocumentLink } from '@/features/documents/useDocuments'

interface DocumentPreviewDialogProps {
  document: ClaimDocument
  onClose: () => void
  onDownload: () => void
}

/** Shows an image or PDF in place, from a fresh short-lived link. */
export function DocumentPreviewDialog({ document, onClose, onDownload }: DocumentPreviewDialogProps) {
  const link = useQuery({
    queryKey: ['documents', document.id, 'inline-link'],
    queryFn: () => getDocumentLink(document.id, true),
    staleTime: 60_000, // links last five minutes; fetch a new one well before that
    gcTime: 60_000,
  })
  const isPdf = document.contentType === 'application/pdf'

  return (
    <Dialog open onClose={onClose} fullWidth maxWidth="lg" aria-labelledby="document-preview-title">
      <DialogTitle id="document-preview-title">{document.fileName}</DialogTitle>
      <DialogContent dividers sx={{ display: 'flex', justifyContent: 'center', bgcolor: 'action.hover' }}>
        {link.isPending ? (
          <Skeleton variant="rectangular" width="100%" height={480} />
        ) : link.isError ? (
          <Alert severity="error">{link.error.message}</Alert>
        ) : isPdf ? (
          <Box component="iframe" src={link.data.url} title={document.fileName} sx={{ width: '100%', height: '75vh', border: 0 }} />
        ) : (
          <Box component="img" src={link.data.url} alt={document.fileName} sx={{ maxWidth: '100%', maxHeight: '75vh', objectFit: 'contain' }} />
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onDownload}>Download</Button>
        <Button variant="contained" onClick={onClose}>
          Close
        </Button>
      </DialogActions>
    </Dialog>
  )
}

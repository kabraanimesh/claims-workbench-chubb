import CloudUpload from '@mui/icons-material/CloudUploadOutlined'
import Description from '@mui/icons-material/DescriptionOutlined'
import Image from '@mui/icons-material/ImageOutlined'
import PictureAsPdf from '@mui/icons-material/PictureAsPdfOutlined'
import Alert from '@mui/material/Alert'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Card from '@mui/material/Card'
import CardContent from '@mui/material/CardContent'
import Chip from '@mui/material/Chip'
import LinearProgress from '@mui/material/LinearProgress'
import Link from '@mui/material/Link'
import MenuItem from '@mui/material/MenuItem'
import Skeleton from '@mui/material/Skeleton'
import Stack from '@mui/material/Stack'
import Table from '@mui/material/Table'
import TableBody from '@mui/material/TableBody'
import TableCell from '@mui/material/TableCell'
import TableHead from '@mui/material/TableHead'
import TableRow from '@mui/material/TableRow'
import TextField from '@mui/material/TextField'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Typography from '@mui/material/Typography'
import { useRef, useState, type DragEvent } from 'react'
import type { ClaimDetail, ClaimDocument, DocumentCategory } from '@/api/types'
import { EmptyState } from '@/components/EmptyState'
import { ErrorState } from '@/components/ErrorState'
import { documentCategoryLabels } from '@/components/labels'
import { DocumentPreviewDialog } from '@/features/documents/DocumentPreviewDialog'
import { ACCEPT_ATTRIBUTE } from '@/features/documents/uploadRules'
import { getDocumentLink, useDocuments, useUploads, type UploadItem } from '@/features/documents/useDocuments'
import { formatBytes, formatDateTime } from '@/lib/format'

const CATEGORIES = Object.keys(documentCategoryLabels) as DocumentCategory[]

function FileIcon({ contentType }: { contentType: string }) {
  if (contentType.startsWith('image/')) return <Image fontSize="small" color="action" />
  if (contentType === 'application/pdf') return <PictureAsPdf fontSize="small" color="action" />
  return <Description fontSize="small" color="action" />
}

function UploadRow({ item, onCancel, onRetry, onDismiss }: { item: UploadItem; onCancel: () => void; onRetry: () => void; onDismiss: () => void }) {
  return (
    <Box component="li" sx={{ listStyle: 'none', py: 1 }} aria-label={`Upload of ${item.file.name}`}>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
        <Typography variant="body2" sx={{ flex: 1, minWidth: 0 }} noWrap>
          {item.file.name}{' '}
          <Typography component="span" variant="caption" color="text.secondary">
            {formatBytes(item.file.size)} · {documentCategoryLabels[item.category]}
          </Typography>
        </Typography>
        {item.state === 'uploading' && (
          <Button size="small" onClick={onCancel}>
            Cancel
          </Button>
        )}
        {item.state === 'failed' && item.retryable && (
          <Button size="small" onClick={onRetry}>
            Retry
          </Button>
        )}
        {item.state !== 'uploading' && (
          <Button size="small" color="inherit" onClick={onDismiss}>
            Dismiss
          </Button>
        )}
      </Stack>
      {item.state === 'uploading' && (
        <LinearProgress variant="determinate" value={Math.round(item.progress * 100)} aria-label={`Uploading ${item.file.name}`} />
      )}
      {item.state === 'done' && <Typography variant="caption" color="success.main">Uploaded</Typography>}
      {item.state === 'failed' && (
        <Typography variant="caption" color="error" role="alert">
          {item.error}
        </Typography>
      )}
    </Box>
  )
}

export function DocumentsTab({ claim }: { claim: ClaimDetail }) {
  const [filter, setFilter] = useState<DocumentCategory | null>(null)
  const [uploadCategory, setUploadCategory] = useState<DocumentCategory>('Photo')
  const [dragging, setDragging] = useState(false)
  const [preview, setPreview] = useState<ClaimDocument | null>(null)
  const [linkError, setLinkError] = useState<string | null>(null)
  const input = useRef<HTMLInputElement>(null)
  const documents = useDocuments(claim.id, filter)
  const uploads = useUploads(claim.id)

  const addFiles = (files: FileList | null) => {
    if (files && files.length > 0) uploads.add(Array.from(files), uploadCategory)
  }

  const onDrop = (event: DragEvent) => {
    event.preventDefault()
    setDragging(false)
    if (claim.canEdit) addFiles(event.dataTransfer.files)
  }

  const download = async (document: ClaimDocument) => {
    setLinkError(null)
    try {
      const { url } = await getDocumentLink(document.id, false)
      // The link answers with Content-Disposition: attachment, so the browser downloads it and stays on this page.
      const anchor = Object.assign(window.document.createElement('a'), { href: url, rel: 'noopener' })
      anchor.click()
    } catch (error) {
      setLinkError(error instanceof Error ? error.message : 'Could not download the file.')
    }
  }

  return (
    <Stack spacing={2}>
      {claim.canEdit ? (
        <Card variant="outlined" component="section" aria-label="Upload documents">
          <CardContent>
            <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ alignItems: { sm: 'center' }, mb: 1.5 }}>
              <Typography variant="h2" component="h2" sx={{ flex: 1 }}>
                Upload
              </Typography>
              <TextField
                select
                size="small"
                label="Upload as"
                value={uploadCategory}
                onChange={(event) => setUploadCategory(event.target.value as DocumentCategory)}
                sx={{ minWidth: 180 }}
              >
                {CATEGORIES.map((c) => (
                  <MenuItem key={c} value={c}>
                    {documentCategoryLabels[c]}
                  </MenuItem>
                ))}
              </TextField>
            </Stack>
            <Box
              onDragOver={(event) => {
                event.preventDefault()
                setDragging(true)
              }}
              onDragLeave={() => setDragging(false)}
              onDrop={onDrop}
              data-testid="drop-zone"
              sx={{
                border: 2,
                borderStyle: 'dashed',
                borderColor: dragging ? 'primary.main' : 'divider',
                bgcolor: dragging ? 'action.hover' : 'transparent',
                borderRadius: 1,
                p: 3,
                textAlign: 'center',
              }}
            >
              <CloudUpload color="action" />
              <Typography variant="body2" sx={{ my: 1 }}>
                Drag files here, or
              </Typography>
              <Button variant="outlined" onClick={() => input.current?.click()}>
                Choose files
              </Button>
              <input
                ref={input}
                type="file"
                multiple
                hidden
                accept={ACCEPT_ATTRIBUTE}
                aria-label="Files to upload"
                onChange={(event) => {
                  addFiles(event.target.files)
                  event.target.value = '' // so choosing the same file again still uploads
                }}
              />
              <Typography variant="caption" color="text.secondary" component="p" sx={{ mt: 1 }}>
                Photos (JPG, PNG, WebP), PDF, Word, Excel, text or e-mail files up to 20 MB.
              </Typography>
            </Box>
            {uploads.items.length > 0 && (
              <Box component="ul" aria-label="Uploads" sx={{ p: 0, m: 0, mt: 1 }}>
                {uploads.items.map((item) => (
                  <UploadRow
                    key={item.id}
                    item={item}
                    onCancel={() => uploads.cancel(item.id)}
                    onRetry={() => uploads.retry(item)}
                    onDismiss={() => uploads.dismiss(item.id)}
                  />
                ))}
              </Box>
            )}
          </CardContent>
        </Card>
      ) : (
        <Alert severity="info">Only {claim.assignedAdjuster.displayName}, the assigned adjuster, can upload documents to this claim.</Alert>
      )}

      <Card variant="outlined" component="section" aria-label="Documents">
        <CardContent>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={1} sx={{ alignItems: { md: 'center' }, mb: 1.5 }}>
            <Typography variant="h2" component="h2" sx={{ flex: 1 }}>
              Documents
            </Typography>
            <ToggleButtonGroup
              size="small"
              exclusive
              value={filter ?? 'all'}
              onChange={(_event, value: DocumentCategory | 'all' | null) => value && setFilter(value === 'all' ? null : value)}
              aria-label="Show category"
              sx={{ flexWrap: 'wrap' }}
            >
              <ToggleButton value="all">All</ToggleButton>
              {CATEGORIES.map((c) => (
                <ToggleButton key={c} value={c}>
                  {documentCategoryLabels[c]}
                </ToggleButton>
              ))}
            </ToggleButtonGroup>
          </Stack>

          {linkError && (
            <Alert severity="error" onClose={() => setLinkError(null)} sx={{ mb: 1 }}>
              {linkError}
            </Alert>
          )}

          {documents.isPending ? (
            <Skeleton variant="rounded" height={120} />
          ) : documents.isError ? (
            <ErrorState title="Could not load documents" error={documents.error} onRetry={() => void documents.refetch()} />
          ) : documents.data.length === 0 ? (
            <EmptyState
              title={filter ? `No ${documentCategoryLabels[filter].toLowerCase()} documents` : 'No documents yet'}
              description={filter ? 'Try another category.' : 'Photos, estimates, invoices and reports attached to this claim appear here.'}
            />
          ) : (
            <Box sx={{ overflowX: 'auto' }}>
              <Table size="small" aria-label="Claim documents, newest first">
                <TableHead>
                  <TableRow>
                    <TableCell>File</TableCell>
                    <TableCell>Category</TableCell>
                    <TableCell align="right">Size</TableCell>
                    <TableCell>Uploaded</TableCell>
                    <TableCell />
                  </TableRow>
                </TableHead>
                <TableBody>
                  {documents.data.map((d) => (
                    <TableRow key={d.id}>
                      <TableCell>
                        <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                          <FileIcon contentType={d.contentType} />
                          {d.canPreview && d.status === 'Available' ? (
                            <Link component="button" variant="body2" onClick={() => setPreview(d)} sx={{ textAlign: 'left' }}>
                              {d.fileName}
                            </Link>
                          ) : (
                            <Typography variant="body2">{d.fileName}</Typography>
                          )}
                          {d.status === 'Quarantined' && <Chip size="small" color="error" variant="outlined" label="Quarantined" />}
                        </Stack>
                      </TableCell>
                      <TableCell>{documentCategoryLabels[d.category]}</TableCell>
                      <TableCell align="right" sx={{ whiteSpace: 'nowrap' }}>
                        {formatBytes(d.sizeBytes)}
                      </TableCell>
                      <TableCell>
                        <Typography variant="body2">{d.uploadedBy.displayName}</Typography>
                        <Typography variant="caption" color="text.secondary">
                          {formatDateTime(d.uploadedAt)}
                        </Typography>
                      </TableCell>
                      <TableCell align="right">
                        <Button size="small" onClick={() => void download(d)} disabled={d.status !== 'Available'} aria-label={`Download ${d.fileName}`}>
                          Download
                        </Button>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </Box>
          )}
        </CardContent>
      </Card>

      {preview && <DocumentPreviewDialog document={preview} onClose={() => setPreview(null)} onDownload={() => void download(preview)} />}
    </Stack>
  )
}

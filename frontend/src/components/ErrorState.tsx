import ReportProblemOutlined from '@mui/icons-material/ReportProblemOutlined'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Typography from '@mui/material/Typography'
import { ApiError } from '@/api/client'

interface ErrorStateProps {
  title?: string
  error: unknown
  onRetry?: () => void
}

/** A failed load, with the server's message, a retry, and the reference support needs to trace it. */
export function ErrorState({ title = 'Could not load this page', error, onRetry }: ErrorStateProps) {
  const message = error instanceof Error ? error.message : 'Unexpected error.'
  const reference = error instanceof ApiError ? error.correlationId : undefined

  return (
    <Box role="alert" sx={{ py: 6, px: 2, textAlign: 'center' }}>
      <ReportProblemOutlined color="error" sx={{ fontSize: 40, mb: 1 }} />
      <Typography variant="h2" gutterBottom>
        {title}
      </Typography>
      <Typography color="text.secondary">{message}</Typography>
      {reference && (
        <Typography variant="caption" color="text.disabled" component="p" sx={{ mt: 1 }}>
          Reference: {reference}
        </Typography>
      )}
      {onRetry && (
        <Button variant="outlined" onClick={onRetry} sx={{ mt: 2 }}>
          Try again
        </Button>
      )}
    </Box>
  )
}

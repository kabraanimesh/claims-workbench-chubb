import Button from '@mui/material/Button'
import { Link as RouterLink } from 'react-router'
import { EmptyState } from '@/components/EmptyState'

export function NotFoundPage() {
  return (
    <EmptyState
      title="Page not found"
      description="The address may be mistyped, or the page has moved."
      action={
        <Button component={RouterLink} to="/claims" variant="outlined">
          Go to my caseload
        </Button>
      }
    />
  )
}

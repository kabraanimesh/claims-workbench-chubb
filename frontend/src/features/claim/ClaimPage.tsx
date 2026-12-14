import ArrowBack from '@mui/icons-material/ArrowBack'
import Button from '@mui/material/Button'
import Typography from '@mui/material/Typography'
import { Link as RouterLink } from 'react-router'

// Placeholder — the claim workspace is built in phase 4.
export function ClaimPage() {
  return (
    <>
      <Button component={RouterLink} to="/claims" startIcon={<ArrowBack />} sx={{ mb: 2 }}>
        Back to caseload
      </Button>
      <Typography variant="h1" gutterBottom>
        Claim workspace
      </Typography>
      <Typography color="text.secondary">The claim workspace arrives in phase 4.</Typography>
    </>
  )
}

import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Typography from '@mui/material/Typography'
import { useRouteError } from 'react-router'

// A screen that failed to load or render. The usual cause is a lazy chunk that no longer exists after a
// new release, which a reload fixes — so offer that instead of React Router's developer error page.
export function RouteError() {
  const error = useRouteError()
  const chunkFailed = error instanceof TypeError && /dynamically imported module|Importing a module script failed/i.test(error.message)

  return (
    <Box role="alert" sx={{ minHeight: '60vh', display: 'grid', placeItems: 'center', p: 3, textAlign: 'center' }}>
      <Box>
        <Typography variant="h1" gutterBottom>
          {chunkFailed ? 'A new version is available' : 'Something went wrong'}
        </Typography>
        <Typography color="text.secondary" sx={{ mb: 2 }}>
          {chunkFailed ? 'Reload to continue with the latest version.' : 'This screen hit an unexpected error. Reloading usually fixes it.'}
        </Typography>
        <Button variant="contained" onClick={() => window.location.reload()}>
          Reload
        </Button>
      </Box>
    </Box>
  )
}

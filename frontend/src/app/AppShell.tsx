import AppBar from '@mui/material/AppBar'
import Box from '@mui/material/Box'
import Link from '@mui/material/Link'
import Toolbar from '@mui/material/Toolbar'
import { Link as RouterLink, Outlet } from 'react-router'
import { UserMenu } from '@/app/UserMenu'
import { useSession } from '@/auth/session'

// Top bar + content area. The notification bell slots in next to the user menu in phase 10.
export function AppShell() {
  const current = useSession()

  return (
    <Box sx={{ minHeight: '100vh', display: 'flex', flexDirection: 'column' }}>
      <AppBar position="sticky" elevation={0}>
        <Toolbar variant="dense" sx={{ gap: 2 }}>
          <Link component={RouterLink} to="/claims" color="inherit" underline="none" variant="h6" sx={{ fontWeight: 600 }}>
            Claims Workbench
          </Link>
          <Box sx={{ flex: 1 }} />
          {current && <UserMenu user={current.user} />}
        </Toolbar>
      </AppBar>
      <Box component="main" sx={{ flex: 1, p: 3, minWidth: 0 }}>
        <Outlet />
      </Box>
    </Box>
  )
}

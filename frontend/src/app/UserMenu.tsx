import Logout from '@mui/icons-material/Logout'
import Avatar from '@mui/material/Avatar'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Divider from '@mui/material/Divider'
import ListItemIcon from '@mui/material/ListItemIcon'
import Menu from '@mui/material/Menu'
import MenuItem from '@mui/material/MenuItem'
import Typography from '@mui/material/Typography'
import { useState } from 'react'
import type { CurrentUser } from '@/api/types'
import { session } from '@/auth/session'
import { formatMoney } from '@/lib/format'

function initials(name: string) {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')
}

export function UserMenu({ user }: { user: CurrentUser }) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)

  return (
    <>
      <Button
        color="inherit"
        onClick={(event) => setAnchor(event.currentTarget)}
        aria-haspopup="menu"
        aria-expanded={anchor ? 'true' : undefined}
        startIcon={<Avatar sx={{ width: 26, height: 26, fontSize: 12, bgcolor: 'secondary.main' }}>{initials(user.displayName)}</Avatar>}
        sx={{ textTransform: 'none' }}
      >
        <Box component="span" sx={{ textAlign: 'left', lineHeight: 1.2 }}>
          <Box component="span" sx={{ display: 'block', fontWeight: 600 }}>
            {user.displayName}
          </Box>
          <Box component="span" sx={{ display: 'block', fontSize: 11, opacity: 0.8 }}>
            {user.role} · {user.marketName}
          </Box>
        </Box>
      </Button>
      <Menu
        anchorEl={anchor}
        open={Boolean(anchor)}
        onClose={() => setAnchor(null)}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
        transformOrigin={{ vertical: 'top', horizontal: 'right' }}
      >
        <Box sx={{ px: 2, py: 1, minWidth: 240 }}>
          <Typography variant="body2" color="text.secondary">
            {user.email}
          </Typography>
          <Typography variant="body2" color="text.secondary">
            Reserve authority: {formatMoney(user.reserveAuthorityLimit)}
          </Typography>
          {user.supervisor && (
            <Typography variant="body2" color="text.secondary">
              Supervisor: {user.supervisor.displayName}
            </Typography>
          )}
        </Box>
        <Divider />
        <MenuItem onClick={() => session.end('signed-out')}>
          <ListItemIcon>
            <Logout fontSize="small" />
          </ListItemIcon>
          Sign out
        </MenuItem>
      </Menu>
    </>
  )
}

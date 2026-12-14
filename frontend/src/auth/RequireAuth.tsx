import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { Navigate, Outlet, useLocation } from 'react-router'
import { session, useSession } from '@/auth/session'

/** Routes below this need a signed-in user; anyone else goes to /login and comes back afterwards. */
export function RequireAuth() {
  const current = useSession()
  const location = useLocation()
  const queryClient = useQueryClient()

  useEffect(() => {
    // Signed out or expired: drop every cached response from the old session.
    if (!current) queryClient.clear()
  }, [current, queryClient])

  if (!current) {
    // After a deliberate sign-out the next person starts fresh; otherwise (expired, or never signed in)
    // come back to the page that was asked for.
    if (session.lastEndReason() === 'signed-out') return <Navigate to="/login" replace />
    const returnTo = location.pathname + location.search
    return <Navigate to={`/login?returnTo=${encodeURIComponent(returnTo)}`} replace />
  }
  return <Outlet />
}


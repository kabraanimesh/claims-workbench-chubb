import { createBrowserRouter, Navigate, type RouteObject } from 'react-router'
import { AppShell } from '@/app/AppShell'
import { NotFoundPage } from '@/app/NotFoundPage'
import { RouteError } from '@/app/RouteError'
import { RequireAuth } from '@/auth/RequireAuth'
import { LoginPage } from '@/features/auth/LoginPage'

export const routes: RouteObject[] = [
  {
    errorElement: <RouteError />,
    children: [
      { path: '/login', element: <LoginPage /> },
      {
        element: <RequireAuth />,
        children: [
          {
            path: '/',
            element: <AppShell />,
            children: [
              { index: true, element: <Navigate to="/claims" replace /> },
              // Screens load on demand: the data grid alone is most of the bundle, and the login page needs none of it.
              {
                path: 'claims',
                lazy: async () => ({ Component: (await import('@/features/caseload/CaseloadPage')).CaseloadPage }),
              },
              {
                path: 'claims/:claimId',
                lazy: async () => ({ Component: (await import('@/features/claim/ClaimPage')).ClaimPage }),
              },
              { path: '*', element: <NotFoundPage /> },
            ],
          },
        ],
      },
    ],
  },
]

export const router = createBrowserRouter(routes)

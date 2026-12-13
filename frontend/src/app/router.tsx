import { createBrowserRouter, Navigate } from 'react-router'
import { AppShell } from '@/app/AppShell'
import { CaseloadPage } from '@/features/caseload/CaseloadPage'

export const routes = [
  {
    path: '/',
    element: <AppShell />,
    children: [
      { index: true, element: <Navigate to="/claims" replace /> },
      { path: 'claims', element: <CaseloadPage /> },
    ],
  },
]

export const router = createBrowserRouter(routes)

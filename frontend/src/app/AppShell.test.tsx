import { render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { routes } from '@/app/router'

describe('AppShell', () => {
  it('redirects / to the caseload inside the shell', async () => {
    const router = createMemoryRouter(routes, { initialEntries: ['/'] })
    render(<RouterProvider router={router} />)

    expect(await screen.findByRole('heading', { name: 'My caseload' })).toBeInTheDocument()
    expect(screen.getByText('Claims Workbench')).toBeInTheDocument()
  })
})

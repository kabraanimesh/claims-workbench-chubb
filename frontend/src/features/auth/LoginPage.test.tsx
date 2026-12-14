import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import type { LoginResponse } from '@/api/types'
import { session } from '@/auth/session'
import { adjuster, caseloadPage, claim, signIn } from '@/test/fixtures'
import { renderApp } from '@/test/render'
import { server } from '@/test/server'

const loginResponse: LoginResponse = {
  accessToken: 'new-token',
  expiresAt: new Date(Date.now() + 8 * 3_600_000).toISOString(),
  user: adjuster,
}

describe('login', () => {
  it('sends a signed-out visitor to the login page and back to where they were going', async () => {
    const user = userEvent.setup()
    let sentBody: unknown
    server.use(
      http.post('/api/v1/auth/login', async ({ request }) => {
        sentBody = await request.json()
        return HttpResponse.json(loginResponse)
      }),
      http.get('/api/v1/claims', () => HttpResponse.json(caseloadPage([claim()]))),
    )
    const { router } = renderApp('/claims?view=All')

    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/login')

    await user.type(screen.getByLabelText('Username'), '  GB.Adjuster1 ')
    await user.type(screen.getByLabelText('Password'), 'secret')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByRole('heading', { name: 'My caseload' })).toBeInTheDocument()
    expect(router.state.location.pathname + router.state.location.search).toBe('/claims?view=All')
    expect(sentBody).toEqual({ username: 'GB.Adjuster1', password: 'secret' })
    expect(session.getToken()).toBe('new-token')
    expect(screen.getByText('Erika Ferry')).toBeInTheDocument()
  })

  it('validates before calling the API', async () => {
    const user = userEvent.setup()
    renderApp('/login')

    await user.click(await screen.findByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Enter your username')).toBeInTheDocument()
    expect(screen.getByText('Enter your password')).toBeInTheDocument()
  })

  it('says the credentials are wrong without revealing which one', async () => {
    const user = userEvent.setup()
    server.use(http.post('/api/v1/auth/login', () => HttpResponse.json({ title: 'Unauthorized' }, { status: 401 })))
    renderApp('/login')

    await user.type(await screen.findByLabelText('Username'), 'gb.adjuster1')
    await user.type(screen.getByLabelText('Password'), 'wrong')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(await screen.findByText('Username or password is incorrect.')).toBeInTheDocument()
    expect(session.get()).toBeNull()
  })

  it('refuses to redirect outside the app after sign-in', async () => {
    const user = userEvent.setup()
    server.use(
      http.post('/api/v1/auth/login', () => HttpResponse.json(loginResponse)),
      http.get('/api/v1/claims', () => HttpResponse.json(caseloadPage([]))),
    )
    const { router } = renderApp('/login?returnTo=//evil.example.com')

    await user.type(await screen.findByLabelText('Username'), 'gb.adjuster1')
    await user.type(screen.getByLabelText('Password'), 'secret')
    await user.click(screen.getByRole('button', { name: 'Sign in' }))

    await waitFor(() => expect(router.state.location.pathname).toBe('/claims'))
  })

  it('signs out from the user menu and tells an expired session apart', async () => {
    const user = userEvent.setup()
    signIn()
    server.use(http.get('/api/v1/claims', () => HttpResponse.json(caseloadPage([claim()]))))
    const { router } = renderApp('/claims')

    await user.click(await screen.findByRole('button', { name: /Erika Ferry/ }))
    await user.click(screen.getByRole('menuitem', { name: 'Sign out' }))

    expect(await screen.findByRole('button', { name: 'Sign in' })).toBeInTheDocument()
    // No returnTo: the next person to sign in must not land on this user's last page.
    expect(router.state.location.pathname + router.state.location.search).toBe('/login')
    expect(screen.queryByText(/session expired/)).not.toBeInTheDocument()
  })

  it('returns to login with a notice when the token is rejected mid-session', async () => {
    signIn()
    server.use(http.get('/api/v1/claims', () => new HttpResponse(null, { status: 401 })))
    renderApp('/claims')

    expect(await screen.findByText('Your session expired. Sign in again to continue.')).toBeInTheDocument()
  })
})

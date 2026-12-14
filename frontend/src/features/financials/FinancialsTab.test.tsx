import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import type { ClaimDetail, ReserveChangeRequest, ReserveLedger } from '@/api/types'
import { claimDetail, signIn } from '@/test/fixtures'
import { renderApp } from '@/test/render'
import { server } from '@/test/server'

const CLAIM_ID = 'c1a1m000-0000-0000-0000-000000000005'
const url = (path = '') => `/api/v1/claims/${CLAIM_ID}${path}`
const gbp = (amount: string) => ({ amount, currency: 'GBP' })

function claimWithReserves(overrides: Partial<ClaimDetail> = {}): ClaimDetail {
  return claimDetail({
    id: CLAIM_ID,
    status: 'InReview',
    financials: {
      approvedReserve: gbp('15000.00'),
      pendingReserve: gbp('0.00'),
      paid: gbp('2000.00'),
      outstanding: gbp('13000.00'),
      hasPendingReserve: false,
      categories: [
        { category: 'OwnDamage', approvedReserve: gbp('10000.00'), pendingReserve: gbp('0.00'), paid: gbp('2000.00'), outstanding: gbp('8000.00') },
        { category: 'ThirdPartyProperty', approvedReserve: gbp('5000.00'), pendingReserve: gbp('0.00'), paid: gbp('0.00'), outstanding: gbp('5000.00') },
      ],
      pendingChanges: [],
    },
    ...overrides,
  })
}

const ledger = (overrides: Partial<ReserveLedger> = {}): ReserveLedger => ({
  categories: ['OwnDamage', 'ThirdPartyProperty', 'ThirdPartyInjury', 'Expenses'],
  canChange: true,
  blockedReason: null,
  authorityLimit: gbp('25000.00'),
  entries: [
    {
      id: 'r1',
      category: 'OwnDamage',
      change: gbp('10000.00'),
      resultingAmount: gbp('10000.00'),
      status: 'Approved',
      reason: 'Initial estimate',
      requestedBy: { id: 'u1', displayName: 'Erika Ferry' },
      requestedAt: '2026-12-10T09:00:00Z',
      decidedBy: null,
      decidedAt: null,
      decisionNote: null,
    },
  ],
  ...overrides,
})

/** Claim + ledger with If-Match checks; an over-limit change comes back pending with the supervisor. */
function serveReserves(initial = claimWithReserves(), initialLedger = ledger()) {
  const state = { claim: initial, ledger: initialLedger, changes: [] as { ifMatch: string | null; body: ReserveChangeRequest }[] }
  const etag = () => `"${state.claim.version}"`
  server.use(
    http.get(url(), () => HttpResponse.json(state.claim, { headers: { ETag: etag() } })),
    http.get(url('/notes'), () => HttpResponse.json([])),
    http.get(url('/timeline'), () => HttpResponse.json({ items: [], nextCursor: null })),
    http.get(url('/reserves'), () => HttpResponse.json(state.ledger)),
    http.post(url('/reserves'), async ({ request }) => {
      const body = (await request.json()) as ReserveChangeRequest
      const ifMatch = request.headers.get('If-Match')
      state.changes.push({ ifMatch, body })
      if (ifMatch !== etag()) {
        return HttpResponse.json({ title: 'Precondition failed', status: 412 }, { status: 412, headers: { 'Content-Type': 'application/problem+json' } })
      }
      const pending = body.newAmount > 20_000
      const amount = gbp(body.newAmount.toFixed(2))
      state.claim = {
        ...state.claim,
        version: state.claim.version + 1,
        pendingWith: pending ? 'Supervisor' : state.claim.pendingWith,
        financials: pending
          ? {
              ...state.claim.financials,
              hasPendingReserve: true,
              pendingReserve: gbp('15000.00'),
              pendingChanges: [{ id: 'r2', category: body.category, change: gbp('15000.00'), requestedAmount: amount, reason: body.reason, requestedById: 'u1', requestedAt: new Date().toISOString() }],
            }
          : state.claim.financials,
      }
      return HttpResponse.json({ id: 'r2', status: pending ? 'PendingApproval' : 'Approved', claim: state.claim }, { headers: { ETag: etag() } })
    }),
  )
  return state
}

describe('financials', () => {
  beforeEach(() => signIn())

  it('shows reserve, paid and outstanding per category with totals and the history', async () => {
    serveReserves()
    renderApp(`/claims/${CLAIM_ID}?tab=financials`)

    const byCategory = await screen.findByRole('region', { name: 'Reserves by category' })
    const ownDamage = within(byCategory).getByRole('row', { name: /Own damage/ })
    expect(ownDamage).toHaveTextContent('£10,000.00£2,000.00£8,000.00')
    expect(within(byCategory).getByRole('row', { name: /Total/ })).toHaveTextContent('£15,000.00£2,000.00£13,000.00')
    // A category the claim can carry but has no reserve in yet is still listed, so it can be set.
    expect(within(byCategory).getByRole('row', { name: /Third-party injury/ })).toHaveTextContent('£0.00')

    const history = await screen.findByRole('table', { name: 'Reserve changes, newest first' })
    expect(within(history).getByText('Initial estimate')).toBeInTheDocument()
  })

  it('flags a pending change as awaiting the supervisor and keeps it out of the totals', async () => {
    serveReserves(
      claimWithReserves({
        pendingWith: 'Supervisor',
        financials: {
          ...claimWithReserves().financials,
          hasPendingReserve: true,
          pendingReserve: gbp('20000.00'),
          pendingChanges: [{ id: 'p1', category: 'OwnDamage', change: gbp('20000.00'), requestedAmount: gbp('30000.00'), reason: 'Total loss', requestedById: 'u1', requestedAt: '2026-12-12T10:00:00Z' }],
        },
      }),
    )
    renderApp(`/claims/${CLAIM_ID}?tab=financials`)

    const row = within(await screen.findByRole('region', { name: 'Reserves by category' })).getByRole('row', { name: /Own damage/ })
    expect(within(row).getByText('Awaiting supervisor')).toBeInTheDocument()
    expect(row).toHaveTextContent('to £30,000.00')
    expect(within(row).queryByRole('button', { name: /Adjust/ })).not.toBeInTheDocument()
    expect(screen.getByText('Reserve (approved)').nextSibling).toHaveTextContent('£15,000.00')
  })

  it('warns live when a change will need supervisor approval, then sends it with the ETag', async () => {
    const user = userEvent.setup()
    const api = serveReserves()
    renderApp(`/claims/${CLAIM_ID}?tab=financials`)

    await user.click(await screen.findByRole('button', { name: 'Adjust Own damage reserve' }))
    const dialog = screen.getByRole('dialog', { name: 'Adjust reserve' })
    expect(dialog).toHaveTextContent('Your authority£25,000.00')
    const amount = within(dialog).getByRole('textbox', { name: /New reserve/ })

    // 15,000 total now; 20,000 for own damage makes 25,000 — exactly the limit, so no approval needed.
    await user.type(amount, '20000')
    expect(within(dialog).queryByText(/go to your supervisor/)).not.toBeInTheDocument()
    expect(within(dialog).getByText('Increase of £10,000.00')).toBeInTheDocument()

    await user.type(amount, '.01')
    expect(within(dialog).getByText(/above your authority of £25,000.00/)).toHaveTextContent('£25,000.01')
    await user.clear(amount)
    await user.type(amount, '25,000')
    await user.type(within(dialog).getByRole('textbox', { name: /Reason/ }), 'Engineer says total loss')
    await user.click(within(dialog).getByRole('button', { name: 'Send for approval' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(api.changes).toEqual([{ ifMatch: '"1"', body: { category: 'OwnDamage', newAmount: 25000, reason: 'Engineer says total loss' } }])
    expect(screen.getByText(/Sent to your supervisor for approval: Own damage to £25,000.00/)).toBeInTheDocument()
    expect(within(screen.getByRole('banner', { name: 'Claim summary' })).getByText(/Waiting on supervisor approval/)).toBeInTheDocument()
  })

  it('checks the amount and reason before calling the API', async () => {
    const user = userEvent.setup()
    const api = serveReserves()
    renderApp(`/claims/${CLAIM_ID}?tab=financials`)

    await user.click(await screen.findByRole('button', { name: 'Adjust Own damage reserve' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByRole('textbox', { name: /New reserve/ }), '1500')
    await user.click(within(dialog).getByRole('button', { name: 'Set reserve' }))

    expect(within(dialog).getByText('It cannot be lower than what has been paid (£2,000.00).')).toBeInTheDocument()
    expect(within(dialog).getByText('Give a reason for the reserve change.')).toBeInTheDocument()
    expect(api.changes).toHaveLength(0)
  })

  it('sets a reserve within authority at once', async () => {
    const user = userEvent.setup()
    const api = serveReserves()
    renderApp(`/claims/${CLAIM_ID}`)

    await user.click(await screen.findByRole('button', { name: 'Adjust reserve' }))
    const dialog = await screen.findByRole('dialog')
    expect(screen.getByRole('tab', { name: 'Financials', hidden: true }) /* behind the modal */).toHaveAttribute('aria-selected', 'true')
    await user.type(within(dialog).getByRole('textbox', { name: /New reserve/ }), '12000')
    await user.type(within(dialog).getByRole('textbox', { name: /Reason/ }), 'Repair estimate')
    await user.click(within(dialog).getByRole('button', { name: 'Set reserve' }))

    expect(await screen.findByText('Reserve updated.')).toBeInTheDocument()
    expect(api.changes[0]?.body).toEqual({ category: 'OwnDamage', newAmount: 12000, reason: 'Repair estimate' })
  })

  it('is read only when the API says reserves cannot change', async () => {
    serveReserves(claimWithReserves({ canEdit: false }), ledger({ canChange: false, blockedReason: 'Only the assigned adjuster can change this claim.', authorityLimit: null }))
    renderApp(`/claims/${CLAIM_ID}?tab=financials`)

    expect(await screen.findByText('Only the assigned adjuster can change this claim.')).toBeInTheDocument()
    expect(within(screen.getByRole('region', { name: 'Reserves by category' })).getByRole('button', { name: 'Adjust reserve' })).toBeDisabled()
    expect(screen.queryByRole('button', { name: /Adjust Own damage/ })).not.toBeInTheDocument()
  })
})

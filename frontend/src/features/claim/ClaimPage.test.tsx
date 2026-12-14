import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { queryKeys } from '@/api/queryKeys'
import type { ClaimDetail, Note, TimelinePage } from '@/api/types'
import { claimDetail, signIn } from '@/test/fixtures'
import { renderApp } from '@/test/render'
import { server } from '@/test/server'

const CLAIM_ID = 'c1a1m000-0000-0000-0000-000000000001'
const url = (path = '') => `/api/v1/claims/${CLAIM_ID}${path}`

/** A tiny in-memory claim server: versions, If-Match checks and a record of every transition request. */
function serveClaim(initial: ClaimDetail = claimDetail(), options: { notes?: Note[]; timeline?: TimelinePage } = {}) {
  const state = { claim: initial, notes: [...(options.notes ?? [])], transitions: [] as { ifMatch: string | null; body: unknown }[], timelineCalls: 0 }
  const etag = () => `"${state.claim.version}"`
  server.use(
    http.get(url(), () => HttpResponse.json(state.claim, { headers: { ETag: etag() } })),
    http.get(url('/notes'), () => HttpResponse.json(state.notes)),
    http.get(url('/reserves'), () =>
      HttpResponse.json({ categories: ['OwnDamage', 'Expenses'], canChange: true, blockedReason: null, authorityLimit: { amount: '25000.00', currency: 'GBP' }, entries: [] }),
    ),
    http.get(url('/timeline'), () => {
      state.timelineCalls += 1
      return HttpResponse.json(options.timeline ?? { items: [], nextCursor: null })
    }),
    http.post(url('/transitions'), async ({ request }) => {
      const body = (await request.json()) as { toStatus: ClaimDetail['status'] }
      const ifMatch = request.headers.get('If-Match')
      state.transitions.push({ ifMatch, body })
      if (ifMatch !== etag()) {
        return HttpResponse.json({ title: 'Precondition failed', status: 412, code: 'stale_version' }, { status: 412, headers: { 'Content-Type': 'application/problem+json' } })
      }
      state.claim = { ...state.claim, status: body.toStatus, version: state.claim.version + 1, allowedTransitions: [] }
      return HttpResponse.json(state.claim, { headers: { ETag: etag() } })
    }),
  )
  return {
    state,
    /** Someone else changes the claim on the server. */
    changeElsewhere(changes: Partial<ClaimDetail>) {
      state.claim = { ...state.claim, ...changes, version: state.claim.version + 1 }
    },
  }
}

describe('claim workspace', () => {
  beforeEach(() => signIn())

  it('shows the header, the overview and who has the next move', async () => {
    serveClaim(claimDetail({ pendingWith: 'Supervisor', financials: { ...claimDetail().financials, pendingChanges: [{ id: 'r1', category: 'OwnDamage', change: { amount: '20000.00', currency: 'GBP' }, requestedAmount: { amount: '25000.00', currency: 'GBP' }, reason: 'Total loss', requestedById: 'u1', requestedAt: new Date().toISOString() }] } }))
    renderApp(`/claims/${CLAIM_ID}`)

    expect(await screen.findByRole('heading', { name: 'CLM-GB-2026-00042' })).toBeInTheDocument()
    expect(screen.getByText(/Waiting on supervisor approval of 1 reserve change/)).toBeInTheDocument()
    const insured = screen.getByRole('region', { name: 'Insured item' })
    expect(within(insured).getByText('AB12 CDE')).toBeInTheDocument()
    expect(within(screen.getByRole('region', { name: 'Policy' })).getByText('£25,000.00', { selector: 'dd' })).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Parties' })).toHaveTextContent('Third party')
  })

  it('changes status with the ETag it was given and shows the result', async () => {
    const user = userEvent.setup()
    const api = serveClaim()
    renderApp(`/claims/${CLAIM_ID}`)

    await user.click(await screen.findByRole('button', { name: 'Change status' }))
    const dialog = screen.getByRole('dialog', { name: 'Change status' })
    expect(within(dialog).getByRole('radio', { name: /Start review/ })).toBeChecked()
    await user.click(within(dialog).getByRole('button', { name: 'Start review' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(api.state.transitions).toEqual([{ ifMatch: '"1"', body: { toStatus: 'InReview', reason: null } }])
    expect(await within(screen.getByRole('banner', { name: 'Claim summary' })).findByText('In review')).toBeInTheDocument()
  })

  it('asks for a reason when the change needs one, before calling the API', async () => {
    const user = userEvent.setup()
    const api = serveClaim()
    renderApp(`/claims/${CLAIM_ID}`)

    await user.click(await screen.findByRole('button', { name: 'Change status' }))
    const dialog = screen.getByRole('dialog')
    await user.click(within(dialog).getByRole('radio', { name: /Decline/ }))
    await user.click(within(dialog).getByRole('button', { name: 'Decline' }))

    expect(within(dialog).getByText('Give a reason for this change.')).toBeInTheDocument()
    expect(api.state.transitions).toHaveLength(0)

    await user.type(within(dialog).getByRole('textbox', { name: /Reason/ }), 'Not covered: racing')
    await user.click(within(dialog).getByRole('button', { name: 'Decline' }))

    await waitFor(() => expect(api.state.transitions).toHaveLength(1))
    expect(api.state.transitions[0]?.body).toEqual({ toStatus: 'Declined', reason: 'Not covered: racing' })
  })

  it('on a conflict keeps the input, reloads on request and succeeds with the new version', async () => {
    const user = userEvent.setup()
    const api = serveClaim()
    renderApp(`/claims/${CLAIM_ID}`)

    await user.click(await screen.findByRole('button', { name: 'Change status' }))
    const dialog = screen.getByRole('dialog')
    await user.type(within(dialog).getByRole('textbox', { name: /Reason/ }), 'Docs received')
    api.changeElsewhere({ priority: 'Urgent' })
    await user.click(within(dialog).getByRole('button', { name: 'Start review' }))

    expect(await within(dialog).findByText(/Someone else changed this claim/)).toBeInTheDocument()
    expect(within(dialog).getByRole('textbox', { name: /Reason/ })).toHaveValue('Docs received')
    expect(within(dialog).getByRole('button', { name: 'Start review' })).toBeDisabled()

    await user.click(within(dialog).getByRole('button', { name: 'Reload claim' }))
    await waitFor(() => expect(within(dialog).queryByText(/Someone else changed this claim/)).not.toBeInTheDocument())
    await user.click(within(dialog).getByRole('button', { name: 'Start review' }))

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(api.state.transitions.map((t) => t.ifMatch)).toEqual(['"1"', '"2"'])
    expect(api.state.claim.status).toBe('InReview')
  })

  it('does not let a background refresh quietly move the open dialog to a newer version', async () => {
    const user = userEvent.setup()
    const api = serveClaim()
    const { queryClient } = renderApp(`/claims/${CLAIM_ID}`)

    await user.click(await screen.findByRole('button', { name: 'Change status' }))
    api.changeElsewhere({ priority: 'Urgent' })
    await queryClient.refetchQueries({ queryKey: queryKeys.claim(CLAIM_ID), exact: true })
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Start review' }))

    expect(await screen.findByText(/Someone else changed this claim/)).toBeInTheDocument()
    expect(api.state.transitions.map((t) => t.ifMatch)).toEqual(['"1"'])
  })

  it('adds a note, shows it first and refreshes the activity', async () => {
    const user = userEvent.setup()
    const api = serveClaim(claimDetail(), {
      notes: [{ id: 'n0', claimId: CLAIM_ID, body: 'Older note', createdBy: { id: 'u2', displayName: 'Sam' }, createdAt: '2026-12-01T09:00:00Z' }],
    })
    let posted: unknown
    server.use(
      http.post(url('/notes'), async ({ request }) => {
        posted = await request.json()
        const note: Note = { id: 'n1', claimId: CLAIM_ID, body: 'Called the garage.', createdBy: { id: 'u1', displayName: 'Erika Ferry' }, createdAt: new Date().toISOString() }
        api.state.notes.unshift(note)
        return HttpResponse.json(note, { status: 201 })
      }),
    )
    renderApp(`/claims/${CLAIM_ID}?tab=activity`)
    await screen.findByRole('heading', { name: 'CLM-GB-2026-00042' })
    const timelineCallsBefore = api.state.timelineCalls

    await user.click(screen.getByRole('button', { name: 'Add note' }))
    const field = await screen.findByRole('textbox', { name: 'Add a note' })
    await waitFor(() => expect(field).toHaveFocus())
    await user.type(field, '  Called the garage.  ')
    await user.click(screen.getByRole('button', { name: 'Save note' }))

    const notes = await screen.findByRole('list', { name: 'Notes' })
    await waitFor(() => expect(within(notes).getAllByRole('listitem')[0]).toHaveTextContent('Called the garage.'))
    expect(within(notes).getAllByRole('listitem')[0]).toHaveTextContent('Erika Ferry')
    expect(posted).toEqual({ body: 'Called the garage.' })
    expect(field).toHaveValue('')

    // The note is on the timeline now, so the activity tab fetches again instead of showing its old copy.
    await user.click(screen.getByRole('tab', { name: 'Activity' }))
    await waitFor(() => expect(api.state.timelineCalls).toBe(timelineCallsBefore + 1))
  })

  it('shows activity with who, what, why and what changed, and pages back', async () => {
    const user = userEvent.setup()
    serveClaim(claimDetail(), {
      timeline: {
        items: [
          {
            id: 2,
            occurredAt: '2026-12-10T10:00:00Z',
            action: 'ClaimStatusChanged',
            summary: 'Status changed from Registered to In review',
            entityType: 'Claim',
            entityId: CLAIM_ID,
            actor: { id: 'u1', name: 'Erika Ferry', role: 'Adjuster' },
            reason: 'Docs received',
            before: { Status: 'Registered' },
            after: { Status: 'InReview' },
          },
        ],
        nextCursor: 'cursor-1',
      },
    })
    let olderRequested = false
    server.use(
      http.get(url('/timeline'), ({ request }) => {
        if (new URL(request.url).searchParams.get('cursor') !== 'cursor-1') return
        olderRequested = true
        return HttpResponse.json({
          items: [{ id: 1, occurredAt: '2026-12-09T10:00:00Z', action: 'ClaimRegistered', summary: 'Claim registered', entityType: 'Claim', entityId: CLAIM_ID, actor: { id: null, name: 'System', role: 'System' }, reason: null, before: null, after: null }],
          nextCursor: null,
        })
      }),
    )
    renderApp(`/claims/${CLAIM_ID}?tab=activity`)

    const activity = await screen.findByRole('list', { name: 'Activity' })
    expect(within(activity).getByText('Status changed from Registered to In review')).toBeInTheDocument()
    expect(within(activity).getByText(/Erika Ferry \(Adjuster\)/)).toBeInTheDocument()
    expect(within(activity).getByText('“Docs received”')).toBeInTheDocument()
    expect(within(activity).getByText('Registered → In review')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Show older activity' }))

    expect(await within(activity).findByText('Claim registered')).toBeInTheDocument()
    expect(olderRequested).toBe(true)
    expect(screen.queryByRole('button', { name: 'Show older activity' })).not.toBeInTheDocument()
  })

  it('is read only for a claim assigned to someone else', async () => {
    serveClaim(claimDetail({ canEdit: false, assignedAdjuster: { id: 'u9', displayName: 'Other Adjuster' } }))
    renderApp(`/claims/${CLAIM_ID}`)

    expect(await screen.findByText(/Read only — this claim is assigned to Other Adjuster/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Change status' })).toBeDisabled()
  })

  it('says when a claim cannot be found', async () => {
    server.use(http.get(url(), () => HttpResponse.json({ title: 'Not found' }, { status: 404 })))
    renderApp(`/claims/${CLAIM_ID}`)

    expect(await screen.findByText('Claim not found')).toBeInTheDocument()
  })

  it('goes back to the caseload as the user left it', async () => {
    serveClaim()
    renderApp({ pathname: `/claims/${CLAIM_ID}`, state: { caseloadSearch: '?view=All&sla=Breached' } })

    expect(await screen.findByRole('link', { name: 'Caseload' })).toHaveAttribute('href', '/claims?view=All&sla=Breached')
  })
})

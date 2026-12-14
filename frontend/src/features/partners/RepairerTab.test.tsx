import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import type { ClaimMessage, Repairer } from '@/api/types'
import { claimDetail, signIn } from '@/test/fixtures'
import { renderApp } from '@/test/render'
import { server } from '@/test/server'

const CLAIM_ID = 'c1a1m000-0000-0000-0000-000000000007'
const url = (path = '') => `/api/v1/claims/${CLAIM_ID}${path}`

const repairer = (overrides: Partial<Repairer> = {}): Repairer => ({
  id: 'r1',
  name: 'Kerbside Motors',
  specialism: 'Motor',
  marketCode: 'GB',
  email: 'kerbside@example.com',
  phone: null,
  rating: 4.6,
  ...overrides,
})

function message(overrides: Partial<ClaimMessage> = {}): ClaimMessage {
  return {
    id: 'm1',
    claimId: CLAIM_ID,
    direction: 'Outbound',
    subject: 'Estimate please',
    body: 'Please send your estimate.',
    status: 'Delivered',
    attemptCount: 1,
    maxAttempts: 5,
    lastError: null,
    createdBy: { id: 'u1', displayName: 'Erika Ferry' },
    recipient: 'Kerbside Motors',
    createdAt: '2026-12-12T10:00:00Z',
    deliveredAt: '2026-12-12T10:00:05Z',
    canRetry: false,
    attempts: [{ attemptNo: 1, attemptedAt: '2026-12-12T10:00:05Z', outcome: 'Success', error: null, providerMessageId: 'stub-1' }],
    ...overrides,
  }
}

const assigned = {
  id: 'a1',
  repairerId: 'r1',
  repairerName: 'Kerbside Motors',
  status: 'Assigned' as const,
  estimate: null,
  assignedAt: '2026-12-11T09:00:00Z',
}

/** Claim, repairers and messages in memory; each GET of the thread returns the next snapshot, then the last. */
function serve(options: { canEdit?: boolean; currentRepair?: typeof assigned | null; threads?: ClaimMessage[][] } = {}) {
  const state = {
    currentRepair: options.currentRepair === undefined ? assigned : options.currentRepair,
    threads: options.threads ?? [[message()]],
    threadReads: 0,
    sends: [] as { key: string | null; body: unknown }[],
    assigns: [] as unknown[],
    retries: [] as string[],
  }
  server.use(
    http.get(url(), () =>
      HttpResponse.json(claimDetail({ id: CLAIM_ID, canEdit: options.canEdit ?? true, currentRepair: state.currentRepair }), { headers: { ETag: '"1"' } }),
    ),
    http.get(url('/timeline'), () => HttpResponse.json({ items: [], nextCursor: null })),
    http.get(url('/messages'), () => {
      const thread = state.threads[Math.min(state.threadReads, state.threads.length - 1)]
      state.threadReads += 1
      return HttpResponse.json(thread)
    }),
    http.get('/api/v1/repairers', () => HttpResponse.json([repairer(), repairer({ id: 'r2', name: 'Bosco Body Repairs', specialism: 'Both', rating: 4.2 })])),
    http.post(url('/repair-assignments'), async ({ request }) => {
      const body = (await request.json()) as { repairerId: string }
      state.assigns.push(body)
      state.currentRepair = { ...assigned, id: 'a2', repairerId: body.repairerId, repairerName: 'Bosco Body Repairs' }
      return HttpResponse.json({}, { status: 201 })
    }),
    http.post(url('/messages'), async ({ request }) => {
      const body = await request.json()
      state.sends.push({ key: request.headers.get('Idempotency-Key'), body })
      const queued = message({ id: 'm2', subject: 'Photos', body: 'Can you send photos?', status: 'Queued', attemptCount: 0, deliveredAt: null, attempts: [] })
      state.threads = [[message(), queued]]
      return HttpResponse.json(queued, { status: 202 })
    }),
    http.post('/api/v1/messages/:id/retry', ({ params }) => {
      state.retries.push(String(params.id))
      const queued = message({ status: 'Queued', attemptCount: 0, canRetry: false, deliveredAt: null })
      state.threads = [[queued], [message({ attemptCount: 1 })]]
      state.threadReads = 0
      return HttpResponse.json(queued, { status: 202 })
    }),
  )
  return state
}

describe('repairer and messages', () => {
  beforeEach(() => signIn())

  it('shows the repairer and the thread with delivery status and attempts', async () => {
    const user = userEvent.setup()
    serve()
    renderApp(`/claims/${CLAIM_ID}?tab=repairer`)

    const repairerCard = await screen.findByRole('region', { name: 'Repairer' })
    expect(within(repairerCard).getByText('Kerbside Motors')).toBeInTheDocument()
    expect(within(repairerCard).getByText('Not received yet')).toBeInTheDocument()

    const item = await screen.findByRole('listitem', { name: 'Estimate please' })
    expect(within(item).getByText('Delivered')).toBeInTheDocument()
    await user.click(within(item).getByRole('button', { name: 'Delivery attempts (1)' }))
    expect(within(item).getByRole('table', { name: 'Delivery attempts for Estimate please' })).toHaveTextContent('Provider id stub-1')
  })

  it('assigns a different repairer from the market and line of business', async () => {
    const user = userEvent.setup()
    const api = serve()
    renderApp(`/claims/${CLAIM_ID}?tab=repairer`)

    await user.click(await screen.findByRole('button', { name: 'Change repairer' }))
    const dialog = screen.getByRole('dialog', { name: 'Change repairer' })
    expect(within(dialog).getByRole('radio', { name: 'Kerbside Motors' })).toBeDisabled()
    await user.click(within(dialog).getByRole('radio', { name: 'Bosco Body Repairs' }))
    await user.click(within(dialog).getByRole('button', { name: 'Assign Bosco Body Repairs' }))

    expect(await screen.findByText('Bosco Body Repairs is now the repairer on this claim.')).toBeInTheDocument()
    expect(api.assigns).toEqual([{ repairerId: 'r2' }])
    expect(await within(screen.getByRole('region', { name: 'Repairer' })).findByText('Bosco Body Repairs')).toBeInTheDocument()
  })

  it('sends a message with an idempotency key and follows it until delivered', async () => {
    const user = userEvent.setup()
    const api = serve()
    renderApp(`/claims/${CLAIM_ID}?tab=repairer`)

    await user.type(await screen.findByRole('textbox', { name: 'Subject' }), 'Photos')
    await user.type(screen.getByRole('textbox', { name: /Message to Kerbside Motors/ }), 'Can you send photos?')
    await user.click(screen.getByRole('button', { name: 'Send' }))

    const queued = await screen.findByRole('listitem', { name: 'Photos' })
    expect(within(queued).getByText('Queued')).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Updating delivery status')
    expect(api.sends).toEqual([{ key: expect.stringMatching(/.{8,}/), body: { subject: 'Photos', body: 'Can you send photos?' } }])
    expect(screen.getByRole('textbox', { name: 'Subject' })).toHaveValue('')
  })

  it('polls while a message is in flight and stops once it is settled', async () => {
    const sending = message({ status: 'Sending', attemptCount: 1, deliveredAt: null, attempts: [{ attemptNo: 1, attemptedAt: '2026-12-12T10:00:05Z', outcome: 'TransientFailure', error: 'timeout', providerMessageId: null }] })
    const api = serve({ threads: [[sending], [message({ attemptCount: 2 })]] })
    renderApp(`/claims/${CLAIM_ID}?tab=repairer`)

    const item = await screen.findByRole('listitem', { name: 'Estimate please' })
    expect(item).toHaveTextContent('Attempt 1 of 5 failed, retrying')
    await waitFor(() => expect(within(screen.getByRole('listitem', { name: 'Estimate please' })).getByText('Delivered')).toBeInTheDocument(), { timeout: 5_000 })
    const reads = api.threadReads
    await new Promise((resolve) => setTimeout(resolve, 3_500))
    expect(api.threadReads).toBe(reads)
  }, 15_000)

  it('retries a failed message', async () => {
    const user = userEvent.setup()
    const failed = message({ status: 'Failed', attemptCount: 5, lastError: 'Stub provider: simulated timeout', canRetry: true, deliveredAt: null })
    const api = serve({ threads: [[failed]] })
    renderApp(`/claims/${CLAIM_ID}?tab=repairer`)

    const item = await screen.findByRole('listitem', { name: 'Estimate please' })
    expect(item).toHaveTextContent('Not delivered after 5 attempts')
    await user.click(within(item).getByRole('button', { name: 'Retry' }))

    expect(api.retries).toEqual(['m1'])
    expect(await within(screen.getByRole('listitem', { name: 'Estimate please' })).findByText('Queued')).toBeInTheDocument()
  })

  it('is read only for anyone but the assigned adjuster', async () => {
    serve({ canEdit: false })
    renderApp(`/claims/${CLAIM_ID}?tab=repairer`)

    expect(await screen.findByText(/the assigned adjuster, can message the repairer/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Change repairer' })).not.toBeInTheDocument()
    expect(screen.queryByRole('textbox', { name: 'Subject' })).not.toBeInTheDocument()
  })
})

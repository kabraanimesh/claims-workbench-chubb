import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { caseloadPage, claim, signIn } from '@/test/fixtures'
import { renderApp } from '@/test/render'
import { server } from '@/test/server'

/** Records every caseload request's query string, answering with the given page. */
function serveCaseload(respond: (query: URLSearchParams) => ReturnType<typeof caseloadPage>) {
  const queries: URLSearchParams[] = []
  server.use(
    http.get('/api/v1/claims', ({ request }) => {
      const query = new URL(request.url).searchParams
      queries.push(query)
      return HttpResponse.json(respond(query))
    }),
  )
  return queries
}

describe('caseload', () => {
  beforeEach(() => signIn())

  it('shows my claims with status, SLA and money in the claim currency', async () => {
    serveCaseload(() =>
      caseloadPage([
        claim({ claimNumber: 'CLM-GB-2026-00001', status: 'AwaitingInfo', slaState: 'Breached', slaDueAt: new Date(Date.now() - 2 * 86_400_000).toISOString(), outstanding: { amount: '18250.50', currency: 'GBP' } }),
        claim({ claimNumber: 'CLM-GB-2026-00002', priority: 'Urgent', hasPendingReserve: true }),
      ]),
    )
    renderApp('/claims')

    const first = (await screen.findByText('CLM-GB-2026-00001')).closest('[role="row"]') as HTMLElement
    expect(within(first).getByText('Awaiting info')).toBeInTheDocument()
    expect(within(first).getByText('2 d overdue')).toBeInTheDocument()
    expect(within(first).getByText('£18,250.50')).toBeInTheDocument()

    const second = screen.getByText('CLM-GB-2026-00002').closest('[role="row"]') as HTMLElement
    expect(within(second).getByText('Urgent')).toBeInTheDocument()
    expect(within(second).getByRole('img', { name: 'Reserve change awaiting supervisor approval' })).toBeInTheDocument()
  })

  it('switches views from the tabs, with counts, and keeps the view in the URL', async () => {
    const user = userEvent.setup()
    const queries = serveCaseload(() => caseloadPage([claim()]))
    const { router } = renderApp('/claims')

    const waitingTab = await screen.findByRole('tab', { name: /Waiting on others/ })
    expect(await within(waitingTab).findByText('7')).toBeInTheDocument()
    expect(queries[0]?.get('View')).toBe('MyActions')

    await user.click(waitingTab)

    await waitFor(() => expect(queries.at(-1)?.get('View')).toBe('WaitingOnOthers'))
    expect(router.state.location.search).toBe('?view=WaitingOnOthers')
    expect(waitingTab).toHaveAttribute('aria-selected', 'true')
  })

  it('restores filters from a shared URL and sends them to the API', async () => {
    const queries = serveCaseload(() => caseloadPage([claim()]))
    renderApp('/claims?view=All&status=InReview&sla=Breached&q=smith&sort=Outstanding&dir=Desc&page=2')

    // The grid shows (loading) before the request goes out, so wait for the request itself.
    await waitFor(() => expect(queries).toHaveLength(1))
    const query = queries[0]
    expect(query?.get('View')).toBe('All')
    expect(query?.getAll('Status')).toEqual(['InReview'])
    expect(query?.get('Sla')).toBe('Breached')
    expect(query?.get('Q')).toBe('smith')
    expect(query?.get('SortBy')).toBe('Outstanding')
    expect(query?.get('SortDirection')).toBe('Desc')
    expect(query?.get('Page')).toBe('2')
    expect(screen.getByRole('textbox', { name: 'Search claims' })).toHaveValue('smith')
  })

  it('searches after typing pauses and starts again from page 1', async () => {
    const user = userEvent.setup()
    const queries = serveCaseload(() => caseloadPage([claim()]))
    const { router } = renderApp('/claims?page=3')

    await user.type(await screen.findByRole('textbox', { name: 'Search claims' }), 'AB12')

    await waitFor(() => expect(queries.at(-1)?.get('Q')).toBe('AB12'))
    expect(queries.filter((query) => query.has('Q'))).toHaveLength(1)
    expect(queries.at(-1)?.get('Page')).toBe('1')
    expect(router.state.location.search).toBe('?q=AB12')
  })

  it('opens a claim when its row is clicked', async () => {
    const user = userEvent.setup()
    serveCaseload(() => caseloadPage([claim({ id: '11111111-2222-3333-4444-555555555555', claimNumber: 'CLM-GB-2026-00042', policyholderName: 'Jane Smith' })]))
    const { router } = renderApp('/claims')

    // Anywhere on the row, not just the claim number link.
    await user.click(await screen.findByText('Jane Smith'))

    // The claim screen is lazy-loaded, so the navigation completes once its module arrives.
    await waitFor(() => expect(router.state.location.pathname).toBe('/claims/11111111-2222-3333-4444-555555555555'))
  })

  it('says when filters match nothing and clears them in one click', async () => {
    const user = userEvent.setup()
    const queries = serveCaseload((query) => (query.has('Sla') ? caseloadPage([], { totalCount: 0 }) : caseloadPage([claim()])))
    renderApp('/claims?sla=Breached')

    expect(await screen.findByText('No claims match these filters')).toBeInTheDocument()
    await user.click(screen.getAllByRole('button', { name: 'Clear filters' }).at(-1) as HTMLElement)

    expect(await screen.findByRole('grid')).toBeInTheDocument()
    expect(queries.at(-1)?.has('Sla')).toBe(false)
  })

  it('shows an empty view without suggesting filters', async () => {
    serveCaseload(() => caseloadPage([], { totalCount: 0 }))
    renderApp('/claims')

    expect(await screen.findByText('Nothing needs your action')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
  })

  it('shows the error with its reference and recovers on retry', async () => {
    const user = userEvent.setup()
    let fail = true
    server.use(
      http.get('/api/v1/claims', () =>
        fail
          ? HttpResponse.json({ title: 'Server error', correlationId: 'abc-123' }, { status: 503 })
          : HttpResponse.json(caseloadPage([claim({ claimNumber: 'CLM-GB-2026-00077' })])),
      ),
    )
    renderApp('/claims')

    expect(await screen.findByText('Could not load your caseload')).toBeInTheDocument()
    expect(screen.getByText('Reference: abc-123')).toBeInTheDocument()

    fail = false
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('CLM-GB-2026-00077')).toBeInTheDocument()
  })
})

describe('caseload accessibility', () => {
  beforeEach(() => signIn())

  it('keeps cell text as the accessible name; tooltips only describe it', async () => {
    serveCaseload(() =>
      caseloadPage([
        claim({ policyholderName: 'Jane Smith', insuredItem: '2014 Volkswagen Golf', slaState: 'Breached', slaDueAt: new Date(Date.now() - 2 * 86_400_000).toISOString() }),
      ]),
    )
    renderApp('/claims')

    const row = (await screen.findByText('Jane Smith')).closest('[role="row"]') as HTMLElement
    const name = within(row).getByText('Jane Smith')
    expect(name).not.toHaveAttribute('aria-label')
    expect(name).toHaveAccessibleDescription('2014 Volkswagen Golf')
    expect(within(row).getByText('2 d overdue').closest('.MuiChip-root')).toHaveAccessibleDescription(/^Next action due /)
  })
})

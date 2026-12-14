import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import type { ClaimDocument, DocumentCategory } from '@/api/types'
import { claimDetail, signIn } from '@/test/fixtures'
import { renderApp } from '@/test/render'
import { server } from '@/test/server'

const CLAIM_ID = 'c1a1m000-0000-0000-0000-000000000006'
const url = (path = '') => `/api/v1/claims/${CLAIM_ID}${path}`

function doc(overrides: Partial<ClaimDocument> = {}): ClaimDocument {
  return {
    id: 'd1',
    claimId: CLAIM_ID,
    category: 'Estimate',
    fileName: 'garage estimate.pdf',
    contentType: 'application/pdf',
    sizeBytes: 245_760,
    sha256: 'ab'.repeat(32),
    status: 'Available',
    canPreview: true,
    uploadedBy: { id: 'u1', displayName: 'Erika Ferry' },
    uploadedAt: '2026-12-12T10:00:00Z',
    ...overrides,
  }
}

/** Documents API in memory: list with category filter, uploads keyed by Idempotency-Key, links. */
function serveDocuments(options: { canEdit?: boolean; failUploads?: number } = {}) {
  const state = {
    documents: [doc()],
    uploads: [] as { key: string | null; category: string; fileName: string }[],
    listCategories: [] as (string | null)[],
    failUploads: options.failUploads ?? 0,
  }
  server.use(
    http.get(url(), () => HttpResponse.json(claimDetail({ id: CLAIM_ID, canEdit: options.canEdit ?? true }), { headers: { ETag: '"1"' } })),
    http.get(url('/notes'), () => HttpResponse.json([])),
    http.get(url('/reserves'), () => HttpResponse.json({ categories: [], canChange: false, blockedReason: null, authorityLimit: null, entries: [] })),
    http.get(url('/timeline'), () => HttpResponse.json({ items: [], nextCursor: null })),
    http.get(url('/documents'), ({ request }) => {
      const category = new URL(request.url).searchParams.get('category')
      state.listCategories.push(category)
      return HttpResponse.json(category ? state.documents.filter((d) => d.category === category) : state.documents)
    }),
    http.post(url('/documents'), async ({ request }) => {
      // Read the multipart body as text: Node's FormData parser rejects jsdom's File objects.
      const body = await request.text()
      const fileName = /name="file"; filename="([^"]+)"/.exec(body)?.[1] ?? ''
      const category = /name="category"\r\n\r\n(\w+)/.exec(body)?.[1] ?? ''
      const key = request.headers.get('Idempotency-Key')
      state.uploads.push({ key, category, fileName })
      if (state.failUploads > 0) {
        state.failUploads -= 1
        return HttpResponse.json({ title: 'Server error', status: 500 }, { status: 500, headers: { 'Content-Type': 'application/problem+json' } })
      }
      const created = doc({ id: `d${state.documents.length + 1}`, fileName, category: category as DocumentCategory, contentType: 'image/jpeg', sizeBytes: 7 })
      state.documents = [created, ...state.documents]
      return HttpResponse.json(created, { status: 201 })
    }),
    http.get('/api/v1/documents/:id/link', ({ request, params }) =>
      HttpResponse.json({ url: `https://storage.test/${String(params.id)}?inline=${new URL(request.url).searchParams.get('inline')}`, expiresAt: '2026-12-14T10:05:00Z' }),
    ),
  )
  return state
}

const jpeg = (name = 'bumper.jpg') => new File([new Uint8Array([0xff, 0xd8, 0xff, 0xe0, 1, 2, 3])], name, { type: 'image/jpeg' })

describe('documents', () => {
  beforeEach(() => signIn())

  it('lists the documents and filters by category', async () => {
    const user = userEvent.setup()
    const api = serveDocuments()
    renderApp(`/claims/${CLAIM_ID}?tab=documents`)

    const table = await screen.findByRole('table', { name: 'Claim documents, newest first' })
    const row = within(table).getByRole('row', { name: /garage estimate.pdf/ })
    expect(row).toHaveTextContent('Estimate')
    expect(row).toHaveTextContent('240 KB')
    expect(row).toHaveTextContent('Erika Ferry')

    await user.click(screen.getByRole('button', { name: 'Photo' }))
    expect(await screen.findByText('No photo documents')).toBeInTheDocument()
    expect(api.listCategories).toEqual([null, 'Photo'])
  })

  it('uploads chosen files with a key and the chosen category, then lists them', async () => {
    const user = userEvent.setup()
    const api = serveDocuments()
    renderApp(`/claims/${CLAIM_ID}?tab=documents`)

    await screen.findByRole('table', { name: 'Claim documents, newest first' })
    await user.upload(screen.getByLabelText('Files to upload'), jpeg())

    const uploads = screen.getByRole('list', { name: 'Uploads' })
    expect(await within(uploads).findByText('Uploaded')).toBeInTheDocument()
    expect(api.uploads).toEqual([{ key: expect.stringMatching(/.{8,}/), category: 'Photo', fileName: 'bumper.jpg' }])
    const table = screen.getByRole('table', { name: 'Claim documents, newest first' })
    expect(await within(table).findByRole('row', { name: /bumper.jpg/ })).toHaveTextContent('Photo')
  })

  it('refuses files the API would refuse, before uploading', async () => {
    const api = serveDocuments()
    renderApp(`/claims/${CLAIM_ID}?tab=documents`)

    const zone = await screen.findByTestId('drop-zone')
    fireEvent.drop(zone, { dataTransfer: { files: [new File(['MZ'], 'setup.exe')] } })

    expect(await within(screen.getByRole('list', { name: 'Uploads' })).findByRole('alert')).toHaveTextContent("That file type isn't accepted")
    expect(screen.queryByRole('button', { name: 'Retry' })).not.toBeInTheDocument()
    expect(api.uploads).toHaveLength(0)
  })

  it('retries a failed upload with the same idempotency key', async () => {
    const user = userEvent.setup()
    const api = serveDocuments({ failUploads: 1 })
    renderApp(`/claims/${CLAIM_ID}?tab=documents`)

    await screen.findByRole('table', { name: 'Claim documents, newest first' })
    await user.upload(screen.getByLabelText('Files to upload'), jpeg('kerb.jpg'))
    await user.click(await screen.findByRole('button', { name: 'Retry' }))

    expect(await within(screen.getByRole('list', { name: 'Uploads' })).findByText('Uploaded')).toBeInTheDocument()
    expect(api.uploads).toHaveLength(2)
    expect(api.uploads[1]?.key).toBe(api.uploads[0]?.key)
  })

  it('previews a PDF from a short-lived inline link', async () => {
    const user = userEvent.setup()
    serveDocuments()
    renderApp(`/claims/${CLAIM_ID}?tab=documents`)

    await user.click(await screen.findByRole('button', { name: 'garage estimate.pdf' }))

    const dialog = screen.getByRole('dialog', { name: 'garage estimate.pdf' })
    await waitFor(() => expect(within(dialog).getByTitle('garage estimate.pdf')).toHaveAttribute('src', 'https://storage.test/d1?inline=true'))
  })

  it('is read only for anyone but the assigned adjuster', async () => {
    serveDocuments({ canEdit: false })
    renderApp(`/claims/${CLAIM_ID}?tab=documents`)

    expect(await screen.findByText(/the assigned adjuster, can upload documents/)).toBeInTheDocument()
    expect(screen.queryByLabelText('Files to upload')).not.toBeInTheDocument()
    expect(await screen.findByRole('button', { name: 'Download garage estimate.pdf' })).toBeEnabled()
  })
})

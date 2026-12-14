import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterAll, afterEach, beforeAll } from 'vitest'
import { session } from '@/auth/session'
import { server } from '@/test/server'

// Screens are lazy-loaded routes. Load them once up front, so the cold transform of the data grid (seconds on
// a busy machine) is paid here rather than inside a findBy timeout. The first grid render is still slow when
// every test file runs in parallel, so waits are generous: a passing test never waits for the limit.
configure({ asyncUtilTimeout: 10_000 })

// jsdom has no layout, so no scrolling either.
Element.prototype.scrollIntoView = () => {}

beforeAll(async () => {
  server.listen({ onUnhandledFrame: 'error' })
  await Promise.all([import('@/features/caseload/CaseloadPage'), import('@/features/claim/ClaimPage')])
}, 60_000)

afterEach(() => {
  cleanup()
  server.resetHandlers()
  session.reset()
})

afterAll(() => server.close())

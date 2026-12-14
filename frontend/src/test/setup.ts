import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterAll, afterEach, beforeAll } from 'vitest'
import { session } from '@/auth/session'
import { server } from '@/test/server'

// Screens are lazy-loaded routes. Load them once up front, so the cold transform of the data grid (seconds on
// a busy machine) is paid here rather than inside a findBy timeout.
configure({ asyncUtilTimeout: 3_000 })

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

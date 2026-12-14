import '@testing-library/jest-dom/vitest'
import { cleanup, configure } from '@testing-library/react'
import { afterAll, afterEach, beforeAll } from 'vitest'
import { session } from '@/auth/session'
import { server } from '@/test/server'

// Screens are lazy-loaded; the first import of the data grid in a test file can take a few seconds.
configure({ asyncUtilTimeout: 5_000 })

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }))

afterEach(() => {
  cleanup()
  server.resetHandlers()
  session.reset()
})

afterAll(() => server.close())

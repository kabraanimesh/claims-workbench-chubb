import { setupServer } from 'msw/node'

// Component tests talk to a mocked API at the network layer, so the real client (headers, problem details,
// 401 handling) is exercised. Each test registers the handlers it needs with server.use(...).
export const server = setupServer()

import { http, HttpResponse } from 'msw'
import { ApiError, apiGet, apiRequest } from '@/api/client'
import { session } from '@/auth/session'
import { signIn } from '@/test/fixtures'
import { server } from '@/test/server'

describe('api client', () => {
  it('sends the bearer token and If-Match, and returns the ETag', async () => {
    signIn()
    let seen: Headers | undefined
    server.use(
      http.post('/api/v1/claims/abc/transitions', ({ request }) => {
        seen = request.headers
        return HttpResponse.json({ ok: true }, { headers: { ETag: '"4"' } })
      }),
    )

    const result = await apiRequest('/claims/abc/transitions', { method: 'POST', body: { toStatus: 'InReview' }, ifMatch: '"3"' })

    expect(seen?.get('Authorization')).toBe('Bearer test-token')
    expect(seen?.get('If-Match')).toBe('"3"')
    expect(result.etag).toBe('"4"')
  })

  it('turns problem details into an ApiError with code, field errors and correlation id', async () => {
    signIn()
    server.use(
      http.get('/api/v1/claims', () =>
        HttpResponse.json(
          {
            title: 'One or more validation errors occurred.',
            status: 400,
            code: 'validation',
            errors: { PageSize: ['Page size must be between 1 and 100.'] },
            correlationId: 'corr-123',
          },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    )

    const error = await apiGet('/claims').catch((caught: unknown) => caught)

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({
      status: 400,
      code: 'validation',
      correlationId: 'corr-123',
      fieldErrors: { PageSize: ['Page size must be between 1 and 100.'] },
      isTransient: false,
    })
  })

  it('ends the session when the server rejects the token', async () => {
    signIn()
    server.use(http.get('/api/v1/me', () => new HttpResponse(null, { status: 401 })))

    await expect(apiGet('/me')).rejects.toMatchObject({ status: 401 })

    expect(session.get()).toBeNull()
    expect(session.lastEndReason()).toBe('expired')
  })

  it('hides server internals behind a friendly message on 5xx and marks it transient', async () => {
    signIn()
    server.use(http.get('/api/v1/me', () => HttpResponse.json({ detail: 'NullReferenceException at ...' }, { status: 500 })))

    await expect(apiGet('/me')).rejects.toMatchObject({
      message: 'Something went wrong on our side. Try again in a moment.',
      isTransient: true,
    })
  })

  it('reports an unreachable server as status 0', async () => {
    server.use(http.get('/api/v1/me', () => HttpResponse.error()))

    await expect(apiGet('/me')).rejects.toMatchObject({ status: 0, isTransient: true })
  })
})

import { session } from '@/auth/session'

const BASE_PATH = '/api/v1'

export type FieldErrors = Record<string, string[]>

/** A failed API call, parsed from RFC 9457 problem details where the server sent them. */
export class ApiError extends Error {
  readonly status: number
  readonly code: string | undefined
  readonly fieldErrors: FieldErrors
  readonly correlationId: string | undefined

  constructor(status: number, message: string, options: { code?: string; fieldErrors?: FieldErrors; correlationId?: string } = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = options.code
    this.fieldErrors = options.fieldErrors ?? {}
    this.correlationId = options.correlationId
  }

  /** Network failures and 5xx are worth retrying; 4xx answers won't change. */
  get isTransient(): boolean {
    return this.status === 0 || this.status >= 500
  }
}

export interface ApiResult<T> {
  data: T
  etag: string | null
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  /** The ETag of the version being changed (optimistic concurrency). */
  ifMatch?: string
  signal?: AbortSignal
  /** Don't send the token, and don't treat 401 as an expired session (e.g. login). */
  anonymous?: boolean
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<ApiResult<T>> {
  const token = options.anonymous ? null : session.getToken()
  const headers = new Headers({ Accept: 'application/json' })
  if (token) headers.set('Authorization', `Bearer ${token}`)
  if (options.body !== undefined) headers.set('Content-Type', 'application/json')
  if (options.ifMatch) headers.set('If-Match', options.ifMatch)

  let response: Response
  try {
    response = await fetch(new URL(BASE_PATH + path, window.location.origin), {
      method: options.method ?? 'GET',
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: options.signal,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, 'Cannot reach the server. Check your connection and try again.')
  }

  if (!response.ok) {
    const error = await toApiError(response)
    // A rejected token means the session is over: drop it so the app returns to the login page.
    if (response.status === 401 && token) session.end('expired')
    throw error
  }

  const data = response.status === 204 ? undefined : await response.json()
  return { data: data as T, etag: response.headers.get('ETag') }
}

export async function apiGet<T>(path: string, signal?: AbortSignal): Promise<T> {
  return (await apiRequest<T>(path, { signal })).data
}

interface ProblemDetails {
  title?: string
  detail?: string
  code?: string
  errors?: FieldErrors
  correlationId?: string
}

async function toApiError(response: Response): Promise<ApiError> {
  let problem: ProblemDetails = {}
  if (response.headers.get('Content-Type')?.includes('json')) {
    try {
      problem = (await response.json()) as ProblemDetails
    } catch {
      // Not JSON after all: fall back to the status text below.
    }
  }
  const message =
    response.status === 429
      ? 'Too many attempts. Wait a minute and try again.'
      : response.status >= 500
        ? 'Something went wrong on our side. Try again in a moment.'
        : (problem.detail ?? problem.title ?? (response.statusText || `Request failed (${response.status})`))

  return new ApiError(response.status, message, {
    code: problem.code,
    fieldErrors: problem.errors,
    correlationId: problem.correlationId ?? response.headers.get('X-Correlation-Id') ?? undefined,
  })
}

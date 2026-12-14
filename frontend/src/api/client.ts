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
  /** Extra request headers, e.g. Idempotency-Key. */
  headers?: Record<string, string>
  /** Don't send the token, and don't treat 401 as an expired session (e.g. login). */
  anonymous?: boolean
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<ApiResult<T>> {
  const token = options.anonymous ? null : session.getToken()
  const headers = new Headers({ Accept: 'application/json' })
  if (token) headers.set('Authorization', `Bearer ${token}`)
  if (options.body !== undefined) headers.set('Content-Type', 'application/json')
  if (options.ifMatch) headers.set('If-Match', options.ifMatch)
  for (const [name, value] of Object.entries(options.headers ?? {})) headers.set(name, value)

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
  return problemToError(response.status, response.statusText, response.headers.get('Content-Type'), await response.text(), response.headers.get('X-Correlation-Id'))
}

function problemToError(status: number, statusText: string, contentType: string | null, body: string, correlationId: string | null): ApiError {
  let problem: ProblemDetails = {}
  if (contentType?.includes('json')) {
    try {
      problem = JSON.parse(body) as ProblemDetails
    } catch {
      // Not JSON after all: fall back to the status text below.
    }
  }
  const message =
    status === 429
      ? 'Too many attempts. Wait a minute and try again.'
      : status === 413
        ? 'The file is too large to upload.'
        : status >= 500
          ? 'Something went wrong on our side. Try again in a moment.'
          : (problem.detail ?? problem.title ?? (statusText || `Request failed (${status})`))

  return new ApiError(status, message, {
    code: problem.code,
    fieldErrors: problem.errors,
    correlationId: problem.correlationId ?? correlationId ?? undefined,
  })
}

interface UploadOptions {
  /** Sent as Idempotency-Key: reuse it when retrying the same file so the server stores it once. */
  idempotencyKey: string
  onProgress?: (fraction: number) => void
  signal?: AbortSignal
}

/**
 * Multipart POST with upload progress, which fetch can't report. Same auth, errors and session handling as
 * apiRequest; resolves with the parsed body and the HTTP status (201 new, 200 an idempotent replay).
 */
export function apiUpload<T>(path: string, form: FormData, options: UploadOptions): Promise<{ data: T; status: number }> {
  return new Promise((resolve, reject) => {
    const token = session.getToken()
    const xhr = new XMLHttpRequest()
    xhr.open('POST', new URL(BASE_PATH + path, window.location.origin))
    xhr.setRequestHeader('Accept', 'application/json')
    xhr.setRequestHeader('Idempotency-Key', options.idempotencyKey)
    if (token) xhr.setRequestHeader('Authorization', `Bearer ${token}`)

    xhr.upload.onprogress = (event) => {
      if (event.lengthComputable) options.onProgress?.(event.loaded / event.total)
    }
    xhr.onload = () => {
      if (xhr.status >= 200 && xhr.status < 300) {
        options.onProgress?.(1)
        resolve({ data: JSON.parse(xhr.responseText) as T, status: xhr.status })
        return
      }
      if (xhr.status === 401 && token) session.end('expired')
      reject(problemToError(xhr.status, xhr.statusText, xhr.getResponseHeader('Content-Type'), xhr.responseText, xhr.getResponseHeader('X-Correlation-Id')))
    }
    xhr.onerror = () => reject(new ApiError(0, 'Cannot reach the server. Check your connection and try again.'))
    xhr.onabort = () => reject(new DOMException('Upload cancelled', 'AbortError'))
    options.signal?.addEventListener('abort', () => xhr.abort(), { once: true })
    xhr.send(form)
  })
}

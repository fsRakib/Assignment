import { API_URL } from '../config'

/** An error whose message is already written for the person using the app. */
export class ApiError extends Error {
  readonly status: number
  /** Stable identifier from the server (e.g. `due_exceeded`). Branch on this, never on the message. */
  readonly code: string | undefined
  constructor(status: number, message: string, code?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
  }
}

const NETWORK_MESSAGE =
  "Can't reach the server. Check that the backend is running and your connection is working, then try again."

function fallbackMessage(status: number): string {
  if (status === 404) return 'That record was not found.'
  if (status === 409) return 'This conflicts with something that already exists.'
  if (status === 422) return 'The server could not accept this request.'
  if (status >= 500) return 'Something went wrong on the server. Please try again.'
  return 'The request was not valid. Please check what you entered.'
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PATCH'
  body?: unknown
  headers?: Record<string, string>
  signal?: AbortSignal
}

export async function request<T>(path: string, opts: RequestOptions = {}): Promise<T> {
  let res: Response
  try {
    res = await fetch(`${API_URL}${path}`, {
      method: opts.method ?? 'GET',
      headers: {
        ...(opts.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...opts.headers,
      },
      body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
      signal: opts.signal,
    })
  } catch (e) {
    if (e instanceof DOMException && e.name === 'AbortError') throw e
    throw new ApiError(0, NETWORK_MESSAGE)
  }

  if (!res.ok) {
    let detail: string | undefined
    let code: string | undefined
    try {
      const problem = await res.json()
      detail = problem.detail ?? problem.title
      code = problem.code
    } catch {
      /* body was not JSON; use the fallback */
    }
    throw new ApiError(res.status, detail ?? fallbackMessage(res.status), code)
  }
  return (await res.json()) as T
}

/** Turns anything thrown into text safe to show a user. */
export function errorMessage(e: unknown): string {
  if (e instanceof ApiError) return e.message
  return 'Something unexpected happened. Please try again.'
}

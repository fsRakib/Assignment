import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, errorMessage, request } from './client'

function mockFetch(impl: () => Promise<Response> | Response) {
  vi.stubGlobal('fetch', vi.fn(async () => impl()))
}
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

afterEach(() => vi.unstubAllGlobals())

describe('request', () => {
  it('returns the parsed body on success', async () => {
    mockFetch(() => json({ id: 1 }))
    expect(await request('/x')).toEqual({ id: 1 })
  })

  it('turns a problem response into an ApiError with the server message and stable code', async () => {
    mockFetch(() => json({ status: 422, detail: 'Amount ৳500 is more than the due ৳100.', code: 'due_exceeded' }, 422))
    const err = (await request('/x', { method: 'POST', body: {} }).catch(e => e)) as ApiError
    expect(err).toBeInstanceOf(ApiError)
    expect(err.status).toBe(422)
    expect(err.code).toBe('due_exceeded')
    expect(err.message).toBe('Amount ৳500 is more than the due ৳100.')
  })

  it('explains a network failure in plain language instead of leaking the browser error', async () => {
    mockFetch(() => { throw new TypeError('Failed to fetch') })
    const err = (await request('/x').catch(e => e)) as ApiError
    expect(err).toBeInstanceOf(ApiError)
    expect(err.status).toBe(0)
    expect(err.message).toMatch(/can't reach the server/i)
  })

  it('falls back to a friendly message when the error body is not JSON', async () => {
    mockFetch(() => new Response('<html>Bad gateway</html>', { status: 502 }))
    const err = (await request('/x').catch(e => e)) as ApiError
    expect(err.message).toMatch(/went wrong on the server/i)
    expect(err.message).not.toMatch(/html/i)
  })

  it('sends the Idempotency-Key header and a JSON body', async () => {
    mockFetch(() => json({}))
    await request('/pay', { method: 'POST', body: { amount: 5 }, headers: { 'Idempotency-Key': 'k1' } })
    const [, init] = (fetch as unknown as ReturnType<typeof vi.fn>).mock.calls[0]
    expect(init.headers['Idempotency-Key']).toBe('k1')
    expect(init.headers['Content-Type']).toBe('application/json')
    expect(init.body).toBe('{"amount":5}')
  })
})

describe('errorMessage', () => {
  it('shows ApiError text and hides anything unexpected', () => {
    expect(errorMessage(new ApiError(409, 'Already reversed.'))).toBe('Already reversed.')
    expect(errorMessage(new Error('TypeError: x is undefined'))).toBe('Something unexpected happened. Please try again.')
  })
})

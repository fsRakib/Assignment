import { describe, expect, it } from 'vitest'
import { dhakaDateTime, parseWholeTaka, plainDate, taka } from './format'

describe('taka', () => {
  it('uses South Asian digit grouping', () => {
    expect(taka(0)).toBe('৳0')
    expect(taka(999)).toBe('৳999')
    expect(taka(1234567)).toBe('৳12,34,567')
    expect(taka(-200)).toBe('−৳200')
  })
})

describe('parseWholeTaka', () => {
  it.each([['500', 500], [' 1,200 ', 1200], ['0', 0]])('accepts %j', (text, expected) =>
    expect(parseWholeTaka(text)).toBe(expected))
  it.each(['', '12.5', '-3', 'abc', '1e3'])('rejects %j', text => expect(parseWholeTaka(text)).toBeNull())
})

describe('Bangladesh time', () => {
  it('shows an instant in Asia/Dhaka whatever the computer timezone is', () => {
    // 18:30 UTC on the 1st is 00:30 on the 2nd in Dhaka (UTC+6).
    expect(dhakaDateTime('2026-12-01T18:30:00Z')).toMatch(/^02 Dec 2026/)
    expect(dhakaDateTime('2026-12-01T17:59:00Z')).toMatch(/^01 Dec 2026/)
  })
  it('formats a plain date without shifting it', () => {
    expect(plainDate('2026-12-07')).toBe('07 Dec 2026')
  })
})

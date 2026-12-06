import { describe, expect, it } from 'vitest'
import { discountFor, parsePercentHundredths } from './discount'

describe('parsePercentHundredths', () => {
  it.each([
    ['', 0], ['0', 0], ['12', 1200], ['12.5', 1250], ['12.34', 1234], ['100', 10000], ['100.00', 10000], [' 15 ', 1500],
  ])('accepts %j as %i hundredths', (text, expected) => expect(parsePercentHundredths(text)).toBe(expected))

  it.each(['abc', '-1', '100.01', '101', '12.345', '1e2', '1,5', '.5'])('rejects %j', text =>
    expect(parsePercentHundredths(text)).toBeNull())
})

describe('discountFor (mirrors the server: whole taka, exact .5 rounds up)', () => {
  it.each([
    [1000, 1500, 150], [875, 1000, 88], [1001, 1000, 100], [1005, 1000, 101],
    [1, 5000, 1], [333, 3333, 111], [22000, 1250, 2750], [5000, 0, 0], [3333, 10000, 3333],
  ])('fee %i at %i hundredths -> %i', (fee, pct, expected) => expect(discountFor(fee, pct)).toBe(expected))
})

/**
 * Live preview of the discount shown while enrolling. The server stays the source of truth;
 * this mirrors its rule exactly: total discount = total fee x percent / 100, whole taka,
 * an exact .5 rounds up (87.5 -> 88). Integer maths avoids floating-point surprises.
 */

/** "12.5" -> 1250 (hundredths of a percent). Returns null when not 0-100 with at most 2 decimals. */
export function parsePercentHundredths(text: string): number | null {
  const t = text.trim()
  if (t === '') return 0
  if (!/^\d{1,3}(\.\d{1,2})?$/.test(t)) return null
  const [whole, frac = ''] = t.split('.')
  const hundredths = Number(whole) * 100 + Number(frac.padEnd(2, '0'))
  return hundredths <= 10000 ? hundredths : null
}

export function discountFor(totalFee: number, percentHundredths: number): number {
  return Math.floor((totalFee * percentHundredths + 5000) / 10000)
}

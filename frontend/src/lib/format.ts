const DHAKA = 'Asia/Dhaka'

/** 1234567 -> "৳12,34,567" (South Asian digit grouping). */
export function taka(n: number): string {
  const text = `৳${Math.abs(n).toLocaleString('en-IN')}`
  return n < 0 ? `−${text}` : text   // −৳200, not ৳-200
}

/** An ISO instant shown in Bangladesh time, whatever timezone this computer is set to. */
export function dhakaDateTime(iso: string): string {
  return new Intl.DateTimeFormat('en-GB', {
    timeZone: DHAKA, day: '2-digit', month: 'short', year: 'numeric',
    hour: '2-digit', minute: '2-digit', hour12: true,
  }).format(new Date(iso))
}

function dhakaParts(d: Date): Record<string, string> {
  return Object.fromEntries(
    new Intl.DateTimeFormat('en-CA', {
      timeZone: DHAKA, year: 'numeric', month: '2-digit', day: '2-digit',
      hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
    }).formatToParts(d).map(p => [p.type, p.value]),
  )
}

/** Today's date in Bangladesh as YYYY-MM-DD. */
export function todayDhaka(): string {
  const p = dhakaParts(new Date())
  return `${p.year}-${p.month}-${p.day}`
}

/** The current Bangladesh time as YYYY-MM-DDTHH:mm, for <input type="datetime-local">. */
export function nowDhakaInput(): string {
  const p = dhakaParts(new Date())
  return `${p.year}-${p.month}-${p.day}T${p.hour}:${p.minute}`
}

/** "2026-12-07" -> "07 Dec 2026" without any timezone shifting. */
export function plainDate(ymd: string): string {
  const [y, m, d] = ymd.split('-').map(Number)
  return new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', day: '2-digit', month: 'short', year: 'numeric' })
    .format(new Date(Date.UTC(y, m - 1, d)))
}

/** Parses a whole-taka input. Returns null for blanks, decimals, negatives or junk. */
export function parseWholeTaka(text: string): number | null {
  const t = text.trim().replace(/,/g, '')
  return /^\d+$/.test(t) ? Number(t) : null
}

// Load test for the payment path. No dependencies; needs Node 18+.
//   node loadtest/loadtest.mjs [baseUrl] [students] [paymentsPerStudent] [concurrency]
// Creates its own branch/program/students, fires payments concurrently, then CHECKS the invariants
// that matter: no overpayment, receipt numbers gap-free and unique, due = payable - paid.
const base = (process.argv[2] ?? 'http://127.0.0.1:8080').replace(/\/$/, '')
const STUDENTS = Number(process.argv[3] ?? 50)
const PER_STUDENT = Number(process.argv[4] ?? 10)
const CONCURRENCY = Number(process.argv[5] ?? 50)
const FEE = 1000                       // each student owes 1000; PER_STUDENT * 150 attempts deliberately overshoots

async function call(method, path, body, headers = {}) {
  const t0 = performance.now()
  const res = await fetch(base + path, {
    method, headers: { 'Content-Type': 'application/json', ...headers },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  const ms = performance.now() - t0
  const text = await res.text()
  return { status: res.status, ms, json: text ? JSON.parse(text) : null }
}
const must = (r, ok) => { if (r.status !== ok) throw new Error(`Expected ${ok}, got ${r.status}: ${JSON.stringify(r.json)}`); return r.json }

const tag = Date.now().toString(36)
const branch = must(await call('POST', '/branches', { name: `Load ${tag}` }), 201)
const program = must(await call('POST', '/programs', { name: `Load program ${tag}`, courses: [{ name: 'Only', fee: FEE }] }), 201)
const students = []
for (let i = 0; i < STUDENTS; i++) {
  students.push(must(await call('POST', '/students', {
    name: `Load student ${i}`, mobile: `019${String(i).padStart(8, '0')}`,
    branchId: branch.id, programId: program.id, courseIds: [program.courses[0].id], discountPercent: 0,
  }), 201))
}

// Every student receives PER_STUDENT attempts of 150: only 6 fit in 1000, the rest must be refused with 422.
const jobs = students.flatMap(s => Array.from({ length: PER_STUDENT }, () => s.id))
for (let i = jobs.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [jobs[i], jobs[j]] = [jobs[j], jobs[i]] }

const latencies = []; const statuses = {}
let next = 0
const started = performance.now()
await Promise.all(Array.from({ length: CONCURRENCY }, async () => {
  while (next < jobs.length) {
    const id = jobs[next++]
    const r = await call('POST', `/students/${id}/payments`, { amount: 150, branchId: branch.id },
      { 'Idempotency-Key': crypto.randomUUID() })
    latencies.push(r.ms); statuses[r.status] = (statuses[r.status] ?? 0) + 1
  }
}))
const seconds = (performance.now() - started) / 1000

// ---- verify invariants ----
const accounts = await Promise.all(students.map(s => call('GET', `/students/${s.id}`).then(r => r.json)))
const receipts = accounts.flatMap(a => a.payments.map(p => Number(p.receiptNumber.slice(3)))).sort((a, b) => a - b)
const problems = []
for (const a of accounts) {
  const paid = a.payments.filter(p => !p.reversal).reduce((n, p) => n + p.amount, 0)
  if (paid > a.totalPayable) problems.push(`overpaid: ${a.name} paid ${paid} of ${a.totalPayable}`)
  if (a.due !== a.totalPayable - paid) problems.push(`due mismatch for ${a.name}`)
}
receipts.forEach((n, i) => { if (n !== i + 1) { if (!problems.some(p => p.startsWith('receipt'))) problems.push(`receipt sequence broken at position ${i + 1}: got ${n}`) } })
if (new Set(receipts).size !== receipts.length) problems.push('duplicate receipt numbers')

latencies.sort((a, b) => a - b)
const pct = p => latencies[Math.min(latencies.length - 1, Math.floor(latencies.length * p))].toFixed(0)
console.log(`requests        ${jobs.length} (${STUDENTS} students x ${PER_STUDENT}), concurrency ${CONCURRENCY}`)
console.log(`duration        ${seconds.toFixed(1)} s  ->  ${(jobs.length / seconds).toFixed(0)} req/s`)
console.log(`latency (ms)    p50 ${pct(0.5)}  p95 ${pct(0.95)}  p99 ${pct(0.99)}  max ${latencies.at(-1).toFixed(0)}`)
console.log(`status codes    ${JSON.stringify(statuses)}`)
console.log(`receipts issued ${receipts.length}  (expected ${STUDENTS * 6})`)
if (receipts.length !== STUDENTS * 6) problems.push(`expected ${STUDENTS * 6} successful payments, got ${receipts.length}`)
if (problems.length) { console.log('\nFAILED:\n - ' + problems.join('\n - ')); process.exit(1) }
console.log('\nOK: no overpayment, receipt numbers 1..N with no gaps or duplicates, due is consistent.')

// Loads demo data covering the interesting cases, so every screen can be viewed.
//   node scripts/seed-demo.mjs [baseUrl]
// Refuses to run if branches already exist (it would create duplicates). Needs Node 18+.
const base = (process.argv[2] ?? 'http://127.0.0.1:8080').replace(/\/$/, '')

async function call(method, path, body, headers = {}) {
  const res = await fetch(base + path, {
    method, headers: { 'Content-Type': 'application/json', ...headers },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  const text = await res.text()
  if (!res.ok) throw new Error(`${method} ${path} -> ${res.status} ${text}`)
  return text ? JSON.parse(text) : null
}
if ((await call('GET', '/branches')).length > 0) {
  console.log('Branches already exist - not seeding again.'); process.exit(0)
}

let keySeq = 0
const pay = (s, branch, amount, at) =>
  call('POST', `/students/${s.id}/payments`,
    { amount, branchId: branch.id, ...(at ? { receivedAt: at } : {}) }, { 'Idempotency-Key': `demo-${Date.now()}-${++keySeq}` })
const reverse = (p, reason) => call('POST', `/payments/${p.id}/reversal`, { reason })
const enroll = (name, mobile, branch, program, count, discountPercent = 0) =>
  call('POST', '/students', {
    name, mobile, branchId: branch.id, programId: program.id, discountPercent,
    courseIds: program.courses.slice(0, count ?? program.courses.length).map(c => c.id),
  })
const program = (name, courses) => call('POST', '/programs', { name, courses: courses.map(([n, fee]) => ({ name: n, fee })) })

// ---- setup -------------------------------------------------------------------------------
const dhaka = await call('POST', '/branches', { name: 'Dhaka Main' })
const ctg = await call('POST', '/branches', { name: 'Chattogram' })
const rajshahi = await call('POST', '/branches', { name: 'Rajshahi' })
await call('POST', '/branches', { name: 'Sylhet Sadar' })                 // no students: exercises empty states
const web = await program('Web Development - Spring 2027 Batch', [['Frontend', 10000], ['Backend', 15000], ['Database', 8000]])
const da = await program('Data Analytics - Spring 2027 Batch', [['Python', 9000], ['SQL', 7000]])
const big = await program('Full-Stack Engineering Bootcamp with Cloud, DevOps and Interview Preparation - Winter 2027',
  [['HTML & CSS', 4000], ['JavaScript', 6000], ['React', 9000], ['Node.js & APIs', 9500], ['PostgreSQL', 7000], ['Docker & CI/CD', 8000], ['System Design', 12000]])
const free = await program('Community Workshop (free seats)', [['Intro to Computers', 0]])
// course lists come back sorted by name; re-read so "first N courses" is well defined
const all = await call('GET', '/programs')
const by = n => all.find(p => p.name.startsWith(n))
const W = by('Web Development'), D = by('Data Analytics'), B = by('Full-Stack'), F = by('Community')

// ---- named edge cases ----------------------------------------------------------------------
const rahim = await enroll('Rahim Uddin', '01711000111', dhaka, W, 3, 15)          // partial, one payment at another branch
await pay(rahim, dhaka, 10000, '2026-12-03T10:00:00'); await pay(rahim, dhaka, 5000, '2026-12-04T11:30:00'); await pay(rahim, ctg, 3000, '2026-12-05T14:00:00')
const nusrat = await enroll('Nusrat Jahan', '01819222333', dhaka, W, 2, 0)         // fully paid in one go
await pay(nusrat, dhaka, nusrat.totalPayable, '2026-12-05T10:20:00')
await enroll('Mim Chowdhury (100% scholarship)', '01544100100', dhaka, W, 2, 100)   // payable 0, never paid
await enroll('Imran Khan (33.33% discount)', '01366333333', ctg, D, 2, 33.33)      // fractional percent
await enroll('Abdullah Al Mamun Mohammad Rafiqul Islam Chowdhury', '01911555666', dhaka, B, 7, 20) // long name, 7 courses, unpaid
await enroll('Workshop Guest', '01800000001', rajshahi, F, 1, 0)                   // fee 0
await enroll('Tahmid Islam', '01422334455', dhaka, W, 1, 0)                        // unpaid

const shirin = await enroll('Shirin Sultana', '01712121212', dhaka, W, 3, 0)       // paid off in installments over days / branches
await pay(shirin, dhaka, 10000, '2026-12-03T10:15:00'); await pay(shirin, ctg, 8000, '2026-12-04T15:40:00'); await pay(shirin, dhaka, 15000, '2026-12-05T11:05:00')

const jahid = await enroll('Jahid Hasan', '01655777888', ctg, W, 2, 5)             // older payment reversed TODAY, then paid again
const j1 = await pay(jahid, ctg, 5000, '2026-12-04T12:00:00'); await pay(jahid, ctg, 7000, '2026-12-05T16:20:00')
await reverse(j1, 'Cheque bounced'); await pay(jahid, ctg, 5000, '2026-12-06T10:00:00')

const sumaiya = await enroll('Sumaiya Rahman', '01577999000', dhaka, D, 2, 0)      // two reversals, still owes
const s1 = await pay(sumaiya, dhaka, 3000, '2026-12-05T09:30:00'); const s2 = await pay(sumaiya, dhaka, 4000, '2026-12-05T14:10:00')
await pay(sumaiya, dhaka, 2500, '2026-12-06T13:00:00')
await reverse(s1, 'Duplicate entry'); await reverse(s2, 'Wrong student - belongs to Rahim')

const nabila = await enroll('Nabila Karim', '01733445566', dhaka, D, 1, 0)         // paid at another branch's counter
await pay(nabila, rajshahi, 4000, '2026-12-06T17:45:00')

// ---- bulk, deterministic, for scrolling and search ------------------------------------------------
let seed = 7; const rnd = () => (seed = (seed * 1664525 + 1013904223) % 4294967296) / 4294967296
const pick = a => a[Math.floor(rnd() * a.length)]
const first = ['Rahim', 'Karim', 'Salma', 'Mehedi', 'Tania', 'Rafi', 'Lamia', 'Sohel', 'Anika', 'Fahim', 'Ishrat', 'Nayeem', 'Jannat', 'Shakib', 'Maliha']
const last = ['Uddin', 'Ahmed', 'Begum', 'Hasan', 'Akter', 'Sarker', 'Mia', 'Khatun', 'Rahman', 'Das']
for (let i = 0; i < 30; i++) {
  const branch = pick([dhaka, ctg, rajshahi]), prog = pick([W, D, B])
  const s = await enroll(`${pick(first)} ${pick(last)}`, `017${10000000 + Math.floor(rnd() * 89999999)}`,
    branch, prog, 1 + Math.floor(rnd() * prog.courses.length), pick([0, 0, 5, 10, 15, 12.5]))
  const r = rnd()
  if (r < 0.25 || s.totalPayable === 0) continue                                      // unpaid
  const amount = r < 0.55 ? s.totalPayable : Math.max(1, Math.floor(s.totalPayable * (2 + Math.floor(rnd() * 7)) / 10))
  const day = pick(['2026-12-04', '2026-12-05', '2026-12-06', null])                 // null = received now
  await pay(s, branch, amount, day ? `${day}T${String(9 + Math.floor(rnd() * 9)).padStart(2, '0')}:${pick(['05', '20', '45'])}:00` : undefined)
}
console.log(`Seeded demo data: ${(await call('GET', '/students')).length} students across 4 branches.`)

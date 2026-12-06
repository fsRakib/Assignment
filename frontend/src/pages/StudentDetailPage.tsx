import { useRef, useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api } from '../api/endpoints'
import { errorMessage } from '../api/client'
import type { Payment, Receipt, StudentAccount } from '../api/types'
import { useBranch } from '../branch/branchContext'
import AccountSummary from '../components/AccountSummary'
import { ErrorBanner, Loading, SuccessBanner } from '../components/StatusMessages'
import { PageHead } from '../components/PageHead'
import { dhakaDateTime, nowDhakaInput, parseWholeTaka, taka } from '../lib/format'
import { useAsync } from '../lib/useAsync'

export default function StudentDetailPage() {
  const { studentId = '' } = useParams()
  const account = useAsync(() => api.students.get(studentId), [studentId])
  const [receipt, setReceipt] = useState<Receipt | null>(null)
  const [reversed, setReversed] = useState<string | null>(null)

  if (account.loading && !account.data) return <Loading />
  if (account.error && !account.data) {
    return (
      <>
        <Link to="/students" className="back">← Students</Link>
        <ErrorBanner message={account.error} onRetry={account.reload} />
        <p className="muted">If this student was removed or the link is old, go back to the student list and search again.</p>
      </>
    )
  }
  const s = account.data
  if (!s) return null

  return (
    <>
      <Link to="/students" className="back">← Students</Link>
      <PageHead title={s.name} subtitle={`${s.mobile} · ${s.programName} · enrolled at ${s.branchName}, ${dhakaDateTime(s.enrolledAt)}`} />
      {account.error && <ErrorBanner message={account.error} onRetry={account.reload} />}

      <div className="stats">
        <div className="stat"><b>{taka(s.totalFee)}</b><span>Total fee</span></div>
        <div className="stat"><b>{taka(s.totalDiscount)}</b><span>Discount ({s.discountPercent}%)</span></div>
        <div className="stat"><b>{taka(s.totalPayable)}</b><span>Payable</span></div>
        <div className="stat"><b>{taka(s.totalPaid)}</b><span>Total paid</span></div>
        <div className={s.due > 0 ? 'stat bad' : 'stat good'}><b>{taka(s.due)}</b><span>Due</span></div>
      </div>

      <section className="card"><h2>Fees</h2><AccountSummary account={s} /></section>

      <TakePayment
        account={s}
        receipt={receipt}
        onPaid={r => { setReceipt(r); setReversed(null); account.reload() }}
      />

      <PaymentHistory
        account={s}
        reversedNotice={reversed}
        onReversed={msg => { setReversed(msg); setReceipt(null); account.reload() }}
      />
    </>
  )
}

function TakePayment({ account, receipt, onPaid }: {
  account: StudentAccount; receipt: Receipt | null; onPaid: (r: Receipt) => void
}) {
  const { selected } = useBranch()
  const [amount, setAmount] = useState('')
  const [receivedAt, setReceivedAt] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const inFlight = useRef(false)
  // One key per intended payment. A retry of the *same* form content reuses it, so a double click
  // or a network retry can never create a second payment. Editing the form starts a new payment.
  const key = useRef(crypto.randomUUID())
  const newKey = () => { key.current = crypto.randomUUID() }

  const parsed = parseWholeTaka(amount)

  async function submit(e: FormEvent) {
    e.preventDefault()
    if (inFlight.current) return
    setError(null)
    if (!selected) return setError('Choose your branch at the top of the page first.')
    if (parsed === null || parsed <= 0) return setError('Enter the amount as a whole number of taka, greater than 0.')
    if (parsed > account.due) return setError(`Amount ${taka(parsed)} is more than the due ${taka(account.due)}.`)
    if (receivedAt && receivedAt > nowDhakaInput()) return setError('The time received cannot be in the future.')

    inFlight.current = true
    setBusy(true)
    try {
      const r = await api.students.pay(
        account.id,
        // No offset on purpose: the server reads a bare time as Bangladesh time.
        { amount: parsed, branchId: selected.id, receivedAt: receivedAt ? `${receivedAt}:00` : undefined },
        key.current,
      )
      setAmount(''); setReceivedAt(''); newKey()
      onPaid(r)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      inFlight.current = false
      setBusy(false)
    }
  }

  const paidUp = account.due === 0

  return (
    <section className="card">
      <h2>Take payment</h2>
      {receipt && (
        <SuccessBanner>
          Receipt <strong>{receipt.receiptNumber}</strong> · {taka(receipt.amount)} received at {receipt.branchName} ·{' '}
          {dhakaDateTime(receipt.receivedAt)}. Remaining due {taka(receipt.due)}.
        </SuccessBanner>
      )}
      {error && <ErrorBanner message={error} />}
      {paidUp ? (
        <p className="muted">This student has paid in full. Nothing more can be collected.</p>
      ) : (
        <form onSubmit={submit}>
          <div className="grid">
            <label className="field"><span>Amount <span className="hint">due {taka(account.due)}</span></span>
              <div className="row" style={{ flexWrap: 'nowrap', gap: '.5rem' }}>
                <input value={amount} inputMode="numeric" autoComplete="off" style={{ flex: 1, minWidth: 0 }}
                  onChange={e => { setAmount(e.target.value); newKey() }} />
                <button type="button" className="btn btn-small"
                  onClick={() => { setAmount(String(account.due)); newKey() }}>Full due</button>
              </div></label>
            <label className="field"><span>Time received <span className="hint">Bangladesh time, empty = now</span></span>
              <input type="datetime-local" value={receivedAt} max={nowDhakaInput()}
                onChange={e => { setReceivedAt(e.target.value); newKey() }} /></label>
            <div className="field"><span>Counter</span><div className="static">{selected?.name ?? '—'}</div></div>
          </div>
          <div style={{ marginTop: '1rem' }}>
            <button className="btn btn-primary" disabled={busy || !selected}>{busy ? 'Saving…' : 'Take payment'}</button>
          </div>
        </form>
      )}
    </section>
  )
}

function PaymentHistory({ account, reversedNotice, onReversed }: {
  account: StudentAccount; reversedNotice: string | null; onReversed: (msg: string) => void
}) {
  const [target, setTarget] = useState<Payment | null>(null)

  return (
    <section className="card">
      <h2>Payments</h2>
      {reversedNotice && <SuccessBanner>{reversedNotice}</SuccessBanner>}
      {account.payments.length === 0 ? (
        <p className="empty">No payments yet.</p>
      ) : (
        <div className="table-wrap">
          <table className="stack">
            <thead>
              <tr><th>Receipt</th><th className="num">Amount</th><th>Received</th><th>Branch</th><th>Status</th><th /></tr>
            </thead>
            <tbody>
              {account.payments.map(p => (
                <tr key={p.id} className={p.reversal ? 'reversed' : undefined}>
                  <td>{p.receiptNumber}</td>
                  <td data-label="Amount" className="num"><span className="amount">{taka(p.amount)}</span></td>
                  <td data-label="Received">{dhakaDateTime(p.receivedAt)}</td>
                  <td data-label="Branch">{p.branchName}</td>
                  <td data-label="Status">
                    {p.reversal ? (
                      <>
                        <span className="badge badge-rev">Reversed</span>
                        <div className="sub">{p.reversal.reason} · {dhakaDateTime(p.reversal.reversedAt)}</div>
                      </>
                    ) : <span className="badge badge-paid">Paid</span>}
                  </td>
                  <td>
                    <button className="btn btn-small btn-danger" disabled={!!p.reversal} onClick={() => setTarget(p)}>Reverse</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {target && (
        <ReverseDialog
          payment={target}
          onClose={() => setTarget(null)}
          onDone={() => { onReversed(`Receipt ${target.receiptNumber} (${taka(target.amount)}) was reversed.`); setTarget(null) }}
        />
      )}
    </section>
  )
}

function ReverseDialog({ payment, onClose, onDone }: { payment: Payment; onClose: () => void; onDone: () => void }) {
  const [reason, setReason] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const inFlight = useRef(false)

  async function submit(e: FormEvent) {
    e.preventDefault()
    if (inFlight.current) return
    if (!reason.trim()) return setError('Write the reason for the reversal.')
    inFlight.current = true
    setBusy(true); setError(null)
    try {
      await api.payments.reverse(payment.id, reason.trim())
      onDone()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      inFlight.current = false
      setBusy(false)
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true" aria-label="Reverse payment">
      <form className="modal" onSubmit={submit}>
        <h2>Reverse receipt {payment.receiptNumber}</h2>
        <p>{taka(payment.amount)} received {dhakaDateTime(payment.receivedAt)}. The payment stays in the history as reversed and cannot be undone.</p>
        {error && <ErrorBanner message={error} />}
        <label className="field"><span>Reason (required)</span>
          <textarea value={reason} onChange={e => setReason(e.target.value)} rows={3} maxLength={500} autoFocus
            placeholder="e.g. Wrong student selected" /></label>
        <div className="row row-end" style={{ marginTop: '1rem' }}>
          <button type="button" className="btn" onClick={onClose} disabled={busy}>Cancel</button>
          <button className="btn btn-danger" disabled={busy}>{busy ? 'Reversing…' : 'Reverse payment'}</button>
        </div>
      </form>
    </div>
  )
}

import { useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/endpoints'
import { useBranch } from '../branch/branchContext'
import { Empty, ErrorBanner, Loading } from '../components/StatusMessages'
import { PageHead } from '../components/PageHead'
import { dhakaDateTime, plainDate, taka, todayDhaka } from '../lib/format'
import { useAsync } from '../lib/useAsync'

export default function CollectionsPage() {
  const { selected } = useBranch()
  const [date, setDate] = useState(todayDhaka())
  const branchId = selected?.id

  const report = useAsync(
    () => (branchId && date ? api.collections.daily(branchId, date) : Promise.resolve(undefined)),
    [branchId, date],
  )
  const d = report.data

  return (
    <>
      <PageHead title="Daily collection" subtitle="Check the cash drawer against the day's receipts." />
      <section className="card">
        <div className="row row-bottom">
          <label className="field"><span>Date <span className="hint">Bangladesh time</span></span>
            <input type="date" value={date} max={todayDhaka()} onChange={e => setDate(e.target.value)} /></label>
          <div className="field"><span>Branch</span><div className="static">{selected?.name ?? '—'}</div></div>
          <button className="btn" onClick={report.reload} disabled={report.loading}>Refresh</button>
        </div>
      </section>

      {!selected && <Empty>Choose your branch at the top of the page.</Empty>}
      {report.error && <ErrorBanner message={report.error} onRetry={report.reload} />}
      {report.loading && !d && selected && <Loading />}

      {d && (
        <>
          <p className="muted" style={{ margin: '0 0 .75rem' }}>{d.branchName} · {plainDate(d.date)}</p>
          <div className="stats">
            <div className="stat"><b>{taka(d.paymentsTotal)}</b><span>Collected ({d.paymentCount} payments)</span></div>
            <div className="stat"><b>{taka(d.reversalsTotal)}</b><span>Reversed on this day ({d.reversalCount})</span></div>
            <div className={`stat ${d.netCollection < 0 ? 'bad' : 'good'}`}><b>{taka(d.netCollection)}</b><span>Net cash to match</span></div>
          </div>

          <section className="card">
            <h2>Payments received</h2>
            {d.payments.length === 0 ? <Empty>No payments received on this day.</Empty> : (
              <div className="table-wrap">
                <table className="stack">
                  <thead><tr><th>Receipt</th><th>Student</th><th>Received</th><th className="num">Amount</th></tr></thead>
                  <tbody>
                    {d.payments.map(p => (
                      <tr key={p.paymentId}>
                        <td>{p.receiptNumber}</td>
                        <td data-label="Student"><Link to={`/students/${p.studentId}`}>{p.studentName}</Link></td>
                        <td data-label="Received">{dhakaDateTime(p.receivedAt)}</td>
                        <td data-label="Amount" className="num">{taka(p.amount)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>

          <section className="card">
            <h2>Reversals made on this day</h2>
            <p className="muted" style={{ marginTop: '-.5rem' }}>Counted on the day they were reversed, even if the payment was received earlier.</p>
            {d.reversals.length === 0 ? <Empty>No reversals on this day.</Empty> : (
              <div className="table-wrap">
                <table className="stack">
                  <thead><tr><th>Receipt</th><th>Student</th><th>Reason</th><th>Reversed</th><th className="num">Amount</th></tr></thead>
                  <tbody>
                    {d.reversals.map(r => (
                      <tr key={r.reversalId}>
                        <td>{r.receiptNumber}</td>
                        <td data-label="Student"><Link to={`/students/${r.studentId}`}>{r.studentName}</Link></td>
                        <td data-label="Reason">{r.reason}</td>
                        <td data-label="Reversed">{dhakaDateTime(r.reversedAt)}</td>
                        <td data-label="Amount" className="num">−{taka(r.amount)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </>
      )}
    </>
  )
}

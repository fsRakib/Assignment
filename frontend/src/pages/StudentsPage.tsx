import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/endpoints'
import { Empty, ErrorBanner, Loading } from '../components/StatusMessages'
import { PageHead } from '../components/PageHead'
import { taka } from '../lib/format'
import type { StudentSummary } from '../api/types'
import { useAsync } from '../lib/useAsync'

type Status = 'all' | 'due' | 'paid'
const STATUS_LABELS: Record<Status, string> = { all: 'Everyone', due: 'Has due', paid: 'Paid up' }

function matchesStatus(s: StudentSummary, status: Status) {
  return status === 'all' || (status === 'due' ? s.due > 0 : s.due === 0)
}

export default function StudentsPage() {
  const [text, setText] = useState('')
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState<Status>('all')

  // Wait for a short pause in typing before asking the server.
  useEffect(() => {
    const t = setTimeout(() => setSearch(text.trim()), 300)
    return () => clearTimeout(t)
  }, [text])

  const students = useAsync(signal => api.students.list(search, signal), [search])

  const shown = students.data?.filter(s => matchesStatus(s, status))
  const totalDue = shown?.reduce((sum, s) => sum + s.due, 0) ?? 0

  return (
    <>
      <PageHead title="Students" subtitle="Everyone enrolled, with what they owe." />
      <section className="card">
        <label className="field" style={{ maxWidth: 380, marginBottom: '1rem' }}>
          <span>Search</span>
          <input type="search" value={text} onChange={e => setText(e.target.value)} placeholder="e.g. Rahim or 01711" />
        </label>

        <div className="chips" role="group" aria-label="Filter by payment status">
          {(Object.keys(STATUS_LABELS) as Status[]).map(key => (
            <button key={key} type="button" className={`chip${status === key ? ' on' : ''}`}
              aria-pressed={status === key} onClick={() => setStatus(key)}>{STATUS_LABELS[key]}</button>
          ))}
          {shown && <span className="summary">{shown.length} student{shown.length === 1 ? '' : 's'} · {taka(totalDue)} due</span>}
        </div>

        {students.error && <ErrorBanner message={students.error} onRetry={students.reload} />}
        {students.loading && !students.data && <Loading />}
        {shown && shown.length === 0 && (
          <Empty>{search ? `No students match "${search}".` : status !== 'all' ? 'No students in this group.' : 'No students enrolled yet.'}</Empty>
        )}
        {shown && shown.length > 0 && (
          <div className="table-wrap" style={{ opacity: students.loading ? 0.6 : 1 }}>
            <table className="stack">
              <thead>
                <tr>
                  <th>Student</th><th>Program</th><th>Branch</th>
                  <th className="num">Payable</th><th className="num">Paid</th><th className="num">Due</th><th />
                </tr>
              </thead>
              <tbody>
                {shown.map(s => (
                  <tr key={s.id}>
                    <td><Link to={`/students/${s.id}`}>{s.name}</Link><div className="sub">{s.mobile}</div></td>
                    <td data-label="Program">{s.programName}</td>
                    <td data-label="Branch">{s.branchName}</td>
                    <td data-label="Payable" className="num">{taka(s.totalPayable)}</td>
                    <td data-label="Paid" className="num">{taka(s.totalPaid)}</td>
                    <td data-label="Due" className="num"><strong>{taka(s.due)}</strong></td>
                    <td>{s.due === 0 ? <span className="badge badge-paid">Paid</span> : <span className="badge badge-due">Due</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  )
}

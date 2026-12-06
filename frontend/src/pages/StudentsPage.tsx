import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/endpoints'
import { Empty, ErrorBanner, Loading } from '../components/StatusMessages'
import { PageHead } from '../components/PageHead'
import { taka } from '../lib/format'
import { useAsync } from '../lib/useAsync'

export default function StudentsPage() {
  const [text, setText] = useState('')
  const [search, setSearch] = useState('')

  // Wait for a short pause in typing before asking the server.
  useEffect(() => {
    const t = setTimeout(() => setSearch(text.trim()), 300)
    return () => clearTimeout(t)
  }, [text])

  const students = useAsync(signal => api.students.list(search, signal), [search])

  return (
    <>
      <PageHead title="Students" subtitle="Everyone enrolled, with what they owe." />
      <section className="card">
        <label className="field" style={{ maxWidth: 380, marginBottom: '1rem' }}>
          <span>Search</span>
          <input type="search" value={text} onChange={e => setText(e.target.value)} placeholder="e.g. Rahim or 01711" />
        </label>

        {students.error && <ErrorBanner message={students.error} onRetry={students.reload} />}
        {students.loading && !students.data && <Loading />}
        {students.data && students.data.length === 0 && (
          <Empty>{search ? `No students match "${search}".` : 'No students enrolled yet.'}</Empty>
        )}
        {students.data && students.data.length > 0 && (
          <div className="table-wrap" style={{ opacity: students.loading ? 0.6 : 1 }}>
            <table>
              <thead>
                <tr>
                  <th>Student</th><th>Program</th><th>Branch</th>
                  <th className="num">Payable</th><th className="num">Paid</th><th className="num">Due</th><th />
                </tr>
              </thead>
              <tbody>
                {students.data.map(s => (
                  <tr key={s.id}>
                    <td><Link to={`/students/${s.id}`}>{s.name}</Link><div className="sub">{s.mobile}</div></td>
                    <td>{s.programName}</td>
                    <td>{s.branchName}</td>
                    <td className="num">{taka(s.totalPayable)}</td>
                    <td className="num">{taka(s.totalPaid)}</td>
                    <td className="num"><strong>{taka(s.due)}</strong></td>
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

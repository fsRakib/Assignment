import { useMemo, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/endpoints'
import { errorMessage } from '../api/client'
import type { StudentAccount } from '../api/types'
import { useBranch } from '../branch/branchContext'
import AccountSummary from '../components/AccountSummary'
import { ErrorBanner, Loading, SuccessBanner } from '../components/StatusMessages'
import { PageHead } from '../components/PageHead'
import { discountFor, parsePercentHundredths } from '../lib/discount'
import { taka } from '../lib/format'
import { useAsync } from '../lib/useAsync'

export default function EnrollPage() {
  const { selected } = useBranch()
  const programs = useAsync(() => api.programs.list(), [])

  const [name, setName] = useState('')
  const [mobile, setMobile] = useState('')
  const [programId, setProgramId] = useState('')
  const [courseIds, setCourseIds] = useState<string[]>([])
  const [discount, setDiscount] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [enrolled, setEnrolled] = useState<StudentAccount | null>(null)

  const program = programs.data?.find(p => p.id === programId)
  const percent = parsePercentHundredths(discount)
  const totalFee = useMemo(
    () => (program?.courses ?? []).filter(c => courseIds.includes(c.id)).reduce((sum, c) => sum + c.fee, 0),
    [program, courseIds],
  )
  const previewDiscount = percent === null ? 0 : discountFor(totalFee, percent)

  function chooseProgram(id: string) {
    setProgramId(id)
    setCourseIds([])   // courses belong to one program
  }

  const toggle = (id: string) =>
    setCourseIds(ids => (ids.includes(id) ? ids.filter(x => x !== id) : [...ids, id]))

  async function submit(e: FormEvent) {
    e.preventDefault()
    if (busy) return
    setError(null); setEnrolled(null)

    const cleanMobile = mobile.replace(/[\s\-()]/g, '')
    if (!selected) return setError('Choose your branch at the top of the page first.')
    if (!name.trim()) return setError("Enter the student's name.")
    if (!/^\+?\d{7,15}$/.test(cleanMobile)) return setError('Mobile number must be 7 to 15 digits.')
    if (!programId) return setError('Choose a program.')
    if (courseIds.length === 0) return setError('Select at least one course.')
    if (percent === null) return setError('Discount must be between 0 and 100, with at most 2 decimal places.')

    setBusy(true)
    try {
      const account = await api.students.enroll({
        name, mobile: cleanMobile, branchId: selected.id, programId, courseIds,
        discountPercent: percent / 100,
      })
      setEnrolled(account)
      setName(''); setMobile(''); setProgramId(''); setCourseIds([]); setDiscount('')
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <PageHead title="Enroll a student" subtitle={selected ? `Enrolling at ${selected.name}` : undefined} />

      {enrolled && (
        <section className="card">
          <SuccessBanner>
            {enrolled.name} is enrolled in {enrolled.programName}.{' '}
            <Link to={`/students/${enrolled.id}`}>Open account to take payment</Link>
          </SuccessBanner>
          <AccountSummary account={enrolled} />
          <p style={{ marginBottom: 0 }}>Amount to pay: <strong>{taka(enrolled.due)}</strong></p>
        </section>
      )}

      <section className="card">
        {error && <ErrorBanner message={error} />}
        {programs.error && <ErrorBanner message={programs.error} onRetry={programs.reload} />}
        {!selected && <p className="muted">Choose your branch at the top, or create one in Setup.</p>}
        <form onSubmit={submit}>
          <div className="grid">
            <label className="field"><span>Student name</span>
              <input value={name} onChange={e => setName(e.target.value)} maxLength={160} autoComplete="off" /></label>
            <label className="field"><span>Mobile</span>
              <input value={mobile} onChange={e => setMobile(e.target.value)} inputMode="tel" placeholder="01XXXXXXXXX" autoComplete="off" /></label>
            <label className="field"><span>Program</span>
              <select value={programId} onChange={e => chooseProgram(e.target.value)}>
                <option value="">{programs.loading ? 'Loading…' : 'Select a program'}</option>
                {programs.data?.map(p => <option key={p.id} value={p.id}>{p.name}</option>)}
              </select></label>
            <label className="field"><span>Discount % <span className="hint">(0–100, up to 2 decimals)</span></span>
              <input value={discount} onChange={e => setDiscount(e.target.value)} inputMode="decimal" placeholder="0" />
              {percent === null && <span className="field-error">Use a number from 0 to 100 with at most 2 decimals.</span>}</label>
          </div>

          <div style={{ margin: '1rem 0' }}>
            <div className="field"><span>Courses</span></div>
            {programs.loading && !programs.data && <Loading />}
            {program ? (
              <div className="grid">
                {program.courses.map(c => (
                  <label key={c.id} className={courseIds.includes(c.id) ? 'choice on' : 'choice'}>
                    <input type="checkbox" checked={courseIds.includes(c.id)} onChange={() => toggle(c.id)} />
                    <span className="name">{c.name}</span><strong>{taka(c.fee)}</strong>
                  </label>
                ))}
              </div>
            ) : <p className="muted">Choose a program to see its courses.</p>}
          </div>

          {courseIds.length > 0 && percent !== null && (
            <div className="stats inline">
              <div className="stat"><b>{taka(totalFee)}</b><span>Total fee</span></div>
              <div className="stat"><b>{taka(previewDiscount)}</b><span>Discount</span></div>
              <div className="stat good"><b>{taka(totalFee - previewDiscount)}</b><span>Payable (preview)</span></div>
            </div>
          )}

          <button className="btn btn-primary" disabled={busy || !selected}>{busy ? 'Saving…' : 'Enroll student'}</button>
        </form>
      </section>
    </>
  )
}

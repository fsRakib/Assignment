import { useState, type FormEvent } from 'react'
import { api } from '../api/endpoints'
import { errorMessage } from '../api/client'
import type { Course, Program } from '../api/types'
import { useBranch } from '../branch/branchContext'
import { Empty, ErrorBanner, Loading, SuccessBanner } from '../components/StatusMessages'
import { PageHead } from '../components/PageHead'
import { parseWholeTaka, taka } from '../lib/format'
import { useAsync, type AsyncState } from '../lib/useAsync'

export default function SetupPage() {
  const programs = useAsync(() => api.programs.list(), [])
  return (
    <>
      <PageHead title="Setup" subtitle="Branches, programs and course fees." />
      <BranchesCard />
      <NewProgramCard onCreated={programs.reload} />
      <ProgramsCard state={programs} />
    </>
  )
}

function BranchesCard() {
  const { branches, reload } = useBranch()
  const [name, setName] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState<string | null>(null)

  async function submit(e: FormEvent) {
    e.preventDefault()
    if (busy) return
    setBusy(true); setError(null); setDone(null)
    try {
      const b = await api.branches.create(name)
      await reload()
      setName('')
      setDone(`Branch "${b.name}" created (receipt prefix ${String(b.code).padStart(3, '0')}).`)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="card">
      <h2>Branches</h2>
      {error && <ErrorBanner message={error} />}
      {done && <SuccessBanner>{done}</SuccessBanner>}
      <form onSubmit={submit} className="row row-bottom">
        <label className="field" style={{ flex: 1, minWidth: 220 }}>
          <span>New branch name</span>
          <input value={name} onChange={e => setName(e.target.value)} maxLength={120} placeholder="e.g. Dhaka Main" />
        </label>
        <button className="btn btn-primary" disabled={busy || !name.trim()}>
          {busy ? 'Creating…' : 'Create branch'}
        </button>
      </form>
      {branches.length === 0 ? (
        <Empty>No branches yet. Create the first one above.</Empty>
      ) : (
        <table className="stack" style={{ marginTop: '1.25rem' }}>
          <thead><tr><th>Branch</th><th>Receipt prefix</th></tr></thead>
          <tbody>
            {branches.map(b => (
              <tr key={b.id}><td>{b.name}</td><td data-label="Receipt prefix">{String(b.code).padStart(3, '0')}</td></tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}

interface CourseRow { key: number; name: string; fee: string }

function NewProgramCard({ onCreated }: { onCreated: () => void }) {
  const [name, setName] = useState('')
  const [rows, setRows] = useState<CourseRow[]>([{ key: 1, name: '', fee: '' }])
  const [nextKey, setNextKey] = useState(2)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [done, setDone] = useState<string | null>(null)

  const update = (key: number, patch: Partial<CourseRow>) =>
    setRows(rs => rs.map(r => (r.key === key ? { ...r, ...patch } : r)))

  async function submit(e: FormEvent) {
    e.preventDefault()
    if (busy) return
    setError(null); setDone(null)

    const courses = rows.map(r => ({ name: r.name.trim(), fee: parseWholeTaka(r.fee) }))
    if (!name.trim()) return setError('Enter a program name.')
    if (courses.some(c => !c.name)) return setError('Every course needs a name.')
    if (courses.some(c => c.fee === null)) return setError('Every course fee must be a whole number of taka (no decimals).')

    setBusy(true)
    try {
      const p = await api.programs.create(name, courses as { name: string; fee: number }[])
      setName(''); setRows([{ key: nextKey, name: '', fee: '' }]); setNextKey(k => k + 1)
      setDone(`Program "${p.name}" created with ${p.courses.length} course(s).`)
      onCreated()
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="card">
      <h2>New program</h2>
      {error && <ErrorBanner message={error} />}
      {done && <SuccessBanner>{done}</SuccessBanner>}
      <form onSubmit={submit}>
        <label className="field" style={{ maxWidth: 460, marginBottom: '1.25rem' }}>
          <span>Program name</span>
          <input value={name} onChange={e => setName(e.target.value)} maxLength={160} placeholder="e.g. Web Development - Spring 2027 Batch" />
        </label>
        <div className="field"><span>Courses and fees</span></div>
        {rows.map((r, i) => (
          <div className="row" key={r.key} style={{ marginBottom: '.5rem' }}>
            <input aria-label={`Course ${i + 1} name`} placeholder="Course name (e.g. Frontend)" value={r.name}
              onChange={e => update(r.key, { name: e.target.value })} style={{ flex: 1, minWidth: 180 }} />
            <input aria-label={`Course ${i + 1} fee`} placeholder="Fee (৳)" inputMode="numeric" value={r.fee}
              onChange={e => update(r.key, { fee: e.target.value })} style={{ width: 130 }} />
            <button type="button" className="btn btn-small" disabled={rows.length === 1}
              onClick={() => setRows(rs => rs.filter(x => x.key !== r.key))}>Remove</button>
          </div>
        ))}
        <div className="row" style={{ marginTop: '.75rem' }}>
          <button type="button" className="btn" onClick={() => { setRows(rs => [...rs, { key: nextKey, name: '', fee: '' }]); setNextKey(k => k + 1) }}>
            + Add course
          </button>
          <button className="btn btn-primary" disabled={busy}>{busy ? 'Saving…' : 'Create program'}</button>
        </div>
      </form>
    </section>
  )
}

function ProgramsCard({ state: programs }: { state: AsyncState<Program[]> }) {
  return (
    <section className="card">
      <h2>Programs and course fees</h2>
      <p className="muted" style={{ marginTop: 0 }}>
        Changing a fee only affects students who enroll afterwards. Students already enrolled keep the fee they signed up with.
      </p>
      {programs.error && <ErrorBanner message={programs.error} onRetry={programs.reload} />}
      {programs.loading && !programs.data && <Loading />}
      {programs.data?.length === 0 && <Empty>No programs yet.</Empty>}
      {programs.data?.map(p => <ProgramBlock key={p.id} program={p} />)}
    </section>
  )
}

function ProgramBlock({ program }: { program: Program }) {
  return (
    <div style={{ marginBottom: '1.5rem' }}>
      <h2 style={{ marginBottom: '.25rem' }}>{program.name}</h2>
      <table className="stack">
        <thead><tr><th>Course</th><th className="num">Current fee</th><th style={{ width: 300 }}>Change fee</th></tr></thead>
        <tbody>{program.courses.map(c => <CourseFeeRow key={c.id} course={c} />)}</tbody>
      </table>
    </div>
  )
}

function CourseFeeRow({ course }: { course: Course }) {
  const [fee, setFee] = useState(String(course.fee))
  const [current, setCurrent] = useState(course.fee)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)

  const parsed = parseWholeTaka(fee)
  const dirty = parsed !== null && parsed !== current

  async function save() {
    if (busy || parsed === null) return
    setBusy(true); setError(null); setSaved(false)
    try {
      const c = await api.courses.updateFee(course.id, parsed)
      setCurrent(c.fee); setFee(String(c.fee)); setSaved(true)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <tr>
      <td>{course.name}</td>
      <td className="num">{taka(current)}</td>
      <td>
        <div className="row">
          <input aria-label={`New fee for ${course.name}`} inputMode="numeric" value={fee} style={{ width: 110 }}
            onChange={e => { setFee(e.target.value); setSaved(false) }} />
          <button className="btn btn-small" disabled={!dirty || busy} onClick={save}>{busy ? 'Saving…' : 'Save'}</button>
          {saved && <span className="badge badge-paid">Saved</span>}
        </div>
        {parsed === null && <div className="field-error">Whole taka only, no decimals.</div>}
        {error && <div className="field-error">{error}</div>}
      </td>
    </tr>
  )
}

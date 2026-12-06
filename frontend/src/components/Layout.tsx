import { NavLink, Outlet } from 'react-router-dom'
import { useBranch } from '../branch/branchContext'
import { ErrorBanner } from './StatusMessages'

const links = [
  { to: '/students', label: 'Students' },
  { to: '/enroll', label: 'Enroll' },
  { to: '/collections', label: 'Collections' },
  { to: '/setup', label: 'Setup' },
]

export default function Layout() {
  const { branches, selected, select, loading, error, reload } = useBranch()

  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-inner">
          <div className="brand"><span className="logo" aria-hidden>৳</span>Fee Ledger</div>
          <nav className="nav" aria-label="Main">
            {links.map(l => (
              <NavLink key={l.to} to={l.to} className={({ isActive }) => (isActive ? 'tab active' : 'tab')}>{l.label}</NavLink>
            ))}
          </nav>
          <label className="branch-picker">
            <span>Branch</span>
            <select
              value={selected?.id ?? ''}
              onChange={e => select(e.target.value)}
              disabled={loading || branches.length === 0}
              aria-label="Select your branch"
            >
              {branches.length === 0 && <option value="">{loading ? 'Loading…' : 'No branches yet'}</option>}
              {branches.map(b => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          </label>
        </div>
      </header>
      <main className="content">
        {error && <ErrorBanner message={error} onRetry={() => void reload()} />}
        <Outlet />
      </main>
    </div>
  )
}

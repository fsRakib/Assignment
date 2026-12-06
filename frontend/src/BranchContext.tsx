import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api } from './api/endpoints'
import { errorMessage } from './api/client'
import type { Branch } from './api/types'

const STORAGE_KEY = 'ledger.branchId'

interface BranchState {
  branches: Branch[]
  /** The cashier's branch. Payments and enrollments are recorded against it. */
  selected: Branch | undefined
  select: (id: string) => void
  reload: () => Promise<void>
  loading: boolean
  error: string | null
}

const Ctx = createContext<BranchState | null>(null)

export function BranchProvider({ children }: { children: ReactNode }) {
  const [branches, setBranches] = useState<Branch[]>([])
  const [selectedId, setSelectedId] = useState<string | null>(() => localStorage.getItem(STORAGE_KEY))
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)

  const reload = useCallback(async () => {
    try {
      setBranches(await api.branches.list())
      setError(null)
    } catch (e) {
      setError(errorMessage(e))
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => { void reload() }, [reload])

  const select = useCallback((id: string) => {
    setSelectedId(id)
    localStorage.setItem(STORAGE_KEY, id)
  }, [])

  const selected = useMemo(
    () => branches.find(b => b.id === selectedId) ?? branches[0],
    [branches, selectedId],
  )

  const value = useMemo(
    () => ({ branches, selected, select, reload, loading, error }),
    [branches, selected, select, reload, loading, error],
  )
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>
}

export function useBranch(): BranchState {
  const ctx = useContext(Ctx)
  if (!ctx) throw new Error('useBranch must be used inside <BranchProvider>')
  return ctx
}

import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api } from '../api/endpoints'
import { errorMessage } from '../api/client'
import type { Branch } from '../api/types'
import { BranchContext } from './branchContext'

const STORAGE_KEY = 'ledger.branchId'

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

  useEffect(() => {
    let cancelled = false
    api.branches.list()
      .then(list => { if (!cancelled) { setBranches(list); setError(null) } })
      .catch(e => { if (!cancelled) setError(errorMessage(e)) })
      .finally(() => { if (!cancelled) setLoading(false) })
    return () => { cancelled = true }
  }, [])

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
  return <BranchContext.Provider value={value}>{children}</BranchContext.Provider>
}

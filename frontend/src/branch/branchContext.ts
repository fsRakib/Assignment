import { createContext, useContext } from 'react'
import type { Branch } from '../api/types'

export interface BranchState {
  branches: Branch[]
  /** The cashier's branch. Payments and enrollments are recorded against it. */
  selected: Branch | undefined
  select: (id: string) => void
  reload: () => Promise<void>
  loading: boolean
  error: string | null
}

export const BranchContext = createContext<BranchState | null>(null)

export function useBranch(): BranchState {
  const ctx = useContext(BranchContext)
  if (!ctx) throw new Error('useBranch must be used inside <BranchProvider>')
  return ctx
}

import { useCallback, useEffect, useRef, useState } from 'react'
import { errorMessage } from '../api/client'

export interface AsyncState<T> {
  data: T | undefined
  error: string | null
  loading: boolean
  reload: () => void
}

/** Runs `fn` on mount and whenever `deps` change; ignores results from stale runs. */
export function useAsync<T>(fn: (signal: AbortSignal) => Promise<T>, deps: unknown[]): AsyncState<T> {
  const [data, setData] = useState<T>()
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [tick, setTick] = useState(0)
  const fnRef = useRef(fn)
  useEffect(() => { fnRef.current = fn })   // always call the latest closure, without re-running on every render

  useEffect(() => {
    const ctrl = new AbortController()
    // Showing the spinner when the inputs change is exactly what this effect is for.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setLoading(true)
    fnRef.current(ctrl.signal)
      .then(result => { if (!ctrl.signal.aborted) { setData(result); setError(null) } })
      .catch(e => { if (!ctrl.signal.aborted) setError(errorMessage(e)) })
      .finally(() => { if (!ctrl.signal.aborted) setLoading(false) })
    return () => ctrl.abort()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, tick])

  const reload = useCallback(() => setTick(t => t + 1), [])
  return { data, error, loading, reload }
}

import type { ReactNode } from 'react'

export function PageHead({ title, subtitle }: { title: string; subtitle?: ReactNode }) {
  return (
    <div className="page-head">
      <h1>{title}</h1>
      {subtitle && <p>{subtitle}</p>}
    </div>
  )
}

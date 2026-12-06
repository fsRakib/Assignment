import type { StudentAccount } from '../api/types'
import { taka } from '../lib/format'

/** Course-wise fee, discount and payable, plus the totals. Used after enrollment and on the details page. */
export default function AccountSummary({ account }: { account: StudentAccount }) {
  return (
    <div className="table-wrap">
      <table className="stack">
        <thead>
          <tr><th>Course</th><th className="num">Fee</th><th className="num">Discount</th><th className="num">Payable</th></tr>
        </thead>
        <tbody>
          {account.courses.map(c => (
            <tr key={c.courseId}>
              <td>{c.name}</td>
              <td data-label="Fee" className="num">{taka(c.fee)}</td>
              <td data-label="Discount" className="num">{taka(c.discount)}</td>
              <td data-label="Payable" className="num">{taka(c.payable)}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th>Total ({account.discountPercent}% discount)</th>
            <th data-label="Fee" className="num">{taka(account.totalFee)}</th>
            <th data-label="Discount" className="num">{taka(account.totalDiscount)}</th>
            <th data-label="Payable" className="num">{taka(account.totalPayable)}</th>
          </tr>
        </tfoot>
      </table>
    </div>
  )
}

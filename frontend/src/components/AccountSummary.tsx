import type { StudentAccount } from '../api/types'
import { taka } from '../lib/format'

/** Course-wise fee, discount and payable, plus the totals. Used after enrollment and on the details page. */
export default function AccountSummary({ account }: { account: StudentAccount }) {
  return (
    <>
      <table>
        <thead>
          <tr><th>Course</th><th className="num">Fee</th><th className="num">Discount</th><th className="num">Payable</th></tr>
        </thead>
        <tbody>
          {account.courses.map(c => (
            <tr key={c.courseId}>
              <td>{c.name}</td>
              <td className="num">{taka(c.fee)}</td>
              <td className="num">{taka(c.discount)}</td>
              <td className="num">{taka(c.payable)}</td>
            </tr>
          ))}
        </tbody>
        <tfoot>
          <tr>
            <th>Total ({account.discountPercent}% discount)</th>
            <th className="num">{taka(account.totalFee)}</th>
            <th className="num">{taka(account.totalDiscount)}</th>
            <th className="num">{taka(account.totalPayable)}</th>
          </tr>
        </tfoot>
      </table>
    </>
  )
}

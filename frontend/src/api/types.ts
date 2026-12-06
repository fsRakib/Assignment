// Mirrors the backend response shapes. All money is whole taka.

export interface Branch { id: string; name: string; code: number }
export interface Course { id: string; name: string; fee: number }
export interface Program { id: string; name: string; courses: Course[] }

export interface Reversal { id: string; reason: string; reversedAt: string }
export interface Payment {
  id: string
  receiptNumber: string
  amount: number
  receivedAt: string
  branchId: string
  branchName: string
  reversal: Reversal | null
}

export interface StudentCourse { courseId: string; name: string; fee: number; discount: number; payable: number }

export interface StudentAccount {
  id: string
  name: string
  mobile: string
  branchId: string
  branchName: string
  programId: string
  programName: string
  discountPercent: number
  totalFee: number
  totalDiscount: number
  totalPayable: number
  totalPaid: number
  due: number
  enrolledAt: string
  courses: StudentCourse[]
  payments: Payment[]
}

export interface StudentSummary {
  id: string
  name: string
  mobile: string
  branchId: string
  branchName: string
  programId: string
  programName: string
  totalPayable: number
  totalPaid: number
  due: number
}

export interface Receipt {
  id: string
  studentId: string
  receiptNumber: string
  amount: number
  receivedAt: string
  branchId: string
  branchName: string
  totalPayable: number
  totalPaid: number
  due: number
}

export interface ReversalResult {
  id: string
  paymentId: string
  receiptNumber: string
  amount: number
  reason: string
  reversedAt: string
  branchId: string
  totalPaid: number
  due: number
}

export interface CollectionPayment {
  paymentId: string
  receiptNumber: string
  studentId: string
  studentName: string
  amount: number
  receivedAt: string
}
export interface CollectionReversal {
  reversalId: string
  paymentId: string
  receiptNumber: string
  studentId: string
  studentName: string
  amount: number
  reason: string
  reversedAt: string
}
export interface DailyCollection {
  branchId: string
  branchName: string
  date: string
  paymentCount: number
  paymentsTotal: number
  reversalCount: number
  reversalsTotal: number
  netCollection: number
  payments: CollectionPayment[]
  reversals: CollectionReversal[]
}

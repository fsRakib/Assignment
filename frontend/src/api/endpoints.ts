import { request } from './client'
import type {
  Branch, Course, DailyCollection, Program, Receipt, ReversalResult, StudentAccount, StudentSummary,
} from './types'

export const api = {
  branches: {
    list: () => request<Branch[]>('/branches'),
    create: (name: string) => request<Branch>('/branches', { method: 'POST', body: { name } }),
  },
  programs: {
    list: () => request<Program[]>('/programs'),
    create: (name: string, courses: { name: string; fee: number }[]) =>
      request<Program>('/programs', { method: 'POST', body: { name, courses } }),
  },
  courses: {
    updateFee: (courseId: string, fee: number) =>
      request<Course>(`/courses/${courseId}`, { method: 'PATCH', body: { fee } }),
  },
  students: {
    list: (search: string, signal?: AbortSignal) =>
      request<StudentSummary[]>(`/students${search ? `?search=${encodeURIComponent(search)}` : ''}`, { signal }),
    get: (id: string) => request<StudentAccount>(`/students/${id}`),
    enroll: (body: {
      name: string; mobile: string; branchId: string; programId: string
      courseIds: string[]; discountPercent: number
    }) => request<StudentAccount>('/students', { method: 'POST', body }),
    pay: (
      studentId: string,
      body: { amount: number; branchId: string; receivedAt?: string },
      idempotencyKey: string,
    ) =>
      request<Receipt>(`/students/${studentId}/payments`, {
        method: 'POST', body, headers: { 'Idempotency-Key': idempotencyKey },
      }),
  },
  payments: {
    reverse: (paymentId: string, reason: string) =>
      request<ReversalResult>(`/payments/${paymentId}/reversal`, { method: 'POST', body: { reason } }),
  },
  collections: {
    daily: (branchId: string, date: string) =>
      request<DailyCollection>(`/branches/${branchId}/collections?date=${date}`),
  },
}

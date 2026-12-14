import { toMinor } from '@/lib/money'

export interface ReserveChangeInput {
  /** The category's approved reserve now. */
  categoryReserve: string
  /** Paid so far in the category. */
  paid: string
  /** Approved reserves across the claim (its total incurred). */
  approvedTotal: string
  /** The adjuster's authority limit, or null when unknown. */
  authorityLimit: string | null
  /** The new category total, in minor units. */
  newAmountMinor: number
}

export type ReserveChangeProblem = 'below-paid' | 'no-change'

export interface ReserveChangeAssessment {
  deltaMinor: number
  resultingTotalMinor: number
  /** Mirrors the API's rule: increases that take total incurred above the limit wait for the supervisor. */
  needsApproval: boolean
  problem: ReserveChangeProblem | null
}

/** What a reserve change will do, so the dialog can warn before the adjuster submits. The API decides for real. */
export function assessReserveChange(input: ReserveChangeInput): ReserveChangeAssessment {
  const current = toMinor(input.categoryReserve)
  const deltaMinor = input.newAmountMinor - current
  const resultingTotalMinor = toMinor(input.approvedTotal) + deltaMinor
  const limit = input.authorityLimit === null ? null : toMinor(input.authorityLimit)
  const problem: ReserveChangeProblem | null =
    input.newAmountMinor < toMinor(input.paid) ? 'below-paid' : deltaMinor === 0 ? 'no-change' : null
  return {
    deltaMinor,
    resultingTotalMinor,
    needsApproval: limit !== null && deltaMinor > 0 && resultingTotalMinor > limit,
    problem,
  }
}

import { describe, expect, it } from 'vitest'
import { assessReserveChange } from '@/features/financials/reserveChange'

const base = { categoryReserve: '10000.00', paid: '2000.00', approvedTotal: '15000.00', authorityLimit: '25000.00' }

describe('assessReserveChange', () => {
  it('stays within authority up to the limit exactly', () => {
    const result = assessReserveChange({ ...base, newAmountMinor: 2_000_000 })
    expect(result).toMatchObject({ deltaMinor: 1_000_000, resultingTotalMinor: 2_500_000, needsApproval: false, problem: null })
  })

  it('needs approval a penny over the limit', () => {
    expect(assessReserveChange({ ...base, newAmountMinor: 2_000_001 }).needsApproval).toBe(true)
  })

  it('never needs approval to reduce, even when already over the limit', () => {
    expect(assessReserveChange({ ...base, approvedTotal: '40000.00', newAmountMinor: 900_000 }).needsApproval).toBe(false)
  })

  it('flags amounts below what was paid, and no change', () => {
    expect(assessReserveChange({ ...base, newAmountMinor: 199_999 }).problem).toBe('below-paid')
    expect(assessReserveChange({ ...base, newAmountMinor: 1_000_000 }).problem).toBe('no-change')
  })
})

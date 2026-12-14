import { describe, expect, it } from 'vitest'
import { fromMinor, parseAmountInput, toMinor } from '@/lib/money'

describe('money', () => {
  it('converts decimal strings to minor units exactly', () => {
    expect(toMinor('12500.00')).toBe(1_250_000)
    expect(toMinor('0.1')).toBe(10)
    expect(toMinor('-3.05')).toBe(-305)
    expect(() => toMinor('1.005')).toThrow()
  })

  it('reads what an adjuster types', () => {
    expect(parseAmountInput('25,000')).toBe(2_500_000)
    expect(parseAmountInput(' 99.9 ')).toBe(9_990)
    expect(parseAmountInput('-5')).toBeNull()
    expect(parseAmountInput('12.345')).toBeNull()
    expect(parseAmountInput('')).toBeNull()
  })

  it('formats back to the API shape', () => {
    expect(fromMinor(1_250_005, 'GBP')).toEqual({ amount: '12500.05', currency: 'GBP' })
    expect(fromMinor(-305, 'EUR')).toEqual({ amount: '-3.05', currency: 'EUR' })
  })
})

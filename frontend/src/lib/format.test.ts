import { daysSince, formatMoney, formatRelative, formatSpan } from '@/lib/format'

describe('format', () => {
  it('formats money in the claim currency without float surprises', () => {
    expect(formatMoney({ amount: '1234.50', currency: 'GBP' })).toBe('£1,234.50')
    expect(formatMoney({ amount: '0.00', currency: 'EUR' })).toBe('€0.00')
    expect(formatMoney({ amount: '15000.10', currency: 'AUD' })).toBe('A$15,000.10')
  })

  it('counts whole days open', () => {
    const now = Date.parse('2026-12-14T12:00:00Z')
    expect(daysSince('2026-12-14T09:00:00Z', now)).toBe(0)
    expect(daysSince('2026-12-10T12:00:00Z', now)).toBe(4)
  })

  it('describes spans coarsely', () => {
    expect(formatSpan(20_000)).toBe('1 min')
    expect(formatSpan(5 * 3_600_000)).toBe('5 h')
    expect(formatSpan(-3 * 86_400_000)).toBe('3 d')
    expect(formatRelative('2026-12-14T11:59:30Z', Date.parse('2026-12-14T12:00:00Z'))).toBe('just now')
  })
})

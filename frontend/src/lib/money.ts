import type { Money } from '@/api/types'

// Amounts travel as decimal strings ("12500.00"). The few sums the UI needs (a live authority check) are done in
// whole minor units, so no floating-point rounding can make a warning appear or disappear by a penny.

/** "12500.5" → 1250050. Throws on anything that isn't a plain decimal with at most two places. */
export function toMinor(amount: string): number {
  const match = /^(-)?(\d+)(?:\.(\d{1,2}))?$/.exec(amount.trim())
  if (!match) throw new Error(`Not an amount: ${amount}`)
  const [, minus, whole, fraction = ''] = match
  const value = Number(whole) * 100 + Number(fraction.padEnd(2, '0'))
  return minus ? -value : value
}

/** Like toMinor, for what a user typed; null when it isn't a valid amount. Allows thousands separators. */
export function parseAmountInput(text: string): number | null {
  const cleaned = text.replace(/[,\s]/g, '')
  if (!/^\d+(\.\d{1,2})?$/.test(cleaned)) return null
  return toMinor(cleaned)
}

export function fromMinor(minor: number, currency: string): Money {
  const sign = minor < 0 ? '-' : ''
  const abs = Math.abs(minor)
  return { amount: `${sign}${Math.trunc(abs / 100)}.${String(abs % 100).padStart(2, '0')}`, currency }
}

/** The decimal string the API expects for a request body, e.g. 1250050 → 12500.5 as a JSON number. */
export function minorToNumber(minor: number): number {
  return minor / 100
}

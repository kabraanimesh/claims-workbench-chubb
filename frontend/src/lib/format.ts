import type { Money } from '@/api/types'

// Fixed locale so every adjuster sees the same separators; the currency symbol follows the claim's market.
const LOCALE = 'en-GB'
const moneyFormatters = new Map<string, Intl.NumberFormat>()

/** Display only. Amounts travel as decimal strings; the little arithmetic the UI does lives in lib/money. */
export function formatMoney(money: Money): string {
  let formatter = moneyFormatters.get(money.currency)
  if (!formatter) {
    formatter = new Intl.NumberFormat(LOCALE, { style: 'currency', currency: money.currency })
    moneyFormatters.set(money.currency, formatter)
  }
  return formatter.format(Number(money.amount))
}

const MINUTE = 60_000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR

/** Whole days since a timestamp (0 on the day itself). */
export function daysSince(iso: string, now = Date.now()): number {
  return Math.max(0, Math.floor((now - Date.parse(iso)) / DAY))
}

/** A span like "45 min", "5 h" or "3 d" — coarse on purpose, for scanning a list. */
export function formatSpan(ms: number): string {
  const abs = Math.abs(ms)
  if (abs < HOUR) return `${Math.max(1, Math.round(abs / MINUTE))} min`
  if (abs < DAY) return `${Math.round(abs / HOUR)} h`
  return `${Math.round(abs / DAY)} d`
}

export function formatRelative(iso: string, now = Date.now()): string {
  const diff = now - Date.parse(iso)
  if (diff < MINUTE) return 'just now'
  return `${formatSpan(diff)} ago`
}

const dateTime = new Intl.DateTimeFormat(LOCALE, { dateStyle: 'medium', timeStyle: 'short' })

export function formatDateTime(iso: string): string {
  return dateTime.format(new Date(iso))
}

const date = new Intl.DateTimeFormat(LOCALE, { dateStyle: 'medium' })

export function formatDate(iso: string): string {
  return date.format(new Date(iso))
}

/** One line for an address, skipping the parts that are missing. */
export function formatAddress(address: {
  line1: string | null
  line2: string | null
  city: string | null
  region: string | null
  postalCode: string | null
  countryCode: string | null
}): string {
  return [address.line1, address.line2, address.city, address.region, address.postalCode, address.countryCode]
    .filter((part): part is string => Boolean(part && part.trim()))
    .join(', ')
}

/** 1536 → "1.5 KB". Binary units, as file managers show them. */
export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  const units = ['KB', 'MB', 'GB']
  let value = bytes / 1024
  let unit = 0
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024
    unit += 1
  }
  return `${value >= 10 ? Math.round(value) : Math.round(value * 10) / 10} ${units[unit]}`
}

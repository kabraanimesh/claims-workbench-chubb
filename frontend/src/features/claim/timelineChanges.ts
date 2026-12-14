import { formatDateTime } from '@/lib/format'

type Scalar = string | number | boolean | null

/** "PendingWith" → "Pending with". */
function humanize(value: string) {
  const spaced = value.replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase()
  return spaced.charAt(0).toUpperCase() + spaced.slice(1)
}

// Audit field names that read better under the name the screens use.
const FIELD_LABELS: Record<string, string> = { SlaDueAt: 'Next action due' }

const ISO_DATE_TIME = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}/

function show(value: Scalar | undefined) {
  if (value === null || value === undefined || value === '') return '—'
  if (typeof value === 'string' && ISO_DATE_TIME.test(value) && !Number.isNaN(Date.parse(value))) return formatDateTime(value)
  return typeof value === 'string' ? (/^[A-Z][a-zA-Z]+$/.test(value) ? humanize(value) : value) : String(value)
}

function asObject(value: unknown): Record<string, unknown> | null {
  return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : null
}

/** The fields that changed between before and after; for a creation, the fields that were set. */
export function changedFields(before: unknown, after: unknown): { field: string; from: string | null; to: string }[] {
  const b = asObject(before)
  const a = asObject(after)
  if (!a) return []
  const isScalar = (value: unknown): value is Scalar => value === null || ['string', 'number', 'boolean'].includes(typeof value)
  return Object.keys(a)
    .filter((key) => isScalar(a[key]) && (!b || b[key] !== a[key]))
    .map((key) => ({
      field: FIELD_LABELS[key] ?? humanize(key),
      from: b ? show(b[key] as Scalar | undefined) : null,
      to: show(a[key] as Scalar),
    }))
}

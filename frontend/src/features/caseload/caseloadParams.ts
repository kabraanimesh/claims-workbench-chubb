import type {
  CaseloadSortField,
  CaseloadView,
  ClaimPriority,
  ClaimStatus,
  LineOfBusiness,
  SlaState,
  SortDirection,
} from '@/api/types'

/** Everything that selects a caseload page. Lives in the URL (DESIGN §2.5): shareable, survives refresh. */
export interface CaseloadParams {
  view: CaseloadView
  status: ClaimStatus[]
  priority: ClaimPriority[]
  lineOfBusiness: LineOfBusiness | null
  sla: NonNullable<SlaState> | null
  q: string
  sortBy: CaseloadSortField
  sortDirection: SortDirection
  page: number
  pageSize: number
}

export const VIEWS: CaseloadView[] = ['MyActions', 'WaitingOnOthers', 'All']
export const STATUSES: ClaimStatus[] = ['Registered', 'InReview', 'AwaitingInfo', 'Approved', 'Settled', 'Declined', 'Closed']
export const PRIORITIES: ClaimPriority[] = ['Urgent', 'High', 'Normal', 'Low']
export const LINES_OF_BUSINESS: LineOfBusiness[] = ['Motor', 'Property']
export const SLA_STATES: NonNullable<SlaState>[] = ['Breached', 'DueSoon', 'OnTrack']
export const SORT_FIELDS: CaseloadSortField[] = ['SlaDueAt', 'Priority', 'Status', 'ReportedAt', 'UpdatedAt', 'ClaimNumber', 'Outstanding']
export const PAGE_SIZES = [25, 50, 100]

export const DEFAULT_PARAMS: CaseloadParams = {
  view: 'MyActions',
  status: [],
  priority: [],
  lineOfBusiness: null,
  sla: null,
  q: '',
  // Most urgent first: the next action that falls due.
  sortBy: 'SlaDueAt',
  sortDirection: 'Asc',
  page: 1,
  pageSize: 25,
}

function oneOf<T extends string>(allowed: readonly T[], value: string | null): T | null {
  return value !== null && (allowed as readonly string[]).includes(value) ? (value as T) : null
}

function manyOf<T extends string>(allowed: readonly T[], values: string[]): T[] {
  // Keep the canonical order and drop duplicates, so equal filters give equal query keys.
  return allowed.filter((value) => values.includes(value))
}

function positiveInt(value: string | null): number | null {
  const parsed = value === null ? NaN : Number(value)
  return Number.isInteger(parsed) && parsed > 0 ? parsed : null
}

/** Reads the URL leniently: anything unknown or malformed falls back to the default instead of erroring. */
export function parseCaseloadParams(search: URLSearchParams): CaseloadParams {
  const pageSize = positiveInt(search.get('pageSize'))
  return {
    view: oneOf(VIEWS, search.get('view')) ?? DEFAULT_PARAMS.view,
    status: manyOf(STATUSES, search.getAll('status')),
    priority: manyOf(PRIORITIES, search.getAll('priority')),
    lineOfBusiness: oneOf(LINES_OF_BUSINESS, search.get('lob')),
    sla: oneOf(SLA_STATES, search.get('sla')),
    q: (search.get('q') ?? '').trim().slice(0, 100),
    sortBy: oneOf(SORT_FIELDS, search.get('sort')) ?? DEFAULT_PARAMS.sortBy,
    sortDirection: oneOf<SortDirection>(['Asc', 'Desc'], search.get('dir')) ?? DEFAULT_PARAMS.sortDirection,
    page: positiveInt(search.get('page')) ?? DEFAULT_PARAMS.page,
    pageSize: pageSize !== null && PAGE_SIZES.includes(pageSize) ? pageSize : DEFAULT_PARAMS.pageSize,
  }
}

/** Writes only what differs from the defaults, so the plain caseload stays at a clean /claims. */
export function toSearchParams(params: CaseloadParams): URLSearchParams {
  const search = new URLSearchParams()
  if (params.view !== DEFAULT_PARAMS.view) search.set('view', params.view)
  for (const status of params.status) search.append('status', status)
  for (const priority of params.priority) search.append('priority', priority)
  if (params.lineOfBusiness) search.set('lob', params.lineOfBusiness)
  if (params.sla) search.set('sla', params.sla)
  if (params.q) search.set('q', params.q)
  if (params.sortBy !== DEFAULT_PARAMS.sortBy || params.sortDirection !== DEFAULT_PARAMS.sortDirection) {
    search.set('sort', params.sortBy)
    search.set('dir', params.sortDirection)
  }
  if (params.page !== DEFAULT_PARAMS.page) search.set('page', String(params.page))
  if (params.pageSize !== DEFAULT_PARAMS.pageSize) search.set('pageSize', String(params.pageSize))
  return search
}

/** The API's query string (names as in the OpenAPI contract). */
export function toApiQuery(params: CaseloadParams): string {
  const query = new URLSearchParams({
    View: params.view,
    SortBy: params.sortBy,
    SortDirection: params.sortDirection,
    Page: String(params.page),
    PageSize: String(params.pageSize),
  })
  for (const status of params.status) query.append('Status', status)
  for (const priority of params.priority) query.append('Priority', priority)
  if (params.lineOfBusiness) query.set('LineOfBusiness', params.lineOfBusiness)
  if (params.sla) query.set('Sla', params.sla)
  if (params.q) query.set('Q', params.q)
  return query.toString()
}

export function hasFilters(params: CaseloadParams): boolean {
  return params.status.length > 0 || params.priority.length > 0 || params.lineOfBusiness !== null || params.sla !== null || params.q !== ''
}

/** Any change to what is shown starts again at page 1; only paging itself keeps the page. */
export function withChanges(params: CaseloadParams, changes: Partial<CaseloadParams>): CaseloadParams {
  const next = { ...params, ...changes }
  if (!('page' in changes)) next.page = 1
  return next
}

import {
  DEFAULT_PARAMS,
  parseCaseloadParams,
  toApiQuery,
  toSearchParams,
  withChanges,
} from '@/features/caseload/caseloadParams'

const parse = (query: string) => parseCaseloadParams(new URLSearchParams(query))

describe('caseload params', () => {
  it('defaults to my actions, most urgent first, and keeps that URL clean', () => {
    expect(parse('')).toEqual(DEFAULT_PARAMS)
    expect(toSearchParams(DEFAULT_PARAMS).toString()).toBe('')
  })

  it('round-trips every filter through the URL', () => {
    const params = withChanges(DEFAULT_PARAMS, {
      view: 'All',
      status: ['Registered', 'InReview'],
      priority: ['Urgent'],
      lineOfBusiness: 'Property',
      sla: 'Breached',
      q: 'smith',
      sortBy: 'Outstanding',
      sortDirection: 'Desc',
      pageSize: 50,
    })
    expect(parseCaseloadParams(toSearchParams({ ...params, page: 3 }))).toEqual({ ...params, page: 3 })
  })

  it('ignores unknown or malformed values instead of failing', () => {
    const params = parse('view=Everything&status=Lost&status=InReview&status=InReview&page=-2&pageSize=7&sort=Colour&lob=Boat')
    expect(params).toEqual({ ...DEFAULT_PARAMS, status: ['InReview'] })
  })

  it('puts multi-select filters in a canonical order, so equal filters share a cache entry', () => {
    expect(parse('status=Closed&status=Registered').status).toEqual(['Registered', 'Closed'])
  })

  it('returns to page 1 when anything but the page changes', () => {
    const onPage4 = { ...DEFAULT_PARAMS, page: 4 }
    expect(withChanges(onPage4, { sla: 'Breached' }).page).toBe(1)
    expect(withChanges(onPage4, { page: 5 }).page).toBe(5)
  })

  it('builds the API query with the contract parameter names', () => {
    const query = new URLSearchParams(
      toApiQuery({ ...DEFAULT_PARAMS, status: ['InReview', 'AwaitingInfo'], sla: 'DueSoon', q: 'AB12' }),
    )
    expect(query.get('View')).toBe('MyActions')
    expect(query.getAll('Status')).toEqual(['InReview', 'AwaitingInfo'])
    expect(query.get('Sla')).toBe('DueSoon')
    expect(query.get('Q')).toBe('AB12')
    expect(query.get('SortBy')).toBe('SlaDueAt')
    expect(query.get('Page')).toBe('1')
    expect(query.has('LineOfBusiness')).toBe(false)
  })
})

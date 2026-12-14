import { changedFields } from '@/features/claim/timelineChanges'
import { formatDateTime } from '@/lib/format'

describe('timeline changes', () => {
  it('lists only the fields that changed, humanised', () => {
    expect(changedFields({ Status: 'Registered', PendingWith: 'Adjuster', Version: 0 }, { Status: 'InReview', PendingWith: 'Adjuster', Version: 1 })).toEqual([
      { field: 'Status', from: 'Registered', to: 'In review' },
      { field: 'Version', from: '0', to: '1' },
    ])
  })

  it('lists what was set when there is no before', () => {
    expect(changedFields(null, { Body: 'Called the garage.', Ignored: { nested: true } })).toEqual([
      { field: 'Body', from: null, to: 'Called the garage.' },
    ])
  })

  it('formats timestamps and uses screen names for audit fields', () => {
    const [change] = changedFields({ SlaDueAt: '2027-01-02T09:55:59.999996+00:00' }, { SlaDueAt: '2027-01-03T08:15:50.7637206+00:00' })
    expect(change?.field).toBe('Next action due')
    expect(change?.from).toBe(formatDateTime('2027-01-02T09:55:59.999996+00:00'))
    expect(change?.to).not.toContain('T08:15')
  })

  it('has nothing to show without an after object', () => {
    expect(changedFields({ Status: 'Registered' }, null)).toEqual([])
    expect(changedFields(null, ['not', 'an', 'object'])).toEqual([])
  })
})

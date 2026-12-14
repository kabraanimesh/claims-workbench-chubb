import { describe, expect, it } from 'vitest'
import type { ClaimMessage } from '@/api/types'
import { deliveryNote } from '@/features/partners/deliveryNote'

const base = { attemptCount: 0, maxAttempts: 5, deliveredAt: null } as unknown as ClaimMessage

describe('deliveryNote', () => {
  it('says where delivery stands', () => {
    expect(deliveryNote({ ...base, status: 'Queued' })).toBe('Waiting to be sent')
    expect(deliveryNote({ ...base, status: 'Sending', attemptCount: 2 })).toBe('Attempt 2 of 5 failed, retrying')
    expect(deliveryNote({ ...base, status: 'Failed', attemptCount: 1 })).toBe('Not delivered after 1 attempt')
    expect(deliveryNote({ ...base, status: 'Failed', attemptCount: 5 })).toBe('Not delivered after 5 attempts')
  })
})

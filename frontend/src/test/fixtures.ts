import type { CaseloadPage, ClaimListItem, CurrentUser } from '@/api/types'
import { session } from '@/auth/session'

export const adjuster: CurrentUser = {
  id: '00000000-0000-0000-0000-000000000001',
  username: 'gb.adjuster1',
  displayName: 'Erika Ferry',
  email: 'erika.ferry@example.com',
  role: 'Adjuster',
  marketCode: 'GB',
  marketName: 'United Kingdom',
  currency: 'GBP',
  reserveAuthorityLimit: { amount: '25000.00', currency: 'GBP' },
  supervisor: { id: '00000000-0000-0000-0000-000000000009', displayName: 'Sam Supervisor' },
}

export function signIn(user: CurrentUser = adjuster) {
  session.start({ token: 'test-token', expiresAt: new Date(Date.now() + 3_600_000).toISOString(), user })
}

let sequence = 0

export function claim(overrides: Partial<ClaimListItem> = {}): ClaimListItem {
  sequence += 1
  return {
    id: `00000000-0000-0000-0001-${String(sequence).padStart(12, '0')}`,
    claimNumber: `CLM-GB-2026-${String(sequence).padStart(5, '0')}`,
    policyholderName: `Policyholder ${sequence}`,
    policyNumber: `POL-${sequence}`,
    lineOfBusiness: 'Motor',
    lossCause: 'Collision',
    insuredItem: 'Ford Focus · AB12 CDE',
    status: 'InReview',
    pendingWith: 'Adjuster',
    priority: 'Normal',
    reportedAt: new Date(Date.now() - 5 * 86_400_000).toISOString(),
    slaDueAt: new Date(Date.now() + 3 * 86_400_000).toISOString(),
    slaState: 'OnTrack',
    outstanding: { amount: '1250.00', currency: 'GBP' },
    hasPendingReserve: false,
    assignedAdjusterName: 'Erika Ferry',
    updatedAt: new Date(Date.now() - 2 * 3_600_000).toISOString(),
    ...overrides,
  }
}

export function caseloadPage(items: ClaimListItem[], overrides: Partial<CaseloadPage> = {}): CaseloadPage {
  return {
    items,
    page: 1,
    pageSize: 25,
    totalCount: items.length,
    counts: { myActions: 16, waitingOnOthers: 7, all: 25 },
    ...overrides,
  }
}

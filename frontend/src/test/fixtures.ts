import type { CaseloadPage, ClaimDetail, ClaimListItem, CurrentUser } from '@/api/types'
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

export function claimDetail(overrides: Partial<ClaimDetail> = {}): ClaimDetail {
  const gbp = (amount: string) => ({ amount, currency: 'GBP' })
  const address = { line1: '1 High Street', line2: null, city: 'Leeds', region: null, postalCode: 'LS1 1AA', countryCode: 'GB' }
  return {
    id: 'c1a1m000-0000-0000-0000-000000000001',
    claimNumber: 'CLM-GB-2026-00042',
    sourceSystem: 'Guidewire',
    externalReference: 'GW-42',
    marketCode: 'GB',
    lineOfBusiness: 'Motor',
    currency: 'GBP',
    status: 'Registered',
    pendingWith: 'Adjuster',
    priority: 'High',
    reportedAt: new Date(Date.now() - 4 * 86_400_000).toISOString(),
    slaDueAt: new Date(Date.now() + 2 * 86_400_000).toISOString(),
    slaState: 'OnTrack',
    closedAt: null,
    updatedAt: new Date(Date.now() - 3_600_000).toISOString(),
    version: 1,
    canEdit: true,
    assignedAdjuster: { id: adjuster.id, displayName: adjuster.displayName },
    policy: {
      id: 'p1',
      policyNumber: 'POL-GB-0042',
      status: 'Active',
      effectiveFrom: '2026-01-01T00:00:00Z',
      effectiveTo: '2026-12-31T00:00:00Z',
      sumInsured: gbp('25000.00'),
      excess: gbp('250.00'),
      coverages: [{ name: 'Own damage', limit: gbp('25000.00'), excess: gbp('250.00') }],
    },
    policyholder: { id: 'ph1', kind: 'Person', fullName: 'Jane Smith', email: 'jane@example.com', phone: null, address },
    lossEvent: {
      occurredAt: new Date(Date.now() - 5 * 86_400_000).toISOString(),
      cause: 'Collision',
      description: 'Rear-ended at a junction.',
      location: address,
      policeReportRef: null,
    },
    insuredItems: [
      {
        id: 'i1',
        itemType: 'Vehicle',
        description: '2021 Ford Focus',
        vehicle: { vin: null, registrationPlate: 'AB12 CDE', make: 'Ford', model: 'Focus', year: 2021, mileage: 30_000 },
        property: null,
      },
    ],
    parties: [{ id: 'pa1', role: 'ThirdParty', name: 'Tom Jones', email: null, phone: '0113 000 000' }],
    financials: {
      approvedReserve: gbp('5000.00'),
      pendingReserve: gbp('0.00'),
      paid: gbp('0.00'),
      outstanding: gbp('5000.00'),
      hasPendingReserve: false,
      categories: [],
      pendingChanges: [],
    },
    allowedTransitions: [
      { to: 'InReview', label: 'Start review', requiresReason: false, isAllowed: true, blockedReason: null },
      { to: 'Declined', label: 'Decline', requiresReason: true, isAllowed: true, blockedReason: null },
    ],
    currentRepair: null,
    ...overrides,
  }
}

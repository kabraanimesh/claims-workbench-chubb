import type { CaseloadView, ClaimPriority, ClaimStatus, LineOfBusiness, PendingWith, SlaState } from '@/api/types'

// Display labels for contract enums. Records keyed by the union make a new enum value a compile error here.
export const statusLabels: Record<ClaimStatus, string> = {
  Registered: 'Registered',
  InReview: 'In review',
  AwaitingInfo: 'Awaiting info',
  Approved: 'Approved',
  Settled: 'Settled',
  Declined: 'Declined',
  Closed: 'Closed',
}

export const priorityLabels: Record<ClaimPriority, string> = {
  Urgent: 'Urgent',
  High: 'High',
  Normal: 'Normal',
  Low: 'Low',
}

export const pendingWithLabels: Record<PendingWith, string> = {
  Adjuster: 'Adjuster',
  Supervisor: 'Supervisor',
  Claimant: 'Claimant',
  Repairer: 'Repairer',
}

export const lineOfBusinessLabels: Record<LineOfBusiness, string> = {
  Motor: 'Motor',
  Property: 'Property',
}

export const slaLabels: Record<NonNullable<SlaState>, string> = {
  Breached: 'SLA breached',
  DueSoon: 'Due within 48 h',
  OnTrack: 'On track',
}

export const viewLabels: Record<CaseloadView, string> = {
  MyActions: 'My actions',
  WaitingOnOthers: 'Waiting on others',
  All: 'All my claims',
}

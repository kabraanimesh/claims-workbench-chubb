import type { AssignmentStatus, MessageStatus, RepairerSpecialism } from '@/api/types'
import type { CaseloadView, ClaimPriority, ClaimStatus, DocumentCategory, LineOfBusiness, LossCause, PartyRole, PendingWith, ReserveCategory, ReserveStatus, SlaState } from '@/api/types'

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

export const lossCauseLabels: Record<LossCause, string> = {
  Collision: 'Collision',
  Theft: 'Theft',
  Fire: 'Fire',
  Flood: 'Flood',
  Storm: 'Storm',
  EscapeOfWater: 'Escape of water',
  Vandalism: 'Vandalism',
  Other: 'Other',
}

export const partyRoleLabels: Record<PartyRole, string> = {
  Policyholder: 'Policyholder',
  Driver: 'Driver',
  ThirdParty: 'Third party',
  Witness: 'Witness',
}

/** Who the claim is waiting on, phrased for the banner. */
export const waitingOnLabels: Record<PendingWith, string> = {
  Adjuster: 'You',
  Supervisor: 'Supervisor approval',
  Claimant: 'The claimant',
  Repairer: 'The repairer',
}

export const reserveCategoryLabels: Record<ReserveCategory, string> = {
  OwnDamage: 'Own damage',
  ThirdPartyProperty: 'Third-party property',
  ThirdPartyInjury: 'Third-party injury',
  PropertyDamage: 'Property damage',
  Expenses: 'Expenses',
}

export const reserveStatusLabels: Record<ReserveStatus, string> = {
  Approved: 'Approved',
  PendingApproval: 'Awaiting supervisor',
  Rejected: 'Rejected',
}

export const documentCategoryLabels: Record<DocumentCategory, string> = {
  Photo: 'Photo',
  Estimate: 'Estimate',
  Invoice: 'Invoice',
  PoliceReport: 'Police report',
  Correspondence: 'Correspondence',
  Other: 'Other',
}

export const assignmentStatusLabels: Record<AssignmentStatus, string> = {
  Assigned: 'Assigned',
  Accepted: 'Accepted',
  InProgress: 'Repair in progress',
  Completed: 'Completed',
  Cancelled: 'Cancelled',
}

export const specialismLabels: Record<RepairerSpecialism, string> = {
  Motor: 'Motor',
  Property: 'Property',
  Both: 'Motor and property',
}

export const messageStatusLabels: Record<MessageStatus, string> = {
  Queued: 'Queued',
  Sending: 'Sending',
  Delivered: 'Delivered',
  Failed: 'Failed',
}

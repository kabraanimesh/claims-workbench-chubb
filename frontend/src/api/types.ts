import type { components } from '@/api/schema'

// Friendly names for the generated contract types (src/api/schema.d.ts is generated — never edit it).
type Schemas = components['schemas']

export type Money = Schemas['MoneyDto']
export type CurrentUser = Schemas['CurrentUserDto']
export type LoginRequest = Schemas['LoginRequestDto']
export type LoginResponse = Schemas['LoginResponseDto']
export type CaseloadPage = Schemas['CaseloadPageDto']
export type ClaimListItem = Schemas['ClaimListItemDto']
export type CaseloadView = Schemas['CaseloadView']
export type CaseloadSortField = Schemas['CaseloadSortField']
export type SortDirection = Schemas['SortDirection']
export type ClaimStatus = Schemas['ClaimStatus']
export type ClaimPriority = Schemas['ClaimPriority']
export type PendingWith = Schemas['PendingWith']
export type LineOfBusiness = Schemas['LineOfBusiness']
export type SlaState = Schemas['SlaState']
export type UserRole = Schemas['UserRole']

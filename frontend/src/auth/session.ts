import { useSyncExternalStore } from 'react'
import type { CurrentUser } from '@/api/types'

export interface Session {
  token: string
  expiresAt: string
  user: CurrentUser
}

export type SessionEndReason = 'signed-out' | 'expired'

const STORAGE_KEY = 'claims-workbench.session'

// Token kept in memory and sessionStorage (DESIGN §2.5): survives a refresh, gone when the tab closes,
// never shared across tabs. With SSO this becomes the IdP's session (ADR 0009).
let current: Session | null = null
let endReason: SessionEndReason | null = null
let expiryTimer: ReturnType<typeof setTimeout> | undefined
const listeners = new Set<() => void>()

function emit() {
  for (const listener of listeners) listener()
}

function isExpired(value: Session) {
  return Date.parse(value.expiresAt) <= Date.now()
}

function scheduleExpiry(value: Session) {
  clearTimeout(expiryTimer)
  const ms = Date.parse(value.expiresAt) - Date.now()
  // setTimeout overflows above ~24.8 days; tokens live hours, but stay safe.
  if (ms > 0 && ms < 2_147_000_000) expiryTimer = setTimeout(() => session.end('expired'), ms)
}

function restore() {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY)
    const stored = raw ? (JSON.parse(raw) as Session) : null
    if (stored && !isExpired(stored)) {
      current = stored
      scheduleExpiry(stored)
    } else if (stored) {
      sessionStorage.removeItem(STORAGE_KEY)
    }
  } catch {
    current = null
  }
}

restore()

export const session = {
  get: (): Session | null => current,
  getToken: (): string | null => current?.token ?? null,
  /** Why the last session ended, so the login page can say "your session expired". */
  lastEndReason: (): SessionEndReason | null => endReason,

  start(value: Session) {
    current = value
    endReason = null
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(value))
    scheduleExpiry(value)
    emit()
  },

  end(reason: SessionEndReason) {
    if (!current) return
    current = null
    endReason = reason
    clearTimeout(expiryTimer)
    sessionStorage.removeItem(STORAGE_KEY)
    emit()
  },

  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },

  /** Tests only: forget everything, including the restored session. */
  reset() {
    current = null
    endReason = null
    clearTimeout(expiryTimer)
    sessionStorage.removeItem(STORAGE_KEY)
  },
}

export function useSession(): Session | null {
  return useSyncExternalStore(session.subscribe, session.get)
}

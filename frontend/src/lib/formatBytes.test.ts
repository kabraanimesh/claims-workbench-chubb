import { describe, expect, it } from 'vitest'
import { formatBytes } from '@/lib/format'

describe('formatBytes', () => {
  it('uses binary units with one decimal below ten', () => {
    expect(formatBytes(512)).toBe('512 B')
    expect(formatBytes(1536)).toBe('1.5 KB')
    expect(formatBytes(245_760)).toBe('240 KB')
    expect(formatBytes(20 * 1024 * 1024)).toBe('20 MB')
  })
})

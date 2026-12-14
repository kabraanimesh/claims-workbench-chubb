import type { ClaimMessage } from '@/api/types'
import { formatDateTime } from '@/lib/format'

/** One line under the status chip saying where delivery stands. */
export function deliveryNote(message: ClaimMessage): string | null {
  switch (message.status) {
    case 'Queued':
      return 'Waiting to be sent'
    case 'Sending':
      return message.attemptCount > 0
        ? `Attempt ${message.attemptCount} of ${message.maxAttempts} failed, retrying`
        : 'Sending'
    case 'Delivered':
      return message.deliveredAt ? `Delivered ${formatDateTime(message.deliveredAt)}` : null
    case 'Failed':
      return `Not delivered after ${message.attemptCount} ${message.attemptCount === 1 ? 'attempt' : 'attempts'}`
  }
}

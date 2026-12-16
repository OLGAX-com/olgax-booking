import type { PublicServiceItem } from "./publicBookingApi"

/**
 * Steps in the public guest booking wizard (`M2-F01` / `M2-F02` / `M2-F03`).
 */
export type BookingWizardStep = 1 | 2 | 3 | 4

/**
 * Ordered service + staff preference chosen by a guest in Steps 1–2.
 * `staffMemberId: null` represents "Any available staff".
 */
export interface SelectedBookingService {
  service: PublicServiceItem
  staffMemberId: string | null
  staffMemberName: string | null
}

/**
 * Formats minute counts into a compact human-readable label (e.g., `30 min`, `1h 15m`).
 */
export function formatDurationLabel(durationMinutes: number): string {
  const total = Math.max(0, Math.round(durationMinutes))
  if (total < 60) {
    return `${total} min`
  }

  const hours = Math.floor(total / 60)
  const mins = total % 60
  return mins > 0 ? `${hours}h ${mins}m` : `${hours}h`
}

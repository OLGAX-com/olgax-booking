import type {
  AvailabilitySlotDto,
  PublicServiceItem,
} from "./publicBookingApi"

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
 * Chosen bookable slot and its authoritative business timezone from Step 3 (`OLGAXBOOK-33`).
 */
export interface SelectedBookingSlot {
  date: string
  businessTimeZoneId: string
  slot: AvailabilitySlotDto
}

/**
 * Returns today's calendar date (or offset days) formatted as `YYYY-MM-DD` in browser-local calendar.
 */
export function getLocalDateIso(offsetDays = 0): string {
  const d = new Date()
  d.setDate(d.getDate() + offsetDays)
  const year = String(d.getFullYear())
  const month = String(d.getMonth() + 1).padStart(2, "0")
  const day = String(d.getDate()).padStart(2, "0")
  return `${year}-${month}-${day}`
}

/**
 * Steps a `YYYY-MM-DD` date string cleanly in UTC calendar math without timezone shift bugs.
 */
export function addDaysToIsoDate(dateIso: string, deltaDays: number): string {
  const parts = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateIso.trim())
  if (!parts) {
    return getLocalDateIso(deltaDays)
  }

  const utcDate = new Date(
    Date.UTC(Number(parts[1]), Number(parts[2]) - 1, Number(parts[3]) + deltaDays)
  )
  const year = String(utcDate.getUTCFullYear())
  const month = String(utcDate.getUTCMonth() + 1).padStart(2, "0")
  const day = String(utcDate.getUTCDate()).padStart(2, "0")
  return `${year}-${month}-${day}`
}

/**
 * Formats compact weekday / day / month labels for quick-date chips from a `YYYY-MM-DD` string.
 */
export function getQuickDateChipLabels(dateIso: string): {
  weekday: string
  dayNumber: string
  monthShort: string
} {
  const parts = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateIso.trim())
  if (!parts) {
    return { weekday: "", dayNumber: dateIso, monthShort: "" }
  }

  const utcAnchor = new Date(
    Date.UTC(Number(parts[1]), Number(parts[2]) - 1, Number(parts[3]))
  )

  return {
    weekday: new Intl.DateTimeFormat(undefined, {
      weekday: "short",
      timeZone: "UTC",
    }).format(utcAnchor),
    dayNumber: String(Number(parts[3])),
    monthShort: new Intl.DateTimeFormat(undefined, {
      month: "short",
      timeZone: "UTC",
    }).format(utcAnchor),
  }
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

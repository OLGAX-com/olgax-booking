import type {
  AvailabilitySlotDto,
  PublicAppointmentConfirmationResponse,
  PublicServiceItem,
} from "./publicBookingApi"

/**
 * Steps in the public guest booking wizard (`B02`–`B06`).
 */
export type BookingWizardStep = 1 | 2 | 3 | 4 | 5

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

export interface CalendarDayCell {
  dateIso: string
  dayNumber: number
  inCurrentMonth: boolean
}

/**
 * Parses a `YYYY-MM-DD` date string into numeric parts (`monthIndex` is 0-based).
 */
export function parseIsoDateParts(
  dateIso: string
): { year: number; monthIndex: number; day: number } | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateIso.trim())
  if (!match) {
    return null
  }

  return {
    year: Number(match[1]),
    monthIndex: Number(match[2]) - 1,
    day: Number(match[3]),
  }
}

function toIsoDateUtc(date: Date): string {
  const year = String(date.getUTCFullYear())
  const month = String(date.getUTCMonth() + 1).padStart(2, "0")
  const day = String(date.getUTCDate()).padStart(2, "0")
  return `${year}-${month}-${day}`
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
  const parts = parseIsoDateParts(dateIso)
  if (!parts) {
    return getLocalDateIso(deltaDays)
  }

  const utcDate = new Date(
    Date.UTC(parts.year, parts.monthIndex, parts.day + deltaDays)
  )
  return toIsoDateUtc(utcDate)
}

/**
 * Builds a Monday-first calendar month grid using UTC math to avoid DST/timezone shift bugs.
 */
export function buildCalendarMonthGrid(
  year: number,
  monthIndex: number
): CalendarDayCell[] {
  const firstOfMonth = new Date(Date.UTC(year, monthIndex, 1))
  const dayOfWeek = firstOfMonth.getUTCDay()
  // Shift Sunday (0) → 6, Monday (1) → 0, ..., Saturday (6) → 5
  const leadingOffset = (dayOfWeek + 6) % 7
  const daysInMonth = new Date(Date.UTC(year, monthIndex + 1, 0)).getUTCDate()
  const totalCells = Math.ceil((leadingOffset + daysInMonth) / 7) * 7

  const cells: CalendarDayCell[] = []
  for (let i = 0; i < totalCells; i += 1) {
    const cellDate = new Date(Date.UTC(year, monthIndex, 1 - leadingOffset + i))
    cells.push({
      dateIso: toIsoDateUtc(cellDate),
      dayNumber: cellDate.getUTCDate(),
      inCurrentMonth:
        cellDate.getUTCFullYear() === year &&
        cellDate.getUTCMonth() === monthIndex,
    })
  }

  return cells
}

/**
 * Formats a month/year header label (e.g., `"November 2026"`) using UTC anchor math.
 */
export function formatMonthYearLabel(year: number, monthIndex: number): string {
  const anchor = new Date(Date.UTC(year, monthIndex, 1))
  return new Intl.DateTimeFormat(undefined, {
    month: "long",
    year: "numeric",
    timeZone: "UTC",
  }).format(anchor)
}

/**
 * Returns the 24-hour clock hour (`0`–`23`) of a UTC ISO timestamp in the given business timezone.
 */
export function getHourInTimeZone(isoUtc: string, timeZone: string): number {
  const date = new Date(isoUtc)
  if (Number.isNaN(date.getTime())) {
    return 0
  }

  try {
    const formatted = new Intl.DateTimeFormat("en-US", {
      hour: "numeric",
      hour12: false,
      timeZone,
    }).format(date)
    const parsed = Number.parseInt(formatted, 10)
    if (Number.isNaN(parsed)) {
      return date.getUTCHours()
    }
    return parsed === 24 ? 0 : parsed
  } catch {
    return date.getUTCHours()
  }
}

/**
 * Formats compact weekday / day / month labels for quick-date chips from a `YYYY-MM-DD` string.
 */
export function getQuickDateChipLabels(dateIso: string): {
  weekday: string
  dayNumber: string
  monthShort: string
} {
  const parts = parseIsoDateParts(dateIso)
  if (!parts) {
    return { weekday: "", dayNumber: dateIso, monthShort: "" }
  }

  const utcAnchor = new Date(Date.UTC(parts.year, parts.monthIndex, parts.day))

  return {
    weekday: new Intl.DateTimeFormat(undefined, {
      weekday: "short",
      timeZone: "UTC",
    }).format(utcAnchor),
    dayNumber: String(parts.day),
    monthShort: new Intl.DateTimeFormat(undefined, {
      month: "short",
      timeZone: "UTC",
    }).format(utcAnchor),
  }
}

/**
 * Formats minute counts to match `BookingSummary` (`30 min`, `1 hr`, `1 hr 30 min`, `2 hrs`).
 */
export function formatDurationLabel(durationMinutes: number): string {
  const safeMinutes = Number.isFinite(durationMinutes) ? durationMinutes : 0
  const totalMinutes = Math.max(0, Math.round(safeMinutes))

  if (totalMinutes < 60) {
    return `${totalMinutes} min`
  }

  const hours = Math.floor(totalMinutes / 60)
  const remainingMinutes = totalMinutes % 60
  const hourUnit = hours === 1 ? "hr" : "hrs"

  if (remainingMinutes === 0) {
    return `${hours} ${hourUnit}`
  }

  return `${hours} ${hourUnit} ${remainingMinutes} min`
}

function formatIcsUtcTimestamp(isoUtc: string): string {
  const date = new Date(isoUtc)
  if (Number.isNaN(date.getTime())) {
    return ""
  }

  const pad = (value: number) => String(value).padStart(2, "0")
  return `${date.getUTCFullYear()}${pad(date.getUTCMonth() + 1)}${pad(date.getUTCDate())}T${pad(date.getUTCHours())}${pad(date.getUTCMinutes())}${pad(date.getUTCSeconds())}Z`
}

function escapeIcsText(value: string): string {
  return value
    .replace(/\\/g, "\\\\")
    .replace(/\r?\n/g, "\\n")
    .replace(/,/g, "\\,")
    .replace(/;/g, "\\;")
}

/**
 * Builds an RFC 5545 `.ics` calendar invite string from a confirmed public booking.
 */
export function buildAppointmentIcsContent(
  confirmation: PublicAppointmentConfirmationResponse
): string {
  const orderedServices = [...confirmation.services].sort(
    (a, b) => a.sequenceOrder - b.sequenceOrder
  )
  const serviceSummary = orderedServices.map((s) => s.serviceName).join(", ")
  const summary = serviceSummary
    ? `Appointment: ${serviceSummary}`
    : "Appointment Booking"

  const descriptionLines = [
    `Booking Reference: ${confirmation.appointmentId}`,
    ...orderedServices.map(
      (segment) =>
        `${segment.sequenceOrder}. ${segment.serviceName} with ${segment.staffName} (${formatDurationLabel(segment.durationMinutes)})`
    ),
    ...(confirmation.customerNotes
      ? [`Notes: ${confirmation.customerNotes}`]
      : []),
  ]

  const dtStamp = formatIcsUtcTimestamp(new Date().toISOString())
  const dtStart = formatIcsUtcTimestamp(confirmation.startsAtUtc)
  const dtEnd = formatIcsUtcTimestamp(confirmation.endsAtUtc)

  return [
    "BEGIN:VCALENDAR",
    "VERSION:2.0",
    "PRODID:-//Olgax Book//Public Booking//EN",
    "CALSCALE:GREGORIAN",
    "METHOD:PUBLISH",
    "BEGIN:VEVENT",
    `UID:${confirmation.appointmentId}@olgax-book`,
    `DTSTAMP:${dtStamp}`,
    `DTSTART:${dtStart}`,
    `DTEND:${dtEnd}`,
    `SUMMARY:${escapeIcsText(summary)}`,
    `DESCRIPTION:${escapeIcsText(descriptionLines.join("\n"))}`,
    "END:VEVENT",
    "END:VCALENDAR",
  ].join("\r\n")
}

/**
 * Triggers a browser download of an `.ics` calendar invite for the confirmed appointment.
 */
export function downloadAppointmentIcs(
  confirmation: PublicAppointmentConfirmationResponse
): void {
  const content = buildAppointmentIcsContent(confirmation)
  const blob = new Blob([content], { type: "text/calendar;charset=utf-8" })
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement("a")
  anchor.href = url
  anchor.download = "olgax-appointment.ics"
  document.body.appendChild(anchor)
  anchor.click()
  document.body.removeChild(anchor)
  URL.revokeObjectURL(url)
}

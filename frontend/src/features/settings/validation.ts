import type {
  BookingPolicyField,
  BusinessHolidayItem,
  DayOperatingHours,
  NotificationPolicyField,
  OperatingHoursValidationErrors,
  ProblemDetailsResponse,
  SettingsValidationErrors,
  UpdateBusinessSettingsRequest,
  ValidationProblemDetailsResponse,
  WeekDayKey,
} from "./types"

export interface SelectOptionItem {
  label: string
  value: string
}

export const SLOT_INTERVAL_MINUTES_OPTIONS: readonly SelectOptionItem[] = [
  { label: "15 minutes", value: "15" },
  { label: "30 minutes", value: "30" },
  { label: "45 minutes", value: "45" },
  { label: "60 minutes", value: "60" },
]

export const ALLOWED_SLOT_INTERVALS = [15, 30, 45, 60] as const

export const SETTINGS_BOUNDS = {
  minLeadTimeMinutes: { min: 0, max: 43200 },
  maxAdvanceDays: { min: 1, max: 365 },
  cancellationNoticeHours: { min: 0, max: 720 },
  reminderLeadHours: { min: 1, max: 168 },
} as const

export const DEFAULT_REMINDER_LEAD_HOURS = 24

export interface SettingsValidationResult {
  isValid: boolean
  errors: SettingsValidationErrors
  summaryMessages: string[]
  firstInvalidTab: "booking-policies" | "notifications" | null
}

export function createEmptyValidationErrors(): SettingsValidationErrors {
  return {
    bookingPolicies: {},
    notificationPolicies: {},
  }
}

function isWholeNumberInRange(value: number, min: number, max: number): boolean {
  return Number.isInteger(value) && value >= min && value <= max
}

/**
 * Client-side usability validation aligned with `M5-F04` server bounds.
 * Backend validation remains authoritative.
 */
export function validateBusinessSettings(
  request: UpdateBusinessSettingsRequest
): SettingsValidationResult {
  const errors = createEmptyValidationErrors()
  const summaryMessages: string[] = []
  const { bookingPolicies, notificationPolicies } = request

  if (
    !isWholeNumberInRange(
      bookingPolicies.minLeadTimeMinutes,
      SETTINGS_BOUNDS.minLeadTimeMinutes.min,
      SETTINGS_BOUNDS.minLeadTimeMinutes.max
    )
  ) {
    const message = `Minimum lead time must be a whole number between ${SETTINGS_BOUNDS.minLeadTimeMinutes.min} and ${SETTINGS_BOUNDS.minLeadTimeMinutes.max} minutes.`
    errors.bookingPolicies.minLeadTimeMinutes = message
    summaryMessages.push(message)
  }

  if (
    !isWholeNumberInRange(
      bookingPolicies.maxAdvanceDays,
      SETTINGS_BOUNDS.maxAdvanceDays.min,
      SETTINGS_BOUNDS.maxAdvanceDays.max
    )
  ) {
    const message = `Maximum advance window must be a whole number between ${SETTINGS_BOUNDS.maxAdvanceDays.min} and ${SETTINGS_BOUNDS.maxAdvanceDays.max} days.`
    errors.bookingPolicies.maxAdvanceDays = message
    summaryMessages.push(message)
  }

  if (
    !ALLOWED_SLOT_INTERVALS.includes(
      bookingPolicies.slotIntervalMinutes as (typeof ALLOWED_SLOT_INTERVALS)[number]
    )
  ) {
    const message = "Slot interval must be 15, 30, 45, or 60 minutes."
    errors.bookingPolicies.slotIntervalMinutes = message
    summaryMessages.push(message)
  }

  if (
    !isWholeNumberInRange(
      bookingPolicies.cancellationNoticeHours,
      SETTINGS_BOUNDS.cancellationNoticeHours.min,
      SETTINGS_BOUNDS.cancellationNoticeHours.max
    )
  ) {
    const message = `Cancellation notice must be a whole number between ${SETTINGS_BOUNDS.cancellationNoticeHours.min} and ${SETTINGS_BOUNDS.cancellationNoticeHours.max} hours.`
    errors.bookingPolicies.cancellationNoticeHours = message
    summaryMessages.push(message)
  }

  const shouldValidateReminderLead =
    notificationPolicies.emailEnabled && notificationPolicies.sendReminderEmail

  if (
    shouldValidateReminderLead &&
    !isWholeNumberInRange(
      notificationPolicies.reminderLeadHours,
      SETTINGS_BOUNDS.reminderLeadHours.min,
      SETTINGS_BOUNDS.reminderLeadHours.max
    )
  ) {
    const message = `Reminder lead time must be a whole number between ${SETTINGS_BOUNDS.reminderLeadHours.min} and ${SETTINGS_BOUNDS.reminderLeadHours.max} hours.`
    errors.notificationPolicies.reminderLeadHours = message
    summaryMessages.push(message)
  }

  const hasBookingErrors = Object.keys(errors.bookingPolicies).length > 0
  const hasNotificationErrors =
    Object.keys(errors.notificationPolicies).length > 0

  return {
    isValid: summaryMessages.length === 0,
    errors,
    summaryMessages,
    firstInvalidTab: hasBookingErrors
      ? "booking-policies"
      : hasNotificationErrors
        ? "notifications"
        : null,
  }
}

const BOOKING_FIELDS = new Set<BookingPolicyField>([
  "publicBookingEnabled",
  "minLeadTimeMinutes",
  "maxAdvanceDays",
  "slotIntervalMinutes",
  "cancellationNoticeHours",
  "requireDeposit",
])

const NOTIFICATION_FIELDS = new Set<NotificationPolicyField>([
  "emailEnabled",
  "sendConfirmationEmail",
  "sendReminderEmail",
  "reminderLeadHours",
])

function toCamelCaseSegment(segment: string): string {
  if (!segment) {
    return segment
  }
  return segment.charAt(0).toLowerCase() + segment.slice(1)
}

/**
 * Maps ASP.NET Core `ValidationProblemDetails.errors` keys (e.g. `bookingPolicies.minLeadTimeMinutes`
 * or `minLeadTimeMinutes`) to field-level UI errors.
 */
export function mapValidationProblemDetails(
  problem?: ValidationProblemDetailsResponse | null
): { errors: SettingsValidationErrors; unmatchedMessages: string[] } {
  const errors = createEmptyValidationErrors()
  const unmatchedMessages: string[] = []

  if (!problem?.errors) {
    return { errors, unmatchedMessages }
  }

  for (const [rawKey, messages] of Object.entries(problem.errors)) {
    const firstMessage = messages.find((msg) => msg.trim().length > 0)
    if (!firstMessage) {
      continue
    }

    const parts = rawKey.split(".").map(toCamelCaseSegment)
    const section = parts.length > 1 ? parts[0] : undefined
    const fieldName = parts[parts.length - 1]

    if (
      (!section || section === "bookingPolicies") &&
      BOOKING_FIELDS.has(fieldName as BookingPolicyField)
    ) {
      errors.bookingPolicies[fieldName as BookingPolicyField] = firstMessage
      continue
    }

    if (
      (!section || section === "notificationPolicies") &&
      NOTIFICATION_FIELDS.has(fieldName as NotificationPolicyField)
    ) {
      errors.notificationPolicies[fieldName as NotificationPolicyField] =
        firstMessage
      continue
    }

    unmatchedMessages.push(firstMessage)
  }

  return { errors, unmatchedMessages }
}

/** Formats a safe user-facing message from `ProblemDetails`, appending `traceId` if available. */
export function formatProblemDetailsMessage(
  problem?: ProblemDetailsResponse | null,
  fallbackMessage = "An unexpected error occurred while processing settings."
): string {
  const baseMessage =
    problem?.detail?.trim() || problem?.title?.trim() || fallbackMessage

  if (problem?.traceId) {
    return `${baseMessage} (Trace ID: ${problem.traceId})`
  }

  return baseMessage
}

export function areSettingsEqual(
  left: UpdateBusinessSettingsRequest,
  right: UpdateBusinessSettingsRequest
): boolean {
  return (
    left.bookingPolicies.publicBookingEnabled ===
      right.bookingPolicies.publicBookingEnabled &&
    left.bookingPolicies.minLeadTimeMinutes ===
      right.bookingPolicies.minLeadTimeMinutes &&
    left.bookingPolicies.maxAdvanceDays ===
      right.bookingPolicies.maxAdvanceDays &&
    left.bookingPolicies.slotIntervalMinutes ===
      right.bookingPolicies.slotIntervalMinutes &&
    left.bookingPolicies.cancellationNoticeHours ===
      right.bookingPolicies.cancellationNoticeHours &&
    left.bookingPolicies.requireDeposit ===
      right.bookingPolicies.requireDeposit &&
    left.notificationPolicies.emailEnabled ===
      right.notificationPolicies.emailEnabled &&
    left.notificationPolicies.sendConfirmationEmail ===
      right.notificationPolicies.sendConfirmationEmail &&
    left.notificationPolicies.sendReminderEmail ===
      right.notificationPolicies.sendReminderEmail &&
    left.notificationPolicies.reminderLeadHours ===
      right.notificationPolicies.reminderLeadHours
  )
}

/**
 * Normalizes submit payloads so disabled numeric fields (such as `reminderLeadHours`
 * when email or reminder notifications are off) never serialize `NaN` as `null`.
 */
export function normalizeBusinessSettingsRequest(
  request: UpdateBusinessSettingsRequest,
  fallback?: UpdateBusinessSettingsRequest
): UpdateBusinessSettingsRequest {
  const remindersEnabled =
    request.notificationPolicies.emailEnabled &&
    request.notificationPolicies.sendReminderEmail

  let reminderLeadHours = request.notificationPolicies.reminderLeadHours
  if (
    !remindersEnabled &&
    !isWholeNumberInRange(
      reminderLeadHours,
      SETTINGS_BOUNDS.reminderLeadHours.min,
      SETTINGS_BOUNDS.reminderLeadHours.max
    )
  ) {
    const fallbackLeadHours = fallback?.notificationPolicies.reminderLeadHours
    reminderLeadHours =
      fallbackLeadHours !== undefined &&
      isWholeNumberInRange(
        fallbackLeadHours,
        SETTINGS_BOUNDS.reminderLeadHours.min,
        SETTINGS_BOUNDS.reminderLeadHours.max
      )
        ? fallbackLeadHours
        : DEFAULT_REMINDER_LEAD_HOURS
  }

  return {
    bookingPolicies: { ...request.bookingPolicies },
    notificationPolicies: {
      ...request.notificationPolicies,
      reminderLeadHours,
    },
  }
}

export const WEEKDAY_METADATA: readonly {
  key: WeekDayKey
  label: string
  shortLabel: string
}[] = [
  { key: "monday", label: "Monday", shortLabel: "Mon" },
  { key: "tuesday", label: "Tuesday", shortLabel: "Tue" },
  { key: "wednesday", label: "Wednesday", shortLabel: "Wed" },
  { key: "thursday", label: "Thursday", shortLabel: "Thu" },
  { key: "friday", label: "Friday", shortLabel: "Fri" },
  { key: "saturday", label: "Saturday", shortLabel: "Sat" },
  { key: "sunday", label: "Sunday", shortLabel: "Sun" },
]

function isValidTimeString(value: string): boolean {
  return /^([01]\d|2[0-3]):[0-5]\d$/.test(value)
}

export interface OperatingHoursValidationResult {
  isValid: boolean
  errors: OperatingHoursValidationErrors
  summaryMessages: string[]
}

/**
 * Validates weekly business operating hours (`D3` / `M5-F05`):
 * - Each period must have valid `HH:mm` times with `startTime < endTime`.
 * - Periods on the same weekday must not overlap.
 */
export function validateOperatingHours(
  days: readonly DayOperatingHours[]
): OperatingHoursValidationResult {
  const errors: OperatingHoursValidationErrors = {}
  const summaryMessages: string[] = []

  for (const dayMeta of WEEKDAY_METADATA) {
    const dayEntry = days.find((item) => item.dayOfWeek === dayMeta.key)
    const periods = dayEntry?.periods ?? []

    if (periods.length === 0) {
      continue
    }

    const invalidTimePeriod = periods.find(
      (period) =>
        !isValidTimeString(period.startTime) ||
        !isValidTimeString(period.endTime)
    )
    if (invalidTimePeriod) {
      const msg = `${dayMeta.label}: Please enter both opening and closing times.`
      errors[dayMeta.key] = msg
      summaryMessages.push(msg)
      continue
    }

    const invalidOrderPeriod = periods.find(
      (period) => period.startTime >= period.endTime
    )
    if (invalidOrderPeriod) {
      const msg = `${dayMeta.label}: Closing time must be later than opening time.`
      errors[dayMeta.key] = msg
      summaryMessages.push(msg)
      continue
    }

    const sortedPeriods = [...periods].sort((a, b) =>
      a.startTime.localeCompare(b.startTime)
    )
    let hasOverlap = false
    for (let i = 1; i < sortedPeriods.length; i += 1) {
      if (sortedPeriods[i].startTime < sortedPeriods[i - 1].endTime) {
        hasOverlap = true
        break
      }
    }

    if (hasOverlap) {
      const msg = `${dayMeta.label}: Time periods on the same day cannot overlap.`
      errors[dayMeta.key] = msg
      summaryMessages.push(msg)
    }
  }

  return {
    isValid: summaryMessages.length === 0,
    errors,
    summaryMessages,
  }
}

export function areOperatingHoursEqual(
  left: readonly DayOperatingHours[],
  right: readonly DayOperatingHours[]
): boolean {
  return WEEKDAY_METADATA.every(({ key }) => {
    const leftPeriods = left.find((d) => d.dayOfWeek === key)?.periods ?? []
    const rightPeriods = right.find((d) => d.dayOfWeek === key)?.periods ?? []

    if (leftPeriods.length !== rightPeriods.length) {
      return false
    }

    return leftPeriods.every(
      (period, index) =>
        period.startTime === rightPeriods[index].startTime &&
        period.endTime === rightPeriods[index].endTime
    )
  })
}

export function validateNewHoliday(
  date: string,
  existingHolidays: readonly BusinessHolidayItem[]
): string | undefined {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(date)) {
    return "Please select a valid holiday date."
  }

  if (existingHolidays.some((holiday) => holiday.date === date)) {
    return `A full-day holiday is already scheduled for ${date}.`
  }

  return undefined
}

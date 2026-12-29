/**
 * Types for Module 5 Business Operational Settings (`M5-F04` / Task `66`),
 * aligned with `D2` roles and `/api/v1/businesses/{businessId}/settings`.
 */

/** Canonical business membership roles (`D2`). */
export type BusinessRole = "Owner" | "Admin" | "Staff"

/** Active tab identifiers for the Business Settings workspace. */
export type BusinessSettingsTabId =
  | "profile"
  | "booking-policies"
  | "notifications"
  | "operating-hours"
  | "audit-logs"

/** Booking policy settings managed under `M5-F04`. */
export interface BookingPolicySettings {
  publicBookingEnabled: boolean
  minLeadTimeMinutes: number
  maxAdvanceDays: number
  slotIntervalMinutes: number
  cancellationNoticeHours: number
  requireDeposit: boolean
}

/** Notification policy settings managed under `M5-F04`. */
export interface NotificationPolicySettings {
  emailEnabled: boolean
  sendConfirmationEmail: boolean
  sendReminderEmail: boolean
  reminderLeadHours: number
}

/** Response contract returned by `GET` and `PUT /api/v1/businesses/{businessId}/settings`. */
export interface BusinessSettingsResponse {
  businessId: string
  businessName: string
  businessTimeZone: string
  bookingPolicies: BookingPolicySettings
  notificationPolicies: NotificationPolicySettings
  updatedAtUtc: string | null
}

/** Explicit update request DTO sent to `PUT /api/v1/businesses/{businessId}/settings`. */
export interface UpdateBusinessSettingsRequest {
  bookingPolicies: BookingPolicySettings
  notificationPolicies: NotificationPolicySettings
}

export type BookingPolicyField = keyof BookingPolicySettings
export type NotificationPolicyField = keyof NotificationPolicySettings

export type BookingPolicyErrors = Partial<Record<BookingPolicyField, string>>
export type NotificationPolicyErrors = Partial<
  Record<NotificationPolicyField, string>
>

/** Field-keyed validation errors grouped by policy tab. */
export interface SettingsValidationErrors {
  bookingPolicies: BookingPolicyErrors
  notificationPolicies: NotificationPolicyErrors
}

/** ASP.NET Core ProblemDetails contract (`SF-04`). */
export interface ProblemDetailsResponse {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  traceId?: string
}

/** ASP.NET Core ValidationProblemDetails contract (`SF-04`). */
export interface ValidationProblemDetailsResponse
  extends ProblemDetailsResponse {
  errors?: Record<string, string[]>
}

/** Toast/banner feedback state for settings operations. */
export interface SettingsToastState {
  variant: "success" | "error" | "warning" | "info"
  title: string
  message: string
}

/** Standard paginated response shape (`api-conventions-and-dto-standards.md` §11.2). */
export interface PagedResponse<T> {
  items: readonly T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/** Highlighted audit action categories (`M5-F06`). */
export type AuditLogAction =
  | "Created"
  | "Updated"
  | "Invited"
  | "Cancelled"
  | "Refunded"

/** Known audited entity types across modules (`M5-F06`). */
export type AuditLogEntityType =
  | "Business"
  | "BusinessSetting"
  | "BusinessOperatingHours"
  | "BusinessHoliday"
  | "BusinessMembership"
  | "Appointment"
  | "Payment"
  | "Refund"
  | "Service"
  | "StaffMember"

/** Read-only audit log entry returned by `GET /api/v1/businesses/{businessId}/audit-logs`. */
export interface BusinessAuditLogItem {
  id: string
  actorUserId: string | null
  actorDisplayName: string
  actorRole?: BusinessRole | "System"
  action: AuditLogAction
  entityType: AuditLogEntityType
  entityId: string | null
  summary: string
  occurredAtUtc: string
}

export type AuditLogSortField = "occurredAtUtc" | "entityType" | "action"

/** Query parameters for `GET /api/v1/businesses/{businessId}/audit-logs`. */
export interface AuditLogQueryParams {
  page?: number
  pageSize?: number
  sortBy?: AuditLogSortField
  sortDirection?: "asc" | "desc"
  entityType?: string
  startDate?: string
  endDate?: string
  actor?: string
}

export type AuditLogsResponse = PagedResponse<BusinessAuditLogItem>

/** Canonical weekday identifiers for weekly business operating hours (`D3` / `M5-F05`). */
export type WeekDayKey =
  | "monday"
  | "tuesday"
  | "wednesday"
  | "thursday"
  | "friday"
  | "saturday"
  | "sunday"

/** One non-overlapping opening/closing period in `Business.TimeZone` (`StartTime < EndTime`). */
export interface OperatingHourPeriod {
  id: string
  startTime: string
  endTime: string
}

/** Daily operating-hours entry (`periods: []` represents a closed day per `D3`). */
export interface DayOperatingHours {
  dayOfWeek: WeekDayKey
  periods: readonly OperatingHourPeriod[]
}

/** Response contract for `GET` / `PUT /api/v1/businesses/{businessId}/business-hours`. */
export interface BusinessOperatingHoursResponse {
  businessId: string
  businessTimeZone: string
  days: readonly DayOperatingHours[]
  updatedAtUtc: string | null
}

/** Update payload for `PUT /api/v1/businesses/{businessId}/business-hours`. */
export interface UpdateBusinessOperatingHoursRequest {
  days: readonly {
    dayOfWeek: WeekDayKey
    periods: readonly { startTime: string; endTime: string }[]
  }[]
}

/** Full-day business closure holiday (`D3` / `M5-F05`). */
export interface BusinessHolidayItem {
  id: string
  date: string
  name: string | null
}

/** Request payload for `POST /api/v1/businesses/{businessId}/holidays`. */
export interface CreateBusinessHolidayRequest {
  date: string
  name?: string | null
}

export type OperatingHoursValidationErrors = Partial<Record<WeekDayKey, string>>

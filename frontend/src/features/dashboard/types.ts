/**
 * Types for Module 5 Business Overview Dashboard (`M5-F01`), aligned with
 * `D2` roles, `D4` camelCase status enums, and `D6` `MoneyResponse`.
 */

/** Canonical business membership roles (`D2`). */
export type BusinessRole = "Owner" | "Admin" | "Staff"

/** Canonical API appointment lifecycle statuses (`D4` camelCase). */
export type ApiAppointmentStatus =
  | "pending"
  | "confirmed"
  | "completed"
  | "cancelled"
  | "noShow"

/** Canonical API aggregate appointment payment statuses (`D4` camelCase). */
export type ApiAppointmentPaymentStatus =
  | "unpaid"
  | "pending"
  | "failed"
  | "partiallyPaid"
  | "paid"
  | "partiallyRefunded"
  | "refunded"

/** Period selector options for settled revenue KPI (`M5-F01`). */
export type RevenueSummaryPeriod = "today" | "week" | "month"

/** Canonical monetary DTO (`D6`). */
export interface MoneyResponse {
  amount: number
  currency: string
}

/** Breakdown of today's appointments across all five MVP statuses (`M5-F01`). */
export interface AppointmentStatusBreakdown {
  pending: number
  confirmed: number
  completed: number
  cancelled: number
  noShow: number
}

/** Service line item shown in upcoming/today appointment summaries. */
export interface DashboardServiceLine {
  serviceName: string
  staffName?: string | null
}

/** Compact row for Today's Appointments table on the Overview Dashboard. */
export interface DashboardAppointmentItem {
  id: string
  referenceCode: string
  customerName: string
  isGuest?: boolean
  services: readonly DashboardServiceLine[]
  /** Display-ready time range evaluated in `Business.TimeZone`. */
  startTime: string
  endTime?: string
  /** Display-ready date evaluated in `Business.TimeZone`. */
  dateLabel: string
  status: ApiAppointmentStatus
  paymentStatus: ApiAppointmentPaymentStatus
  totalAmount?: MoneyResponse
}

/** Active business catalog/directory totals shown to Owner/Admin (`M5-F01`). */
export interface DashboardActiveCounts {
  services: number
  staffMembers: number
  customers: number
}

/** Settled payment totals grouped by supported period (`M5-F01`). */
export interface DashboardRevenueSummary {
  today: MoneyResponse
  week: MoneyResponse
  month: MoneyResponse
}

/** Setup checklist item for onboarding incomplete businesses. */
export interface SetupChecklistStep {
  key: string
  label: string
  completed: boolean
}

/** Optional setup progress banner state. */
export interface DashboardSetupProgress {
  completedCount: number
  totalCount: number
  steps: readonly SetupChecklistStep[]
}

/** Daily volume point for optional Post-MVP `M5-F07` Booking Overview preview. */
export interface BookingTrendPoint {
  label: string
  count: number
  isCurrentDay?: boolean
}

/** Optional audit/activity entry (`M5-F06` Owner/Admin preview). */
export interface DashboardActivityItem {
  id: string
  title: string
  description: string
  timeAgo: string
  tone?: "success" | "info" | "warning"
}

/**
 * Expected payload shape for `GET /api/v1/businesses/{businessId}/dashboard/overview?date=YYYY-MM-DD`.
 * Values are scoped strictly to the active business and role (`Owner`/`Admin` vs `Staff`).
 */
export interface BusinessDashboardOverview {
  businessId: string
  businessName: string
  businessCategory?: string
  businessTimeZone: string
  /** Target business-local calendar date (`YYYY-MM-DD`). */
  date: string
  /** Human-readable date label in `Business.TimeZone`, e.g., `"Monday, 9 November 2026"`. */
  formattedDate: string
  viewerDisplayName: string
  viewerFullName?: string
  viewerRole: BusinessRole
  todayAppointmentCount: number
  statusBreakdown: AppointmentStatusBreakdown
  upcomingAppointments: readonly DashboardAppointmentItem[]
  /** Null or omitted when `viewerRole === "Staff"` (`D2`). */
  activeCounts?: DashboardActiveCounts | null
  /** Null or omitted when `viewerRole === "Staff"` (`D2`). */
  settledRevenue?: DashboardRevenueSummary | null
  /** Optional onboarding checklist shown only to Owner/Admin when incomplete. */
  setupProgress?: DashboardSetupProgress | null
  /** Optional recent business audit/activity events (`M5-F06`, Owner/Admin only). */
  recentActivity?: readonly DashboardActivityItem[] | null
  /** Optional Post-MVP (`M5-F07`) daily volume series for UI preview only. */
  bookingTrend?: readonly BookingTrendPoint[] | null
  /** Optional 30-day volume series for UI preview only (`M5-F07`). */
  bookingTrend30d?: readonly BookingTrendPoint[] | null
  /** Optional monthly weekly-bucketed volume series for UI preview only (`M5-F07`). */
  bookingTrendMonth?: readonly BookingTrendPoint[] | null
}

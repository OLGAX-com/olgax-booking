export type AnalyticsTabId =
  | "overview"
  | "revenue"
  | "services"
  | "staff"
  | "trends"

export type AnalyticsGranularity = "day" | "week" | "month"

export interface BookingStatusDistributionItem {
  status: string
  count: number
  percentage: number
}

export interface BookingSourceBreakdownItem {
  sourceKey: string
  label: string
  count: number
  percentage: number
}

export interface AnalyticsOverviewResponse {
  businessId: string
  startDate: string
  endDate: string
  timeZoneId: string
  currency: string
  totalBookings: number
  completedBookings: number
  confirmedBookings: number
  pendingBookings: number
  cancelledBookings: number
  noShowBookings: number
  completionRatePercent: number
  cancellationOrNoShowRatePercent: number
  dailyAverageBookings: number
  weekendSharePercent: number
  peakDayDate?: string | null
  peakDayBookings: number
  statusDistribution: BookingStatusDistributionItem[]
  bookingSources: BookingSourceBreakdownItem[]
}

export type DateRangePresetId = "7d" | "30d" | "90d" | "custom"

export interface AnalyticsDateRange {
  startDate: string
  endDate: string
}

export interface CurrencyRevenueSummary {
  currency: string
  grossCollected: number
  depositsCollected: number
  balanceCollected: number
  fullPaymentsCollected: number
  totalRefunded: number
  netCollected: number
  pendingPaymentAmount: number
  failedPaymentAmount: number
  unpaidBookedAmount: number
  succeededPaymentCount: number
  refundCount: number
  bookedAppointmentCount: number
}

export interface PaymentMethodBreakdownItem {
  paymentMethod: string
  currency: string
  succeededCount: number
  succeededAmount: number
}

export interface RevenueAnalyticsResponse {
  businessId: string
  startDate: string
  endDate: string
  timeZoneId: string
  defaultCurrency: string
  currencies: CurrencyRevenueSummary[]
  paymentMethods: PaymentMethodBreakdownItem[]
}

export interface ServicePerformanceItem {
  serviceId: string
  serviceName: string
  isCatalogActive: boolean
  bookingCount: number
  completedCount: number
  cancelledCount: number
  noShowCount: number
  completionRatePercent: number
  totalDurationMinutes: number
  bookedSnapshotValue: number
  currency: string
}

export interface ServicePerformanceAnalyticsResponse {
  businessId: string
  startDate: string
  endDate: string
  timeZoneId: string
  currency: string
  totalServicesTracked: number
  totalServiceLines: number
  totalBookedSnapshotValue: number
  items: ServicePerformanceItem[]
}

export interface StaffPerformanceItem {
  staffMemberId: string
  staffName: string
  jobTitle?: string | null
  isActive: boolean
  assignedServiceLineCount: number
  uniqueAppointmentCount: number
  completedCount: number
  cancelledCount: number
  noShowCount: number
  completionRatePercent: number
  totalScheduledMinutes: number
  bookedSnapshotValue: number
  currency: string
}

export interface StaffPerformanceAnalyticsResponse {
  businessId: string
  startDate: string
  endDate: string
  timeZoneId: string
  currency: string
  totalStaffTracked: number
  totalServiceLines: number
  totalBookedSnapshotValue: number
  items: StaffPerformanceItem[]
}

export interface AnalyticsTrendPoint {
  bucketStart: string
  bucketEnd: string
  label: string
  appointmentCount: number
  completedCount: number
  cancelledOrNoShowCount: number
  settledRevenue: number
  refundedAmount: number
  netRevenue: number
}

export interface AnalyticsTrendsResponse {
  businessId: string
  startDate: string
  endDate: string
  timeZoneId: string
  currency: string
  granularity: AnalyticsGranularity
  points: AnalyticsTrendPoint[]
}

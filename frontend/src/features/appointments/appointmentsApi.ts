import type { AppointmentStatusType } from "../../components/ui/AppointmentStatus"
import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse, PagedResponse } from "../../types/api"
import type { AppointmentPaymentSummary } from "../payments/paymentsApi"

/**
 * Valid D4 camelCase appointment statuses accepted by `GET /api/v1/businesses/{businessId}/appointments`.
 */
export type AppointmentApiStatus =
  | "pending"
  | "confirmed"
  | "completed"
  | "cancelled"
  | "noShow"

/**
 * Whitelisted sort columns supported by `OLGAXBOOK-38`.
 */
export type AppointmentSortField = "startsAtUtc" | "createdAtUtc"

export interface AppointmentCustomerSummary {
  id: string
  fullName: string
  email: string | null
  phone: string | null
}

export interface AppointmentServiceSummary {
  serviceId: string
  sequenceOrder: number
  serviceName: string
  durationMinutes: number
  unitPrice: MoneyResponse
  staffMemberId: string
  staffName: string
  startsAtUtc: string
  endsAtUtc: string
}

export interface AppointmentListItem {
  id: string
  startsAtUtc: string
  endsAtUtc: string
  businessTimeZoneId: string
  status: string
  bookingSource: string
  totalAmount: MoneyResponse
  customer: AppointmentCustomerSummary
  services: AppointmentServiceSummary[]
  customerNotes: string | null
  createdAtUtc: string
}

export interface ListAppointmentsParams {
  page?: number
  pageSize?: number
  sortBy?: AppointmentSortField
  sortDirection?: "asc" | "desc"
  status?: AppointmentApiStatus
  startDate?: string
  endDate?: string
  staffMemberId?: string
  customerId?: string
  search?: string
}

/**
 * Lists business-scoped appointments with filtering, sorting, and pagination (`M2-F05` / `OLGAXBOOK-38`).
 */
export async function listAppointments(
  businessId: string,
  params: ListAppointmentsParams = {},
  signal?: AbortSignal
): Promise<PagedResponse<AppointmentListItem>> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 10))

  if (params.sortBy) {
    searchParams.set("sortBy", params.sortBy)
  }
  if (params.sortDirection) {
    searchParams.set("sortDirection", params.sortDirection)
  }
  if (params.status) {
    searchParams.set("status", params.status)
  }
  if (params.startDate) {
    searchParams.set("startDate", params.startDate)
  }
  if (params.endDate) {
    searchParams.set("endDate", params.endDate)
  }
  if (params.staffMemberId) {
    searchParams.set("staffMemberId", params.staffMemberId)
  }
  if (params.customerId) {
    searchParams.set("customerId", params.customerId)
  }
  if (params.search && params.search.trim().length > 0) {
    searchParams.set("search", params.search.trim())
  }

  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<AppointmentListItem>>(path, { signal })
}

export interface AppointmentDetail {
  id: string
  businessId: string
  startsAtUtc: string
  endsAtUtc: string
  businessTimeZoneId: string
  status: string
  bookingSource: string
  totalAmount: MoneyResponse
  customer: AppointmentCustomerSummary
  services: AppointmentServiceSummary[]
  customerNotes: string | null
  cancellationReason: string | null
  cancelledAtUtc: string | null
  createdAtUtc: string
  updatedAtUtc: string
  paymentSummary: AppointmentPaymentSummary
}

/**
 * Fetches full appointment detail including immutable service snapshots and M4 payment summary (`M2-F06` / `OLGAXBOOK-40`).
 */
export async function getAppointmentDetail(
  businessId: string,
  appointmentId: string,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}`
  return await apiClient.get<AppointmentDetail>(path, { signal })
}

/**
 * Normalizes D4 backend enum values (`pending`, `noShow`, etc.) to `AppointmentStatus` / `AppointmentCard` UI union.
 */
export function toUiAppointmentStatus(rawStatus: string): AppointmentStatusType {
  switch (rawStatus.trim().toLowerCase()) {
    case "confirmed":
      return "confirmed"
    case "completed":
      return "completed"
    case "cancelled":
      return "cancelled"
    case "noshow":
    case "no-show":
      return "no-show"
    default:
      return "pending"
  }
}

/**
 * Maps server `BookingSource` enum values to compact display labels.
 */
export function formatBookingSourceLabel(rawSource: string): string {
  switch (rawSource.trim().toLowerCase()) {
    case "publicbooking":
      return "Public Booking"
    case "internalstaff":
      return "Internal"
    default:
      return rawSource
  }
}

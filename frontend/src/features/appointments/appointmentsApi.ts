import type { AppointmentStatusType } from "../../components/ui/AppointmentStatus"
import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse, PagedResponse } from "../../types/api"
import type {
  AvailabilityResponse,
  QueryAvailabilityRequest,
} from "../booking/publicBookingApi"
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

export interface AppointmentSegmentStaffAssignment {
  sequenceOrder: number
  staffMemberId: string
}

export interface UpdateAppointmentStaffRequest {
  assignments: AppointmentSegmentStaffAssignment[]
}

/**
 * Transitions a `Pending` appointment to `Confirmed` (`M2-F07` / `OLGAXBOOK-41`).
 */
export async function confirmAppointment(
  businessId: string,
  appointmentId: string,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/confirm`
  return await apiClient.post<AppointmentDetail>(path, undefined, { signal })
}

/**
 * Transitions a `Pending` or `Confirmed` appointment to `Completed` (`M2-F07` / `OLGAXBOOK-41`).
 */
export async function completeAppointment(
  businessId: string,
  appointmentId: string,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/complete`
  return await apiClient.post<AppointmentDetail>(path, undefined, { signal })
}

/**
 * Transitions a `Pending` or `Confirmed` appointment to `NoShow` (`M2-F07` / `OLGAXBOOK-41`).
 */
export async function markAppointmentNoShow(
  businessId: string,
  appointmentId: string,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/no-show`
  return await apiClient.post<AppointmentDetail>(path, undefined, { signal })
}

/**
 * Reassigns staff on one or more service segments of a `Pending`/`Confirmed` appointment (`M2-F07` / `OLGAXBOOK-41`).
 */
export async function reassignAppointmentStaff(
  businessId: string,
  appointmentId: string,
  payload: UpdateAppointmentStaffRequest,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/staff`
  return await apiClient.patch<AppointmentDetail>(path, payload, { signal })
}

export interface CancelAppointmentRequest {
  cancellationReason?: string | null
}

/**
 * Cancels a `Pending` or `Confirmed` appointment (`M2-F09` / `OLGAXBOOK-44`),
 * releasing booked slots while preserving snapshots and payment records.
 */
export async function cancelAppointment(
  businessId: string,
  appointmentId: string,
  payload?: CancelAppointmentRequest,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/cancel`
  return await apiClient.post<AppointmentDetail>(path, payload ?? {}, { signal })
}

export interface BusinessCustomerListItem {
  id: string
  businessId: string
  userId: string | null
  fullName: string
  email: string | null
  phone: string | null
  notes: string | null
  createdAt: string
  updatedAt: string
}

export interface ListBusinessCustomersParams {
  page?: number
  pageSize?: number
  search?: string
}

export interface InternalBookingServiceItem {
  serviceId: string
  staffMemberId: string | null
}

export interface InternalBookingCustomerInput {
  fullName: string
  email: string | null
  phone: string | null
}

export interface CreateInternalAppointmentRequest {
  startsAtUtc: string
  services: InternalBookingServiceItem[]
  customerId?: string | null
  customer?: InternalBookingCustomerInput | null
  customerNotes?: string | null
}

export interface InternalBookingConfirmation {
  appointmentId: string
  startsAtUtc: string
  endsAtUtc: string
  businessTimeZoneId: string
  status: string
  bookingSource: string
  totalAmount: MoneyResponse
  services: AppointmentServiceSummary[]
  customer: AppointmentCustomerSummary
  customerNotes: string | null
}

export interface InternalAvailabilityQueryRequest extends QueryAvailabilityRequest {
  excludeAppointmentId?: string | null
}

/**
 * Queries authenticated internal availability slots (`POST /api/v1/businesses/{businessId}/availability/query`).
 */
export async function queryInternalAvailability(
  businessId: string,
  payload: InternalAvailabilityQueryRequest,
  signal?: AbortSignal,
): Promise<AvailabilityResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/availability/query`
  return await apiClient.post<AvailabilityResponse>(path, payload, { signal })
}

export interface RescheduleAppointmentRequest {
  startsAtUtc: string
  staffAssignments?: AppointmentSegmentStaffAssignment[] | null
  reason?: string | null
}

/**
 * Reschedules a `Pending` or `Confirmed` appointment (`M2-F08` / `OLGAXBOOK-42`).
 * Server recomputes `EndsAtUtc` and segment windows from booking-time duration snapshots.
 */
export async function rescheduleAppointment(
  businessId: string,
  appointmentId: string,
  payload: RescheduleAppointmentRequest,
  signal?: AbortSignal,
): Promise<AppointmentDetail> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/reschedule`
  return await apiClient.post<AppointmentDetail>(path, payload, { signal })
}

/**
 * Creates an internal staff or walk-in appointment (`POST /api/v1/businesses/{businessId}/appointments`).
 */
export async function createInternalAppointment(
  businessId: string,
  payload: CreateInternalAppointmentRequest,
  signal?: AbortSignal,
): Promise<InternalBookingConfirmation> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments`
  return await apiClient.post<InternalBookingConfirmation>(path, payload, { signal })
}

/**
 * Lists business customers for the Owner/Admin customer picker (`GET /api/v1/businesses/{businessId}/customers`).
 */
export async function listBusinessCustomers(
  businessId: string,
  params: ListBusinessCustomersParams = {},
  signal?: AbortSignal,
): Promise<PagedResponse<BusinessCustomerListItem>> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 50))
  if (params.search && params.search.trim().length > 0) {
    searchParams.set("search", params.search.trim())
  }
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/customers?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<BusinessCustomerListItem>>(path, { signal })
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

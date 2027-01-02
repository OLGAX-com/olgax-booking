import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse } from "../../types/api"

/**
 * Strictly public-safe business summary returned by anonymous public booking discovery
 * endpoints (`GET /api/v1/public/businesses/by-slug/{slug}` and
 * `GET /api/v1/public/businesses/{businessId}`).
 */
export interface PublicBusinessSummary {
  id: string
  name: string
  slug: string
  timeZone: string
  currency: string
  publicBookingEnabled: boolean
}

/**
 * Public active service catalog entry (`GET /api/v1/public/businesses/{businessId}/services`).
 */
export interface PublicServiceItem {
  id: string
  name: string
  description: string | null
  durationMinutes: number
  price: MoneyResponse
}

/**
 * Publicly safe active staff member (`GET /api/v1/public/businesses/{businessId}/staff`).
 * Strictly excludes PII (`email`, `phone`, `userId`).
 */
export interface PublicStaffItem {
  id: string
  fullName: string
  jobTitle: string | null
}

const UUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export function isUuid(value: string): boolean {
  return UUID_PATTERN.test(value.trim())
}

/**
 * Fetches public-safe business metadata anonymously by business UUID.
 */
export async function getPublicBusinessById(
  businessId: string,
  signal?: AbortSignal
): Promise<PublicBusinessSummary> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId.trim())}`
  return await apiClient.get<PublicBusinessSummary>(path, { signal })
}

/**
 * Fetches public-safe business metadata anonymously by booking slug.
 */
export async function getPublicBusinessBySlug(
  slug: string,
  signal?: AbortSignal
): Promise<PublicBusinessSummary> {
  const normalizedSlug = slug.trim().toLowerCase()
  const path = `/api/v1/public/businesses/by-slug/${encodeURIComponent(normalizedSlug)}`
  return await apiClient.get<PublicBusinessSummary>(path, { signal })
}

/**
 * Resolves a public booking link identifier (either a UUID or a slug).
 */
export async function resolvePublicBusiness(
  identifier: string,
  signal?: AbortSignal
): Promise<PublicBusinessSummary> {
  return isUuid(identifier)
    ? await getPublicBusinessById(identifier, signal)
    : await getPublicBusinessBySlug(identifier, signal)
}

/**
 * Fetches active bookable services anonymously for a business.
 */
export async function getPublicServices(
  businessId: string,
  signal?: AbortSignal
): Promise<PublicServiceItem[]> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/services`
  return await apiClient.get<PublicServiceItem[]>(path, { signal })
}

/**
 * Single service item inside a public availability query (`POST .../availability/query`).
 */
export interface QueryAvailabilityServiceItem {
  serviceId: string
  staffMemberId: string | null
}

/**
 * Request payload for `POST /api/v1/public/businesses/{businessId}/availability/query`.
 */
export interface QueryAvailabilityRequest {
  date: string
  services: QueryAvailabilityServiceItem[]
}

/**
 * Concrete staff allocation and UTC window for a single sequential segment (`OLGAXBOOK-32`).
 */
export interface AvailabilityServiceSegmentDto {
  serviceId: string
  sequenceOrder: number
  startsAtUtc: string
  endsAtUtc: string
  availableStaffMemberId: string
}

/**
 * Bookable candidate slot returned by `/availability/query`.
 */
export interface AvailabilitySlotDto {
  startsAtUtc: string
  endsAtUtc: string
  serviceSegments: AvailabilityServiceSegmentDto[]
}

/**
 * Response contract returned by `/api/v1/public/businesses/{businessId}/availability/query`.
 */
export interface AvailabilityResponse {
  date: string
  businessTimeZoneId: string
  totalDurationMinutes: number
  slots: AvailabilitySlotDto[]
}

/**
 * Fetches active eligible staff anonymously for a specific service (`?serviceId=...`).
 */
export async function getPublicEligibleStaff(
  businessId: string,
  serviceId: string,
  signal?: AbortSignal
): Promise<PublicStaffItem[]> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/staff?serviceId=${encodeURIComponent(serviceId)}`
  return await apiClient.get<PublicStaffItem[]>(path, { signal })
}

/**
 * Queries sequential multi-service availability for a given business-local date (`YYYY-MM-DD`).
 */
export async function queryPublicAvailability(
  businessId: string,
  payload: QueryAvailabilityRequest,
  signal?: AbortSignal
): Promise<AvailabilityResponse> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/availability/query`
  return await apiClient.post<AvailabilityResponse>(path, payload, { signal })
}

/**
 * Guest contact payload sent when submitting a public appointment (`D7`: email required).
 */
export interface PublicBookingCustomerInput {
  fullName: string
  email: string
  phone?: string | null
}

/**
 * Request payload for `POST /api/v1/public/businesses/{businessId}/appointments` (`OLGAXBOOK-36`).
 */
export interface CreatePublicAppointmentRequest {
  startsAtUtc: string
  services: QueryAvailabilityServiceItem[]
  customer: PublicBookingCustomerInput
  customerNotes?: string | null
}

/**
 * Public-safe customer summary returned in booking confirmation (`OLGAXBOOK-36`).
 */
export interface PublicBookedCustomerDto {
  fullName: string
  email: string
}

/**
 * Confirmed service segment with immutable snapshot pricing and concrete assigned staff (`Q4`, `Q6`).
 */
export interface BookedServiceSegmentDto {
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

/**
 * Confirmation payload returned by `POST /api/v1/public/businesses/{businessId}/appointments`.
 */
export interface PublicAppointmentConfirmationResponse {
  appointmentId: string
  startsAtUtc: string
  endsAtUtc: string
  businessTimeZoneId: string
  status: string
  totalAmount: MoneyResponse
  services: BookedServiceSegmentDto[]
  customer: PublicBookedCustomerDto
  customerNotes: string | null
}

/**
 * Submits a public multi-service guest booking anonymously (`201 Created`).
 */
export async function createPublicAppointment(
  businessId: string,
  payload: CreatePublicAppointmentRequest,
  signal?: AbortSignal
): Promise<PublicAppointmentConfirmationResponse> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/appointments`
  return await apiClient.post<PublicAppointmentConfirmationResponse>(
    path,
    payload,
    { signal }
  )
}

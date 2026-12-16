import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse } from "../../types/api"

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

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

import { apiClient } from "../../lib/apiClient"
import type { PagedResponse } from "../../types/api"

/**
 * Staff profile returned by `/api/v1/businesses/{businessId}/staff` (`M3-F03`).
 * `userId`, `email`, `phone`, and `jobTitle` are optional to support bookable-only
 * staff profiles that do not have a workspace login.
 */
export interface StaffMemberItem {
  id: string
  businessId: string
  userId: string | null
  fullName: string
  email: string | null
  phone: string | null
  jobTitle: string | null
  isActive: boolean
  createdAt: string
  updatedAt: string
}

export type StaffSortField = "fullName" | "jobTitle" | "createdAt"

export interface ListStaffParams {
  page?: number
  pageSize?: number
  sortBy?: StaffSortField
  sortDirection?: "asc" | "desc"
  isActive?: boolean
  search?: string
}

export interface UpsertStaffPayload {
  fullName: string
  email: string | null
  phone: string | null
  jobTitle: string | null
}

/**
 * Lists business-scoped staff members with pagination, status filtering, search, and sorting.
 */
export async function listStaff(
  businessId: string,
  params: ListStaffParams = {},
  signal?: AbortSignal
): Promise<PagedResponse<StaffMemberItem>> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 12))

  if (params.sortBy) {
    searchParams.set("sortBy", params.sortBy)
  }
  if (params.sortDirection) {
    searchParams.set("sortDirection", params.sortDirection)
  }
  if (params.isActive !== undefined) {
    searchParams.set("isActive", String(params.isActive))
  }
  if (params.search && params.search.trim().length > 0) {
    searchParams.set("search", params.search.trim())
  }

  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<StaffMemberItem>>(path, { signal })
}

/**
 * Retrieves a single staff member profile within a business.
 */
export async function getStaffById(
  businessId: string,
  staffMemberId: string,
  signal?: AbortSignal
): Promise<StaffMemberItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}`
  return await apiClient.get<StaffMemberItem>(path, { signal })
}

/**
 * Creates a new staff profile (with or without login email / contact details).
 */
export async function createStaff(
  businessId: string,
  payload: UpsertStaffPayload,
  signal?: AbortSignal
): Promise<StaffMemberItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff`
  return await apiClient.post<StaffMemberItem>(path, payload, { signal })
}

/**
 * Updates an existing staff profile's core details.
 */
export async function updateStaff(
  businessId: string,
  staffMemberId: string,
  payload: UpsertStaffPayload,
  signal?: AbortSignal
): Promise<StaffMemberItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}`
  return await apiClient.put<StaffMemberItem>(path, payload, { signal })
}

/**
 * Activates or deactivates a staff member via `PATCH .../staff/{staffMemberId}/status`.
 */
export async function updateStaffStatus(
  businessId: string,
  staffMemberId: string,
  isActive: boolean,
  signal?: AbortSignal
): Promise<StaffMemberItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/status`
  return await apiClient.patch<StaffMemberItem>(path, { isActive }, { signal })
}

/**
 * Deletes an unreferenced staff member or soft-deactivates them if referenced by bookings/schedules.
 */
export async function deleteStaff(
  businessId: string,
  staffMemberId: string,
  signal?: AbortSignal
): Promise<void> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}`
  await apiClient.delete<void>(path, { signal })
}

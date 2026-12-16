import { apiClient } from "../../lib/apiClient"

export type StaffExceptionType = "blocked" | "extraAvailability"

export interface StaffExceptionItem {
  id: string
  businessId: string
  staffMemberId: string
  startAt: string
  endAt: string
  exceptionType: StaffExceptionType
  reason: string | null
  createdAt: string
}

export interface CreateStaffExceptionRequest {
  startAt: string
  endAt: string
  exceptionType: StaffExceptionType
  reason?: string | null
}

export async function listStaffExceptions(
  businessId: string,
  staffMemberId: string,
  params?: { from?: string; to?: string },
  signal?: AbortSignal
): Promise<StaffExceptionItem[]> {
  const searchParams = new URLSearchParams()
  if (params?.from) {
    searchParams.set("from", params.from)
  }
  if (params?.to) {
    searchParams.set("to", params.to)
  }

  const query = searchParams.toString()
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/exceptions${query ? `?${query}` : ""}`
  return await apiClient.get<StaffExceptionItem[]>(path, { signal })
}

export async function createStaffException(
  businessId: string,
  staffMemberId: string,
  payload: CreateStaffExceptionRequest,
  signal?: AbortSignal
): Promise<StaffExceptionItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/exceptions`
  return await apiClient.post<StaffExceptionItem>(path, payload, { signal })
}

export async function deleteStaffException(
  businessId: string,
  staffMemberId: string,
  exceptionId: string,
  signal?: AbortSignal
): Promise<void> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/exceptions/${encodeURIComponent(exceptionId)}`
  await apiClient.delete<void>(path, { signal })
}

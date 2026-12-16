import { apiClient } from "../../lib/apiClient"

export interface StaffShiftItem {
  id?: string
  startTime: string
  endTime: string
  effectiveFrom?: string | null
  effectiveTo?: string | null
}

export interface StaffDaySchedule {
  dayOfWeek: string
  shifts: StaffShiftItem[]
}

export interface StaffScheduleResponse {
  staffMemberId: string
  businessTimeZone: string
  days: StaffDaySchedule[]
}

export interface UpdateStaffScheduleRequest {
  days: Array<{
    dayOfWeek: string
    shifts: Array<{
      startTime: string
      endTime: string
      effectiveFrom?: string | null
      effectiveTo?: string | null
    }>
  }>
}

export async function getStaffSchedule(
  businessId: string,
  staffMemberId: string,
  signal?: AbortSignal
): Promise<StaffScheduleResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/schedules`
  return await apiClient.get<StaffScheduleResponse>(path, { signal })
}

export async function replaceStaffSchedule(
  businessId: string,
  staffMemberId: string,
  payload: UpdateStaffScheduleRequest,
  signal?: AbortSignal
): Promise<StaffScheduleResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/schedules`
  return await apiClient.put<StaffScheduleResponse>(path, payload, { signal })
}

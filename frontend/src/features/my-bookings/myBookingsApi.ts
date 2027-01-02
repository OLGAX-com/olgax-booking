import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse, PagedResponse } from "../../types/api"

export type MyAppointmentsScope = "upcoming" | "past" | "all"

export interface MyAppointmentServiceItem {
  serviceName: string
  durationMinutes: number
  staffName: string
}

export interface MyAppointmentItem {
  appointmentId: string
  businessId: string
  businessName: string
  businessSlug: string
  businessTimeZoneId: string
  startsAtUtc: string
  endsAtUtc: string
  status: string
  totalAmount: MoneyResponse
  customerNotes: string | null
  services: MyAppointmentServiceItem[]
}

export interface ListMyAppointmentsParams {
  scope?: MyAppointmentsScope
  page?: number
  pageSize?: number
}

export async function getMyAppointments(
  params: ListMyAppointmentsParams = {},
  signal?: AbortSignal,
): Promise<PagedResponse<MyAppointmentItem>> {
  const search = new URLSearchParams()
  if (params.scope) {
    search.set("scope", params.scope)
  }
  if (params.page) {
    search.set("page", String(params.page))
  }
  if (params.pageSize) {
    search.set("pageSize", String(params.pageSize))
  }

  const qs = search.toString()
  const path = qs ? `/api/v1/me/appointments?${qs}` : "/api/v1/me/appointments"
  return await apiClient.get<PagedResponse<MyAppointmentItem>>(path, { signal })
}

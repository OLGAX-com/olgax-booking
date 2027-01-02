import { apiClient } from "../../lib/apiClient"
import type { PagedResponse } from "../../types/api"
import type { AppointmentListItem, ListAppointmentsParams } from "../appointments/appointmentsApi"

export interface BusinessCustomerResponse {
  id: string
  businessId: string
  userId: string | null
  fullName: string
  email: string | null
  phone: string | null
  notes: string | null
  createdAtUtc: string
  updatedAtUtc: string
}

export interface ListBusinessCustomersParams {
  page?: number
  pageSize?: number
  search?: string
  sortBy?: "fullName" | "email" | "createdAt"
  sortDirection?: "asc" | "desc"
}

export type SaveCustomerRequest = Pick<
  BusinessCustomerResponse,
  "fullName" | "email" | "phone" | "notes"
>

function customersPath(businessId: string, customerId?: string) {
  const base = `/api/v1/businesses/${encodeURIComponent(businessId)}/customers`
  return customerId === undefined ? base : `${base}/${encodeURIComponent(customerId)}`
}

export async function listBusinessCustomers(
  businessId: string,
  params: ListBusinessCustomersParams = {},
  signal?: AbortSignal,
): Promise<PagedResponse<BusinessCustomerResponse>> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 50))
  if (params.search && params.search.trim().length > 0) {
    searchParams.set("search", params.search.trim())
  }
  if (params.sortBy) searchParams.set("sortBy", params.sortBy)
  if (params.sortDirection) searchParams.set("sortDirection", params.sortDirection)
  const path = `${customersPath(businessId)}?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<BusinessCustomerResponse>>(path, { signal })
}

export function getBusinessCustomer(businessId: string, customerId: string, signal?: AbortSignal) {
  return apiClient.get<BusinessCustomerResponse>(customersPath(businessId, customerId), { signal })
}

type CustomerHistoryParams = Pick<ListAppointmentsParams, "page" | "pageSize" | "sortBy" | "sortDirection">

export function listCustomerAppointments(
  businessId: string,
  customerId: string,
  params: CustomerHistoryParams,
  signal?: AbortSignal,
) {
  const query = new URLSearchParams()
  if (params.page !== undefined) query.set("page", String(params.page))
  if (params.pageSize !== undefined) query.set("pageSize", String(params.pageSize))
  if (params.sortBy) query.set("sortBy", params.sortBy)
  if (params.sortDirection) query.set("sortDirection", params.sortDirection)
  const path = `${customersPath(businessId, customerId)}/appointments?${query}`
  return apiClient.get<PagedResponse<AppointmentListItem>>(path, { signal })
}

export function createBusinessCustomer(businessId: string, payload: SaveCustomerRequest) {
  return apiClient.post<BusinessCustomerResponse>(customersPath(businessId), payload)
}

export function updateBusinessCustomer(businessId: string, customerId: string, payload: SaveCustomerRequest) {
  return apiClient.put<BusinessCustomerResponse>(customersPath(businessId, customerId), payload)
}

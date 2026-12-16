import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse, PagedResponse } from "../../types/api"

export interface ServiceItem {
  id: string
  businessId: string
  name: string
  description: string | null
  durationMinutes: number
  price: MoneyResponse
  isActive: boolean
  createdAt: string
  updatedAt: string
}

export type ServiceSortField = "name" | "durationMinutes" | "price" | "createdAt"

export interface ListServicesParams {
  page?: number
  pageSize?: number
  sortBy?: ServiceSortField
  sortDirection?: "asc" | "desc"
  isActive?: boolean
  search?: string
}

export interface SaveServicePayload {
  name: string
  description: string | null
  durationMinutes: number
  price: number
}

export async function listServices(
  businessId: string,
  params: ListServicesParams = {},
  signal?: AbortSignal
): Promise<PagedResponse<ServiceItem>> {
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

  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/services?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<ServiceItem>>(path, { signal })
}

export async function createService(
  businessId: string,
  payload: SaveServicePayload,
  signal?: AbortSignal
): Promise<ServiceItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/services`
  return await apiClient.post<ServiceItem>(path, payload, { signal })
}

export async function updateService(
  businessId: string,
  serviceId: string,
  payload: SaveServicePayload,
  signal?: AbortSignal
): Promise<ServiceItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/services/${encodeURIComponent(serviceId)}`
  return await apiClient.put<ServiceItem>(path, payload, { signal })
}

export async function updateServiceStatus(
  businessId: string,
  serviceId: string,
  isActive: boolean,
  signal?: AbortSignal
): Promise<ServiceItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/services/${encodeURIComponent(serviceId)}/status`
  return await apiClient.patch<ServiceItem>(path, { isActive }, { signal })
}

export async function deleteService(
  businessId: string,
  serviceId: string,
  signal?: AbortSignal
): Promise<void> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/services/${encodeURIComponent(serviceId)}`
  await apiClient.delete<void>(path, { signal })
}

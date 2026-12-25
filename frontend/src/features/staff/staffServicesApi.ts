import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse, PagedResponse } from "../../types/api"

export interface AssignedServiceItem {
  serviceId: string
  name: string
  durationMinutes: number
  price: MoneyResponse
  isActive: boolean
  assignedAt: string
}

export interface StaffServicesResponse {
  staffMemberId: string
  services: AssignedServiceItem[]
}

export interface SelectableBusinessService {
  id: string
  businessId: string
  name: string
  description: string | null
  durationMinutes: number
  price: MoneyResponse
  isActive: boolean
}

export async function getStaffAssignedServices(
  businessId: string,
  staffMemberId: string,
  signal?: AbortSignal
): Promise<StaffServicesResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/services`
  return await apiClient.get<StaffServicesResponse>(path, { signal })
}

export async function replaceStaffAssignedServices(
  businessId: string,
  staffMemberId: string,
  serviceIds: string[],
  signal?: AbortSignal
): Promise<StaffServicesResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/staff/${encodeURIComponent(staffMemberId)}/services`
  return await apiClient.put<StaffServicesResponse>(
    path,
    { serviceIds },
    { signal }
  )
}

export async function getSelectableBusinessServices(
  businessId: string,
  signal?: AbortSignal
): Promise<SelectableBusinessService[]> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/services?page=1&pageSize=100&sortBy=name&sortDirection=asc`
  const response = await apiClient.get<
    PagedResponse<SelectableBusinessService>
  >(path, { signal })
  return response.items
}

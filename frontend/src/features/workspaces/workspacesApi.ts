import {
  type BusinessRole,
  type WorkspaceSummary,
} from "../../contexts/workspaceContextStore"
import { apiClient } from "../../lib/apiClient"

export interface CreateBusinessRequest {
  name: string
  slug: string
  timeZone: string
  currency: string
}

export interface BusinessResponse {
  id: string
  name: string
  slug: string
  timeZone: string
  currency: string
  isActive: boolean
  role: BusinessRole
  createdAtUtc: string
}

export interface BusinessProfileResponse extends BusinessResponse {
  updatedAtUtc: string
}

export interface UpdateBusinessProfileRequest {
  name: string
  slug: string
  timeZone: string
  currency: string
}

export interface UpdateBusinessStatusRequest {
  isActive: boolean
}

export function getAccessibleBusinesses(
  signal?: AbortSignal,
): Promise<BusinessResponse[]> {
  return apiClient.get<BusinessResponse[]>("/api/v1/businesses", {
    signal,
  })
}

export function getBusinessProfile(
  businessId: string,
  signal?: AbortSignal,
): Promise<BusinessProfileResponse> {
  return apiClient.get<BusinessProfileResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}`,
    { signal },
  )
}

export function updateBusinessProfile(
  businessId: string,
  payload: UpdateBusinessProfileRequest,
  signal?: AbortSignal,
): Promise<BusinessProfileResponse> {
  return apiClient.put<BusinessProfileResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}`,
    payload,
    { signal },
  )
}

export function updateBusinessStatus(
  businessId: string,
  payload: UpdateBusinessStatusRequest,
  signal?: AbortSignal,
): Promise<BusinessProfileResponse> {
  return apiClient.patch<BusinessProfileResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}/status`,
    payload,
    { signal },
  )
}

export function deleteBusiness(
  businessId: string,
  signal?: AbortSignal,
): Promise<void> {
  return apiClient.delete<void>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}`,
    { signal },
  )
}

export function createBusiness(
  payload: CreateBusinessRequest,
  signal?: AbortSignal,
): Promise<BusinessResponse> {
  return apiClient.post<BusinessResponse>("/api/v1/businesses", payload, {
    signal,
  })
}

export function toWorkspaceSummary(
  business: BusinessResponse,
): WorkspaceSummary {
  return {
    id: business.id,
    name: business.name,
    slug: business.slug,
    role: business.role,
    timeZone: business.timeZone,
    currency: business.currency,
  }
}

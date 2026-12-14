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

export function getAccessibleBusinesses(
  signal?: AbortSignal,
): Promise<BusinessResponse[]> {
  return apiClient.get<BusinessResponse[]>("/api/v1/businesses", {
    signal,
  })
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

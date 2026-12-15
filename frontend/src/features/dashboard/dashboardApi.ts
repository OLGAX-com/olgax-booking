import { apiClient } from "../../lib/apiClient"
import type { BusinessDashboardOverview } from "./types"

export interface DashboardRequestOptions {
  date?: string
  signal?: AbortSignal
}

/**
 * Fetches live business overview dashboard data (`M5-F01` / Task 71).
 * Endpoint: `GET /api/v1/businesses/{businessId}/dashboard/overview`
 */
export async function getDashboardOverview(
  businessId: string,
  options?: DashboardRequestOptions
): Promise<BusinessDashboardOverview> {
  const query = options?.date
    ? `?date=${encodeURIComponent(options.date)}`
    : ""
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/dashboard/overview${query}`

  return await apiClient.get<BusinessDashboardOverview>(path, {
    signal: options?.signal,
  })
}

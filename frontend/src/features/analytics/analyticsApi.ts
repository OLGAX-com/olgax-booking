import {
  apiClient,
  ApiError,
  buildApiUrl,
  type ApiMethodOptions,
} from "../../lib/apiClient"
import type {
  AnalyticsDateRange,
  AnalyticsGranularity,
  AnalyticsOverviewResponse,
  AnalyticsTrendsResponse,
  RevenueAnalyticsResponse,
  ServicePerformanceAnalyticsResponse,
  StaffPerformanceAnalyticsResponse,
} from "./types"

function buildDateRangeQuery(range: AnalyticsDateRange): string {
  const params = new URLSearchParams()
  if (range.startDate) {
    params.set("startDate", range.startDate)
  }
  if (range.endDate) {
    params.set("endDate", range.endDate)
  }
  const qs = params.toString()
  return qs ? `?${qs}` : ""
}

export function getAnalyticsOverview(
  businessId: string,
  range: AnalyticsDateRange,
  options?: ApiMethodOptions,
): Promise<AnalyticsOverviewResponse> {
  return apiClient.get<AnalyticsOverviewResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}/analytics/overview${buildDateRangeQuery(range)}`,
    options,
  )
}

export function getRevenueAnalytics(
  businessId: string,
  range: AnalyticsDateRange,
  options?: ApiMethodOptions,
): Promise<RevenueAnalyticsResponse> {
  return apiClient.get<RevenueAnalyticsResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}/analytics/revenue${buildDateRangeQuery(range)}`,
    options,
  )
}

export function getServicePerformance(
  businessId: string,
  range: AnalyticsDateRange,
  options?: ApiMethodOptions,
): Promise<ServicePerformanceAnalyticsResponse> {
  return apiClient.get<ServicePerformanceAnalyticsResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}/analytics/services${buildDateRangeQuery(range)}`,
    options,
  )
}

export function getStaffPerformance(
  businessId: string,
  range: AnalyticsDateRange,
  options?: ApiMethodOptions,
): Promise<StaffPerformanceAnalyticsResponse> {
  return apiClient.get<StaffPerformanceAnalyticsResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}/analytics/staff${buildDateRangeQuery(range)}`,
    options,
  )
}

export function getAnalyticsTrends(
  businessId: string,
  range: AnalyticsDateRange,
  granularity: AnalyticsGranularity,
  options?: ApiMethodOptions,
): Promise<AnalyticsTrendsResponse> {
  const params = new URLSearchParams()
  if (range.startDate) {
    params.set("startDate", range.startDate)
  }
  if (range.endDate) {
    params.set("endDate", range.endDate)
  }
  params.set("granularity", granularity)

  return apiClient.get<AnalyticsTrendsResponse>(
    `/api/v1/businesses/${encodeURIComponent(businessId)}/analytics/trends?${params.toString()}`,
    options,
  )
}

function extractDownloadFilename(
  contentDisposition: string | null,
  fallbackName: string,
): string {
  if (!contentDisposition) {
    return fallbackName
  }

  const match = /filename="?([^";]+)"?/i.exec(contentDisposition)
  return match?.[1]?.trim() || fallbackName
}

export async function downloadOperationalCsvReport(
  businessId: string,
  reportKind: "appointments" | "payments",
  range: AnalyticsDateRange,
  accessToken: string | null,
): Promise<string> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/reports/${reportKind}.csv${buildDateRangeQuery(range)}`
  const url = buildApiUrl(path)
  const headers = new Headers({ Accept: "text/csv" })

  if (accessToken && accessToken.trim().length > 0) {
    headers.set("Authorization", `Bearer ${accessToken.trim()}`)
  }

  const response = await fetch(url, {
    method: "GET",
    headers,
    credentials: "include",
  })

  if (!response.ok) {
    throw new ApiError({
      status: response.status,
      title: `CSV Export Failed (${response.status})`,
      message:
        response.status === 403
          ? "Only business owners and admins can export operational reports."
          : `Unable to export ${reportKind} CSV report right now.`,
    })
  }

  const blob = await response.blob()
  const fallbackName = `${reportKind}-${range.startDate}-${range.endDate}.csv`
  const fileName = extractDownloadFilename(
    response.headers.get("Content-Disposition"),
    fallbackName,
  )

  const objectUrl = URL.createObjectURL(blob)
  try {
    const anchor = document.createElement("a")
    anchor.href = objectUrl
    anchor.download = fileName
    document.body.appendChild(anchor)
    anchor.click()
    anchor.remove()
  } finally {
    URL.revokeObjectURL(objectUrl)
  }

  return fileName
}

import {
  apiClient,
  getApiBaseUrl as getSharedApiBaseUrl,
  isApiError,
} from "../../lib/apiClient"
import type {
  AuditLogQueryParams,
  AuditLogsResponse,
  BusinessHolidayItem,
  BusinessOperatingHoursResponse,
  BusinessSettingsResponse,
  CreateBusinessHolidayRequest,
  ProblemDetailsResponse,
  SettingsValidationErrors,
  UpdateBusinessOperatingHoursRequest,
  UpdateBusinessSettingsRequest,
  ValidationProblemDetailsResponse,
} from "./types"
import {
  formatProblemDetailsMessage,
  mapValidationProblemDetails,
} from "./validation"

export interface SettingsRequestOptions {
  /** Optional in-memory JWT access token provider (`D1` / `SF-08`). */
  getAccessToken?: () => string | null
  signal?: AbortSignal
}

/**
 * Typed error raised by the Module 5 Business Settings API client,
 * preserving HTTP status, `ProblemDetails`, and field-level `ValidationProblemDetails`.
 */
export class SettingsApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetailsResponse
  readonly validationErrors?: SettingsValidationErrors
  readonly unmatchedValidationMessages: string[]

  constructor(
    message: string,
    status: number,
    problem?: ProblemDetailsResponse,
    validationErrors?: SettingsValidationErrors,
    unmatchedValidationMessages: string[] = []
  ) {
    super(message)
    this.name = "SettingsApiError"
    this.status = status
    this.problem = problem
    this.validationErrors = validationErrors
    this.unmatchedValidationMessages = unmatchedValidationMessages
  }
}

function getApiBaseUrl(): string {
  return getSharedApiBaseUrl()
}

function toSettingsApiError(error: unknown): SettingsApiError {
  if (error instanceof SettingsApiError) {
    return error
  }

  if (isApiError(error)) {
    const problem: ValidationProblemDetailsResponse = {
      type: error.problemDetails?.type,
      title: error.problemDetails?.title ?? error.title,
      status: error.status,
      detail: error.detail,
      instance: error.problemDetails?.instance,
      traceId: error.traceId,
      errors: error.validationErrors,
    }

    if (error.status === 400 && error.validationErrors) {
      const { errors, unmatchedMessages } = mapValidationProblemDetails(problem)
      return new SettingsApiError(
        formatProblemDetailsMessage(
          problem,
          "Please correct the highlighted settings fields."
        ),
        error.status,
        problem,
        errors,
        unmatchedMessages
      )
    }

    const fallbackByStatus: Record<number, string> = {
      401: "Your session has expired. Please sign in again.",
      403: "You do not have permission to manage settings for this business.",
      404: "The requested business settings could not be found.",
    }

    return new SettingsApiError(
      formatProblemDetailsMessage(
        problem,
        error.message ||
          fallbackByStatus[error.status] ||
          `Request failed with status ${error.status}.`
      ),
      error.status,
      problem
    )
  }

  return new SettingsApiError(
    error instanceof Error
      ? error.message
      : "An unexpected error occurred while communicating with the server.",
    0
  )
}

function buildHeaders(
  options?: SettingsRequestOptions,
  hasJsonBody = false
): HeadersInit {
  const headers: Record<string, string> = {
    Accept: "application/json",
  }

  if (hasJsonBody) {
    headers["Content-Type"] = "application/json"
  }

  const token = options?.getAccessToken?.()
  if (token) {
    headers.Authorization = `Bearer ${token}`
  }

  return headers
}

async function parseProblemResponse(
  response: Response
): Promise<SettingsApiError> {
  let problem: ValidationProblemDetailsResponse | undefined

  try {
    problem = (await response.json()) as ValidationProblemDetailsResponse
  } catch {
    problem = undefined
  }

  if (response.status === 400 && problem?.errors) {
    const { errors, unmatchedMessages } = mapValidationProblemDetails(problem)
    return new SettingsApiError(
      formatProblemDetailsMessage(
        problem,
        "Please correct the highlighted settings fields."
      ),
      response.status,
      problem,
      errors,
      unmatchedMessages
    )
  }

  const fallbackByStatus: Record<number, string> = {
    401: "Your session has expired. Please sign in again.",
    403: "You do not have permission to manage settings for this business.",
    404: "The requested business settings could not be found.",
  }

  return new SettingsApiError(
    formatProblemDetailsMessage(
      problem,
      fallbackByStatus[response.status] ??
        `Request failed with status ${response.status}.`
    ),
    response.status,
    problem
  )
}

/**
 * Fetches business booking and notification policy settings (`M5-F04`).
 * Endpoint: `GET /api/v1/businesses/{businessId}/settings`
 */
export async function getBusinessSettings(
  businessId: string,
  options?: SettingsRequestOptions
): Promise<BusinessSettingsResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/settings`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.get<BusinessSettingsResponse>(path, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "GET",
    headers: buildHeaders(options),
    credentials: "include",
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as BusinessSettingsResponse
}

/**
 * Updates business booking and notification policy settings (`M5-F04`).
 * Endpoint: `PUT /api/v1/businesses/{businessId}/settings`
 */
export async function updateBusinessSettings(
  businessId: string,
  payload: UpdateBusinessSettingsRequest,
  options?: SettingsRequestOptions
): Promise<BusinessSettingsResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/settings`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.put<BusinessSettingsResponse>(path, payload, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "PUT",
    headers: buildHeaders(options, true),
    credentials: "include",
    body: JSON.stringify(payload),
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as BusinessSettingsResponse
}

/**
 * Fetches paginated, filterable business audit logs (`M5-F06`).
 * Endpoint: `GET /api/v1/businesses/{businessId}/audit-logs?page=1&pageSize=20&...`
 */
export async function getBusinessAuditLogs(
  businessId: string,
  params: AuditLogQueryParams = {},
  options?: SettingsRequestOptions
): Promise<AuditLogsResponse> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 20))

  if (params.sortBy) {
    searchParams.set("sortBy", params.sortBy)
  }
  if (params.sortDirection) {
    searchParams.set("sortDirection", params.sortDirection)
  }
  if (params.entityType) {
    searchParams.set("entityType", params.entityType)
  }
  if (params.startDate) {
    searchParams.set("startDate", params.startDate)
  }
  if (params.endDate) {
    searchParams.set("endDate", params.endDate)
  }
  if (params.actor) {
    searchParams.set("actor", params.actor)
  }

  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/audit-logs?${searchParams.toString()}`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.get<AuditLogsResponse>(path, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "GET",
    headers: buildHeaders(options),
    credentials: "include",
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as AuditLogsResponse
}

/**
 * Fetches weekly operating hours (`M5-F05`).
 * Endpoint: `GET /api/v1/businesses/{businessId}/business-hours`
 */
export async function getBusinessOperatingHours(
  businessId: string,
  options?: SettingsRequestOptions
): Promise<BusinessOperatingHoursResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/business-hours`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.get<BusinessOperatingHoursResponse>(path, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "GET",
    headers: buildHeaders(options),
    credentials: "include",
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as BusinessOperatingHoursResponse
}

/**
 * Updates weekly operating hours (`M5-F05`).
 * Endpoint: `PUT /api/v1/businesses/{businessId}/business-hours`
 */
export async function updateBusinessOperatingHours(
  businessId: string,
  payload: UpdateBusinessOperatingHoursRequest,
  options?: SettingsRequestOptions
): Promise<BusinessOperatingHoursResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/business-hours`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.put<BusinessOperatingHoursResponse>(path, payload, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "PUT",
    headers: buildHeaders(options, true),
    credentials: "include",
    body: JSON.stringify(payload),
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as BusinessOperatingHoursResponse
}

/**
 * Fetches full-day business holidays (`M5-F05`).
 * Endpoint: `GET /api/v1/businesses/{businessId}/holidays`
 */
export async function getBusinessHolidays(
  businessId: string,
  options?: SettingsRequestOptions
): Promise<BusinessHolidayItem[]> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/holidays`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.get<BusinessHolidayItem[]>(path, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "GET",
    headers: buildHeaders(options),
    credentials: "include",
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as BusinessHolidayItem[]
}

/**
 * Adds a full-day business holiday (`M5-F05`).
 * Endpoint: `POST /api/v1/businesses/{businessId}/holidays`
 */
export async function createBusinessHoliday(
  businessId: string,
  payload: CreateBusinessHolidayRequest,
  options?: SettingsRequestOptions
): Promise<BusinessHolidayItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/holidays`
  if (!options?.getAccessToken) {
    try {
      return await apiClient.post<BusinessHolidayItem>(path, payload, {
        signal: options?.signal,
      })
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "POST",
    headers: buildHeaders(options, true),
    credentials: "include",
    body: JSON.stringify(payload),
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }

  return (await response.json()) as BusinessHolidayItem
}

/**
 * Removes a full-day business holiday (`M5-F05`).
 * Endpoint: `DELETE /api/v1/businesses/{businessId}/holidays/{holidayId}`
 */
export async function deleteBusinessHoliday(
  businessId: string,
  holidayId: string,
  options?: SettingsRequestOptions
): Promise<void> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/holidays/${encodeURIComponent(holidayId)}`
  if (!options?.getAccessToken) {
    try {
      await apiClient.delete<void>(path, {
        signal: options?.signal,
      })
      return
    } catch (error) {
      throw toSettingsApiError(error)
    }
  }

  const url = `${getApiBaseUrl()}${path}`
  const response = await fetch(url, {
    method: "DELETE",
    headers: buildHeaders(options),
    credentials: "include",
    signal: options?.signal,
  })

  if (!response.ok) {
    throw await parseProblemResponse(response)
  }
}

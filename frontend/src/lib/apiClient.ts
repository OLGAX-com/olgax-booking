import type { ProblemDetails, ValidationProblemDetails } from "../types/api"

export const DEFAULT_API_BASE_URL = "http://localhost:5208"

export type HttpMethod = "GET" | "POST" | "PUT" | "PATCH" | "DELETE"

export type AccessTokenProvider = () => string | null

export interface ApiRequestOptions {
  method?: HttpMethod
  body?: unknown
  headers?: HeadersInit
  signal?: AbortSignal
}

export type ApiMethodOptions = Omit<ApiRequestOptions, "method" | "body">

export interface ApiErrorOptions {
  status: number
  title: string
  message: string
  detail?: string
  traceId?: string
  code?: string
  problemDetails?: ProblemDetails
  validationErrors?: Record<string, string[]>
  retryAfter?: string
  isNetworkError?: boolean
  isAborted?: boolean
  cause?: unknown
}

const ABSOLUTE_URL_SCHEME_PATTERN = /^[a-zA-Z][a-zA-Z\d+\-.]*:/

const PROBLEM_DETAILS_KEYS = new Set([
  "type",
  "title",
  "status",
  "detail",
  "instance",
  "traceId",
  "code",
  "errors",
])

let accessTokenProvider: AccessTokenProvider | null = null

export function setAccessTokenProvider(
  provider: AccessTokenProvider | null,
): void {
  accessTokenProvider = provider
}

export function clearAccessTokenProvider(): void {
  accessTokenProvider = null
}

export function getApiBaseUrl(): string {
  const configured = import.meta.env.VITE_API_BASE_URL?.trim()
  const baseUrl =
    configured && configured.length > 0 ? configured : DEFAULT_API_BASE_URL
  return baseUrl.replace(/\/+$/, "")
}

export function buildApiUrl(path: string): string {
  const trimmedPath = path.trim()

  if (
    trimmedPath.length === 0 ||
    ABSOLUTE_URL_SCHEME_PATTERN.test(trimmedPath) ||
    trimmedPath.startsWith("//") ||
    trimmedPath.startsWith("\\")
  ) {
    throw new ApiError({
      status: 0,
      title: "Invalid Request URL",
      message:
        "API requests must use a relative path targeting the configured API origin. External or absolute URLs are not allowed.",
    })
  }

  const baseUrl = getApiBaseUrl()
  const normalizedPath = trimmedPath.startsWith("/")
    ? trimmedPath
    : `/${trimmedPath}`
  const candidateUrl = `${baseUrl}${normalizedPath}`

  let expectedOrigin: string
  let resolvedUrl: URL
  try {
    expectedOrigin = new URL(baseUrl).origin
    resolvedUrl = new URL(candidateUrl)
  } catch (urlError) {
    throw new ApiError({
      status: 0,
      title: "Invalid Request URL",
      message: "API requests must resolve to a valid configured API origin.",
      cause: urlError,
    })
  }

  if (resolvedUrl.origin !== expectedOrigin) {
    throw new ApiError({
      status: 0,
      title: "Invalid Request URL",
      message: "API requests must resolve to the configured API origin.",
    })
  }

  return resolvedUrl.toString()
}

export class ApiError extends Error {
  readonly status: number
  readonly title: string
  readonly detail?: string
  readonly traceId?: string
  readonly code?: string
  readonly problemDetails?: ProblemDetails
  readonly validationErrors?: Record<string, string[]>
  readonly retryAfter?: string
  readonly isNetworkError: boolean
  readonly isAborted: boolean

  constructor(options: ApiErrorOptions) {
    super(
      options.message,
      options.cause !== undefined ? { cause: options.cause } : undefined,
    )
    this.name = "ApiError"
    this.status = options.status
    this.title = options.title
    this.detail = options.detail
    this.traceId = options.traceId
    this.code = options.code
    this.problemDetails = options.problemDetails
    this.validationErrors = options.validationErrors
    this.retryAfter = options.retryAfter
    this.isNetworkError = options.isNetworkError ?? false
    this.isAborted = options.isAborted ?? false
  }

  get isValidationError(): boolean {
    return (
      this.validationErrors !== undefined &&
      Object.keys(this.validationErrors).length > 0
    )
  }
}

export function isApiError(error: unknown): error is ApiError {
  return error instanceof ApiError
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value)
}

function isJsonContentType(contentType: string | null): boolean {
  if (!contentType) {
    return false
  }

  const mimeType = contentType.split(";")[0]?.trim().toLowerCase() ?? ""
  return (
    mimeType === "application/json" ||
    mimeType === "application/problem+json" ||
    mimeType.endsWith("+json")
  )
}

function extractValidationErrors(
  value: unknown,
): Record<string, string[]> | undefined {
  if (!isRecord(value)) {
    return undefined
  }

  const normalized: Record<string, string[]> = {}
  let hasEntries = false

  for (const [field, messages] of Object.entries(value)) {
    if (!Array.isArray(messages)) {
      return undefined
    }

    const stringMessages = messages.filter(
      (item): item is string => typeof item === "string",
    )
    normalized[field] = stringMessages
    hasEntries = true
  }

  return hasEntries ? normalized : undefined
}

function isProblemDetails(value: unknown): value is ProblemDetails {
  if (!isRecord(value)) {
    return false
  }

  return Object.keys(value).some((key) => PROBLEM_DETAILS_KEYS.has(key))
}

function isValidationProblemDetails(
  value: unknown,
): value is ValidationProblemDetails {
  return (
    isProblemDetails(value) &&
    extractValidationErrors(value.errors) !== undefined
  )
}

function createHttpStatusFallback(response: Response): {
  title: string
  message: string
} {
  const statusText = response.statusText.trim()
  const title =
    statusText.length > 0 ? statusText : `HTTP ${response.status}`
  const message =
    statusText.length > 0
      ? `Request failed with status ${response.status} (${statusText}).`
      : `Request failed with status ${response.status}.`

  return { title, message }
}

function prepareRequestBody(
  body: unknown,
  headers: Headers,
): BodyInit | undefined {
  if (body === undefined || body === null) {
    return undefined
  }

  if (body instanceof FormData) {
    return body
  }

  if (
    typeof body === "string" ||
    body instanceof Blob ||
    body instanceof URLSearchParams ||
    body instanceof ArrayBuffer ||
    ArrayBuffer.isView(body)
  ) {
    return body as BodyInit
  }

  if (!headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json")
  }

  return JSON.stringify(body)
}

async function parseErrorResponse(response: Response): Promise<ApiError> {
  const retryAfter = response.headers.get("Retry-After") ?? undefined
  const contentType = response.headers.get("Content-Type")
  const fallback = createHttpStatusFallback(response)

  let rawText: string
  try {
    rawText = await response.text()
  } catch (readError) {
    return new ApiError({
      status: response.status,
      title: fallback.title,
      message: fallback.message,
      retryAfter,
      cause: readError,
    })
  }

  const trimmed = rawText.trim()
  if (trimmed.length === 0) {
    return new ApiError({
      status: response.status,
      title: fallback.title,
      message: fallback.message,
      retryAfter,
    })
  }

  if (isJsonContentType(contentType)) {
    try {
      const parsed: unknown = JSON.parse(trimmed)

      if (isProblemDetails(parsed)) {
        const title =
          typeof parsed.title === "string" && parsed.title.trim().length > 0
            ? parsed.title
            : fallback.title
        const detail =
          typeof parsed.detail === "string" && parsed.detail.trim().length > 0
            ? parsed.detail
            : undefined
        const traceId =
          typeof parsed.traceId === "string" && parsed.traceId.trim().length > 0
            ? parsed.traceId
            : undefined
        const code =
          typeof parsed.code === "string" && parsed.code.trim().length > 0
            ? parsed.code
            : undefined
        const validationErrors = isValidationProblemDetails(parsed)
          ? extractValidationErrors(parsed.errors)
          : undefined

        return new ApiError({
          status: response.status,
          title,
          message: detail ?? title,
          detail,
          traceId,
          code,
          problemDetails: parsed,
          validationErrors,
          retryAfter,
        })
      }

      if (isRecord(parsed)) {
        const messageCandidate =
          typeof parsed.message === "string" && parsed.message.trim().length > 0
            ? parsed.message.trim()
            : typeof parsed.error === "string" && parsed.error.trim().length > 0
              ? parsed.error.trim()
              : undefined

        if (messageCandidate) {
          return new ApiError({
            status: response.status,
            title: fallback.title,
            message: messageCandidate,
            detail: messageCandidate,
            retryAfter,
          })
        }
      }

      return new ApiError({
        status: response.status,
        title: fallback.title,
        message: fallback.message,
        retryAfter,
      })
    } catch (parseError) {
      return new ApiError({
        status: response.status,
        title: fallback.title,
        message: fallback.message,
        retryAfter,
        cause: parseError,
      })
    }
  }

  const isHtml =
    contentType?.toLowerCase().includes("text/html") ||
    trimmed.startsWith("<")

  return new ApiError({
    status: response.status,
    title: fallback.title,
    message: isHtml ? fallback.message : trimmed,
    detail: isHtml ? undefined : trimmed,
    retryAfter,
  })
}

async function parseSuccessResponse<TResponse>(
  response: Response,
): Promise<TResponse> {
  if (response.status === 204 || response.status === 205) {
    return undefined as TResponse
  }

  const contentType = response.headers.get("Content-Type")
  const rawText = await response.text()

  if (rawText.trim().length === 0) {
    return undefined as TResponse
  }

  if (!isJsonContentType(contentType)) {
    throw new ApiError({
      status: response.status,
      title: "Unexpected Response Format",
      message: `Expected a JSON response but received "${contentType ?? "unknown"}".`,
    })
  }

  try {
    return JSON.parse(rawText) as TResponse
  } catch (parseError) {
    throw new ApiError({
      status: response.status,
      title: "Invalid JSON Response",
      message: "The server returned malformed JSON.",
      cause: parseError,
    })
  }
}

export async function apiRequest<TResponse = void>(
  path: string,
  options: ApiRequestOptions = {},
): Promise<TResponse> {
  const url = buildApiUrl(path)
  const method: HttpMethod = options.method ?? "GET"
  const headers = new Headers(options.headers)

  if (!headers.has("Accept")) {
    headers.set("Accept", "application/json")
  }

  if (!headers.has("Authorization") && accessTokenProvider) {
    const token = accessTokenProvider()?.trim()
    if (token && token.length > 0) {
      headers.set("Authorization", `Bearer ${token}`)
    }
  }

  const body = prepareRequestBody(options.body, headers)

  let response: Response
  try {
    response = await fetch(url, {
      method,
      headers,
      body,
      credentials: "include",
      signal: options.signal,
    })
  } catch (error) {
    const isAborted =
      Boolean(options.signal?.aborted) ||
      (error instanceof Error && error.name === "AbortError")

    throw new ApiError({
      status: 0,
      title: isAborted ? "Request Aborted" : "Network Error",
      message: isAborted
        ? "The request was aborted."
        : "Unable to connect to the server. Please check your network connection.",
      isNetworkError: !isAborted,
      isAborted,
      cause: error,
    })
  }

  if (!response.ok) {
    throw await parseErrorResponse(response)
  }

  return parseSuccessResponse<TResponse>(response)
}

export const apiClient = {
  get<TResponse>(path: string, options?: ApiMethodOptions): Promise<TResponse> {
    return apiRequest<TResponse>(path, { ...options, method: "GET" })
  },

  post<TResponse = void>(
    path: string,
    body?: unknown,
    options?: ApiMethodOptions,
  ): Promise<TResponse> {
    return apiRequest<TResponse>(path, { ...options, method: "POST", body })
  },

  put<TResponse = void>(
    path: string,
    body?: unknown,
    options?: ApiMethodOptions,
  ): Promise<TResponse> {
    return apiRequest<TResponse>(path, { ...options, method: "PUT", body })
  },

  patch<TResponse = void>(
    path: string,
    body?: unknown,
    options?: ApiMethodOptions,
  ): Promise<TResponse> {
    return apiRequest<TResponse>(path, { ...options, method: "PATCH", body })
  },

  delete<TResponse = void>(
    path: string,
    options?: ApiMethodOptions,
  ): Promise<TResponse> {
    return apiRequest<TResponse>(path, { ...options, method: "DELETE" })
  },
}

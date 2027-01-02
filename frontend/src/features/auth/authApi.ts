import { apiClient } from "../../lib/apiClient"

export interface RegisterUserRequest {
  fullName: string
  email: string
  password: string
}

export interface UserResponse {
  id: string
  fullName: string
  email: string
  isActive: boolean
  createdAtUtc: string
  emailConfirmed?: boolean
}

export interface VerifyEmailRequest {
  userId: string
  token: string
}

export interface EmailVerificationResponse {
  verified: boolean
  alreadyVerified: boolean
  message: string
}

export interface ResendVerificationRequest {
  email: string
}

export interface ResendVerificationResponse {
  message: string
}

export interface LoginRequest {
  email: string
  password: string
}

export interface LoginResponse {
  accessToken: string
  expiresAtUtc: string
  user: UserResponse
}

let pendingRefreshPromise: Promise<LoginResponse> | null = null

export function registerUser(
  payload: RegisterUserRequest,
  signal?: AbortSignal,
): Promise<UserResponse> {
  return apiClient.post<UserResponse>("/api/v1/auth/register", payload, {
    signal,
  })
}

export function loginUser(
  payload: LoginRequest,
  signal?: AbortSignal,
): Promise<LoginResponse> {
  return apiClient.post<LoginResponse>("/api/v1/auth/login", payload, {
    signal,
  })
}

/**
 * Restores or rotates the short-lived access token from the HttpOnly refresh cookie.
 * Deduplicates concurrent calls so React StrictMode's double-mount never triggers
 * refresh-token reuse detection on the backend.
 */
export function refreshSession(): Promise<LoginResponse> {
  if (!pendingRefreshPromise) {
    pendingRefreshPromise = apiClient
      .post<LoginResponse>("/api/v1/auth/refresh")
      .finally(() => {
        pendingRefreshPromise = null
      })
  }

  return pendingRefreshPromise
}

export function logoutSession(): Promise<void> {
  return apiClient.post<void>("/api/v1/auth/logout")
}

const pendingVerifyRequests = new Map<
  string,
  Promise<EmailVerificationResponse>
>()

/**
 * Confirms a user's email address using a verification link token (`POST /api/v1/auth/verify-email`).
 * Deduplicates concurrent calls for the same pair so React StrictMode never spends extra rate-limit permits.
 */
export function verifyEmail(
  payload: VerifyEmailRequest,
): Promise<EmailVerificationResponse> {
  const key = `${payload.userId}:${payload.token}`
  const existing = pendingVerifyRequests.get(key)
  if (existing) {
    return existing
  }

  const request = apiClient
    .post<EmailVerificationResponse>("/api/v1/auth/verify-email", payload)
    .finally(() => {
      pendingVerifyRequests.delete(key)
    })

  pendingVerifyRequests.set(key, request)
  return request
}

export function resendVerificationEmail(
  payload: ResendVerificationRequest,
  signal?: AbortSignal,
): Promise<ResendVerificationResponse> {
  return apiClient.post<ResendVerificationResponse>(
    "/api/v1/auth/resend-verification",
    payload,
    { signal },
  )
}

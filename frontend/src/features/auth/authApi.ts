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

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

export function registerUser(
  payload: RegisterUserRequest,
  signal?: AbortSignal,
): Promise<UserResponse> {
  return apiClient.post<UserResponse>("/api/v1/auth/register", payload, {
    signal,
  })
}

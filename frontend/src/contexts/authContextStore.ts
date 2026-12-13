import { createContext, useContext } from "react"

export type AuthStatus = "unauthenticated" | "loading" | "authenticated"

export interface AuthUser {
  id: string
  email: string
  fullName: string
}

export interface AuthContextValue {
  user: AuthUser | null
  accessToken: string | null
  status: AuthStatus
  isAuthenticated: boolean
  setSession: (user: AuthUser, accessToken: string) => void
  clearSession: () => void
  setAuthLoading: (isLoading: boolean) => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error("useAuth must be used within an AuthProvider.")
  }

  return context
}

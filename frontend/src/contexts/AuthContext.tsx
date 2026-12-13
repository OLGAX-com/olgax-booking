import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from "react"
import {
  clearAccessTokenProvider,
  setAccessTokenProvider,
} from "../lib/apiClient"
import {
  AuthContext,
  type AuthContextValue,
  type AuthStatus,
  type AuthUser,
} from "./authContextStore"

interface AuthProviderProps {
  children: ReactNode
}

/**
 * Holds authentication session state and the short-lived JWT access token strictly
 * in memory (per architecture decision D1, never localStorage/sessionStorage),
 * and wires the token reader into apiClient without circular dependencies.
 */
export function AuthProvider({ children }: AuthProviderProps) {
  const [user, setUser] = useState<AuthUser | null>(null)
  const [accessToken, setAccessToken] = useState<string | null>(null)
  const [status, setStatus] = useState<AuthStatus>("unauthenticated")

  const tokenRef = useRef<string | null>(null)

  useEffect(() => {
    setAccessTokenProvider(() => tokenRef.current)
    return () => {
      clearAccessTokenProvider()
    }
  }, [])

  const setSession = useCallback((nextUser: AuthUser, nextToken: string) => {
    tokenRef.current = nextToken
    setUser(nextUser)
    setAccessToken(nextToken)
    setStatus("authenticated")
  }, [])

  const clearSession = useCallback(() => {
    tokenRef.current = null
    setUser(null)
    setAccessToken(null)
    setStatus("unauthenticated")
  }, [])

  const setAuthLoading = useCallback((isLoading: boolean) => {
    if (isLoading) {
      setStatus("loading")
      return
    }

    setStatus(tokenRef.current ? "authenticated" : "unauthenticated")
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      accessToken,
      status,
      isAuthenticated: status === "authenticated" && user !== null,
      setSession,
      clearSession,
      setAuthLoading,
    }),
    [user, accessToken, status, setSession, clearSession, setAuthLoading],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

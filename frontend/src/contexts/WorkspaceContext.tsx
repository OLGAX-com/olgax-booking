import {
  useCallback,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react"
import {
  getAccessibleBusinesses,
  toWorkspaceSummary,
} from "../features/workspaces/workspacesApi"
import { isApiError } from "../lib/apiClient"
import { useAuth } from "./authContextStore"
import {
  WorkspaceContext,
  type WorkspaceContextValue,
  type WorkspaceSummary,
} from "./workspaceContextStore"

interface WorkspaceProviderProps {
  children: ReactNode
}

/**
 * Tracks the authenticated user's accessible business workspaces and active
 * businessId. Hydrates active memberships from GET /api/v1/businesses whenever
 * a user signs in, clears automatically when signed out, and bumps workspaceVersion
 * on switches so AppShell resets stale business-scoped UI state.
 */
export function WorkspaceProvider({ children }: WorkspaceProviderProps) {
  const { isAuthenticated, user } = useAuth()
  const [rawWorkspaces, setRawWorkspaces] = useState<WorkspaceSummary[]>([])
  const [rawActiveBusinessId, setRawActiveBusinessId] = useState<string | null>(
    null,
  )
  const [workspaceVersion, setWorkspaceVersion] = useState(0)
  const [loadedForUserId, setLoadedForUserId] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const currentUserId = isAuthenticated ? (user?.id ?? null) : null

  useEffect(() => {
    if (!currentUserId) {
      return
    }

    const controller = new AbortController()

    getAccessibleBusinesses(controller.signal)
      .then((businesses) => {
        if (controller.signal.aborted) {
          return
        }

        const summaries = businesses.map(toWorkspaceSummary)
        setRawWorkspaces(summaries)
        setRawActiveBusinessId((previousId) =>
          previousId &&
          summaries.some((workspace) => workspace.id === previousId)
            ? previousId
            : (summaries[0]?.id ?? null),
        )
        setWorkspaceVersion((version) => version + 1)
        setLoadError(null)
        setLoadedForUserId(currentUserId)
      })
      .catch((fetchError: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(fetchError)
          ? fetchError.message
          : "Could not load your business workspaces. Please try again."
        setLoadError(message)
        setLoadedForUserId(currentUserId)
      })

    return () => {
      controller.abort()
    }
  }, [currentUserId, reloadNonce])

  const workspaces = useMemo(
    () => (currentUserId !== null ? rawWorkspaces : []),
    [currentUserId, rawWorkspaces],
  )
  const activeBusinessId = currentUserId !== null ? rawActiveBusinessId : null
  const isLoading =
    currentUserId !== null &&
    loadedForUserId !== currentUserId &&
    loadError === null
  const error = currentUserId !== null ? loadError : null

  const activeWorkspace = useMemo(
    () =>
      workspaces.find((workspace) => workspace.id === activeBusinessId) ?? null,
    [workspaces, activeBusinessId],
  )

  const reloadWorkspaces = useCallback(() => {
    if (!currentUserId) {
      return
    }

    setLoadError(null)
    setLoadedForUserId(null)
    setReloadNonce((nonce) => nonce + 1)
  }, [currentUserId])

  const setWorkspaces = useCallback(
    (nextWorkspaces: WorkspaceSummary[], initialBusinessId?: string | null) => {
      setRawWorkspaces(nextWorkspaces)
      setRawActiveBusinessId((previousId) => {
        const candidateId =
          initialBusinessId !== undefined ? initialBusinessId : previousId

        return candidateId &&
          nextWorkspaces.some((workspace) => workspace.id === candidateId)
          ? candidateId
          : (nextWorkspaces[0]?.id ?? null)
      })
      setLoadError(null)
      if (currentUserId !== null) {
        setLoadedForUserId(currentUserId)
      }
      setWorkspaceVersion((version) => version + 1)
    },
    [currentUserId],
  )

  const updateWorkspace = useCallback((updatedWorkspace: WorkspaceSummary) => {
    setRawWorkspaces((previous) =>
      previous.map((item) =>
        item.id === updatedWorkspace.id ? updatedWorkspace : item,
      ),
    )
  }, [])

  const removeWorkspace = useCallback(
    (businessId: string) => {
      const remaining = rawWorkspaces.filter((item) => item.id !== businessId)
      setRawWorkspaces(remaining)
      setRawActiveBusinessId((currentId) =>
        currentId === businessId ? (remaining[0]?.id ?? null) : currentId,
      )
      setWorkspaceVersion((version) => version + 1)
    },
    [rawWorkspaces],
  )

  const selectWorkspace = useCallback((businessId: string) => {
    setRawActiveBusinessId(businessId)
    setWorkspaceVersion((version) => version + 1)
  }, [])

  const clearWorkspaces = useCallback(() => {
    setRawWorkspaces([])
    setRawActiveBusinessId(null)
    setLoadError(null)
    setLoadedForUserId(null)
    setWorkspaceVersion((version) => version + 1)
  }, [])

  const value = useMemo<WorkspaceContextValue>(
    () => ({
      workspaces,
      activeBusinessId,
      activeWorkspace,
      workspaceVersion,
      isLoading,
      error,
      reloadWorkspaces,
      setWorkspaces,
      updateWorkspace,
      removeWorkspace,
      selectWorkspace,
      clearWorkspaces,
    }),
    [
      workspaces,
      activeBusinessId,
      activeWorkspace,
      workspaceVersion,
      isLoading,
      error,
      reloadWorkspaces,
      setWorkspaces,
      updateWorkspace,
      removeWorkspace,
      selectWorkspace,
      clearWorkspaces,
    ],
  )

  return (
    <WorkspaceContext.Provider value={value}>
      {children}
    </WorkspaceContext.Provider>
  )
}

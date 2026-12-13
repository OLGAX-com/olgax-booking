import { useCallback, useMemo, useState, type ReactNode } from "react"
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
 * businessId. Derives empty state automatically when logged out and bumps
 * workspaceVersion on switches so AppShell resets stale business-scoped UI state.
 */
export function WorkspaceProvider({ children }: WorkspaceProviderProps) {
  const { isAuthenticated } = useAuth()
  const [rawWorkspaces, setRawWorkspaces] = useState<WorkspaceSummary[]>([])
  const [rawActiveBusinessId, setRawActiveBusinessId] = useState<string | null>(
    null,
  )
  const [workspaceVersion, setWorkspaceVersion] = useState(0)

  const workspaces = useMemo(
    () => (isAuthenticated ? rawWorkspaces : []),
    [isAuthenticated, rawWorkspaces],
  )
  const activeBusinessId = isAuthenticated ? rawActiveBusinessId : null

  const activeWorkspace = useMemo(
    () =>
      workspaces.find((workspace) => workspace.id === activeBusinessId) ?? null,
    [workspaces, activeBusinessId],
  )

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
      setWorkspaceVersion((version) => version + 1)
    },
    [],
  )

  const selectWorkspace = useCallback((businessId: string) => {
    setRawActiveBusinessId(businessId)
    setWorkspaceVersion((version) => version + 1)
  }, [])

  const clearWorkspaces = useCallback(() => {
    setRawWorkspaces([])
    setRawActiveBusinessId(null)
    setWorkspaceVersion((version) => version + 1)
  }, [])

  const value = useMemo<WorkspaceContextValue>(
    () => ({
      workspaces,
      activeBusinessId,
      activeWorkspace,
      workspaceVersion,
      setWorkspaces,
      selectWorkspace,
      clearWorkspaces,
    }),
    [
      workspaces,
      activeBusinessId,
      activeWorkspace,
      workspaceVersion,
      setWorkspaces,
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

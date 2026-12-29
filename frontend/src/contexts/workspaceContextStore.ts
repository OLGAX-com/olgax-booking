import { createContext, useContext } from "react"

export type BusinessRole = "owner" | "admin" | "staff"

export interface WorkspaceSummary {
  id: string
  name: string
  slug: string
  role: BusinessRole
  timeZone: string
  currency: string
  initials?: string
}

export interface WorkspaceContextValue {
  workspaces: WorkspaceSummary[]
  activeBusinessId: string | null
  activeWorkspace: WorkspaceSummary | null
  workspaceVersion: number
  isLoading: boolean
  error: string | null
  reloadWorkspaces: () => void
  setWorkspaces: (
    workspaces: WorkspaceSummary[],
    initialBusinessId?: string | null,
  ) => void
  updateWorkspace: (workspace: WorkspaceSummary) => void
  removeWorkspace: (businessId: string) => void
  selectWorkspace: (businessId: string) => void
  clearWorkspaces: () => void
}

export const WorkspaceContext = createContext<WorkspaceContextValue | null>(null)

export function useWorkspace(): WorkspaceContextValue {
  const context = useContext(WorkspaceContext)
  if (!context) {
    throw new Error("useWorkspace must be used within a WorkspaceProvider.")
  }

  return context
}

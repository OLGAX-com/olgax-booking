import { Navigate, Outlet, useParams } from "react-router-dom"
import LoadingState from "../components/ui/LoadingState"
import {
  useWorkspace,
  type BusinessRole,
} from "../contexts/workspaceContextStore"

interface RequireWorkspaceRoleProps {
  /** Workspace roles permitted to view child routes. */
  allowedRoles: readonly BusinessRole[]
}

/**
 * Route guard enforcing workspace role access inside `/b/:businessId/*`.
 *
 * - Waits for WorkspaceProvider to finish loading memberships before deciding,
 *   preventing false redirects on hard page refreshes.
 * - Redirects users with no membership in `:businessId` back to `/workspaces`.
 * - Redirects authenticated members lacking the required role (e.g., Staff
 *   visiting `/payments`, `/analytics`, `/members`, `/settings`, `/services`,
 *   `/staff`, or `/customers`) cleanly back to `/b/:businessId/dashboard`.
 */
function RequireWorkspaceRole({ allowedRoles }: RequireWorkspaceRoleProps) {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const { workspaces, isLoading } = useWorkspace()

  const workspace = workspaces.find((item) => item.id === businessId)

  if (!workspace && isLoading) {
    return (
      <LoadingState
        variant="page"
        title="Checking workspace permissions"
      />
    )
  }

  if (!workspace) {
    return <Navigate to="/workspaces" replace />
  }

  if (!allowedRoles.includes(workspace.role)) {
    return (
      <Navigate
        to={`/b/${encodeURIComponent(businessId)}/dashboard`}
        replace
      />
    )
  }

  return <Outlet />
}

export default RequireWorkspaceRole

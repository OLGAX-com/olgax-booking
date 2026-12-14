import { Navigate, Outlet, useLocation } from "react-router-dom"
import LoadingState from "../components/ui/LoadingState"
import { useAuth } from "../contexts/authContextStore"

/**
 * Route guard protecting authenticated workspace routes (/workspaces, /b/:businessId/*).
 * Redirects unauthenticated visitors to /login while preserving the original destination.
 */
function ProtectedRoute() {
  const { status, isAuthenticated } = useAuth()
  const location = useLocation()

  if (status === "loading") {
    return (
      <LoadingState
        variant="page"
        fullScreen
        title="Checking session"
      />
    )
  }

  if (!isAuthenticated) {
    return <Navigate to="/login" replace state={{ from: location }} />
  }

  return <Outlet />
}

export default ProtectedRoute

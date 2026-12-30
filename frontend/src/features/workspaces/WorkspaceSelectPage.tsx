import { useState } from "react"
import { Navigate, useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import LoadingState from "../../components/ui/LoadingState"
import { useAuth } from "../../contexts/authContextStore"
import {
  useWorkspace,
  type BusinessRole,
} from "../../contexts/workspaceContextStore"
import { logoutSession } from "../auth/authApi"
import CreateBusinessModal from "./CreateBusinessModal"

function formatRoleLabel(role: BusinessRole): string {
  switch (role) {
    case "owner":
      return "Owner"
    case "admin":
      return "Admin"
    case "staff":
      return "Staff"
  }
}

function WorkspaceSelectPage() {
  const navigate = useNavigate()
  const { user, clearSession } = useAuth()
  const {
    workspaces,
    isLoading,
    error,
    reloadWorkspaces,
    selectWorkspace,
    clearWorkspaces,
  } = useWorkspace()

  const [isCreateModalOpen, setIsCreateModalOpen] = useState(false)
  const [isSigningOut, setIsSigningOut] = useState(false)

  if (isLoading) {
    return (
      <LoadingState
        variant="page"
        fullScreen
        title="Loading workspaces"
      />
    )
  }

  // Single-workspace users auto-enter their active business dashboard directly.
  if (!error && workspaces.length === 1) {
    return (
      <Navigate
        to={`/b/${workspaces[0].id}/dashboard`}
        replace
      />
    )
  }

  const handleOpenWorkspace = (businessId: string) => {
    selectWorkspace(businessId)
    navigate(`/b/${businessId}/dashboard`)
  }

  const handleSignOut = async () => {
    if (isSigningOut) {
      return
    }

    setIsSigningOut(true)
    try {
      await logoutSession()
    } catch {
      // Always clear local auth and workspace state even if the server logout fails.
    } finally {
      clearWorkspaces()
      clearSession()
      setIsSigningOut(false)
      navigate("/login", { replace: true })
    }
  }

  return (
    <div className="min-h-screen bg-surface-container-lowest">
      <header className="border-b border-outline-variant bg-surface">
        <div className="mx-auto flex max-w-4xl items-center justify-between gap-4 px-6 py-4">
          <div className="flex items-center gap-3">
            <div className="flex size-9 items-center justify-center rounded-control bg-primary text-white">
              <span className="material-symbols-outlined text-xl" aria-hidden="true">
                calendar_month
              </span>
            </div>
            <div>
              <p className="text-sm font-semibold text-on-surface">Olgax Book</p>
              <button type="button" onClick={() => navigate("/profile")} className="text-xs text-primary hover:underline" aria-label="Open account profile">
                {user?.fullName || user?.email || "Signed in"}
              </button>
            </div>
          </div>

          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={handleSignOut}
            disabled={isSigningOut}
          >
            {isSigningOut ? "Signing out..." : "Sign out"}
          </Button>
        </div>
      </header>

      <main className="mx-auto max-w-4xl px-6 py-12">
        {error ? (
          <Card variant="elevated" padding="lg" className="mx-auto max-w-xl">
            <Alert
              variant="error"
              title="Could not load your workspaces"
              description={error}
              actionLabel="Retry"
              onAction={reloadWorkspaces}
            />
          </Card>
        ) : workspaces.length === 0 ? (
          <Card variant="elevated" padding="lg" className="mx-auto max-w-xl text-center">
            <div className="mx-auto mb-4 flex size-14 items-center justify-center rounded-card bg-primary/10 text-primary">
              <span className="material-symbols-outlined text-3xl" aria-hidden="true">
                storefront
              </span>
            </div>

            <h1 className="text-2xl font-bold tracking-tight text-on-surface">
              Create your first business workspace
            </h1>
            <p className="mt-2 text-sm text-on-surface-variant">
              Your global account is active. Set up your business name, public
              booking URL, time zone, and currency to enter your dashboard.
            </p>

            <div className="mt-6 flex justify-center">
              <Button
                type="button"
                variant="primary"
                size="lg"
                onClick={() => setIsCreateModalOpen(true)}
              >
                Create business workspace
              </Button>
            </div>
          </Card>
        ) : (
          <div className="space-y-6">
            <div className="flex flex-wrap items-center justify-between gap-4">
              <div>
                <h1 className="text-2xl font-bold tracking-tight text-on-surface">
                  Select a workspace
                </h1>
                <p className="mt-1 text-sm text-on-surface-variant">
                  Choose an active business workspace to manage or create a new one.
                </p>
              </div>

              <Button
                type="button"
                variant="primary"
                onClick={() => setIsCreateModalOpen(true)}
              >
                + New business
              </Button>
            </div>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              {workspaces.map((workspace) => (
                <Card key={workspace.id} variant="elevated" padding="md">
                  <div className="flex items-start justify-between gap-3">
                    <div className="min-w-0">
                      <h2 className="truncate text-base font-semibold text-on-surface">
                        {workspace.name}
                      </h2>
                      <p className="mt-0.5 truncate text-xs text-on-surface-variant">
                        /book/{workspace.slug}
                      </p>
                    </div>
                    <Badge variant="info">{formatRoleLabel(workspace.role)}</Badge>
                  </div>

                  <div className="mt-4 flex items-center justify-between gap-3 border-t border-outline-variant pt-4 text-xs text-on-surface-variant">
                    <span>
                      {workspace.timeZone} · {workspace.currency}
                    </span>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() => handleOpenWorkspace(workspace.id)}
                    >
                      Open dashboard
                    </Button>
                  </div>
                </Card>
              ))}
            </div>
          </div>
        )}
      </main>

      <CreateBusinessModal
        isOpen={isCreateModalOpen}
        onClose={() => setIsCreateModalOpen(false)}
      />
    </div>
  )
}

export default WorkspaceSelectPage

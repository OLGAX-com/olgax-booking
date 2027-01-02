import { FadeIn, StaggerItem, StaggerList } from "../../components/motion"
import InitialsAvatar from "../../components/ui/InitialsAvatar"
import { useState, type FormEvent } from "react"
import { Navigate, useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import Input from "../../components/ui/Input"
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
  const [bookingSlug, setBookingSlug] = useState("")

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

  const handleOpenBookingLink = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    const normalized = bookingSlug.trim().toLowerCase()
    if (!normalized) {
      return
    }
    navigate(`/book/${encodeURIComponent(normalized)}`)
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
    <div className="min-h-screen bg-background">
      <header className="border-b border-outline-variant bg-surface">
        <div className="mx-auto flex max-w-5xl items-center justify-between gap-4 px-6 py-4">
          <div className="flex min-w-0 items-center gap-3">
            <div className="flex size-9 shrink-0 items-center justify-center rounded-control bg-primary text-white">
              <span className="material-symbols-outlined text-xl" aria-hidden="true">
                calendar_month
              </span>
            </div>
            <div className="min-w-0">
              <p className="text-sm font-semibold text-on-surface">Olgax Book</p>
              <button type="button" onClick={() => navigate("/profile")} className="block max-w-full truncate text-xs text-primary hover:underline" aria-label="Open account profile">
                {user?.fullName || user?.email || "Signed in"}
              </button>
            </div>
          </div>

          <div className="flex shrink-0 items-center gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => navigate("/my-bookings")}
            >
              My Bookings
            </Button>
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
        </div>
      </header>

      <main className="mx-auto max-w-5xl px-5 py-10 sm:py-14">
        {!error && (
          <FadeIn className="mb-8">
            <p className="mb-2 text-xs font-semibold uppercase tracking-widest text-primary">Workspaces</p>
            <h1 className="break-words text-3xl font-bold tracking-tight">
              Welcome to Olgax Book{user?.fullName && `, ${user.fullName.split(" ")[0]}`}!
            </h1>
            <p className="mt-2 text-sm text-on-surface-variant">
              {workspaces.length
                ? "Choose a workspace to manage or create a new one."
                : "Your account is ready. View your bookings as a customer or set up your business."}
            </p>
          </FadeIn>
        )}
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
          <div className="grid gap-6 md:grid-cols-2">
            <Card variant="elevated" padding="lg" className="flex flex-col justify-between gap-6 border border-outline-variant/80">
              <div>
                <div className="mb-4 flex size-14 items-center justify-center rounded-card bg-primary/10 text-primary">
                  <span className="material-symbols-outlined text-3xl" aria-hidden="true">
                    event_note
                  </span>
                </div>
                <h2 className="text-xl font-bold tracking-tight text-on-surface">
                  View my bookings
                </h2>
                <p className="mt-2 text-sm text-on-surface-variant">
                  Check your upcoming and past appointments, or enter a business booking link to schedule a visit.
                </p>

                <form onSubmit={handleOpenBookingLink} className="mt-5 flex flex-col gap-2.5 sm:flex-row sm:items-end">
                  <div className="flex-1">
                    <Input
                      name="bookingSlug"
                      label="Business booking slug"
                      placeholder="e.g. bloom-studio"
                      value={bookingSlug}
                      onChange={(event) => setBookingSlug(event.target.value)}
                    />
                  </div>
                  <Button
                    type="submit"
                    variant="outline"
                    disabled={!bookingSlug.trim()}
                  >
                    Book
                  </Button>
                </form>
              </div>

              <div>
                <Button
                  type="button"
                  variant="primary"
                  size="lg"
                  fullWidth
                  onClick={() => navigate("/my-bookings")}
                >
                  Open My Bookings
                </Button>
              </div>
            </Card>

            <Card variant="elevated" padding="lg" className="flex flex-col justify-between gap-6 border border-outline-variant/80">
              <div>
                <div className="mb-4 flex size-14 items-center justify-center rounded-card bg-primary/10 text-primary">
                  <span className="material-symbols-outlined text-3xl" aria-hidden="true">
                    storefront
                  </span>
                </div>

                <h2 className="text-xl font-bold tracking-tight text-on-surface">
                  Create a business workspace
                </h2>
                <p className="mt-2 text-sm text-on-surface-variant">
                  Setting up a business? Configure your name, public booking URL, time zone, and currency to enter your dashboard.
                </p>
              </div>

              <div>
                <Button
                  type="button"
                  variant="outline"
                  size="lg"
                  fullWidth
                  onClick={() => setIsCreateModalOpen(true)}
                >
                  Create business workspace
                </Button>
              </div>
            </Card>
          </div>
        ) : (
          <StaggerList className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
            {workspaces.map(workspace => (
              <StaggerItem key={workspace.id} className="min-w-0">
                <Card interactive variant="elevated" padding="lg" className="relative h-full border border-slate-200 motion-reduce:transition-none">
                  <div className="flex items-center justify-between gap-3">
                    <InitialsAvatar name={workspace.name} tile />
                    <Badge variant={workspace.role === "owner" ? "info" : workspace.role === "admin" ? "success" : "default"}>
                      {formatRoleLabel(workspace.role)}
                    </Badge>
                  </div>
                  <h2 className="mt-5 truncate text-lg font-semibold">{workspace.name}</h2>
                  <p className="truncate text-sm text-on-surface-variant">/book/{workspace.slug}</p>
                  <p className="mt-2 break-words text-xs text-on-surface-variant">{workspace.timeZone} · {workspace.currency}</p>
                  <button type="button" onClick={() => handleOpenWorkspace(workspace.id)}
                    className="mt-5 flex w-full justify-between border-t border-slate-200 pt-4 text-sm font-semibold text-primary after:absolute after:inset-0 after:rounded-card focus-visible:after:ring-2 focus-visible:after:ring-primary">
                    Open dashboard<span className="sr-only"> for {workspace.name}</span><span aria-hidden="true">→</span>
                  </button>
                </Card>
              </StaggerItem>
            ))}
            <StaggerItem>
              <button type="button" onClick={() => setIsCreateModalOpen(true)}
                className="flex min-h-44 h-full w-full flex-col items-center justify-center gap-4 rounded-card border-2 border-dashed border-primary-border bg-primary-soft/50 p-6 font-semibold text-primary transition-colors hover:bg-primary-soft focus-visible:ring-2">
                <span aria-hidden="true" className="grid size-12 place-items-center rounded-full bg-white text-2xl shadow-sm">+</span>
                Create business workspace
              </button>
            </StaggerItem>
          </StaggerList>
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

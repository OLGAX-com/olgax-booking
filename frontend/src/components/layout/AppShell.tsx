import { useMemo, useState } from "react"
import { Outlet, useLocation, useNavigate, useParams } from "react-router-dom"
import { useAuth } from "../../contexts/authContextStore"
import {
  useWorkspace,
  type BusinessRole,
} from "../../contexts/workspaceContextStore"
import { logoutSession } from "../../features/auth/authApi"
import CreateBusinessModal from "../../features/workspaces/CreateBusinessModal"
import AppHeader from "./AppHeader"
import AppSidebar, { type SidebarItem } from "./AppSidebar"
import PageContainer from "./PageContainer"
import WorkspaceSwitcher, { type Workspace } from "./WorkspaceSwitcher"

const SIDEBAR_ITEMS: SidebarItem[] = [
  { key: "dashboard", label: "Dashboard", icon: "dashboard" },
  { key: "appointments", label: "Appointments", icon: "event" },
  { key: "services", label: "Services", icon: "spa" },
  { key: "staff", label: "Staff", icon: "badge" },
  { key: "customers", label: "Customers", icon: "group" },
  { key: "payments", label: "Payments", icon: "payments" },
  { key: "notifications", label: "Notifications", icon: "notifications" },
  { key: "analytics", label: "Analytics", icon: "analytics" },
  { key: "members", label: "Members", icon: "manage_accounts" },
  { key: "settings", label: "Settings", icon: "settings" },
]

function formatRoleLabel(role?: BusinessRole): string {
  switch (role) {
    case "owner":
      return "Owner"
    case "admin":
      return "Admin"
    case "staff":
      return "Staff"
    default:
      return "Member"
  }
}

function buildInitials(name: string): string {
  const initials = name
    .trim()
    .split(/\s+/)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()

  return initials || "WS"
}

function resolveActiveSection(pathname: string, businessId: string): string {
  if (!businessId) {
    return "dashboard"
  }

  const prefix = `/b/${businessId}`
  if (!pathname.startsWith(prefix)) {
    return "dashboard"
  }

  const remainder = pathname.slice(prefix.length).replace(/^\/+/, "")
  const segment = remainder.split("/")[0]?.trim()

  if (!segment) {
    return "dashboard"
  }

  return SIDEBAR_ITEMS.some((item) => item.key === segment)
    ? segment
    : "dashboard"
}

/**
 * Authenticated business workspace layout composing AppSidebar, AppHeader,
 * WorkspaceSwitcher, and PageContainer. Keying Outlet on active businessId +
 * workspaceVersion resets stale child state cleanly on workspace switches.
 */
function AppShell() {
  const { businessId: routeBusinessId } = useParams<{ businessId: string }>()
  const location = useLocation()
  const navigate = useNavigate()
  const { user, clearSession } = useAuth()
  const [isSigningOut, setIsSigningOut] = useState(false)
  const [isCreateModalOpen, setIsCreateModalOpen] = useState(false)
  const {
    workspaces,
    activeBusinessId,
    activeWorkspace,
    workspaceVersion,
    selectWorkspace,
    clearWorkspaces,
  } = useWorkspace()

  const effectiveBusinessId = routeBusinessId ?? activeBusinessId ?? ""

  const currentWorkspace = useMemo(
    () =>
      workspaces.find((workspace) => workspace.id === effectiveBusinessId) ??
      activeWorkspace,
    [workspaces, effectiveBusinessId, activeWorkspace],
  )

  const activeItem = resolveActiveSection(
    location.pathname,
    effectiveBusinessId,
  )
  const pageTitle =
    SIDEBAR_ITEMS.find((item) => item.key === activeItem)?.label ?? "Dashboard"

  const switcherWorkspaces = useMemo<Workspace[]>(
    () =>
      workspaces.map((workspace) => ({
        id: workspace.id,
        name: workspace.name,
        initials: workspace.initials ?? buildInitials(workspace.name),
      })),
    [workspaces],
  )

  const handleSidebarNavigate = (key: string) => {
    if (!effectiveBusinessId) {
      navigate("/workspaces")
      return
    }

    navigate(`/b/${effectiveBusinessId}/${key}`)
  }

  const handleWorkspaceChange = (nextBusinessId: string) => {
    if (!nextBusinessId || nextBusinessId === effectiveBusinessId) {
      return
    }

    selectWorkspace(nextBusinessId)
    navigate(`/b/${nextBusinessId}/${activeItem}`)
  }

  const handleSignOut = async () => {
    if (isSigningOut) {
      return
    }

    setIsSigningOut(true)
    try {
      await logoutSession()
    } catch {
      // Clear local session state and redirect even if the logout request fails.
    } finally {
      clearWorkspaces()
      clearSession()
      setIsSigningOut(false)
      navigate("/login", { replace: true })
    }
  }

  const businessName = currentWorkspace?.name ?? "Workspace"
  const userName = user?.fullName || user?.email || "User"

  return (
    <div className="flex min-h-screen bg-surface-container-lowest text-on-surface">
      <AppSidebar
        businessName={businessName}
        items={SIDEBAR_ITEMS}
        activeItem={activeItem}
        onNavigate={handleSidebarNavigate}
      />

      <div className="flex min-w-0 flex-1 flex-col">
        <AppHeader
          title={pageTitle}
          businessName={businessName}
          userName={userName}
          userRole={formatRoleLabel(currentWorkspace?.role)}
          onProfileClick={() => navigate("/workspaces")}
          actions={
            <button
              type="button"
              onClick={handleSignOut}
              disabled={isSigningOut}
              className="rounded-control border border-outline-variant px-3 py-1.5 text-xs font-medium text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface disabled:cursor-not-allowed disabled:opacity-60"
            >
              {isSigningOut ? "Signing out..." : "Sign out"}
            </button>
          }
        />

        <div className="border-b border-outline-variant bg-surface px-6 py-3">
          <div className="flex flex-wrap items-end justify-between gap-4">
            {switcherWorkspaces.length > 0 && (
              <div className="w-full max-w-sm">
                <WorkspaceSwitcher
                  workspaces={switcherWorkspaces}
                  activeWorkspaceId={effectiveBusinessId}
                  onWorkspaceChange={handleWorkspaceChange}
                />
              </div>
            )}

            <button
              type="button"
              onClick={() => setIsCreateModalOpen(true)}
              className="inline-flex min-h-9 items-center rounded-control border border-outline-variant bg-surface px-3 py-1.5 text-xs font-medium text-on-surface transition-colors hover:bg-surface-container-low"
            >
              + New workspace
            </button>
          </div>
        </div>

        <main className="flex-1">
          <PageContainer>
            <Outlet key={`${effectiveBusinessId}-${workspaceVersion}`} />
          </PageContainer>
        </main>
      </div>

      <CreateBusinessModal
        isOpen={isCreateModalOpen}
        onClose={() => setIsCreateModalOpen(false)}
      />
    </div>
  )
}

export default AppShell

import { useMemo, useState } from "react"
import { LazyMotion, domMax } from "motion/react"
import { Outlet, useLocation, useNavigate, useParams } from "react-router-dom"
import { useAuth } from "../../contexts/authContextStore"
import {
  useWorkspace,
  type BusinessRole,
} from "../../contexts/workspaceContextStore"
import { logoutSession } from "../../features/auth/authApi"
import CreateBusinessModal from "../../features/workspaces/CreateBusinessModal"
import {
  canAccessWorkspaceSection,
  isWorkspaceSectionKey,
  type WorkspaceSectionKey,
} from "../../lib/workspacePermissions"
import { PageTransition } from "../motion"
import AppHeader from "./AppHeader"
import AppSidebar, { type SidebarItem } from "./AppSidebar"
import PageContainer from "./PageContainer"
import WorkspaceSwitcherModal from "./WorkspaceSwitcherModal"

interface WorkspaceSidebarItem extends SidebarItem {
  key: WorkspaceSectionKey
}

const SIDEBAR_ITEMS: WorkspaceSidebarItem[] = [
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
 * WorkspaceSwitcherModal, and PageContainer. Keying Outlet on active businessId +
 * workspaceVersion resets stale child state cleanly on workspace switches.
 */
function AppShell() {
  // Only workspace pages need layout projection for sidebar and tab indicators.
  return (
    <LazyMotion features={domMax} strict>
      <WorkspaceLayout />
    </LazyMotion>
  )
}

function WorkspaceLayout() {
  const { businessId: routeBusinessId } = useParams<{ businessId: string }>()
  const location = useLocation()
  const navigate = useNavigate()
  const { user, clearSession } = useAuth()
  const [isSigningOut, setIsSigningOut] = useState(false)
  const [isCreateModalOpen, setIsCreateModalOpen] = useState(false)
  const [isSwitcherModalOpen, setIsSwitcherModalOpen] = useState(false)
  const [isMobileMenuOpen, setIsMobileMenuOpen] = useState(false)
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

  const handleSidebarNavigate = (key: string) => {
    if (!effectiveBusinessId) {
      navigate("/workspaces")
      return
    }

    navigate(`/b/${effectiveBusinessId}/${key}`)
  }

  const visibleSidebarItems = useMemo(
    () =>
      SIDEBAR_ITEMS.filter((item) =>
        canAccessWorkspaceSection(item.key, currentWorkspace?.role),
      ),
    [currentWorkspace?.role],
  )

  const handleWorkspaceChange = (nextBusinessId: string) => {
    if (!nextBusinessId || nextBusinessId === effectiveBusinessId) {
      return
    }

    const nextWorkspace = workspaces.find(
      (workspace) => workspace.id === nextBusinessId,
    )
    const nextSection =
      isWorkspaceSectionKey(activeItem) &&
      canAccessWorkspaceSection(activeItem, nextWorkspace?.role)
        ? activeItem
        : "dashboard"

    selectWorkspace(nextBusinessId)
    navigate(`/b/${nextBusinessId}/${nextSection}`)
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
  const businessInitials =
    currentWorkspace?.initials ?? buildInitials(businessName)
  const userName = user?.fullName || user?.email || "User"
  const userRole = formatRoleLabel(currentWorkspace?.role)

  return (
    <div className="flex min-h-screen bg-background text-on-surface">
      <AppSidebar
        businessName={businessName}
        businessInitials={businessInitials}
        userName={userName}
        userRole={userRole}
        items={visibleSidebarItems}
        activeItem={activeItem}
        onNavigate={handleSidebarNavigate}
        onOpenWorkspaceSwitcher={() => setIsSwitcherModalOpen(true)}
        onProfileClick={() => navigate("/profile")}
        mobileOpen={isMobileMenuOpen}
        onMobileClose={() => setIsMobileMenuOpen(false)}
      />

      <div className="flex min-w-0 flex-1 flex-col">
        <AppHeader
          title={pageTitle}
          businessName={businessName}
          timeZone={currentWorkspace?.timeZone}
          userName={userName}
          userRole={userRole}
          onMenuClick={() => setIsMobileMenuOpen(true)}
          onNotifications={() => handleSidebarNavigate("notifications")}
          onProfileClick={() => navigate("/profile")}
          actions={
            <button
              type="button"
              onClick={handleSignOut}
              disabled={isSigningOut}
              className="rounded-control border border-outline-variant/80 bg-surface px-3 py-1.5 text-xs font-medium text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:cursor-not-allowed disabled:opacity-60"
            >
              {isSigningOut ? "Signing out..." : "Sign out"}
            </button>
          }
        />

        <main className="flex-1">
          <PageContainer>
            <PageTransition
              key={`${effectiveBusinessId}-${workspaceVersion}-${location.pathname}`}
            >
              <Outlet key={`${effectiveBusinessId}-${workspaceVersion}`} />
            </PageTransition>
          </PageContainer>
        </main>
      </div>

      <WorkspaceSwitcherModal
        isOpen={isSwitcherModalOpen}
        onClose={() => setIsSwitcherModalOpen(false)}
        workspaces={workspaces}
        activeWorkspaceId={effectiveBusinessId}
        onSelectWorkspace={handleWorkspaceChange}
        onCreateWorkspace={() => setIsCreateModalOpen(true)}
      />

      <CreateBusinessModal
        isOpen={isCreateModalOpen}
        onClose={() => setIsCreateModalOpen(false)}
      />
    </div>
  )
}

export default AppShell

import { useEffect } from "react"
import type { HTMLAttributes } from "react"
import { AnimatePresence, m } from "motion/react"
import {
  TRANSITION_BASE,
  TRANSITION_FAST,
  TRANSITION_SPRING_SNAPPY,
} from "../../lib/motion"

export interface SidebarItem {
  label: string
  icon: string
  key: string
}

interface AppSidebarProps extends HTMLAttributes<HTMLElement> {
  businessName?: string
  businessInitials?: string
  userName?: string
  userRole?: string
  items: SidebarItem[]
  activeItem: string
  onNavigate?: (key: string) => void
  onOpenWorkspaceSwitcher?: () => void
  onProfileClick?: () => void
  layoutIdPrefix?: string
  mobileOpen?: boolean
  onMobileClose?: () => void
}

function buildInitials(value: string, fallback: string): string {
  const initials = value
    .trim()
    .split(/\s+/)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()

  return initials || fallback
}

function AppSidebar({
  businessName = "My Business",
  businessInitials,
  userName,
  userRole,
  items,
  activeItem,
  onNavigate,
  onOpenWorkspaceSwitcher,
  onProfileClick,
  layoutIdPrefix = "sidebar-active-pill",
  mobileOpen = false,
  onMobileClose,
  className = "",
  ...props
}: AppSidebarProps) {
  const resolvedBusinessInitials =
    businessInitials?.trim().slice(0, 2).toUpperCase() ||
    buildInitials(businessName, "WS")
  const resolvedUserInitials = userName ? buildInitials(userName, "U") : "OB"
  const supportsMobileDrawer = typeof onMobileClose === "function"

  useEffect(() => {
    if (!supportsMobileDrawer || !mobileOpen) {
      return
    }

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onMobileClose()
      }
    }

    document.addEventListener("keydown", handleKeyDown)
    return () => document.removeEventListener("keydown", handleKeyDown)
  }, [supportsMobileDrawer, mobileOpen, onMobileClose])

  const renderSidebarContent = (isDrawer: boolean) => {
    const pillLayoutId = isDrawer
      ? `${layoutIdPrefix}-mobile`
      : `${layoutIdPrefix}-desktop`

    return (
      <>
        {/* Brand Header */}
        <div className="flex h-16 shrink-0 items-center justify-between gap-2 border-b border-outline-variant/70 px-4">
          <div className="flex min-w-0 items-center gap-3">
            <div className="flex size-9 shrink-0 items-center justify-center rounded-control bg-primary text-xs font-bold tracking-tight text-white">
              OB
            </div>

            <div className="min-w-0">
              <h2 className="truncate text-sm font-semibold leading-tight text-on-surface">
                Olgax Book
              </h2>
              <p className="truncate text-xs text-on-surface-variant">
                {businessName}
              </p>
            </div>
          </div>

          {isDrawer && onMobileClose && (
            <button
              type="button"
              onClick={onMobileClose}
              aria-label="Close navigation menu"
              className="flex size-8 shrink-0 items-center justify-center rounded-control text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "20px" }}
                aria-hidden="true"
              >
                close
              </span>
            </button>
          )}
        </div>

        {/* Workspace Switcher Trigger (Figma 186:598) */}
        {onOpenWorkspaceSwitcher && (
          <div className="px-3 pt-3">
            <button
              type="button"
              onClick={() => {
                if (isDrawer) {
                  onMobileClose?.()
                }
                onOpenWorkspaceSwitcher()
              }}
              aria-label="Switch business workspace"
              className="flex w-full items-center gap-2.5 rounded-card border border-outline-variant/80 bg-surface px-2.5 py-2 text-left transition-colors hover:border-primary-border hover:bg-surface-container-low/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            >
              <span
                className="flex size-8 shrink-0 items-center justify-center rounded-control bg-primary text-xs font-semibold text-white"
                aria-hidden="true"
              >
                {resolvedBusinessInitials}
              </span>

              <span className="min-w-0 flex-1">
                <span className="block truncate text-xs font-semibold text-on-surface">
                  {businessName}
                </span>
                <span className="block truncate text-[11px] text-on-surface-variant">
                  {userRole ? `${userRole} • Switch` : "Switch workspace"}
                </span>
              </span>

              <span
                className="material-symbols-outlined shrink-0 text-on-surface-variant"
                style={{ fontSize: "18px" }}
                aria-hidden="true"
              >
                expand_more
              </span>
            </button>
          </div>
        )}

        {/* Navigation Links */}
        <nav
          aria-label="Main navigation"
          className="flex-1 space-y-1 overflow-y-auto p-3"
        >
          {items.map((item) => {
            const isActive = activeItem === item.key

            return (
              <button
                key={item.key}
                type="button"
                onClick={() => {
                  onNavigate?.(item.key)
                  if (isDrawer) {
                    onMobileClose?.()
                  }
                }}
                aria-current={isActive ? "page" : undefined}
                className={[
                  "relative flex w-full items-center gap-3 rounded-control px-3 py-2.5 text-left text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-1",
                  isActive
                    ? "text-white"
                    : "text-on-surface-variant hover:bg-surface-container-low hover:text-on-surface",
                ].join(" ")}
              >
                {isActive && (
                  <m.span
                    layoutId={pillLayoutId}
                    transition={TRANSITION_SPRING_SNAPPY}
                    className="absolute inset-0 rounded-control bg-primary"
                    aria-hidden="true"
                  />
                )}

                <span
                  className="material-symbols-outlined relative z-10 text-xl"
                  aria-hidden="true"
                >
                  {item.icon}
                </span>

                <span className="relative z-10 truncate">{item.label}</span>
              </button>
            )
          })}
        </nav>

        {/* Footer User Card */}
        <div className="shrink-0 border-t border-outline-variant/70 p-3">
          {userName ? (
            <button
              type="button"
              onClick={() => {
                if (isDrawer) {
                  onMobileClose?.()
                }
                onProfileClick?.()
              }}
              className="flex w-full items-center gap-3 rounded-control p-1.5 text-left transition-colors hover:bg-surface-container-low focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            >
              <span
                className="flex size-8 shrink-0 items-center justify-center rounded-full bg-surface-container-low text-xs font-semibold text-primary"
                aria-hidden="true"
              >
                {resolvedUserInitials}
              </span>

              <span className="min-w-0 flex-1">
                <span className="block truncate text-xs font-semibold text-on-surface">
                  {userName}
                </span>
                <span className="block truncate text-[11px] text-on-surface-variant">
                  {userRole ? `${userRole} • Olgax Book` : "Olgax Book"}
                </span>
              </span>
            </button>
          ) : (
            <div className="flex items-center gap-3 p-1">
              <div className="flex size-8 shrink-0 items-center justify-center rounded-full bg-surface-container-low text-xs font-semibold text-primary">
                OB
              </div>

              <div className="min-w-0">
                <p className="truncate text-xs font-semibold text-on-surface">
                  Olgax Book
                </p>
                <p className="truncate text-[11px] text-on-surface-variant">
                  Booking Management
                </p>
              </div>
            </div>
          )}
        </div>
      </>
    )
  }

  return (
    <>
      {/* Desktop / Static Sidebar */}
      <aside
        className={[
          supportsMobileDrawer
            ? "hidden lg:sticky lg:top-0 lg:flex lg:h-screen"
            : "flex min-h-screen",
          "w-64 shrink-0 flex-col border-r border-outline-variant/80 bg-surface",
          className,
        ]
          .filter(Boolean)
          .join(" ")}
        {...props}
      >
        {renderSidebarContent(false)}
      </aside>

      {/* Responsive Mobile Slide-Over Drawer */}
      {supportsMobileDrawer && (
        <AnimatePresence>
          {mobileOpen && (
            <div
              className="fixed inset-0 z-50 flex lg:hidden"
              role="dialog"
              aria-modal="true"
              aria-label="Workspace navigation"
            >
              <m.div
                initial={{ opacity: 0 }}
                animate={{ opacity: 1 }}
                exit={{ opacity: 0 }}
                transition={TRANSITION_FAST}
                onClick={onMobileClose}
                className="fixed inset-0 bg-on-surface/45 backdrop-blur-[1px]"
                aria-hidden="true"
              />

              <m.aside
                initial={{ x: "-100%" }}
                animate={{ x: 0 }}
                exit={{ x: "-100%" }}
                transition={TRANSITION_BASE}
                className="relative z-10 flex h-full w-72 max-w-[85vw] flex-col border-r border-outline-variant bg-surface shadow-[var(--shadow-dialog)]"
              >
                {renderSidebarContent(true)}
              </m.aside>
            </div>
          )}
        </AnimatePresence>
      )}
    </>
  )
}

export default AppSidebar

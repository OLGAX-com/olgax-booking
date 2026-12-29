import type { HTMLAttributes, ReactNode } from "react"

interface AppHeaderProps extends HTMLAttributes<HTMLElement> {
  title?: string
  businessName?: string
  timeZone?: string
  userName?: string
  userRole?: string
  notificationCount?: number
  actions?: ReactNode
  onMenuClick?: () => void
  onSearch?: () => void
  onNotifications?: () => void
  onProfileClick?: () => void
}

function AppHeader({
  title = "Dashboard",
  businessName = "My Business",
  timeZone,
  userName = "User",
  userRole = "Business Owner",
  notificationCount = 0,
  actions,
  onMenuClick,
  onSearch,
  onNotifications,
  onProfileClick,
  className = "",
  ...props
}: AppHeaderProps) {
  const initials = userName
    .trim()
    .split(/\s+/)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()

  return (
    <header
      className={[
        "sticky top-0 z-30 flex min-h-16 items-center justify-between gap-4 border-b border-outline-variant/80 bg-surface/90 px-4 py-2.5 backdrop-blur-md sm:px-6",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {/* Left: Mobile Drawer Toggle + Breadcrumb + Timezone */}
      <div className="flex min-w-0 items-center gap-3">
        {onMenuClick && (
          <button
            type="button"
            onClick={onMenuClick}
            aria-label="Open navigation menu"
            className="flex size-9 shrink-0 items-center justify-center rounded-control border border-outline-variant/80 bg-surface text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary lg:hidden"
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "20px" }}
              aria-hidden="true"
            >
              menu
            </span>
          </button>
        )}

        <div className="flex min-w-0 items-center gap-2.5">
          <div className="min-w-0">
            <div className="flex items-center gap-1.5 text-sm">
              <span className="hidden truncate text-on-surface-variant sm:inline">
                {businessName}
              </span>
              <span
                className="hidden text-outline-variant sm:inline"
                aria-hidden="true"
              >
                /
              </span>
              <h1 className="truncate font-semibold text-on-surface">
                {title}
              </h1>
            </div>
          </div>

          {timeZone && (
            <span className="hidden items-center gap-1.5 rounded-full border border-outline-variant/70 bg-surface-container-low/75 px-2.5 py-1 text-xs font-medium text-on-surface-variant md:inline-flex">
              <span
                className="material-symbols-outlined text-primary"
                style={{ fontSize: "14px" }}
                aria-hidden="true"
              >
                schedule
              </span>
              <span className="truncate">{timeZone}</span>
            </span>
          )}
        </div>
      </div>

      {/* Right: Actions, Notifications & Profile */}
      <div className="flex shrink-0 items-center gap-2 sm:gap-2.5">
        {actions}

        {onSearch && (
          <button
            type="button"
            onClick={onSearch}
            aria-label="Search"
            className="flex size-9 items-center justify-center rounded-full text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "20px" }}
              aria-hidden="true"
            >
              search
            </span>
          </button>
        )}

        {(onNotifications || notificationCount > 0) && (
          <button
            type="button"
            onClick={onNotifications}
            aria-label={
              notificationCount > 0
                ? `Notifications, ${notificationCount} unread`
                : "Notifications"
            }
            className="relative flex size-9 items-center justify-center rounded-full text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "20px" }}
              aria-hidden="true"
            >
              notifications
            </span>

            {notificationCount > 0 && (
              <span className="absolute right-0.5 top-0.5 flex size-4 items-center justify-center rounded-full bg-error text-[10px] font-semibold text-white">
                {notificationCount > 9 ? "9+" : notificationCount}
              </span>
            )}
          </button>
        )}

        <button
          type="button"
          onClick={onProfileClick}
          className="flex items-center gap-2 rounded-full p-1 pr-2 transition-colors hover:bg-surface-container-low focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
          aria-label="Open workspaces and profile"
        >
          <span className="flex size-8 items-center justify-center rounded-full bg-primary text-xs font-semibold text-white">
            {initials || "U"}
          </span>

          <span className="hidden text-left md:block">
            <span className="block text-xs font-semibold leading-tight text-on-surface">
              {userName}
            </span>
            <span className="block text-[11px] leading-tight text-on-surface-variant">
              {userRole}
            </span>
          </span>
        </button>
      </div>
    </header>
  )
}

export default AppHeader

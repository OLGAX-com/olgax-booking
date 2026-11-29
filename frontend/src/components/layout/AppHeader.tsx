
import type { HTMLAttributes, ReactNode } from "react"

interface AppHeaderProps extends HTMLAttributes<HTMLElement> {
  title?: string
  businessName?: string
  userName?: string
  userRole?: string
  notificationCount?: number
  actions?: ReactNode
  onSearch?: () => void
  onNotifications?: () => void
  onProfileClick?: () => void
}

function AppHeader({
  title = "Dashboard",
  businessName = "My Business",
  userName = "User",
  userRole = "Business Owner",
  notificationCount = 0,
  actions,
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
        "flex min-h-16 items-center justify-between gap-4 border-b border-outline-variant bg-surface px-6 py-3",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {/* Page Information */}
      <div className="min-w-0">
        <p className="truncate text-xs text-on-surface-variant">
          {businessName}
        </p>

        <h1 className="truncate text-lg font-semibold text-on-surface">
          {title}
        </h1>
      </div>

      {/* Header Actions */}
      <div className="flex shrink-0 items-center gap-3">
        {actions}

        <button
          type="button"
          onClick={onSearch}
          aria-label="Search"
          className="flex size-10 items-center justify-center rounded-full text-on-surface-variant transition-colors hover:bg-surface-container-low"
        >
          <span className="material-symbols-outlined">
            search
          </span>
        </button>

        <button
          type="button"
          onClick={onNotifications}
          aria-label={
            notificationCount > 0
              ? `Notifications, ${notificationCount} unread`
              : "Notifications"
          }
          className="relative flex size-10 items-center justify-center rounded-full text-on-surface-variant transition-colors hover:bg-surface-container-low"
        >
          <span className="material-symbols-outlined">
            notifications
          </span>

          {notificationCount > 0 && (
            <span className="absolute right-1 top-1 flex size-4 items-center justify-center rounded-full bg-error text-[10px] font-semibold text-white">
              {notificationCount > 9 ? "9+" : notificationCount}
            </span>
          )}
        </button>

        <button
          type="button"
          onClick={onProfileClick}
          className="flex items-center gap-2 rounded-full p-1 transition-colors hover:bg-surface-container-low"
          aria-label="Open user profile"
        >
          <span className="flex size-9 items-center justify-center rounded-full bg-primary text-sm font-semibold text-white">
            {initials || "U"}
          </span>

          <span className="hidden text-left sm:block">
            <span className="block text-sm font-medium text-on-surface">
              {userName}
            </span>
            <span className="block text-xs text-on-surface-variant">
              {userRole}
            </span>
          </span>

          <span className="material-symbols-outlined hidden text-on-surface-variant sm:block">
            expand_more
          </span>
        </button>
      </div>
    </header>
  )
}

export default AppHeader

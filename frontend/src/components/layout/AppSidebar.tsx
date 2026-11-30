
import type { HTMLAttributes } from "react"

export interface SidebarItem {
  label: string
  icon: string
  key: string
}

interface AppSidebarProps extends HTMLAttributes<HTMLElement> {
  businessName?: string
  items: SidebarItem[]
  activeItem: string
  onNavigate?: (key: string) => void
}

function AppSidebar({
  businessName = "My Business",
  items,
  activeItem,
  onNavigate,
  className = "",
  ...props
}: AppSidebarProps) {
  return (
    <aside
      className={[
        "flex min-h-screen w-64 shrink-0 flex-col border-r border-outline-variant bg-surface",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {/* Brand Section */}
      <div className="flex h-16 items-center gap-3 border-b border-outline-variant px-5">
        <div className="flex size-9 items-center justify-center rounded-control bg-primary text-white">
          <span className="material-symbols-outlined">
            calendar_month
          </span>
        </div>

        <div className="min-w-0">
          <h2 className="font-semibold text-on-surface">
            Olgax Book
          </h2>
          <p className="truncate text-xs text-on-surface-variant">
            {businessName}
          </p>
        </div>
      </div>

      {/* Navigation Section */}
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
              onClick={() => onNavigate?.(item.key)}
              aria-current={isActive ? "page" : undefined}
              className={[
                "flex w-full items-center gap-3 rounded-control px-3 py-2.5 text-left text-sm font-medium transition-colors",
                isActive
                  ? "bg-primary text-white"
                  : "text-on-surface-variant hover:bg-surface-container-low hover:text-on-surface",
              ].join(" ")}
            >
              <span className="material-symbols-outlined text-xl">
                {item.icon}
              </span>

              <span>{item.label}</span>
            </button>
          )
        })}
      </nav>

      {/* Footer Section */}
      <div className="border-t border-outline-variant p-4">
        <div className="flex items-center gap-3">
          <div className="flex size-9 items-center justify-center rounded-full bg-surface-container-low text-sm font-semibold text-primary">
            OB
          </div>

          <div className="min-w-0">
            <p className="text-sm font-medium text-on-surface">
              Olgax Book
            </p>
            <p className="text-xs text-on-surface-variant">
              Booking Management
            </p>
          </div>
        </div>
      </div>
    </aside>
  )
}

export default AppSidebar

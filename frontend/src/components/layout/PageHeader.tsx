
import type { HTMLAttributes, ReactNode } from "react"

interface PageHeaderProps extends HTMLAttributes<HTMLElement> {
  title: string
  description?: string
  eyebrow?: string
  actions?: ReactNode
}

function PageHeader({
  title,
  description,
  eyebrow,
  actions,
  className = "",
  ...props
}: PageHeaderProps) {
  return (
    <header
      className={[
        "flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {/* Page Information */}
      <div className="min-w-0 space-y-1">
        {eyebrow && (
          <p className="text-xs font-semibold uppercase tracking-wider text-primary">
            {eyebrow}
          </p>
        )}

        <h1 className="text-2xl font-semibold tracking-tight text-on-surface">
          {title}
        </h1>

        {description && (
          <p className="max-w-2xl text-sm text-on-surface-variant">
            {description}
          </p>
        )}
      </div>

      {/* Page Actions */}
      {actions && (
        <div className="flex shrink-0 flex-wrap items-center gap-2">
          {actions}
        </div>
      )}
    </header>
  )
}

export default PageHeader

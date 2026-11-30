import { useId, useState } from "react"
import type { HTMLAttributes, ReactNode } from "react"
import Button from "./Button"

export type AlertVariant = "success" | "error" | "warning" | "info"

export interface AlertProps
  extends Omit<HTMLAttributes<HTMLDivElement>, "title"> {
  variant?: AlertVariant
  title?: ReactNode
  description?: ReactNode
  children?: ReactNode
  icon?: ReactNode
  showIcon?: boolean
  dismissible?: boolean
  onDismiss?: () => void
  dismissButtonLabel?: string
  actionLabel?: string
  onAction?: () => void
  className?: string
}

interface AlertVariantStyle {
  containerClass: string
  iconContainerClass: string
  defaultIconName: string
  srLabel: string
}

const variantStyles: Record<AlertVariant, AlertVariantStyle> = {
  success: {
    containerClass: "border-green-200 bg-green-50/70",
    iconContainerClass: "bg-green-100 text-green-800",
    defaultIconName: "check_circle",
    srLabel: "Success",
  },
  error: {
    containerClass: "border-error/30 bg-error/5",
    iconContainerClass: "bg-error/10 text-error",
    defaultIconName: "error",
    srLabel: "Error",
  },
  warning: {
    containerClass: "border-amber-200 bg-amber-50/70",
    iconContainerClass: "bg-amber-100 text-amber-800",
    defaultIconName: "warning",
    srLabel: "Warning",
  },
  info: {
    containerClass: "border-primary/25 bg-surface-container-low/70",
    iconContainerClass: "bg-primary/10 text-primary",
    defaultIconName: "info",
    srLabel: "Information",
  },
}

function Alert({
  variant = "info",
  title,
  description,
  children,
  icon,
  showIcon = true,
  dismissible = false,
  onDismiss,
  dismissButtonLabel = "Dismiss alert",
  actionLabel,
  onAction,
  className = "",
  ...props
}: AlertProps) {
  const alertId = useId()
  const titleId = `${alertId}-title`
  const contentId = `${alertId}-content`

  const [isDismissed, setIsDismissed] = useState(false)

  if (!onDismiss && isDismissed) {
    return null
  }

  const styleConfig = variantStyles[variant]
  const isError = variant === "error"
  const hasTitle = title !== undefined && title !== null && title !== ""
  const hasDescription =
    description !== undefined && description !== null && description !== ""
  const hasChildren = children !== undefined && children !== null
  const hasBody = hasDescription || hasChildren

  const handleDismiss = () => {
    if (onDismiss) {
      onDismiss()
      return
    }

    setIsDismissed(true)
  }

  return (
    <div
      role={isError ? "alert" : "status"}
      aria-live={isError ? "assertive" : "polite"}
      aria-labelledby={hasTitle ? titleId : undefined}
      aria-describedby={hasBody ? contentId : undefined}
      className={[
        "flex w-full min-w-0 items-start gap-3 rounded-card border p-4 text-on-surface",
        styleConfig.containerClass,
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {showIcon && (
        <div
          aria-hidden="true"
          className={[
            "flex size-8 shrink-0 items-center justify-center rounded-full",
            styleConfig.iconContainerClass,
          ].join(" ")}
        >
          {icon ?? (
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
            >
              {styleConfig.defaultIconName}
            </span>
          )}
        </div>
      )}

      <div className="min-w-0 flex-1 break-words">
        {hasTitle && (
          <p
            id={titleId}
            className="text-sm font-semibold leading-5 text-on-surface"
          >
            <span className="sr-only">{styleConfig.srLabel}: </span>
            {title}
          </p>
        )}

        {hasBody ? (
          <div
            id={contentId}
            className={[
              "space-y-1 text-sm leading-6 text-on-surface/80",
              hasTitle ? "mt-1" : "pt-1",
            ].join(" ")}
          >
            {!hasTitle && (
              <span className="sr-only">{styleConfig.srLabel}: </span>
            )}
            {hasDescription && <p>{description}</p>}
            {children}
          </div>
        ) : (
          !hasTitle && <span className="sr-only">{styleConfig.srLabel}</span>
        )}

        {actionLabel && (
          <div className="mt-3">
            <Button variant="outline" size="sm" onClick={onAction}>
              {actionLabel}
            </Button>
          </div>
        )}
      </div>

      {dismissible && (
        <button
          type="button"
          onClick={handleDismiss}
          aria-label={dismissButtonLabel}
          className="flex size-8 shrink-0 items-center justify-center rounded-control text-on-surface-variant transition-colors hover:bg-on-surface/5 hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
        >
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "18px" }}
            aria-hidden="true"
          >
            close
          </span>
        </button>
      )}
    </div>
  )
}

export default Alert


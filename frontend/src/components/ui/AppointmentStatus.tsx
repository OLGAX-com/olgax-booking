import Badge from "./Badge"

/** Supported appointment lifecycle status values. */
export type AppointmentStatusType =
  | "pending"
  | "confirmed"
  | "completed"
  | "cancelled"
  | "no-show"

/** Display sizes supported by `AppointmentStatus`. */
export type AppointmentStatusSize = "sm" | "md" | "lg"

/** Props for the reusable non-interactive `AppointmentStatus` indicator. */
export interface AppointmentStatusProps {
  /** Appointment status value to display. */
  status: AppointmentStatusType
  /** Visual size variant. Defaults to `"md"`. */
  size?: AppointmentStatusSize
  /** Whether to show a status-specific Material Symbol icon. Defaults to `true`. */
  showIcon?: boolean
  /** Whether to show the visible text label. Defaults to `true`. */
  showLabel?: boolean
  /** Additional utility classes merged onto the underlying `Badge`. */
  className?: string
}

type BadgeVariant = "default" | "success" | "warning" | "error" | "info"
type BadgeBaseSize = "sm" | "md"

interface StatusMeta {
  label: string
  variant: BadgeVariant
  icon: string
  badgeClassName?: string
}

interface SizeMeta {
  badgeSize: BadgeBaseSize
  iconFontSize: string
  extraClassName?: string
  iconOnlyClassName: string
}

const statusMetaMap: Record<AppointmentStatusType, StatusMeta> = {
  pending: {
    label: "Pending",
    variant: "warning",
    icon: "schedule",
  },
  confirmed: {
    label: "Confirmed",
    variant: "success",
    icon: "check_circle",
  },
  completed: {
    label: "Completed",
    variant: "info",
    icon: "task_alt",
  },
  cancelled: {
    label: "Cancelled",
    variant: "error",
    icon: "cancel",
  },
  "no-show": {
    label: "No-show",
    variant: "default",
    icon: "person_off",
    badgeClassName: "border border-outline-variant",
  },
}

const sizeMetaMap: Record<AppointmentStatusSize, SizeMeta> = {
  sm: {
    badgeSize: "sm",
    iconFontSize: "14px",
    iconOnlyClassName: "px-1.5!",
  },
  md: {
    badgeSize: "md",
    iconFontSize: "16px",
    iconOnlyClassName: "px-2!",
  },
  lg: {
    badgeSize: "md",
    iconFontSize: "18px",
    // Override Badge's `md` padding/text/gap cleanly for `lg` without modifying Badge.tsx.
    extraClassName: "px-3.5! py-1.5! text-base! gap-2!",
    iconOnlyClassName: "px-2.5! py-1.5!",
  },
}

/**
 * Displays an appointment's lifecycle status consistently across cards, tables, and headers.
 */
function AppointmentStatus({
  status,
  size = "md",
  showIcon = true,
  showLabel = true,
  className = "",
}: AppointmentStatusProps) {
  const meta = statusMetaMap[status]
  const sizeMeta = sizeMetaMap[size]
  // Prevent a blank color-only pill if both label and icon are suppressed.
  const shouldRenderIcon = showIcon || !showLabel

  const badgeClassName = [
    "whitespace-nowrap leading-none",
    meta.badgeClassName,
    sizeMeta.extraClassName,
    !showLabel ? sizeMeta.iconOnlyClassName : "",
    className,
  ]
    .filter(Boolean)
    .join(" ")

  return (
    <Badge
      variant={meta.variant}
      size={sizeMeta.badgeSize}
      title={!showLabel ? meta.label : undefined}
      className={badgeClassName}
    >
      {shouldRenderIcon && (
        <span
          className="material-symbols-outlined shrink-0 leading-none"
          style={{ fontSize: sizeMeta.iconFontSize }}
          aria-hidden="true"
        >
          {meta.icon}
        </span>
      )}

      {showLabel ? (
        <span>{meta.label}</span>
      ) : (
        <span className="sr-only">{meta.label}</span>
      )}
    </Badge>
  )
}

export default AppointmentStatus


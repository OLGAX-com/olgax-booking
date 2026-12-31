import { useState } from "react"
import Badge from "./Badge"
import Button from "./Button"
import Card from "./Card"
import DropdownMenu from "./DropdownMenu"
import type { DropdownMenuEntry } from "./DropdownMenu"

/** Supported lifecycle states displayed by `AppointmentCard`. */
export type AppointmentCardStatus =
  | "pending"
  | "confirmed"
  | "completed"
  | "cancelled"
  | "no-show"

/** Detailed appointment service entry supporting optional per-service staff assignment. */
export interface AppointmentCardServiceItem {
  /** Display name of the booked service snapshot. */
  name: string
  /** Optional staff member assigned specifically to this service line. */
  staffName?: string
}

/** Accepted representation for each entry in `AppointmentCardProps.services`. */
export type AppointmentCardService = string | AppointmentCardServiceItem

/** Props for the reusable presentational `AppointmentCard` component. */
export interface AppointmentCardProps {
  /** Unique appointment identifier passed back to action callbacks. */
  id: string
  /** Customer display name. */
  customerName: string
  /** Optional customer avatar image URL; falls back to initials if omitted or failed. */
  customerImageUrl?: string
  /** Optional accessible alt text override for the customer avatar image. */
  customerImageAlt?: string
  /** One or more booked services (plain names or service-with-staff entries). */
  services: readonly AppointmentCardService[]
  /** Optional overall assigned staff member name. */
  staffName?: string
  /** Formatted appointment date string (displayed without timezone conversion). */
  date: string
  /** Formatted start time string. */
  startTime: string
  /** Optional formatted end time string. */
  endTime?: string
  /** Current appointment status rendered via the design-system `Badge`. */
  status: AppointmentCardStatus
  /** Optional booking total amount. */
  totalAmount?: number
  /** Optional ISO or display currency code used when formatting `totalAmount`. */
  currency?: string
  /** Optional customer or appointment notes. */
  notes?: string
  /** Callback invoked with `id` when the View action is triggered. */
  onView?: (id: string) => void
  /** Callback invoked with `id` when the Edit action is triggered. */
  onEdit?: (id: string) => void
  /** Callback invoked with `id` when the Confirm action is triggered. */
  onConfirm?: (id: string) => void
  /** Callback invoked with `id` when the Complete action is triggered. */
  onComplete?: (id: string) => void
  /** Callback invoked with `id` when the Mark No-Show action is triggered. */
  onMarkNoShow?: (id: string) => void
  /** Callback invoked with `id` when the Cancel action is triggered. */
  onCancel?: (id: string) => void
  /** Additional utility classes merged onto the outer `Card`. */
  className?: string
}

type StatusBadgeVariant = "default" | "success" | "warning" | "error" | "info"

interface AppointmentStatusMeta {
  label: string
  variant: StatusBadgeVariant
  badgeClassName?: string
  isMutedAvatar?: boolean
}

const statusConfig: Record<AppointmentCardStatus, AppointmentStatusMeta> = {
  pending: {
    label: "Pending",
    variant: "warning",
  },
  confirmed: {
    label: "Confirmed",
    variant: "success",
  },
  completed: {
    label: "Completed",
    variant: "info",
  },
  cancelled: {
    label: "Cancelled",
    variant: "error",
    isMutedAvatar: true,
  },
  "no-show": {
    label: "No-show",
    variant: "default",
    badgeClassName: "border border-outline-variant",
    isMutedAvatar: true,
  },
}

function getCustomerInitials(name: string): string {
  const parts = name
    .trim()
    .split(/\s+/)
    .filter(Boolean)

  if (parts.length === 0) {
    return ""
  }

  if (parts.length === 1) {
    return parts[0].slice(0, 2).toUpperCase()
  }

  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase()
}

function normalizeServices(
  services: readonly AppointmentCardService[]
): AppointmentCardServiceItem[] {
  return services
    .map((entry): AppointmentCardServiceItem | null => {
      if (typeof entry === "string") {
        const trimmedName = entry.trim()
        return trimmedName ? { name: trimmedName } : null
      }

      const trimmedName = entry.name.trim()
      if (!trimmedName) {
        return null
      }

      const trimmedStaff = entry.staffName?.trim()
      return trimmedStaff
        ? { name: trimmedName, staffName: trimmedStaff }
        : { name: trimmedName }
    })
    .filter((entry): entry is AppointmentCardServiceItem => entry !== null)
}

function formatAppointmentAmount(amount: number, currency?: string): string {
  const safeAmount = Number.isFinite(amount) ? amount : 0
  const trimmedCurrency = currency?.trim() ?? ""

  if (trimmedCurrency.length === 3) {
    const normalizedCurrency = trimmedCurrency.toUpperCase()
    try {
      return new Intl.NumberFormat(undefined, {
        style: "currency",
        currency: normalizedCurrency,
        minimumFractionDigits: 2,
        maximumFractionDigits: 2,
      }).format(safeAmount)
    } catch {
      return `${normalizedCurrency} ${safeAmount.toFixed(2)}`
    }
  }

  if (trimmedCurrency.length > 0) {
    return `${trimmedCurrency} ${safeAmount.toFixed(2)}`
  }

  return new Intl.NumberFormat(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(safeAmount)
}

function buildAppointmentMenuItems({
  id,
  onView,
  onEdit,
  onConfirm,
  onComplete,
  onMarkNoShow,
  onCancel,
}: Pick<
  AppointmentCardProps,
  | "id"
  | "onView"
  | "onEdit"
  | "onConfirm"
  | "onComplete"
  | "onMarkNoShow"
  | "onCancel"
>): DropdownMenuEntry[] {
  const items: DropdownMenuEntry[] = []

  if (onView) {
    items.push({
      id: "view",
      label: "View appointment",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          visibility
        </span>
      ),
      onSelect: () => onView(id),
    })
  }

  if (onEdit) {
    items.push({
      id: "edit",
      label: "Edit appointment",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          edit
        </span>
      ),
      onSelect: () => onEdit(id),
    })
  }

  if (onConfirm) {
    items.push({
      id: "confirm",
      label: "Confirm appointment",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          check_circle
        </span>
      ),
      onSelect: () => onConfirm(id),
    })
  }

  if (onComplete) {
    items.push({
      id: "complete",
      label: "Mark completed",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          task_alt
        </span>
      ),
      onSelect: () => onComplete(id),
    })
  }

  if (onMarkNoShow) {
    items.push({
      id: "no-show",
      label: "Mark no-show",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          person_off
        </span>
      ),
      onSelect: () => onMarkNoShow(id),
    })
  }

  if (onCancel) {
    if (items.length > 0) {
      items.push({
        type: "divider",
        id: "danger-divider",
      })
    }

    items.push({
      id: "cancel",
      label: "Cancel appointment",
      variant: "danger",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          cancel
        </span>
      ),
      onSelect: () => onCancel(id),
    })
  }

  return items
}

/**
 * Compact presentational card displaying an appointment summary and contextual actions.
 */
function AppointmentCard({
  id,
  customerName,
  customerImageUrl,
  customerImageAlt,
  services,
  staffName,
  date,
  startTime,
  endTime,
  status,
  totalAmount,
  currency,
  notes,
  onView,
  onEdit,
  onConfirm,
  onComplete,
  onMarkNoShow,
  onCancel,
  className = "",
}: AppointmentCardProps) {
  const [failedImageUrl, setFailedImageUrl] = useState<string | null>(null)

  const statusMeta = statusConfig[status]
  const trimmedImageUrl =
    typeof customerImageUrl === "string" ? customerImageUrl.trim() : ""
  const showCustomerImage = Boolean(
    trimmedImageUrl && failedImageUrl !== trimmedImageUrl
  )
  const initials = getCustomerInitials(customerName)

  const normalizedServices = normalizeServices(services)
  const trimmedStaffName =
    typeof staffName === "string" ? staffName.trim() : ""
  const trimmedDate = typeof date === "string" ? date.trim() : ""
  const trimmedStartTime =
    typeof startTime === "string" ? startTime.trim() : ""
  const trimmedEndTime = typeof endTime === "string" ? endTime.trim() : ""
  const timeRange = trimmedEndTime
    ? `${trimmedStartTime} – ${trimmedEndTime}`
    : trimmedStartTime
  const trimmedNotes = typeof notes === "string" ? notes.trim() : ""
  const hasTotalAmount =
    totalAmount !== undefined && Number.isFinite(totalAmount)

  const menuItems = buildAppointmentMenuItems({
    id,
    onView,
    onEdit,
    onConfirm,
    onComplete,
    onMarkNoShow,
    onCancel,
  })
  const hasActions = Boolean(
    onView || onEdit || onConfirm || onComplete || onMarkNoShow || onCancel
  )
  const hasFooter = hasTotalAmount || hasActions

  return (
    <Card
      interactive={Boolean(onView)}
      variant="outlined"
      padding="none"
      className={[
        "flex h-full flex-col overflow-hidden shadow-[var(--shadow-card)]",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      <article
        className="@container flex h-full flex-col p-5"
        aria-label={`Appointment for ${customerName}`}
      >
        {/* Header: Customer Avatar, Name/Schedule, Status Badge & Contextual Menu */}
        <div className="flex flex-col items-start justify-between gap-3 @min-[18rem]:flex-row">
          <div className="flex min-w-0 flex-1 items-start gap-3">
            {showCustomerImage ? (
              <div className="size-11 shrink-0 overflow-hidden rounded-full border border-outline-variant bg-surface-container-low">
                <img
                  src={trimmedImageUrl}
                  alt={customerImageAlt ?? `${customerName} avatar`}
                  loading="lazy"
                  onError={() => setFailedImageUrl(trimmedImageUrl)}
                  className="size-full object-cover"
                />
              </div>
            ) : (
              <div
                aria-hidden="true"
                className={[
                  "flex size-11 shrink-0 items-center justify-center rounded-full text-sm font-semibold",
                  statusMeta.isMutedAvatar
                    ? "bg-surface-container-low text-on-surface-variant"
                    : "bg-primary/10 text-primary",
                ].join(" ")}
              >
                {initials || (
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "20px" }}
                  >
                    person
                  </span>
                )}
              </div>
            )}

            <div className="min-w-0 flex-1">
              <h3 className="break-words text-base font-semibold leading-snug text-on-surface">
                {customerName}
              </h3>

              {(trimmedDate || timeRange) && (
                <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-on-surface-variant tabular-nums">
                  {trimmedDate && (
                    <span className="inline-flex items-center gap-1">
                      <span
                        className="material-symbols-outlined shrink-0"
                        style={{ fontSize: "15px" }}
                        aria-hidden="true"
                      >
                        calendar_today
                      </span>
                      <time>{trimmedDate}</time>
                    </span>
                  )}

                  {timeRange && (
                    <span className="inline-flex items-center gap-1">
                      <span
                        className="material-symbols-outlined shrink-0"
                        style={{ fontSize: "15px" }}
                        aria-hidden="true"
                      >
                        schedule
                      </span>
                      <time>{timeRange}</time>
                    </span>
                  )}
                </div>
              )}
            </div>
          </div>

          <div className="flex shrink-0 items-center gap-1.5">
            <Badge
              variant={statusMeta.variant}
              dot
              className={statusMeta.badgeClassName}
            >
              {statusMeta.label}
            </Badge>

            {menuItems.length > 0 && (
              <DropdownMenu
                align="end"
                triggerAriaLabel={`More actions for ${customerName}'s appointment`}
                menuAriaLabel={`Actions for ${customerName}'s appointment`}
                trigger={
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "18px" }}
                    aria-hidden="true"
                  >
                    more_vert
                  </span>
                }
                items={menuItems}
              />
            )}
          </div>
        </div>

        {/* Booked Services (supports multiple services and optional per-service staff) */}
        <div className="mt-3.5 border-t border-outline-variant/60 pt-3.5">
          {normalizedServices.length > 0 ? (
            <ul aria-label="Booked services" className="flex flex-wrap gap-1.5">
              {normalizedServices.map((service, index) => (
                <li
                  key={`${service.name}-${index}`}
                  className="inline-flex max-w-full flex-wrap items-center gap-x-1.5 gap-y-0.5 rounded-control border border-outline-variant/70 bg-surface-container-low/70 px-2.5 py-1 text-xs text-on-surface"
                >
                  <span className="break-words font-medium">
                    {service.name}
                  </span>
                  {service.staffName && (
                    <span className="break-words text-on-surface-variant">
                      · {service.staffName}
                    </span>
                  )}
                </li>
              ))}
            </ul>
          ) : (
            <p className="text-xs italic text-on-surface-variant">
              No services specified
            </p>
          )}
        </div>

        {/* Optional Overall Assigned Staff */}
        {trimmedStaffName && (
          <p className="mt-3 flex min-w-0 items-center gap-1.5 text-xs text-on-surface-variant">
            <span
              className="material-symbols-outlined shrink-0"
              style={{ fontSize: "16px" }}
              aria-hidden="true"
            >
              person
            </span>
            <span className="min-w-0 break-words">
              <span className="font-medium text-on-surface">Staff:</span>{" "}
              {trimmedStaffName}
            </span>
          </p>
        )}

        {/* Optional Notes */}
        {trimmedNotes && (
          <div className="mt-3 flex items-start gap-2 rounded-control bg-surface-container-low/70 px-3 py-2 text-xs text-on-surface-variant">
            <span
              className="material-symbols-outlined mt-0.5 shrink-0"
              style={{ fontSize: "15px" }}
              aria-hidden="true"
            >
              notes
            </span>
            <p className="min-w-0 flex-1 line-clamp-3 break-words leading-5">
              {trimmedNotes}
            </p>
          </div>
        )}

        {/* Footer: Optional Total Amount & Quick Action Buttons */}
        {hasFooter && (
          <div className="mt-auto pt-4">
            {hasTotalAmount && (
              <div className="flex flex-wrap items-baseline justify-between gap-2 border-t border-outline-variant/60 pt-3.5">
                <span className="text-xs font-medium text-on-surface-variant">
                  Total
                </span>
                <p className="text-base font-semibold tracking-tight text-on-surface tabular-nums">
                  {formatAppointmentAmount(totalAmount, currency)}
                </p>
              </div>
            )}

            {hasActions && (
              <div
                className={[
                  "flex flex-wrap items-center gap-2 border-t border-outline-variant/60 pt-3.5",
                  hasTotalAmount ? "mt-3.5" : "",
                ]
                  .filter(Boolean)
                  .join(" ")}
              >
                {onView && (
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => onView(id)}
                    aria-label={`View appointment for ${customerName}`}
                  >
                    View
                  </Button>
                )}

                {onEdit && (
                  <Button
                    variant="primary"
                    size="sm"
                    onClick={() => onEdit(id)}
                    aria-label={`Edit appointment for ${customerName}`}
                  >
                    Edit
                  </Button>
                )}

                {onCancel && (
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => onCancel(id)}
                    className="border-error/40! text-error! hover:bg-error/10!"
                    aria-label={`Cancel appointment for ${customerName}`}
                  >
                    Cancel
                  </Button>
                )}
              </div>
            )}
          </div>
        )}
      </article>
    </Card>
  )
}

export default AppointmentCard


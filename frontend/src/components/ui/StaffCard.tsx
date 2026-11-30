import { useState } from "react"
import Badge from "./Badge"
import Button from "./Button"
import Card from "./Card"
import DropdownMenu from "./DropdownMenu"
import type { DropdownMenuEntry } from "./DropdownMenu"

export type StaffCardStatus = "active" | "inactive"

export interface StaffCardProps {
  id: string
  name: string
  role?: string
  description?: string
  imageUrl?: string
  imageAlt?: string
  email?: string
  phone?: string
  status: StaffCardStatus
  serviceCount?: number
  appointmentCount?: number
  availabilityLabel?: string
  onView?: (id: string) => void
  onEdit?: (id: string) => void
  onToggleStatus?: (id: string) => void
  onDelete?: (id: string) => void
  className?: string
}

function getStaffInitials(name: string): string {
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

function formatServiceCount(count: number): string {
  const safeCount = Math.max(0, Math.floor(count))

  if (safeCount === 0) {
    return "No assigned services"
  }

  return safeCount === 1 ? "1 service" : `${safeCount} services`
}

function formatAppointmentCount(count: number): string {
  const safeCount = Math.max(0, Math.floor(count))
  return safeCount === 1 ? "1 appointment" : `${safeCount} appointments`
}

function StaffCard({
  id,
  name,
  role,
  description,
  imageUrl,
  imageAlt,
  email,
  phone,
  status,
  serviceCount,
  appointmentCount,
  availabilityLabel,
  onView,
  onEdit,
  onToggleStatus,
  onDelete,
  className = "",
}: StaffCardProps) {
  const [failedImageUrl, setFailedImageUrl] = useState<string | null>(null)

  const isActive = status === "active"
  const trimmedImageUrl = typeof imageUrl === "string" ? imageUrl.trim() : ""
  const showProfileImage = Boolean(
    trimmedImageUrl && failedImageUrl !== trimmedImageUrl
  )
  const initials = getStaffInitials(name)

  const hasRole = typeof role === "string" && role.trim().length > 0
  const hasDescription =
    typeof description === "string" && description.trim().length > 0
  const hasEmail = typeof email === "string" && email.trim().length > 0
  const hasPhone = typeof phone === "string" && phone.trim().length > 0
  const hasServiceCount =
    serviceCount !== undefined && Number.isFinite(serviceCount)
  const hasAppointmentCount =
    appointmentCount !== undefined && Number.isFinite(appointmentCount)
  const hasAvailability =
    typeof availabilityLabel === "string" &&
    availabilityLabel.trim().length > 0

  const menuItems: DropdownMenuEntry[] = []

  if (onView) {
    menuItems.push({
      id: "view",
      label: "View profile",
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
    menuItems.push({
      id: "edit",
      label: "Edit staff member",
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

  if (onToggleStatus) {
    menuItems.push({
      id: "toggle-status",
      label: isActive ? "Mark as inactive" : "Mark as active",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          {isActive ? "pause_circle" : "check_circle"}
        </span>
      ),
      onSelect: () => onToggleStatus(id),
    })
  }

  if (onDelete) {
    if (menuItems.length > 0) {
      menuItems.push({
        type: "divider",
        id: "danger-divider",
      })
    }

    menuItems.push({
      id: "delete",
      label: "Delete staff member",
      variant: "danger",
      icon: (
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "18px" }}
        >
          delete
        </span>
      ),
      onSelect: () => onDelete(id),
    })
  }

  const hasStatsOrAvailability =
    hasServiceCount || hasAppointmentCount || hasAvailability
  const hasQuickActions = Boolean(onView || onEdit)
  const hasFooter = hasStatsOrAvailability || hasQuickActions

  return (
    <Card
      variant="outlined"
      padding="none"
      className={[
        "flex h-full flex-col overflow-hidden shadow-[var(--shadow-card)]",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      <article className="flex h-full flex-col p-5" aria-label={name}>
        {/* Header: Avatar, Name/Role, Status Badge & Contextual Menu */}
        <div className="flex items-start justify-between gap-3">
          <div className="flex min-w-0 flex-1 items-start gap-3">
            {showProfileImage ? (
              <div className="size-12 shrink-0 overflow-hidden rounded-full border border-outline-variant bg-surface-container-low">
                <img
                  src={trimmedImageUrl}
                  alt={imageAlt ?? `${name} profile photo`}
                  loading="lazy"
                  onError={() => setFailedImageUrl(trimmedImageUrl)}
                  className="size-full object-cover"
                />
              </div>
            ) : (
              <div
                aria-hidden="true"
                className={[
                  "flex size-12 shrink-0 items-center justify-center rounded-full text-sm font-semibold",
                  isActive
                    ? "bg-primary/10 text-primary"
                    : "bg-surface-container-low text-on-surface-variant",
                ].join(" ")}
              >
                {initials || (
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "22px" }}
                  >
                    person
                  </span>
                )}
              </div>
            )}

            <div className="min-w-0 flex-1">
              <h3 className="break-words text-base font-semibold leading-snug text-on-surface">
                {name}
              </h3>

              {hasRole && (
                <p className="mt-0.5 break-words text-sm text-on-surface-variant">
                  {role}
                </p>
              )}
            </div>
          </div>

          <div className="flex shrink-0 items-center gap-1.5">
            <Badge variant={isActive ? "success" : "default"} dot>
              {isActive ? "Active" : "Inactive"}
            </Badge>

            {menuItems.length > 0 && (
              <DropdownMenu
                align="end"
                triggerAriaLabel={`More actions for ${name}`}
                menuAriaLabel={`Actions for ${name}`}
                trigger={
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "18px" }}
                  >
                    more_vert
                  </span>
                }
                items={menuItems}
              />
            )}
          </div>
        </div>

        {/* Optional Bio / Description */}
        {hasDescription && (
          <p className="mt-3 line-clamp-3 break-words text-sm leading-6 text-on-surface-variant">
            {description}
          </p>
        )}

        {/* Optional Contact Details (profiles do not require login/email/phone) */}
        {(hasEmail || hasPhone) && (
          <div className="mt-3.5 space-y-1.5 text-xs text-on-surface-variant">
            {hasEmail && (
              <p className="flex min-w-0 items-center gap-2">
                <span
                  className="material-symbols-outlined shrink-0"
                  style={{ fontSize: "16px" }}
                  aria-hidden="true"
                >
                  mail
                </span>
                <span className="break-all">{email}</span>
              </p>
            )}

            {hasPhone && (
              <p className="flex min-w-0 items-center gap-2">
                <span
                  className="material-symbols-outlined shrink-0"
                  style={{ fontSize: "16px" }}
                  aria-hidden="true"
                >
                  call
                </span>
                <span>{phone}</span>
              </p>
            )}
          </div>
        )}

        {/* Stats, Availability & Quick Actions Footer */}
        {hasFooter && (
          <div className="mt-auto pt-4">
            {hasStatsOrAvailability && (
              <div className="space-y-2 border-t border-outline-variant/60 pt-3.5">
                {(hasServiceCount || hasAppointmentCount) && (
                  <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs text-on-surface-variant">
                    {hasServiceCount && (
                      <span className="inline-flex items-center gap-1.5">
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "16px" }}
                          aria-hidden="true"
                        >
                          design_services
                        </span>
                        <span>{formatServiceCount(serviceCount)}</span>
                      </span>
                    )}

                    {hasAppointmentCount && (
                      <span className="inline-flex items-center gap-1.5">
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "16px" }}
                          aria-hidden="true"
                        >
                          calendar_month
                        </span>
                        <span>{formatAppointmentCount(appointmentCount)}</span>
                      </span>
                    )}
                  </div>
                )}

                {hasAvailability && (
                  <p
                    className={[
                      "inline-flex items-center gap-1.5 text-xs font-medium",
                      isActive ? "text-primary" : "text-on-surface-variant",
                    ].join(" ")}
                  >
                    <span
                      className="material-symbols-outlined shrink-0"
                      style={{ fontSize: "16px" }}
                      aria-hidden="true"
                    >
                      schedule
                    </span>
                    <span>{availabilityLabel}</span>
                  </p>
                )}
              </div>
            )}

            {hasQuickActions && (
              <div className="mt-4 flex flex-wrap items-center gap-2 border-t border-outline-variant/60 pt-3.5">
                {onView && (
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => onView(id)}
                    aria-label={`View ${name}`}
                  >
                    View
                  </Button>
                )}

                {onEdit && (
                  <Button
                    variant="primary"
                    size="sm"
                    onClick={() => onEdit(id)}
                    aria-label={`Edit ${name}`}
                  >
                    Edit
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

export default StaffCard


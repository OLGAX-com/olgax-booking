import type { ReactNode } from "react"
import Badge from "./Badge"
import Button from "./Button"
import Card from "./Card"
import DropdownMenu from "./DropdownMenu"
import type { DropdownMenuEntry } from "./DropdownMenu"

export type ServiceCardStatus = "active" | "inactive"

export interface ServiceCardProps {
  id: string
  name: string
  description?: string
  category?: string
  price: number
  currency: string
  durationMinutes: number
  status: ServiceCardStatus
  icon?: ReactNode
  imageUrl?: string
  imageAlt?: string
  staffCount?: number
  onView?: (id: string) => void
  onEdit?: (id: string) => void
  onToggleStatus?: (id: string) => void
  onDelete?: (id: string) => void
  className?: string
}

function formatServicePrice(price: number, currency: string): string {
  const safePrice = Number.isFinite(price) ? price : 0
  const normalizedCurrency = currency.trim().toUpperCase()

  if (normalizedCurrency.length === 3) {
    try {
      return new Intl.NumberFormat(undefined, {
        style: "currency",
        currency: normalizedCurrency,
        minimumFractionDigits: 2,
        maximumFractionDigits: 2,
      }).format(safePrice)
    } catch {
      return `${normalizedCurrency} ${safePrice.toFixed(2)}`
    }
  }

  return normalizedCurrency
    ? `${normalizedCurrency} ${safePrice.toFixed(2)}`
    : safePrice.toFixed(2)
}

function formatServiceDuration(durationMinutes: number): string {
  const totalMinutes = Math.max(0, Math.round(durationMinutes))

  if (totalMinutes < 60) {
    return `${totalMinutes} min`
  }

  const hours = Math.floor(totalMinutes / 60)
  const remainingMinutes = totalMinutes % 60
  const hourUnit = hours === 1 ? "hr" : "hrs"

  if (remainingMinutes === 0) {
    return `${hours} ${hourUnit}`
  }

  return `${hours} ${hourUnit} ${remainingMinutes} min`
}

function formatStaffCount(staffCount: number): string {
  const safeCount = Math.max(0, Math.floor(staffCount))
  return safeCount === 1 ? "1 staff member" : `${safeCount} staff members`
}

function ServiceCard({
  id,
  name,
  description,
  category,
  price,
  currency,
  durationMinutes,
  status,
  icon,
  imageUrl,
  imageAlt,
  staffCount,
  onView,
  onEdit,
  onToggleStatus,
  onDelete,
  className = "",
}: ServiceCardProps) {
  const isActive = status === "active"
  const hasImage = typeof imageUrl === "string" && imageUrl.trim().length > 0
  const hasCategory =
    typeof category === "string" && category.trim().length > 0
  const hasDescription =
    typeof description === "string" && description.trim().length > 0
  const hasStaffCount =
    staffCount !== undefined && Number.isFinite(staffCount)
  const showIconBadge = icon !== undefined || !hasImage

  const menuItems: DropdownMenuEntry[] = []

  if (onView) {
    menuItems.push({
      id: "view",
      label: "View service",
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
      label: "Edit service",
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
      label: "Delete service",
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

  const hasQuickActions = Boolean(onView || onEdit)

  return (
    <Card
      interactive
      variant="outlined"
      padding="none"
      className={[
        "flex h-full flex-col overflow-hidden shadow-[var(--shadow-card)]",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      <article className="flex h-full flex-col" aria-label={name}>
        {hasImage && (
          <div className="aspect-[16/9] w-full overflow-hidden border-b border-outline-variant bg-surface-container-low">
            <img
              src={imageUrl}
              alt={imageAlt ?? `${name} service`}
              loading="lazy"
              className="size-full object-cover"
            />
          </div>
        )}

        <div className="flex flex-1 flex-col p-5">
          {/* Header: Icon/Category/Title + Status & Contextual Menu */}
          <div className="flex items-start justify-between gap-3">
            <div className="flex min-w-0 flex-1 items-start gap-3">
              {showIconBadge && (
                <div
                  aria-hidden="true"
                  className={[
                    "flex size-10 shrink-0 items-center justify-center rounded-control",
                    isActive
                      ? "bg-primary/10 text-primary"
                      : "bg-surface-container-low text-on-surface-variant",
                  ].join(" ")}
                >
                  {icon ?? (
                    <span
                      className="material-symbols-outlined"
                      style={{ fontSize: "20px" }}
                    >
                      design_services
                    </span>
                  )}
                </div>
              )}

              <div className="min-w-0 flex-1 space-y-0.5">
                {hasCategory && (
                  <p className="truncate text-xs font-medium uppercase tracking-wider text-primary">
                    {category}
                  </p>
                )}

                <h3 className="break-words text-base font-semibold leading-snug text-on-surface">
                  {name}
                </h3>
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

          {/* Optional Description */}
          {hasDescription && (
            <p className="mt-3 line-clamp-3 break-words text-sm leading-6 text-on-surface-variant">
              {description}
            </p>
          )}

          {/* Metadata Footer: Price, Duration & Optional Staff Count */}
          <div className="mt-auto pt-4">
            <div className="border-t border-outline-variant/60 pt-4">
              <div className="flex flex-wrap items-baseline justify-between gap-2">
                <p className="text-lg font-semibold tracking-tight text-on-surface tabular-nums">
                  {formatServicePrice(price, currency)}
                </p>

                <span className="inline-flex items-center gap-1 text-xs font-medium text-on-surface-variant">
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "16px" }}
                    aria-hidden="true"
                  >
                    schedule
                  </span>
                  <span className="tabular-nums">{formatServiceDuration(durationMinutes)}</span>
                </span>
              </div>

              {hasStaffCount && (
                <p className="mt-2 inline-flex items-center gap-1.5 text-xs text-on-surface-variant">
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "16px" }}
                    aria-hidden="true"
                  >
                    group
                  </span>
                  <span>{formatStaffCount(staffCount)}</span>
                </p>
              )}
            </div>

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
        </div>
      </article>
    </Card>
  )
}

export default ServiceCard


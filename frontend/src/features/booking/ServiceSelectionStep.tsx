import { useMemo, useState } from "react"
import { StaggerItem, StaggerList } from "../../components/motion"
import Button from "../../components/ui/Button"
import EmptyState from "../../components/ui/EmptyState"
import { formatMoney } from "../../lib/format"
import {
  formatDurationLabel,
  type SelectedBookingService,
} from "./bookingWizardTypes"
import type { PublicServiceItem } from "./publicBookingApi"

export interface ServiceSelectionStepProps {
  services: readonly PublicServiceItem[]
  selectedServices: readonly SelectedBookingService[]
  onToggleService: (service: PublicServiceItem) => void
  onMoveService: (index: number, direction: "up" | "down") => void
  onRemoveService: (serviceId: string) => void
  onContinue: () => void
}

/**
 * Step 1 of the Public Booking Wizard (`B02`).
 * Supports instant search, whole-card multi-service selection, and sequential order controls.
 */
function ServiceSelectionStep({
  services,
  selectedServices,
  onToggleService,
  onMoveService,
  onRemoveService,
  onContinue,
}: ServiceSelectionStepProps) {
  const [searchQuery, setSearchQuery] = useState("")

  const normalizedQuery = searchQuery.trim().toLowerCase()
  const filteredServices = useMemo(() => {
    if (!normalizedQuery) {
      return services
    }

    return services.filter((service) => {
      const nameMatch = service.name.toLowerCase().includes(normalizedQuery)
      const descMatch = service.description
        ? service.description.toLowerCase().includes(normalizedQuery)
        : false
      return nameMatch || descMatch
    })
  }, [services, normalizedQuery])

  const totalSelectedDuration = useMemo(
    () =>
      selectedServices.reduce(
        (sum, item) => sum + item.service.durationMinutes,
        0
      ),
    [selectedServices]
  )

  if (services.length === 0) {
    return (
      <EmptyState
        title="No services available"
        description="This business does not currently have any active services open for online booking."
      />
    )
  }

  return (
    <div className="space-y-6">
      {/* Step Header */}
      <div className="space-y-2">
        <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "14px" }}
            aria-hidden="true"
          >
            spa
          </span>
          Step 1 of 5 • Choose Services
        </span>
        <h2 className="text-2xl font-semibold tracking-tight text-on-surface">
          Choose your services
        </h2>
        <p className="text-sm text-on-surface-variant">
          Select one or more services for your appointment. Multiple services
          are scheduled sequentially in your chosen order.
        </p>
      </div>

      {/* Search Bar & Count */}
      <div className="flex flex-wrap items-center gap-3">
        <div className="relative min-w-0 flex-1 sm:max-w-md">
          <span
            className="material-symbols-outlined pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-on-surface-variant"
            style={{ fontSize: "18px" }}
            aria-hidden="true"
          >
            search
          </span>
          <input
            type="search"
            value={searchQuery}
            onChange={(event) => setSearchQuery(event.target.value)}
            placeholder="Search services by name..."
            aria-label="Search services"
            className="h-10 w-full rounded-control border border-outline-variant/80 bg-surface pl-10 pr-9 text-sm text-on-surface placeholder:text-on-surface-variant transition-colors focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/20"
          />
          {searchQuery && (
            <button
              type="button"
              onClick={() => setSearchQuery("")}
              aria-label="Clear service search"
              className="absolute right-2 top-1/2 flex size-6 -translate-y-1/2 items-center justify-center rounded-full text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "16px" }}
                aria-hidden="true"
              >
                close
              </span>
            </button>
          )}
        </div>

        <span className="inline-flex items-center gap-1.5 rounded-full border border-outline-variant/70 bg-surface-container-low/75 px-3 py-1.5 text-xs font-medium text-on-surface-variant">
          {filteredServices.length}{" "}
          {filteredServices.length === 1 ? "service" : "services"}
          {selectedServices.length > 0 && (
            <>
              <span aria-hidden="true">•</span>
              <span className="font-semibold text-primary">
                {selectedServices.length} selected
              </span>
            </>
          )}
        </span>
      </div>

      {/* Whole-Card Selectable Service Grid */}
      {filteredServices.length === 0 ? (
        <EmptyState
          title="No matching services"
          description={`No services matched "${searchQuery.trim()}". Try a different keyword.`}
          actionLabel="Clear search"
          onAction={() => setSearchQuery("")}
          size="sm"
        />
      ) : (
        <StaggerList className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {filteredServices.map((service) => {
            const selectionIndex = selectedServices.findIndex(
              (item) => item.service.id === service.id
            )
            const isSelected = selectionIndex >= 0

            return (
              <StaggerItem key={service.id} className="h-full">
                <button
                  type="button"
                  aria-pressed={isSelected}
                  onClick={() => onToggleService(service)}
                  className={[
                    "group flex h-full w-full flex-col justify-between rounded-card border p-4 text-left transition-all duration-200 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
                    isSelected
                      ? "border-primary bg-primary-soft/30 ring-1 ring-primary/20 shadow-[var(--shadow-card)]"
                      : "border-outline-variant/80 bg-surface hover:-translate-y-0.5 hover:border-primary-border hover:shadow-[var(--shadow-card-hover)]",
                  ].join(" ")}
                >
                  <div className="w-full space-y-2.5">
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0 flex-1 space-y-1">
                        {isSelected && (
                          <span className="inline-flex items-center rounded-full bg-primary-soft px-2 py-0.5 text-[11px] font-semibold text-primary">
                            Service #{selectionIndex + 1}
                          </span>
                        )}
                        <h3 className="text-base font-semibold leading-snug text-on-surface">
                          {service.name}
                        </h3>
                      </div>

                      <span
                        className={[
                          "flex size-6 shrink-0 items-center justify-center rounded-full border transition-colors",
                          isSelected
                            ? "border-primary bg-primary text-white"
                            : "border-outline-variant bg-surface text-transparent group-hover:border-primary-border",
                        ].join(" ")}
                        aria-hidden="true"
                      >
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "15px" }}
                        >
                          check
                        </span>
                      </span>
                    </div>

                    {service.description && (
                      <p className="line-clamp-3 text-sm leading-5 text-on-surface-variant">
                        {service.description}
                      </p>
                    )}
                  </div>

                  <div className="mt-4 w-full space-y-3 border-t border-outline-variant/60 pt-3">
                    <div className="flex items-center justify-between gap-2">
                      <span className="inline-flex items-center gap-1 text-xs font-medium text-on-surface-variant">
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "15px" }}
                          aria-hidden="true"
                        >
                          schedule
                        </span>
                        {formatDurationLabel(service.durationMinutes)}
                      </span>
                      <span className="text-sm font-bold text-on-surface tabular-nums">
                        {formatMoney(service.price)}
                      </span>
                    </div>

                    <span
                      className={[
                        "inline-flex w-full items-center justify-center gap-1.5 rounded-control px-3 py-2 text-xs font-semibold transition-colors",
                        isSelected
                          ? "bg-primary text-white"
                          : "border border-outline-variant/80 bg-surface text-on-surface group-hover:border-primary-border group-hover:bg-primary-soft/35 group-hover:text-primary",
                      ].join(" ")}
                      aria-hidden="true"
                    >
                      {isSelected ? (
                        <>
                          Selected
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "15px" }}
                          >
                            check
                          </span>
                        </>
                      ) : (
                        "Select Service"
                      )}
                    </span>
                  </div>
                </button>
              </StaggerItem>
            )
          })}
        </StaggerList>
      )}

      {/* Multi-Service Sequential Order Bar (shown when 2+ services are selected) */}
      {selectedServices.length >= 2 && (
        <div className="rounded-card border border-primary-border/60 bg-surface-container-low/70 p-4">
          <div className="flex flex-wrap items-center justify-between gap-2 pb-3">
            <div className="space-y-0.5">
              <p className="text-xs font-semibold uppercase tracking-wider text-primary">
                Multi-Service Booking Active • {selectedServices.length}{" "}
                Services
              </p>
              <p className="text-xs text-on-surface-variant">
                Scheduled back-to-back in this exact sequence (
                {formatDurationLabel(totalSelectedDuration)} total).
              </p>
            </div>
          </div>

          <ol className="space-y-2">
            {selectedServices.map((item, index) => (
              <li
                key={item.service.id}
                className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-outline-variant/70 bg-surface px-3 py-2"
              >
                <div className="flex min-w-0 items-center gap-2.5">
                  <span className="inline-flex size-6 shrink-0 items-center justify-center rounded-full bg-primary text-xs font-semibold text-white">
                    {index + 1}
                  </span>
                  <span className="truncate text-sm font-medium text-on-surface">
                    {item.service.name}
                  </span>
                  <span className="shrink-0 text-xs text-on-surface-variant">
                    ({formatDurationLabel(item.service.durationMinutes)})
                  </span>
                </div>

                <div className="flex shrink-0 items-center gap-1">
                  <button
                    type="button"
                    disabled={index === 0}
                    onClick={() => onMoveService(index, "up")}
                    aria-label={`Move ${item.service.name} earlier`}
                    className="flex size-8 items-center justify-center rounded-control border border-outline-variant/70 bg-surface text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    <span
                      className="material-symbols-outlined"
                      style={{ fontSize: "17px" }}
                      aria-hidden="true"
                    >
                      arrow_upward
                    </span>
                  </button>
                  <button
                    type="button"
                    disabled={index === selectedServices.length - 1}
                    onClick={() => onMoveService(index, "down")}
                    aria-label={`Move ${item.service.name} later`}
                    className="flex size-8 items-center justify-center rounded-control border border-outline-variant/70 bg-surface text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    <span
                      className="material-symbols-outlined"
                      style={{ fontSize: "17px" }}
                      aria-hidden="true"
                    >
                      arrow_downward
                    </span>
                  </button>
                  <button
                    type="button"
                    onClick={() => onRemoveService(item.service.id)}
                    aria-label={`Remove ${item.service.name}`}
                    className="flex size-8 items-center justify-center rounded-control border border-outline-variant/70 bg-surface text-on-surface-variant transition-colors hover:border-error/40 hover:bg-error-soft hover:text-error focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-error"
                  >
                    <span
                      className="material-symbols-outlined"
                      style={{ fontSize: "17px" }}
                      aria-hidden="true"
                    >
                      close
                    </span>
                  </button>
                </div>
              </li>
            ))}
          </ol>
        </div>
      )}

      {/* Step Footer Navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/70 pt-4">
        <p className="text-sm text-on-surface-variant">
          {selectedServices.length === 0
            ? "Select at least one service to continue."
            : `${selectedServices.length} ${selectedServices.length === 1 ? "service" : "services"} selected • ${formatDurationLabel(totalSelectedDuration)}`}
        </p>

        <Button
          type="button"
          variant="primary"
          size="md"
          disabled={selectedServices.length === 0}
          onClick={onContinue}
          icon={
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
            >
              arrow_forward
            </span>
          }
          iconPosition="end"
        >
          Continue to Staff Selection
        </Button>
      </div>
    </div>
  )
}

export default ServiceSelectionStep

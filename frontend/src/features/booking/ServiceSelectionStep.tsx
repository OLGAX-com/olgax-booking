import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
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
 * Step 1 of the Public Booking Wizard (`M2-F01` / Task 29).
 * Lets guests select one or more services and adjust sequential order before picking staff.
 */
function ServiceSelectionStep({
  services,
  selectedServices,
  onToggleService,
  onMoveService,
  onRemoveService,
  onContinue,
}: ServiceSelectionStepProps) {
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
      <div className="space-y-1">
        <h2 className="text-lg font-semibold text-on-surface">
          1. Select Services
        </h2>
        <p className="text-sm text-on-surface-variant">
          Choose one or more services for your appointment. Multiple services are
          scheduled sequentially in your chosen order.
        </p>
      </div>

      {/* Selected Service Order Bar (shown when 2+ services are selected) */}
      {selectedServices.length >= 2 && (
        <Card variant="outlined" padding="md" className="bg-surface-container-low/40">
          <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="text-xs font-semibold uppercase tracking-wide text-on-surface-variant">
                Sequential Appointment Order
              </p>
              <span className="text-xs text-on-surface-variant">
                Executed back-to-back in this exact sequence
              </span>
            </div>

            <ol className="space-y-2">
              {selectedServices.map((item, index) => (
                <li
                  key={item.service.id}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-outline-variant/60 bg-surface px-3 py-2"
                >
                  <div className="flex items-center gap-2.5">
                    <Badge variant="info" size="sm">
                      #{index + 1}
                    </Badge>
                    <span className="text-sm font-medium text-on-surface">
                      {item.service.name}
                    </span>
                    <span className="text-xs text-on-surface-variant">
                      ({formatDurationLabel(item.service.durationMinutes)})
                    </span>
                  </div>

                  <div className="flex items-center gap-1.5">
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      disabled={index === 0}
                      onClick={() => onMoveService(index, "up")}
                      aria-label={`Move ${item.service.name} earlier`}
                    >
                      Up
                    </Button>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      disabled={index === selectedServices.length - 1}
                      onClick={() => onMoveService(index, "down")}
                      aria-label={`Move ${item.service.name} later`}
                    >
                      Down
                    </Button>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() => onRemoveService(item.service.id)}
                      aria-label={`Remove ${item.service.name}`}
                    >
                      Remove
                    </Button>
                  </div>
                </li>
              ))}
            </ol>
          </div>
        </Card>
      )}

      {/* Service Catalog Grid */}
      <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
        {services.map((service) => {
          const selectionIndex = selectedServices.findIndex(
            (item) => item.service.id === service.id
          )
          const isSelected = selectionIndex >= 0

          return (
            <Card
              key={service.id}
              variant="outlined"
              padding="md"
              className={[
                "flex h-full flex-col justify-between transition-colors",
                isSelected
                  ? "border-primary bg-primary/[0.03] ring-1 ring-primary/25"
                  : "hover:border-outline",
              ].join(" ")}
            >
              <div className="space-y-2">
                <div className="flex items-start justify-between gap-2">
                  <h3 className="text-base font-semibold text-on-surface">
                    {service.name}
                  </h3>
                  {isSelected && (
                    <Badge variant="info" size="sm">
                      #{selectionIndex + 1} Selected
                    </Badge>
                  )}
                </div>

                {service.description && (
                  <p className="line-clamp-3 text-sm leading-5 text-on-surface-variant">
                    {service.description}
                  </p>
                )}
              </div>

              <div className="mt-4 flex items-center justify-between gap-3 border-t border-outline-variant/60 pt-3">
                <div className="space-y-0.5">
                  <p className="text-sm font-semibold text-on-surface">
                    {formatMoney(service.price)}
                  </p>
                  <p className="text-xs text-on-surface-variant">
                    {formatDurationLabel(service.durationMinutes)}
                  </p>
                </div>

                <Button
                  type="button"
                  variant={isSelected ? "secondary" : "outline"}
                  size="sm"
                  onClick={() => onToggleService(service)}
                  aria-pressed={isSelected}
                >
                  {isSelected ? "Selected" : "Select"}
                </Button>
              </div>
            </Card>
          )
        })}
      </div>

      {/* Step Footer Navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-4">
        <p className="text-sm text-on-surface-variant">
          {selectedServices.length === 0
            ? "Select at least one service to continue."
            : `${selectedServices.length} ${selectedServices.length === 1 ? "service" : "services"} selected`}
        </p>

        <Button
          type="button"
          variant="primary"
          size="md"
          disabled={selectedServices.length === 0}
          onClick={onContinue}
        >
          Continue to Choose Staff
        </Button>
      </div>
    </div>
  )
}

export default ServiceSelectionStep

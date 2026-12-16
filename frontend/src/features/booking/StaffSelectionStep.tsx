import { useEffect, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import LoadingState from "../../components/ui/LoadingState"
import { isApiError } from "../../lib/apiClient"
import {
  formatDurationLabel,
  type SelectedBookingService,
} from "./bookingWizardTypes"
import {
  getPublicEligibleStaff,
  type PublicStaffItem,
} from "./publicBookingApi"

export interface StaffSelectionStepProps {
  businessId: string
  selectedServices: readonly SelectedBookingService[]
  onSelectStaff: (
    serviceId: string,
    staffMemberId: string | null,
    staffMemberName: string | null
  ) => void
  onBack: () => void
  onContinue: () => void
}

/**
 * Step 2 of the Public Booking Wizard (`M2-F01` / Task 29).
 * Loads eligible public active staff per selected service (`?serviceId=...`)
 * and lets guests select "Any available staff" or a preferred specialist per service.
 */
function StaffSelectionStep({
  businessId,
  selectedServices,
  onSelectStaff,
  onBack,
  onContinue,
}: StaffSelectionStepProps) {
  const [staffByService, setStaffByService] = useState<
    Record<string, PublicStaffItem[]>
  >({})
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const serviceIdsKey = selectedServices.map((s) => s.service.id).join(",")
  const requestKey =
    businessId && serviceIdsKey
      ? `${businessId}:${serviceIdsKey}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()
    const distinctServiceIds = Array.from(
      new Set(selectedServices.map((item) => item.service.id))
    )

    Promise.all(
      distinctServiceIds.map(async (serviceId) => {
        const staff = await getPublicEligibleStaff(
          businessId,
          serviceId,
          controller.signal
        )
        return [serviceId, staff] as const
      })
    )
      .then((entries) => {
        if (controller.signal.aborted) {
          return
        }

        const mapped: Record<string, PublicStaffItem[]> = {}
        for (const [serviceId, staff] of entries) {
          mapped[serviceId] = staff
        }
        setStaffByService(mapped)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to load available team members for your selected services."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, requestKey, selectedServices])

  const loading = Boolean(requestKey) && loadedKey !== requestKey
  const hasServiceWithoutStaff =
    !loading &&
    !loadError &&
    selectedServices.some(
      (item) => (staffByService[item.service.id] ?? []).length === 0
    )

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h2 className="text-lg font-semibold text-on-surface">
          2. Choose Staff
        </h2>
        <p className="text-sm text-on-surface-variant">
          Pick a preferred specialist for each service, or choose{" "}
          <span className="font-medium text-on-surface">Any available staff</span>{" "}
          for the widest range of appointment times.
        </p>
      </div>

      {loading ? (
        <LoadingState
          variant="skeleton"
          title="Loading available specialists..."
          size="md"
        />
      ) : loadError ? (
        <Alert
          variant="error"
          title="Could not load eligible staff"
          description={loadError}
          actionLabel="Retry"
          onAction={() => setReloadNonce((n) => n + 1)}
        />
      ) : (
        <div className="space-y-4">
          {selectedServices.map((item, index) => {
            const eligibleStaff = staffByService[item.service.id] ?? []
            const isAnySelected = item.staffMemberId === null

            return (
              <Card key={item.service.id} variant="outlined" padding="md">
                <div className="space-y-4">
                  <div className="flex flex-wrap items-center justify-between gap-2 border-b border-outline-variant/60 pb-3">
                    <div className="flex items-center gap-2.5">
                      <Badge variant="info" size="sm">
                        #{index + 1}
                      </Badge>
                      <div>
                        <h3 className="text-base font-semibold text-on-surface">
                          {item.service.name}
                        </h3>
                        <p className="text-xs text-on-surface-variant">
                          {formatDurationLabel(item.service.durationMinutes)}
                        </p>
                      </div>
                    </div>

                    <Badge variant="default" size="sm">
                      {item.staffMemberName ?? "Any available"}
                    </Badge>
                  </div>

                  {eligibleStaff.length === 0 ? (
                    <Alert
                      variant="warning"
                      title="No staff assigned to this service"
                      description="Please return to service selection and remove this service or contact the business directly."
                    />
                  ) : (
                    <div
                      className="grid grid-cols-1 gap-2.5 sm:grid-cols-2"
                      role="radiogroup"
                      aria-label={`Staff selection for ${item.service.name}`}
                    >
                      {/* Default: Any available staff */}
                      <button
                        type="button"
                        role="radio"
                        aria-checked={isAnySelected}
                        onClick={() =>
                          onSelectStaff(item.service.id, null, null)
                        }
                        className={[
                          "flex flex-col items-start rounded-control border p-3 text-left transition-colors",
                          isAnySelected
                            ? "border-primary bg-primary/[0.04] ring-1 ring-primary/30"
                            : "border-outline-variant bg-surface hover:border-outline",
                        ].join(" ")}
                      >
                        <span className="text-sm font-semibold text-on-surface">
                          Any available staff
                        </span>
                        <span className="mt-0.5 text-xs text-on-surface-variant">
                          Automatically assigns an eligible specialist for your
                          chosen slot.
                        </span>
                      </button>

                      {/* Specific eligible public staff members */}
                      {eligibleStaff.map((staff) => {
                        const isStaffSelected =
                          item.staffMemberId === staff.id

                        return (
                          <button
                            key={staff.id}
                            type="button"
                            role="radio"
                            aria-checked={isStaffSelected}
                            onClick={() =>
                              onSelectStaff(
                                item.service.id,
                                staff.id,
                                staff.fullName
                              )
                            }
                            className={[
                              "flex flex-col items-start rounded-control border p-3 text-left transition-colors",
                              isStaffSelected
                                ? "border-primary bg-primary/[0.04] ring-1 ring-primary/30"
                                : "border-outline-variant bg-surface hover:border-outline",
                            ].join(" ")}
                          >
                            <span className="text-sm font-semibold text-on-surface">
                              {staff.fullName}
                            </span>
                            <span className="mt-0.5 text-xs text-on-surface-variant">
                              {staff.jobTitle ?? "Team specialist"}
                            </span>
                          </button>
                        )
                      })}
                    </div>
                  )}
                </div>
              </Card>
            )
          })}
        </div>
      )}

      {/* Step Footer Navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-4">
        <Button type="button" variant="outline" size="md" onClick={onBack}>
          Back to Services
        </Button>

        <Button
          type="button"
          variant="primary"
          size="md"
          disabled={loading || Boolean(loadError) || hasServiceWithoutStaff}
          onClick={onContinue}
        >
          Continue to Date &amp; Time
        </Button>
      </div>
    </div>
  )
}

export default StaffSelectionStep

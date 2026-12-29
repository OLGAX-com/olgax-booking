import { useEffect, useState } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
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

function buildInitials(fullName: string): string {
  const parts = fullName.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) {
    return "SP"
  }
  return parts
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()
}

/**
 * Step 2 of the Public Booking Wizard (`B03`).
 * Loads eligible public active staff per selected service (`?serviceId=...`)
 * with per-service switcher tabs for multi-service bookings.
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
  const [activeServiceId, setActiveServiceId] = useState<string | null>(null)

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

  const currentService =
    selectedServices.find((item) => item.service.id === activeServiceId) ??
    selectedServices[0]
  const activeEligibleStaff = currentService
    ? (staffByService[currentService.service.id] ?? [])
    : []
  const isAnySelected = currentService
    ? currentService.staffMemberId === null
    : true

  return (
    <div className="space-y-6">
      <div className="space-y-2">
        <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "14px" }}
            aria-hidden="true"
          >
            badge
          </span>
          Step 2 of 5 • Choose Staff
        </span>
        <h2 className="text-2xl font-semibold tracking-tight text-on-surface">
          Choose your professional
        </h2>
        <p className="text-sm text-on-surface-variant">
          Select a preferred specialist for your appointment, or choose{" "}
          <span className="font-medium text-on-surface">
            Any Available Professional
          </span>{" "}
          for the widest range of times.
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
      ) : !currentService ? null : (
        <div className="space-y-5">
          {/* Per-Service Switcher Tabs (multi-service bookings) */}
          {selectedServices.length >= 2 && (
            <div className="rounded-card border border-outline-variant/70 bg-surface-container-low/55 p-3">
              <p className="mb-2.5 text-[11px] font-semibold uppercase tracking-wider text-primary">
                Per-Service Staff Preference
              </p>
              <div
                className="grid grid-cols-1 gap-2 sm:grid-cols-2"
                role="tablist"
                aria-label="Choose service to assign staff"
              >
                {selectedServices.map((item, idx) => {
                  const isActiveTab =
                    item.service.id === currentService.service.id
                  const noStaff =
                    (staffByService[item.service.id] ?? []).length === 0

                  return (
                    <button
                      key={item.service.id}
                      type="button"
                      role="tab"
                      aria-selected={isActiveTab}
                      onClick={() => setActiveServiceId(item.service.id)}
                      className={[
                        "rounded-control border p-3 text-left transition-all focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary",
                        isActiveTab
                          ? "border-primary bg-primary-soft/50 shadow-[var(--shadow-card)]"
                          : "border-outline-variant/80 bg-surface hover:border-primary-border",
                      ].join(" ")}
                    >
                      <p className="truncate text-sm font-semibold text-on-surface">
                        {idx + 1}. {item.service.name} (
                        {formatDurationLabel(item.service.durationMinutes)})
                      </p>
                      <p
                        className={[
                          "mt-0.5 truncate text-xs",
                          noStaff
                            ? "font-medium text-warning"
                            : isActiveTab
                              ? "font-medium text-primary"
                              : "text-on-surface-variant",
                        ].join(" ")}
                      >
                        {noStaff
                          ? "No staff assigned"
                          : `Assigned: ${item.staffMemberName ?? "Any Available"}`}
                      </p>
                    </button>
                  )
                })}
              </div>
            </div>
          )}

          {activeEligibleStaff.length === 0 ? (
            <Alert
              variant="warning"
              title="No staff assigned to this service"
              description={`Please return to service selection and remove "${currentService.service.name}" or contact the business directly.`}
            />
          ) : (
            <div
              className="space-y-4"
              role="radiogroup"
              aria-label={`Staff selection for ${currentService.service.name}`}
            >
              {/* Featured: Any Available Professional */}
              <button
                type="button"
                role="radio"
                aria-checked={isAnySelected}
                onClick={() =>
                  onSelectStaff(currentService.service.id, null, null)
                }
                className={[
                  "flex w-full items-center justify-between gap-4 rounded-card border p-4 text-left transition-all duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
                  isAnySelected
                    ? "border-primary bg-primary-soft/35 ring-1 ring-primary/20 shadow-[var(--shadow-card)]"
                    : "border-outline-variant/80 bg-surface hover:border-primary-border hover:bg-surface-container-low/40",
                ].join(" ")}
              >
                <div className="flex min-w-0 items-start gap-3.5">
                  <span
                    className={[
                      "flex size-11 shrink-0 items-center justify-center rounded-card transition-colors",
                      isAnySelected
                        ? "bg-primary text-white"
                        : "bg-primary-soft text-primary",
                    ].join(" ")}
                    aria-hidden="true"
                  >
                    <span
                      className="material-symbols-outlined"
                      style={{ fontSize: "22px" }}
                    >
                      auto_awesome
                    </span>
                  </span>

                  <div className="min-w-0 space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-sm font-semibold text-on-surface">
                        Any Available Professional
                      </span>
                      <span className="rounded-full bg-primary-soft px-2.5 py-0.5 text-[11px] font-semibold text-primary">
                        Recommended for flexible scheduling
                      </span>
                    </div>
                    <p className="text-xs leading-relaxed text-on-surface-variant">
                      Let us match you with a qualified specialist at your
                      preferred time. Ideal if finding the best date and hour is
                      your priority.
                    </p>
                  </div>
                </div>

                <span
                  className={[
                    "flex size-6 shrink-0 items-center justify-center rounded-full border transition-colors",
                    isAnySelected
                      ? "border-primary bg-primary text-white"
                      : "border-outline-variant bg-surface text-transparent",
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
              </button>

              {/* Specialists Grid */}
              <div className="space-y-2.5">
                <p className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                  Our Professionals ({activeEligibleStaff.length})
                </p>

                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                  {activeEligibleStaff.map((staff) => {
                    const isStaffSelected =
                      currentService.staffMemberId === staff.id

                    return (
                      <button
                        key={staff.id}
                        type="button"
                        role="radio"
                        aria-checked={isStaffSelected}
                        onClick={() =>
                          onSelectStaff(
                            currentService.service.id,
                            staff.id,
                            staff.fullName
                          )
                        }
                        className={[
                          "flex flex-col justify-between gap-4 rounded-card border p-4 text-left transition-all duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
                          isStaffSelected
                            ? "border-primary bg-primary-soft/30 ring-1 ring-primary/20 shadow-[var(--shadow-card)]"
                            : "border-outline-variant/80 bg-surface hover:-translate-y-0.5 hover:border-primary-border hover:shadow-[var(--shadow-card-hover)]",
                        ].join(" ")}
                      >
                        <div className="flex w-full items-start justify-between gap-3">
                          <div className="flex min-w-0 items-center gap-3">
                            <span
                              className={[
                                "flex size-11 shrink-0 items-center justify-center rounded-full text-sm font-semibold transition-colors",
                                isStaffSelected
                                  ? "bg-primary text-white"
                                  : "bg-primary-soft text-primary",
                              ].join(" ")}
                              aria-hidden="true"
                            >
                              {buildInitials(staff.fullName)}
                            </span>

                            <div className="min-w-0">
                              <p className="truncate text-sm font-semibold text-on-surface">
                                {staff.fullName}
                              </p>
                              <p className="truncate text-xs text-on-surface-variant">
                                {staff.jobTitle ?? "Team specialist"}
                              </p>
                            </div>
                          </div>

                          {isStaffSelected ? (
                            <span className="inline-flex shrink-0 items-center gap-1 rounded-full bg-primary px-2.5 py-0.5 text-[11px] font-semibold text-white">
                              <span
                                className="material-symbols-outlined"
                                style={{ fontSize: "13px" }}
                                aria-hidden="true"
                              >
                                check
                              </span>
                              Selected
                            </span>
                          ) : (
                            <span className="shrink-0 rounded-full border border-outline-variant px-2.5 py-0.5 text-[11px] font-medium text-on-surface-variant">
                              Select
                            </span>
                          )}
                        </div>

                        <div className="flex w-full items-center justify-between border-t border-outline-variant/50 pt-2.5 text-xs">
                          <span className="text-on-surface-variant">
                            Eligible for {currentService.service.name}
                          </span>
                          <span
                            className={
                              isStaffSelected
                                ? "font-semibold text-primary"
                                : "text-on-surface-variant"
                            }
                          >
                            {isStaffSelected ? "Active" : "Tap to choose"}
                          </span>
                        </div>
                      </button>
                    )
                  })}
                </div>
              </div>
            </div>
          )}
        </div>
      )}

      {/* Step Footer Navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/70 pt-4">
        <Button
          type="button"
          variant="outline"
          size="md"
          onClick={onBack}
          icon={
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
            >
              arrow_back
            </span>
          }
        >
          Back to Services
        </Button>

        <Button
          type="button"
          variant="primary"
          size="md"
          disabled={loading || Boolean(loadError) || hasServiceWithoutStaff}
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
          Continue to Date &amp; Time
        </Button>
      </div>
    </div>
  )
}

export default StaffSelectionStep

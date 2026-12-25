import { useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import TimeSlot from "../../components/ui/TimeSlot"
import { isApiError } from "../../lib/apiClient"
import { formatDateOnly, formatTimestampTime } from "../../lib/format"
import {
  addDaysToIsoDate,
  getLocalDateIso,
  getQuickDateChipLabels,
  type SelectedBookingService,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"
import {
  queryPublicAvailability,
  type AvailabilityResponse,
} from "./publicBookingApi"

export interface SlotSelectionStepProps {
  businessId: string
  selectedServices: readonly SelectedBookingService[]
  selectedDate: string
  selectedSlot: SelectedBookingSlot | null
  externalRefreshNonce?: number
  conflictNotice?: string | null
  onDismissConflictNotice?: () => void
  onChangeDate: (nextDate: string) => void
  onSelectSlot: (slot: SelectedBookingSlot) => void
  onBack: () => void
  onContinue: () => void
}

const QUICK_DATE_DAY_COUNT = 7

/**
 * Step 3 of the Public Booking Wizard (`OLGAXBOOK-33` / `M2-F02`).
 * Queries `POST /api/v1/public/businesses/{businessId}/availability/query`
 * and renders available sequential slots strictly in `businessTimeZoneId`.
 */
function SlotSelectionStep({
  businessId,
  selectedServices,
  selectedDate,
  selectedSlot,
  externalRefreshNonce = 0,
  conflictNotice,
  onDismissConflictNotice,
  onChangeDate,
  onSelectSlot,
  onBack,
  onContinue,
}: SlotSelectionStepProps) {
  const [availability, setAvailability] =
    useState<AvailabilityResponse | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const todayIso = useMemo(() => getLocalDateIso(0), [])
  const quickDates = useMemo(
    () =>
      Array.from({ length: QUICK_DATE_DAY_COUNT }, (_, idx) =>
        addDaysToIsoDate(todayIso, idx)
      ),
    [todayIso]
  )

  const servicesSignature = selectedServices
    .map((item) => `${item.service.id}:${item.staffMemberId ?? "any"}`)
    .join("|")

  const requestKey =
    businessId && selectedDate && servicesSignature
      ? `${businessId}:${selectedDate}:${servicesSignature}:${reloadNonce}:${externalRefreshNonce}`
      : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    queryPublicAvailability(
      businessId,
      {
        date: selectedDate,
        services: selectedServices.map((item) => ({
          serviceId: item.service.id,
          staffMemberId: item.staffMemberId,
        })),
      },
      controller.signal
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setAvailability(response)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to check availability for the selected date. Please try again."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, requestKey, selectedDate, selectedServices])

  const loading = Boolean(requestKey) && loadedKey !== requestKey
  const slots = availability?.slots ?? []
  const timeZone = availability?.businessTimeZoneId

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <h2 className="text-lg font-semibold text-on-surface">
            3. Select Date &amp; Time
          </h2>
          <p className="text-sm text-on-surface-variant">
            Pick a date to see available back-to-back appointment times.
          </p>
        </div>

        {timeZone && (
          <Badge variant="default" size="sm">
            Times in {timeZone}
          </Badge>
        )}
      </div>

      {conflictNotice && (
        <Alert
          variant="warning"
          title="Selected time slot is no longer available"
          description={conflictNotice}
          dismissible={Boolean(onDismissConflictNotice)}
          onDismiss={onDismissConflictNotice}
        />
      )}

      {/* Date Picker Controls: 7-Day Quick Strip + Custom Date Input */}
      <div className="space-y-4">
        <div
          className="grid grid-cols-4 gap-2 sm:grid-cols-7"
          role="group"
          aria-label="Quick date selection"
        >
          {quickDates.map((dateIso) => {
            const { weekday, dayNumber, monthShort } =
              getQuickDateChipLabels(dateIso)
            const isSelected = dateIso === selectedDate

            return (
              <button
                key={dateIso}
                type="button"
                aria-pressed={isSelected}
                onClick={() => onChangeDate(dateIso)}
                className={[
                  "flex flex-col items-center justify-center rounded-control border px-2 py-2 text-center transition-colors",
                  isSelected
                    ? "border-primary bg-primary text-white"
                    : "border-outline-variant bg-surface text-on-surface hover:border-primary/60 hover:bg-surface-container-low/60",
                ].join(" ")}
              >
                <span
                  className={[
                    "text-[11px] font-medium uppercase",
                    isSelected ? "text-white/85" : "text-on-surface-variant",
                  ].join(" ")}
                >
                  {weekday}
                </span>
                <span className="text-base font-semibold leading-tight">
                  {dayNumber}
                </span>
                <span
                  className={[
                    "text-[11px]",
                    isSelected ? "text-white/85" : "text-on-surface-variant",
                  ].join(" ")}
                >
                  {monthShort}
                </span>
              </button>
            )
          })}
        </div>

        <div className="max-w-xs">
          <Input
            label="Or choose another date"
            name="bookingDate"
            type="date"
            min={todayIso}
            value={selectedDate}
            onChange={(event) => {
              if (event.target.value) {
                onChangeDate(event.target.value)
              }
            }}
          />
        </div>
      </div>

      {/* Available Time Slots */}
      <div className="space-y-3 border-t border-outline-variant/60 pt-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="text-sm font-semibold text-on-surface">
            Available Times for {formatDateOnly(selectedDate)}
          </h3>
          {!loading && !loadError && slots.length > 0 && (
            <span className="text-xs text-on-surface-variant">
              {slots.length} {slots.length === 1 ? "slot" : "slots"} open
            </span>
          )}
        </div>

        {loading ? (
          <LoadingState
            variant="skeleton"
            title="Checking available times..."
            size="md"
          />
        ) : loadError ? (
          <Alert
            variant="error"
            title="Unable to check availability"
            description={loadError}
            actionLabel="Retry"
            onAction={() => setReloadNonce((n) => n + 1)}
          />
        ) : slots.length === 0 ? (
          <EmptyState
            title={`No available times on ${formatDateOnly(selectedDate)}`}
            description="The business may be closed, fully booked, or on a holiday for this date. Try selecting another day."
            actionLabel="Check Next Day"
            onAction={() => onChangeDate(addDaysToIsoDate(selectedDate, 1))}
            size="sm"
          />
        ) : (
          <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 md:grid-cols-4">
            {slots.map((slot) => {
              const effectiveTz = timeZone ?? "Asia/Colombo"
              const startLabel = formatTimestampTime(slot.startsAtUtc, {
                timeZone: effectiveTz,
              })
              const endLabel = formatTimestampTime(slot.endsAtUtc, {
                timeZone: effectiveTz,
              })
              const isSelected =
                selectedSlot?.date === selectedDate &&
                selectedSlot.slot.startsAtUtc === slot.startsAtUtc

              return (
                <TimeSlot
                  key={slot.startsAtUtc}
                  time={startLabel}
                  endTime={endLabel}
                  selected={isSelected}
                  onSelect={() =>
                    onSelectSlot({
                      date: selectedDate,
                      businessTimeZoneId: effectiveTz,
                      slot,
                    })
                  }
                />
              )
            })}
          </div>
        )}
      </div>

      {/* Step Footer Navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-4">
        <Button type="button" variant="outline" size="md" onClick={onBack}>
          Back to Choose Staff
        </Button>

        <Button
          type="button"
          variant="primary"
          size="md"
          disabled={loading || selectedSlot === null}
          onClick={onContinue}
        >
          Continue to Guest Details
        </Button>
      </div>
    </div>
  )
}

export default SlotSelectionStep

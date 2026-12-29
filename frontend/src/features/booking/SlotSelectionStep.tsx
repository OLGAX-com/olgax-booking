import { useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import EmptyState from "../../components/ui/EmptyState"
import LoadingState from "../../components/ui/LoadingState"
import { isApiError } from "../../lib/apiClient"
import { formatDateOnly, formatTimestampTime } from "../../lib/format"
import {
  addDaysToIsoDate,
  buildCalendarMonthGrid,
  formatDurationLabel,
  formatMonthYearLabel,
  getHourInTimeZone,
  getLocalDateIso,
  parseIsoDateParts,
  type SelectedBookingService,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"
import {
  queryPublicAvailability,
  type AvailabilityResponse,
  type AvailabilitySlotDto,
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

const WEEKDAY_HEADERS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"] as const

interface SlotGroup {
  key: "morning" | "afternoon" | "evening"
  label: string
  slots: AvailabilitySlotDto[]
}

/**
 * Step 3 of the Public Booking Wizard (`B04`).
 * Features a Monday-first month calendar grid, time-of-day grouped slots in `businessTimeZoneId`,
 * and a sequential multi-service segment breakdown card.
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
  const todayParts = useMemo(() => parseIsoDateParts(todayIso), [todayIso])

  const [viewedMonth, setViewedMonth] = useState(() => {
    const initial = parseIsoDateParts(selectedDate) ?? parseIsoDateParts(todayIso)
    return initial
      ? { year: initial.year, monthIndex: initial.monthIndex }
      : { year: new Date().getFullYear(), monthIndex: new Date().getMonth() }
  })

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
  const slots = useMemo(() => availability?.slots ?? [], [availability])
  const timeZone = availability?.businessTimeZoneId
  const effectiveTz = timeZone ?? "Asia/Colombo"

  const calendarCells = useMemo(
    () => buildCalendarMonthGrid(viewedMonth.year, viewedMonth.monthIndex),
    [viewedMonth.year, viewedMonth.monthIndex]
  )

  const canGoPrevMonth = useMemo(() => {
    if (!todayParts) {
      return false
    }
    return (
      viewedMonth.year > todayParts.year ||
      (viewedMonth.year === todayParts.year &&
        viewedMonth.monthIndex > todayParts.monthIndex)
    )
  }, [todayParts, viewedMonth.year, viewedMonth.monthIndex])

  const handleShiftMonth = (delta: number) => {
    setViewedMonth((current) => {
      const next = new Date(Date.UTC(current.year, current.monthIndex + delta, 1))
      return {
        year: next.getUTCFullYear(),
        monthIndex: next.getUTCMonth(),
      }
    })
  }

  const handleSelectDate = (dateIso: string) => {
    const parts = parseIsoDateParts(dateIso)
    if (
      parts &&
      (parts.year !== viewedMonth.year ||
        parts.monthIndex !== viewedMonth.monthIndex)
    ) {
      setViewedMonth({ year: parts.year, monthIndex: parts.monthIndex })
    }
    onChangeDate(dateIso)
  }

  const groupedSlots = useMemo<SlotGroup[]>(() => {
    const morning: AvailabilitySlotDto[] = []
    const afternoon: AvailabilitySlotDto[] = []
    const evening: AvailabilitySlotDto[] = []

    for (const slot of slots) {
      const hour = getHourInTimeZone(slot.startsAtUtc, effectiveTz)
      if (hour < 12) {
        morning.push(slot)
      } else if (hour < 17) {
        afternoon.push(slot)
      } else {
        evening.push(slot)
      }
    }

    const groups: SlotGroup[] = []
    if (morning.length > 0) {
      groups.push({ key: "morning", label: "Morning", slots: morning })
    }
    if (afternoon.length > 0) {
      groups.push({ key: "afternoon", label: "Afternoon", slots: afternoon })
    }
    if (evening.length > 0) {
      groups.push({ key: "evening", label: "Evening", slots: evening })
    }
    return groups
  }, [slots, effectiveTz])

  const orderedSelectedSegments = useMemo(() => {
    if (!selectedSlot) {
      return []
    }
    return [...selectedSlot.slot.serviceSegments].sort(
      (a, b) => a.sequenceOrder - b.sequenceOrder
    )
  }, [selectedSlot])

  const serviceById = useMemo(() => {
    const map = new Map<string, SelectedBookingService>()
    for (const item of selectedServices) {
      map.set(item.service.id, item)
    }
    return map
  }, [selectedServices])

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-2">
          <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "14px" }}
              aria-hidden="true"
            >
              calendar_month
            </span>
            Step 3 of 5 • Schedule Appointment
          </span>
          <h2 className="text-2xl font-semibold tracking-tight text-on-surface">
            Choose a date &amp; time
          </h2>
          <p className="text-sm text-on-surface-variant">
            Pick a convenient day and back-to-back appointment start time.
          </p>
        </div>

        {timeZone && (
          <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-1 text-xs font-semibold text-primary">
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "14px" }}
              aria-hidden="true"
            >
              public
            </span>
            {timeZone}
          </span>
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

      {/* Side-by-Side Calendar & Time Slots */}
      <div className="grid grid-cols-1 gap-5 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)]">
        {/* Left: Interactive Month Calendar Grid */}
        <div className="flex flex-col justify-between rounded-card border border-outline-variant/80 bg-surface p-4">
          <div className="space-y-4">
            <div className="flex items-center justify-between gap-2">
              <div className="min-w-0">
                <h3 className="text-sm font-semibold text-on-surface">
                  {formatMonthYearLabel(
                    viewedMonth.year,
                    viewedMonth.monthIndex
                  )}
                </h3>
                <p className="truncate text-xs text-on-surface-variant">
                  {timeZone ? `Timezone: ${timeZone}` : "Business local time"}
                </p>
              </div>

              <div className="flex shrink-0 items-center gap-1">
                <button
                  type="button"
                  disabled={!canGoPrevMonth}
                  onClick={() => handleShiftMonth(-1)}
                  aria-label="Previous month"
                  className="flex size-8 items-center justify-center rounded-control border border-outline-variant/80 bg-surface text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "18px" }}
                    aria-hidden="true"
                  >
                    chevron_left
                  </span>
                </button>
                <button
                  type="button"
                  onClick={() => handleShiftMonth(1)}
                  aria-label="Next month"
                  className="flex size-8 items-center justify-center rounded-control border border-outline-variant/80 bg-surface text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
                >
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "18px" }}
                    aria-hidden="true"
                  >
                    chevron_right
                  </span>
                </button>
              </div>
            </div>

            <div className="grid grid-cols-7 gap-1 text-center">
              {WEEKDAY_HEADERS.map((label) => (
                <div
                  key={label}
                  className="py-1 text-[11px] font-semibold uppercase tracking-wide text-on-surface-variant"
                >
                  {label}
                </div>
              ))}

              {calendarCells.map((cell) => {
                const isPast = cell.dateIso < todayIso
                const isSelected = cell.dateIso === selectedDate
                const isToday = cell.dateIso === todayIso

                return (
                  <button
                    key={cell.dateIso}
                    type="button"
                    disabled={isPast}
                    aria-label={formatDateOnly(cell.dateIso)}
                    aria-pressed={isSelected}
                    onClick={() => handleSelectDate(cell.dateIso)}
                    className={[
                      "flex h-9 items-center justify-center rounded-control text-sm tabular-nums transition-all focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-1",
                      isSelected
                        ? "bg-primary font-semibold text-white shadow-[var(--shadow-card)]"
                        : isPast
                          ? "cursor-not-allowed text-on-surface-variant/40"
                          : isToday
                            ? "border border-primary-border bg-primary-soft/55 font-semibold text-primary hover:bg-primary-soft"
                            : cell.inCurrentMonth
                              ? "font-medium text-on-surface hover:bg-surface-container-low"
                              : "text-on-surface-variant/65 hover:bg-surface-container-low",
                    ].join(" ")}
                  >
                    {cell.dayNumber}
                  </button>
                )
              })}
            </div>
          </div>

          <div className="mt-4 flex flex-wrap items-center gap-4 border-t border-outline-variant/60 pt-3 text-[11px] text-on-surface-variant">
            <span className="inline-flex items-center gap-1.5">
              <span
                className="size-2.5 rounded-full bg-primary"
                aria-hidden="true"
              />
              Selected
            </span>
            <span className="inline-flex items-center gap-1.5">
              <span
                className="size-2.5 rounded-full border border-primary-border bg-primary-soft"
                aria-hidden="true"
              />
              Today
            </span>
            <span className="inline-flex items-center gap-1.5">
              <span
                className="size-2.5 rounded-full bg-surface-container"
                aria-hidden="true"
              />
              Past
            </span>
          </div>
        </div>

        {/* Right: Available Time Slots Grouped by Time of Day */}
        <div className="rounded-card border border-outline-variant/80 bg-surface p-4">
          <div className="flex flex-wrap items-center justify-between gap-2 pb-3">
            <div>
              <h3 className="text-sm font-semibold text-on-surface">
                Available times
              </h3>
              <p className="text-xs text-on-surface-variant">
                {formatDateOnly(selectedDate)}
              </p>
            </div>
            {!loading && !loadError && slots.length > 0 && (
              <span className="rounded-full bg-surface-container-low px-2.5 py-0.5 text-xs font-medium text-on-surface-variant">
                {slots.length} {slots.length === 1 ? "slot" : "slots"} open
              </span>
            )}
          </div>

          {loading ? (
            <LoadingState
              variant="skeleton"
              title="Checking available times..."
              size="md"
              lines={4}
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
              description="The business may be closed, fully booked, or on a holiday for this date. Try another day or choose Any Available staff."
              actionLabel="Check Next Day"
              onAction={() =>
                handleSelectDate(addDaysToIsoDate(selectedDate, 1))
              }
              size="sm"
            />
          ) : (
            <div className="space-y-4">
              {groupedSlots.map((group) => (
                <div key={group.key} className="space-y-2">
                  <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                    {group.label}
                  </p>
                  <div className="grid grid-cols-2 gap-2">
                    {group.slots.map((slot) => {
                      const startLabel = formatTimestampTime(slot.startsAtUtc, {
                        timeZone: effectiveTz,
                      })
                      const isSelected =
                        selectedSlot?.date === selectedDate &&
                        selectedSlot.slot.startsAtUtc === slot.startsAtUtc

                      return (
                        <button
                          key={slot.startsAtUtc}
                          type="button"
                          aria-pressed={isSelected}
                          onClick={() =>
                            onSelectSlot({
                              date: selectedDate,
                              businessTimeZoneId: effectiveTz,
                              slot,
                            })
                          }
                          className={[
                            "flex items-center justify-center gap-1.5 rounded-control border px-3 py-2.5 text-sm font-semibold tabular-nums transition-all duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-1",
                            isSelected
                              ? "border-primary bg-primary text-white shadow-[var(--shadow-card)]"
                              : "border-outline-variant/80 bg-surface text-on-surface hover:border-primary-border hover:bg-primary-soft/35 hover:text-primary",
                          ].join(" ")}
                        >
                          {isSelected && (
                            <span
                              className="material-symbols-outlined"
                              style={{ fontSize: "15px" }}
                              aria-hidden="true"
                            >
                              check
                            </span>
                          )}
                          <span>{startLabel}</span>
                        </button>
                      )
                    })}
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      </div>

      {/* Sequential Multi-Service Segments Card */}
      {selectedSlot && orderedSelectedSegments.length > 0 && (
        <div className="rounded-card border border-primary-border bg-primary-soft/30 p-4">
          <div className="flex flex-wrap items-center justify-between gap-2 pb-3">
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">
              Sequential Service Segments (
              {formatTimestampTime(selectedSlot.slot.startsAtUtc, {
                timeZone: selectedSlot.businessTimeZoneId,
              })}{" "}
              –{" "}
              {formatTimestampTime(selectedSlot.slot.endsAtUtc, {
                timeZone: selectedSlot.businessTimeZoneId,
              })}
              )
            </p>
            {availability?.totalDurationMinutes !== undefined && (
              <span className="rounded-full bg-surface px-2.5 py-0.5 text-xs font-semibold text-primary">
                {formatDurationLabel(availability.totalDurationMinutes)} total
              </span>
            )}
          </div>

          <ol className="space-y-2">
            {orderedSelectedSegments.map((segment) => {
              const matchedService = serviceById.get(segment.serviceId)
              const segStart = formatTimestampTime(segment.startsAtUtc, {
                timeZone: selectedSlot.businessTimeZoneId,
              })
              const segEnd = formatTimestampTime(segment.endsAtUtc, {
                timeZone: selectedSlot.businessTimeZoneId,
              })

              return (
                <li
                  key={`${segment.sequenceOrder}-${segment.serviceId}`}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-outline-variant/60 bg-surface px-3.5 py-2.5"
                >
                  <div className="min-w-0">
                    <p className="text-sm font-semibold text-on-surface">
                      Segment {segment.sequenceOrder}:{" "}
                      {matchedService?.service.name ?? "Service"}
                    </p>
                    <p className="text-xs text-on-surface-variant">
                      {matchedService?.staffMemberName ??
                        "Any available specialist (assigned on confirmation)"}
                    </p>
                  </div>
                  <span className="shrink-0 text-xs font-semibold text-primary tabular-nums">
                    {segStart} – {segEnd}
                  </span>
                </li>
              )
            })}
          </ol>
        </div>
      )}

      {/* Real-Time Availability Notice */}
      <div className="flex items-start gap-3 rounded-card border border-outline-variant/60 bg-surface-container-low/70 p-3.5">
        <span
          className="material-symbols-outlined mt-0.5 shrink-0 text-primary"
          style={{ fontSize: "18px" }}
          aria-hidden="true"
        >
          lock_clock
        </span>
        <p className="text-xs leading-relaxed text-on-surface-variant">
          <strong className="font-semibold text-on-surface">
            Real-Time Availability Check:
          </strong>{" "}
          Slots are not temporarily held before confirmation. Availability across
          all sequential service segments is re-validated transactionally when
          you confirm.
        </p>
      </div>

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
          Back to Staff Selection
        </Button>

        <Button
          type="button"
          variant="primary"
          size="md"
          disabled={loading || selectedSlot === null}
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
          Continue to Your Details
        </Button>
      </div>
    </div>
  )
}

export default SlotSelectionStep

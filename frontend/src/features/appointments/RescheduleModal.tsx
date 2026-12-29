import { useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Modal from "../../components/ui/Modal"
import Textarea from "../../components/ui/Textarea"
import TimeSlot from "../../components/ui/TimeSlot"
import { isApiError } from "../../lib/apiClient"
import { formatTimestampDate, formatTimestampTime } from "../../lib/format"
import type { AvailabilitySlotDto } from "../booking/publicBookingApi"
import {
  queryInternalAvailability,
  rescheduleAppointment,
  type AppointmentDetail,
} from "./appointmentsApi"

const MAX_REASON_LENGTH = 1000

interface QuickDayOption {
  dateKey: string
  weekdayShort: string
  dayNumber: string
  monthShort: string
}

function toLocalDateKey(date: Date, timeZone: string): string {
  try {
    return new Intl.DateTimeFormat("en-CA", {
      timeZone,
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
    }).format(date)
  } catch {
    return date.toISOString().slice(0, 10)
  }
}

function buildQuickDays(startDateKey: string, count = 7): QuickDayOption[] {
  const [year, month, day] = startDateKey.split("-").map(Number)
  if (!year || !month || !day) {
    return []
  }

  const weekdayFormatter = new Intl.DateTimeFormat(undefined, {
    weekday: "short",
    timeZone: "UTC",
  })
  const monthFormatter = new Intl.DateTimeFormat(undefined, {
    month: "short",
    timeZone: "UTC",
  })

  const days: QuickDayOption[] = []
  for (let offset = 0; offset < count; offset++) {
    const cursor = new Date(Date.UTC(year, month - 1, day + offset, 12, 0, 0))
    const dateKey = cursor.toISOString().slice(0, 10)
    days.push({
      dateKey,
      weekdayShort: weekdayFormatter.format(cursor),
      dayNumber: String(cursor.getUTCDate()),
      monthShort: monthFormatter.format(cursor),
    })
  }

  return days
}

export interface RescheduleModalProps {
  isOpen: boolean
  businessId: string
  appointment: AppointmentDetail
  onClose: () => void
  onRescheduled: (updated: AppointmentDetail) => void
}

/**
 * Reschedule modal for `Pending` and `Confirmed` appointments (`M2-F08` / `OLGAXBOOK-43`).
 * Uses authenticated internal availability with `excludeAppointmentId` so overlapping
 * self-owned slots remain selectable, and cleanly handles `409 Conflict` with slot refresh.
 */
function RescheduleModal({
  isOpen,
  businessId,
  appointment,
  onClose,
  onRescheduled,
}: RescheduleModalProps) {
  const timeZone = appointment.businessTimeZoneId || "UTC"
  const orderedSegments = useMemo(
    () =>
      [...appointment.services].sort(
        (a, b) => a.sequenceOrder - b.sequenceOrder,
      ),
    [appointment.services],
  )

  const todayDateKey = useMemo(
    () => toLocalDateKey(new Date(), timeZone),
    [timeZone],
  )
  const currentApptDateKey = useMemo(
    () => toLocalDateKey(new Date(appointment.startsAtUtc), timeZone),
    [appointment.startsAtUtc, timeZone],
  )
  const initialDate =
    currentApptDateKey >= todayDateKey ? currentApptDateKey : todayDateKey

  const quickDays = useMemo(
    () => buildQuickDays(todayDateKey, 7),
    [todayDateKey],
  )

  const [selectedDate, setSelectedDate] = useState(initialDate)
  const [slots, setSlots] = useState<AvailabilitySlotDto[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [slotsError, setSlotsError] = useState<string | null>(null)
  const [slotsReloadNonce, setSlotsReloadNonce] = useState(0)

  const [selectedSlot, setSelectedSlot] = useState<AvailabilitySlotDto | null>(
    null,
  )
  const [reason, setReason] = useState("")
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [isConflictError, setIsConflictError] = useState(false)
  const [isSubmitting, setIsSubmitting] = useState(false)

  const requestKey =
    isOpen && businessId && selectedDate
      ? `${businessId}:${appointment.id}:${selectedDate}:${slotsReloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey || !businessId || !selectedDate) {
      return
    }

    const controller = new AbortController()

    queryInternalAvailability(
      businessId,
      {
        date: selectedDate,
        services: orderedSegments.map((seg) => ({
          serviceId: seg.serviceId,
          staffMemberId: seg.staffMemberId,
        })),
        excludeAppointmentId: appointment.id,
      },
      controller.signal,
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }
        setSlots(response.slots)
        setSlotsError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        setSlots([])
        setSlotsError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to load available time slots.",
        )
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [appointment.id, businessId, orderedSegments, requestKey, selectedDate])

  const loadingSlots = Boolean(requestKey) && loadedKey !== requestKey

  const handleDateChange = (nextDate: string) => {
    if (!nextDate) {
      return
    }
    setSelectedDate(nextDate)
    setSelectedSlot(null)
    setSubmitError(null)
    setIsConflictError(false)
  }

  const handleRefreshSlots = () => {
    setSelectedSlot(null)
    setSubmitError(null)
    setIsConflictError(false)
    setSlotsReloadNonce((nonce) => nonce + 1)
  }

  const handleClose = () => {
    if (isSubmitting) {
      return
    }
    onClose()
  }

  const isSameAsCurrentStart =
    selectedSlot !== null &&
    new Date(selectedSlot.startsAtUtc).getTime() ===
      new Date(appointment.startsAtUtc).getTime()

  const handleSubmit = async () => {
    if (!selectedSlot || isSameAsCurrentStart || isSubmitting) {
      return
    }

    setSubmitError(null)
    setIsConflictError(false)
    setIsSubmitting(true)

    try {
      const updated = await rescheduleAppointment(businessId, appointment.id, {
        startsAtUtc: selectedSlot.startsAtUtc,
        reason: reason.trim() || null,
      })
      onRescheduled(updated)
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Unable to reschedule this appointment."

      if (isApiError(error) && error.status === 409) {
        setIsConflictError(true)
        setSubmitError(message)
        setSelectedSlot(null)
        setSlotsReloadNonce((nonce) => nonce + 1)
      } else {
        setIsConflictError(false)
        setSubmitError(message)
      }
    } finally {
      setIsSubmitting(false)
    }
  }

  const currentDateLabel = formatTimestampDate(appointment.startsAtUtc, {
    timeZone,
  })
  const currentStartLabel = formatTimestampTime(appointment.startsAtUtc, {
    timeZone,
  })
  const currentEndLabel = formatTimestampTime(appointment.endsAtUtc, {
    timeZone,
  })

  return (
    <Modal
      isOpen={isOpen}
      onClose={handleClose}
      title="Reschedule Appointment"
      size="lg"
      closeOnBackdropClick={!isSubmitting}
      closeOnEscape={!isSubmitting}
      showCloseButton={!isSubmitting}
      footer={
        <>
          <Button
            type="button"
            variant="outline"
            onClick={handleClose}
            disabled={isSubmitting}
          >
            Cancel
          </Button>
          <Button
            type="button"
            variant="primary"
            loading={isSubmitting}
            disabled={
              !selectedSlot ||
              isSameAsCurrentStart ||
              loadingSlots ||
              isSubmitting
            }
            onClick={() => void handleSubmit()}
          >
            Confirm Reschedule
          </Button>
        </>
      }
    >
      <div className="space-y-5">
        {/* Current Appointment Summary */}
        <div className="rounded-card border border-outline-variant bg-surface-container-low/60 p-4">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <p className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                Current Schedule ({timeZone})
              </p>
              <p className="mt-1 text-sm font-semibold text-on-surface">
                {currentDateLabel} · {currentStartLabel} – {currentEndLabel}
              </p>
            </div>
            <Badge variant="default" size="sm">
              {orderedSegments.length} service
              {orderedSegments.length === 1 ? "" : "s"}
            </Badge>
          </div>
          <ul className="mt-3 space-y-1 text-xs text-on-surface-variant">
            {orderedSegments.map((seg) => (
              <li
                key={`${seg.sequenceOrder}-${seg.serviceId}`}
                className="flex flex-wrap items-center justify-between gap-2"
              >
                <span className="font-medium text-on-surface">
                  {seg.serviceName} ({seg.durationMinutes} min)
                </span>
                <span>{seg.staffName}</span>
              </li>
            ))}
          </ul>
        </div>

        {/* Conflict / Submit Alert */}
        {submitError && (
          <Alert
            variant={isConflictError ? "warning" : "error"}
            title={
              isConflictError
                ? "Time slot no longer available"
                : "Unable to reschedule appointment"
            }
            description={submitError}
            actionLabel={isConflictError ? "Refresh Slots" : undefined}
            onAction={isConflictError ? handleRefreshSlots : undefined}
          />
        )}

        {/* Date Selector */}
        <div className="space-y-3">
          <div className="flex flex-wrap items-end justify-between gap-3">
            <div>
              <h3 className="text-sm font-semibold text-on-surface">
                Select New Date
              </h3>
              <p className="text-xs text-on-surface-variant">
                Availability excludes this appointment&apos;s current booking so
                overlapping times stay selectable.
              </p>
            </div>
            <div className="w-full sm:w-48">
              <Input
                name="rescheduleDate"
                type="date"
                label="Date"
                min={todayDateKey}
                value={selectedDate}
                disabled={isSubmitting}
                onChange={(event) => handleDateChange(event.target.value)}
              />
            </div>
          </div>

          <div
            className="grid grid-cols-4 gap-2 sm:grid-cols-7"
            role="group"
            aria-label="Quick date selection"
          >
            {quickDays.map((day) => {
              const isActive = day.dateKey === selectedDate
              return (
                <button
                  key={day.dateKey}
                  type="button"
                  disabled={isSubmitting}
                  onClick={() => handleDateChange(day.dateKey)}
                  className={[
                    "flex flex-col items-center rounded-control border px-2 py-2 text-center transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50",
                    isActive
                      ? "border-primary bg-primary text-white"
                      : "border-outline-variant bg-surface text-on-surface hover:border-primary hover:bg-surface-container-low/60",
                  ].join(" ")}
                >
                  <span className="text-[11px] font-medium opacity-80">
                    {day.weekdayShort}
                  </span>
                  <span className="text-sm font-semibold tabular-nums">
                    {day.dayNumber}
                  </span>
                  <span className="text-[10px] opacity-75">
                    {day.monthShort}
                  </span>
                </button>
              )
            })}
          </div>
        </div>

        {/* Time Slots */}
        <div className="space-y-2.5">
          <div className="flex items-center justify-between gap-2">
            <h3 className="text-sm font-semibold text-on-surface">
              Available Time Slots
            </h3>
            <Button
              type="button"
              variant="outline"
              size="sm"
              disabled={loadingSlots || isSubmitting}
              onClick={handleRefreshSlots}
            >
              Refresh Slots
            </Button>
          </div>

          {loadingSlots ? (
            <LoadingState
              variant="skeleton"
              title="Checking available times..."
              size="sm"
            />
          ) : slotsError ? (
            <Alert
              variant="error"
              title="Unable to load available times"
              description={slotsError}
              actionLabel="Retry"
              onAction={handleRefreshSlots}
            />
          ) : slots.length === 0 ? (
            <EmptyState
              title="No available times on this date"
              description="Try another date to find an open slot for the assigned staff."
            />
          ) : (
            <div className="grid max-h-60 grid-cols-2 gap-2 overflow-y-auto pr-1 sm:grid-cols-3 md:grid-cols-4">
              {slots.map((slot) => {
                const isSelected = selectedSlot?.startsAtUtc === slot.startsAtUtc
                const isCurrent =
                  new Date(slot.startsAtUtc).getTime() ===
                  new Date(appointment.startsAtUtc).getTime()
                const startLabel = formatTimestampTime(slot.startsAtUtc, {
                  timeZone,
                })
                const endLabel = formatTimestampTime(slot.endsAtUtc, {
                  timeZone,
                })

                return (
                  <TimeSlot
                    key={slot.startsAtUtc}
                    time={isCurrent ? `${startLabel} (Current)` : startLabel}
                    endTime={endLabel}
                    selected={isSelected}
                    disabled={isSubmitting}
                    onSelect={() => {
                      setSelectedSlot(slot)
                      setSubmitError(null)
                      setIsConflictError(false)
                    }}
                  />
                )
              })}
            </div>
          )}
        </div>

        {/* Optional Reason */}
        <Textarea
          name="rescheduleReason"
          label="Reschedule Reason (optional)"
          rows={3}
          maxLength={MAX_REASON_LENGTH}
          value={reason}
          disabled={isSubmitting}
          onChange={(event) => setReason(event.target.value)}
          placeholder="Optional note for audit history (e.g., customer called to move later)..."
          helperText={`${reason.length}/${MAX_REASON_LENGTH} characters`}
        />
      </div>
    </Modal>
  )
}

export default RescheduleModal

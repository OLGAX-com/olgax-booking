import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Divider from "../../components/ui/Divider"
import { formatDateOnly, formatMoney, formatTimestampTime } from "../../lib/format"
import type { GuestDetailsFormValues } from "./GuestCheckoutStep"
import {
  formatDurationLabel,
  type SelectedBookingService,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"

export interface BookingReviewStepProps {
  selectedServices: readonly SelectedBookingService[]
  selectedSlot: SelectedBookingSlot
  guestDetails: GuestDetailsFormValues
  totalDurationMinutes: number
  totalAmount: number
  currency: string
  submitError: string | null
  isSubmitting: boolean
  onEditServices: () => void
  onEditStaff: () => void
  onEditSlot: () => void
  onEditDetails: () => void
  onBack: () => void
  onConfirm: () => void
}

/**
 * Step 5 of the Public Booking Wizard (`B06`): final review screen before submitting
 * `POST /api/v1/public/businesses/{businessId}/appointments`.
 */
function BookingReviewStep({
  selectedServices,
  selectedSlot,
  guestDetails,
  totalDurationMinutes,
  totalAmount,
  currency,
  submitError,
  isSubmitting,
  onEditServices,
  onEditStaff,
  onEditSlot,
  onEditDetails,
  onBack,
  onConfirm,
}: BookingReviewStepProps) {
  const dateLabel = formatDateOnly(selectedSlot.date)
  const startTimeLabel = formatTimestampTime(selectedSlot.slot.startsAtUtc, {
    timeZone: selectedSlot.businessTimeZoneId,
  })
  const endTimeLabel = formatTimestampTime(selectedSlot.slot.endsAtUtc, {
    timeZone: selectedSlot.businessTimeZoneId,
  })

  const orderedSegments = [...selectedSlot.slot.serviceSegments].sort(
    (a, b) => a.sequenceOrder - b.sequenceOrder
  )

  return (
    <div className="space-y-6">
      <div className="space-y-2">
        <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "14px" }}
            aria-hidden="true"
          >
            fact_check
          </span>
          Step 5 of 5 • Final Review
        </span>
        <h2 className="text-2xl font-semibold tracking-tight text-on-surface">
          Review your booking
        </h2>
        <p className="text-sm text-on-surface-variant">
          Please verify your appointment details before confirming. Your
          appointment is not confirmed until you click Confirm Booking.
        </p>
      </div>

      {submitError && (
        <Alert
          variant="error"
          title="Unable to confirm booking"
          description={submitError}
        />
      )}

      {/* Appointment Details Card */}
      <div className="rounded-card border border-outline-variant/80 bg-surface p-5">
        <div className="flex flex-wrap items-center justify-between gap-2 pb-4">
          <h3 className="flex items-center gap-2 text-base font-semibold text-on-surface">
            <span
              className="material-symbols-outlined text-primary"
              style={{ fontSize: "20px" }}
              aria-hidden="true"
            >
              calendar_month
            </span>
            Appointment Details
          </h3>
          <button
            type="button"
            disabled={isSubmitting}
            onClick={onEditServices}
            className="rounded text-xs font-semibold text-primary transition-colors hover:text-primary-container focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50"
          >
            Change Services
          </button>
        </div>

        <div className="space-y-4">
          {/* Services & Segment Times */}
          <div className="flex items-start gap-3">
            <span
              className="flex size-9 shrink-0 items-center justify-center rounded-control bg-primary-soft text-primary"
              aria-hidden="true"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                spa
              </span>
            </span>
            <div className="min-w-0 flex-1 space-y-2">
              {selectedServices.map((item, idx) => {
                const segment = orderedSegments[idx]
                const segTime = segment
                  ? `${formatTimestampTime(segment.startsAtUtc, {
                      timeZone: selectedSlot.businessTimeZoneId,
                    })} – ${formatTimestampTime(segment.endsAtUtc, {
                      timeZone: selectedSlot.businessTimeZoneId,
                    })}`
                  : null

                return (
                  <div
                    key={`${item.service.id}-${idx}`}
                    className="flex flex-wrap items-baseline justify-between gap-2"
                  >
                    <div className="min-w-0">
                      <p className="text-sm font-semibold text-on-surface">
                        {idx + 1}. {item.service.name}
                      </p>
                      <p className="text-xs text-on-surface-variant">
                        {formatDurationLabel(item.service.durationMinutes)}
                        {segTime && ` • ${segTime}`}
                      </p>
                    </div>
                    <p className="text-sm font-semibold text-on-surface tabular-nums">
                      {formatMoney(item.service.price)}
                    </p>
                  </div>
                )
              })}
              <div className="flex flex-wrap items-center gap-2 pt-0.5">
                <span className="inline-flex items-center rounded-full bg-primary-soft px-2.5 py-0.5 text-xs font-medium text-primary">
                  {formatDurationLabel(totalDurationMinutes)} total
                  {selectedServices.length > 1 &&
                    ` (${selectedServices.length} sequential services)`}
                </span>
                <span className="text-xs font-semibold text-primary tabular-nums">
                  {formatMoney({ amount: totalAmount, currency })}
                </span>
              </div>
            </div>
          </div>

          <Divider />

          {/* Staff Row */}
          <div className="flex items-start justify-between gap-3">
            <div className="flex min-w-0 items-start gap-3">
              <span
                className="flex size-9 shrink-0 items-center justify-center rounded-control bg-surface-container-low text-on-surface-variant"
                aria-hidden="true"
              >
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "18px" }}
                >
                  badge
                </span>
              </span>
              <div className="min-w-0">
                <p className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                  Staff Preferences
                </p>
                <ul className="mt-1 space-y-0.5 text-sm text-on-surface">
                  {selectedServices.map((item, idx) => (
                    <li key={`${item.service.id}-staff-${idx}`}>
                      <span className="font-medium">
                        {item.staffMemberName ?? "Any available professional"}
                      </span>
                      {selectedServices.length > 1 && (
                        <span className="text-xs text-on-surface-variant">
                          {" "}
                          — {item.service.name}
                        </span>
                      )}
                    </li>
                  ))}
                </ul>
              </div>
            </div>
            <button
              type="button"
              disabled={isSubmitting}
              onClick={onEditStaff}
              className="shrink-0 rounded text-xs font-semibold text-primary transition-colors hover:text-primary-container focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50"
            >
              Change Staff
            </button>
          </div>

          <Divider />

          {/* Date & Time Row */}
          <div className="flex items-start justify-between gap-3">
            <div className="flex min-w-0 items-start gap-3">
              <span
                className="flex size-9 shrink-0 items-center justify-center rounded-control bg-surface-container-low text-on-surface-variant"
                aria-hidden="true"
              >
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "18px" }}
                >
                  schedule
                </span>
              </span>
              <div className="min-w-0">
                <p className="text-sm font-semibold text-on-surface">
                  {dateLabel}
                </p>
                <p className="text-sm text-on-surface-variant tabular-nums">
                  {startTimeLabel} – {endTimeLabel} (
                  {formatDurationLabel(totalDurationMinutes)})
                </p>
                <p className="mt-0.5 text-xs text-on-surface-variant">
                  Timezone: {selectedSlot.businessTimeZoneId}
                </p>
              </div>
            </div>
            <button
              type="button"
              disabled={isSubmitting}
              onClick={onEditSlot}
              className="shrink-0 rounded text-xs font-semibold text-primary transition-colors hover:text-primary-container focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50"
            >
              Change Time
            </button>
          </div>
        </div>
      </div>

      {/* Customer Information Card */}
      <div className="rounded-card border border-outline-variant/80 bg-surface p-5">
        <div className="flex flex-wrap items-center justify-between gap-2 pb-4">
          <h3 className="flex items-center gap-2 text-base font-semibold text-on-surface">
            <span
              className="material-symbols-outlined text-primary"
              style={{ fontSize: "20px" }}
              aria-hidden="true"
            >
              person
            </span>
            Customer Information
          </h3>
          <button
            type="button"
            disabled={isSubmitting}
            onClick={onEditDetails}
            className="rounded text-xs font-semibold text-primary transition-colors hover:text-primary-container focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50"
          >
            Edit Details
          </button>
        </div>

        <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div className="space-y-0.5 rounded-control bg-surface-container-low/55 p-3">
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Full Name
            </dt>
            <dd className="text-sm font-semibold text-on-surface break-words">
              {guestDetails.fullName.trim()}
            </dd>
          </div>

          <div className="space-y-0.5 rounded-control bg-surface-container-low/55 p-3">
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Email Address
            </dt>
            <dd className="text-sm font-semibold text-on-surface break-words">
              {guestDetails.email.trim()}
            </dd>
          </div>

          <div className="space-y-0.5 rounded-control bg-surface-container-low/55 p-3">
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Phone Number
            </dt>
            <dd className="text-sm font-medium text-on-surface break-words">
              {guestDetails.phone.trim() || "Not provided"}
            </dd>
          </div>

          <div className="space-y-0.5 rounded-control bg-surface-container-low/55 p-3">
            <dt className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Additional Notes
            </dt>
            <dd className="text-sm text-on-surface-variant break-words">
              {guestDetails.customerNotes.trim() || "None"}
            </dd>
          </div>
        </dl>
      </div>

      {/* Before You Confirm Info Card */}
      <div className="rounded-card border border-outline-variant/80 bg-surface-container-low/45 p-4">
        <h3 className="text-sm font-semibold text-on-surface">
          Before You Confirm
        </h3>
        <ul className="mt-2.5 space-y-2 text-xs leading-relaxed text-on-surface-variant">
          <li className="flex items-start gap-2">
            <span
              className="material-symbols-outlined mt-0.5 shrink-0 text-primary"
              style={{ fontSize: "16px" }}
              aria-hidden="true"
            >
              payments
            </span>
            <span>
              <strong className="font-medium text-on-surface">
                Pay at appointment:
              </strong>{" "}
              No online payment is charged when submitting this booking.
            </span>
          </li>
          <li className="flex items-start gap-2">
            <span
              className="material-symbols-outlined mt-0.5 shrink-0 text-primary"
              style={{ fontSize: "16px" }}
              aria-hidden="true"
            >
              mail
            </span>
            <span>
              <strong className="font-medium text-on-surface">
                Confirmation email:
              </strong>{" "}
              Sent to {guestDetails.email.trim()} once confirmed.
            </span>
          </li>
          <li className="flex items-start gap-2">
            <span
              className="material-symbols-outlined mt-0.5 shrink-0 text-primary"
              style={{ fontSize: "16px" }}
              aria-hidden="true"
            >
              verified_user
            </span>
            <span>
              <strong className="font-medium text-on-surface">
                Real-time availability check:
              </strong>{" "}
              Your sequential slot is verified transactionally on submission to
              prevent double-booking.
            </span>
          </li>
        </ul>
      </div>

      {/* Step Footer Navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/70 pt-4">
        <Button
          type="button"
          variant="outline"
          size="md"
          disabled={isSubmitting}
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
          Back to Your Details
        </Button>

        <Button
          type="button"
          variant="primary"
          size="md"
          loading={isSubmitting}
          disabled={isSubmitting}
          onClick={onConfirm}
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
          {isSubmitting ? "Confirming..." : "Confirm Booking"}
        </Button>
      </div>
    </div>
  )
}

export default BookingReviewStep

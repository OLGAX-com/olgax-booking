import Button from "../../components/ui/Button"
import Modal from "../../components/ui/Modal"
import { formatDateOnly, formatMoney, formatTimestampTime } from "../../lib/format"
import type { GuestDetailsFormValues } from "./GuestCheckoutStep"
import {
  formatDurationLabel,
  type SelectedBookingService,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"

export interface BookingConflictModalProps {
  isOpen: boolean
  conflictMessage: string | null
  selectedSlot: SelectedBookingSlot | null
  selectedServices: readonly SelectedBookingService[]
  guestDetails: GuestDetailsFormValues
  totalAmount: number
  currency: string
  onRefreshSlots: () => void
  onChooseAnotherTime: () => void
}

/**
 * 409 Conflict modal (`B06a`) displayed when a chosen slot is booked by another guest
 * right before confirmation completes. Reassures the user that all selections and guest
 * contact details remain preserved.
 */
function BookingConflictModal({
  isOpen,
  conflictMessage,
  selectedSlot,
  selectedServices,
  guestDetails,
  totalAmount,
  currency,
  onRefreshSlots,
  onChooseAnotherTime,
}: BookingConflictModalProps) {
  const slotWindowLabel = selectedSlot
    ? `${formatDateOnly(selectedSlot.date)} • ${formatTimestampTime(
        selectedSlot.slot.startsAtUtc,
        { timeZone: selectedSlot.businessTimeZoneId }
      )} – ${formatTimestampTime(selectedSlot.slot.endsAtUtc, {
        timeZone: selectedSlot.businessTimeZoneId,
      })}`
    : null

  const servicesSummary = selectedServices
    .map(
      (item) =>
        `${item.service.name} (${formatDurationLabel(item.service.durationMinutes)})`
    )
    .join(" + ")

  return (
    <Modal
      isOpen={isOpen}
      onClose={onChooseAnotherTime}
      ariaLabel="Selected time is no longer available"
      size="sm"
      className="max-w-lg"
      showCloseButton={false}
    >
      <div className="space-y-5 py-1">
        {/* Conflict Status Pill */}
        <span className="inline-flex items-center gap-1.5 rounded-full border border-error/30 bg-error-soft px-3 py-1 text-xs font-semibold text-error">
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "15px" }}
            aria-hidden="true"
          >
            error
          </span>
          409 Conflict • Slot No Longer Available
        </span>

        {/* Heading & Explanation */}
        <div className="space-y-2">
          <h2 className="text-xl font-semibold tracking-tight text-on-surface">
            Selected time is no longer available
          </h2>
          <p className="text-sm leading-relaxed text-on-surface-variant">
            {conflictMessage ||
              (slotWindowLabel
                ? `Another booking reserved ${slotWindowLabel} just before your confirmation completed. Your appointment was not created.`
                : "Another booking reserved one of your sequential segments just before confirmation completed. Your appointment was not created.")}
          </p>
        </div>

        {/* Preserved Details Summary */}
        <div className="space-y-2 rounded-card border border-outline-variant/60 bg-surface-container-low/80 p-4">
          <p className="text-[11px] font-semibold uppercase tracking-wider text-primary">
            Preserved Selections &amp; Guest Details
          </p>
          <ul className="space-y-1.5 text-sm text-on-surface">
            <li className="flex items-start gap-2">
              <span
                className="material-symbols-outlined mt-0.5 shrink-0 text-primary"
                style={{ fontSize: "16px" }}
                aria-hidden="true"
              >
                check_circle
              </span>
              <span className="min-w-0 break-words">
                <span className="font-medium">Services:</span> {servicesSummary}
                {selectedServices.length > 0 && (
                  <> • {formatMoney({ amount: totalAmount, currency })}</>
                )}
              </span>
            </li>
            {(guestDetails.fullName.trim() || guestDetails.email.trim()) && (
              <li className="flex items-start gap-2">
                <span
                  className="material-symbols-outlined mt-0.5 shrink-0 text-primary"
                  style={{ fontSize: "16px" }}
                  aria-hidden="true"
                >
                  check_circle
                </span>
                <span className="min-w-0 break-words">
                  <span className="font-medium">Guest Info:</span>{" "}
                  {guestDetails.fullName.trim()}
                  {guestDetails.email.trim() &&
                    ` (${guestDetails.email.trim()})`}{" "}
                  preserved
                </span>
              </li>
            )}
          </ul>
        </div>

        {/* Actions */}
        <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
          <Button
            type="button"
            variant="primary"
            size="md"
            fullWidth
            icon={
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                refresh
              </span>
            }
            onClick={onRefreshSlots}
          >
            Refresh Available Slots
          </Button>
          <Button
            type="button"
            variant="outline"
            size="md"
            fullWidth
            onClick={onChooseAnotherTime}
          >
            Choose Another Time
          </Button>
        </div>

        <p className="text-xs text-on-surface-variant">
          Availability is re-verified transactionally at confirm time to prevent
          double-booking.
        </p>
      </div>
    </Modal>
  )
}

export default BookingConflictModal

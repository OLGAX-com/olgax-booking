import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import Textarea from "../../components/ui/Textarea"
import { formatDateOnly, formatTimestampTime } from "../../lib/format"
import {
  formatDurationLabel,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"

export type GuestFieldName = "fullName" | "email" | "phone" | "customerNotes"

export interface GuestDetailsFormValues {
  fullName: string
  email: string
  phone: string
  customerNotes: string
}

export type GuestFieldErrors = Partial<Record<GuestFieldName, string>>

export interface GuestCheckoutStepProps {
  selectedSlot: SelectedBookingSlot
  selectedServicesCount: number
  totalDurationMinutes: number
  guestDetails: GuestDetailsFormValues
  fieldErrors: GuestFieldErrors
  submitError: string | null
  isSubmitting: boolean
  onChangeField: (field: GuestFieldName, value: string) => void
  onBack: () => void
  onSubmit: () => void
}

const MAX_NOTES_LENGTH = 1000

/**
 * Step 4 of the Public Booking Wizard (`OLGAXBOOK-36` / `M2-F03`):
 * collects guest contact details & optional notes before confirming the booking.
 */
function GuestCheckoutStep({
  selectedSlot,
  selectedServicesCount,
  totalDurationMinutes,
  guestDetails,
  fieldErrors,
  submitError,
  isSubmitting,
  onChangeField,
  onBack,
  onSubmit,
}: GuestCheckoutStepProps) {
  const dateLabel = formatDateOnly(selectedSlot.date)
  const startTimeLabel = formatTimestampTime(selectedSlot.slot.startsAtUtc, {
    timeZone: selectedSlot.businessTimeZoneId,
  })
  const endTimeLabel = formatTimestampTime(selectedSlot.slot.endsAtUtc, {
    timeZone: selectedSlot.businessTimeZoneId,
  })

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="space-y-1">
          <h2 className="text-lg font-semibold text-on-surface">
            4. Your Details &amp; Confirmation
          </h2>
          <p className="text-sm text-on-surface-variant">
            Enter your contact details to complete your booking without creating
            an account.
          </p>
        </div>

        <Badge variant="info" size="sm">
          {dateLabel} · {startTimeLabel} – {endTimeLabel} (
          {selectedSlot.businessTimeZoneId})
        </Badge>
      </div>

      <div className="rounded-control border border-outline-variant/60 bg-surface-container-low/50 px-4 py-3 text-sm text-on-surface-variant">
        Booking{" "}
        <span className="font-medium text-on-surface">
          {selectedServicesCount}{" "}
          {selectedServicesCount === 1 ? "service" : "services"}
        </span>{" "}
        ({formatDurationLabel(totalDurationMinutes)} sequential total).
      </div>

      {submitError && (
        <Alert
          variant="error"
          title="Unable to confirm booking"
          description={submitError}
        />
      )}

      <form
        className="space-y-4"
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
        noValidate
      >
        <Input
          label="Full Name"
          name="fullName"
          type="text"
          required
          autoComplete="name"
          placeholder="e.g. Ayesha Perera"
          value={guestDetails.fullName}
          error={fieldErrors.fullName}
          disabled={isSubmitting}
          onChange={(event) => onChangeField("fullName", event.target.value)}
        />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Input
            label="Email Address"
            name="email"
            type="email"
            required
            autoComplete="email"
            placeholder="you@example.com"
            helperText="Required for booking confirmation and updates."
            value={guestDetails.email}
            error={fieldErrors.email}
            disabled={isSubmitting}
            onChange={(event) => onChangeField("email", event.target.value)}
          />

          <Input
            label="Phone Number"
            name="phone"
            type="tel"
            autoComplete="tel"
            placeholder="+94 77 123 4567"
            helperText="Optional contact number."
            value={guestDetails.phone}
            error={fieldErrors.phone}
            disabled={isSubmitting}
            onChange={(event) => onChangeField("phone", event.target.value)}
          />
        </div>

        <Textarea
          label="Notes for the Business"
          name="customerNotes"
          rows={3}
          maxLength={MAX_NOTES_LENGTH}
          placeholder="Any preferences or special requests..."
          helperText={`${guestDetails.customerNotes.length}/${MAX_NOTES_LENGTH} characters (optional)`}
          value={guestDetails.customerNotes}
          error={fieldErrors.customerNotes}
          disabled={isSubmitting}
          onChange={(event) =>
            onChangeField("customerNotes", event.target.value)
          }
        />

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-4">
          <Button
            type="button"
            variant="outline"
            size="md"
            disabled={isSubmitting}
            onClick={onBack}
          >
            Back to Date &amp; Time
          </Button>

          <Button
            type="submit"
            variant="primary"
            size="md"
            loading={isSubmitting}
            disabled={isSubmitting}
          >
            Confirm Booking
          </Button>
        </div>
      </form>
    </div>
  )
}

export default GuestCheckoutStep

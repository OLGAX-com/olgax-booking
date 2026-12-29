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
  submitError?: string | null
  isSubmitting?: boolean
  onChangeField: (field: GuestFieldName, value: string) => void
  onBack: () => void
  onSubmit: () => void
}

const MAX_NOTES_LENGTH = 1000

/**
 * Step 4 of the Public Booking Wizard (`B05`):
 * collects guest contact details & optional notes before proceeding to final Review (Step 5).
 */
function GuestCheckoutStep({
  selectedSlot,
  selectedServicesCount,
  totalDurationMinutes,
  guestDetails,
  fieldErrors,
  submitError = null,
  isSubmitting = false,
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
        <div className="space-y-2">
          <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "14px" }}
              aria-hidden="true"
            >
              person
            </span>
            Step 4 of 5 • Contact Details
          </span>
          <h2 className="text-2xl font-semibold tracking-tight text-on-surface">
            Your details
          </h2>
          <p className="text-sm text-on-surface-variant">
            No account required. Your selections stay preserved if you navigate
            back to adjust services or times.
          </p>
        </div>

        <Badge variant="info" size="sm">
          {dateLabel} • {startTimeLabel} – {endTimeLabel}
        </Badge>
      </div>

      <div className="flex flex-wrap items-center gap-2 rounded-card border border-outline-variant/70 bg-surface-container-low/55 px-4 py-3 text-sm text-on-surface-variant">
        <span
          className="material-symbols-outlined text-primary"
          style={{ fontSize: "18px" }}
          aria-hidden="true"
        >
          event_available
        </span>
        <span>
          Booking{" "}
          <strong className="font-semibold text-on-surface">
            {selectedServicesCount}{" "}
            {selectedServicesCount === 1 ? "service" : "services"}
          </strong>{" "}
          ({formatDurationLabel(totalDurationMinutes)} sequential total •{" "}
          {selectedSlot.businessTimeZoneId}).
        </span>
      </div>

      {submitError && (
        <Alert
          variant="error"
          title="Please check your details"
          description={submitError}
        />
      )}

      <form
        className="space-y-5"
        onSubmit={(event) => {
          event.preventDefault()
          onSubmit()
        }}
        noValidate
      >
        <div className="space-y-4 rounded-card border border-outline-variant/80 bg-surface p-4 sm:p-5">
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2 text-xs text-on-surface-variant">
              <span className="inline-flex items-center gap-1 font-medium">
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "15px" }}
                  aria-hidden="true"
                >
                  badge
                </span>
                Required
              </span>
            </div>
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
          </div>

          <div className="space-y-1.5">
            <div className="flex flex-wrap items-center justify-end gap-2">
              <span className="inline-flex items-center gap-1 rounded-full bg-primary-soft px-2 py-0.5 text-[11px] font-semibold text-primary">
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "13px" }}
                  aria-hidden="true"
                >
                  verified
                </span>
                Instant Confirmation
              </span>
            </div>
            <Input
              label="Email Address"
              name="email"
              type="email"
              required
              autoComplete="email"
              placeholder="you@example.com"
              helperText="Required for guest booking confirmation and updates."
              value={guestDetails.email}
              error={fieldErrors.email}
              disabled={isSubmitting}
              onChange={(event) => onChangeField("email", event.target.value)}
            />
          </div>

          <Input
            label="Phone Number"
            name="phone"
            type="tel"
            autoComplete="tel"
            placeholder="+94 77 123 4567"
            helperText="Optional contact number for urgent schedule updates."
            value={guestDetails.phone}
            error={fieldErrors.phone}
            disabled={isSubmitting}
            onChange={(event) => onChangeField("phone", event.target.value)}
          />

          <div className="space-y-1">
            <div className="flex items-center justify-end">
              <span
                className={[
                  "text-xs tabular-nums",
                  guestDetails.customerNotes.length > MAX_NOTES_LENGTH - 50
                    ? "font-medium text-warning"
                    : "text-on-surface-variant",
                ].join(" ")}
              >
                {guestDetails.customerNotes.length} / {MAX_NOTES_LENGTH}
              </span>
            </div>
            <Textarea
              label="Additional Notes"
              name="customerNotes"
              rows={3}
              maxLength={MAX_NOTES_LENGTH}
              placeholder="Any preferences or special requests for your appointment..."
              helperText="Optional. Only share information relevant to your appointment."
              value={guestDetails.customerNotes}
              error={fieldErrors.customerNotes}
              disabled={isSubmitting}
              onChange={(event) =>
                onChangeField("customerNotes", event.target.value)
              }
            />
          </div>
        </div>

        {/* Privacy Reassurance Card */}
        <div className="flex items-start gap-3 rounded-card border border-outline-variant/60 bg-surface-container-low/65 p-4">
          <span
            className="flex size-9 shrink-0 items-center justify-center rounded-full bg-primary-soft text-primary"
            aria-hidden="true"
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
            >
              shield
            </span>
          </span>
          <div className="space-y-0.5">
            <p className="text-sm font-semibold text-on-surface">
              Your information is in good hands
            </p>
            <p className="text-xs leading-relaxed text-on-surface-variant">
              We only use your contact details to manage this appointment and
              send essential booking confirmations. No spam and no mandatory
              account creation.
            </p>
          </div>
        </div>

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
            Back to Date &amp; Time
          </Button>

          <Button
            type="submit"
            variant="primary"
            size="md"
            disabled={isSubmitting}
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
            Continue to Review
          </Button>
        </div>
      </form>
    </div>
  )
}

export default GuestCheckoutStep

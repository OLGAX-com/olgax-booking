import Alert from "../../components/ui/Alert"
import AppointmentStatus, {
  type AppointmentStatusType,
} from "../../components/ui/AppointmentStatus"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import Divider from "../../components/ui/Divider"
import {
  formatMoney,
  formatTimestampDate,
  formatTimestampTime,
} from "../../lib/format"
import { formatDurationLabel } from "./bookingWizardTypes"
import type { PublicAppointmentConfirmationResponse } from "./publicBookingApi"

export interface BookingConfirmationStepProps {
  confirmation: PublicAppointmentConfirmationResponse
  onBookAnother: () => void
}

function toAppointmentStatusType(rawStatus: string): AppointmentStatusType {
  switch (rawStatus.trim().toLowerCase()) {
    case "confirmed":
      return "confirmed"
    case "completed":
      return "completed"
    case "cancelled":
      return "cancelled"
    case "noshow":
    case "no-show":
      return "no-show"
    default:
      return "pending"
  }
}

/**
 * Confirmation screen shown immediately after a public guest booking succeeds (`201 Created`).
 */
function BookingConfirmationStep({
  confirmation,
  onBookAnother,
}: BookingConfirmationStepProps) {
  const orderedServices = [...confirmation.services].sort(
    (a, b) => a.sequenceOrder - b.sequenceOrder
  )

  const appointmentDate = formatTimestampDate(confirmation.startsAtUtc, {
    timeZone: confirmation.businessTimeZoneId,
  })
  const startTime = formatTimestampTime(confirmation.startsAtUtc, {
    timeZone: confirmation.businessTimeZoneId,
  })
  const endTime = formatTimestampTime(confirmation.endsAtUtc, {
    timeZone: confirmation.businessTimeZoneId,
  })

  return (
    <div className="space-y-6">
      <Alert
        variant="success"
        title="Booking Confirmed!"
        description={`Your appointment request has been received for ${appointmentDate} (${startTime} – ${endTime}, ${confirmation.businessTimeZoneId}).`}
      />

      <Card variant="outlined" padding="lg" className="space-y-5">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="space-y-1">
            <p className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
              Booking Reference
            </p>
            <p className="font-mono text-sm font-semibold text-on-surface">
              {confirmation.appointmentId}
            </p>
          </div>

          <div className="flex items-center gap-2">
            <AppointmentStatus
              status={toAppointmentStatusType(confirmation.status)}
              size="md"
            />
          </div>
        </div>

        <Divider />

        {/* Appointment Schedule */}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div className="space-y-1">
            <p className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
              Date &amp; Time
            </p>
            <p className="text-sm font-semibold text-on-surface">
              {appointmentDate}
            </p>
            <p className="text-sm text-on-surface-variant">
              {startTime} – {endTime}{" "}
              <Badge variant="default" size="sm" className="ml-1">
                {confirmation.businessTimeZoneId}
              </Badge>
            </p>
          </div>

          <div className="space-y-1">
            <p className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
              Guest Details
            </p>
            <p className="text-sm font-semibold text-on-surface">
              {confirmation.customer.fullName}
            </p>
            <p className="text-sm text-on-surface-variant">
              {confirmation.customer.email}
            </p>
          </div>
        </div>

        <Divider />

        {/* Server-Confirmed Sequential Services & Assigned Specialists */}
        <div className="space-y-3">
          <h3 className="text-sm font-semibold text-on-surface">
            Confirmed Services
          </h3>

          <ul className="space-y-2.5">
            {orderedServices.map((segment) => {
              const segStart = formatTimestampTime(segment.startsAtUtc, {
                timeZone: confirmation.businessTimeZoneId,
              })
              const segEnd = formatTimestampTime(segment.endsAtUtc, {
                timeZone: confirmation.businessTimeZoneId,
              })

              return (
                <li
                  key={`${segment.sequenceOrder}:${segment.serviceId}`}
                  className="flex flex-wrap items-center justify-between gap-2 rounded-control border border-outline-variant/60 bg-surface-container-low/40 px-3.5 py-2.5"
                >
                  <div className="space-y-0.5">
                    <p className="text-sm font-medium text-on-surface">
                      {segment.sequenceOrder}. {segment.serviceName}
                    </p>
                    <p className="text-xs text-on-surface-variant">
                      with{" "}
                      <span className="font-medium text-on-surface">
                        {segment.staffName}
                      </span>{" "}
                      · {segStart} – {segEnd} (
                      {formatDurationLabel(segment.durationMinutes)})
                    </p>
                  </div>

                  <p className="text-sm font-semibold text-on-surface">
                    {formatMoney(segment.unitPrice)}
                  </p>
                </li>
              )
            })}
          </ul>
        </div>

        {confirmation.customerNotes && (
          <>
            <Divider />
            <div className="space-y-1">
              <p className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                Your Notes
              </p>
              <p className="text-sm text-on-surface-variant">
                {confirmation.customerNotes}
              </p>
            </div>
          </>
        )}

        <Divider />

        <div className="flex flex-wrap items-center justify-between gap-3">
          <div>
            <p className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
              Total Amount
            </p>
            <p className="text-lg font-semibold text-on-surface">
              {formatMoney(confirmation.totalAmount)}
            </p>
          </div>

          <Button
            type="button"
            variant="outline"
            size="md"
            onClick={onBookAnother}
          >
            Book Another Appointment
          </Button>
        </div>
      </Card>
    </div>
  )
}

export default BookingConfirmationStep

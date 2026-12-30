import { useState } from "react"
import { Link } from "react-router-dom"
import { FadeIn } from "../../components/motion"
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
import {
  downloadAppointmentIcs,
  formatDurationLabel,
} from "./bookingWizardTypes"
import type { PublicAppointmentConfirmationResponse } from "./publicBookingApi"

export interface BookingConfirmationStepProps {
  businessId?: string
  confirmation: PublicAppointmentConfirmationResponse
  onBookAnother: () => void
}

const COMPLETED_STEPS = ["Service", "Staff", "Date & Time", "Details", "Confirmed"] as const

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
 * Confirmation screen (`B07`) shown after a public guest booking succeeds (`201 Created`).
 */
function BookingConfirmationStep({
  businessId,
  confirmation,
  onBookAnother,
}: BookingConfirmationStepProps) {
  const [copied, setCopied] = useState(false)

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

  const totalDurationMinutes = orderedServices.reduce(
    (sum, segment) => sum + segment.durationMinutes,
    0
  )

  const handleCopyReference = async () => {
    try {
      await navigator.clipboard.writeText(confirmation.appointmentId)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 2000)
    } catch {
      setCopied(false)
    }
  }

  return (
    <FadeIn className="space-y-6">
      {/* Completed 5-Step Progress Strip */}
      <div className="rounded-card border border-outline-variant/80 bg-surface p-4">
        <div className="flex flex-wrap items-center justify-between gap-2 pb-3">
          <p className="inline-flex items-center gap-1.5 text-sm font-semibold text-on-surface">
            <span
              className="material-symbols-outlined text-primary"
              style={{ fontSize: "18px" }}
              aria-hidden="true"
            >
              check_circle
            </span>
            5-Step Appointment Flow
          </p>
          <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-2.5 py-0.5 text-xs font-semibold text-primary">
            <span
              className="size-1.5 rounded-full bg-primary"
              aria-hidden="true"
            />
            Booking Completed
          </span>
        </div>

        <ol className="grid grid-cols-2 gap-2 sm:grid-cols-5">
          {COMPLETED_STEPS.map((label, idx) => (
            <li
              key={label}
              className={[
                "flex items-center gap-2 rounded-control border px-2.5 py-2 text-xs",
                idx === COMPLETED_STEPS.length - 1
                  ? "border-primary bg-primary-soft/45 font-semibold text-primary"
                  : "border-outline-variant/70 bg-surface text-on-surface-variant",
              ].join(" ")}
            >
              <span
                className="flex size-5 shrink-0 items-center justify-center rounded-full bg-primary text-white"
                aria-hidden="true"
              >
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "13px" }}
                >
                  check
                </span>
              </span>
              <span className="truncate">
                <span className="block text-[10px] font-medium uppercase tracking-wide opacity-80">
                  Step {idx + 1}
                </span>
                <span className="font-semibold text-on-surface">{label}</span>
              </span>
            </li>
          ))}
        </ol>
      </div>

      {/* Centered Confirmation Hero */}
      <div className="space-y-3 text-center">
        <div className="mx-auto flex size-16 items-center justify-center rounded-full bg-primary-soft ring-8 ring-primary-soft/40">
          <span
            className="flex size-11 items-center justify-center rounded-full bg-primary text-white"
            aria-hidden="true"
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "26px" }}
            >
              check
            </span>
          </span>
        </div>

        <div className="flex justify-center">
          <AppointmentStatus
            status={toAppointmentStatusType(confirmation.status)}
            size="md"
          />
        </div>

        <h2 className="text-3xl font-bold tracking-tight text-on-surface">
          Your appointment is confirmed!
        </h2>
        <p className="mx-auto max-w-lg text-sm text-on-surface-variant">
          You&apos;re all set,{" "}
          <span className="font-medium text-on-surface">
            {confirmation.customer.fullName}
          </span>
          . Here are the details for your upcoming appointment.
        </p>
      </div>

      {/* Copyable Booking Reference Card */}
      <Card
        variant="outlined"
        padding="md"
        className="mx-auto max-w-xl bg-surface shadow-[var(--shadow-card)]"
      >
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="min-w-0 space-y-0.5">
            <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Booking Reference
            </p>
            <p className="break-all font-mono text-sm font-bold text-primary">
              {confirmation.appointmentId}
            </p>
          </div>

          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={() => {
              void handleCopyReference()
            }}
            icon={
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "16px" }}
              >
                {copied ? "check" : "content_copy"}
              </span>
            }
          >
            {copied ? "Copied!" : "Copy reference"}
          </Button>
        </div>
        <p className="mt-2.5 flex items-center gap-1.5 text-xs text-on-surface-variant">
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "14px" }}
            aria-hidden="true"
          >
            info
          </span>
          Keep this reference handy for any questions regarding your booking.
        </p>
      </Card>

      {/* Appointment Summary Card */}
      <Card
        variant="outlined"
        padding="lg"
        className="space-y-5 shadow-[var(--shadow-card)]"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="flex items-center gap-2 text-base font-semibold text-on-surface">
            <span
              className="material-symbols-outlined text-primary"
              style={{ fontSize: "20px" }}
              aria-hidden="true"
            >
              calendar_month
            </span>
            Appointment Summary
          </h3>
          <span className="rounded-full bg-surface-container-low px-2.5 py-0.5 text-xs font-medium text-on-surface-variant">
            {orderedServices.length}{" "}
            {orderedServices.length === 1 ? "service" : "services"} •{" "}
            {formatDurationLabel(totalDurationMinutes)}
          </span>
        </div>

        <Divider />

        {/* Server-Confirmed Sequential Services */}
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
                className="flex flex-wrap items-center justify-between gap-3 rounded-control border border-outline-variant/60 bg-surface-container-low/40 px-3.5 py-3"
              >
                <div className="flex min-w-0 items-start gap-3">
                  <span
                    className="flex size-8 shrink-0 items-center justify-center rounded-control bg-primary-soft text-xs font-bold text-primary"
                    aria-hidden="true"
                  >
                    {segment.sequenceOrder}
                  </span>
                  <div className="min-w-0 space-y-0.5">
                    <p className="text-sm font-semibold text-on-surface">
                      {segment.serviceName}
                    </p>
                    <p className="text-xs text-on-surface-variant">
                      with{" "}
                      <span className="font-medium text-on-surface">
                        {segment.staffName}
                      </span>{" "}
                      • {segStart} – {segEnd} (
                      {formatDurationLabel(segment.durationMinutes)})
                    </p>
                  </div>
                </div>

                <p className="shrink-0 text-sm font-semibold text-on-surface tabular-nums">
                  {formatMoney(segment.unitPrice)}
                </p>
              </li>
            )
          })}
        </ul>

        <Divider />

        {/* Schedule & Guest Grid */}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div className="space-y-1">
            <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Date &amp; Time
            </p>
            <p className="text-sm font-semibold text-on-surface">
              {appointmentDate}
            </p>
            <p className="text-sm text-on-surface-variant tabular-nums">
              {startTime} – {endTime}{" "}
              <Badge variant="default" size="sm" className="ml-1">
                {confirmation.businessTimeZoneId}
              </Badge>
            </p>
          </div>

          <div className="space-y-1">
            <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
              Guest Details
            </p>
            <p className="text-sm font-semibold text-on-surface">
              {confirmation.customer.fullName}
            </p>
            <p className="break-all text-sm text-on-surface-variant">
              {confirmation.customer.email}
            </p>
          </div>
        </div>

        {confirmation.customerNotes && (
          <>
            <Divider />
            <div className="space-y-1">
              <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                Your Notes
              </p>
              <p className="text-sm text-on-surface-variant">
                {confirmation.customerNotes}
              </p>
            </div>
          </>
        )}
      </Card>

      {/* Payment Summary Card */}
      <Card
        variant="outlined"
        padding="lg"
        className="space-y-4 shadow-[var(--shadow-card)]"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="space-y-0.5">
            <h3 className="text-base font-semibold text-on-surface">
              Payment Summary
            </h3>
            <p className="text-xs text-on-surface-variant">
              Clear breakdown of amounts due at your appointment
            </p>
          </div>
          <span className="rounded-full border border-primary-border bg-primary-soft px-3 py-1 text-xs font-semibold text-primary">
            Pay at Appointment
          </span>
        </div>

        <dl className="space-y-2.5 text-sm">
          <div className="flex items-baseline justify-between gap-4">
            <dt className="text-on-surface-variant">Service Total</dt>
            <dd className="font-medium text-on-surface tabular-nums">
              {formatMoney(confirmation.totalAmount)}
            </dd>
          </div>
          <div className="flex items-baseline justify-between gap-4">
            <dt className="text-on-surface-variant">Paid Online</dt>
            <dd className="font-medium text-on-surface tabular-nums">
              {formatMoney({
                amount: 0,
                currency: confirmation.totalAmount.currency,
              })}
            </dd>
          </div>
          <div className="flex items-baseline justify-between gap-4 rounded-control bg-primary-soft/35 px-3 py-2.5">
            <dt className="font-semibold text-on-surface">
              Balance Due at Arrival
            </dt>
            <dd className="text-lg font-bold text-primary tabular-nums">
              {formatMoney(confirmation.totalAmount)}
            </dd>
          </div>
        </dl>

        {businessId && confirmation.totalAmount.amount > 0 && (
          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-3">
            <p className="text-xs text-on-surface-variant">
              Want to pay your deposit or pre-pay the full amount online now?
            </p>
            <Link
              to={`/book/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(confirmation.appointmentId)}/checkout`}
              className="inline-flex items-center gap-1.5 rounded-control bg-primary px-3.5 py-2 text-xs font-semibold text-white transition-colors hover:bg-primary-container"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "16px" }}
                aria-hidden="true"
              >
                credit_card
              </span>
              Pay Deposit / Online Checkout
            </Link>
          </div>
        )}
      </Card>

      {/* Email Confirmation Banner */}
      <div className="flex items-start gap-3 rounded-card border border-primary-border bg-primary-soft/45 p-4">
        <span
          className="flex size-9 shrink-0 items-center justify-center rounded-control bg-surface text-primary"
          aria-hidden="true"
        >
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "20px" }}
          >
            mail
          </span>
        </span>
        <div className="min-w-0 space-y-0.5">
          <p className="text-sm font-semibold text-on-surface">
            Booking details sent by email
          </p>
          <p className="text-xs leading-relaxed text-on-surface-variant">
            A confirmation summary for your appointment ({appointmentDate} •{" "}
            {startTime} – {endTime}) is sent to{" "}
            <span className="font-medium text-on-surface">
              {confirmation.customer.email}
            </span>
            .
          </p>
        </div>
      </div>

      {/* Actions */}
      <div className="flex flex-wrap items-center justify-between gap-3 pt-1">
        <Button
          type="button"
          variant="outline"
          size="md"
          onClick={() => downloadAppointmentIcs(confirmation)}
          icon={
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
            >
              event
            </span>
          }
        >
          Add to Calendar (.ics)
        </Button>

        <Button
          type="button"
          variant="primary"
          size="md"
          onClick={onBookAnother}
          icon={
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
            >
              add_circle
            </span>
          }
        >
          Book Another Appointment
        </Button>
      </div>
    </FadeIn>
  )
}

export default BookingConfirmationStep

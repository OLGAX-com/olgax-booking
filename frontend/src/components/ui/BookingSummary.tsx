import { useId } from "react"
import Badge from "./Badge"
import Button from "./Button"
import Card from "./Card"
import Divider from "./Divider"

/** Snapshot of an individual service line shown in `BookingSummary`. */
export interface BookingSummaryService {
  /** Unique service line or catalog identifier used for list keying. */
  id: string
  /** Display name of the service as selected for this booking. */
  name: string
  /** Duration of the service in minutes. */
  durationMinutes: number
  /** Unit price of this service line in the booking currency. */
  unitPrice: number
  /** Optional assigned staff member performing this service line. */
  staffName?: string
}

/** Props for the reusable presentational `BookingSummary` component. */
export interface BookingSummaryProps {
  /** Selected booking service lines. */
  services: readonly BookingSummaryService[]
  /** Formatted appointment date string (displayed without timezone conversion). */
  date?: string
  /** Formatted appointment start time string. */
  startTime?: string
  /** Formatted appointment end time string. */
  endTime?: string
  /** Optional customer display name. */
  customerName?: string
  /** Optional ISO or display currency code used when formatting amounts. */
  currency?: string
  /** Optional pre-discount subtotal amount. */
  subtotal?: number
  /** Optional discount deduction amount (renders cleanly including `0`). */
  discount?: number
  /** Optional required or paid deposit amount (renders cleanly including `0`). */
  depositAmount?: number
  /** Optional authoritative booking total amount. */
  totalAmount?: number
  /** Optional booking or customer notes. */
  notes?: string
  /** Uses tighter padding and spacing for sidebars or compact containers. */
  compact?: boolean
  /** Callback invoked when the Edit button is activated. */
  onEdit?: () => void
  /** Shows a soft-teal "Live Summary" indicator pill in the header. */
  liveSummaryBadge?: boolean
  /** Optional quick-link callback rendered on the Selected Services heading. */
  onEditServices?: () => void
  /** Optional quick-link callback rendered on the Appointment Details section. */
  onEditSlot?: () => void
  /** Callback invoked when the Confirm Booking button is activated. */
  onConfirm?: () => void
  /** Puts the Confirm button into a loading state and prevents duplicate submits. */
  isConfirming?: boolean
  /** Additional utility classes merged onto the outer `Card`. */
  className?: string
}

function isFiniteNumber(value: number | undefined): value is number {
  return typeof value === "number" && Number.isFinite(value)
}

function formatMoney(amount: number, currency?: string): string {
  const safeAmount = Number.isFinite(amount) ? amount : 0
  const trimmedCurrency = currency?.trim() ?? ""

  if (trimmedCurrency.length === 3) {
    const normalizedCurrency = trimmedCurrency.toUpperCase()
    try {
      return new Intl.NumberFormat(undefined, {
        style: "currency",
        currency: normalizedCurrency,
        minimumFractionDigits: 2,
        maximumFractionDigits: 2,
      }).format(safeAmount)
    } catch {
      return `${normalizedCurrency} ${safeAmount.toFixed(2)}`
    }
  }

  if (trimmedCurrency.length > 0) {
    return `${trimmedCurrency} ${safeAmount.toFixed(2)}`
  }

  return new Intl.NumberFormat(undefined, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(safeAmount)
}

function formatDuration(durationMinutes: number): string {
  const safeMinutes = Number.isFinite(durationMinutes) ? durationMinutes : 0
  const totalMinutes = Math.max(0, Math.round(safeMinutes))

  if (totalMinutes < 60) {
    return `${totalMinutes} min`
  }

  const hours = Math.floor(totalMinutes / 60)
  const remainingMinutes = totalMinutes % 60
  const hourUnit = hours === 1 ? "hr" : "hrs"

  if (remainingMinutes === 0) {
    return `${hours} ${hourUnit}`
  }

  return `${hours} ${hourUnit} ${remainingMinutes} min`
}

/**
 * Reusable booking summary card displaying selected services, schedule, pricing, and actions.
 */
function BookingSummary({
  services,
  date,
  startTime,
  endTime,
  customerName,
  currency,
  subtotal,
  discount,
  depositAmount,
  totalAmount,
  notes,
  compact = false,
  onEdit,
  liveSummaryBadge = false,
  onEditServices,
  onEditSlot,
  onConfirm,
  isConfirming = false,
  className = "",
}: BookingSummaryProps) {
  const headingId = useId()

  const trimmedDate = typeof date === "string" ? date.trim() : ""
  const trimmedStartTime = typeof startTime === "string" ? startTime.trim() : ""
  const trimmedEndTime = typeof endTime === "string" ? endTime.trim() : ""
  const timeRange =
    trimmedStartTime && trimmedEndTime
      ? `${trimmedStartTime} – ${trimmedEndTime}`
      : trimmedStartTime || trimmedEndTime
  const trimmedCustomerName =
    typeof customerName === "string" ? customerName.trim() : ""
  const trimmedNotes = typeof notes === "string" ? notes.trim() : ""

  const hasSubtotal = isFiniteNumber(subtotal)
  const hasDiscount = isFiniteNumber(discount)
  const hasDeposit = isFiniteNumber(depositAmount)
  const hasTotal = isFiniteNumber(totalAmount)
  const hasPreTotalLines = hasSubtotal || hasDiscount || hasDeposit
  const hasPriceBreakdown = hasPreTotalLines || hasTotal

  const hasAppointmentDetails = Boolean(
    trimmedCustomerName || trimmedDate || timeRange
  )
  const hasActions = Boolean(onEdit || onConfirm)

  const handleConfirmClick = () => {
    if (isConfirming || !onConfirm) {
      return
    }
    onConfirm()
  }

  return (
    <Card
      variant="outlined"
      padding="none"
      className={[
        "flex flex-col overflow-hidden shadow-[var(--shadow-card)]",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      <section
        aria-labelledby={headingId}
        className={compact ? "space-y-3.5 p-4" : "space-y-5 p-5 sm:p-6"}
      >
        {/* Header */}
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3
            id={headingId}
            className={
              compact
                ? "text-base font-semibold tracking-tight text-on-surface"
                : "text-lg font-semibold tracking-tight text-on-surface"
            }
          >
            Booking Summary
          </h3>

          <div className="flex flex-wrap items-center gap-2">
            {liveSummaryBadge && (
              <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-2.5 py-0.5 text-xs font-semibold text-primary">
                <span
                  className="size-1.5 rounded-full bg-primary motion-safe:animate-pulse"
                  aria-hidden="true"
                />
                Live Summary
              </span>
            )}

            {services.length > 0 && (
              <Badge variant="default" size="sm">
                {services.length === 1
                  ? "1 service"
                  : `${services.length} services`}
              </Badge>
            )}
          </div>
        </div>

        {/* Appointment Details (only rendered when at least one detail is supplied) */}
        {hasAppointmentDetails && (
          <div className="space-y-2">
            <div className="flex items-center justify-between gap-2">
              <h4 className={onEditSlot ? "text-xs font-semibold uppercase tracking-wider text-on-surface-variant" : "sr-only"}>
                Appointment Details
              </h4>
              {onEditSlot && (
                <button
                  type="button"
                  onClick={onEditSlot}
                  className="text-xs font-semibold text-primary transition-colors hover:text-primary-container focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-1 rounded"
                >
                  Change
                </button>
              )}
            </div>
            <dl
              className={[
                "rounded-control bg-surface-container-low/65 text-xs sm:text-sm",
                compact ? "space-y-2 p-3" : "space-y-2.5 p-3.5",
              ].join(" ")}
            >
              {trimmedCustomerName && (
                <div className="flex items-start justify-between gap-3">
                  <dt className="inline-flex shrink-0 items-center gap-1.5 font-medium text-on-surface-variant">
                    <span
                      className="material-symbols-outlined shrink-0"
                      style={{ fontSize: "16px" }}
                      aria-hidden="true"
                    >
                      person
                    </span>
                    <span>Customer</span>
                  </dt>
                  <dd className="min-w-0 break-words text-right font-medium text-on-surface">
                    {trimmedCustomerName}
                  </dd>
                </div>
              )}

              {trimmedDate && (
                <div className="flex items-start justify-between gap-3">
                  <dt className="inline-flex shrink-0 items-center gap-1.5 font-medium text-on-surface-variant">
                    <span
                      className="material-symbols-outlined shrink-0"
                      style={{ fontSize: "16px" }}
                      aria-hidden="true"
                    >
                      calendar_today
                    </span>
                    <span>Date</span>
                  </dt>
                  <dd className="min-w-0 break-words text-right font-medium text-on-surface tabular-nums">
                    <time>{trimmedDate}</time>
                  </dd>
                </div>
              )}

              {timeRange && (
                <div className="flex items-start justify-between gap-3">
                  <dt className="inline-flex shrink-0 items-center gap-1.5 font-medium text-on-surface-variant">
                    <span
                      className="material-symbols-outlined shrink-0"
                      style={{ fontSize: "16px" }}
                      aria-hidden="true"
                    >
                      schedule
                    </span>
                    <span>Time</span>
                  </dt>
                  <dd className="min-w-0 break-words text-right font-medium text-on-surface tabular-nums">
                    <time>{timeRange}</time>
                  </dd>
                </div>
              )}
            </dl>
          </div>
        )}

        <Divider />

        {/* Selected Services */}
        <div className={compact ? "space-y-2" : "space-y-3"}>
          <div className="flex items-center justify-between gap-2">
            <h4 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
              Selected Services
            </h4>
            {onEditServices && (
              <button
                type="button"
                onClick={onEditServices}
                className="text-xs font-semibold text-primary transition-colors hover:text-primary-container focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-1 rounded"
              >
                Change
              </button>
            )}
          </div>

          {services.length > 0 ? (
            <ul
              aria-label="Selected services"
              className="divide-y divide-outline-variant/60"
            >
              {services.map((service, index) => {
                const trimmedStaff = service.staffName?.trim()
                return (
                  <li
                    key={`${service.id}-${index}`}
                    className={[
                      "flex items-start justify-between gap-3 first:pt-0 last:pb-0",
                      compact ? "py-2" : "py-2.5",
                    ].join(" ")}
                  >
                    <div className="min-w-0 flex-1 space-y-1">
                      <p className="break-words text-sm font-medium leading-snug text-on-surface">
                        {service.name}
                      </p>

                      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-on-surface-variant">
                        <span className="inline-flex items-center gap-1 tabular-nums">
                          <span
                            className="material-symbols-outlined shrink-0"
                            style={{ fontSize: "14px" }}
                            aria-hidden="true"
                          >
                            schedule
                          </span>
                          <span>{formatDuration(service.durationMinutes)}</span>
                        </span>

                        {trimmedStaff && (
                          <span className="inline-flex min-w-0 items-center gap-1">
                            <span
                              className="material-symbols-outlined shrink-0"
                              style={{ fontSize: "14px" }}
                              aria-hidden="true"
                            >
                              person
                            </span>
                            <span className="break-words">{trimmedStaff}</span>
                          </span>
                        )}
                      </div>
                    </div>

                    <p className="shrink-0 text-sm font-medium text-on-surface tabular-nums">
                      {formatMoney(service.unitPrice, currency)}
                    </p>
                  </li>
                )
              })}
            </ul>
          ) : (
            <p className="text-sm italic text-on-surface-variant">
              No services selected.
            </p>
          )}
        </div>

        {/* Optional Notes */}
        {trimmedNotes && (
          <>
            <Divider />
            <div className="space-y-2">
              <h4 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                Notes
              </h4>
              <div
                className={[
                  "flex items-start gap-2 rounded-control bg-surface-container-low/65 text-xs text-on-surface-variant",
                  compact ? "p-2.5" : "p-3",
                ].join(" ")}
              >
                <span
                  className="material-symbols-outlined mt-0.5 shrink-0"
                  style={{ fontSize: "16px" }}
                  aria-hidden="true"
                >
                  notes
                </span>
                <p className="min-w-0 flex-1 break-words leading-5">
                  {trimmedNotes}
                </p>
              </div>
            </div>
          </>
        )}

        {/* Price Breakdown (only displays values explicitly passed to the component) */}
        {hasPriceBreakdown && (
          <>
            <Divider />
            <div className="space-y-2.5">
              <h4 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                Price Breakdown
              </h4>

              <dl className="space-y-2 text-sm">
                {hasSubtotal && (
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-on-surface-variant">Subtotal</dt>
                    <dd className="font-medium text-on-surface tabular-nums">
                      {formatMoney(subtotal, currency)}
                    </dd>
                  </div>
                )}

                {hasDiscount && (
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-on-surface-variant">Discount</dt>
                    <dd className="font-medium text-on-surface tabular-nums">
                      {/* Render 0 without a minus sign; prefix deductions with "-" so meaning isn't color-only. */}
                      {discount !== 0
                        ? `-${formatMoney(Math.abs(discount), currency)}`
                        : formatMoney(0, currency)}
                    </dd>
                  </div>
                )}

                {hasDeposit && (
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-on-surface-variant">Deposit</dt>
                    <dd className="font-medium text-on-surface tabular-nums">
                      {formatMoney(depositAmount, currency)}
                    </dd>
                  </div>
                )}

                {hasTotal && (
                  <div
                    className={[
                      "flex items-baseline justify-between gap-4 rounded-control bg-primary-soft/35 px-3 py-2.5",
                      hasPreTotalLines
                        ? "border-t border-outline-variant/70"
                        : "",
                    ]
                      .filter(Boolean)
                      .join(" ")}
                  >
                    <dt className="font-semibold text-on-surface">Total</dt>
                    <dd
                      className={[
                        "font-bold tracking-tight text-primary tabular-nums",
                        compact ? "text-base" : "text-lg",
                      ].join(" ")}
                    >
                      {formatMoney(totalAmount, currency)}
                    </dd>
                  </div>
                )}
              </dl>
            </div>
          </>
        )}

        {/* Optional Action Footer */}
        {hasActions && (
          <>
            <Divider />
            <div className="flex flex-wrap items-center justify-end gap-2.5">
              {onEdit && (
                <Button
                  variant="outline"
                  size={compact ? "sm" : "md"}
                  disabled={isConfirming}
                  onClick={onEdit}
                  aria-label="Edit booking"
                >
                  Edit
                </Button>
              )}

              {onConfirm && (
                <Button
                  variant="primary"
                  size={compact ? "sm" : "md"}
                  loading={isConfirming}
                  onClick={handleConfirmClick}
                  aria-label={
                    isConfirming ? "Confirming booking" : "Confirm booking"
                  }
                >
                  {isConfirming ? "Confirming..." : "Confirm Booking"}
                </Button>
              )}
            </div>
          </>
        )}
      </section>
    </Card>
  )
}

export default BookingSummary


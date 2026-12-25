import { useId } from "react"
import Alert from "./Alert"
import Badge from "./Badge"
import Button from "./Button"
import Card from "./Card"
import Divider from "./Divider"

/** Supported lifecycle states describing a payment record (distinct from appointment status). */
export type PaymentStatus =
  | "unpaid"
  | "pending"
  | "partially-paid"
  | "paid"
  | "failed"
  | "partially-refunded"
  | "refunded"

/** Props for the reusable presentational `PaymentSummary` component. */
export interface PaymentSummaryProps {
  /** ISO or display currency code used to format all monetary amounts. */
  currency: string
  /** Total booking or invoice amount due in the supplied currency. */
  totalAmount: number
  /** Amount successfully collected so far; omit if unknown rather than zero. */
  paidAmount?: number
  /** Required or collected deposit amount (part of `totalAmount`, not an added fee). */
  depositAmount?: number
  /** Amount refunded back to the payer, including explicit `0`. */
  refundedAmount?: number
  /** Current status of the payment. */
  status: PaymentStatus
  /** Optional payment method description (for example, `"Visa •••• 4242"`). */
  paymentMethod?: string
  /** Optional gateway or ledger transaction reference string. */
  transactionReference?: string
  /** Optional pre-formatted payment timestamp or date string. */
  paymentDate?: string
  /** Whether to show the itemized payment breakdown. Defaults to `true`. */
  showBreakdown?: boolean
  /** Uses tighter spacing and typography for compact layouts. Defaults to `false`. */
  compact?: boolean
  /** Callback invoked when the user retries an eligible failed payment. */
  onRetry?: () => void
  /** Callback invoked when the user chooses to inspect full payment details. */
  onViewDetails?: () => void
  /** Puts payment retry in a loading state and prevents duplicate submissions. */
  isProcessing?: boolean
  /** Additional utility classes merged onto the outer `Card`. */
  className?: string
}

type BadgeVariant = "default" | "success" | "warning" | "error" | "info"

interface PaymentStatusMeta {
  label: string
  variant: BadgeVariant
  icon: string
}

const paymentStatusConfig: Record<PaymentStatus, PaymentStatusMeta> = {
  unpaid: {
    label: "Unpaid",
    variant: "warning",
    icon: "account_balance_wallet",
  },
  pending: {
    label: "Pending",
    variant: "info",
    icon: "schedule",
  },
  "partially-paid": {
    label: "Partially Paid",
    variant: "warning",
    icon: "timelapse",
  },
  paid: {
    label: "Paid",
    variant: "success",
    icon: "check_circle",
  },
  failed: {
    label: "Failed",
    variant: "error",
    icon: "error",
  },
  "partially-refunded": {
    label: "Partially Refunded",
    variant: "info",
    icon: "undo",
  },
  refunded: {
    label: "Refunded",
    variant: "info",
    icon: "undo",
  },
}

function isFiniteNumber(value: number | undefined): value is number {
  return typeof value === "number" && Number.isFinite(value)
}

function formatPaymentAmount(amount: number, currency: string): string {
  const safeAmount = Number.isFinite(amount) ? amount : 0
  const trimmedCurrency = currency.trim()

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

function deriveRemainingBalance(
  status: PaymentStatus,
  totalAmount: number,
  paidAmount: number | undefined
): number | null {
  if (!isFiniteNumber(totalAmount) || !isFiniteNumber(paidAmount)) {
    return null
  }

  if (totalAmount < 0 || paidAmount < 0) {
    return null
  }

  // Refunded settlements follow refund policies rather than `total - paid`.
  if (status === "refunded") {
    return null
  }

  const rawRemaining = Math.round((totalAmount - paidAmount) * 100) / 100
  const clampedRemaining = Math.max(0, rawRemaining)

  // Avoid contradicting non-settled states with a `$0.00` remaining balance.
  if (
    (status === "failed" || status === "pending" || status === "unpaid") &&
    clampedRemaining === 0 &&
    totalAmount > 0
  ) {
    return null
  }

  return clampedRemaining
}

/**
 * Reusable presentational payment summary displaying amounts, payment status,
 * optional transaction metadata, and retry/detail actions.
 */
function PaymentSummary({
  currency,
  totalAmount,
  paidAmount,
  depositAmount,
  refundedAmount,
  status,
  paymentMethod,
  transactionReference,
  paymentDate,
  showBreakdown = true,
  compact = false,
  onRetry,
  onViewDetails,
  isProcessing = false,
  className = "",
}: PaymentSummaryProps) {
  const headingId = useId()
  const statusMeta = paymentStatusConfig[status]

  const trimmedPaymentMethod =
    typeof paymentMethod === "string" ? paymentMethod.trim() : ""
  const trimmedTransactionReference =
    typeof transactionReference === "string" ? transactionReference.trim() : ""
  const trimmedPaymentDate =
    typeof paymentDate === "string" ? paymentDate.trim() : ""

  const hasPaidAmount = isFiniteNumber(paidAmount)
  const hasDepositAmount = isFiniteNumber(depositAmount)
  const hasRefundedAmount = isFiniteNumber(refundedAmount)
  const remainingBalance = deriveRemainingBalance(
    status,
    totalAmount,
    paidAmount
  )

  const hasTransactionDetails = Boolean(
    trimmedPaymentMethod || trimmedTransactionReference || trimmedPaymentDate
  )
  // Only failed payments expose retry actions to avoid duplicate/invalid charges.
  const canShowRetry = Boolean(onRetry && status === "failed")
  const hasActions = Boolean(canShowRetry || onViewDetails)

  const handleRetryClick = () => {
    if (isProcessing || !onRetry || status !== "failed") {
      return
    }
    onRetry()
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
        {/* Header: Title & Payment Status Badge */}
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3
            id={headingId}
            className={
              compact
                ? "text-base font-semibold tracking-tight text-on-surface"
                : "text-lg font-semibold tracking-tight text-on-surface"
            }
          >
            Payment Summary
          </h3>

          <Badge
            variant={statusMeta.variant}
            size="sm"
            className="whitespace-nowrap"
          >
            <span
              className="material-symbols-outlined shrink-0 leading-none"
              style={{ fontSize: "14px" }}
              aria-hidden="true"
            >
              {statusMeta.icon}
            </span>
            <span className="sr-only">Payment status: </span>
            <span>{statusMeta.label}</span>
          </Badge>
        </div>

        {/* Prominent Total Amount Summary */}
        <div
          className={[
            "flex flex-wrap items-baseline justify-between gap-2 rounded-control bg-surface-container-low/65",
            compact ? "p-3" : "p-4",
          ].join(" ")}
        >
          <span className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
            Total Amount
          </span>
          <p
            className={[
              "font-bold tracking-tight text-on-surface tabular-nums",
              compact ? "text-xl" : "text-2xl",
            ].join(" ")}
          >
            {formatPaymentAmount(totalAmount, currency)}
          </p>
        </div>

        {/* Failed Payment Notice (override live region to avoid assertive spam in lists) */}
        {status === "failed" && (
          <Alert
            variant="error"
            role="note"
            aria-live="off"
            title="Payment attempt failed"
            description="This payment did not complete. Retry the payment or review transaction details."
            className={compact ? "p-3!" : ""}
          />
        )}

        {/* Itemized Financial Breakdown */}
        {showBreakdown && (
          <>
            <Divider />
            <div className="space-y-2.5">
              <h4 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                Payment Breakdown
              </h4>

              <dl className="space-y-2 text-sm">
                <div className="flex items-baseline justify-between gap-4">
                  <dt className="text-on-surface-variant">Total amount</dt>
                  <dd className="font-medium text-on-surface tabular-nums">
                    {formatPaymentAmount(totalAmount, currency)}
                  </dd>
                </div>

                {hasDepositAmount && (
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-on-surface-variant">
                      Deposit{" "}
                      <span className="text-xs">(part of total)</span>
                    </dt>
                    <dd className="font-medium text-on-surface tabular-nums">
                      {formatPaymentAmount(depositAmount, currency)}
                    </dd>
                  </div>
                )}

                {hasPaidAmount && (
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-on-surface-variant">Amount paid</dt>
                    <dd className="font-medium text-on-surface tabular-nums">
                      {formatPaymentAmount(paidAmount, currency)}
                    </dd>
                  </div>
                )}

                {hasRefundedAmount && (
                  <div className="flex items-baseline justify-between gap-4">
                    <dt className="text-on-surface-variant">Refunded</dt>
                    <dd className="font-medium text-on-surface tabular-nums">
                      {formatPaymentAmount(refundedAmount, currency)}
                    </dd>
                  </div>
                )}

                {remainingBalance !== null && (
                  <div className="flex items-baseline justify-between gap-4 border-t border-outline-variant/70 pt-2.5">
                    <dt className="font-semibold text-on-surface">
                      Remaining balance
                    </dt>
                    <dd
                      className={[
                        "font-bold tabular-nums",
                        remainingBalance === 0
                          ? "text-primary"
                          : "text-on-surface",
                      ].join(" ")}
                    >
                      {formatPaymentAmount(remainingBalance, currency)}
                    </dd>
                  </div>
                )}
              </dl>
            </div>
          </>
        )}

        {/* Optional Transaction Metadata */}
        {hasTransactionDetails && (
          <>
            <Divider />
            <div className="space-y-2.5">
              <h4 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                Transaction Details
              </h4>

              <dl className="space-y-2 text-xs sm:text-sm">
                {trimmedPaymentMethod && (
                  <div className="flex items-start justify-between gap-4">
                    <dt className="inline-flex shrink-0 items-center gap-1.5 text-on-surface-variant">
                      <span
                        className="material-symbols-outlined shrink-0"
                        style={{ fontSize: "15px" }}
                        aria-hidden="true"
                      >
                        credit_card
                      </span>
                      <span>Method</span>
                    </dt>
                    <dd className="min-w-0 break-words text-right font-medium text-on-surface">
                      {trimmedPaymentMethod}
                    </dd>
                  </div>
                )}

                {trimmedTransactionReference && (
                  <div className="flex items-start justify-between gap-4">
                    <dt className="inline-flex shrink-0 items-center gap-1.5 text-on-surface-variant">
                      <span
                        className="material-symbols-outlined shrink-0"
                        style={{ fontSize: "15px" }}
                        aria-hidden="true"
                      >
                        receipt_long
                      </span>
                      <span>Reference</span>
                    </dt>
                    <dd className="min-w-0 text-right">
                      <code className="break-all font-mono text-xs text-on-surface">
                        {trimmedTransactionReference}
                      </code>
                    </dd>
                  </div>
                )}

                {trimmedPaymentDate && (
                  <div className="flex items-start justify-between gap-4">
                    <dt className="inline-flex shrink-0 items-center gap-1.5 text-on-surface-variant">
                      <span
                        className="material-symbols-outlined shrink-0"
                        style={{ fontSize: "15px" }}
                        aria-hidden="true"
                      >
                        calendar_today
                      </span>
                      <span>Date</span>
                    </dt>
                    <dd className="min-w-0 break-words text-right font-medium text-on-surface tabular-nums">
                      <time>{trimmedPaymentDate}</time>
                    </dd>
                  </div>
                )}
              </dl>
            </div>
          </>
        )}

        {/* Contextual Actions Footer */}
        {hasActions && (
          <>
            <Divider />
            <div className="flex flex-wrap items-center justify-end gap-2.5">
              {onViewDetails && (
                <Button
                  variant="outline"
                  size={compact ? "sm" : "md"}
                  disabled={isProcessing}
                  onClick={onViewDetails}
                  aria-label="View payment details"
                >
                  View Details
                </Button>
              )}

              {canShowRetry && (
                <Button
                  variant="primary"
                  size={compact ? "sm" : "md"}
                  loading={isProcessing}
                  onClick={handleRetryClick}
                  aria-label={
                    isProcessing ? "Retrying payment" : "Retry payment"
                  }
                >
                  {isProcessing ? "Processing..." : "Retry Payment"}
                </Button>
              )}
            </div>
          </>
        )}
      </section>
    </Card>
  )
}

export default PaymentSummary


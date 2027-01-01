import { useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import ConfirmationDialog from "../../components/ui/ConfirmationDialog"
import Input from "../../components/ui/Input"
import PaymentChoices from "./PaymentChoices"
import Textarea from "../../components/ui/Textarea"
import { isApiError } from "../../lib/apiClient"
import {
  DEFAULT_CURRENCY,
  DEFAULT_TIMEZONE,
  formatCurrency,
  formatDateTime,
  formatMoney,
} from "../../lib/format"
import {
  calculateRemainingRefundableAmount,
  formatPaymentMethodLabel,
  formatPaymentTypeLabel,
  formatShortReference,
  getAppointmentPaymentSummary,
  recordPaymentRefund,
  type PaymentItem,
  type PaymentRefundItem,
  type RefundRecordResponse,
  type RefundStatus,
} from "./paymentsApi"

export interface RefundPaymentModalProps {
  isOpen: boolean
  businessId: string
  payment: PaymentItem | null
  /** Optional pre-loaded refund list for the payment's appointment to avoid an extra summary fetch. */
  existingRefunds?: readonly PaymentRefundItem[] | null
  timeZone?: string
  onClose: () => void
  onSuccess: (createdRefund: RefundRecordResponse) => void
}

interface FieldErrors {
  amount?: string
  status?: string
  reason?: string
}

const MAX_AMOUNT = 9_999_999_999.99
const MAX_REASON_LENGTH = 1000

const REFUND_STATUS_OPTIONS: { label: string; value: RefundStatus }[] = [
  { label: "Succeeded", value: "succeeded" },
  { label: "Pending", value: "pending" },
  { label: "Failed", value: "failed" },
]

function hasMoreThanTwoDecimals(raw: string): boolean {
  const trimmed = raw.trim()
  const decimalIndex = trimmed.indexOf(".")
  if (decimalIndex === -1) {
    return false
  }
  return trimmed.length - decimalIndex - 1 > 2
}

function mapApiValidationErrors(
  validationErrors?: Record<string, string[]>,
): FieldErrors {
  if (!validationErrors) {
    return {}
  }

  const mapped: FieldErrors = {}
  for (const [key, messages] of Object.entries(validationErrors)) {
    const first = messages[0]
    if (!first) {
      continue
    }

    switch (key.toLowerCase()) {
      case "amount":
        mapped.amount = first
        break
      case "status":
        mapped.status = first
        break
      case "reason":
        mapped.reason = first
        break
    }
  }

  return mapped
}

interface RefundPaymentDialogInstanceProps {
  isOpen: boolean
  businessId: string
  payment: PaymentItem
  existingRefunds?: readonly PaymentRefundItem[] | null
  timeZone: string
  onClose: () => void
  onSuccess: (createdRefund: RefundRecordResponse) => void
}

function RefundPaymentDialogInstance({
  isOpen,
  businessId,
  payment,
  existingRefunds = null,
  timeZone,
  onClose,
  onSuccess,
}: RefundPaymentDialogInstanceProps) {
  const hasPreloadedRefunds = Array.isArray(existingRefunds)
  const initialRefundable = hasPreloadedRefunds
    ? calculateRemainingRefundableAmount(payment, existingRefunds)
    : payment.paymentStatus === "succeeded"
      ? payment.amount.amount
      : 0

  const [fetchedRefunds, setFetchedRefunds] = useState<PaymentRefundItem[]>([])
  const [loadedSummaryKey, setLoadedSummaryKey] = useState<string | null>(null)

  const [amountInput, setAmountInput] = useState(
    initialRefundable > 0 ? initialRefundable.toFixed(2) : "",
  )
  const [hasEditedAmount, setHasEditedAmount] = useState(false)
  const [status, setStatus] = useState<RefundStatus>("succeeded")
  const [reason, setReason] = useState("")

  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const summaryFetchKey =
    !hasPreloadedRefunds && businessId && payment.appointmentId
      ? `${businessId}:${payment.appointmentId}:${payment.id}`
      : null

  useEffect(() => {
    if (!summaryFetchKey) {
      return
    }

    const controller = new AbortController()

    getAppointmentPaymentSummary(
      businessId,
      payment.appointmentId,
      controller.signal,
    )
      .then((summary) => {
        if (controller.signal.aborted) {
          return
        }

        setFetchedRefunds(summary.refunds)
        setLoadedSummaryKey(summaryFetchKey)

        const computedRemaining = calculateRemainingRefundableAmount(
          payment,
          summary.refunds,
        )
        if (!hasEditedAmount) {
          setAmountInput(
            computedRemaining > 0 ? computedRemaining.toFixed(2) : "",
          )
        }
      })
      .catch(() => {
        if (controller.signal.aborted) {
          return
        }

        setFetchedRefunds([])
        setLoadedSummaryKey(summaryFetchKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    businessId,
    hasEditedAmount,
    payment,
    summaryFetchKey,
  ])

  const loadingRefundHistory =
    Boolean(summaryFetchKey) && loadedSummaryKey !== summaryFetchKey

  const effectiveRefunds = useMemo<readonly PaymentRefundItem[]>(() => {
    if (hasPreloadedRefunds && existingRefunds) {
      return existingRefunds
    }
    if (summaryFetchKey && loadedSummaryKey === summaryFetchKey) {
      return fetchedRefunds
    }
    return []
  }, [
    existingRefunds,
    fetchedRefunds,
    hasPreloadedRefunds,
    loadedSummaryKey,
    summaryFetchKey,
  ])

  const paymentRefunds = useMemo(
    () => effectiveRefunds.filter((item) => item.paymentId === payment.id),
    [effectiveRefunds, payment.id],
  )

  const succeededRefundTotal = useMemo(
    () =>
      Math.round(
        paymentRefunds
          .filter((item) => item.status === "succeeded")
          .reduce((sum, item) => sum + item.amount.amount, 0) * 100,
      ) / 100,
    [paymentRefunds],
  )

  const pendingRefundTotal = useMemo(
    () =>
      Math.round(
        paymentRefunds
          .filter((item) => item.status === "pending")
          .reduce((sum, item) => sum + item.amount.amount, 0) * 100,
      ) / 100,
    [paymentRefunds],
  )

  const remainingRefundable = useMemo(
    () => calculateRemainingRefundableAmount(payment, effectiveRefunds),
    [effectiveRefunds, payment],
  )

  const currency = payment.amount.currency || DEFAULT_CURRENCY
  const isPaymentSucceeded = payment.paymentStatus === "succeeded"
  const hasKnownRefundCap = hasPreloadedRefunds || !loadingRefundHistory
  const isExhausted = isPaymentSucceeded && hasKnownRefundCap && remainingRefundable <= 0

  const paidTimestamp = formatDateTime(
    payment.paidAtUtc ?? payment.createdAtUtc,
    {
      timeZone,
      dateStyle: "medium",
      timeStyle: "short",
    },
  )

  const handleApplyAmountPreset = (preset: number) => {
    setAmountInput(preset.toFixed(2))
    setHasEditedAmount(true)
    setFieldErrors((prev) => ({ ...prev, amount: undefined }))
    setSubmitError(null)
  }

  const handleConfirmRefund = async () => {
    if (submitting) {
      return
    }

    if (!isPaymentSucceeded) {
      setSubmitError(
        `Cannot refund a ${payment.paymentStatus} payment. Only succeeded payments can be refunded.`,
      )
      return
    }

    const errors: FieldErrors = {}
    const trimmedAmount = amountInput.trim()
    const parsedAmount = Number(trimmedAmount)
    const trimmedReason = reason.trim()

    if (!trimmedAmount || !Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      errors.amount = "Refund amount must be greater than zero."
    } else if (
      parsedAmount > MAX_AMOUNT ||
      hasMoreThanTwoDecimals(trimmedAmount)
    ) {
      errors.amount = "Enter a valid refund amount with up to 2 decimal places."
    } else if (
      hasKnownRefundCap &&
      parsedAmount > remainingRefundable + 0.0001
    ) {
      errors.amount = `Refund amount exceeds the remaining refundable balance (${formatCurrency(remainingRefundable, { currency })}).`
    }

    if (trimmedReason.length > MAX_REASON_LENGTH) {
      errors.reason = `Refund reason must not exceed ${MAX_REASON_LENGTH} characters.`
    }

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      return
    }

    setFieldErrors({})
    setSubmitError(null)
    setSubmitting(true)

    try {
      const created = await recordPaymentRefund(businessId, payment.id, {
        amount: Math.round(parsedAmount * 100) / 100,
        status,
        reason: trimmedReason.length > 0 ? trimmedReason : null,
      })

      onSuccess(created)
    } catch (error: unknown) {
      if (isApiError(error)) {
        const mapped = mapApiValidationErrors(error.validationErrors)
        if (Object.keys(mapped).length > 0) {
          setFieldErrors(mapped)
        }

        const fallbackMessage =
          error.status === 403
            ? "You do not have permission to issue refunds in this workspace."
            : error.status === 409
              ? error.detail ||
                "This payment cannot be refunded in its current state."
              : error.detail ||
                error.message ||
                "Unable to record refund."

        setSubmitError(mapped.amount ?? fallbackMessage)
      } else {
        setSubmitError(
          "An unexpected error occurred while recording the refund.",
        )
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <ConfirmationDialog
      isOpen={isOpen}
      onClose={onClose}
      onConfirm={handleConfirmRefund}
      title="Issue Manual Refund"
      description="Record a full or partial refund against this payment."
      variant="danger"
      confirmText={submitting ? "Recording Refund..." : "Confirm Refund"}
      cancelText="Cancel"
      loading={submitting}
      disabled={
        submitting ||
        loadingRefundHistory ||
        !isPaymentSucceeded ||
        isExhausted
      }
      icon={
        <span
          className="material-symbols-outlined"
          style={{ fontSize: "20px" }}
          aria-hidden="true"
        >
          undo
        </span>
      }
    >
      <div className="space-y-4 pt-1">
        {submitError && (
          <Alert
            variant="error"
            title="Could not record refund"
            description={submitError}
          />
        )}

        {!isPaymentSucceeded && (
          <Alert
            variant="warning"
            title="Payment not eligible for refund"
            description={`This transaction is currently '${payment.paymentStatus}'. Only succeeded payments can be refunded.`}
          />
        )}

        {isExhausted && (
          <Alert
            variant="info"
            title="No refundable balance remaining"
            description="The full captured amount of this payment has already been refunded or reserved by pending refunds."
          />
        )}

        {/* Parent Payment & Refundable Cap Summary */}
        <div className="rounded-card border border-primary-border/60 bg-linear-to-br from-primary-soft/60 to-surface p-4 text-xs tabular-nums sm:text-sm">
          <div className="space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-on-surface-variant">Payment reference</span>
              <span className="font-mono text-xs font-semibold text-on-surface">
                {formatShortReference(payment.id, "PAY")} ·{" "}
                {formatPaymentTypeLabel(payment.paymentType)} (
                {formatPaymentMethodLabel(payment.paymentMethod)})
              </span>
            </div>

            {paidTimestamp && (
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-on-surface-variant">Recorded on</span>
                <span className="text-on-surface tabular-nums">
                  {paidTimestamp}
                </span>
              </div>
            )}

            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-on-surface-variant">Captured amount</span>
              <span className="font-semibold text-on-surface tabular-nums">
                {formatMoney(payment.amount)}
              </span>
            </div>

            {loadingRefundHistory ? (
              <p className="border-t border-outline-variant/60 pt-2 text-xs text-on-surface-variant">
                Checking prior refunds on this payment...
              </p>
            ) : (
              <>
                {succeededRefundTotal > 0 && (
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="text-on-surface-variant">
                      Already refunded
                    </span>
                    <span className="font-medium text-on-surface tabular-nums">
                      -{formatCurrency(succeededRefundTotal, { currency })}
                    </span>
                  </div>
                )}

                {pendingRefundTotal > 0 && (
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="text-on-surface-variant">
                      Reserved by pending refunds
                    </span>
                    <span className="font-medium text-on-surface tabular-nums">
                      -{formatCurrency(pendingRefundTotal, { currency })}
                    </span>
                  </div>
                )}

                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-outline-variant/60 pt-2">
                  <span className="font-medium text-on-surface">
                    Maximum refundable
                  </span>
                  <span className="font-bold text-primary tabular-nums">
                    {formatCurrency(remainingRefundable, { currency })}
                  </span>
                </div>

                {remainingRefundable > 0 && (
                  <div className="flex flex-wrap items-center gap-2 pt-1">
                    <span className="text-xs text-on-surface-variant">
                      Quick fill:
                    </span>
                    <button
                      type="button"
                      disabled={submitting}
                      onClick={() =>
                        handleApplyAmountPreset(remainingRefundable)
                      }
                      className="rounded-full border border-outline-variant bg-surface px-2.5 py-1 text-xs font-medium text-on-surface transition-colors hover:border-primary hover:text-primary"
                    >
                      Full refundable (
                      {formatCurrency(remainingRefundable, { currency })})
                    </button>
                    {remainingRefundable >= 2 && (
                      <button
                        type="button"
                        disabled={submitting}
                        onClick={() =>
                          handleApplyAmountPreset(
                            Math.round(remainingRefundable * 50) / 100,
                          )
                        }
                        className="rounded-full border border-outline-variant bg-surface px-2.5 py-1 text-xs font-medium text-on-surface transition-colors hover:border-primary hover:text-primary"
                      >
                        50% Partial (
                        {formatCurrency(
                          Math.round(remainingRefundable * 50) / 100,
                          { currency },
                        )}
                        )
                      </button>
                    )}
                  </div>
                )}
              </>
            )}
          </div>
        </div>

        <div className="space-y-3.5">
          <Input
            name="amount"
            type="number"
            inputMode="decimal"
            min="0.01"
            max={
              hasKnownRefundCap && remainingRefundable > 0
                ? remainingRefundable.toFixed(2)
                : undefined
            }
            step="0.01"
            required
            label={`Refund Amount (${currency})`}
            placeholder="0.00"
            value={amountInput}
            onChange={(event) => {
              setAmountInput(event.target.value)
              setHasEditedAmount(true)
              setFieldErrors((prev) => ({ ...prev, amount: undefined }))
            }}
            helperText={
              hasKnownRefundCap
                ? `Up to ${formatCurrency(remainingRefundable, { currency })} refundable`
                : `Recorded in ${currency}`
            }
            disabled={submitting || !isPaymentSucceeded || isExhausted}
            error={fieldErrors.amount}
          />

          <PaymentChoices
            name="status"
            label="Refund Status"
            value={status}
            onSelect={next => {
              setStatus(next)
              setFieldErrors((prev) => ({ ...prev, status: undefined }))
            }}
            options={REFUND_STATUS_OPTIONS}
            disabled={submitting || !isPaymentSucceeded || isExhausted}
            error={fieldErrors.status}
          />
        </div>

        <Textarea
          name="reason"
          label="Reason (Optional)"
          rows={3}
          maxLength={MAX_REASON_LENGTH}
          placeholder="Optional refund reason (e.g., customer cancelled within notice window, service adjustment)..."
          value={reason}
          onChange={(event) => {
            setReason(event.target.value)
            setFieldErrors((prev) => ({ ...prev, reason: undefined }))
          }}
          disabled={submitting || !isPaymentSucceeded || isExhausted}
          error={fieldErrors.reason}
        />
        <Alert
          variant="warning"
          title="Review the refund before confirming"
          description="This records a manual refund. Only successful refunds reduce the appointment’s net paid balance."
        />
      </div>
    </ConfirmationDialog>
  )
}

/**
 * Manual Refund Confirmation Modal (`M4-F06` / `T-M4F06-2` / `OLGAXBOOK-64`).
 * Built on `ConfirmationDialog` with refundable amount `Input` and optional reason `Textarea`.
 */
function RefundPaymentModal({
  isOpen,
  businessId,
  payment,
  existingRefunds = null,
  timeZone = DEFAULT_TIMEZONE,
  onClose,
  onSuccess,
}: RefundPaymentModalProps) {
  if (!isOpen || !payment) {
    return null
  }

  return (
    <RefundPaymentDialogInstance
      key={`${businessId}:${payment.id}:${existingRefunds ? existingRefunds.length : "auto"}`}
      isOpen={isOpen}
      businessId={businessId}
      payment={payment}
      existingRefunds={existingRefunds}
      timeZone={timeZone}
      onClose={onClose}
      onSuccess={onSuccess}
    />
  )
}

export default RefundPaymentModal

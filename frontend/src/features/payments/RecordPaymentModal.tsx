import { useEffect, useMemo, useState, type FormEvent } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import Modal from "../../components/ui/Modal"
import Select from "../../components/ui/Select"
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
  listAppointments,
  type AppointmentListItem,
} from "../appointments/appointmentsApi"
import {
  formatShortReference,
  getAppointmentPaymentSummary,
  recordPayment,
  type AppointmentPaymentSummary,
  type ManualPaymentMethod,
  type PaymentItem,
  type PaymentTransactionStatus,
  type PaymentType,
} from "./paymentsApi"

export interface RecordPaymentModalProps {
  isOpen: boolean
  businessId: string
  currency?: string
  timeZone?: string
  initialAppointmentId?: string | null
  initialAppointmentLabel?: string | null
  initialPaymentType?: PaymentType | null
  lockAppointment?: boolean
  onClose: () => void
  onSuccess: (createdPayment: PaymentItem) => void
}

interface FieldErrors {
  appointmentId?: string
  amount?: string
  currency?: string
  paymentType?: string
  paymentMethod?: string
  paymentStatus?: string
  providerReference?: string
  notes?: string
}

const MAX_AMOUNT = 9_999_999_999.99
const MAX_REFERENCE_LENGTH = 255
const MAX_NOTES_LENGTH = 1000

const PAYMENT_METHOD_OPTIONS: { label: string; value: ManualPaymentMethod }[] = [
  { label: "Cash", value: "cash" },
  { label: "Card Terminal", value: "cardTerminal" },
  { label: "Bank Transfer", value: "bankTransfer" },
]

const PAYMENT_TYPE_OPTIONS: { label: string; value: PaymentType }[] = [
  { label: "Full Payment", value: "full" },
  { label: "Deposit", value: "deposit" },
  { label: "Balance", value: "balance" },
]

const TRANSACTION_STATUS_OPTIONS: {
  label: string
  value: PaymentTransactionStatus
}[] = [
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
      case "appointmentid":
        mapped.appointmentId = first
        break
      case "amount":
        mapped.amount = first
        break
      case "currency":
        mapped.currency = first
        break
      case "paymenttype":
        mapped.paymentType = first
        break
      case "paymentmethod":
        mapped.paymentMethod = first
        break
      case "paymentstatus":
        mapped.paymentStatus = first
        break
      case "providerreference":
        mapped.providerReference = first
        break
      case "notes":
        mapped.notes = first
        break
    }
  }
  return mapped
}

interface RecordPaymentFormBodyProps {
  businessId: string
  currency: string
  timeZone: string
  initialAppointmentId?: string | null
  initialAppointmentLabel?: string | null
  initialPaymentType?: PaymentType | null
  lockAppointment: boolean
  onClose: () => void
  onSuccess: (createdPayment: PaymentItem) => void
}

function RecordPaymentFormBody({
  businessId,
  currency,
  timeZone,
  initialAppointmentId,
  initialAppointmentLabel,
  initialPaymentType,
  lockAppointment,
  onClose,
  onSuccess,
}: RecordPaymentFormBodyProps) {
  const shouldFetchAppointmentList = !(lockAppointment && initialAppointmentId)

  const [appointments, setAppointments] = useState<AppointmentListItem[]>([])
  const [loadedAppointmentsForBusiness, setLoadedAppointmentsForBusiness] =
    useState<string | null>(null)
  const [appointmentsError, setAppointmentsError] = useState<string | null>(null)

  const [appointmentId, setAppointmentId] = useState(initialAppointmentId ?? "")
  const [paymentMethod, setPaymentMethod] = useState<ManualPaymentMethod>("cash")
  const [paymentType, setPaymentType] = useState<PaymentType>(
    initialPaymentType ?? "full",
  )
  const [hasExplicitType, setHasExplicitType] = useState(
    Boolean(initialPaymentType),
  )
  const [paymentStatus, setPaymentStatus] =
    useState<PaymentTransactionStatus>("succeeded")
  const [amountInput, setAmountInput] = useState("")
  const [hasEditedAmount, setHasEditedAmount] = useState(false)
  const [providerReference, setProviderReference] = useState("")
  const [notes, setNotes] = useState("")

  const [appointmentSummary, setAppointmentSummary] =
    useState<AppointmentPaymentSummary | null>(null)
  const [loadedSummaryKey, setLoadedSummaryKey] = useState<string | null>(null)

  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  useEffect(() => {
    if (!businessId || !shouldFetchAppointmentList) {
      return
    }

    const controller = new AbortController()

    listAppointments(
      businessId,
      {
        page: 1,
        pageSize: 50,
        sortBy: "startsAtUtc",
        sortDirection: "desc",
      },
      controller.signal,
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setAppointments(response.items)
        setAppointmentsError(null)
        setLoadedAppointmentsForBusiness(businessId)

        if (!initialAppointmentId && response.items.length > 0) {
          setAppointmentId((prev) => prev || (response.items[0]?.id ?? ""))
        }
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to load workspace appointments."
        setAppointmentsError(message)
        setLoadedAppointmentsForBusiness(businessId)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, initialAppointmentId, shouldFetchAppointmentList])

  const summaryRequestKey =
    businessId && appointmentId ? `${businessId}:${appointmentId}` : null

  useEffect(() => {
    if (!summaryRequestKey) {
      return
    }

    const controller = new AbortController()

    getAppointmentPaymentSummary(businessId, appointmentId, controller.signal)
      .then((summary) => {
        if (controller.signal.aborted) {
          return
        }

        setAppointmentSummary(summary)
        setLoadedSummaryKey(summaryRequestKey)

        const suggestedRemaining = summary.remainingBalance?.amount
        if (
          !hasEditedAmount &&
          typeof suggestedRemaining === "number" &&
          suggestedRemaining > 0
        ) {
          if (initialPaymentType === "deposit") {
            const halfRemaining = Math.round(suggestedRemaining * 50) / 100
            const suggestedDeposit =
              halfRemaining >= 0.01 ? halfRemaining : suggestedRemaining
            setAmountInput(suggestedDeposit.toFixed(2))
          } else {
            setAmountInput(suggestedRemaining.toFixed(2))
            if (!hasExplicitType && summary.paidAmount.amount > 0) {
              setPaymentType("balance")
            }
          }
        }
      })
      .catch(() => {
        if (controller.signal.aborted) {
          return
        }

        setAppointmentSummary(null)
        setLoadedSummaryKey(summaryRequestKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    appointmentId,
    businessId,
    hasEditedAmount,
    hasExplicitType,
    initialPaymentType,
    summaryRequestKey,
  ])

  const loadingAppointments =
    shouldFetchAppointmentList &&
    Boolean(businessId) &&
    loadedAppointmentsForBusiness !== businessId
  const loadingSummary =
    Boolean(summaryRequestKey) && loadedSummaryKey !== summaryRequestKey

  const effectiveCurrency =
    appointmentSummary?.totalAmount.currency ||
    appointments.find((item) => item.id === appointmentId)?.totalAmount
      .currency ||
    currency ||
    DEFAULT_CURRENCY

  const appointmentOptions = useMemo(() => {
    const options = appointments.map((item) => {
      const ref = formatShortReference(item.id)
      const serviceTitle =
        item.services.map((svc) => svc.serviceName).join(", ") || "Appointment"
      const dateStr = formatDateTime(item.startsAtUtc, {
        timeZone: item.businessTimeZoneId || timeZone,
        dateStyle: "medium",
        timeStyle: "short",
      })
      const totalStr = formatMoney(item.totalAmount)
      return {
        value: item.id,
        label: `${ref} · ${item.customer.fullName} · ${serviceTitle} (${dateStr}) — ${totalStr}`,
      }
    })

    if (
      initialAppointmentId &&
      !options.some((opt) => opt.value === initialAppointmentId)
    ) {
      options.unshift({
        value: initialAppointmentId,
        label:
          initialAppointmentLabel?.trim() ||
          `Appointment ${formatShortReference(initialAppointmentId, "APT")}`,
      })
    }

    return options
  }, [
    appointments,
    initialAppointmentId,
    initialAppointmentLabel,
    timeZone,
  ])

  const activeSummary =
    loadedSummaryKey === summaryRequestKey ? appointmentSummary : null
  const remainingAmount = activeSummary?.remainingBalance?.amount ?? null

  const handleSelectAppointment = (nextAppointmentId: string) => {
    setAppointmentId(nextAppointmentId)
    setHasEditedAmount(false)
    setFieldErrors((prev) => ({
      ...prev,
      appointmentId: undefined,
      amount: undefined,
    }))
  }

  const handleApplyAmountPreset = (
    presetAmount: number,
    presetType: PaymentType,
  ) => {
    setAmountInput(presetAmount.toFixed(2))
    setPaymentType(presetType)
    setHasExplicitType(true)
    setHasEditedAmount(true)
    setFieldErrors((prev) => ({ ...prev, amount: undefined }))
  }

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    if (submitting) {
      return
    }

    const errors: FieldErrors = {}
    const trimmedAppointmentId = appointmentId.trim()
    const trimmedAmount = amountInput.trim()
    const parsedAmount = Number(trimmedAmount)
    const trimmedRef = providerReference.trim()
    const trimmedNotes = notes.trim()

    if (!trimmedAppointmentId) {
      errors.appointmentId = "Please select an appointment."
    }

    if (!trimmedAmount || !Number.isFinite(parsedAmount) || parsedAmount <= 0) {
      errors.amount = "Payment amount must be greater than zero."
    } else if (
      parsedAmount > MAX_AMOUNT ||
      hasMoreThanTwoDecimals(trimmedAmount)
    ) {
      errors.amount = "Enter a valid amount with up to 2 decimal places."
    } else if (
      (paymentStatus === "succeeded" || paymentStatus === "pending") &&
      remainingAmount !== null &&
      parsedAmount > remainingAmount + 0.0001
    ) {
      errors.amount = `Amount exceeds remaining payable balance (${formatCurrency(remainingAmount, { currency: effectiveCurrency })}).`
    }

    if (trimmedRef.length > MAX_REFERENCE_LENGTH) {
      errors.providerReference = `Reference must not exceed ${MAX_REFERENCE_LENGTH} characters.`
    }

    if (trimmedNotes.length > MAX_NOTES_LENGTH) {
      errors.notes = `Notes must not exceed ${MAX_NOTES_LENGTH} characters.`
    }

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      return
    }

    setFieldErrors({})
    setSubmitError(null)
    setSubmitting(true)

    try {
      const created = await recordPayment(businessId, {
        appointmentId: trimmedAppointmentId,
        amount: Math.round(parsedAmount * 100) / 100,
        currency: effectiveCurrency,
        paymentType,
        paymentMethod,
        paymentStatus,
        providerReference: trimmedRef.length > 0 ? trimmedRef : null,
        notes: trimmedNotes.length > 0 ? trimmedNotes : null,
      })

      onSuccess(created)
    } catch (error: unknown) {
      if (isApiError(error)) {
        const mapped = mapApiValidationErrors(error.validationErrors)
        if (Object.keys(mapped).length > 0) {
          setFieldErrors(mapped)
        }
        setSubmitError(
          mapped.currency ||
            error.detail ||
            error.message ||
            "Unable to record payment.",
        )
      } else {
        setSubmitError(
          "An unexpected error occurred while recording the payment.",
        )
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <form
      id="record-payment-form"
      onSubmit={handleSubmit}
      className="space-y-4"
      noValidate
    >
      {submitError && (
        <Alert
          variant="error"
          title="Could not record payment"
          description={submitError}
        />
      )}

      {appointmentsError && (
        <Alert
          variant="warning"
          title="Could not load appointment list"
          description={appointmentsError}
        />
      )}

      <Select
        name="appointmentId"
        label="Appointment"
        required
        value={appointmentId}
        onChange={(event) => handleSelectAppointment(event.target.value)}
        options={appointmentOptions}
        placeholder={
          loadingAppointments
            ? "Loading appointments..."
            : appointmentOptions.length === 0
              ? "No appointments available in this workspace"
              : "Select an appointment"
        }
        disabled={
          submitting ||
          lockAppointment ||
          loadingAppointments ||
          appointmentOptions.length === 0
        }
        error={fieldErrors.appointmentId}
      />

      {appointmentId && (
        <div className="rounded-control border border-outline-variant/70 bg-surface-container-low/65 p-3.5 text-xs sm:text-sm">
          {loadingSummary ? (
            <p className="text-on-surface-variant">
              Loading appointment balance summary...
            </p>
          ) : activeSummary ? (
            <div className="space-y-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-on-surface-variant">
                  Appointment total
                </span>
                <span className="font-semibold text-on-surface tabular-nums">
                  {formatMoney(activeSummary.totalAmount)}
                </span>
              </div>
              {activeSummary.depositPaidAmount.amount > 0 && (
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-on-surface-variant">
                    Deposit collected (part of total)
                  </span>
                  <span className="font-medium text-on-surface tabular-nums">
                    {formatMoney(activeSummary.depositPaidAmount)}
                  </span>
                </div>
              )}
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-on-surface-variant">
                  Net settled so far
                </span>
                <span className="font-medium text-on-surface tabular-nums">
                  {formatMoney(activeSummary.paidAmount)}
                </span>
              </div>
              {remainingAmount !== null && (
                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-outline-variant/60 pt-2">
                  <span className="font-medium text-on-surface">
                    Remaining balance
                  </span>
                  <span className="font-bold text-primary tabular-nums">
                    {formatCurrency(remainingAmount, {
                      currency: effectiveCurrency,
                    })}
                  </span>
                </div>
              )}

              {remainingAmount !== null && remainingAmount > 0 && (
                <div className="flex flex-wrap items-center gap-2 pt-1">
                  <span className="text-xs text-on-surface-variant">
                    Quick fill:
                  </span>
                  <button
                    type="button"
                    disabled={submitting}
                    onClick={() =>
                      handleApplyAmountPreset(
                        remainingAmount,
                        activeSummary.paidAmount.amount > 0
                          ? "balance"
                          : "full",
                      )
                    }
                    className="rounded-full border border-outline-variant bg-surface px-2.5 py-1 text-xs font-medium text-on-surface transition-colors hover:border-primary hover:text-primary"
                  >
                    {activeSummary.paidAmount.amount > 0
                      ? "Remaining balance"
                      : "Full total"}{" "}
                    (
                    {formatCurrency(remainingAmount, {
                      currency: effectiveCurrency,
                    })}
                    )
                  </button>
                  {remainingAmount >= 2 && (
                    <button
                      type="button"
                      disabled={submitting}
                      onClick={() =>
                        handleApplyAmountPreset(
                          Math.round(remainingAmount * 50) / 100,
                          "deposit",
                        )
                      }
                      className="rounded-full border border-outline-variant bg-surface px-2.5 py-1 text-xs font-medium text-on-surface transition-colors hover:border-primary hover:text-primary"
                    >
                      50% Deposit (
                      {formatCurrency(
                        Math.round(remainingAmount * 50) / 100,
                        { currency: effectiveCurrency },
                      )}
                      )
                    </button>
                  )}
                </div>
              )}
            </div>
          ) : (
            <p className="text-on-surface-variant">
              Enter payment details in {effectiveCurrency}.
            </p>
          )}
        </div>
      )}

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Select
          name="paymentMethod"
          label="Payment Method"
          required
          value={paymentMethod}
          onChange={(event) => {
            setPaymentMethod(event.target.value as ManualPaymentMethod)
            setFieldErrors((prev) => ({ ...prev, paymentMethod: undefined }))
          }}
          options={PAYMENT_METHOD_OPTIONS}
          disabled={submitting}
          error={fieldErrors.paymentMethod}
        />

        <Select
          name="paymentType"
          label="Payment Type"
          required
          value={paymentType}
          onChange={(event) => {
            setPaymentType(event.target.value as PaymentType)
            setHasExplicitType(true)
            setFieldErrors((prev) => ({ ...prev, paymentType: undefined }))
          }}
          options={PAYMENT_TYPE_OPTIONS}
          disabled={submitting}
          error={fieldErrors.paymentType}
        />
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Input
          name="amount"
          type="number"
          inputMode="decimal"
          min="0.01"
          step="0.01"
          required
          label={`Amount (${effectiveCurrency})`}
          placeholder="0.00"
          value={amountInput}
          onChange={(event) => {
            setAmountInput(event.target.value)
            setHasEditedAmount(true)
            setFieldErrors((prev) => ({ ...prev, amount: undefined }))
          }}
          helperText={
            paymentType === "deposit"
              ? `Deposit is part of the appointment total (${effectiveCurrency}), never an added fee.`
              : `Recorded in workspace currency (${effectiveCurrency})`
          }
          disabled={submitting}
          error={fieldErrors.amount}
        />

        <Select
          name="paymentStatus"
          label="Transaction Status"
          required
          value={paymentStatus}
          onChange={(event) => {
            setPaymentStatus(event.target.value as PaymentTransactionStatus)
            setFieldErrors((prev) => ({ ...prev, paymentStatus: undefined }))
          }}
          options={TRANSACTION_STATUS_OPTIONS}
          disabled={submitting}
          error={fieldErrors.paymentStatus}
        />
      </div>

      <Input
        name="providerReference"
        label="Reference (Optional)"
        placeholder="e.g., Receipt #1042, POS terminal slip, or bank transfer ref"
        maxLength={MAX_REFERENCE_LENGTH}
        value={providerReference}
        onChange={(event) => {
          setProviderReference(event.target.value)
          setFieldErrors((prev) => ({ ...prev, providerReference: undefined }))
        }}
        disabled={submitting}
        error={fieldErrors.providerReference}
      />

      <Textarea
        name="notes"
        label="Notes (Optional)"
        rows={3}
        maxLength={MAX_NOTES_LENGTH}
        placeholder="Optional front-desk or payment collection notes..."
        value={notes}
        onChange={(event) => {
          setNotes(event.target.value)
          setFieldErrors((prev) => ({ ...prev, notes: undefined }))
        }}
        disabled={submitting}
        error={fieldErrors.notes}
      />

      <div className="flex flex-wrap items-center justify-end gap-2.5 border-t border-outline-variant/60 pt-4">
        <Button
          type="button"
          variant="outline"
          disabled={submitting}
          onClick={onClose}
        >
          Cancel
        </Button>
        <Button
          type="submit"
          variant="primary"
          loading={submitting}
          disabled={submitting || appointmentOptions.length === 0}
        >
          {submitting
            ? "Recording..."
            : paymentType === "deposit"
              ? "Record Deposit"
              : paymentType === "balance"
                ? "Record Balance"
                : "Record Payment"}
        </Button>
      </div>
    </form>
  )
}

/**
 * Modal for recording manual cash, card terminal, or bank transfer payments (`M4-F04` / `M4-F05` / `OLGAXBOOK-61` & `62`).
 */
function RecordPaymentModal({
  isOpen,
  businessId,
  currency = DEFAULT_CURRENCY,
  timeZone = DEFAULT_TIMEZONE,
  initialAppointmentId = null,
  initialAppointmentLabel = null,
  initialPaymentType = null,
  lockAppointment = false,
  onClose,
  onSuccess,
}: RecordPaymentModalProps) {
  const modalTitle =
    initialPaymentType === "deposit"
      ? "Record Deposit Payment"
      : initialPaymentType === "balance"
        ? "Record Balance Payment"
        : "Record Manual Payment"

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={modalTitle}
      description="Record an offline cash, card terminal, or bank transfer payment against this appointment."
      size="md"
    >
      {isOpen && (
        <RecordPaymentFormBody
          key={`${businessId}:${initialAppointmentId ?? "select"}:${initialPaymentType ?? "auto"}`}
          businessId={businessId}
          currency={currency}
          timeZone={timeZone}
          initialAppointmentId={initialAppointmentId}
          initialAppointmentLabel={initialAppointmentLabel}
          initialPaymentType={initialPaymentType}
          lockAppointment={lockAppointment}
          onClose={onClose}
          onSuccess={onSuccess}
        />
      )}
    </Modal>
  )
}

export default RecordPaymentModal

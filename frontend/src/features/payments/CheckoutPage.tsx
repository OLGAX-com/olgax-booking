import { useEffect, useState } from "react"
import { Link, useNavigate, useParams, useSearchParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import { FadeIn } from "../../components/motion"
import Alert from "../../components/ui/Alert"
import AppointmentStatus, {
  type AppointmentStatusType,
} from "../../components/ui/AppointmentStatus"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import Divider from "../../components/ui/Divider"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import PaymentSummary from "../../components/ui/PaymentSummary"
import { isApiError } from "../../lib/apiClient"
import {
  formatDateTime,
  formatMoney,
  formatTimestampDate,
  formatTimestampTime,
} from "../../lib/format"
import { formatDurationLabel } from "../booking/bookingWizardTypes"
import { isUuid } from "../booking/publicBookingApi"
import {
  buildPublicPaymentResultPath,
  completeSandboxCheckoutSession,
  createCheckoutSession,
  getCheckoutSessionStatus,
  getPublicCheckoutOverview,
  type CheckoutPaymentOptionDto,
  type CheckoutSessionDto,
  type PublicCheckoutOverviewResponse,
} from "./checkoutApi"
import {
  formatPaymentMethodLabel,
  formatPaymentTypeLabel,
  formatShortReference,
  getTransactionStatusBadgeMeta,
  toUiPaymentSummaryStatus,
  type PaymentType,
} from "./paymentsApi"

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

function createAttemptIdempotencyKey(
  appointmentId: string,
  paymentType: PaymentType,
  txCount: number,
  latestSessionTag: string,
  nonce: number,
): string {
  return `chk-${appointmentId.slice(0, 8)}-${paymentType}-t${txCount}-${latestSessionTag}-a${nonce}`
}

/**
 * Figma `(I05)` Customer Payment / Deposit Checkout (`Node ID: 89:4650`, `T-M4P01-1`).
 * Displays server-calculated LKR deposit and full/balance payment options, creates
 * verified gateway checkout sessions (`Pending`), and reconciles payment status strictly
 * through HMAC-verified webhook settlements.
 */
function CheckoutPage() {
  const { businessId = "", appointmentId = "" } = useParams<{
    businessId: string
    appointmentId: string
  }>()
  const [searchParams, setSearchParams] = useSearchParams()
  const navigate = useNavigate()

  const validBusinessId = isUuid(businessId) ? businessId.trim() : null
  const validAppointmentId = isUuid(appointmentId) ? appointmentId.trim() : null
  const urlSessionIdParam = searchParams.get("sessionId")?.trim() ?? ""
  const validUrlSessionId = isUuid(urlSessionIdParam) ? urlSessionIdParam : null

  const [overview, setOverview] =
    useState<PublicCheckoutOverviewResponse | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const [selectedPaymentType, setSelectedPaymentType] =
    useState<PaymentType | null>(null)
  const [activeSessionState, setActiveSessionState] =
    useState<CheckoutSessionDto | null>(null)
  const [isChoosingOption, setIsChoosingOption] = useState(false)
  const [attemptNonce, setAttemptNonce] = useState(1)

  const [cardholderName, setCardholderName] = useState("")
  const [cardNumber, setCardNumber] = useState("4242 •••• •••• 4242")
  const [cardExpiry, setCardExpiry] = useState("08/29")
  const [cardCvc, setCardCvc] = useState("424")

  const [isCreatingSession, setIsCreatingSession] = useState(false)
  const [isCompletingPayment, setIsCompletingPayment] = useState(false)
  const [isRefreshingStatus, setIsRefreshingStatus] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)
  const [settledReceipt, setSettledReceipt] = useState<{
    sessionId: string
    providerSessionId: string
    paymentType: PaymentType
    amountLabel: string
  } | null>(null)

  const requestKey =
    validBusinessId && validAppointmentId
      ? `${validBusinessId}:${validAppointmentId}:${validUrlSessionId ?? "latest"}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey || !validBusinessId || !validAppointmentId) {
      return
    }

    const controller = new AbortController()

    Promise.all([
      getPublicCheckoutOverview(
        validBusinessId,
        validAppointmentId,
        controller.signal,
      ),
      validUrlSessionId
        ? getCheckoutSessionStatus(
            validBusinessId,
            validAppointmentId,
            validUrlSessionId,
            controller.signal,
          ).catch(() => null)
        : Promise.resolve(null),
    ])
      .then(([loadedOverview, queriedSession]) => {
        if (controller.signal.aborted) {
          return
        }

        setOverview(loadedOverview)
        if (queriedSession) {
          setActiveSessionState(queriedSession)
        }
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        if (isApiError(error) && error.status === 404) {
          setLoadError(
            "This appointment checkout link could not be found or is no longer active.",
          )
        } else {
          setLoadError(
            isApiError(error)
              ? error.detail || error.message
              : "Unable to load payment checkout details. Please try again.",
          )
        }
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [requestKey, validAppointmentId, validBusinessId, validUrlSessionId])

  const isLoading = Boolean(requestKey) && loadedKey !== requestKey

  const paymentOptions: CheckoutPaymentOptionDto[] =
    overview?.paymentOptions ?? []

  const effectivePaymentType: PaymentType | null =
    selectedPaymentType &&
    paymentOptions.some((opt) => opt.paymentType === selectedPaymentType)
      ? selectedPaymentType
      : (paymentOptions.find((opt) => opt.isRecommended)?.paymentType ??
        paymentOptions[0]?.paymentType ??
        null)

  const selectedOption =
    paymentOptions.find((opt) => opt.paymentType === effectivePaymentType) ??
    null

  const resolvedSession: CheckoutSessionDto | null =
    activeSessionState &&
    activeSessionState.appointmentId === validAppointmentId
      ? activeSessionState
      : (overview?.activeSession ?? null)

  const openSession =
    !isChoosingOption &&
    resolvedSession &&
    resolvedSession.sessionStatus === "open" &&
    resolvedSession.paymentStatus === "pending"
      ? resolvedSession
      : null

  const effectiveCardholder =
    cardholderName.trim().length > 0
      ? cardholderName
      : (overview?.customerName ?? "")

  const handleSelectOption = (paymentType: PaymentType) => {
    setSelectedPaymentType(paymentType)
    setAttemptNonce((n) => n + 1)
    setActionError(null)
  }

  const handleStartCheckoutSession = async () => {
    if (
      isCreatingSession ||
      !validBusinessId ||
      !validAppointmentId ||
      !selectedOption
    ) {
      return
    }

    setIsCreatingSession(true)
    setActionError(null)
    setSettledReceipt(null)

    try {
      const txCount = overview?.recentTransactions.length ?? 0
      const latestSessionTag =
        overview?.activeSession?.sessionId.slice(0, 6) ?? "init"
      const idempotencyKey = createAttemptIdempotencyKey(
        validAppointmentId,
        selectedOption.paymentType,
        txCount,
        latestSessionTag,
        attemptNonce,
      )

      const returnUrl =
        typeof window !== "undefined"
          ? `${window.location.origin}${buildPublicPaymentResultPath(validBusinessId, validAppointmentId)}`
          : undefined

      const created = await createCheckoutSession(
        validBusinessId,
        validAppointmentId,
        {
          paymentType: selectedOption.paymentType,
          idempotencyKey,
          returnUrl,
        },
      )

      setActiveSessionState(created)
      setIsChoosingOption(false)
      const nextParams = new URLSearchParams(searchParams)
      nextParams.set("sessionId", created.sessionId)
      setSearchParams(nextParams, { replace: true })
      setReloadNonce((n) => n + 1)
    } catch (error: unknown) {
      setAttemptNonce((n) => n + 1)
      setActionError(
        isApiError(error)
          ? error.detail || error.message
          : "Unable to initiate online checkout session. Please try again.",
      )
    } finally {
      setIsCreatingSession(false)
    }
  }

  const handleCompleteSandboxPayment = async (
    outcome: "succeeded" | "failed",
  ) => {
    if (
      isCompletingPayment ||
      !validBusinessId ||
      !validAppointmentId ||
      !openSession ||
      !openSession.clientToken
    ) {
      return
    }

    setIsCompletingPayment(true)
    setActionError(null)

    try {
      const digitsOnly = cardNumber.replace(/\D/g, "")
      const last4 = digitsOnly.length >= 4 ? digitsOnly.slice(-4) : "4242"

      const updated = await completeSandboxCheckoutSession(
        validBusinessId,
        validAppointmentId,
        openSession.sessionId,
        {
          outcome,
          clientToken: openSession.clientToken,
          cardLast4: last4,
        },
      )

      setActiveSessionState(updated)
      setAttemptNonce((n) => n + 1)

      navigate(
        buildPublicPaymentResultPath(
          validBusinessId,
          validAppointmentId,
          updated.sessionId,
        ),
      )
      return
    } catch (error: unknown) {
      setActionError(
        isApiError(error)
          ? error.detail || error.message
          : "Unable to process payment verification. Please try again.",
      )
    } finally {
      setIsCompletingPayment(false)
    }
  }

  const handleRefreshVerifiedStatus = async () => {
    if (isRefreshingStatus || !validBusinessId || !validAppointmentId) {
      return
    }

    setIsRefreshingStatus(true)
    setActionError(null)

    try {
      if (openSession) {
        const refreshedSession = await getCheckoutSessionStatus(
          validBusinessId,
          validAppointmentId,
          openSession.sessionId,
        )
        setActiveSessionState(refreshedSession)
      }
      setReloadNonce((n) => n + 1)
    } catch (error: unknown) {
      setActionError(
        isApiError(error)
          ? error.detail || error.message
          : "Unable to refresh verified payment status.",
      )
    } finally {
      setIsRefreshingStatus(false)
    }
  }

  const latestTx = overview?.recentTransactions[0] ?? null
  const summaryStatus = toUiPaymentSummaryStatus(overview?.paymentStatus)

  return (
    <div className="flex min-h-screen flex-col bg-linear-to-b from-primary-soft/60 via-background to-background tabular-nums">
      {/* Public Checkout Brand Header */}
      <header className="border-b border-primary-border/60 bg-surface">
        <PageContainer className="flex flex-wrap items-center justify-between gap-3 py-4">
          <div className="space-y-0.5">
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">
              Olgax Book • {overview?.businessName ?? "Online Checkout"}
            </p>
            <h1 className="text-2xl font-bold tracking-tight text-on-surface">
              Complete your payment
            </h1>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-1 text-xs font-semibold text-primary">
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "15px" }}
                aria-hidden="true"
              >
                verified_user
              </span>
              Online checkout
            </span>

            {validBusinessId && (
              <Link
                to={`/book/${validBusinessId}`}
                className="inline-flex items-center gap-1 rounded-control border border-outline-variant px-3 py-1.5 text-xs font-semibold text-on-surface transition-colors hover:bg-surface-container-low"
              >
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "15px" }}
                  aria-hidden="true"
                >
                  arrow_back
                </span>
                Booking Page
              </Link>
            )}
          </div>
        </PageContainer>
      </header>

      <main className="flex-1">
        <PageContainer className="py-5 sm:py-8">
          {!validBusinessId || !validAppointmentId ? (
            <Alert
              variant="error"
              title="Invalid checkout link"
              description="A valid business ID and appointment reference are required to load online payment checkout."
            />
          ) : isLoading && !overview ? (
            <LoadingState
              variant="skeleton"
              title="Calculating verified LKR checkout summary..."
              size="md"
            />
          ) : loadError || !overview ? (
            <Alert
              variant="error"
              title="Unable to load checkout"
              description={
                loadError ?? "Checkout details are currently unavailable."
              }
              actionLabel="Retry"
              onAction={() => setReloadNonce((n) => n + 1)}
            />
          ) : (
            <FadeIn className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1fr)_380px]">
              {/* Left Column: Deposit / Full Selection, Gateway Session & Transaction History */}
              <div className="min-w-0 space-y-6">
                {/* Verified Webhook Settlement Banner */}
                {settledReceipt && (
                  <Alert
                    variant="success"
                    title="Online payment verified and recorded!"
                    description={`Your ${formatPaymentTypeLabel(settledReceipt.paymentType).toLowerCase()} of ${settledReceipt.amountLabel} was cryptographically verified via provider webhook (Reference: ${settledReceipt.providerSessionId}).`}
                  />
                )}

                {actionError && (
                  <Alert
                    variant="error"
                    title="Checkout notice"
                    description={actionError}
                  />
                )}

                {/* Fully Paid / Ineligible State Card */}
                {!overview.isCheckoutEligible && !openSession ? (
                  <Card
                    variant="outlined"
                    padding="lg"
                    className="space-y-4 shadow-[var(--shadow-card)]"
                  >
                    <div className="flex items-start gap-3.5">
                      <span
                        className={[
                          "flex size-11 shrink-0 items-center justify-center rounded-full",
                          overview.paymentStatus === "paid"
                            ? "bg-primary-soft text-primary"
                            : "bg-surface-container text-on-surface-variant",
                        ].join(" ")}
                        aria-hidden="true"
                      >
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "24px" }}
                        >
                          {overview.paymentStatus === "paid"
                            ? "check_circle"
                            : "info"}
                        </span>
                      </span>

                      <div className="space-y-1">
                        <h2 className="text-lg font-semibold text-on-surface">
                          {overview.paymentStatus === "paid"
                            ? "Appointment Paid in Full"
                            : "Online Checkout Unavailable"}
                        </h2>
                        <p className="text-sm text-on-surface-variant">
                          {overview.ineligibleReason ??
                            "No remaining online payment is due for this appointment."}
                        </p>
                      </div>
                    </div>

                    <Divider />

                    <div className="flex flex-wrap items-center justify-between gap-3">
                      <div className="text-xs text-on-surface-variant">
                        Booking Reference:{" "}
                        <code className="font-mono font-semibold text-on-surface">
                          {formatShortReference(overview.appointmentId, "APT")}
                        </code>
                      </div>

                      <Link
                        to={`/book/${overview.businessId}`}
                        className="inline-flex items-center gap-1.5 rounded-control bg-primary px-4 py-2 text-sm font-semibold text-white transition-colors hover:bg-primary-container"
                      >
                        Book Another Appointment
                      </Link>
                    </div>
                  </Card>
                ) : openSession ? (
                  /* Active Verified Gateway Session Step */
                  <Card
                    variant="outlined"
                    padding="lg"
                    className="space-y-5 border-primary-border/60 shadow-[var(--shadow-card)]"
                  >
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div className="space-y-1">
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "14px" }}
                            aria-hidden="true"
                          >
                            lock
                          </span>
                          {openSession.providerDisplayName}
                        </span>
                        <h2 className="text-2xl font-bold tracking-tight text-on-surface">
                          Complete {formatPaymentTypeLabel(openSession.paymentType)}
                        </h2>
                        <p className="text-xs text-on-surface-variant">
                          Session{" "}
                          <code className="font-mono text-on-surface">
                            {openSession.providerSessionId}
                          </code>{" "}
                          • Expires{" "}
                          {formatDateTime(openSession.expiresAtUtc, {
                            timeZone: overview.businessTimeZoneId,
                          })}
                        </p>
                      </div>

                      <Badge variant="info" size="sm">
                        Awaiting Webhook Confirmation
                      </Badge>
                    </div>

                    <div className="flex flex-wrap items-baseline justify-between gap-3 rounded-control border border-primary-border/80 bg-primary-soft/45 p-4">
                      <div>
                        <p className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                          Verified Session Charge ({openSession.amount.currency})
                        </p>
                        <p className="text-xs text-on-surface-variant">
                          Payment remains Pending until verified by signed gateway webhook
                        </p>
                      </div>
                      <p className="text-2xl font-bold text-primary tabular-nums">
                        {formatMoney(openSession.amount)}
                      </p>
                    </div>

                    {overview.sandboxMode && openSession.clientToken ? (
                      <div className="space-y-4 rounded-card border border-outline-variant/75 bg-surface-container-low/35 p-4 sm:p-5">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <h3 className="flex items-center gap-1.5 text-sm font-semibold text-on-surface">
                            <span
                              className="material-symbols-outlined text-primary"
                              style={{ fontSize: "18px" }}
                              aria-hidden="true"
                            >
                              credit_card
                            </span>
                            Card Details (Sandbox Gateway)
                          </h3>
                          <Badge variant="default" size="sm">
                            Test Mode • LKR
                          </Badge>
                        </div>

                        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                          <div className="sm:col-span-2">
                            <Input
                              name="cardholderName"
                              label="Cardholder Name"
                              value={effectiveCardholder}
                              disabled={isCompletingPayment}
                              onChange={(event) =>
                                setCardholderName(event.target.value)
                              }
                            />
                          </div>

                          <div className="sm:col-span-2">
                            <Input
                              name="cardNumber"
                              label="Card Number"
                              value={cardNumber}
                              disabled={isCompletingPayment}
                              helperText="Sandbox test card • dispatches a real HMAC-SHA256 signed provider webhook."
                              onChange={(event) =>
                                setCardNumber(event.target.value)
                              }
                            />
                          </div>

                          <Input
                            name="cardExpiry"
                            label="Expiry (MM/YY)"
                            value={cardExpiry}
                            disabled={isCompletingPayment}
                            onChange={(event) =>
                              setCardExpiry(event.target.value)
                            }
                          />

                          <Input
                            name="cardCvc"
                            label="CVC"
                            value={cardCvc}
                            disabled={isCompletingPayment}
                            onChange={(event) => setCardCvc(event.target.value)}
                          />
                        </div>

                        <div className="flex flex-wrap items-center justify-between gap-3 pt-2">
                          <div className="flex flex-wrap items-center gap-2">
                            {paymentOptions.length > 1 && (
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                disabled={isCompletingPayment}
                                onClick={() => {
                                  setIsChoosingOption(true)
                                  setAttemptNonce((n) => n + 1)
                                  setActionError(null)
                                }}
                              >
                                Change Option
                              </Button>
                            )}

                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              disabled={isCompletingPayment}
                              onClick={() => {
                                void handleCompleteSandboxPayment("failed")
                              }}
                            >
                              Simulate Declined Card
                            </Button>
                          </div>

                          <Button
                            type="button"
                            variant="primary"
                            size="md"
                            loading={isCompletingPayment}
                            disabled={isCompletingPayment}
                            onClick={() => {
                              void handleCompleteSandboxPayment("succeeded")
                            }}
                            icon={
                              <span
                                className="material-symbols-outlined"
                                style={{ fontSize: "18px" }}
                              >
                                lock
                              </span>
                            }
                          >
                            {isCompletingPayment
                              ? "Verifying Payment..."
                              : `Pay ${formatMoney(openSession.amount)}`}
                          </Button>
                        </div>
                      </div>
                    ) : (
                      <div className="flex flex-wrap items-center justify-between gap-3 pt-2">
                        <Button
                          type="button"
                          variant="outline"
                          size="md"
                          loading={isRefreshingStatus}
                          onClick={() => {
                            void handleRefreshVerifiedStatus()
                          }}
                        >
                          Refresh Verified Status
                        </Button>

                        <a
                          href={openSession.checkoutUrl}
                          className="inline-flex items-center gap-1.5 rounded-control bg-primary px-4 py-2 text-sm font-semibold text-white transition-colors hover:bg-primary-container"
                        >
                          Continue to Gateway
                        </a>
                      </div>
                    )}
                  </Card>
                ) : (
                  /* Payment Option Selection Step (Deposit vs Full / Balance) */
                  <Card
                    variant="outlined"
                    padding="lg"
                    className="space-y-5 border-primary-border/60 shadow-[var(--shadow-card)]"
                  >
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div className="space-y-1">
                        <span className="inline-flex items-center gap-1.5 rounded-full border border-primary-border bg-primary-soft px-3 py-0.5 text-xs font-semibold text-primary">
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "14px" }}
                            aria-hidden="true"
                          >
                            payments
                          </span>
                          {overview.requiresDeposit
                            ? `Deposit Required (${overview.depositRatePercent}%)`
                            : "Online Pre-Payment Options"}
                        </span>
                        <h2 className="text-2xl font-bold tracking-tight text-on-surface">
                          Choose your payment amount
                        </h2>
                        <p className="text-sm text-on-surface-variant">
                          All amounts are calculated by the business in{" "}
                          <strong className="font-semibold text-on-surface">
                            {overview.totalAmount.currency}
                          </strong>
                          . Deposits count directly toward your total service
                          price.
                        </p>
                      </div>
                    </div>

                    <div
                      role="radiogroup"
                      aria-label="Payment amount options"
                      className="space-y-3"
                    >
                      {paymentOptions.map((option) => {
                        const isSelected =
                          option.paymentType === effectivePaymentType

                        return (
                          <button
                            key={option.paymentType}
                            type="button"
                            role="radio"
                            aria-checked={isSelected}
                            disabled={isCreatingSession}
                            onClick={() =>
                              handleSelectOption(option.paymentType)
                            }
                            className={[
                              "w-full rounded-card border p-4 text-left transition-all",
                              isSelected
                                ? "border-primary bg-primary-soft/40 ring-2 ring-primary/25"
                                : "border-outline-variant/80 bg-surface hover:border-primary/50 hover:bg-surface-container-low/35",
                            ].join(" ")}
                          >
                            <div className="flex flex-wrap items-start justify-between gap-3">
                              <div className="flex items-start gap-3">
                                <span
                                  className={[
                                    "mt-0.5 flex size-5 shrink-0 items-center justify-center rounded-full border",
                                    isSelected
                                      ? "border-primary bg-primary text-white"
                                      : "border-outline-variant bg-surface",
                                  ].join(" ")}
                                  aria-hidden="true"
                                >
                                  {isSelected && (
                                    <span className="size-2 rounded-full bg-white" />
                                  )}
                                </span>

                                <div className="space-y-1">
                                  <div className="flex flex-wrap items-center gap-2">
                                    <span className="text-sm font-semibold text-on-surface">
                                      {option.label}
                                    </span>
                                    {option.isRecommended && (
                                      <Badge variant="info" size="sm">
                                        {overview.requiresDeposit &&
                                        option.paymentType === "deposit"
                                          ? "Required Minimum"
                                          : "Recommended"}
                                      </Badge>
                                    )}
                                  </div>
                                  <p className="text-xs leading-relaxed text-on-surface-variant">
                                    {option.description}
                                  </p>
                                  <p className="text-xs font-medium text-on-surface-variant">
                                    Balance remaining at arrival:{" "}
                                    <span className="font-semibold text-on-surface tabular-nums">
                                      {formatMoney(
                                        option.remainingAfterPayment,
                                      )}
                                    </span>
                                  </p>
                                </div>
                              </div>

                              <div className="text-right">
                                <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                                  Pay Now
                                </p>
                                <p className="text-lg font-bold text-primary tabular-nums">
                                  {formatMoney(option.amount)}
                                </p>
                              </div>
                            </div>
                          </button>
                        )
                      })}
                    </div>

                    <Divider />

                    <div className="flex flex-wrap items-center justify-between gap-3">
                      <p className="flex items-center gap-1.5 text-xs text-on-surface-variant">
                        <span
                          className="material-symbols-outlined text-primary"
                          style={{ fontSize: "16px" }}
                          aria-hidden="true"
                        >
                          shield_lock
                        </span>
                        Powered by {overview.gatewayDisplayName}
                      </p>

                      <Button
                        type="button"
                        variant="primary"
                        size="md"
                        loading={isCreatingSession}
                        disabled={isCreatingSession || !selectedOption}
                        onClick={() => {
                          void handleStartCheckoutSession()
                        }}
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
                        {isCreatingSession
                          ? "Creating Session..."
                          : selectedOption
                            ? `Continue to Payment (${formatMoney(selectedOption.amount)})`
                            : "Continue to Payment"}
                      </Button>
                    </div>
                  </Card>
                )}

                {/* Transaction History on This Appointment */}
                {overview.recentTransactions.length > 0 && (
                  <Card
                    variant="outlined"
                    padding="lg"
                    className="space-y-4 shadow-[var(--shadow-card)]"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <h3 className="text-base font-semibold text-on-surface">
                        Payment Activity
                      </h3>
                      <span className="text-xs text-on-surface-variant">
                        {overview.recentTransactions.length}{" "}
                        {overview.recentTransactions.length === 1
                          ? "transaction"
                          : "transactions"}
                      </span>
                    </div>

                    <ul className="space-y-2.5">
                      {overview.recentTransactions.map((tx) => {
                        const badgeMeta = getTransactionStatusBadgeMeta(
                          tx.paymentStatus,
                        )
                        return (
                          <li
                            key={tx.paymentId}
                            className="flex flex-wrap items-center justify-between gap-3 rounded-control border border-outline-variant/60 bg-surface-container-low/35 px-3.5 py-2.5"
                          >
                            <div className="space-y-0.5">
                              <div className="flex flex-wrap items-center gap-2">
                                <span className="text-sm font-semibold text-on-surface">
                                  {formatPaymentTypeLabel(tx.paymentType)}
                                </span>
                                <Badge variant={badgeMeta.variant} size="sm" dot>
                                  {badgeMeta.label}
                                </Badge>
                              </div>
                              <p className="text-xs text-on-surface-variant">
                                {formatPaymentMethodLabel(tx.paymentMethod)}
                                {tx.providerReference
                                  ? ` • ${tx.providerReference}`
                                  : ""}
                                {" • "}
                                {formatDateTime(
                                  tx.paidAtUtc ?? tx.createdAtUtc,
                                  { timeZone: overview.businessTimeZoneId },
                                )}
                              </p>
                            </div>

                            <p className="text-sm font-bold text-on-surface tabular-nums">
                              {formatMoney(tx.amount)}
                            </p>
                          </li>
                        )
                      })}
                    </ul>
                  </Card>
                )}
              </div>

              {/* Right Column: Live Two-Tier PaymentSummary + Appointment Summary */}
              <aside className="space-y-6 lg:sticky lg:top-6 lg:self-start">
                <PaymentSummary
                  currency={overview.totalAmount.currency}
                  totalAmount={overview.totalAmount.amount}
                  paidAmount={overview.paidAmount.amount}
                  depositAmount={
                    overview.requiredDepositAmount.amount > 0
                      ? overview.requiredDepositAmount.amount
                      : undefined
                  }
                  refundedAmount={
                    overview.refundedAmount.amount > 0
                      ? overview.refundedAmount.amount
                      : undefined
                  }
                  status={summaryStatus}
                  paymentMethod={
                    latestTx
                      ? formatPaymentMethodLabel(latestTx.paymentMethod)
                      : undefined
                  }
                  transactionReference={latestTx?.providerReference ?? undefined}
                  paymentDate={
                    latestTx
                      ? formatDateTime(
                          latestTx.paidAtUtc ?? latestTx.createdAtUtc,
                          { timeZone: overview.businessTimeZoneId },
                        )
                      : undefined
                  }
                  isProcessing={isCreatingSession || isCompletingPayment}
                  onRetry={
                    summaryStatus === "failed" && overview.isCheckoutEligible
                      ? () => {
                          setIsChoosingOption(true)
                          setAttemptNonce((n) => n + 1)
                          void handleStartCheckoutSession()
                        }
                      : undefined
                  }
                />

                <Card
                  variant="outlined"
                  padding="lg"
                  className="space-y-4 shadow-[var(--shadow-card)]"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <h3 className="text-base font-semibold text-on-surface">
                      Appointment Details
                    </h3>
                    <AppointmentStatus
                      status={toAppointmentStatusType(
                        overview.appointmentStatus,
                      )}
                      size="sm"
                    />
                  </div>

                  <Divider />

                  <dl className="space-y-2.5 text-xs sm:text-sm">
                    <div className="flex items-start justify-between gap-3">
                      <dt className="text-on-surface-variant">Guest</dt>
                      <dd className="text-right font-semibold text-on-surface">
                        {overview.customerName}
                      </dd>
                    </div>

                    <div className="flex items-start justify-between gap-3">
                      <dt className="text-on-surface-variant">Date</dt>
                      <dd className="text-right font-medium text-on-surface">
                        {formatTimestampDate(overview.startsAtUtc, {
                          timeZone: overview.businessTimeZoneId,
                        })}
                      </dd>
                    </div>

                    <div className="flex items-start justify-between gap-3">
                      <dt className="text-on-surface-variant">Time</dt>
                      <dd className="text-right font-medium text-on-surface tabular-nums">
                        {formatTimestampTime(overview.startsAtUtc, {
                          timeZone: overview.businessTimeZoneId,
                        })}{" "}
                        –{" "}
                        {formatTimestampTime(overview.endsAtUtc, {
                          timeZone: overview.businessTimeZoneId,
                        })}
                      </dd>
                    </div>
                  </dl>

                  {overview.services.length > 0 && (
                    <>
                      <Divider />
                      <div className="space-y-2">
                        <p className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                          Booked Services
                        </p>
                        <ul className="space-y-2">
                          {overview.services.map((svc) => (
                            <li
                              key={`${svc.sequenceOrder}-${svc.serviceName}`}
                              className="flex items-baseline justify-between gap-3 text-xs"
                            >
                              <div className="min-w-0">
                                <p className="truncate font-medium text-on-surface">
                                  {svc.sequenceOrder}. {svc.serviceName}
                                </p>
                                <p className="text-on-surface-variant">
                                  {svc.staffName} •{" "}
                                  {formatDurationLabel(svc.durationMinutes)}
                                </p>
                              </div>
                              <span className="shrink-0 font-semibold text-on-surface tabular-nums">
                                {formatMoney(svc.unitPrice)}
                              </span>
                            </li>
                          ))}
                        </ul>
                      </div>
                    </>
                  )}
                </Card>
              </aside>
            </FadeIn>
          )}
        </PageContainer>
      </main>
      <footer className="border-t border-outline-variant/60 bg-surface py-5 text-center text-xs text-on-surface-variant">
        Powered by <strong className="text-primary">Olgax Book</strong>
      </footer>
    </div>
  )
}

export default CheckoutPage

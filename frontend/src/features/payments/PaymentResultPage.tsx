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
  buildPublicCheckoutPath,
  getCheckoutSessionStatus,
  getPublicCheckoutOverview,
  type CheckoutSessionDto,
  type PublicCheckoutOverviewResponse,
} from "./checkoutApi"
import {
  formatPaymentMethodLabel,
  formatPaymentTypeLabel,
  formatShortReference,
  getTransactionStatusBadgeMeta,
  toUiPaymentSummaryStatus,
} from "./paymentsApi"

type VerifiedOutcomeKind = "paid" | "partiallyPaid" | "pending" | "failed"

const UNTRUSTED_STATUS_QUERY_KEYS = [
  "status",
  "payment_status",
  "paymentStatus",
  "outcome",
  "result",
  "success",
  "paid",
] as const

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
 * Derives the display outcome strictly from server-verified backend records.
 * Query string parameters (e.g. `?status=paid`) are intentionally ignored.
 */
function resolveVerifiedOutcome(
  overview: PublicCheckoutOverviewResponse,
  session: CheckoutSessionDto | null,
): VerifiedOutcomeKind {
  if (session) {
    if (session.paymentStatus === "succeeded") {
      return overview.paymentStatus === "paid" ? "paid" : "partiallyPaid"
    }
    if (
      session.paymentStatus === "failed" ||
      session.paymentStatus === "cancelled" ||
      session.sessionStatus === "failed" ||
      session.sessionStatus === "expired" ||
      session.sessionStatus === "cancelled"
    ) {
      if (overview.paymentStatus === "paid") {
        return "paid"
      }
      if (overview.paymentStatus === "partiallyPaid") {
        return "partiallyPaid"
      }
      return "failed"
    }
    if (session.paymentStatus === "pending") {
      return "pending"
    }
  }

  switch (overview.paymentStatus) {
    case "paid":
      return "paid"
    case "partiallyPaid":
    case "partiallyRefunded":
      return "partiallyPaid"
    case "pending":
      return "pending"
    case "failed":
      return "failed"
    default:
      return "pending"
  }
}

function getOutcomePresentation(outcome: VerifiedOutcomeKind): {
  title: string
  badgeLabel: string
  badgeVariant: "success" | "info" | "warning" | "error"
  icon: string
  iconWrapperClass: string
  iconCircleClass: string
  subtitle: string
} {
  switch (outcome) {
    case "paid":
      return {
        title: "Payment Verified & Completed",
        badgeLabel: "Paid in Full",
        badgeVariant: "success",
        icon: "check_circle",
        iconWrapperClass: "bg-primary-soft ring-8 ring-primary-soft/45",
        iconCircleClass: "bg-primary text-white",
        subtitle:
          "Your online payment has been cryptographically verified by the payment provider. Zero balance remains due.",
      }
    case "partiallyPaid":
      return {
        title: "Deposit Verified & Recorded",
        badgeLabel: "Partially Paid",
        badgeVariant: "warning",
        icon: "verified",
        iconWrapperClass: "bg-primary-soft ring-8 ring-primary-soft/45",
        iconCircleClass: "bg-primary text-white",
        subtitle:
          "Your deposit payment has been verified and applied to your appointment total. The remaining balance can be settled online or at arrival.",
      }
    case "failed":
      return {
        title: "Payment Was Not Completed",
        badgeLabel: "Payment Failed",
        badgeVariant: "error",
        icon: "error",
        iconWrapperClass: "bg-error-soft ring-8 ring-error-soft/60",
        iconCircleClass: "bg-error text-white",
        subtitle:
          "No funds were captured for this attempt. Your booking details are preserved below and you can retry payment safely.",
      }
    default:
      return {
        title: "Payment Verification Pending",
        badgeLabel: "Pending Confirmation",
        badgeVariant: "info",
        icon: "schedule",
        iconWrapperClass: "bg-surface-container ring-8 ring-surface-container/60",
        iconCircleClass: "bg-primary-container text-white",
        subtitle:
          "We are waiting for signed webhook confirmation from the payment gateway. Client redirects alone never mark a payment as paid.",
      }
  }
}

/**
 * Figma `(I06)` Online Payment Result & Booking Status page (`Node ID: 89:4318`, `T-M4P02-1`).
 * Displays the authoritative webhook-verified payment outcome (Paid / Partially Paid / Pending / Failed)
 * and the updated appointment confirmation summary without trusting client query parameters.
 */
function PaymentResultPage() {
  const { businessId = "", appointmentId = "" } = useParams<{
    businessId: string
    appointmentId: string
  }>()
  const [searchParams] = useSearchParams()
  const navigate = useNavigate()

  const validBusinessId = isUuid(businessId) ? businessId.trim() : null
  const validAppointmentId = isUuid(appointmentId) ? appointmentId.trim() : null
  const rawSessionId = searchParams.get("sessionId")?.trim() ?? ""
  const validSessionId = isUuid(rawSessionId) ? rawSessionId : null

  const hasUntrustedStatusParams = UNTRUSTED_STATUS_QUERY_KEYS.some((key) =>
    searchParams.has(key),
  )

  const [overview, setOverview] =
    useState<PublicCheckoutOverviewResponse | null>(null)
  const [session, setSession] = useState<CheckoutSessionDto | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)
  const [isRefreshing, setIsRefreshing] = useState(false)
  const [copiedRef, setCopiedRef] = useState(false)

  const requestKey =
    validBusinessId && validAppointmentId
      ? `${validBusinessId}:${validAppointmentId}:${validSessionId ?? "latest"}:${reloadNonce}`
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
      validSessionId
        ? getCheckoutSessionStatus(
            validBusinessId,
            validAppointmentId,
            validSessionId,
            controller.signal,
          ).catch(() => null)
        : Promise.resolve(null),
    ])
      .then(([loadedOverview, loadedSession]) => {
        if (controller.signal.aborted) {
          return
        }

        setOverview(loadedOverview)
        setSession(loadedSession ?? loadedOverview.activeSession ?? null)
        setLoadError(null)
        setLoadedKey(requestKey)
        setIsRefreshing(false)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        if (isApiError(error) && error.status === 404) {
          setLoadError(
            "This payment result link could not be found or is no longer active.",
          )
        } else {
          setLoadError(
            isApiError(error)
              ? error.detail || error.message
              : "Unable to verify payment status from the server. Please try again.",
          )
        }
        setLoadedKey(requestKey)
        setIsRefreshing(false)
      })

    return () => {
      controller.abort()
    }
  }, [requestKey, validAppointmentId, validBusinessId, validSessionId])

  const isLoading = Boolean(requestKey) && loadedKey !== requestKey

  const handleRefreshStatus = () => {
    setIsRefreshing(true)
    setReloadNonce((n) => n + 1)
  }

  const handleCopyReference = async (value: string) => {
    try {
      await navigator.clipboard.writeText(value)
      setCopiedRef(true)
      window.setTimeout(() => setCopiedRef(false), 2000)
    } catch {
      setCopiedRef(false)
    }
  }

  const handleRetryPayment = () => {
    if (!validBusinessId || !validAppointmentId) {
      return
    }
    navigate(buildPublicCheckoutPath(validBusinessId, validAppointmentId))
  }

  const verifiedOutcome = overview
    ? resolveVerifiedOutcome(overview, session)
    : "pending"
  const presentation = getOutcomePresentation(verifiedOutcome)

  const summaryStatus = toUiPaymentSummaryStatus(overview?.paymentStatus)
  const latestTx = overview?.recentTransactions[0] ?? null

  const checkoutPath =
    validBusinessId && validAppointmentId
      ? buildPublicCheckoutPath(validBusinessId, validAppointmentId)
      : null

  const displayedReference =
    session?.providerSessionId ??
    latestTx?.providerReference ??
    (overview ? formatShortReference(overview.appointmentId, "APT") : "")

  return (
    <div className="flex min-h-screen flex-col bg-linear-to-b from-primary-soft/60 via-background to-background tabular-nums">
      {/* Public Brand Header */}
      <header className="border-b border-primary-border/60 bg-surface">
        <PageContainer className="flex flex-wrap items-center justify-between gap-3 py-4">
          <div className="space-y-0.5">
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">
              Olgax Book • {overview?.businessName ?? "Payment Verification"}
            </p>
            <h1 className="text-2xl font-bold tracking-tight text-on-surface">
              Payment Result &amp; Booking Status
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
              Payment status
            </span>

            {validBusinessId && (
              <Link
                to={`/book/${encodeURIComponent(validBusinessId)}`}
                className="inline-flex items-center gap-1 rounded-control border border-outline-variant px-3 py-1.5 text-xs font-semibold text-on-surface transition-colors hover:bg-surface-container-low"
              >
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "15px" }}
                  aria-hidden="true"
                >
                  event
                </span>
                New Booking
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
              title="Invalid payment result link"
              description="A valid business ID and appointment reference are required to verify online payment status."
            />
          ) : isLoading && !overview ? (
            <LoadingState
              variant="skeleton"
              title="Verifying payment status with server..."
              size="md"
            />
          ) : loadError || !overview ? (
            <Alert
              variant="error"
              title="Unable to verify payment status"
              description={
                loadError ?? "Payment status could not be loaded right now."
              }
              actionLabel="Retry Verification"
              onAction={handleRefreshStatus}
            />
          ) : (
            <FadeIn className="space-y-6">
              {hasUntrustedStatusParams && (
                <Alert
                  variant="info"
                  title="URL payment parameters ignored"
                  description="For your security, query string status values are never trusted. The result shown below is fetched directly from our server's webhook-verified payment ledger."
                />
              )}

              {/* Verified Payment Outcome Hero */}
              <Card
                variant="outlined"
                padding="lg"
                className="border-primary-border/60 bg-linear-to-br from-primary-soft/70 via-surface to-surface shadow-[var(--shadow-card)]"
              >
                <div className="flex flex-col items-center space-y-4 text-center sm:py-2">
                  <div
                    className={[
                      "flex size-16 items-center justify-center rounded-full",
                      presentation.iconWrapperClass,
                    ].join(" ")}
                  >
                    <span
                      className={[
                        "flex size-11 items-center justify-center rounded-full",
                        presentation.iconCircleClass,
                      ].join(" ")}
                      aria-hidden="true"
                    >
                      <span
                        className="material-symbols-outlined"
                        style={{ fontSize: "26px" }}
                      >
                        {presentation.icon}
                      </span>
                    </span>
                  </div>

                  <div className="space-y-2">
                    <div className="flex justify-center">
                      <Badge variant={presentation.badgeVariant} size="md">
                        {presentation.badgeLabel}
                      </Badge>
                    </div>

                    <h2 className="text-2xl font-semibold tracking-tight text-on-surface">
                      {presentation.title}
                    </h2>

                    <p className="mx-auto max-w-xl text-sm leading-relaxed text-on-surface-variant">
                      {presentation.subtitle}
                    </p>
                  </div>

                  {/* Verified Reference Pill */}
                  {displayedReference && (
                    <div className="flex flex-wrap items-center justify-center gap-2 rounded-control border border-outline-variant/75 bg-surface-container-low/55 px-3.5 py-2 text-xs">
                      <span className="font-medium text-on-surface-variant">
                        Reference:
                      </span>
                      <code className="font-mono font-semibold text-on-surface">
                        {displayedReference}
                      </code>
                      <button
                        type="button"
                        onClick={() => {
                          void handleCopyReference(displayedReference)
                        }}
                        className="inline-flex items-center gap-1 rounded px-1.5 py-0.5 font-semibold text-primary transition-colors hover:bg-primary-soft"
                      >
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "14px" }}
                          aria-hidden="true"
                        >
                          {copiedRef ? "check" : "content_copy"}
                        </span>
                        {copiedRef ? "Copied" : "Copy"}
                      </button>
                    </div>
                  )}

                  {/* Highlighted Amount Strip */}
                  <div className="grid w-full max-w-2xl grid-cols-1 gap-3 pt-2 sm:grid-cols-3">
                    <div className="rounded-control border border-outline-variant/65 bg-surface-container-low/40 px-4 py-3">
                      <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                        Booking Total
                      </p>
                      <p className="mt-1 text-base font-bold text-on-surface tabular-nums">
                        {formatMoney(overview.totalAmount)}
                      </p>
                    </div>

                    <div className="rounded-control border border-primary-border/75 bg-primary-soft/40 px-4 py-3">
                      <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                        Verified Paid
                      </p>
                      <p className="mt-1 text-base font-bold text-primary tabular-nums">
                        {formatMoney(overview.paidAmount)}
                      </p>
                    </div>

                    <div className="rounded-control border border-outline-variant/65 bg-surface-container-low/40 px-4 py-3">
                      <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                        Remaining Balance
                      </p>
                      <p className="mt-1 text-base font-bold text-on-surface tabular-nums">
                        {overview.remainingBalance
                          ? formatMoney(overview.remainingBalance)
                          : formatMoney({
                              amount: 0,
                              currency: overview.totalAmount.currency,
                            })}
                      </p>
                    </div>
                  </div>

                  {/* Primary Contextual Actions */}
                  <div className="flex flex-wrap items-center justify-center gap-3 pt-2">
                    {verifiedOutcome === "failed" &&
                      overview.isCheckoutEligible && (
                        <Button
                          type="button"
                          variant="primary"
                          size="md"
                          onClick={handleRetryPayment}
                          icon={
                            <span
                              className="material-symbols-outlined"
                              style={{ fontSize: "18px" }}
                            >
                              refresh
                            </span>
                          }
                        >
                          Retry Payment
                        </Button>
                      )}

                    {verifiedOutcome === "pending" && (
                      <Button
                        type="button"
                        variant="primary"
                        size="md"
                        loading={isRefreshing}
                        onClick={handleRefreshStatus}
                        icon={
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "18px" }}
                          >
                            sync
                          </span>
                        }
                      >
                        {isRefreshing
                          ? "Checking Status..."
                          : "Check Verified Status"}
                      </Button>
                    )}

                    {verifiedOutcome === "partiallyPaid" &&
                      overview.isCheckoutEligible &&
                      checkoutPath && (
                        <Link
                          to={checkoutPath}
                          className="inline-flex items-center gap-2 rounded-control bg-primary px-4 py-2 text-sm font-semibold text-white transition-colors hover:bg-primary-container"
                        >
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "18px" }}
                            aria-hidden="true"
                          >
                            payments
                          </span>
                          Pay Remaining Balance
                        </Link>
                      )}

                    <Button
                      type="button"
                      variant="outline"
                      size="md"
                      loading={isRefreshing && verifiedOutcome !== "pending"}
                      onClick={handleRefreshStatus}
                    >
                      Refresh Summary
                    </Button>

                    <Link
                      to={`/book/${encodeURIComponent(overview.businessId)}`}
                      className="inline-flex items-center gap-1.5 rounded-control border border-outline-variant bg-surface px-4 py-2 text-sm font-medium text-on-surface transition-colors hover:bg-surface-container-low"
                    >
                      Book Another Appointment
                    </Link>
                  </div>
                </div>
              </Card>

              {/* Main Content Grid: Updated Appointment Confirmation + Live PaymentSummary */}
              <div className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1fr)_380px]">
                {/* Left Column: Appointment Confirmation Summary & Payment Activity */}
                <div className="min-w-0 space-y-6">
                  <Card
                    variant="outlined"
                    padding="lg"
                    className="space-y-5 border-primary-border/60 shadow-[var(--shadow-card)]"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="space-y-0.5">
                        <h3 className="flex items-center gap-2 text-base font-semibold text-on-surface">
                          <span
                            className="material-symbols-outlined text-primary"
                            style={{ fontSize: "20px" }}
                            aria-hidden="true"
                          >
                            calendar_month
                          </span>
                          Appointment Confirmation Summary
                        </h3>
                        <p className="text-xs text-on-surface-variant">
                          Appointment status is managed independently from
                          payment settlement.
                        </p>
                      </div>

                      <AppointmentStatus
                        status={toAppointmentStatusType(
                          overview.appointmentStatus,
                        )}
                        size="md"
                      />
                    </div>

                    <Divider />

                    <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                      <div className="space-y-1">
                        <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                          Date &amp; Time
                        </p>
                        <p className="text-sm font-semibold text-on-surface">
                          {formatTimestampDate(overview.startsAtUtc, {
                            timeZone: overview.businessTimeZoneId,
                          })}
                        </p>
                        <p className="text-sm text-on-surface-variant tabular-nums">
                          {formatTimestampTime(overview.startsAtUtc, {
                            timeZone: overview.businessTimeZoneId,
                          })}{" "}
                          –{" "}
                          {formatTimestampTime(overview.endsAtUtc, {
                            timeZone: overview.businessTimeZoneId,
                          })}{" "}
                          <Badge variant="default" size="sm" className="ml-1">
                            {overview.businessTimeZoneId}
                          </Badge>
                        </p>
                      </div>

                      <div className="space-y-1">
                        <p className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                          Guest &amp; Reference
                        </p>
                        <p className="text-sm font-semibold text-on-surface">
                          {overview.customerName}
                        </p>
                        <p className="font-mono text-xs text-on-surface-variant">
                          {overview.appointmentId}
                        </p>
                      </div>
                    </div>

                    {overview.services.length > 0 && (
                      <>
                        <Divider />
                        <div className="space-y-2.5">
                          <h4 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                            Confirmed Services
                          </h4>
                          <ul className="space-y-2.5">
                            {overview.services.map((svc) => (
                              <li
                                key={`${svc.sequenceOrder}-${svc.serviceName}`}
                                className="flex flex-wrap items-center justify-between gap-3 rounded-control border border-outline-variant/60 bg-surface-container-low/40 px-3.5 py-2.5"
                              >
                                <div className="space-y-0.5">
                                  <p className="text-sm font-semibold text-on-surface">
                                    {svc.sequenceOrder}. {svc.serviceName}
                                  </p>
                                  <p className="text-xs text-on-surface-variant">
                                    with{" "}
                                    <span className="font-medium text-on-surface">
                                      {svc.staffName}
                                    </span>{" "}
                                    • {formatDurationLabel(svc.durationMinutes)}
                                  </p>
                                </div>
                                <p className="text-sm font-semibold text-on-surface tabular-nums">
                                  {formatMoney(svc.unitPrice)}
                                </p>
                              </li>
                            ))}
                          </ul>
                        </div>
                      </>
                    )}
                  </Card>

                  {/* Verified Transaction Activity */}
                  {overview.recentTransactions.length > 0 && (
                    <Card
                      variant="outlined"
                      padding="lg"
                      className="space-y-4 shadow-[var(--shadow-card)]"
                    >
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <h3 className="text-base font-semibold text-on-surface">
                          Verified Payment Transactions
                        </h3>
                        <span className="text-xs text-on-surface-variant">
                          {overview.recentTransactions.length}{" "}
                          {overview.recentTransactions.length === 1
                            ? "record"
                            : "records"}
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

                {/* Right Column: Live Two-Tier PaymentSummary */}
                <aside className="space-y-6 lg:sticky lg:top-6 lg:self-start">
                  <PaymentSummary
                    currency={overview.totalAmount.currency}
                    totalAmount={overview.totalAmount.amount}
                    paidAmount={overview.paidAmount.amount}
                    depositAmount={
                      overview.depositPaidAmount.amount > 0
                        ? overview.depositPaidAmount.amount
                        : overview.requiredDepositAmount.amount > 0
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
                    transactionReference={
                      session?.providerSessionId ??
                      latestTx?.providerReference ??
                      undefined
                    }
                    paymentDate={
                      session?.completedAtUtc
                        ? formatDateTime(session.completedAtUtc, {
                            timeZone: overview.businessTimeZoneId,
                          })
                        : latestTx
                          ? formatDateTime(
                              latestTx.paidAtUtc ?? latestTx.createdAtUtc,
                              { timeZone: overview.businessTimeZoneId },
                            )
                          : undefined
                    }
                    onRetry={
                      overview.isCheckoutEligible && summaryStatus === "failed"
                        ? handleRetryPayment
                        : undefined
                    }
                  />

                  <Card variant="outlined" padding="md" className="space-y-2">
                    <p className="flex items-center gap-1.5 text-xs font-semibold text-on-surface">
                      <span
                        className="material-symbols-outlined text-primary"
                        style={{ fontSize: "16px" }}
                        aria-hidden="true"
                      >
                        shield_lock
                      </span>
                      Webhook-Verified Receipt
                    </p>
                    <p className="text-xs leading-relaxed text-on-surface-variant">
                      All amounts shown in{" "}
                      <strong className="font-semibold text-on-surface">
                        {overview.totalAmount.currency}
                      </strong>{" "}
                      are confirmed by {overview.gatewayDisplayName} via signed
                      server-to-server webhook delivery.
                    </p>
                  </Card>
                </aside>
              </div>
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

export default PaymentResultPage

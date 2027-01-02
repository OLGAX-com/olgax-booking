import { useCallback, useEffect, useMemo, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import AppointmentStatus from "../../components/ui/AppointmentStatus"
import Badge from "../../components/ui/Badge"
import AppointmentServiceTimeline from "./components/AppointmentServiceTimeline"
import InitialsAvatar from "../../components/ui/InitialsAvatar"
import { FadeIn } from "../../components/motion"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import ConfirmationDialog from "../../components/ui/ConfirmationDialog"
import Divider from "../../components/ui/Divider"
import LoadingState from "../../components/ui/LoadingState"
import PaymentSummary from "../../components/ui/PaymentSummary"
import Toast from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import {
  formatCurrency,
  formatDateTime,
  formatMoney,
  formatTimestampDate,
  formatTimestampTime,
} from "../../lib/format"
import RecordPaymentModal from "../payments/RecordPaymentModal"
import RefundPaymentModal from "../payments/RefundPaymentModal"
import {
  calculateRemainingRefundableAmount,
  formatPaymentMethodLabel,
  formatPaymentTypeLabel,
  formatShortReference,
  getRefundStatusBadgeMeta,
  getTransactionStatusBadgeMeta,
  toUiPaymentSummaryStatus,
  type PaymentItem,
  type PaymentType,
  type RefundRecordResponse,
} from "../payments/paymentsApi"
import {
  cancelAppointment,
  completeAppointment,
  confirmAppointment,
  formatBookingSourceLabel,
  getAppointmentDetail,
  markAppointmentNoShow,
  toUiAppointmentStatus,
  type AppointmentDetail,
} from "./appointmentsApi"
import ReassignStaffModal from "./ReassignStaffModal"
import RescheduleModal from "./RescheduleModal"

type PendingLifecycleAction = "complete" | "no-show" | "cancel" | null

/**
 * Route-connected Appointment Detail view for `/b/:businessId/appointments/:appointmentId`
 * (`M2-F06` / `OLGAXBOOK-40`). Keeps `AppointmentStatus` strictly separate from M4 `PaymentSummary`.
 */
function AppointmentDetailPage() {
  const { businessId = "", appointmentId = "" } = useParams<{
    businessId: string
    appointmentId: string
  }>()
  const navigate = useNavigate()
  const { workspaces, activeWorkspace } = useWorkspace()

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace
  const isOwnerOrAdmin =
    currentWorkspace?.role === "owner" || currentWorkspace?.role === "admin"

  const [detail, setDetail] = useState<AppointmentDetail | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<{
    status: number | null
    message: string
  } | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)
  const [recordModalType, setRecordModalType] = useState<PaymentType | null>(
    null,
  )
  const [refundTargetPayment, setRefundTargetPayment] =
    useState<PaymentItem | null>(null)
  const [toastState, setToastState] = useState<{
    title: string
    message: string
  } | null>(null)
  const [lifecycleError, setLifecycleError] = useState<string | null>(null)
  const [isTransitioning, setIsTransitioning] = useState(false)
  const [pendingAction, setPendingAction] =
    useState<PendingLifecycleAction>(null)
  const [cancellationReason, setCancellationReason] = useState("")
  const [isReassignOpen, setIsReassignOpen] = useState(false)
  const [isRescheduleOpen, setIsRescheduleOpen] = useState(false)

  const requestKey =
    businessId && appointmentId
      ? `${businessId}:${appointmentId}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey || !businessId || !appointmentId) {
      return
    }

    const controller = new AbortController()

    getAppointmentDetail(businessId, appointmentId, controller.signal)
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setDetail(response)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        if (isApiError(error)) {
          const message =
            error.status === 404
              ? "This appointment could not be found in this workspace."
              : error.status === 403
                ? "You do not have permission to view this appointment."
                : error.detail || error.message

          setLoadError({ status: error.status, message })
        } else {
          setLoadError({
            status: null,
            message: "Unable to load appointment details. Please try again.",
          })
        }

        setDetail(null)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [appointmentId, businessId, requestKey])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

  const handleBackToList = useCallback(() => {
    navigate(`/b/${encodeURIComponent(businessId)}/appointments`)
  }, [businessId, navigate])

  const handleOpenPayments = useCallback(() => {
    navigate(`/b/${encodeURIComponent(businessId)}/payments`)
  }, [businessId, navigate])

  const handleOpenRecordModal = useCallback((type: PaymentType) => {
    setRecordModalType(type)
  }, [])

  const handlePaymentRecorded = useCallback((created: PaymentItem) => {
    setRecordModalType(null)
    setReloadNonce((n) => n + 1)
    setToastState({
      title: "Payment recorded",
      message: `Recorded ${formatPaymentTypeLabel(created.paymentType).toLowerCase()} of ${formatMoney(created.amount)} (${formatPaymentMethodLabel(created.paymentMethod)}).`,
    })
  }, [])

  const handleRefundRecorded = useCallback((created: RefundRecordResponse) => {
    setRefundTargetPayment(null)
    setReloadNonce((n) => n + 1)
    const statusMeta = getRefundStatusBadgeMeta(created.status)
    setToastState({
      title: "Refund recorded",
      message: `Recorded refund of ${formatMoney(created.amount)} (${statusMeta.label}).`,
    })
  }, [])

  const handleConfirmStatus = useCallback(async () => {
    if (!detail) {
      return
    }
    setLifecycleError(null)
    setIsTransitioning(true)
    try {
      const updated = await confirmAppointment(detail.businessId, detail.id)
      setDetail(updated)
      setToastState({
        title: "Appointment confirmed",
        message: "Status updated to Confirmed.",
      })
    } catch (error: unknown) {
      setLifecycleError(
        isApiError(error)
          ? error.detail || error.message
          : "Unable to confirm appointment.",
      )
    } finally {
      setIsTransitioning(false)
    }
  }, [detail])

  const handleExecutePendingAction = useCallback(async () => {
    if (!detail || !pendingAction) {
      return
    }
    setLifecycleError(null)
    setIsTransitioning(true)
    try {
      const updated =
        pendingAction === "complete"
          ? await completeAppointment(detail.businessId, detail.id)
          : pendingAction === "no-show"
            ? await markAppointmentNoShow(detail.businessId, detail.id)
            : await cancelAppointment(detail.businessId, detail.id, {
                cancellationReason: cancellationReason.trim() || null,
              })

      setDetail(updated)
      setPendingAction(null)
      setCancellationReason("")
      setToastState({
        title:
          pendingAction === "complete"
            ? "Appointment completed"
            : pendingAction === "no-show"
              ? "Marked as no-show"
              : "Appointment cancelled",
        message:
          pendingAction === "complete"
            ? "Status updated to Completed."
            : pendingAction === "no-show"
              ? "Status updated to No-show."
              : "The appointment was cancelled and its time slot has been released.",
      })
    } catch (error: unknown) {
      setPendingAction(null)
      setCancellationReason("")
      setLifecycleError(
        isApiError(error)
          ? error.detail || error.message
          : "Unable to update appointment status.",
      )
    } finally {
      setIsTransitioning(false)
    }
  }, [detail, pendingAction, cancellationReason])

  const handleStaffReassigned = useCallback((updated: AppointmentDetail) => {
    setIsReassignOpen(false)
    setDetail(updated)
    setLifecycleError(null)
    setToastState({
      title: "Staff updated",
      message: "Service staff assignments have been updated.",
    })
  }, [])

  const handleRescheduled = useCallback((updated: AppointmentDetail) => {
    setIsRescheduleOpen(false)
    setDetail(updated)
    setLifecycleError(null)
    setToastState({
      title: "Appointment rescheduled",
      message: "The appointment schedule has been updated and the old slot was released.",
    })
  }, [])

  const latestPayment = useMemo(() => {
    if (!detail || detail.paymentSummary.payments.length === 0) {
      return null
    }

    const succeeded = detail.paymentSummary.payments.filter(
      (p) => p.paymentStatus === "succeeded",
    )
    const pool = succeeded.length > 0 ? succeeded : detail.paymentSummary.payments
    return [...pool].sort((a, b) =>
      (b.paidAtUtc ?? b.createdAtUtc).localeCompare(
        a.paidAtUtc ?? a.createdAtUtc,
      ),
    )[0]
  }, [detail])

  if (loading) {
    return (
      <PageContainer className="py-8">
        <LoadingState
          variant="skeleton"
          title="Loading appointment details..."
          size="md"
        />
      </PageContainer>
    )
  }

  if (loadError || !detail) {
    const title =
      loadError?.status === 404
        ? "Appointment not found"
        : loadError?.status === 403
          ? "Access restricted"
          : "Unable to load appointment"

    return (
      <PageContainer className="space-y-4 py-8">
        <PageHeader
          title="Appointment Detail"
          actions={
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleBackToList}
            >
              Back to Appointments
            </Button>
          }
        />

        <Alert
          variant={loadError?.status === 404 ? "warning" : "error"}
          title={title}
          description={
            loadError?.message ??
            "The requested appointment details are unavailable."
          }
          actionLabel={
            loadError?.status === 404 || loadError?.status === 403
              ? "Back to Appointments"
              : "Retry"
          }
          onAction={
            loadError?.status === 404 || loadError?.status === 403
              ? handleBackToList
              : () => setReloadNonce((n) => n + 1)
          }
        />
      </PageContainer>
    )
  }

  const appointmentDate = formatTimestampDate(detail.startsAtUtc, {
    timeZone: detail.businessTimeZoneId,
  })
  const startTime = formatTimestampTime(detail.startsAtUtc, {
    timeZone: detail.businessTimeZoneId,
  })
  const endTime = formatTimestampTime(detail.endsAtUtc, {
    timeZone: detail.businessTimeZoneId,
  })

  return (
    <PageContainer className="space-y-6 py-6">
      <PageHeader
        eyebrow="Appointment Detail"
        title={`Appointment ${formatShortReference(detail.id, "APT")}`}
        description={`${appointmentDate} · ${startTime} – ${endTime} (${detail.businessTimeZoneId})`}
        actions={
          <>
            <AppointmentStatus
              status={toUiAppointmentStatus(detail.status)}
              size="md"
            />
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setReloadNonce((n) => n + 1)}
            >
              Refresh
            </Button>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleBackToList}
            >
              Back to Appointments
            </Button>
          </>
        }
      />

      {lifecycleError && (
        <Alert
          variant="error"
          title="Action failed"
          description={lifecycleError}
          dismissible
          onDismiss={() => setLifecycleError(null)}
        />
      )}

      {detail.status.toLowerCase() === "cancelled" &&
        (detail.cancellationReason || detail.cancelledAtUtc) && (
          <Alert
            variant="error"
            title="Appointment Cancelled"
            description={
              detail.cancellationReason
                ? `Reason: ${detail.cancellationReason}`
                : `Cancelled on ${formatDateTime(detail.cancelledAtUtc ?? "", { timeZone: detail.businessTimeZoneId })}.`
            }
          />
        )}

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-12">
        {/* Left Column: Booking Snapshot & Customer Details */}
        <FadeIn className="min-w-0 space-y-5 lg:col-span-7">
          <AppointmentServiceTimeline appointment={detail} />

          <Card variant="outlined" padding="lg" className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-base font-semibold text-on-surface">
                Customer information
              </h2>
              <Badge variant="default" size="sm">
                {formatBookingSourceLabel(detail.bookingSource)}
              </Badge>
            </div>

            <Divider />

            <dl className="grid grid-cols-1 gap-4 text-sm [overflow-wrap:anywhere] sm:grid-cols-2">
              <div className="space-y-0.5">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Customer Name
                </dt>
                <dd className="flex items-center gap-2 break-words font-medium text-on-surface">
                  <InitialsAvatar name={detail.customer.fullName} />
                  <span className="min-w-0">{detail.customer.fullName}</span>
                </dd>
              </div>

              <div className="space-y-0.5">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Email
                </dt>
                <dd className="text-on-surface">
                  {detail.customer.email ?? "Not provided"}
                </dd>
              </div>

              <div className="space-y-0.5">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Phone
                </dt>
                <dd className="text-on-surface">
                  {detail.customer.phone ?? "Not provided"}
                </dd>
              </div>

              <div className="space-y-0.5">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Timezone
                </dt>
                <dd className="text-on-surface">{detail.businessTimeZoneId}</dd>
              </div>

              <div className="space-y-0.5">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Booked On
                </dt>
                <dd className="text-on-surface">
                  {formatDateTime(detail.createdAtUtc, {
                    timeZone: detail.businessTimeZoneId,
                  })}
                </dd>
              </div>

              <div className="space-y-0.5">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Last Updated
                </dt>
                <dd className="text-on-surface">
                  {formatDateTime(detail.updatedAtUtc, {
                    timeZone: detail.businessTimeZoneId,
                  })}
                </dd>
              </div>

              <div className="space-y-0.5 sm:col-span-2">
                <dt className="text-xs font-medium uppercase tracking-wider text-on-surface-variant">
                  Appointment Reference ID
                </dt>
                <dd className="font-mono text-xs text-on-surface-variant">
                  {detail.id}
                </dd>
              </div>
            </dl>
            <Button variant="outline" size="sm" onClick={() => navigate(
              `/b/${encodeURIComponent(detail.businessId)}/customers/${encodeURIComponent(detail.customer.id)}`,
              { state: { fromAppointmentId: detail.id } },
            )}>
              View Customer History
            </Button>
          </Card>
          <Card variant="outlined" padding="md" className="space-y-2">
            <h2 className="font-semibold">Customer notes</h2>
            <p className="whitespace-pre-wrap break-words text-sm text-on-surface-variant">
              {detail.customerNotes?.trim() || "No notes provided."}
            </p>
          </Card>
        </FadeIn>

        {/* Right Column: M4 Aggregate Payment Summary & History */}
        <div className="min-w-0 space-y-6 lg:col-span-5">
          {(detail.status.toLowerCase() === "pending" ||
            detail.status.toLowerCase() === "confirmed") && (
            <Card
              variant="outlined"
              padding="md"
              className="space-y-4 border-primary-border/70"
            >
              <p className="border-b border-slate-200 pb-3 font-semibold text-on-surface">
                Appointment lifecycle
              </p>
              <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-1 xl:grid-cols-2">
                {detail.status.toLowerCase() === "pending" && (
                  <Button
                    type="button"
                    variant="primary"
                    size="sm"
                    loading={isTransitioning}
                    disabled={isTransitioning}
                    onClick={handleConfirmStatus}
                  >
                    Confirm
                  </Button>
                )}
                <Button
                  type="button"
                  variant="secondary"
                  size="sm"
                  disabled={isTransitioning}
                  onClick={() => setPendingAction("complete")}
                >
                  Complete
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={isTransitioning}
                  onClick={() => setPendingAction("no-show")}
                >
                  Mark No-Show
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={isTransitioning}
                  onClick={() => setIsRescheduleOpen(true)}
                >
                  Reschedule
                </Button>
                {isOwnerOrAdmin && (
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={isTransitioning}
                    onClick={() => setIsReassignOpen(true)}
                  >
                    Reassign Staff
                  </Button>
                )}
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  disabled={isTransitioning}
                  className="col-span-full border-error/40! bg-error-soft! text-error! hover:bg-error/10!"
                  onClick={() => {
                    setCancellationReason("")
                    setPendingAction("cancel")
                  }}
                >
                  Cancel Appointment
                </Button>
              </div>
            </Card>
          )}


          <PaymentSummary
            currency={detail.paymentSummary.totalAmount.currency}
            totalAmount={detail.paymentSummary.totalAmount.amount}
            paidAmount={detail.paymentSummary.netPaidAmount.amount}
            depositAmount={
              detail.paymentSummary.depositPaidAmount.amount > 0
                ? detail.paymentSummary.depositPaidAmount.amount
                : undefined
            }
            refundedAmount={
              detail.paymentSummary.refundedAmount.amount > 0
                ? detail.paymentSummary.refundedAmount.amount
                : undefined
            }
            status={toUiPaymentSummaryStatus(detail.paymentSummary.status)}
            paymentMethod={
              latestPayment
                ? formatPaymentMethodLabel(latestPayment.paymentMethod)
                : undefined
            }
            transactionReference={
              latestPayment?.providerReference ??
              (latestPayment
                ? formatShortReference(latestPayment.id, "PAY")
                : undefined)
            }
            paymentDate={
              latestPayment
                ? formatDateTime(
                    latestPayment.paidAtUtc ?? latestPayment.createdAtUtc,
                    { timeZone: detail.businessTimeZoneId },
                  )
                : undefined
            }
            onRetry={
              isOwnerOrAdmin &&
              toUiPaymentSummaryStatus(detail.paymentSummary.status) === "failed"
                ? () =>
                    handleOpenRecordModal(
                      detail.paymentSummary.netPaidAmount.amount > 0
                        ? "balance"
                        : "deposit",
                    )
                : undefined
            }
            onViewDetails={isOwnerOrAdmin ? handleOpenPayments : undefined}
          />

          {isOwnerOrAdmin &&
            detail.paymentSummary.remainingBalance &&
            detail.paymentSummary.remainingBalance.amount > 0 && (
              <Card variant="outlined" padding="md" className="space-y-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <h2 className="text-sm font-semibold text-on-surface">
                      Collect Payment
                    </h2>
                    <p className="text-xs text-on-surface-variant">
                      Remaining payable:{" "}
                      <span className="font-semibold text-on-surface tabular-nums">
                        {formatMoney(detail.paymentSummary.remainingBalance)}
                      </span>
                    </p>
                  </div>
                </div>

                <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
                  {detail.paymentSummary.netPaidAmount.amount > 0 ? (
                    <>
                      <Button
                        type="button"
                        variant="primary"
                        size="sm"
                        fullWidth
                        onClick={() => handleOpenRecordModal("balance")}
                      >
                        Record Balance
                      </Button>
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        fullWidth
                        onClick={() => handleOpenRecordModal("deposit")}
                      >
                        Record Deposit
                      </Button>
                    </>
                  ) : (
                    <>
                      <Button
                        type="button"
                        variant="primary"
                        size="sm"
                        fullWidth
                        onClick={() => handleOpenRecordModal("deposit")}
                      >
                        Record Deposit
                      </Button>
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        fullWidth
                        onClick={() => handleOpenRecordModal("full")}
                      >
                        Record Full Payment
                      </Button>
                    </>
                  )}
                </div>

                <div className="border-t border-outline-variant/60 pt-2.5">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    fullWidth
                    onClick={() =>
                      navigate(
                        `/book/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(detail.id)}/checkout`,
                      )
                    }
                  >
                    Open Customer Online Checkout
                  </Button>
                </div>
              </Card>
            )}

          <Card variant="outlined" padding="lg" className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-base font-semibold text-on-surface">
                Payment Transactions
              </h2>
              {isOwnerOrAdmin && (
                <div className="flex flex-wrap items-center gap-2">
                  {detail.paymentSummary.remainingBalance &&
                    detail.paymentSummary.remainingBalance.amount > 0 && (
                      <Button
                        type="button"
                        variant="primary"
                        size="sm"
                        onClick={() =>
                          handleOpenRecordModal(
                            detail.paymentSummary.netPaidAmount.amount > 0
                              ? "balance"
                              : "deposit",
                          )
                        }
                      >
                        {detail.paymentSummary.netPaidAmount.amount > 0
                          ? "Record Balance"
                          : "Record Deposit"}
                      </Button>
                    )}
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={handleOpenPayments}
                  >
                    View Payments
                  </Button>
                </div>
              )}
            </div>

            <Divider />

            {detail.paymentSummary.payments.length === 0 ? (
              <p className="text-sm text-on-surface-variant">
                No payment transactions have been recorded for this appointment
                yet.
              </p>
            ) : (
              <ul className="space-y-3">
                {detail.paymentSummary.payments.map((payment) => {
                  const statusMeta = getTransactionStatusBadgeMeta(
                    payment.paymentStatus,
                  )
                  const remainingRefundable =
                    calculateRemainingRefundableAmount(
                      payment,
                      detail.paymentSummary.refunds,
                    )
                  const hasPriorRefundReservation =
                    payment.paymentStatus === "succeeded" &&
                    remainingRefundable < payment.amount.amount

                  return (
                    <li
                      key={payment.id}
                      className="rounded-control border border-outline-variant/60 bg-surface-container-low/40 p-3 text-sm"
                    >
                      <div className="flex items-start justify-between gap-2">
                        <div className="space-y-0.5">
                          <p className="font-medium text-on-surface">
                            {formatPaymentTypeLabel(payment.paymentType)} ·{" "}
                            {formatPaymentMethodLabel(payment.paymentMethod)}
                          </p>
                          <p className="text-xs text-on-surface-variant">
                            {formatDateTime(
                              payment.paidAtUtc ?? payment.createdAtUtc,
                              { timeZone: detail.businessTimeZoneId },
                            )}
                          </p>
                        </div>

                        <div className="flex flex-col items-end gap-1">
                          <span className="font-semibold text-on-surface tabular-nums">
                            {formatMoney(payment.amount)}
                          </span>
                          <Badge variant={statusMeta.variant} size="sm">
                            {statusMeta.label}
                          </Badge>
                        </div>
                      </div>

                      {(payment.providerReference || payment.notes) && (
                        <p className="mt-2 text-xs text-on-surface-variant">
                          {payment.providerReference
                            ? `Ref: ${payment.providerReference}`
                            : null}
                          {payment.providerReference && payment.notes
                            ? " · "
                            : null}
                          {payment.notes ?? null}
                        </p>
                      )}

                      {isOwnerOrAdmin &&
                        payment.paymentStatus === "succeeded" && (
                          <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2 border-t border-outline-variant/50 pt-2.5">
                            <span className="font-mono text-xs text-on-surface-variant">
                              {formatShortReference(payment.id, "PAY")}
                              {hasPriorRefundReservation &&
                              remainingRefundable > 0
                                ? ` · Refundable: ${formatCurrency(remainingRefundable, { currency: payment.amount.currency })}`
                                : ""}
                            </span>

                            {remainingRefundable > 0 ? (
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                onClick={() => setRefundTargetPayment(payment)}
                              >
                                Refund
                              </Button>
                            ) : (
                              <Badge variant="default" size="sm">
                                Fully Refunded
                              </Badge>
                            )}
                          </div>
                        )}
                    </li>
                  )
                })}
              </ul>
            )}

            {detail.paymentSummary.refunds.length > 0 && (
              <>
                <Divider />
                <div className="space-y-2.5">
                  <h3 className="text-sm font-semibold text-on-surface">
                    Refunds
                  </h3>
                  <ul className="space-y-2">
                    {detail.paymentSummary.refunds.map((refund) => {
                      const refundBadge = getRefundStatusBadgeMeta(
                        refund.status,
                      )
                      return (
                        <li
                          key={refund.id}
                          className="flex items-center justify-between gap-2 rounded-control border border-outline-variant/60 bg-surface-container-low/40 px-3 py-2 text-xs"
                        >
                          <div className="space-y-0.5">
                            <p className="font-medium text-on-surface">
                              {refund.reason ?? "Manual refund"}
                            </p>
                            <p className="text-on-surface-variant">
                              {formatShortReference(refund.paymentId, "PAY")} ·{" "}
                              {formatDateTime(refund.createdAtUtc, {
                                timeZone: detail.businessTimeZoneId,
                              })}
                            </p>
                          </div>
                          <div className="flex items-center gap-2">
                            <span className="font-semibold text-on-surface tabular-nums">
                              -{formatMoney(refund.amount)}
                            </span>
                            <Badge variant={refundBadge.variant} size="sm">
                              {refundBadge.label}
                            </Badge>
                          </div>
                        </li>
                      )
                    })}
                  </ul>
                </div>
              </>
            )}
          </Card>
        </div>
      </div>

      {isOwnerOrAdmin && (
        <>
          <RecordPaymentModal
            isOpen={recordModalType !== null}
            businessId={detail.businessId}
            currency={detail.totalAmount.currency}
            timeZone={detail.businessTimeZoneId}
            initialAppointmentId={detail.id}
            initialAppointmentLabel={`${formatShortReference(detail.id, "APT")} · ${detail.customer.fullName} · ${appointmentDate} (${formatMoney(detail.totalAmount)})`}
            initialPaymentType={recordModalType}
            lockAppointment
            onClose={() => setRecordModalType(null)}
            onSuccess={handlePaymentRecorded}
          />
          <RefundPaymentModal
            isOpen={refundTargetPayment !== null}
            businessId={detail.businessId}
            payment={refundTargetPayment}
            existingRefunds={detail.paymentSummary.refunds}
            timeZone={detail.businessTimeZoneId}
            onClose={() => setRefundTargetPayment(null)}
            onSuccess={handleRefundRecorded}
          />
          <ReassignStaffModal
            isOpen={isReassignOpen}
            businessId={detail.businessId}
            appointment={detail}
            onClose={() => setIsReassignOpen(false)}
            onReassigned={handleStaffReassigned}
          />
        </>
      )}

      <RescheduleModal
        key={`${detail.id}:${detail.startsAtUtc}:${isRescheduleOpen ? "open" : "closed"}`}
        isOpen={isRescheduleOpen}
        businessId={detail.businessId}
        appointment={detail}
        onClose={() => setIsRescheduleOpen(false)}
        onRescheduled={handleRescheduled}
      />

      <ConfirmationDialog
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isTransitioning) {
            setPendingAction(null)
            setCancellationReason("")
          }
        }}
        onConfirm={handleExecutePendingAction}
        title={
          pendingAction === "complete"
            ? "Mark Appointment Completed?"
            : pendingAction === "no-show"
              ? "Mark Appointment as No-Show?"
              : "Cancel Appointment?"
        }
        description={
          pendingAction === "complete"
            ? "This marks the appointment as completed. Historical price snapshots and payment records remain untouched."
            : pendingAction === "no-show"
              ? "This marks the appointment as no-show and prevents further status transitions."
              : "Please review the appointment before cancelling."
        }
        cancelText={pendingAction === "cancel" ? "Keep appointment" : "Cancel"}
        confirmText={
          pendingAction === "complete"
            ? "Mark Completed"
            : pendingAction === "no-show"
              ? "Mark No-Show"
              : "Cancel Appointment"
        }
        variant={
          pendingAction === "no-show" || pendingAction === "cancel"
            ? "danger"
            : "default"
        }
        loading={isTransitioning}
      >
        {pendingAction === "cancel" && (
          <div className="mt-3 space-y-3 text-left">
            <div className="rounded-control border border-error/20 bg-error-soft p-3 text-sm text-error">
              <p className="mb-1 font-semibold">{detail.customer.fullName} · {appointmentDate} · {startTime}</p>
              Cancellation releases this slot immediately and cannot be undone. Payments stay on record and are not automatically refunded.
            </div>
            <label
              htmlFor="detail-cancellation-reason"
              className="block text-sm font-medium text-on-surface"
            >
              Cancellation Reason{" "}
              <span className="font-normal text-on-surface-variant">
                (optional)
              </span>
            </label>
            <textarea
              id="detail-cancellation-reason"
              rows={3}
              maxLength={1000}
              disabled={isTransitioning}
              value={cancellationReason}
              onChange={(event) => setCancellationReason(event.target.value)}
              placeholder="Optional reason for cancellation (e.g., customer called to cancel)..."
              className="w-full rounded-control border border-outline-variant bg-surface px-3 py-2 text-sm text-on-surface placeholder:text-on-surface-variant focus:border-primary focus:ring-2 focus:ring-primary/20 focus:outline-none disabled:opacity-50"
            />
            <p className="text-right text-xs text-on-surface-variant tabular-nums">
              {cancellationReason.length}/1000
            </p>
          </div>
        )}
      </ConfirmationDialog>

      <Toast
        isOpen={toastState !== null}
        onClose={() => setToastState(null)}
        variant="success"
        title={toastState?.title ?? "Updated"}
        message={toastState?.message ?? ""}
      />
    </PageContainer>
  )
}

export default AppointmentDetailPage

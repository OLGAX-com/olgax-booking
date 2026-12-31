import type { PaymentStatus } from "../../components/ui/PaymentSummary"
import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse, PagedResponse } from "../../types/api"

export type PaymentType = "full" | "deposit" | "balance"

export type ManualPaymentMethod = "cash" | "cardTerminal" | "bankTransfer"

export type PaymentMethod = ManualPaymentMethod | "onlineGateway"

export type PaymentTransactionStatus =
  | "pending"
  | "succeeded"
  | "failed"
  | "cancelled"

export type RefundStatus = "pending" | "succeeded" | "failed"

export type AppointmentPaymentApiStatus =
  | "unpaid"
  | "pending"
  | "failed"
  | "partiallyPaid"
  | "paid"
  | "partiallyRefunded"
  | "refunded"

export type PaymentSortField = "createdAtUtc" | "paidAtUtc" | "amount"

export interface PaymentItem {
  id: string
  businessId: string
  appointmentId: string
  amount: MoneyResponse
  paymentType: PaymentType
  paymentMethod: PaymentMethod
  paymentStatus: PaymentTransactionStatus
  notes: string | null
  paymentProvider: string | null
  providerReference: string | null
  paidAtUtc: string | null
  createdAtUtc: string
  updatedAtUtc: string
}

export interface PaymentRefundItem {
  id: string
  paymentId: string
  amount: MoneyResponse
  status: RefundStatus
  reason: string | null
  createdAtUtc: string
  updatedAtUtc: string
}

export interface RefundRecordResponse {
  id: string
  businessId: string
  paymentId: string
  appointmentId: string
  amount: MoneyResponse
  status: RefundStatus
  reason: string | null
  createdAtUtc: string
  updatedAtUtc: string
}

export interface CreateRefundPayload {
  amount: number
  status?: RefundStatus
  reason?: string | null
}

export interface AppointmentPaymentSummary {
  appointmentId: string
  businessId: string
  status: AppointmentPaymentApiStatus
  totalAmount: MoneyResponse
  paidAmount: MoneyResponse
  grossPaidAmount: MoneyResponse
  depositPaidAmount: MoneyResponse
  refundedAmount: MoneyResponse
  netPaidAmount: MoneyResponse
  remainingBalance?: MoneyResponse | null
  payments: PaymentItem[]
  refunds: PaymentRefundItem[]
}

export interface ListPaymentsParams {
  page?: number
  pageSize?: number
  sortBy?: PaymentSortField
  sortDirection?: "asc" | "desc"
  appointmentId?: string
  paymentStatus?: PaymentTransactionStatus
  paymentType?: PaymentType
  paymentMethod?: PaymentMethod
  search?: string
  startDate?: string
  endDate?: string
}

export interface RecordPaymentPayload {
  appointmentId: string
  amount: number
  currency?: string
  paymentType: PaymentType
  paymentMethod: ManualPaymentMethod
  paymentStatus: PaymentTransactionStatus
  notes?: string | null
  providerReference?: string | null
}

/**
 * Lists business-scoped payment transactions with filtering, sorting, and pagination (`M4-F04` / `OLGAXBOOK-59`).
 */
export async function listPayments(
  businessId: string,
  params: ListPaymentsParams = {},
  signal?: AbortSignal,
): Promise<PagedResponse<PaymentItem>> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 10))

  if (params.sortBy) {
    searchParams.set("sortBy", params.sortBy)
  }
  if (params.sortDirection) {
    searchParams.set("sortDirection", params.sortDirection)
  }
  if (params.appointmentId) {
    searchParams.set("appointmentId", params.appointmentId)
  }
  if (params.paymentStatus) {
    searchParams.set("paymentStatus", params.paymentStatus)
  }
  if (params.paymentType) {
    searchParams.set("paymentType", params.paymentType)
  }
  if (params.paymentMethod) {
    searchParams.set("paymentMethod", params.paymentMethod)
  }
  if (params.search && params.search.trim().length > 0) {
    searchParams.set("search", params.search.trim())
  }
  if (params.startDate) {
    searchParams.set("startDate", params.startDate)
  }
  if (params.endDate) {
    searchParams.set("endDate", params.endDate)
  }

  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/payments?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<PaymentItem>>(path, { signal })
}

/**
 * Records a manual/offline payment transaction (`POST /api/v1/businesses/{businessId}/payments`).
 */
export async function recordPayment(
  businessId: string,
  payload: RecordPaymentPayload,
): Promise<PaymentItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/payments`
  return await apiClient.post<PaymentItem>(path, payload)
}

/**
 * Records a manual full or partial refund against a succeeded payment
 * (`POST /api/v1/businesses/{businessId}/payments/{paymentId}/refund`, `M4-F06` / `OLGAXBOOK-63`).
 */
export async function recordPaymentRefund(
  businessId: string,
  paymentId: string,
  payload: CreateRefundPayload,
): Promise<RefundRecordResponse> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/payments/${encodeURIComponent(paymentId)}/refund`
  return await apiClient.post<RefundRecordResponse>(path, payload)
}

/**
 * Retrieves the derived two-tier aggregate payment summary for an appointment (`OLGAXBOOK-60`).
 */
export async function getAppointmentPaymentSummary(
  businessId: string,
  appointmentId: string,
  signal?: AbortSignal,
): Promise<AppointmentPaymentSummary> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/payment-summary`
  return await apiClient.get<AppointmentPaymentSummary>(path, { signal })
}

/**
 * Maps D4 API `camelCase` `AppointmentPaymentStatus` values to the `PaymentSummary` component prop union.
 */
export function toUiPaymentSummaryStatus(rawStatus: string | undefined | null): PaymentStatus {
  switch ((rawStatus ?? "").trim().toLowerCase()) {
    case "paid":
      return "paid"
    case "partiallypaid":
    case "partially-paid":
      return "partially-paid"
    case "partiallyrefunded":
    case "partially-refunded":
      return "partially-refunded"
    case "refunded":
      return "refunded"
    case "pending":
      return "pending"
    case "failed":
      return "failed"
    default:
      return "unpaid"
  }
}

export function formatPaymentMethodLabel(rawMethod: string | undefined | null): string {
  switch ((rawMethod ?? "").trim().toLowerCase()) {
    case "cash":
      return "Cash"
    case "cardterminal":
    case "card_terminal":
      return "Card Terminal"
    case "banktransfer":
    case "bank_transfer":
      return "Bank Transfer"
    case "onlinegateway":
    case "online_gateway":
      return "Online Gateway"
    default:
      return rawMethod?.trim() || ""
  }
}

export function formatPaymentTypeLabel(rawType: string | undefined | null): string {
  switch ((rawType ?? "").trim().toLowerCase()) {
    case "full":
      return "Full Payment"
    case "deposit":
      return "Deposit"
    case "balance":
      return "Balance"
    default:
      return rawType?.trim() || ""
  }
}

export function getTransactionStatusBadgeMeta(rawStatus: string | undefined | null): {
  label: string
  variant: "default" | "success" | "warning" | "error" | "info"
} {
  switch ((rawStatus ?? "").trim().toLowerCase()) {
    case "succeeded":
      return { label: "Succeeded", variant: "success" }
    case "pending":
      return { label: "Pending", variant: "info" }
    case "failed":
      return { label: "Failed", variant: "error" }
    case "cancelled":
      return { label: "Cancelled", variant: "default" }
    default:
      return { label: "Unknown", variant: "default" }
  }
}

export function getRefundStatusBadgeMeta(rawStatus: string | undefined | null): {
  label: string
  variant: "default" | "success" | "warning" | "error" | "info"
} {
  switch ((rawStatus ?? "").trim().toLowerCase()) {
    case "succeeded":
      return { label: "Succeeded", variant: "success" }
    case "pending":
      return { label: "Pending", variant: "info" }
    case "failed":
      return { label: "Failed", variant: "error" }
    default:
      return { label: "Unknown", variant: "default" }
  }
}

/**
 * Computes the remaining refundable cap for a `succeeded` payment per `D9`:
 * both `succeeded` and `pending` refunds reserve balance, while `failed` refunds do not.
 */
export function calculateRemainingRefundableAmount(
  payment: Pick<PaymentItem, "id" | "amount" | "paymentStatus">,
  refunds: readonly PaymentRefundItem[] = [],
): number {
  if (payment.paymentStatus !== "succeeded") {
    return 0
  }

  const reservedAmount = refunds
    .filter(
      (refund) =>
        refund.paymentId === payment.id &&
        (refund.status === "succeeded" || refund.status === "pending"),
    )
    .reduce((sum, refund) => sum + refund.amount.amount, 0)

  const remaining = Math.round((payment.amount.amount - reservedAmount) * 100) / 100
  return Math.max(0, remaining)
}

export function formatShortReference(id: string | undefined | null, prefix = "OB"): string {
  if (!id) {
    return "—"
  }
  const compact = id.replace(/-/g, "").trim()
  if (compact.length === 0) {
    return "—"
  }
  return `#${prefix}-${compact.slice(0, 6).toUpperCase()}`
}

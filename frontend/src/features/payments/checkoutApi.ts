import { apiClient } from "../../lib/apiClient"
import type { MoneyResponse } from "../../types/api"
import type {
  AppointmentPaymentApiStatus,
  PaymentMethod,
  PaymentTransactionStatus,
  PaymentType,
} from "./paymentsApi"

export type PaymentCheckoutSessionStatus =
  | "open"
  | "completed"
  | "failed"
  | "expired"
  | "cancelled"

export interface CheckoutServiceItemDto {
  sequenceOrder: number
  serviceName: string
  staffName: string
  durationMinutes: number
  unitPrice: MoneyResponse
}

export interface CheckoutPaymentOptionDto {
  paymentType: PaymentType
  label: string
  description: string
  amount: MoneyResponse
  remainingAfterPayment: MoneyResponse
  isRecommended: boolean
}

export interface CheckoutSessionDto {
  sessionId: string
  paymentId: string
  businessId: string
  appointmentId: string
  provider: string
  providerDisplayName: string
  providerSessionId: string
  paymentType: PaymentType
  paymentStatus: PaymentTransactionStatus
  sessionStatus: PaymentCheckoutSessionStatus
  amount: MoneyResponse
  checkoutUrl: string
  clientToken: string | null
  expiresAtUtc: string
  completedAtUtc: string | null
  createdAtUtc: string
  isIdempotentReplay: boolean
}

export interface PublicCheckoutTransactionDto {
  paymentId: string
  amount: MoneyResponse
  paymentType: PaymentType
  paymentMethod: PaymentMethod
  paymentStatus: PaymentTransactionStatus
  paymentProvider: string | null
  providerReference: string | null
  paidAtUtc: string | null
  createdAtUtc: string
}

export interface PublicCheckoutOverviewResponse {
  businessId: string
  businessName: string
  businessTimeZoneId: string
  appointmentId: string
  appointmentStatus: string
  startsAtUtc: string
  endsAtUtc: string
  customerName: string
  services: CheckoutServiceItemDto[]
  requiresDeposit: boolean
  depositRatePercent: number
  paymentStatus: AppointmentPaymentApiStatus
  totalAmount: MoneyResponse
  requiredDepositAmount: MoneyResponse
  paidAmount: MoneyResponse
  depositPaidAmount: MoneyResponse
  pendingAmount: MoneyResponse
  refundedAmount: MoneyResponse
  remainingBalance?: MoneyResponse | null
  isCheckoutEligible: boolean
  ineligibleReason: string | null
  paymentOptions: CheckoutPaymentOptionDto[]
  gatewayProvider: string
  gatewayDisplayName: string
  sandboxMode: boolean
  activeSession: CheckoutSessionDto | null
  recentTransactions: PublicCheckoutTransactionDto[]
}

export interface CreateCheckoutSessionPayload {
  paymentType: PaymentType
  idempotencyKey?: string | null
  returnUrl?: string | null
}

export interface CompleteSandboxCheckoutPayload {
  outcome: "succeeded" | "failed"
  clientToken: string
  cardLast4?: string | null
}

/**
 * Fetches the authoritative server-calculated LKR deposit/full checkout summary
 * for a customer appointment (`GET /api/v1/public/businesses/{businessId}/appointments/{appointmentId}/payments/checkout`).
 */
export async function getPublicCheckoutOverview(
  businessId: string,
  appointmentId: string,
  signal?: AbortSignal,
): Promise<PublicCheckoutOverviewResponse> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/payments/checkout`
  return await apiClient.get<PublicCheckoutOverviewResponse>(path, { signal })
}

/**
 * Creates (or idempotently retrieves) a verified gateway checkout session
 * (`POST /api/v1/public/businesses/{businessId}/appointments/{appointmentId}/payments/checkout`).
 */
export async function createCheckoutSession(
  businessId: string,
  appointmentId: string,
  payload: CreateCheckoutSessionPayload,
): Promise<CheckoutSessionDto> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/payments/checkout`
  const headers: Record<string, string> = {}
  if (payload.idempotencyKey && payload.idempotencyKey.trim().length > 0) {
    headers["Idempotency-Key"] = payload.idempotencyKey.trim()
  }

  return await apiClient.post<CheckoutSessionDto>(path, payload, { headers })
}

/**
 * Retrieves the verified status of an existing checkout session.
 */
export async function getCheckoutSessionStatus(
  businessId: string,
  appointmentId: string,
  sessionId: string,
  signal?: AbortSignal,
): Promise<CheckoutSessionDto> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/payments/checkout/${encodeURIComponent(sessionId)}`
  return await apiClient.get<CheckoutSessionDto>(path, { signal })
}

/**
 * Submits a sandbox gateway payment outcome (`succeeded` or `failed`) that signs and dispatches
 * a real HMAC-verified provider webhook on the server (`T-M4P01-1`).
 */
export async function completeSandboxCheckoutSession(
  businessId: string,
  appointmentId: string,
  sessionId: string,
  payload: CompleteSandboxCheckoutPayload,
): Promise<CheckoutSessionDto> {
  const path = `/api/v1/public/businesses/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/payments/checkout/${encodeURIComponent(sessionId)}/complete-sandbox`
  return await apiClient.post<CheckoutSessionDto>(path, payload)
}

export function buildPublicCheckoutPath(
  businessId: string,
  appointmentId: string,
): string {
  return `/book/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/checkout`
}

export function buildPublicPaymentResultPath(
  businessId: string,
  appointmentId: string,
  sessionId?: string | null,
): string {
  const base = `/book/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}/payment-result`
  if (sessionId && sessionId.trim().length > 0) {
    return `${base}?sessionId=${encodeURIComponent(sessionId.trim())}`
  }
  return base
}

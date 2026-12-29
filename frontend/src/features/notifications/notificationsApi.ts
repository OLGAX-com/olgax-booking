import { apiClient } from "../../lib/apiClient"
import type { PagedResponse } from "../../types/api"

export type NotificationChannel = "email"

export type NotificationType =
  | "appointmentConfirmation"
  | "appointmentRescheduled"
  | "appointmentCancelled"
  | "appointmentReminder"
  | "memberInvitation"

export type NotificationDeliveryStatus =
  | "pending"
  | "scheduled"
  | "sent"
  | "failed"
  | "cancelled"

export type NotificationSortField =
  | "createdAtUtc"
  | "scheduledAtUtc"
  | "sentAtUtc"

export interface NotificationItem {
  id: string
  businessId: string
  appointmentId: string | null
  businessCustomerId: string | null
  channel: NotificationChannel
  notificationType: NotificationType
  status: NotificationDeliveryStatus
  recipient: string
  scheduledAtUtc: string | null
  sentAtUtc: string | null
  createdAtUtc: string
  canResend: boolean
}

export interface ListNotificationsParams {
  page?: number
  pageSize?: number
  sortBy?: NotificationSortField
  sortDirection?: "asc" | "desc"
  status?: NotificationDeliveryStatus
  notificationType?: NotificationType
  appointmentId?: string
  search?: string
}

/**
 * Lists paginated, filterable, business-scoped notification history (`GET /api/v1/businesses/{businessId}/notifications`, `M4-F03` / `OLGAXBOOK-58`).
 */
export async function listNotifications(
  businessId: string,
  params: ListNotificationsParams = {},
  signal?: AbortSignal,
): Promise<PagedResponse<NotificationItem>> {
  const searchParams = new URLSearchParams()
  searchParams.set("page", String(params.page ?? 1))
  searchParams.set("pageSize", String(params.pageSize ?? 20))

  if (params.sortBy) {
    searchParams.set("sortBy", params.sortBy)
  }
  if (params.sortDirection) {
    searchParams.set("sortDirection", params.sortDirection)
  }
  if (params.status) {
    searchParams.set("status", params.status)
  }
  if (params.notificationType) {
    searchParams.set("notificationType", params.notificationType)
  }
  if (params.appointmentId) {
    searchParams.set("appointmentId", params.appointmentId)
  }
  if (params.search && params.search.trim().length > 0) {
    searchParams.set("search", params.search.trim())
  }

  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/notifications?${searchParams.toString()}`
  return await apiClient.get<PagedResponse<NotificationItem>>(path, { signal })
}

/**
 * Triggers a safe manual resend for a `Failed` notification (`POST /api/v1/businesses/{businessId}/notifications/{notificationId}/resend`, `M4-F03` / `Q19`).
 */
export async function resendNotification(
  businessId: string,
  notificationId: string,
): Promise<NotificationItem> {
  const path = `/api/v1/businesses/${encodeURIComponent(businessId)}/notifications/${encodeURIComponent(notificationId)}/resend`
  return await apiClient.post<NotificationItem>(path)
}

export function formatNotificationTypeLabel(
  rawType: string | undefined | null,
): string {
  switch ((rawType ?? "").trim().toLowerCase()) {
    case "appointmentconfirmation":
    case "appointment_confirmation":
      return "Booking Confirmation"
    case "appointmentrescheduled":
    case "appointment_rescheduled":
      return "Appointment Rescheduled"
    case "appointmentcancelled":
    case "appointment_cancelled":
      return "Appointment Cancelled"
    case "appointmentreminder":
    case "appointment_reminder":
      return "Appointment Reminder"
    case "memberinvitation":
    case "member_invitation":
      return "Team Invitation"
    default:
      return rawType?.trim() || "Notification"
  }
}

export function formatNotificationChannelLabel(
  rawChannel: string | undefined | null,
): string {
  switch ((rawChannel ?? "").trim().toLowerCase()) {
    case "email":
      return "Email"
    default:
      return rawChannel?.trim() || "Email"
  }
}

export function getNotificationStatusBadgeMeta(
  rawStatus: string | undefined | null,
): {
  label: string
  variant: "default" | "success" | "warning" | "error" | "info"
} {
  switch ((rawStatus ?? "").trim().toLowerCase()) {
    case "sent":
      return { label: "Sent", variant: "success" }
    case "scheduled":
      return { label: "Scheduled", variant: "info" }
    case "pending":
      return { label: "Pending", variant: "warning" }
    case "failed":
      return { label: "Failed", variant: "error" }
    case "cancelled":
      return { label: "Cancelled", variant: "default" }
    default:
      return { label: "Unknown", variant: "default" }
  }
}

export function formatNotificationReference(
  id: string | undefined | null,
  prefix = "NTF",
): string {
  if (!id) {
    return "—"
  }
  const compact = id.replace(/-/g, "").trim()
  if (compact.length === 0) {
    return "—"
  }
  return `#${prefix}-${compact.slice(0, 6).toUpperCase()}`
}

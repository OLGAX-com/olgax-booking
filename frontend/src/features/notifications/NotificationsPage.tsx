import { useEffect, useState } from "react"
import { useNavigate, useParams, useSearchParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import DataTable, { type DataTableColumn } from "../../components/ui/DataTable"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Pagination from "../../components/ui/Pagination"
import Select from "../../components/ui/Select"
import Toast from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import { DEFAULT_TIMEZONE, formatDateTime } from "../../lib/format"
import {
  formatNotificationChannelLabel,
  formatNotificationReference,
  formatNotificationTypeLabel,
  getNotificationStatusBadgeMeta,
  listNotifications,
  resendNotification,
  type NotificationDeliveryStatus,
  type NotificationItem,
  type NotificationSortField,
  type NotificationType,
} from "./notificationsApi"

type StatusFilter = "all" | NotificationDeliveryStatus
type TypeFilter = "all" | NotificationType
type SortOptionValue =
  | "createdAtUtc:desc"
  | "createdAtUtc:asc"
  | "scheduledAtUtc:asc"
  | "sentAtUtc:desc"

const STATUS_FILTER_OPTIONS = [
  { label: "Sent", value: "sent" },
  { label: "Scheduled", value: "scheduled" },
  { label: "Failed", value: "failed" },
  { label: "Pending", value: "pending" },
  { label: "Cancelled", value: "cancelled" },
]

const TYPE_FILTER_OPTIONS = [
  { label: "Booking Confirmation", value: "appointmentConfirmation" },
  { label: "Appointment Rescheduled", value: "appointmentRescheduled" },
  { label: "Appointment Cancelled", value: "appointmentCancelled" },
  { label: "Appointment Reminder", value: "appointmentReminder" },
  { label: "Team Invitation", value: "memberInvitation" },
]

const SORT_OPTIONS = [
  { label: "Newest First", value: "createdAtUtc:desc" },
  { label: "Oldest First", value: "createdAtUtc:asc" },
  { label: "Scheduled Time (Soonest)", value: "scheduledAtUtc:asc" },
  { label: "Sent Time (Most Recent)", value: "sentAtUtc:desc" },
]

function parseSortOption(value: SortOptionValue): {
  sortBy: NotificationSortField
  sortDirection: "asc" | "desc"
} {
  const [sortBy, sortDirection] = value.split(":") as [
    NotificationSortField,
    "asc" | "desc",
  ]
  return { sortBy, sortDirection }
}

/**
 * Workspace Notification History & Manual Resend page (`/b/:businessId/notifications`, `M4-F03` / `OLGAXBOOK-58`).
 */
function NotificationsPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const navigate = useNavigate()
  const [searchParams, setSearchParams] = useSearchParams()
  const { workspaces, activeWorkspace, isLoading: workspaceLoading } =
    useWorkspace()

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace

  const workspaceTimeZone = currentWorkspace?.timeZone || DEFAULT_TIMEZONE
  const isStaffRole = currentWorkspace?.role === "staff"

  const initialAppointmentParam = searchParams.get("appointmentId")

  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(20)
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("all")
  const [typeFilter, setTypeFilter] = useState<TypeFilter>("all")
  const [recipientQuery, setRecipientQuery] = useState("")
  const [appointmentFilterId, setAppointmentFilterId] = useState<string | null>(
    initialAppointmentParam && initialAppointmentParam.trim().length > 0
      ? initialAppointmentParam.trim()
      : null,
  )
  const [sortOption, setSortOption] =
    useState<SortOptionValue>("createdAtUtc:desc")
  const [reloadNonce, setReloadNonce] = useState(0)

  const [items, setItems] = useState<NotificationItem[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(0)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [resendingId, setResendingId] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)
  const [toastState, setToastState] = useState<{
    variant: "success" | "error" | "info"
    title: string
    message: string
  } | null>(null)

  const { sortBy, sortDirection } = parseSortOption(sortOption)
  const trimmedSearch = recipientQuery.trim()

  const requestKey = businessId
    ? `${businessId}:${page}:${pageSize}:${sortBy}:${sortDirection}:${statusFilter}:${typeFilter}:${appointmentFilterId ?? ""}:${trimmedSearch}:${reloadNonce}`
    : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    listNotifications(
      businessId,
      {
        page,
        pageSize,
        sortBy,
        sortDirection,
        status: statusFilter === "all" ? undefined : statusFilter,
        notificationType: typeFilter === "all" ? undefined : typeFilter,
        appointmentId: appointmentFilterId ?? undefined,
        search: trimmedSearch.length > 0 ? trimmedSearch : undefined,
      },
      controller.signal,
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setItems(response.items)
        setTotalCount(response.totalCount)
        setTotalPages(response.totalPages)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const safeMessage = isApiError(error)
          ? error.status === 403
            ? "You do not have permission to view notifications for this workspace."
            : error.detail || "Unable to load notification delivery logs."
          : "Unable to load notification delivery logs."

        setLoadError(safeMessage)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    appointmentFilterId,
    businessId,
    page,
    pageSize,
    requestKey,
    sortBy,
    sortDirection,
    statusFilter,
    trimmedSearch,
    typeFilter,
  ])

  const loadingList = Boolean(requestKey) && loadedKey !== requestKey

  const hasActiveFilters =
    statusFilter !== "all" ||
    typeFilter !== "all" ||
    trimmedSearch.length > 0 ||
    appointmentFilterId !== null

  const handleClearFilters = () => {
    setStatusFilter("all")
    setTypeFilter("all")
    setRecipientQuery("")
    setAppointmentFilterId(null)
    setPage(1)

    if (searchParams.has("appointmentId")) {
      const next = new URLSearchParams(searchParams)
      next.delete("appointmentId")
      setSearchParams(next, { replace: true })
    }
  }

  const handleOpenAppointment = (targetAppointmentId: string) => {
    navigate(
      `/b/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(targetAppointmentId)}`,
    )
  }

  const handleResend = async (notification: NotificationItem) => {
    if (!businessId || resendingId !== null) {
      return
    }

    setActionError(null)
    setResendingId(notification.id)

    try {
      const updated = await resendNotification(businessId, notification.id)
      setReloadNonce((prev) => prev + 1)

      const typeLabel = formatNotificationTypeLabel(updated.notificationType)
      if (updated.status === "sent") {
        setToastState({
          variant: "success",
          title: "Notification resent",
          message: `Sent ${typeLabel.toLowerCase()} email to ${updated.recipient}.`,
        })
      } else if (updated.status !== "failed") {
        setToastState({
          variant: "info",
          title: "Delivery status updated",
          message: `${typeLabel} · ${getNotificationStatusBadgeMeta(updated.status).label}`,
        })
      } else {
        setToastState({
          variant: "error",
          title: "Delivery attempt failed",
          message: `The email provider could not deliver to ${updated.recipient}. The notification remains marked as Failed so you can retry later.`,
        })
      }
    } catch (error: unknown) {
      if (isApiError(error)) {
        const safeMessage =
          error.status === 409
            ? error.detail || "Only failed notifications can be resent."
            : error.status === 403
              ? "You do not have permission to resend this notification."
              : error.status === 404
                ? "This notification could not be found in this workspace."
                : "Unable to resend notification right now. Please try again."
        setActionError(safeMessage)
      } else {
        setActionError(
          "Unable to resend notification right now. Please try again.",
        )
      }
    } finally {
      setResendingId(null)
    }
  }

  const columns: readonly DataTableColumn<NotificationItem>[] = [
    {
      id: "createdAt",
      header: "Logged At",
      minWidth: "125px",
      cell: (row) => {
        const formatted = formatDateTime(row.createdAtUtc, {
          timeZone: workspaceTimeZone,
          dateStyle: "medium",
          timeStyle: "short",
        })
        return (
          <div className="space-y-0.5">
            <p className="font-medium text-on-surface tabular-nums">
              {formatted || "—"}
            </p>
            <p className="font-mono text-xs text-on-surface-variant">
              {formatNotificationReference(row.id, "NTF")}
            </p>
          </div>
        )
      },
    },
    {
      id: "type",
      header: "Event",
      minWidth: "140px",
      cell: (row) => (
        <div className="space-y-1.5">
          <p className="font-medium text-on-surface">
            {formatNotificationTypeLabel(row.notificationType)}
          </p>
          <Badge variant="info" size="sm">
            {formatNotificationChannelLabel(row.channel)}
          </Badge>
        </div>
      ),
    },
    {
      id: "recipient",
      header: "Recipient",
      minWidth: "140px",
      cell: (row) => (
        <span className="break-all font-medium text-on-surface">
          {row.recipient}
        </span>
      ),
    },
    {
      id: "appointment",
      header: "Appointment",
      minWidth: "118px",
      cell: (row) => {
        if (!row.appointmentId) {
          return <span className="text-xs text-on-surface-variant">—</span>
        }

        const appointmentId = row.appointmentId
        const isFiltered = appointmentFilterId === appointmentId

        return (
          <div className="flex flex-wrap items-center gap-1.5">
            <button
              type="button"
              onClick={() => handleOpenAppointment(appointmentId)}
              className={[
                "inline-flex items-center gap-1 rounded-control px-2 py-1 font-mono text-xs font-medium transition-colors",
                isFiltered
                  ? "bg-primary/12 text-primary"
                  : "bg-surface-container-low text-on-surface hover:bg-surface-container hover:text-primary",
              ].join(" ")}
              title="Open appointment details"
            >
              <span>{formatNotificationReference(appointmentId, "APT")}</span>
            </button>
            {!isFiltered && (
              <button
                type="button"
                onClick={() => {
                  setAppointmentFilterId(appointmentId)
                  setPage(1)
                }}
                className="text-xs text-on-surface-variant underline-offset-2 hover:text-primary hover:underline"
                title="Filter notifications to this appointment"
              >
                Filter
              </button>
            )}
          </div>
        )
      },
    },
    {
      id: "status",
      header: "Status",
      minWidth: "95px",
      cell: (row) => {
        const meta = getNotificationStatusBadgeMeta(row.status)
        return (
          <Badge variant={meta.variant} size="sm" dot>
            {meta.label}
          </Badge>
        )
      },
    },
    {
      id: "deliveryTimestamp",
      header: "Delivery",
      minWidth: "140px",
      cell: (row) => {
        if (row.status === "sent" && row.sentAtUtc) {
          return (
            <div className="space-y-0.5 text-xs">
              <p className="font-medium text-on-surface tabular-nums">
                {formatDateTime(row.sentAtUtc, {
                  timeZone: workspaceTimeZone,
                  dateStyle: "medium",
                  timeStyle: "short",
                })}
              </p>
              <p className="text-on-surface-variant">Delivered</p>
            </div>
          )
        }

        if (row.status === "scheduled" && row.scheduledAtUtc) {
          return (
            <div className="space-y-0.5 text-xs">
              <p className="font-medium text-on-surface tabular-nums">
                {formatDateTime(row.scheduledAtUtc, {
                  timeZone: workspaceTimeZone,
                  dateStyle: "medium",
                  timeStyle: "short",
                })}
              </p>
              <p className="text-on-surface-variant">Scheduled reminder</p>
            </div>
          )
        }

        if (row.status === "failed") {
          return (
            <span className="text-xs font-medium text-error">
              Delivery failed — eligible for resend
            </span>
          )
        }

        if (row.status === "cancelled") {
          return (
            <span className="text-xs text-on-surface-variant">
              Suppressed (appointment updated/cancelled)
            </span>
          )
        }

        return (
          <span className="text-xs text-on-surface-variant">
            Processing...
          </span>
        )
      },
    },
    {
      id: "actions",
      header: "Actions",
      align: "right",
      minWidth: "95px",
      cell: (row) => {
        const isEligibleForResend = row.status === "failed" || row.canResend
        if (!isEligibleForResend) {
          return <span className="text-xs text-on-surface-variant">—</span>
        }

        const isRowResending = resendingId === row.id

        return (
          <Button
            type="button"
            variant="outline"
            size="sm"
            loading={isRowResending}
            disabled={resendingId !== null}
            onClick={() => {
              void handleResend(row)
            }}
          >
            {isRowResending ? "Resending..." : "Resend"}
          </Button>
        )
      },
    },
  ]

  if (workspaceLoading && !currentWorkspace) {
    return (
      <PageContainer>
        <LoadingState
          variant="page"
          title="Loading notification history"
          description="Preparing workspace delivery logs..."
        />
      </PageContainer>
    )
  }

  return (
    <PageContainer className="space-y-6">
      <PageHeader
        eyebrow="Communications"
        title="Notification history"
        description={
          isStaffRole
            ? `Email delivery log for your assigned appointments (times shown in ${workspaceTimeZone}).`
            : `Transactional booking confirmations, updates, invitations, and scheduled reminders (times shown in ${workspaceTimeZone}).`
        }
        actions={
          <Button
            type="button"
            variant="outline"
            onClick={() => setReloadNonce((prev) => prev + 1)}
            disabled={loadingList || resendingId !== null}
          >
            Refresh
          </Button>
        }
      />

      {loadError && (
        <Alert
          variant="error"
          title="Unable to load notifications"
          description={loadError}
          actionLabel="Retry"
          onAction={() => setReloadNonce((prev) => prev + 1)}
        />
      )}

      {actionError && (
        <Alert
          variant="error"
          title="Resend could not be completed"
          description={actionError}
          dismissible
          onDismiss={() => setActionError(null)}
        />
      )}

      {resendingId && <p role="status" className="text-sm font-medium text-primary">Resending email…</p>}

      {/* Filters & Sorting */}
      <Card variant="outlined" padding="md" className="shadow-[var(--shadow-card)]">
        {!loadingList && !loadError && items.length > 0 && (
          <div className="mb-4 flex flex-wrap items-center gap-2 border-b border-outline-variant/60 pb-3">
            <h2 className="mr-auto text-sm font-semibold">Delivery on this page</h2>
            {(["sent", "failed", "pending", "scheduled", "cancelled"] as const).map(status => {
              const count = items.filter(item => item.status === status).length
              const meta = getNotificationStatusBadgeMeta(status)
              return count > 0 && (
                <Badge key={status} variant={meta.variant} dot>{meta.label} · {count}</Badge>
              )
            })}
          </div>
        )}
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Select
            name="statusFilter"
            label="Delivery Status"
            placeholder="All Statuses"
            value={statusFilter === "all" ? "" : statusFilter}
            onChange={(event) => {
              setStatusFilter((event.target.value || "all") as StatusFilter)
              setPage(1)
            }}
            options={STATUS_FILTER_OPTIONS}
          />

          <Select
            name="typeFilter"
            label="Notification Type"
            placeholder="All Notification Types"
            value={typeFilter === "all" ? "" : typeFilter}
            onChange={(event) => {
              setTypeFilter((event.target.value || "all") as TypeFilter)
              setPage(1)
            }}
            options={TYPE_FILTER_OPTIONS}
          />

          <Input
            name="recipientSearch"
            type="search"
            label="Recipient Email"
            placeholder="Filter by recipient email..."
            value={recipientQuery}
            onChange={(event) => {
              setRecipientQuery(event.target.value)
              setPage(1)
            }}
          />

          <Select
            name="sortOption"
            placeholder="Default order"
            label="Sort By"
            value={sortOption}
            onChange={(event) => {
              setSortOption((event.target.value || "createdAtUtc:desc") as SortOptionValue)
              setPage(1)
            }}
            options={SORT_OPTIONS}
          />
        </div>

        {hasActiveFilters && (
          <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-outline-variant/60 pt-3 text-xs">
            <div className="flex flex-wrap items-center gap-2 text-on-surface-variant">
              <span>Active filters applied</span>
              {appointmentFilterId && (
                <Badge variant="info" size="sm">
                  Appointment{" "}
                  {formatNotificationReference(appointmentFilterId, "APT")}
                </Badge>
              )}
            </div>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleClearFilters}
            >
              Clear all filters
            </Button>
          </div>
        )}
      </Card>

      {/* Delivery Log Table + Pagination */}
      <div className="space-y-4">
        <DataTable<NotificationItem>
          className="[&_td]:px-2.5 [&_th]:px-2.5"
          columns={columns}
          data={items}
          getRowKey={(row) => row.id}
          loading={loadingList}
          loadingRows={6}
          ariaLabel="Workspace notification delivery log"
          emptyState={
            <EmptyState
              icon={
                <span
                  className="material-symbols-outlined text-3xl"
                  aria-hidden="true"
                >
                  notifications
                </span>
              }
              title={
                hasActiveFilters
                  ? "No matching notifications found"
                  : "No notifications logged yet"
              }
              description={
                hasActiveFilters
                  ? "Try adjusting or clearing your status, type, or recipient filters."
                  : "Confirmation emails, reschedule/cancellation notices, team invitations, and scheduled reminders will appear here automatically."
              }
              actions={
                hasActiveFilters ? (
                  <Button
                    type="button"
                    variant="outline"
                    onClick={handleClearFilters}
                  >
                    Clear Filters
                  </Button>
                ) : undefined
              }
            />
          }
        />

        {totalCount > 0 && (
          <Pagination
            currentPage={page}
            totalPages={totalPages}
            totalCount={totalCount}
            pageSize={pageSize}
            pageSizeOptions={[10, 20, 50]}
            onPageChange={setPage}
            onPageSizeChange={(nextSize) => {
              setPageSize(nextSize)
              setPage(1)
            }}
            showPageSizeSelector
            disabled={loadingList}
            itemLabel="notifications"
          />
        )}
      </div>

      <Toast
        isOpen={toastState !== null}
        onClose={() => setToastState(null)}
        variant={toastState?.variant ?? "success"}
        title={toastState?.title ?? "Notification update"}
        message={toastState?.message ?? ""}
      />
    </PageContainer>
  )
}

export default NotificationsPage

import InitialsAvatar from "../../../components/ui/InitialsAvatar"
import { useEffect, useMemo, useRef, useState } from "react"
import Alert from "../../../components/ui/Alert"
import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import DataTable from "../../../components/ui/DataTable"
import type {
  DataTableColumn,
  DataTableSortState,
} from "../../../components/ui/DataTable"
import Divider from "../../../components/ui/Divider"
import EmptyState from "../../../components/ui/EmptyState"
import Input from "../../../components/ui/Input"
import Pagination from "../../../components/ui/Pagination"
import Select from "../../../components/ui/Select"
import type {
  AuditLogAction,
  AuditLogSortField,
  AuditLogsResponse,
  BusinessAuditLogItem,
} from "../types"

type BadgeVariant = "default" | "success" | "warning" | "error" | "info"

const ACTION_BADGE_MAP: Record<AuditLogAction, BadgeVariant> = {
  Created: "success",
  Updated: "info",
  Invited: "default",
  Cancelled: "error",
  Refunded: "warning",
}

const ENTITY_LABEL_MAP: Record<string, string> = {
  Business: "Business Profile",
  BusinessSetting: "Booking & Notification Rules",
  BusinessSettings: "Booking & Notification Rules",
  BusinessOperatingHours: "Operating Hours",
  BusinessHoliday: "Holidays",
  BusinessMembership: "Team & Access",
  Appointment: "Appointments",
  Payment: "Payments",
  Refund: "Refunds",
  Service: "Services",
  StaffMember: "Staff",
}

const SETTING_KEY_LABEL_MAP: Record<string, string> = {
  "booking.publicBookingEnabled": "Online booking availability",
  "booking.public_booking_enabled": "Online booking availability",
  "booking.minLeadTimeMinutes": "Minimum booking notice",
  "booking.min_lead_time_minutes": "Minimum booking notice",
  "booking.maxAdvanceDays": "Advance booking window",
  "booking.max_advance_days": "Advance booking window",
  "booking.slotIntervalMinutes": "Time slot interval",
  "booking.slot_interval_minutes": "Time slot interval",
  "booking.cancellationNoticeHours": "Cancellation notice window",
  "booking.cancellation_notice_hours": "Cancellation notice window",
  "booking.requireDeposit": "Deposit requirement",
  "booking.require_deposit": "Deposit requirement",
  "notifications.emailEnabled": "Email notifications",
  "notifications.email_enabled": "Email notifications",
  "notifications.sendConfirmationEmail": "Booking confirmation emails",
  "notifications.send_confirmation_email": "Booking confirmation emails",
  "notifications.sendReminderEmail": "Appointment reminder emails",
  "notifications.send_reminder_email": "Appointment reminder emails",
  "notifications.reminderLeadHours": "Reminder timing",
  "notifications.reminder_lead_hours": "Reminder timing",
}

const ENTITY_TYPE_OPTIONS = [
  { label: "Business Profile", value: "Business" },
  { label: "Booking & Notification Rules", value: "BusinessSetting" },
  { label: "Operating Hours", value: "BusinessOperatingHours" },
  { label: "Holidays", value: "BusinessHoliday" },
  { label: "Team & Access", value: "BusinessMembership" },
  { label: "Appointments", value: "Appointment" },
  { label: "Payments", value: "Payment" },
  { label: "Refunds", value: "Refund" },
  { label: "Services", value: "Service" },
  { label: "Staff", value: "StaffMember" },
]

function formatEntityLabel(entityType: string): string {
  const mapped = ENTITY_LABEL_MAP[entityType]
  if (mapped) {
    return mapped
  }

  return entityType.replace(/([a-z])([A-Z])/g, "$1 $2")
}

function formatSettingKeyLabel(rawKey: string): string {
  const trimmed = rawKey.trim()
  if (SETTING_KEY_LABEL_MAP[trimmed]) {
    return SETTING_KEY_LABEL_MAP[trimmed]
  }

  const withoutPrefix = trimmed.includes(".")
    ? trimmed.slice(trimmed.indexOf(".") + 1)
    : trimmed
  return withoutPrefix
    .replace(/_/g, " ")
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .toLowerCase()
    .replace(/^\w/, (ch) => ch.toUpperCase())
}

function formatAuditSummary(summary: string): string {
  const settingsMatch = /^Updated\s+(\d+)\s+setting\(s\):\s*(.+)$/i.exec(
    summary.trim()
  )
  if (settingsMatch) {
    const rawKeys = settingsMatch[2].split(",").map(formatSettingKeyLabel)
    return `Changed ${rawKeys.join(", ")}`
  }

  let formatted = summary
  for (const [technicalName, friendlyName] of Object.entries(ENTITY_LABEL_MAP)) {
    formatted = formatted.replace(
      new RegExp(`\\b${technicalName}\\b`, "g"),
      friendlyName
    )
  }

  return formatted
}

const DEFAULT_PAGE_SIZE = 20

export interface AuditLogsTabProps {
  /** Business IANA timezone identifier (`D3`) used to format timestamps and date filters. */
  businessTimeZone: string
  /** Optional server-paginated audit logs response (`M5-F06`); falls back to client-filtered mock items in preview. */
  data?: AuditLogsResponse | null
  /** Optional mock source list when rendering without a live API handler. */
  mockItems?: readonly BusinessAuditLogItem[]
  loading?: boolean
  errorMessage?: string | null
  onRetry?: () => void
  onQueryChange?: (query: {
    page: number
    pageSize: number
    sortBy?: AuditLogSortField
    sortDirection?: "asc" | "desc"
    entityType: string
    startDate: string
    endDate: string
    actor: string
  }) => void
}

function toBusinessDateKey(
  occurredAtUtc: string,
  businessTimeZone: string
): string {
  const date = new Date(occurredAtUtc)
  if (Number.isNaN(date.getTime())) {
    return ""
  }

  try {
    return new Intl.DateTimeFormat("en-CA", {
      timeZone: businessTimeZone,
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
    }).format(date)
  } catch {
    return date.toISOString().slice(0, 10)
  }
}

function formatAuditTimestamp(
  occurredAtUtc: string,
  businessTimeZone: string
): string {
  const date = new Date(occurredAtUtc)
  if (Number.isNaN(date.getTime())) {
    return occurredAtUtc
  }

  try {
    return new Intl.DateTimeFormat(undefined, {
      timeZone: businessTimeZone,
      year: "numeric",
      month: "short",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
    }).format(date)
  } catch {
    return date.toLocaleString()
  }
}

/**
 * Module 5 Business Audit Log Viewer tab (`M5-F06` / `M5-S02`).
 * Strictly read-only and restricted to `Owner` / `Admin` roles.
 */
function AuditLogsTab({
  businessTimeZone,
  data,
  mockItems,
  loading = false,
  errorMessage = null,
  onRetry,
  onQueryChange,
}: AuditLogsTabProps) {
  const [entityType, setEntityType] = useState("")
  const [startDate, setStartDate] = useState("")
  const [endDate, setEndDate] = useState("")
  const [actorFilter, setActorFilter] = useState("")
  const [debouncedActor, setDebouncedActor] = useState("")
  const [sortBy, setSortBy] = useState<AuditLogSortField>("occurredAtUtc")
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("desc")
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)

  const actorDebounceTimerRef = useRef<number | null>(null)

  useEffect(() => {
    return () => {
      if (actorDebounceTimerRef.current !== null) {
        window.clearTimeout(actorDebounceTimerRef.current)
      }
    }
  }, [])

  const hasInvalidDateRange = Boolean(
    startDate && endDate && startDate > endDate
  )

  const emitQuery = (next: {
    page?: number
    pageSize?: number
    sortBy?: AuditLogSortField
    sortDirection?: "asc" | "desc"
    entityType?: string
    startDate?: string
    endDate?: string
    actor?: string
  }) => {
    const resolved = {
      page: next.page ?? page,
      pageSize: next.pageSize ?? pageSize,
      sortBy: next.sortBy ?? sortBy,
      sortDirection: next.sortDirection ?? sortDirection,
      entityType: next.entityType ?? entityType,
      startDate: next.startDate ?? startDate,
      endDate: next.endDate ?? endDate,
      actor: next.actor ?? debouncedActor,
    }
    onQueryChange?.(resolved)
  }

  const handleSortChange = (nextSort: DataTableSortState | null) => {
    const nextSortBy: AuditLogSortField =
      nextSort &&
      (nextSort.columnId === "occurredAtUtc" ||
        nextSort.columnId === "entityType" ||
        nextSort.columnId === "action")
        ? nextSort.columnId
        : "occurredAtUtc"
    const nextSortDirection: "asc" | "desc" = nextSort?.direction ?? "desc"
    setSortBy(nextSortBy)
    setSortDirection(nextSortDirection)
    setPage(1)
    emitQuery({
      page: 1,
      sortBy: nextSortBy,
      sortDirection: nextSortDirection,
    })
  }

  const hasActiveFilters = Boolean(
    entityType || startDate || endDate || actorFilter.trim()
  )

  const filteredMockData = useMemo<AuditLogsResponse>(() => {
    if (data) {
      return data
    }

    if (!mockItems || hasInvalidDateRange) {
      return {
        items: [],
        page: 1,
        pageSize,
        totalCount: 0,
        totalPages: 0,
      }
    }

    const normalizedActor = actorFilter.trim().toLowerCase()
    const filtered = mockItems.filter((item) => {
      if (entityType && item.entityType !== entityType) {
        return false
      }

      if (normalizedActor) {
        const matchesActor = item.actorDisplayName
          .toLowerCase()
          .includes(normalizedActor)
        if (!matchesActor) {
          return false
        }
      }

      if (startDate || endDate) {
        const localDate = toBusinessDateKey(
          item.occurredAtUtc,
          businessTimeZone
        )
        if (startDate && localDate < startDate) {
          return false
        }
        if (endDate && localDate > endDate) {
          return false
        }
      }

      return true
    })

    const totalCount = filtered.length
    const totalPages = totalCount > 0 ? Math.ceil(totalCount / pageSize) : 0
    const safePage =
      totalPages === 0 ? 1 : Math.min(Math.max(1, page), totalPages)
    const startIndex = (safePage - 1) * pageSize
    const items = filtered.slice(startIndex, startIndex + pageSize)

    return {
      items,
      page: safePage,
      pageSize,
      totalCount,
      totalPages,
    }
  }, [
    actorFilter,
    businessTimeZone,
    data,
    endDate,
    entityType,
    hasInvalidDateRange,
    mockItems,
    page,
    pageSize,
    startDate,
  ])

  const handleClearFilters = () => {
    if (actorDebounceTimerRef.current !== null) {
      window.clearTimeout(actorDebounceTimerRef.current)
      actorDebounceTimerRef.current = null
    }
    setEntityType("")
    setStartDate("")
    setEndDate("")
    setActorFilter("")
    setDebouncedActor("")
    setPage(1)
    emitQuery({
      page: 1,
      entityType: "",
      startDate: "",
      endDate: "",
      actor: "",
    })
  }

  const columns: DataTableColumn<BusinessAuditLogItem>[] = [
    {
      id: "occurredAtUtc",
      header: "Date & Time",
      sortable: true,
      minWidth: "170px",
      cell: (row) => (
        <span
          title={`UTC: ${row.occurredAtUtc}`}
          className="whitespace-nowrap text-xs font-medium tabular-nums text-on-surface-variant"
        >
          {formatAuditTimestamp(row.occurredAtUtc, businessTimeZone)}
        </span>
      ),
    },
    {
      id: "actor",
      header: "Changed By",
      minWidth: "200px",
      cell: (row) => (
        <div className="flex items-center gap-2.5">
          <InitialsAvatar name={row.actorDisplayName || "System"} />
          <div className="min-w-0 space-y-1">
            <p className="break-words font-medium text-on-surface">{row.actorDisplayName || "System"}</p>
            {row.actorRole && <Badge variant="info" size="sm">{row.actorRole}</Badge>}
          </div>
        </div>
      ),
    },
    {
      id: "action",
      header: "Activity",
      sortable: true,
      width: "130px",
      cell: (row) => (
        <Badge variant={ACTION_BADGE_MAP[row.action] ?? "default"} size="sm" dot>
          {row.action}
        </Badge>
      ),
    },
    {
      id: "entityType",
      header: "Section",
      sortable: true,
      minWidth: "190px",
      cell: (row) => (
        <span className="font-medium text-on-surface">
          {formatEntityLabel(row.entityType)}
        </span>
      ),
    },
    {
      id: "summary",
      header: "What Changed",
      minWidth: "280px",
      cell: (row) => (
        <p className="text-sm leading-relaxed text-on-surface">
          {formatAuditSummary(row.summary)}
        </p>
      ),
    },
  ]

  const currentPage = filteredMockData.page
  const totalCount = filteredMockData.totalCount
  const totalPages = filteredMockData.totalPages
  const startItem =
    totalCount === 0 ? 0 : (currentPage - 1) * filteredMockData.pageSize + 1
  const endItem =
    totalCount === 0
      ? 0
      : Math.min(currentPage * filteredMockData.pageSize, totalCount)

  return (
    <Card variant="outlined" padding="lg">
      <div className="space-y-5">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-base font-semibold text-on-surface">
                Activity History (Times shown in {businessTimeZone})
              </h2>
              <Badge variant="default" size="sm">
                View only
              </Badge>
            </div>
            <p className="mt-1 text-sm text-on-surface-variant">
              A record of who changed your business profile, booking rules,
              operating hours, team access, appointments, and payments.
            </p>
          </div>

          {hasActiveFilters && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleClearFilters}
            >
              Clear Filters
            </Button>
          )}
        </div>

        <Divider />

        {/* Filter Bar */}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <Select
            name="auditEntityType"
            label="Category"
            placeholder="All categories"
            options={ENTITY_TYPE_OPTIONS}
            value={entityType}
            disabled={loading}
            onChange={(event) => {
              const nextValue = event.target.value
              setEntityType(nextValue)
              setPage(1)
              emitQuery({ page: 1, entityType: nextValue })
            }}
          />

          <Input
            name="auditStartDate"
            type="date"
            label="From Date"
            value={startDate}
            disabled={loading}
            onChange={(event) => {
              const nextValue = event.target.value
              setStartDate(nextValue)
              setPage(1)
              if (!endDate || !nextValue || nextValue <= endDate) {
                emitQuery({ page: 1, startDate: nextValue })
              }
            }}
          />

          <Input
            name="auditEndDate"
            type="date"
            label="To Date"
            value={endDate}
            error={
              hasInvalidDateRange
                ? "End date must be on or after start date."
                : undefined
            }
            disabled={loading}
            onChange={(event) => {
              const nextValue = event.target.value
              setEndDate(nextValue)
              setPage(1)
              if (!startDate || !nextValue || startDate <= nextValue) {
                emitQuery({ page: 1, endDate: nextValue })
              }
            }}
          />

          <Input
            name="auditActor"
            type="search"
            label="Changed By"
            placeholder="Search person name..."
            value={actorFilter}
            leadingIcon={
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                search
              </span>
            }
            onChange={(event) => {
              const nextValue = event.target.value
              setActorFilter(nextValue)
              if (actorDebounceTimerRef.current !== null) {
                window.clearTimeout(actorDebounceTimerRef.current)
              }
              actorDebounceTimerRef.current = window.setTimeout(() => {
                actorDebounceTimerRef.current = null
                const trimmed = nextValue.trim()
                setDebouncedActor(trimmed)
                setPage(1)
                emitQuery({ page: 1, actor: trimmed })
              }, 300)
            }}
          />
        </div>

        {errorMessage ? (
          <Alert
            variant="error"
            title="Unable to load activity history"
            description={errorMessage}
            actionLabel={onRetry ? "Retry" : undefined}
            onAction={onRetry}
          />
        ) : (
          <>
            <DataTable
              columns={columns}
              data={filteredMockData.items}
              getRowKey={(row) => row.id}
              loading={loading}
              loadingRows={6}
              manualSorting
              sortState={{ columnId: sortBy, direction: sortDirection }}
              onSortChange={handleSortChange}
              ariaLabel="Business activity history"
              emptyState={
                <EmptyState
                  iconName={hasActiveFilters ? "filter_alt_off" : "history"}
                  title={
                    hasActiveFilters
                      ? "No matching activity found"
                      : "No activity recorded yet"
                  }
                  description={
                    hasActiveFilters
                      ? "Try adjusting the category, date range, or person filter."
                      : "Changes to your business settings, hours, team access, bookings, and payments will appear here."
                  }
                  actionLabel={hasActiveFilters ? "Clear Filters" : undefined}
                  onAction={hasActiveFilters ? handleClearFilters : undefined}
                />
              }
            />

            <div className="flex flex-col gap-3 border-t border-outline-variant pt-4 sm:flex-row sm:items-center sm:justify-between">
              <p className="text-sm tabular-nums text-on-surface-variant">
                {totalCount === 0
                  ? "Showing 0 changes · Page 0 of 0"
                  : `Showing ${startItem}–${endItem} of ${totalCount} changes · Page ${currentPage} of ${totalPages}`}
              </p>

              <Pagination
                currentPage={currentPage}
                totalPages={totalPages}
                totalCount={totalCount}
                pageSize={filteredMockData.pageSize}
                pageSizeOptions={[10, 20, 50]}
                showPageSizeSelector
                disabled={loading || totalCount === 0}
                onPageChange={(nextPage) => {
                  setPage(nextPage)
                  emitQuery({ page: nextPage })
                }}
                onPageSizeChange={(nextSize) => {
                  setPageSize(nextSize)
                  setPage(1)
                  emitQuery({ page: 1, pageSize: nextSize })
                }}
                ariaLabel="Activity history pagination"
                itemLabel="changes"
              />
            </div>
          </>
        )}
      </div>
    </Card>
  )
}

export default AuditLogsTab

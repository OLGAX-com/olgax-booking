import { useMemo, useState } from "react"
import Alert from "../../../components/ui/Alert"
import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import DataTable from "../../../components/ui/DataTable"
import type { DataTableColumn } from "../../../components/ui/DataTable"
import Divider from "../../../components/ui/Divider"
import EmptyState from "../../../components/ui/EmptyState"
import Input from "../../../components/ui/Input"
import Pagination from "../../../components/ui/Pagination"
import Select from "../../../components/ui/Select"
import { mockAuditLogItems } from "../mockSettingsData"
import type {
  AuditLogAction,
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

const ENTITY_TYPE_OPTIONS = [
  { label: "Business", value: "Business" },
  { label: "BusinessSetting", value: "BusinessSetting" },
  { label: "BusinessOperatingHours", value: "BusinessOperatingHours" },
  { label: "BusinessHoliday", value: "BusinessHoliday" },
  { label: "BusinessMembership", value: "BusinessMembership" },
  { label: "Appointment", value: "Appointment" },
  { label: "Payment", value: "Payment" },
  { label: "Refund", value: "Refund" },
  { label: "Service", value: "Service" },
  { label: "StaffMember", value: "StaffMember" },
]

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
  mockItems = mockAuditLogItems,
  loading = false,
  errorMessage = null,
  onRetry,
  onQueryChange,
}: AuditLogsTabProps) {
  const [entityType, setEntityType] = useState("")
  const [startDate, setStartDate] = useState("")
  const [endDate, setEndDate] = useState("")
  const [actorFilter, setActorFilter] = useState("")
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE)

  const hasInvalidDateRange = Boolean(
    startDate && endDate && startDate > endDate
  )

  const emitQuery = (next: {
    page?: number
    pageSize?: number
    entityType?: string
    startDate?: string
    endDate?: string
    actor?: string
  }) => {
    const resolved = {
      page: next.page ?? page,
      pageSize: next.pageSize ?? pageSize,
      entityType: next.entityType ?? entityType,
      startDate: next.startDate ?? startDate,
      endDate: next.endDate ?? endDate,
      actor: next.actor ?? actorFilter,
    }
    onQueryChange?.(resolved)
  }

  const hasActiveFilters = Boolean(
    entityType || startDate || endDate || actorFilter.trim()
  )

  const filteredMockData = useMemo<AuditLogsResponse>(() => {
    if (data) {
      return data
    }

    if (hasInvalidDateRange) {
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
    setEntityType("")
    setStartDate("")
    setEndDate("")
    setActorFilter("")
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
      id: "timestamp",
      header: "Timestamp",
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
      header: "Actor",
      minWidth: "160px",
      cell: (row) => (
        <div className="min-w-0">
          <p className="truncate font-medium text-on-surface">
            {row.actorDisplayName}
          </p>
          {row.actorRole && (
            <p className="text-xs text-on-surface-variant">{row.actorRole}</p>
          )}
        </div>
      ),
    },
    {
      id: "action",
      header: "Action",
      width: "130px",
      cell: (row) => (
        <Badge variant={ACTION_BADGE_MAP[row.action] ?? "default"} size="sm" dot>
          {row.action}
        </Badge>
      ),
    },
    {
      id: "entity",
      header: "Entity",
      minWidth: "175px",
      cell: (row) => (
        <div className="min-w-0">
          <p className="font-medium text-on-surface">{row.entityType}</p>
          {row.entityId && (
            <p className="truncate font-mono text-xs text-on-surface-variant">
              {row.entityId}
            </p>
          )}
        </div>
      ),
    },
    {
      id: "summary",
      header: "Summary",
      minWidth: "280px",
      cell: (row) => (
        <p className="text-sm leading-relaxed text-on-surface">{row.summary}</p>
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
                Read-Only Event Stream (Timestamps in {businessTimeZone})
              </h2>
              <Badge variant="default" size="sm">
                Read-only
              </Badge>
            </div>
            <p className="mt-1 text-sm text-on-surface-variant">
              Security- and administration-sensitive events across workspace
              settings, memberships, bookings, and refunds.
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
            label="Entity Type"
            placeholder="All entities"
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
            label="Start Date"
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
            label="End Date"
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
            label="Actor"
            placeholder="Search actor name..."
            value={actorFilter}
            disabled={loading}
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
              setPage(1)
              emitQuery({ page: 1, actor: nextValue })
            }}
          />
        </div>

        {errorMessage ? (
          <Alert
            variant="error"
            title="Unable to load audit logs"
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
              ariaLabel="Business audit log events"
              emptyState={
                <EmptyState
                  iconName={hasActiveFilters ? "filter_alt_off" : "history"}
                  title={
                    hasActiveFilters
                      ? "No matching audit events"
                      : "No audit events recorded yet"
                  }
                  description={
                    hasActiveFilters
                      ? "Try adjusting your entity type, date range, or actor filter."
                      : "Changes to business settings, roles, bookings, and refunds will appear here."
                  }
                  actionLabel={hasActiveFilters ? "Clear Filters" : undefined}
                  onAction={hasActiveFilters ? handleClearFilters : undefined}
                />
              }
            />

            <div className="flex flex-col gap-3 border-t border-outline-variant pt-4 sm:flex-row sm:items-center sm:justify-between">
              <p className="text-sm tabular-nums text-on-surface-variant">
                {totalCount === 0
                  ? "Showing 0 audit events · Page 0 of 0"
                  : `Showing ${startItem}–${endItem} of ${totalCount} audit events · Page ${currentPage} of ${totalPages}`}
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
                ariaLabel="Audit logs pagination"
                itemLabel="audit events"
              />
            </div>
          </>
        )}
      </div>
    </Card>
  )
}

export default AuditLogsTab

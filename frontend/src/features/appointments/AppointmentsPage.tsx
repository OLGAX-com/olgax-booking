import InitialsAvatar from "../../components/ui/InitialsAvatar"
import { useCallback, useEffect, useMemo, useState } from "react"
import { useLocation, useNavigate, useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import AppointmentCard from "../../components/ui/AppointmentCard"
import AppointmentStatus from "../../components/ui/AppointmentStatus"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import ConfirmationDialog from "../../components/ui/ConfirmationDialog"
import DataTable, {
  type DataTableColumn,
  type DataTableSortState,
} from "../../components/ui/DataTable"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Pagination from "../../components/ui/Pagination"
import Select from "../../components/ui/Select"
import Toast from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import {
  formatMoney,
  formatTimestampDate,
  formatTimestampTime,
} from "../../lib/format"
import type { PagedResponse } from "../../types/api"
import { listStaff, type StaffMemberItem } from "../staff/staffApi"
import {
  cancelAppointment,
  completeAppointment,
  confirmAppointment,
  formatBookingSourceLabel,
  listAppointments,
  markAppointmentNoShow,
  toUiAppointmentStatus,
  type AppointmentApiStatus,
  type AppointmentListItem,
  type AppointmentSortField,
  type InternalBookingConfirmation,
} from "./appointmentsApi"
import CreateAppointmentModal from "./CreateAppointmentModal"

type StatusFilter = "all" | AppointmentApiStatus
type ViewMode = "table" | "cards"
type SortOptionValue =
  | "startsAtUtc:asc"
  | "startsAtUtc:desc"
  | "createdAtUtc:desc"
  | "createdAtUtc:asc"

const STATUS_OPTIONS = [
  { label: "All Statuses", value: "all" },
  { label: "Pending", value: "pending" },
  { label: "Confirmed", value: "confirmed" },
  { label: "Completed", value: "completed" },
  { label: "Cancelled", value: "cancelled" },
  { label: "No-show", value: "noShow" },
]

const SORT_OPTIONS = [
  { label: "Appointment Time (Earliest)", value: "startsAtUtc:asc" },
  { label: "Appointment Time (Latest)", value: "startsAtUtc:desc" },
  { label: "Booked Date (Newest)", value: "createdAtUtc:desc" },
  { label: "Booked Date (Oldest)", value: "createdAtUtc:asc" },
]

function parseSortOption(value: SortOptionValue): {
  sortBy: AppointmentSortField
  sortDirection: "asc" | "desc"
} {
  const [sortBy, sortDirection] = value.split(":") as [
    AppointmentSortField,
    "asc" | "desc",
  ]
  return { sortBy, sortDirection }
}

/**
 * Route-connected Appointments Management page for `/b/:businessId/appointments` (`M2-F05` / `OLGAXBOOK-39`).
 */
function AppointmentsPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const navigate = useNavigate()
  const { workspaces, activeWorkspace } = useWorkspace()

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace
  const isOwnerOrAdmin =
    currentWorkspace?.role === "owner" || currentWorkspace?.role === "admin"

  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("all")
  const [startDate, setStartDate] = useState("")
  const [endDate, setEndDate] = useState("")
  const [staffMemberId, setStaffMemberId] = useState("")
  const [searchInput, setSearchInput] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [sortBy, setSortBy] = useState<AppointmentSortField>("startsAtUtc")
  const [sortDirection, setSortDirection] = useState<"asc" | "desc">("asc")
  const [viewMode, setViewMode] = useState<ViewMode>("table")
  const [reloadNonce, setReloadNonce] = useState(0)
  const location = useLocation()
  const requestedCreation = location.state?.createAppointment === true
  const [isCreateModalOpen, setIsCreateModalOpen] = useState(requestedCreation)

  // Consume the dashboard shortcut once so reload and Back return to the list.
  useEffect(() => {
    if (requestedCreation) {
      navigate(location.pathname + location.search + location.hash, { replace: true, state: null })
    }
  }, [requestedCreation, navigate, location.pathname, location.search, location.hash])

  const [createdBanner, setCreatedBanner] = useState<{
    appointmentId: string
    customerName: string
  } | null>(null)
  const [cardLifecycleAction, setCardLifecycleAction] = useState<{
    appointmentId: string
    action: "complete" | "no-show" | "cancel"
  } | null>(null)
  const [cardCancellationReason, setCardCancellationReason] = useState("")
  const [isUpdatingStatus, setIsUpdatingStatus] = useState(false)
  const [statusError, setStatusError] = useState<string | null>(null)
  const [toastState, setToastState] = useState<{
    title: string
    message: string
  } | null>(null)

  const [appointmentsPage, setAppointmentsPage] =
    useState<PagedResponse<AppointmentListItem> | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [staffOptions, setStaffOptions] = useState<StaffMemberItem[]>([])

  // Debounce free-text search to avoid excessive API queries while typing.
  useEffect(() => {
    const timer = window.setTimeout(() => {
      const trimmed = searchInput.trim()
      setDebouncedSearch((current) => {
        if (current !== trimmed) {
          setPage(1)
        }
        return trimmed
      })
    }, 300)

    return () => {
      window.clearTimeout(timer)
    }
  }, [searchInput])

  // Load business staff list for Owner/Admin staff filter dropdown.
  useEffect(() => {
    if (!businessId || !isOwnerOrAdmin) {
      return
    }

    const controller = new AbortController()

    listStaff(
      businessId,
      {
        page: 1,
        pageSize: 100,
        sortBy: "fullName",
        sortDirection: "asc",
      },
      controller.signal
    )
      .then((response) => {
        if (!controller.signal.aborted) {
          setStaffOptions(response.items)
        }
      })
      .catch(() => {
        // Non-blocking: appointments table remains usable without the staff dropdown.
      })

    return () => {
      controller.abort()
    }
  }, [businessId, isOwnerOrAdmin])

  const dateRangeError =
    startDate && endDate && startDate > endDate
      ? "Start date must be on or before end date."
      : null

  const requestKey =
    businessId && !dateRangeError
      ? `${businessId}:${page}:${pageSize}:${statusFilter}:${startDate}:${endDate}:${staffMemberId}:${debouncedSearch}:${sortBy}:${sortDirection}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey || !businessId || dateRangeError) {
      return
    }

    const controller = new AbortController()

    listAppointments(
      businessId,
      {
        page,
        pageSize,
        sortBy,
        sortDirection,
        status: statusFilter === "all" ? undefined : statusFilter,
        startDate: startDate || undefined,
        endDate: endDate || undefined,
        staffMemberId:
          isOwnerOrAdmin && staffMemberId ? staffMemberId : undefined,
        search: debouncedSearch || undefined,
      },
      controller.signal
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setAppointmentsPage(response)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        setLoadError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to load appointments. Please try again."
        )
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    businessId,
    dateRangeError,
    debouncedSearch,
    endDate,
    isOwnerOrAdmin,
    page,
    pageSize,
    requestKey,
    sortBy,
    sortDirection,
    staffMemberId,
    startDate,
    statusFilter,
  ])

  const loading = Boolean(requestKey) && loadedKey !== requestKey
  const items = appointmentsPage?.items ?? []
  const totalCount = appointmentsPage?.totalCount ?? 0
  const totalPages = appointmentsPage?.totalPages ?? 0

  const hasActiveFilters = Boolean(
    statusFilter !== "all" ||
      startDate ||
      endDate ||
      (isOwnerOrAdmin && staffMemberId) ||
      searchInput.trim()
  )

  const handleClearFilters = useCallback(() => {
    setStatusFilter("all")
    setStartDate("")
    setEndDate("")
    setStaffMemberId("")
    setSearchInput("")
    setDebouncedSearch("")
    setPage(1)
  }, [])

  const handleAppointmentCreated = useCallback(
    (confirmation: InternalBookingConfirmation) => {
      setIsCreateModalOpen(false)
      setCreatedBanner({
        appointmentId: confirmation.appointmentId,
        customerName: confirmation.customer.fullName,
      })
      setPage(1)
      setReloadNonce((n) => n + 1)
    },
    []
  )

  const handleCardConfirm = useCallback(
    async (appointmentId: string) => {
      if (!businessId) {
        return
      }
      setStatusError(null)
      setIsUpdatingStatus(true)
      try {
        await confirmAppointment(businessId, appointmentId)
        setToastState({
          title: "Appointment confirmed",
          message: "Appointment status updated to Confirmed.",
        })
        setReloadNonce((n) => n + 1)
      } catch (error: unknown) {
        setStatusError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to confirm appointment."
        )
      } finally {
        setIsUpdatingStatus(false)
      }
    },
    [businessId]
  )

  const handleConfirmCardAction = useCallback(async () => {
    if (!businessId || !cardLifecycleAction) {
      return
    }
    setStatusError(null)
    setIsUpdatingStatus(true)
    try {
      if (cardLifecycleAction.action === "complete") {
        await completeAppointment(businessId, cardLifecycleAction.appointmentId)
        setToastState({
          title: "Appointment completed",
          message: "Appointment status updated to Completed.",
        })
      } else if (cardLifecycleAction.action === "no-show") {
        await markAppointmentNoShow(
          businessId,
          cardLifecycleAction.appointmentId
        )
        setToastState({
          title: "Marked as no-show",
          message: "Appointment status updated to No-show.",
        })
      } else {
        await cancelAppointment(
          businessId,
          cardLifecycleAction.appointmentId,
          { cancellationReason: cardCancellationReason.trim() || null }
        )
        setToastState({
          title: "Appointment cancelled",
          message: "The appointment was cancelled and its time slot has been released.",
        })
      }
      setCardLifecycleAction(null)
      setCardCancellationReason("")
      setReloadNonce((n) => n + 1)
    } catch (error: unknown) {
      setCardLifecycleAction(null)
      setCardCancellationReason("")
      setStatusError(
        isApiError(error)
          ? error.detail || error.message
          : "Unable to update appointment status."
      )
    } finally {
      setIsUpdatingStatus(false)
    }
  }, [businessId, cardLifecycleAction, cardCancellationReason])

  const handleOpenPublicBooking = useCallback(() => {
    if (!businessId) {
      return
    }
    window.open(
      `/book/${encodeURIComponent(businessId)}`,
      "_blank",
      "noopener,noreferrer"
    )
  }, [businessId])

  const handleViewAppointment = useCallback(
    (appointmentId: string) => {
      if (!businessId) {
        return
      }
      navigate(
        `/b/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}`
      )
    },
    [businessId, navigate]
  )

  const handleSortChange = useCallback(
    (nextSort: DataTableSortState | null) => {
      if (!nextSort) {
        setSortBy("startsAtUtc")
        setSortDirection("asc")
        setPage(1)
        return
      }

      if (
        nextSort.columnId === "startsAtUtc" ||
        nextSort.columnId === "createdAtUtc"
      ) {
        setSortBy(nextSort.columnId)
        setSortDirection(nextSort.direction)
        setPage(1)
      }
    },
    []
  )

  const staffSelectOptions = useMemo(
    () => [
      ...staffOptions.map((member) => ({
        label: member.isActive
          ? member.fullName
          : `${member.fullName} (Inactive)`,
        value: member.id,
      })),
    ],
    [staffOptions]
  )

  const chips = [
    { key: "Search", value: searchInput.trim(), clear: () => { setSearchInput(""); setDebouncedSearch("") } },
    { key: "Status", value: statusFilter !== "all" && STATUS_OPTIONS.find(option => option.value === statusFilter)?.label, clear: () => setStatusFilter("all") },
    { key: "From", value: startDate, clear: () => setStartDate("") },
    { key: "To", value: endDate, clear: () => setEndDate("") },
    { key: "Staff", value: isOwnerOrAdmin && staffMemberId && (staffSelectOptions.find(option => option.value === staffMemberId)?.label ?? "Selected"), clear: () => setStaffMemberId("") },
  ].filter(chip => chip.value)

  const sortSelectValue: SortOptionValue = `${sortBy}:${sortDirection}`

  const columns = useMemo<DataTableColumn<AppointmentListItem>[]>(
    () => [
      {
        id: "startsAtUtc",
        header: "Date & Time",
        sortable: true,
        minWidth: "180px",
        cell: (row) => {
          const dateLabel = formatTimestampDate(row.startsAtUtc, {
            timeZone: row.businessTimeZoneId,
          })
          const startLabel = formatTimestampTime(row.startsAtUtc, {
            timeZone: row.businessTimeZoneId,
          })
          const endLabel = formatTimestampTime(row.endsAtUtc, {
            timeZone: row.businessTimeZoneId,
          })

          return (
            <div className="space-y-0.5">
              <p className="font-medium text-on-surface">{dateLabel}</p>
              <p className="text-xs text-on-surface-variant">
                {startLabel} – {endLabel} ({row.businessTimeZoneId})
              </p>
            </div>
          )
        },
      },
      {
        id: "customer",
        header: "Customer",
        minWidth: "180px",
        cell: (row) => (
          <div className="flex items-center gap-2.5">
            <InitialsAvatar name={row.customer.fullName} />
            <div className="max-w-48 break-words">
              <p className="font-medium text-on-surface">{row.customer.fullName}</p>
              <p className="text-xs text-on-surface-variant">{row.customer.email ?? row.customer.phone}</p>
            </div>
          </div>
        ),
      },
      {
        id: "services",
        header: "Services & Staff",
        minWidth: "240px",
        cell: (row) => {
          const ordered = [...row.services].sort(
            (a, b) => a.sequenceOrder - b.sequenceOrder
          )

          return (
            <ul className="space-y-1">
              {ordered.map((segment) => (
                <li
                  key={`${row.id}:${segment.sequenceOrder}`}
                  className="text-xs text-on-surface"
                >
                  <span className="font-medium">{segment.serviceName}</span>{" "}
                  <span className="text-on-surface-variant">
                    ({segment.durationMinutes} min · {segment.staffName})
                  </span>
                </li>
              ))}
            </ul>
          )
        },
      },
      {
        id: "status",
        header: "Status",
        minWidth: "130px",
        cell: (row) => (
          <AppointmentStatus
            status={toUiAppointmentStatus(row.status)}
            size="sm"
          />
        ),
      },
      {
        id: "totalAmount",
        header: "Total",
        align: "right",
        minWidth: "140px",
        cell: (row) => (
          <div className="flex flex-col items-end gap-1">
            <span className="font-semibold text-on-surface">
              {formatMoney(row.totalAmount)}
            </span>
            <Badge variant="default" size="sm">
              {formatBookingSourceLabel(row.bookingSource)}
            </Badge>
          </div>
        ),
      },
      {
        id: "createdAtUtc",
        header: "Booked On",
        sortable: true,
        minWidth: "150px",
        cell: (row) => (
          <div className="space-y-0.5 text-xs text-on-surface-variant">
            <p>
              {formatTimestampDate(row.createdAtUtc, {
                timeZone: row.businessTimeZoneId,
              })}
            </p>
            <p>
              {formatTimestampTime(row.createdAtUtc, {
                timeZone: row.businessTimeZoneId,
              })}
            </p>
          </div>
        ),
      },
    ],
    []
  )

  return (
    <PageContainer className="space-y-6 py-6">
      <PageHeader
        title="Appointments"
        description={
          isOwnerOrAdmin
            ? "Review, filter, and track scheduled appointments across your business."
            : "View your assigned appointments and daily schedule."
        }
        actions={
          <>
            <Button
              type="button"
              variant="primary"
              size="sm"
              icon={<span aria-hidden="true">+</span>}
              onClick={() => setIsCreateModalOpen(true)}
            >
              New Appointment
            </Button>
            <Button
              type="button"
              variant="outline"
              size="sm"
              disabled={loading}
              onClick={() => setReloadNonce((n) => n + 1)}
            >
              Refresh
            </Button>
            <Button
              type="button"
              variant="secondary"
              size="sm"
              onClick={handleOpenPublicBooking}
            >
              Open Public Booking
            </Button>
          </>
        }
      />

      {createdBanner && (
        <Alert
          variant="success"
          title="Appointment created"
          description={`Internal booking created for ${createdBanner.customerName}.`}
          actionLabel="View Appointment"
          onAction={() => handleViewAppointment(createdBanner.appointmentId)}
          dismissible
          onDismiss={() => setCreatedBanner(null)}
        />
      )}

      {/* Filter, Search, Sort & View Controls */}
      <Card variant="outlined" padding="md" className="space-y-4 border-slate-200 shadow-xs">
        <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-200 pb-3">
          <h2 className="flex items-center gap-2 font-semibold">
            {hasActiveFilters ? "Filtered appointments" : "All appointments"}
            {!loading && !loadError && <Badge variant="info">{totalCount}</Badge>}
          </h2>
          {hasActiveFilters && (
            <div className="flex min-w-0 flex-wrap gap-2">
              {chips.map(chip => (
                <button key={chip.key} type="button" aria-label={`Remove ${chip.key} filter`}
                  onClick={() => { chip.clear(); setPage(1) }}
                  className="flex max-w-full items-center gap-2 rounded-full border border-primary-border bg-primary-soft px-3 py-1.5 text-xs font-medium text-primary hover:border-primary focus-visible:ring-2">
                  <span className="truncate">{chip.key}: {chip.value}</span><span aria-hidden="true">×</span>
                </button>
              ))}
            </div>
          )}
        </div>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-6">
          <div className="sm:col-span-2">
            <Input
              label="Search"
              name="appointmentsSearch"
              leadingIcon={<span className="material-symbols-outlined text-lg">search</span>}
              type="search"
              placeholder="Customer name, email, phone, or service..."
              value={searchInput}
              onChange={(event) => setSearchInput(event.target.value)}
            />
          </div>

          <Select
            label="Status"
            name="statusFilter"
            placeholder="All Statuses"
            options={STATUS_OPTIONS.slice(1)}
            value={statusFilter === "all" ? "" : statusFilter}
            onChange={(event) => {
              setStatusFilter((event.target.value || "all") as StatusFilter)
              setPage(1)
            }}
          />

          <Input
            label="From Date"
            name="startDateFilter"
            type="date"
            value={startDate}
            error={dateRangeError ?? undefined}
            onChange={(event) => {
              setStartDate(event.target.value)
              setPage(1)
            }}
          />

          <Input
            label="To Date"
            name="endDateFilter"
            type="date"
            value={endDate}
            onChange={(event) => {
              setEndDate(event.target.value)
              setPage(1)
            }}
          />

          {isOwnerOrAdmin ? (
            <Select
              label="Staff Member"
              name="staffFilter"
              placeholder="All Staff Members"
              options={staffSelectOptions}
              value={staffMemberId}
              onChange={(event) => {
                setStaffMemberId(event.target.value)
                setPage(1)
              }}
            />
          ) : (
            <Select
              label="Sort By"
              name="sortSelect"
              options={SORT_OPTIONS}
              value={sortSelectValue}
              onChange={(event) => {
                const parsed = parseSortOption(
                  event.target.value as SortOptionValue
                )
                setSortBy(parsed.sortBy)
                setSortDirection(parsed.sortDirection)
                setPage(1)
              }}
            />
          )}
        </div>

        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-3">
          <div className="flex flex-wrap items-center gap-3">
            {isOwnerOrAdmin && (
              <div className="w-64 max-w-full">
                <Select
                  label="Sort By"
                  name="sortSelectOwner"
                  options={SORT_OPTIONS}
                  value={sortSelectValue}
                  onChange={(event) => {
                    const parsed = parseSortOption(
                      event.target.value as SortOptionValue
                    )
                    setSortBy(parsed.sortBy)
                    setSortDirection(parsed.sortDirection)
                    setPage(1)
                  }}
                />
              </div>
            )}

            {hasActiveFilters && (
              <div className={isOwnerOrAdmin ? "self-end" : ""}>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={handleClearFilters}
                >
                  Clear Filters
                </Button>
              </div>
            )}
          </div>

          <div
            className="inline-flex rounded-control border border-outline-variant bg-surface p-0.5"
            role="group"
            aria-label="Appointment view mode"
          >
            <Button
              type="button"
              variant={viewMode === "table" ? "primary" : "outline"}
              size="sm"
              className="border-0"
              aria-pressed={viewMode === "table"}
              onClick={() => setViewMode("table")}
            >
              Table
            </Button>
            <Button
              type="button"
              variant={viewMode === "cards" ? "primary" : "outline"}
              size="sm"
              className="border-0"
              aria-pressed={viewMode === "cards"}
              onClick={() => setViewMode("cards")}
            >
              Cards
            </Button>
          </div>
        </div>
      </Card>

      {statusError && (
        <Alert
          variant="error"
          title="Could not update appointment"
          description={statusError}
          dismissible
          onDismiss={() => setStatusError(null)}
        />
      )}

      {loadError && (
        <Alert
          variant="error"
          title="Unable to load appointments"
          description={loadError}
          actionLabel="Retry"
          onAction={() => setReloadNonce((n) => n + 1)}
        />
      )}

      {/* Main Content: Table or Card Grid */}
      {!dateRangeError && (
        <>
          {viewMode === "table" ? (
            <DataTable
              columns={columns}
              data={items}
              getRowKey={(row) => row.id}
              loading={loading}
              loadingRows={5}
              ariaLabel="Appointments table"
              manualSorting
              sortState={{ columnId: sortBy, direction: sortDirection }}
              onSortChange={handleSortChange}
              onRowClick={(row) => handleViewAppointment(row.id)}
              emptyState={
                <EmptyState
                  title={
                    hasActiveFilters
                      ? "No appointments match your filters"
                      : "No appointments scheduled yet"
                  }
                  description={
                    hasActiveFilters
                      ? "Try adjusting or clearing your status, date range, staff, or search filters."
                      : "Create a walk-in or phone booking, or wait for guests to book online."
                  }
                  actionLabel={
                    hasActiveFilters ? "Clear Filters" : "New Appointment"
                  }
                  onAction={
                    hasActiveFilters
                      ? handleClearFilters
                      : () => setIsCreateModalOpen(true)
                  }
                />
              }
            />
          ) : loading ? (
            <LoadingState
              variant="skeleton"
              title="Loading appointments..."
              size="md"
            />
          ) : items.length === 0 ? (
            <Card variant="outlined" padding="lg">
              <EmptyState
                title={
                  hasActiveFilters
                    ? "No appointments match your filters"
                    : "No appointments scheduled yet"
                }
                description={
                  hasActiveFilters
                    ? "Try adjusting or clearing your status, date range, staff, or search filters."
                    : "Create a walk-in or phone booking, or wait for guests to book online."
                }
                actionLabel={
                  hasActiveFilters ? "Clear Filters" : "New Appointment"
                }
                onAction={
                  hasActiveFilters
                    ? handleClearFilters
                    : () => setIsCreateModalOpen(true)
                }
              />
            </Card>
          ) : (
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
              {items.map((item) => {
                const orderedServices = [...item.services].sort(
                  (a, b) => a.sequenceOrder - b.sequenceOrder
                )

                const normalizedStatus = item.status.toLowerCase()
                const isPending = normalizedStatus === "pending"
                const isActive = isPending || normalizedStatus === "confirmed"

                return (
                  <AppointmentCard
                    key={item.id}
                    id={item.id}
                    customerName={item.customer.fullName}
                    services={orderedServices.map((seg) => ({
                      name: seg.serviceName,
                      staffName: seg.staffName,
                    }))}
                    date={formatTimestampDate(item.startsAtUtc, {
                      timeZone: item.businessTimeZoneId,
                    })}
                    startTime={formatTimestampTime(item.startsAtUtc, {
                      timeZone: item.businessTimeZoneId,
                    })}
                    endTime={formatTimestampTime(item.endsAtUtc, {
                      timeZone: item.businessTimeZoneId,
                    })}
                    status={toUiAppointmentStatus(item.status)}
                    totalAmount={item.totalAmount.amount}
                    currency={item.totalAmount.currency}
                    notes={item.customerNotes ?? undefined}
                    onView={handleViewAppointment}
                    onConfirm={isPending ? handleCardConfirm : undefined}
                    onComplete={
                      isActive
                        ? (id) =>
                            setCardLifecycleAction({
                              appointmentId: id,
                              action: "complete",
                            })
                        : undefined
                    }
                    onMarkNoShow={
                      isActive
                        ? (id) =>
                            setCardLifecycleAction({
                              appointmentId: id,
                              action: "no-show",
                            })
                        : undefined
                    }
                    onCancel={
                      isActive
                        ? (id) => {
                            setCardCancellationReason("")
                            setCardLifecycleAction({
                              appointmentId: id,
                              action: "cancel",
                            })
                          }
                        : undefined
                    }
                  />
                )
              })}
            </div>
          )}

          {totalCount > 0 && (
            <Pagination
              currentPage={page}
              totalPages={totalPages}
              totalCount={totalCount}
              pageSize={pageSize}
              pageSizeOptions={[10, 20, 50]}
              showPageSizeSelector
              showResultsSummary
              itemLabel="appointments"
              disabled={loading}
              onPageChange={(nextPage) => setPage(nextPage)}
              onPageSizeChange={(nextSize) => {
                setPageSize(nextSize)
                setPage(1)
              }}
            />
          )}
        </>
      )}

      <CreateAppointmentModal
        isOpen={isCreateModalOpen}
        businessId={businessId}
        canBrowseCustomers={isOwnerOrAdmin}
        onClose={() => setIsCreateModalOpen(false)}
        onCreated={handleAppointmentCreated}
      />

      <ConfirmationDialog
        isOpen={cardLifecycleAction !== null}
        onClose={() => {
          if (!isUpdatingStatus) {
            setCardLifecycleAction(null)
            setCardCancellationReason("")
          }
        }}
        onConfirm={handleConfirmCardAction}
        title={
          cardLifecycleAction?.action === "complete"
            ? "Mark Appointment Completed?"
            : cardLifecycleAction?.action === "no-show"
              ? "Mark Appointment as No-Show?"
              : "Cancel Appointment?"
        }
        description={
          cardLifecycleAction?.action === "complete"
            ? "This marks the appointment as completed while keeping historical snapshots and payments intact."
            : cardLifecycleAction?.action === "no-show"
              ? "This marks the appointment as no-show and prevents further status transitions."
              : "Please review the appointment before cancelling."
        }
        cancelText={cardLifecycleAction?.action === "cancel" ? "Keep appointment" : "Cancel"}
        confirmText={
          cardLifecycleAction?.action === "complete"
            ? "Mark Completed"
            : cardLifecycleAction?.action === "no-show"
              ? "Mark No-Show"
              : "Cancel Appointment"
        }
        variant={
          cardLifecycleAction?.action === "no-show" ||
          cardLifecycleAction?.action === "cancel"
            ? "danger"
            : "default"
        }
        loading={isUpdatingStatus}
      >
        {cardLifecycleAction?.action === "cancel" && (
          <div className="mt-3 space-y-3 text-left">
            <div className="rounded-control border border-error/20 bg-error-soft p-3 text-sm text-error">
              <p className="mb-1 font-semibold">{items.find(item => item.id === cardLifecycleAction.appointmentId)?.customer.fullName}</p>
              Cancellation releases this slot immediately and cannot be undone. Payments stay on record and are not automatically refunded.
            </div>
            <label
              htmlFor="card-cancellation-reason"
              className="block text-sm font-medium text-on-surface"
            >
              Cancellation Reason{" "}
              <span className="font-normal text-on-surface-variant">
                (optional)
              </span>
            </label>
            <textarea
              id="card-cancellation-reason"
              rows={3}
              maxLength={1000}
              disabled={isUpdatingStatus}
              value={cardCancellationReason}
              onChange={(event) => setCardCancellationReason(event.target.value)}
              placeholder="Optional reason for cancellation (e.g., customer called to cancel)..."
              className="w-full rounded-control border border-outline-variant bg-surface px-3 py-2 text-sm text-on-surface placeholder:text-on-surface-variant focus:border-primary focus:ring-2 focus:ring-primary/20 focus:outline-none disabled:opacity-50"
            />
            <p className="text-right text-xs text-on-surface-variant tabular-nums">
              {cardCancellationReason.length}/1000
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

export default AppointmentsPage

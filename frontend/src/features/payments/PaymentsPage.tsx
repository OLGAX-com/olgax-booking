import PaymentMetrics from "./PaymentMetrics"
import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import { useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import DataTable, {
  type DataTableColumn,
  type DataTableSortState,
} from "../../components/ui/DataTable"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Pagination from "../../components/ui/Pagination"
import PaymentSummary from "../../components/ui/PaymentSummary"
import Select from "../../components/ui/Select"
import Toast from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import {
  DEFAULT_CURRENCY,
  DEFAULT_TIMEZONE,
  formatDateTime,
  formatMoney,
} from "../../lib/format"
import RecordPaymentModal from "./RecordPaymentModal"
import RefundPaymentModal from "./RefundPaymentModal"
import {
  calculateRemainingRefundableAmount,
  formatPaymentMethodLabel,
  formatPaymentTypeLabel,
  formatShortReference,
  getAppointmentPaymentSummary,
  getRefundStatusBadgeMeta,
  getTransactionStatusBadgeMeta,
  listPayments,
  toUiPaymentSummaryStatus,
  type AppointmentPaymentSummary,
  type PaymentItem,
  type PaymentMethod,
  type PaymentSortField,
  type PaymentTransactionStatus,
  type PaymentType,
  type RefundRecordResponse,
} from "./paymentsApi"

type StatusFilter = "all" | PaymentTransactionStatus
type TypeFilter = "all" | PaymentType
type MethodFilter = "all" | PaymentMethod
type SortOptionValue =
  | "createdAtUtc:desc"
  | "createdAtUtc:asc"
  | "paidAtUtc:desc"
  | "paidAtUtc:asc"
  | "amount:desc"
  | "amount:asc"

const STATUS_FILTER_OPTIONS = [
  { label: "Succeeded", value: "succeeded" },
  { label: "Pending", value: "pending" },
  { label: "Failed", value: "failed" },
  { label: "Cancelled", value: "cancelled" },
]

const TYPE_FILTER_OPTIONS = [
  { label: "Full Payment", value: "full" },
  { label: "Deposit", value: "deposit" },
  { label: "Balance", value: "balance" },
]

const METHOD_FILTER_OPTIONS = [
  { label: "Cash", value: "cash" },
  { label: "Card Terminal", value: "cardTerminal" },
  { label: "Bank Transfer", value: "bankTransfer" },
  { label: "Online Gateway", value: "onlineGateway" },
]

const SORT_OPTIONS = [
  { label: "Newest First", value: "createdAtUtc:desc" },
  { label: "Oldest First", value: "createdAtUtc:asc" },
  { label: "Paid Date (Newest)", value: "paidAtUtc:desc" },
  { label: "Paid Date (Oldest)", value: "paidAtUtc:asc" },
  { label: "Amount (High to Low)", value: "amount:desc" },
  { label: "Amount (Low to High)", value: "amount:asc" },
]

function parseSortOption(value: SortOptionValue): {
  sortBy: PaymentSortField
  sortDirection: "asc" | "desc"
} {
  const [sortBy, sortDirection] = value.split(":") as [
    PaymentSortField,
    "asc" | "desc",
  ]
  return { sortBy, sortDirection }
}

/**
 * Workspace Payments List & Manual Payment Recording page (`/b/:businessId/payments`, `M4-F04` / `OLGAXBOOK-61`).
 */
function PaymentsPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const { workspaces, activeWorkspace, isLoading: workspaceLoading } =
    useWorkspace()

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace

  const workspaceCurrency = currentWorkspace?.currency || DEFAULT_CURRENCY
  const workspaceTimeZone = currentWorkspace?.timeZone || DEFAULT_TIMEZONE
  const isStaffRole = currentWorkspace?.role === "staff"
  const canRecordPayments =
    currentWorkspace?.role === "owner" || currentWorkspace?.role === "admin"
  const canRefundPayments = canRecordPayments

  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [searchInput, setSearchInput] = useState("")
  const [debouncedSearch, setDebouncedSearch] = useState("")
  const [startDate, setStartDate] = useState("")
  const [endDate, setEndDate] = useState("")
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("all")
  const [typeFilter, setTypeFilter] = useState<TypeFilter>("all")
  const [methodFilter, setMethodFilter] = useState<MethodFilter>("all")
  const [appointmentFilterId, setAppointmentFilterId] = useState<string | null>(
    null,
  )
  const [sortOption, setSortOption] =
    useState<SortOptionValue>("createdAtUtc:desc")
  const [reloadNonce, setReloadNonce] = useState(0)
  const searchDebounceTimerRef = useRef<number | null>(null)

  useEffect(() => {
    return () => {
      if (searchDebounceTimerRef.current !== null) {
        window.clearTimeout(searchDebounceTimerRef.current)
      }
    }
  }, [])

  const [items, setItems] = useState<PaymentItem[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(0)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [selectedAppointmentId, setSelectedAppointmentId] = useState<
    string | null
  >(null)
  const [selectedSummary, setSelectedSummary] =
    useState<AppointmentPaymentSummary | null>(null)
  const [loadedSummaryKey, setLoadedSummaryKey] = useState<string | null>(null)
  const [summaryError, setSummaryError] = useState<string | null>(null)

  const [isModalOpen, setIsModalOpen] = useState(false)
  const [modalInitialAppointmentId, setModalInitialAppointmentId] = useState<
    string | null
  >(null)
  const [refundTargetPayment, setRefundTargetPayment] =
    useState<PaymentItem | null>(null)
  const [toastState, setToastState] = useState<{
    title: string
    message: string
  } | null>(null)

  const { sortBy, sortDirection } = parseSortOption(sortOption)
  const dateRangeError =
    startDate && endDate && startDate > endDate
      ? "End date must be on or after start date."
      : null

  const requestKey =
    businessId && canRecordPayments && !dateRangeError
      ? `${businessId}:${page}:${pageSize}:${sortBy}:${sortDirection}:${statusFilter}:${typeFilter}:${methodFilter}:${appointmentFilterId ?? ""}:${debouncedSearch}:${startDate}:${endDate}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    listPayments(
      businessId,
      {
        page,
        pageSize,
        sortBy,
        sortDirection,
        paymentStatus: statusFilter === "all" ? undefined : statusFilter,
        paymentType: typeFilter === "all" ? undefined : typeFilter,
        paymentMethod: methodFilter === "all" ? undefined : methodFilter,
        appointmentId: appointmentFilterId ?? undefined,
        search: debouncedSearch || undefined,
        startDate: startDate || undefined,
        endDate: endDate || undefined,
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

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to load payment transactions."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    appointmentFilterId,
    businessId,
    debouncedSearch,
    endDate,
    methodFilter,
    page,
    pageSize,
    requestKey,
    sortBy,
    sortDirection,
    startDate,
    statusFilter,
    typeFilter,
  ])

  const effectiveSummaryAppointmentId =
    selectedAppointmentId &&
    (items.some((item) => item.appointmentId === selectedAppointmentId) ||
      appointmentFilterId === selectedAppointmentId)
      ? selectedAppointmentId
      : (items[0]?.appointmentId ?? null)

  const summaryRequestKey =
    businessId && canRecordPayments && effectiveSummaryAppointmentId
      ? `${businessId}:${effectiveSummaryAppointmentId}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!summaryRequestKey || !effectiveSummaryAppointmentId) {
      return
    }

    const controller = new AbortController()

    getAppointmentPaymentSummary(
      businessId,
      effectiveSummaryAppointmentId,
      controller.signal,
    )
      .then((summary) => {
        if (controller.signal.aborted) {
          return
        }

        setSelectedSummary(summary)
        setSummaryError(null)
        setLoadedSummaryKey(summaryRequestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to load appointment payment summary."
        setSummaryError(message)
        setLoadedSummaryKey(summaryRequestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, effectiveSummaryAppointmentId, summaryRequestKey])

  const loadingList = Boolean(requestKey) && loadedKey !== requestKey
  const loadingSummary =
    Boolean(summaryRequestKey) && loadedSummaryKey !== summaryRequestKey
  const activeSummary =
    summaryRequestKey && loadedSummaryKey === summaryRequestKey
      ? selectedSummary
      : null

  const hasActiveFilters =
    searchInput.trim().length > 0 ||
    debouncedSearch.length > 0 ||
    startDate.length > 0 ||
    endDate.length > 0 ||
    statusFilter !== "all" ||
    typeFilter !== "all" ||
    methodFilter !== "all" ||
    appointmentFilterId !== null

  const handleClearFilters = useCallback(() => {
    if (searchDebounceTimerRef.current !== null) {
      window.clearTimeout(searchDebounceTimerRef.current)
      searchDebounceTimerRef.current = null
    }
    setSearchInput("")
    setDebouncedSearch("")
    setStartDate("")
    setEndDate("")
    setStatusFilter("all")
    setTypeFilter("all")
    setMethodFilter("all")
    setAppointmentFilterId(null)
    setPage(1)
  }, [])

  const handleSortChange = useCallback((nextSort: DataTableSortState | null) => {
    if (!nextSort) {
      setSortOption("createdAtUtc:desc")
      setPage(1)
      return
    }

    if (
      nextSort.columnId === "createdAtUtc" ||
      nextSort.columnId === "paidAtUtc" ||
      nextSort.columnId === "amount"
    ) {
      setSortOption(`${nextSort.columnId}:${nextSort.direction}` as SortOptionValue)
      setPage(1)
    }
  }, [])

  const handleOpenRecordModal = useCallback(
    (prefillAppointmentId: string | null = null) => {
      setModalInitialAppointmentId(prefillAppointmentId)
      setIsModalOpen(true)
    },
    [],
  )

  const handlePaymentRecorded = useCallback((created: PaymentItem) => {
    setIsModalOpen(false)
    setModalInitialAppointmentId(null)
    setSelectedAppointmentId(created.appointmentId)
    setPage(1)
    setReloadNonce((prev) => prev + 1)
    setToastState({
      title: "Payment recorded",
      message: `Recorded ${formatPaymentTypeLabel(created.paymentType).toLowerCase()} of ${formatMoney(created.amount)} (${formatPaymentMethodLabel(created.paymentMethod)}).`,
    })
  }, [])

  const handleRefundRecorded = useCallback((created: RefundRecordResponse) => {
    setRefundTargetPayment(null)
    setSelectedAppointmentId(created.appointmentId)
    setReloadNonce((prev) => prev + 1)
    const statusMeta = getRefundStatusBadgeMeta(created.status)
    setToastState({
      title: "Refund recorded",
      message: `Recorded refund of ${formatMoney(created.amount)} (${statusMeta.label}).`,
    })
  }, [])

  const columns = useMemo<readonly DataTableColumn<PaymentItem>[]>(
    () => [
      {
        id: "createdAtUtc",
        header: "Date & Time",
        sortable: true,
        minWidth: "117px",
        cell: (row) => {
          const timestamp = row.paidAtUtc ?? row.createdAtUtc
          const formatted = formatDateTime(timestamp, {
            timeZone: workspaceTimeZone,
            dateStyle: "medium",
            timeStyle: "short",
          })
          return (
            <div className="space-y-0.5">
              <p className="font-medium text-on-surface tabular-nums">
                {formatted || "—"}
              </p>
              <p className="text-xs text-on-surface-variant">
                {formatShortReference(row.id, "PAY")}
              </p>
            </div>
          )
        },
      },
      {
        id: "appointment",
        header: "Appointment",
        minWidth: "118px",
        cell: (row) => {
          const isInspected =
            row.appointmentId === effectiveSummaryAppointmentId
          return (
            <div className="w-24 space-y-1">
              <button
                type="button"
                onClick={(event) => {
                  event.stopPropagation()
                  setSelectedAppointmentId(row.appointmentId)
                }}
                className={[
                  "inline-flex items-center gap-1 rounded-control px-2 py-1 font-mono text-xs font-medium transition-colors",
                  isInspected
                    ? "bg-primary/12 text-primary"
                    : "bg-surface-container-low text-on-surface hover:bg-surface-container",
                ].join(" ")}
                title="Inspect appointment payment summary"
              >
                <span>{formatShortReference(row.appointmentId)}</span>
              </button>
              {row.providerReference && (
                <code title={row.providerReference} className="block truncate text-xs text-on-surface-variant">{row.providerReference}</code>
              )}
              {row.notes && (
                <p title={row.notes} className="truncate text-xs text-on-surface-variant">{row.notes}</p>
              )}
            </div>
          )
        },
      },
      {
        id: "type",
        header: "Payment",
        cell: (row) => (
          <div className="space-y-1">
            <p className="font-medium">{formatPaymentTypeLabel(row.paymentType) || "—"}</p>
            <p className="text-xs text-on-surface-variant">{formatPaymentMethodLabel(row.paymentMethod) || "—"}</p>
          </div>
        ),
      },
      {
        id: "status",
        header: "Status",
        minWidth: "92px",
        cell: (row) => {
          const meta = getTransactionStatusBadgeMeta(row.paymentStatus)
          return (
            <Badge variant={meta.variant} size="sm" dot>
              {row.paymentStatus === "succeeded" ? "Paid" : meta.label}
            </Badge>
          )
        },
      },
      {
        id: "amount",
        header: "Amount",
        align: "right",
        sortable: true,
        minWidth: "108px",
        cell: (row) => (
          <span className="whitespace-nowrap font-semibold text-on-surface tabular-nums">
            {formatMoney(row.amount)}
          </span>
        ),
      },
      ...(canRefundPayments
        ? ([
            {
              id: "actions",
              header: "Actions",
              align: "right",
              minWidth: "98px",
              cell: (row: PaymentItem) => {
                if (row.paymentStatus !== "succeeded") {
                  return <span className="text-xs text-on-surface-variant">—</span>
                }

                const noRefundableBalance =
                  activeSummary?.appointmentId === row.appointmentId &&
                  calculateRemainingRefundableAmount(
                    row,
                    activeSummary.refunds,
                  ) <= 0

                if (noRefundableBalance) {
                  const pending = activeSummary.refunds.some(
                    refund => refund.paymentId === row.id && refund.status === "pending",
                  )
                  return (
                    <Badge variant="warning" dot size="sm">
                      {pending ? "Refund pending" : "Refunded"}
                    </Badge>
                  )
                }

                return (
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={(event) => {
                      event.stopPropagation()
                      setSelectedAppointmentId(row.appointmentId)
                      setRefundTargetPayment(row)
                    }}
                  >
                    Refund
                  </Button>
                )
              },
            },
          ] as DataTableColumn<PaymentItem>[])
        : []),
    ],
    [
      activeSummary,
      canRefundPayments,
      effectiveSummaryAppointmentId,
      workspaceTimeZone,
    ],
  )

  const latestRefundableSummaryPayment = useMemo(() => {
    if (!activeSummary || !canRefundPayments) {
      return null
    }
    return (
      [...activeSummary.payments]
        .reverse()
        .find(
          (tx) =>
            tx.paymentStatus === "succeeded" &&
            calculateRemainingRefundableAmount(tx, activeSummary.refunds) > 0,
        ) ?? null
    )
  }, [activeSummary, canRefundPayments])

  const latestSummaryPayment = useMemo(() => {
    if (!activeSummary || activeSummary.payments.length === 0) {
      return null
    }
    return (
      [...activeSummary.payments]
        .reverse()
        .find((tx) => tx.paymentStatus === "succeeded") ??
      activeSummary.payments[activeSummary.payments.length - 1] ??
      null
    )
  }, [activeSummary])

  if (workspaceLoading && !currentWorkspace) {
    return (
      <PageContainer>
        <LoadingState
          variant="page"
          title="Loading workspace payments"
          description="Verifying workspace permissions..."
        />
      </PageContainer>
    )
  }

  if (isStaffRole) {
    return (
      <PageContainer className="space-y-6">
        <PageHeader
          eyebrow="Financials"
          title="Payments"
          description="Manual payment transactions, deposits, and appointment settlement summaries."
        />
        <EmptyState
          icon={
            <span className="material-symbols-outlined text-3xl" aria-hidden="true">
              lock
            </span>
          }
          title="Owner or Admin permission required"
          description="Per workspace access rules, Staff members can view payment summaries on their assigned appointments, while recording and browsing workspace payment ledgers is restricted to Owners and Admins."
        />
      </PageContainer>
    )
  }

  const summaryCurrency =
    activeSummary?.totalAmount.currency ||
    items[0]?.amount.currency ||
    workspaceCurrency

  const summaryTotalAmount = activeSummary?.totalAmount.amount ?? 0
  const summaryPaidAmount = activeSummary?.paidAmount.amount ?? 0
  const summaryDepositAmount =
    activeSummary && activeSummary.depositPaidAmount.amount > 0
      ? activeSummary.depositPaidAmount.amount
      : undefined
  const summaryRefundedAmount =
    activeSummary && activeSummary.refundedAmount.amount > 0
      ? activeSummary.refundedAmount.amount
      : undefined
  const summaryStatus = activeSummary
    ? toUiPaymentSummaryStatus(activeSummary.status)
    : "unpaid"

  const latestTxMethod = latestSummaryPayment
    ? formatPaymentMethodLabel(latestSummaryPayment.paymentMethod) || undefined
    : undefined
  const latestTxReference =
    latestSummaryPayment?.providerReference?.trim() || undefined
  const latestTxTimestamp =
    latestSummaryPayment?.paidAtUtc ?? latestSummaryPayment?.createdAtUtc
  const latestTxDate = latestTxTimestamp
    ? formatDateTime(latestTxTimestamp, {
        timeZone: workspaceTimeZone,
        dateStyle: "medium",
        timeStyle: "short",
      }) || undefined
    : undefined

  return (
    <PageContainer className="space-y-6">
      <PageHeader
        eyebrow="Financials"
        title="Payments"
        description="Track transactions, record manual payments and review appointment balances."
        actions={
          <>
            <Button
              type="button"
              variant="outline"
              onClick={() => setReloadNonce((prev) => prev + 1)}
              disabled={loadingList}
            >
              Refresh
            </Button>
            <Button
              type="button"
              variant="primary"
              onClick={() => handleOpenRecordModal(null)}
            >
              Record Payment
            </Button>
          </>
        }
      />

      {loadError && (
        <Alert
          variant="error"
          title="Unable to load payments"
          description={loadError}
          actionLabel="Retry"
          onAction={() => setReloadNonce((prev) => prev + 1)}
        />
      )}

      {!loadingList && !loadError && items.length > 0 && <PaymentMetrics items={items} />}

      {/* Filter & Sort Controls */}
      <Card variant="outlined" padding="md" className="shadow-[var(--shadow-card)]">
        <h2 className="mb-4 font-semibold">Transaction history</h2>
        <div className="mb-3 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <div className="sm:col-span-2">
            <Input
              name="paymentSearch"
              type="search"
              label="Search Payments"
              placeholder="Search notes, reference, customer name or email..."
              value={searchInput}
              onChange={(event) => {
                const nextValue = event.target.value
                setSearchInput(nextValue)
                if (searchDebounceTimerRef.current !== null) {
                  window.clearTimeout(searchDebounceTimerRef.current)
                }
                searchDebounceTimerRef.current = window.setTimeout(() => {
                  searchDebounceTimerRef.current = null
                  setDebouncedSearch(nextValue.trim())
                  setPage(1)
                }, 300)
              }}
            />
          </div>

          <Input
            name="paymentStartDate"
            type="date"
            label="From Date"
            value={startDate}
            onChange={(event) => {
              setStartDate(event.target.value)
              setPage(1)
            }}
          />

          <Input
            name="paymentEndDate"
            type="date"
            label="To Date"
            value={endDate}
            error={dateRangeError ?? undefined}
            onChange={(event) => {
              setEndDate(event.target.value)
              setPage(1)
            }}
          />
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Select
            name="statusFilter"
            label="Transaction Status"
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
            label="Payment Type"
            placeholder="All Types"
            value={typeFilter === "all" ? "" : typeFilter}
            onChange={(event) => {
              setTypeFilter((event.target.value || "all") as TypeFilter)
              setPage(1)
            }}
            options={TYPE_FILTER_OPTIONS}
          />

          <Select
            name="methodFilter"
            label="Payment Method"
            placeholder="All Methods"
            value={methodFilter === "all" ? "" : methodFilter}
            onChange={(event) => {
              setMethodFilter((event.target.value || "all") as MethodFilter)
              setPage(1)
            }}
            options={METHOD_FILTER_OPTIONS}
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
                  Appointment {formatShortReference(appointmentFilterId)}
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

      {/* Main Content Grid: Transactions DataTable + Selected Appointment PaymentSummary */}
      <div className="grid grid-cols-1 items-start gap-6 min-[1400px]:grid-cols-12">
        <div className="min-w-0 space-y-4 min-[1400px]:col-span-8">
          <DataTable<PaymentItem>
            className="[&_td]:px-2.5 [&_th]:px-2.5"
            columns={columns}
            data={items}
            getRowKey={(row) => row.id}
            loading={loadingList}
            loadingRows={5}
            manualSorting
            sortState={{ columnId: sortBy, direction: sortDirection }}
            onSortChange={handleSortChange}
            ariaLabel="Recorded workspace payments"
            onRowClick={(row) => setSelectedAppointmentId(row.appointmentId)}
            emptyState={
              <EmptyState
                icon={
                  <span
                    className="material-symbols-outlined text-3xl"
                    aria-hidden="true"
                  >
                    payments
                  </span>
                }
                title={
                  hasActiveFilters
                    ? "No matching payments found"
                    : "No payments recorded yet"
                }
                description={
                  hasActiveFilters
                    ? "Try adjusting or clearing your transaction filters."
                    : `Record cash, card terminal, or bank transfer payments in ${workspaceCurrency} to track deposits and balances.`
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
                  ) : (
                    <Button
                      type="button"
                      variant="primary"
                      onClick={() => handleOpenRecordModal(null)}
                    >
                      Record First Payment
                    </Button>
                  )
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
              onPageChange={setPage}
              onPageSizeChange={(nextSize) => {
                setPageSize(nextSize)
                setPage(1)
              }}
              showPageSizeSelector
              showResultsSummary
              disabled={loadingList}
              itemLabel="payments"
            />
          )}
        </div>

        {/* Appointment Aggregate PaymentSummary Panel */}
        <aside className="min-w-0 space-y-3 min-[1400px]:col-span-4">
          <div className="flex items-center justify-between px-1">
            <div>
              <h2 className="text-sm font-semibold text-on-surface">
                {effectiveSummaryAppointmentId
                  ? `Appointment ${formatShortReference(effectiveSummaryAppointmentId)}`
                  : "Appointment Summary"}
              </h2>
              <p className="text-xs text-on-surface-variant">
                {effectiveSummaryAppointmentId
                  ? "Select any transaction row to inspect its appointment balance."
                  : "No appointment selected yet."}
              </p>
            </div>

            {effectiveSummaryAppointmentId && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => {
                  setAppointmentFilterId((prev) =>
                    prev === effectiveSummaryAppointmentId
                      ? null
                      : effectiveSummaryAppointmentId,
                  )
                  setPage(1)
                }}
              >
                {appointmentFilterId === effectiveSummaryAppointmentId
                  ? "Show All"
                  : "Filter Rows"}
              </Button>
            )}
          </div>

          {summaryError && (
            <Alert
              variant="warning"
              title="Summary unavailable"
              description={summaryError}
            />
          )}

          {loadingSummary ? (
            <Card variant="outlined" className="p-6">
              <LoadingState
                title="Loading payment summary"
                description="Calculating settled totals and remaining balance..."
              />
            </Card>
          ) : (
            <PaymentSummary
              currency={summaryCurrency}
              totalAmount={summaryTotalAmount}
              paidAmount={summaryPaidAmount}
              depositAmount={summaryDepositAmount}
              refundedAmount={summaryRefundedAmount}
              status={summaryStatus}
              paymentMethod={latestTxMethod}
              transactionReference={latestTxReference}
              paymentDate={latestTxDate}
              onRetry={
                effectiveSummaryAppointmentId && summaryStatus === "failed"
                  ? () => handleOpenRecordModal(effectiveSummaryAppointmentId)
                  : undefined
              }
            />
          )}

          {effectiveSummaryAppointmentId &&
            activeSummary &&
            activeSummary.remainingBalance &&
            activeSummary.remainingBalance.amount > 0 && (
              <Button
                type="button"
                variant="outline"
                fullWidth
                onClick={() =>
                  handleOpenRecordModal(effectiveSummaryAppointmentId)
                }
              >
                Record Payment for{" "}
                {formatShortReference(effectiveSummaryAppointmentId)}
              </Button>
            )}

          {canRefundPayments && latestRefundableSummaryPayment && (
            <Button
              type="button"
              variant="outline"
              fullWidth
              onClick={() =>
                setRefundTargetPayment(latestRefundableSummaryPayment)
              }
            >
              Issue Refund ({formatShortReference(latestRefundableSummaryPayment.id, "PAY")})
            </Button>
          )}

          {activeSummary && activeSummary.refunds.length > 0 && (
            <Card variant="outlined" className="space-y-2.5 p-4">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-xs font-semibold uppercase tracking-wider text-on-surface-variant">
                  Refund History
                </h3>
                <Badge variant="default" size="sm">
                  {activeSummary.refunds.length}
                </Badge>
              </div>
              <ul className="space-y-2">
                {activeSummary.refunds.map((refund) => {
                  const refundBadge = getRefundStatusBadgeMeta(refund.status)
                  return (
                    <li
                      key={refund.id}
                      className="flex items-center justify-between gap-2 rounded-control border border-outline-variant/60 bg-surface-container-low/40 px-3 py-2 text-xs"
                    >
                      <div className="min-w-0 space-y-0.5">
                        <p className="truncate font-medium text-on-surface">
                          {refund.reason ?? "Manual refund"}
                        </p>
                        <p className="text-on-surface-variant">
                          {formatShortReference(refund.paymentId, "PAY")} ·{" "}
                          {formatDateTime(refund.createdAtUtc, {
                            timeZone: workspaceTimeZone,
                            dateStyle: "medium",
                            timeStyle: "short",
                          })}
                        </p>
                      </div>
                      <div className="flex shrink-0 items-center gap-2">
                        <span className="whitespace-nowrap font-semibold text-on-surface tabular-nums">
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
            </Card>
          )}
        </aside>
      </div>

      <RecordPaymentModal
        isOpen={isModalOpen}
        businessId={businessId}
        currency={workspaceCurrency}
        timeZone={workspaceTimeZone}
        initialAppointmentId={modalInitialAppointmentId}
        onClose={() => {
          setIsModalOpen(false)
          setModalInitialAppointmentId(null)
        }}
        onSuccess={handlePaymentRecorded}
      />

      {canRefundPayments && (
        <RefundPaymentModal
          isOpen={refundTargetPayment !== null}
          businessId={businessId}
          payment={refundTargetPayment}
          existingRefunds={
            refundTargetPayment &&
            activeSummary?.appointmentId === refundTargetPayment.appointmentId
              ? activeSummary.refunds
              : null
          }
          timeZone={workspaceTimeZone}
          onClose={() => setRefundTargetPayment(null)}
          onSuccess={handleRefundRecorded}
        />
      )}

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

export default PaymentsPage

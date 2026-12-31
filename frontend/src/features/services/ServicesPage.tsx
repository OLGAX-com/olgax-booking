import CatalogSummary from "../catalog/CatalogSummary"
import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react"
import { useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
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
import ServiceCard from "../../components/ui/ServiceCard"
import Toast from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import { DEFAULT_CURRENCY, formatMoney } from "../../lib/format"
import ServiceFormModal from "./ServiceFormModal"
import {
  createService,
  deleteService,
  listServices,
  updateService,
  updateServiceStatus,
  type SaveServicePayload,
  type ServiceItem,
  type ServiceSortField,
} from "./servicesApi"

type StatusFilter = "all" | "active" | "inactive"
type ViewMode = "grid" | "table"
type SortOptionValue =
  | "name:asc"
  | "name:desc"
  | "price:asc"
  | "price:desc"
  | "durationMinutes:asc"
  | "durationMinutes:desc"
  | "createdAt:desc"
  | "createdAt:asc"

const STATUS_OPTIONS = [
  { label: "Active Only", value: "active" },
  { label: "Inactive Only", value: "inactive" },
]

const SORT_OPTIONS = [
  { label: "Name (A–Z)", value: "name:asc" },
  { label: "Name (Z–A)", value: "name:desc" },
  { label: "Price (Low to High)", value: "price:asc" },
  { label: "Price (High to Low)", value: "price:desc" },
  { label: "Duration (Shortest First)", value: "durationMinutes:asc" },
  { label: "Duration (Longest First)", value: "durationMinutes:desc" },
  { label: "Newest Added", value: "createdAt:desc" },
  { label: "Oldest Added", value: "createdAt:asc" },
]

function parseSortOption(value: SortOptionValue): {
  sortBy: ServiceSortField
  sortDirection: "asc" | "desc"
} {
  const [sortBy, sortDirection] = value.split(":") as [
    ServiceSortField,
    "asc" | "desc",
  ]
  return { sortBy, sortDirection }
}

/**
 * Route-connected Service Catalogue management page for `/b/:businessId/services` (`M3-F01` / Task 46).
 */
function ServicesPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const { workspaces, activeWorkspace } = useWorkspace()

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace
  const canManage =
    currentWorkspace?.role === "owner" || currentWorkspace?.role === "admin"

  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(12)
  const [searchInput, setSearchInput] = useState("")
  const [appliedSearch, setAppliedSearch] = useState("")
  const [statusFilter, setStatusFilter] = useState<StatusFilter>("all")
  const [sortOption, setSortOption] = useState<SortOptionValue>("name:asc")
  const [viewMode, setViewMode] = useState<ViewMode>("grid")
  const [reloadNonce, setReloadNonce] = useState(0)

  const [items, setItems] = useState<ServiceItem[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(0)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [isFormOpen, setIsFormOpen] = useState(false)
  const [editingService, setEditingService] = useState<ServiceItem | null>(null)
  const [pendingToggleService, setPendingToggleService] =
    useState<ServiceItem | null>(null)
  const [pendingDeleteService, setPendingDeleteService] =
    useState<ServiceItem | null>(null)
  const [mutating, setMutating] = useState(false)
  const [toastMessage, setToastMessage] = useState<string | null>(null)
  const searchDebounceTimerRef = useRef<number | null>(null)

  useEffect(() => {
    return () => {
      if (searchDebounceTimerRef.current !== null) {
        window.clearTimeout(searchDebounceTimerRef.current)
      }
    }
  }, [])

  const { sortBy, sortDirection } = parseSortOption(sortOption)
  const isActiveParam =
    statusFilter === "all" ? undefined : statusFilter === "active"

  const requestKey = businessId
    ? `${businessId}:${page}:${pageSize}:${sortBy}:${sortDirection}:${statusFilter}:${appliedSearch}:${reloadNonce}`
    : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    listServices(
      businessId,
      {
        page,
        pageSize,
        sortBy,
        sortDirection,
        isActive: isActiveParam,
        search: appliedSearch || undefined,
      },
      controller.signal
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
          : "Unable to load services from the server."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    businessId,
    requestKey,
    page,
    pageSize,
    sortBy,
    sortDirection,
    isActiveParam,
    appliedSearch,
  ])

  const loading = Boolean(requestKey) && loadedKey !== requestKey
  const currency = items[0]?.price.currency ?? DEFAULT_CURRENCY
  const hasActiveFilters =
    searchInput.trim().length > 0 ||
    appliedSearch.length > 0 ||
    statusFilter !== "all"

  const refreshList = useCallback(() => {
    setReloadNonce((nonce) => nonce + 1)
  }, [])

  const handleOpenCreate = useCallback(() => {
    setEditingService(null)
    setIsFormOpen(true)
  }, [])

  const handleOpenEditById = useCallback(
    (serviceId: string) => {
      const target = items.find((item) => item.id === serviceId) ?? null
      if (target) {
        setEditingService(target)
        setIsFormOpen(true)
      }
    },
    [items]
  )

  const handleSaveService = useCallback(
    async (payload: SaveServicePayload) => {
      if (editingService) {
        await updateService(businessId, editingService.id, payload)
        setToastMessage(`Updated "${payload.name}".`)
      } else {
        await createService(businessId, payload)
        setPage(1)
        setToastMessage(`Created "${payload.name}".`)
      }

      setIsFormOpen(false)
      setEditingService(null)
      refreshList()
    },
    [businessId, editingService, refreshList]
  )

  const handleRequestToggleStatus = useCallback(
    async (serviceId: string) => {
      const target = items.find((item) => item.id === serviceId)
      if (!target) {
        return
      }

      // Confirm before deactivating; reactivating happens immediately
      if (target.isActive) {
        setPendingToggleService(target)
        return
      }

      try {
        await updateServiceStatus(businessId, target.id, true)
        setToastMessage(`Activated "${target.name}".`)
        refreshList()
      } catch (error: unknown) {
        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to activate service."
        setLoadError(message)
      }
    },
    [businessId, items, refreshList]
  )

  const handleConfirmDeactivate = useCallback(async () => {
    if (!pendingToggleService || mutating) {
      return
    }

    setMutating(true)
    try {
      await updateServiceStatus(businessId, pendingToggleService.id, false)
      setToastMessage(`Deactivated "${pendingToggleService.name}".`)
      setPendingToggleService(null)
      refreshList()
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Unable to deactivate service."
      setLoadError(message)
      setPendingToggleService(null)
    } finally {
      setMutating(false)
    }
  }, [businessId, pendingToggleService, mutating, refreshList])

  const handleRequestDeleteById = useCallback(
    (serviceId: string) => {
      const target = items.find((item) => item.id === serviceId) ?? null
      setPendingDeleteService(target)
    },
    [items]
  )

  const handleConfirmDelete = useCallback(async () => {
    if (!pendingDeleteService || mutating) {
      return
    }

    setMutating(true)
    try {
      await deleteService(businessId, pendingDeleteService.id)
      setToastMessage(`Removed or deactivated "${pendingDeleteService.name}".`)
      setPendingDeleteService(null)
      refreshList()
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Unable to delete service."
      setLoadError(message)
      setPendingDeleteService(null)
    } finally {
      setMutating(false)
    }
  }, [businessId, pendingDeleteService, mutating, refreshList])

  const handleSearchSubmit = (event: FormEvent) => {
    event.preventDefault()
    if (searchDebounceTimerRef.current !== null) {
      window.clearTimeout(searchDebounceTimerRef.current)
      searchDebounceTimerRef.current = null
    }
    setPage(1)
    setAppliedSearch(searchInput.trim())
  }

  const handleClearFilters = () => {
    if (searchDebounceTimerRef.current !== null) {
      window.clearTimeout(searchDebounceTimerRef.current)
      searchDebounceTimerRef.current = null
    }
    setSearchInput("")
    setAppliedSearch("")
    setStatusFilter("all")
    setPage(1)
  }

  const handleSortChange = useCallback((nextSort: DataTableSortState | null) => {
    if (!nextSort) {
      setSortOption("name:asc")
      setPage(1)
      return
    }

    if (
      nextSort.columnId === "name" ||
      nextSort.columnId === "durationMinutes" ||
      nextSort.columnId === "price" ||
      nextSort.columnId === "createdAt"
    ) {
      setSortOption(`${nextSort.columnId}:${nextSort.direction}` as SortOptionValue)
      setPage(1)
    }
  }, [])

  const tableColumns = useMemo<readonly DataTableColumn<ServiceItem>[]>(() => {
    const baseColumns: DataTableColumn<ServiceItem>[] = [
      {
        id: "name",
        header: "Service",
        sortable: true,
        cell: (row) => (
          <div className="min-w-0">
            <p className="font-medium text-on-surface">{row.name}</p>
            {row.description && (
              <p className="line-clamp-1 text-xs text-on-surface-variant">
                {row.description}
              </p>
            )}
          </div>
        ),
      },
      {
        id: "durationMinutes",
        header: "Duration",
        sortable: true,
        cell: (row) => (
          <span className="rounded-full bg-primary-soft px-2.5 py-1 text-xs font-medium whitespace-nowrap text-primary tabular-nums">
            {row.durationMinutes} min
          </span>
        ),
      },
      {
        id: "price",
        header: "Price",
        align: "right",
        sortable: true,
        cell: (row) => (
          <span className="font-semibold whitespace-nowrap text-on-surface tabular-nums">
            {formatMoney(row.price)}
          </span>
        ),
      },
      {
        id: "status",
        header: "Status",
        cell: (row) => (
          <Badge dot variant={row.isActive ? "success" : "default"} size="sm">
            {row.isActive ? "Active" : "Inactive"}
          </Badge>
        ),
      },
    ]

    if (canManage) {
      baseColumns.push({
        id: "actions",
        header: "Actions",
        align: "right",
        cell: (row) => (
          <div className="flex items-center justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => handleOpenEditById(row.id)}
            >
              Edit
            </Button>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => void handleRequestToggleStatus(row.id)}
            >
              {row.isActive ? "Deactivate" : "Activate"}
            </Button>
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => handleRequestDeleteById(row.id)}
            >
              Delete
            </Button>
          </div>
        ),
      })
    }

    return baseColumns
  }, [
    canManage,
    handleOpenEditById,
    handleRequestToggleStatus,
    handleRequestDeleteById,
  ])

  const activeCount = items.filter(item => item.isActive).length
  const scope = totalCount > items.length ? " on page" : ""

  return (
    <PageContainer className="space-y-6 py-6">
      <PageHeader
        eyebrow="Resource Management"
        title="Service Catalogue"
        description="Configure your bookable services, durations, and pricing for staff and public booking."
        actions={
          canManage ? (
            <Button
              type="button"
              variant="primary"
              size="md"
              onClick={handleOpenCreate}
            >
              Add Service
            </Button>
          ) : undefined
        }
      />

      {!loading && !loadError && (
        <CatalogSummary metrics={[
          { label: hasActiveFilters ? "Matching services" : "Total services", value: totalCount, icon: "services" },
          { label: "Active" + scope, value: activeCount, icon: "active" },
          { label: "Inactive" + scope, value: items.length - activeCount, icon: "inactive" },
          {
            label: "Avg. duration" + scope,
            value: items.length ? Math.round(items.reduce((sum, item) => sum + item.durationMinutes, 0) / items.length) + " min" : "—",
            icon: "hours",
          },
        ]} />
      )}

      {/* Filter & View Bar */}
      <div className="flex flex-col gap-3 rounded-card border border-outline-variant/60 bg-surface p-4 shadow-[var(--shadow-card)] xl:flex-row xl:items-end xl:justify-between">
        <form
          onSubmit={handleSearchSubmit}
          className="flex flex-1 flex-wrap items-end gap-2"
        >
          <div className="min-w-0 basis-52 grow">
            <Input
              label="Search Services"
              name="serviceSearch"
              type="search"
              placeholder="Search by name or description..."
              value={searchInput}
              onChange={(event) => {
                const nextValue = event.target.value
                setSearchInput(nextValue)
                if (searchDebounceTimerRef.current !== null) {
                  window.clearTimeout(searchDebounceTimerRef.current)
                }
                searchDebounceTimerRef.current = window.setTimeout(() => {
                  searchDebounceTimerRef.current = null
                  setPage(1)
                  setAppliedSearch(nextValue.trim())
                }, 300)
              }}
            />
          </div>
          <Button type="submit" variant="outline" size="md">
            Search
          </Button>
          {hasActiveFilters && (
            <Button
              type="button"
              variant="outline"
              size="md"
              onClick={handleClearFilters}
            >
              Clear
            </Button>
          )}
        </form>

        <div className="flex flex-wrap items-end gap-3">
          <div className="w-40 max-w-full">
            <Select
              label="Status"
              name="statusFilter"
              placeholder="All statuses"
              value={statusFilter === "all" ? "" : statusFilter}
              options={STATUS_OPTIONS}
              onChange={(event) => {
                setStatusFilter((event.target.value || "all") as StatusFilter)
                setPage(1)
              }}
            />
          </div>

          <div className="w-60 max-w-full">
            <Select
              label="Sort By"
              name="sortOption"
              placeholder="Default order"
              value={sortOption}
              options={SORT_OPTIONS}
              onChange={(event) => {
                setSortOption((event.target.value || SORT_OPTIONS[0].value) as SortOptionValue)
                setPage(1)
              }}
            />
          </div>

          <div
            className="flex items-center gap-1 rounded-control border border-outline-variant p-1"
            role="group"
            aria-label="View mode"
          >
            <Button
              type="button"
              variant={viewMode === "grid" ? "primary" : "outline"}
              size="sm"
              onClick={() => setViewMode("grid")}
            >
              Cards
            </Button>
            <Button
              type="button"
              variant={viewMode === "table" ? "primary" : "outline"}
              size="sm"
              onClick={() => setViewMode("table")}
            >
              Table
            </Button>
          </div>
        </div>
      </div>

      {/* Main Content */}
      {loading ? (
        <LoadingState
          variant="spinner"
          title="Loading service catalogue..."
          size="md"
        />
      ) : loadError ? (
        <Alert
          variant="error"
          title="Unable to load services"
          description={loadError}
          actionLabel="Retry"
          onAction={refreshList}
        />
      ) : items.length === 0 ? (
        <EmptyState
          title={
            hasActiveFilters
              ? "No matching services"
              : "No services created yet"
          }
          description={
            hasActiveFilters
              ? "Try adjusting your search keywords or status filter."
              : "Add your first service so staff can be assigned and customers can book online."
          }
          actionLabel={
            hasActiveFilters
              ? "Clear Filters"
              : canManage
                ? "Add Service"
                : undefined
          }
          onAction={
            hasActiveFilters
              ? handleClearFilters
              : canManage
                ? handleOpenCreate
                : undefined
          }
        />
      ) : (
        <>
          {viewMode === "grid" ? (
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
              {items.map((service) => (
                <ServiceCard
                  key={service.id}
                  id={service.id}
                  name={service.name}
                  description={service.description ?? undefined}
                  price={service.price.amount}
                  currency={service.price.currency}
                  durationMinutes={service.durationMinutes}
                  status={service.isActive ? "active" : "inactive"}
                  onEdit={canManage ? handleOpenEditById : undefined}
                  onToggleStatus={
                    canManage
                      ? (id) => void handleRequestToggleStatus(id)
                      : undefined
                  }
                  onDelete={canManage ? handleRequestDeleteById : undefined}
                />
              ))}
            </div>
          ) : (
            <DataTable
              columns={tableColumns}
              data={items}
              getRowKey={(row) => row.id}
              manualSorting
              sortState={{ columnId: sortBy, direction: sortDirection }}
              onSortChange={handleSortChange}
              ariaLabel="Service catalogue table"
            />
          )}

          {totalPages > 0 && (
            <Pagination
              currentPage={page}
              totalPages={totalPages}
              totalCount={totalCount}
              pageSize={pageSize}
              showPageSizeSelector
              showResultsSummary
              disabled={loading}
              onPageChange={setPage}
              onPageSizeChange={(nextSize) => {
                setPageSize(nextSize)
                setPage(1)
              }}
              itemLabel="services"
            />
          )}
        </>
      )}

      {isFormOpen && (
        <ServiceFormModal
          key={editingService?.id ?? "new-service"}
          isOpen={isFormOpen}
          service={editingService}
          currency={currency}
          onClose={() => {
            setIsFormOpen(false)
            setEditingService(null)
          }}
          onSubmit={handleSaveService}
        />
      )}

      <ConfirmationDialog
        isOpen={pendingToggleService !== null}
        onClose={() => !mutating && setPendingToggleService(null)}
        onConfirm={() => void handleConfirmDeactivate()}
        title={`Deactivate "${pendingToggleService?.name ?? ""}"?`}
        description="Deactivated services are hidden from your public booking page, while existing appointments remain intact."
        confirmText="Deactivate"
        loading={mutating}
      />

      <ConfirmationDialog
        isOpen={pendingDeleteService !== null}
        onClose={() => !mutating && setPendingDeleteService(null)}
        onConfirm={() => void handleConfirmDelete()}
        variant="danger"
        title={`Delete "${pendingDeleteService?.name ?? ""}"?`}
        description="If this service is referenced by past appointments or staff assignments, it will be safely deactivated instead of deleted to preserve history."
        confirmText="Delete Service"
        loading={mutating}
      />

      <Toast
        isOpen={toastMessage !== null}
        variant="success"
        title="Service Catalogue"
        message={toastMessage ?? ""}
        onClose={() => setToastMessage(null)}
      />
    </PageContainer>
  )
}

export default ServicesPage

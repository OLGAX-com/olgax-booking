import InitialsAvatar from "../../components/ui/InitialsAvatar"
import CatalogSummary from "../catalog/CatalogSummary"
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react"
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
import StaffCard from "../../components/ui/StaffCard"
import Toast, { type ToastVariant } from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import StaffFormModal from "./StaffFormModal"
import StaffProfileModal from "./StaffProfileModal"
import {
  deleteStaff,
  listStaff,
  updateStaffStatus,
  type StaffMemberItem,
  type StaffSortField,
} from "./staffApi"

type StatusFilter = "all" | "active" | "inactive"
type ViewMode = "cards" | "table"
type SortOptionValue =
  | "fullName:asc"
  | "fullName:desc"
  | "jobTitle:asc"
  | "jobTitle:desc"
  | "createdAt:desc"
  | "createdAt:asc"

interface ToastState {
  variant: ToastVariant
  title: string
  message: string
}

const STATUS_OPTIONS = [
  { label: "Active Only", value: "active" },
  { label: "Inactive Only", value: "inactive" },
]

const SORT_OPTIONS = [
  { label: "Name (A–Z)", value: "fullName:asc" },
  { label: "Name (Z–A)", value: "fullName:desc" },
  { label: "Job Title (A–Z)", value: "jobTitle:asc" },
  { label: "Job Title (Z–A)", value: "jobTitle:desc" },
  { label: "Newest Added", value: "createdAt:desc" },
  { label: "Oldest Added", value: "createdAt:asc" },
]

function parseSortOption(value: SortOptionValue): {
  sortBy: StaffSortField
  sortDirection: "asc" | "desc"
} {
  const [sortBy, sortDirection] = value.split(":") as [
    StaffSortField,
    "asc" | "desc",
  ]
  return { sortBy, sortDirection }
}

/**
 * Route-connected Staff Directory & Profile management page for `/b/:businessId/staff` (`M3-F03` / Task 48).
 * Supports staff profiles with or without workspace logins/emails, plus tabbed access to
 * assigned services (`M3-F04`), working hours (`M3-F05`), and exceptions (`M3-F06`).
 */
function StaffPage() {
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
  const [sortOption, setSortOption] = useState<SortOptionValue>("fullName:asc")
  const [viewMode, setViewMode] = useState<ViewMode>("cards")
  const [reloadNonce, setReloadNonce] = useState(0)

  const [items, setItems] = useState<StaffMemberItem[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [totalPages, setTotalPages] = useState(0)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)

  const [isFormOpen, setIsFormOpen] = useState(false)
  const [editingStaff, setEditingStaff] = useState<StaffMemberItem | null>(null)
  const [viewingStaff, setViewingStaff] = useState<StaffMemberItem | null>(null)
  const [pendingStatusTarget, setPendingStatusTarget] =
    useState<StaffMemberItem | null>(null)
  const [pendingDeleteTarget, setPendingDeleteTarget] =
    useState<StaffMemberItem | null>(null)
  const [mutating, setMutating] = useState(false)
  const [mutationError, setMutationError] = useState<string | null>(null)
  const [toast, setToast] = useState<ToastState | null>(null)

  const { sortBy, sortDirection } = parseSortOption(sortOption)
  const isActiveParam =
    statusFilter === "all" ? undefined : statusFilter === "active"

  // Debounce search typing smoothly without calling setState synchronously inside useEffect.
  useEffect(() => {
    const trimmed = searchInput.trim()
    if (trimmed === appliedSearch) {
      return
    }

    const timerId = window.setTimeout(() => {
      setAppliedSearch(trimmed)
      setPage(1)
    }, 300)

    return () => {
      window.clearTimeout(timerId)
    }
  }, [searchInput, appliedSearch])

  const requestKey = businessId
    ? `${businessId}:${page}:${pageSize}:${sortBy}:${sortDirection}:${statusFilter}:${appliedSearch}:${reloadNonce}`
    : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    listStaff(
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
          : "Unable to load staff members from the server."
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
  const hasActiveFilters =
    appliedSearch.length > 0 || statusFilter !== "all"

  const refreshList = useCallback(() => {
    setReloadNonce((nonce) => nonce + 1)
  }, [])

  const showToast = useCallback(
    (variant: ToastVariant, title: string, message: string) => {
      setToast({ variant, title, message })
    },
    []
  )

  const handleSearchSubmit = (event: FormEvent) => {
    event.preventDefault()
    setAppliedSearch(searchInput.trim())
    setPage(1)
  }

  const handleClearFilters = () => {
    setSearchInput("")
    setAppliedSearch("")
    setStatusFilter("all")
    setPage(1)
  }

  const handleOpenCreate = useCallback(() => {
    setEditingStaff(null)
    setIsFormOpen(true)
  }, [])

  const handleOpenEdit = useCallback((staff: StaffMemberItem) => {
    setEditingStaff(staff)
    setIsFormOpen(true)
  }, [])

  const handleOpenEditById = useCallback(
    (id: string) => {
      const target = items.find((item) => item.id === id)
      if (target) {
        handleOpenEdit(target)
      }
    },
    [items, handleOpenEdit]
  )

  const handleOpenViewById = useCallback(
    (id: string) => {
      const target = items.find((item) => item.id === id)
      if (target) {
        setViewingStaff(target)
      }
    },
    [items]
  )

  const handleRequestToggleById = useCallback(
    (id: string) => {
      const target = items.find((item) => item.id === id)
      if (target) {
        setPendingStatusTarget(target)
      }
    },
    [items]
  )

  const handleRequestDeleteById = useCallback(
    (id: string) => {
      const target = items.find((item) => item.id === id)
      if (target) {
        setPendingDeleteTarget(target)
      }
    },
    [items]
  )

  const handleSavedStaff = useCallback(
    (saved: StaffMemberItem, mode: "create" | "edit") => {
      setIsFormOpen(false)
      setEditingStaff(null)
      setMutationError(null)
      setViewingStaff((current) =>
        current && current.id === saved.id ? saved : current
      )
      refreshList()
      showToast(
        "success",
        "Staff Directory",
        mode === "create"
          ? `Added "${saved.fullName}" to the team.`
          : `Updated profile for "${saved.fullName}".`
      )
    },
    [refreshList, showToast]
  )

  const handleConfirmToggleStatus = useCallback(async () => {
    if (!pendingStatusTarget || mutating) {
      return
    }

    const nextIsActive = !pendingStatusTarget.isActive
    setMutating(true)
    setMutationError(null)

    try {
      const updated = await updateStaffStatus(
        businessId,
        pendingStatusTarget.id,
        nextIsActive
      )
      setPendingStatusTarget(null)
      setViewingStaff((current) =>
        current && current.id === updated.id ? updated : current
      )
      refreshList()
      showToast(
        "success",
        "Staff Directory",
        updated.isActive
          ? `Reactivated "${updated.fullName}".`
          : `Deactivated "${updated.fullName}".`
      )
    } catch (error: unknown) {
      setPendingStatusTarget(null)
      const message = isApiError(error)
        ? error.detail || error.message
        : "Could not update the staff member's status."
      setMutationError(message)
      showToast("error", "Status Update Failed", message)
    } finally {
      setMutating(false)
    }
  }, [businessId, mutating, pendingStatusTarget, refreshList, showToast])

  const handleConfirmDelete = useCallback(async () => {
    if (!pendingDeleteTarget || mutating) {
      return
    }

    const deletedName = pendingDeleteTarget.fullName
    const deletedId = pendingDeleteTarget.id
    setMutating(true)
    setMutationError(null)

    try {
      await deleteStaff(businessId, deletedId)
      setPendingDeleteTarget(null)
      setViewingStaff((current) =>
        current && current.id === deletedId ? null : current
      )
      refreshList()
      showToast(
        "success",
        "Staff Directory",
        `Processed removal for "${deletedName}".`
      )
    } catch (error: unknown) {
      setPendingDeleteTarget(null)
      const message = isApiError(error)
        ? error.detail || error.message
        : "Could not remove the staff member."
      setMutationError(message)
      showToast("error", "Delete Failed", message)
    } finally {
      setMutating(false)
    }
  }, [businessId, mutating, pendingDeleteTarget, refreshList, showToast])

  /**
   * M1-F08 invitation integration hook (OLGAXBOOK-27 / OLGAXBOOK-28).
   */
  const handleInviteToWorkspace = useCallback(
    (staff: StaffMemberItem) => {
      if (!staff.email) {
        showToast(
          "warning",
          "Email Required for Invitation",
          `Add an email address to "${staff.fullName}" before inviting them to the workspace.`
        )
        return
      }

      showToast(
        "info",
        "Workspace Invitations Coming Soon",
        `Workspace invitations (M1-F08) will be enabled once team invitations (OLGAXBOOK-27 / OLGAXBOOK-28) are available.`
      )
    },
    [showToast]
  )

  const handleSortChange = useCallback((nextSort: DataTableSortState | null) => {
    if (!nextSort) {
      setSortOption("fullName:asc")
      setPage(1)
      return
    }

    if (
      nextSort.columnId === "fullName" ||
      nextSort.columnId === "jobTitle" ||
      nextSort.columnId === "createdAt"
    ) {
      setSortOption(`${nextSort.columnId}:${nextSort.direction}` as SortOptionValue)
      setPage(1)
    }
  }, [])

  const tableColumns = useMemo<DataTableColumn<StaffMemberItem>[]>(() => {
    const baseColumns: DataTableColumn<StaffMemberItem>[] = [
      {
        id: "fullName",
        header: "Staff Member",
        sortable: true,
        cell: (row) => (
          <div className="flex items-center gap-3">
            <InitialsAvatar name={row.fullName} />
            <button
              type="button"
              onClick={() => setViewingStaff(row)}
              className="text-left font-semibold text-on-surface transition-colors hover:text-primary hover:underline"
            >
              {row.fullName}
            </button>
          </div>
        ),
      },
      {
        id: "jobTitle",
        header: "Job Title",
        sortable: true,
        cell: (row) => (
          <span className="text-sm text-on-surface-variant">
            {row.jobTitle ?? "—"}
          </span>
        ),
      },
      {
        id: "contact",
        header: "Contact",
        cell: (row) => (
          <div className="space-y-0.5 text-xs text-on-surface-variant">
            <p className="break-all">{row.email ?? "No email on file"}</p>
            <p>{row.phone ?? "No phone on file"}</p>
          </div>
        ),
      },
      {
        id: "login",
        header: "Account",
        cell: (row) => (
          <Badge variant={row.userId !== null ? "info" : "default"}>
            {row.userId !== null ? "Login linked" : "No login"}
          </Badge>
        ),
      },
      {
        id: "status",
        header: "Status",
        cell: (row) => (
          <Badge variant={row.isActive ? "success" : "default"} dot>
            {row.isActive ? "Active" : "Inactive"}
          </Badge>
        ),
      },
      {
        id: "actions",
        header: "Actions",
        align: "right",
        cell: (row) => (
          <div className="flex flex-wrap items-center justify-end gap-1.5">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setViewingStaff(row)}
            >
              Profile
            </Button>
            {canManage && (
              <>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => handleOpenEdit(row)}
                >
                  Edit
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setPendingStatusTarget(row)}
                >
                  {row.isActive ? "Deactivate" : "Reactivate"}
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setPendingDeleteTarget(row)}
                >
                  Delete
                </Button>
              </>
            )}
          </div>
        ),
      },
    ]

    return baseColumns
  }, [canManage, handleOpenEdit])

  const activeCount = items.filter(item => item.isActive).length
  const scope = totalCount > items.length ? " on page" : ""

  return (
    <PageContainer className="space-y-6 py-6">
      <PageHeader
        eyebrow="Resource Management"
        title="Staff Directory"
        description="Manage team profiles, service assignments, weekly hours, and availability exceptions."
        actions={
          canManage ? (
            <Button
              type="button"
              variant="primary"
              size="md"
              onClick={handleOpenCreate}
            >
              Add Staff Member
            </Button>
          ) : undefined
        }
      />

      {!loading && !loadError && (
        <CatalogSummary metrics={[
          { label: hasActiveFilters ? "Matching staff" : "Total staff", value: totalCount, icon: "staff" },
          { label: "Active" + scope, value: activeCount, icon: "team" },
          { label: "Inactive" + scope, value: items.length - activeCount, icon: "inactive" },
          { label: "Login linked" + scope, value: items.filter(item => item.userId !== null).length, icon: "linked" },
        ]} />
      )}

      {mutationError && (
        <Alert
          variant="error"
          title="Action could not be completed"
          description={mutationError}
        />
      )}

      {/* Search, Filter, Sort & View Mode Bar */}
      <div className="flex flex-col gap-3 rounded-card border border-outline-variant/60 bg-surface p-4 shadow-[var(--shadow-card)] xl:flex-row xl:items-end xl:justify-between">
        <form
          onSubmit={handleSearchSubmit}
          className="flex flex-1 flex-wrap items-end gap-2"
        >
          <div className="min-w-0 basis-52 grow">
            <Input
              label="Search Staff"
              name="staffSearch"
              type="search"
              placeholder="Search by name, email, or job title..."
              value={searchInput}
              onChange={(event) => setSearchInput(event.target.value)}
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
              variant={viewMode === "cards" ? "primary" : "outline"}
              size="sm"
              onClick={() => setViewMode("cards")}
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

      {/* Main Directory Content */}
      {loading ? (
        <LoadingState
          variant="skeleton"
          title="Loading staff directory..."
          size="md"
        />
      ) : loadError ? (
        <Alert
          variant="error"
          title="Unable to load staff directory"
          description={loadError}
          actionLabel="Retry"
          onAction={refreshList}
        />
      ) : items.length === 0 ? (
        <EmptyState
          title={
            hasActiveFilters
              ? "No matching staff members"
              : "No staff members added yet"
          }
          description={
            hasActiveFilters
              ? "Try adjusting your search keywords or status filter."
              : "Add your team members—even those without login accounts—to assign services and configure working hours."
          }
          actionLabel={
            hasActiveFilters
              ? "Clear Filters"
              : canManage
                ? "Add Staff Member"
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
          {viewMode === "cards" ? (
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
              {items.map((staff) => (
                <StaffCard
                  key={staff.id}
                  id={staff.id}
                  name={staff.fullName}
                  role={staff.jobTitle ?? "Staff member"}
                  email={staff.email ?? undefined}
                  phone={staff.phone ?? undefined}
                  status={staff.isActive ? "active" : "inactive"}
                  availabilityLabel={
                    staff.userId !== null
                      ? "Workspace login linked"
                      : "Bookable staff (no login)"
                  }
                  onView={handleOpenViewById}
                  onEdit={canManage ? handleOpenEditById : undefined}
                  onToggleStatus={
                    canManage ? handleRequestToggleById : undefined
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
              ariaLabel="Staff directory table"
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
              itemLabel="staff members"
            />
          )}
        </>
      )}

      {/* Create / Edit Staff Modal */}
      {isFormOpen && businessId && (
        <StaffFormModal
          key={editingStaff?.id ?? "new-staff"}
          isOpen={isFormOpen}
          businessId={businessId}
          staffMember={editingStaff}
          onClose={() => {
            setIsFormOpen(false)
            setEditingStaff(null)
          }}
          onSaved={handleSavedStaff}
        />
      )}

      {/* Staff Profile & Module 3 Management Modal */}
      {viewingStaff && businessId && (
        <StaffProfileModal
          key={viewingStaff.id}
          isOpen={true}
          businessId={businessId}
          businessTimeZone={currentWorkspace?.timeZone}
          staffMember={viewingStaff}
          canManage={canManage}
          onClose={() => setViewingStaff(null)}
          onEdit={(staff) => handleOpenEdit(staff)}
          onToggleStatus={(staff) => setPendingStatusTarget(staff)}
          onInviteToWorkspace={handleInviteToWorkspace}
        />
      )}

      {/* Deactivate / Reactivate Confirmation Dialog */}
      <ConfirmationDialog
        isOpen={pendingStatusTarget !== null}
        onClose={() => !mutating && setPendingStatusTarget(null)}
        onConfirm={() => void handleConfirmToggleStatus()}
        variant={pendingStatusTarget?.isActive ? "danger" : "default"}
        title={
          pendingStatusTarget?.isActive
            ? `Deactivate "${pendingStatusTarget.fullName}"?`
            : `Reactivate "${pendingStatusTarget?.fullName ?? ""}"?`
        }
        description={
          pendingStatusTarget?.isActive
            ? "Deactivated staff members are hidden from public booking availability while preserving past appointments and schedules."
            : "Reactivating this staff member makes them eligible for service assignments and bookings again."
        }
        confirmText={pendingStatusTarget?.isActive ? "Deactivate" : "Reactivate"}
        loading={mutating}
      />

      {/* Delete Staff Confirmation Dialog */}
      <ConfirmationDialog
        isOpen={pendingDeleteTarget !== null}
        onClose={() => !mutating && setPendingDeleteTarget(null)}
        onConfirm={() => void handleConfirmDelete()}
        variant="danger"
        title={`Remove "${pendingDeleteTarget?.fullName ?? ""}"?`}
        description="If this staff member has existing appointments, schedules, or service assignments, they will be safely deactivated instead of permanently deleted."
        confirmText="Remove Staff"
        loading={mutating}
      />

      <Toast
        isOpen={toast !== null}
        variant={toast?.variant ?? "info"}
        title={toast?.title ?? ""}
        message={toast?.message ?? ""}
        onClose={() => setToast(null)}
      />
    </PageContainer>
  )
}

export default StaffPage

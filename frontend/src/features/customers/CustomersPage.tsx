import { useEffect, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import PageHeader from "../../components/layout/PageHeader"
import { FadeIn, StaggerItem, StaggerList } from "../../components/motion"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import DataTable, { type DataTableColumn } from "../../components/ui/DataTable"
import EmptyState from "../../components/ui/EmptyState"
import InitialsAvatar from "../../components/ui/InitialsAvatar"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Pagination from "../../components/ui/Pagination"
import Toast from "../../components/ui/Toast"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import { formatTimestampDate } from "../../lib/format"
import type { PagedResponse } from "../../types/api"
import CustomerProfileModal from "./CustomerProfileModal"
import { listBusinessCustomers, type BusinessCustomerResponse } from "./customersApi"

export default function CustomersPage() {
  const { businessId } = useParams()
  const { workspaces, isLoading, error, reloadWorkspaces } = useWorkspace()
  const workspace = workspaces.find(item => item.id === businessId)

  if (isLoading) return <LoadingState message="Checking workspace access…" />
  if (error) {
    return <Alert variant="error" title="Could not verify workspace access" actionLabel="Retry" onAction={reloadWorkspaces} />
  }
  if (!workspace || (workspace.role !== "owner" && workspace.role !== "admin")) {
    return (
      <div className="py-6">
        <EmptyState iconName="lock" title="Customer directory restricted"
          description="Only workspace owners and admins can manage customers." />
      </div>
    )
  }

  return <Directory key={workspace.id} businessId={workspace.id} timeZone={workspace.timeZone} />
}

type Profile = { mode: "create" } | { mode: "view" | "edit"; id: string }
type Sort = { columnId: "fullName" | "email" | "createdAt"; direction: "asc" | "desc" }
const defaultSort: Sort = { columnId: "fullName", direction: "asc" }

function exportPage(rows: BusinessCustomerResponse[]) {
  const cell = (value: string | null) => {
    const text = value ?? ""
    // Quote CSV fields and prevent spreadsheet formulas in user-entered values.
    const safe = /^[\s]*[=+@-]/.test(text) ? "'" + text : text
    return '"' + safe.replaceAll('"', '""') + '"'
  }
  const lines = rows.map(row => [
    row.fullName, row.email, row.phone, row.userId ? "Registered" : "Guest", row.createdAtUtc,
  ].map(cell).join(","))
  const csv = ["Customer,Email,Phone,Type,Customer since (UTC)", ...lines].join("\r\n")
  const link = document.createElement("a")
  link.href = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }))
  link.download = "customer-page.csv"
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 1000)
}

function Directory({ businessId, timeZone }: { businessId: string; timeZone: string }) {
  const navigate = useNavigate()
  const [input, setInput] = useState("")
  const [query, setQuery] = useState({ search: "", page: 1, pageSize: 10, sort: defaultSort, revision: 0 })
  const [result, setResult] = useState<{
    query: typeof query
    data?: PagedResponse<BusinessCustomerResponse>
    error?: string
  }>()
  const [profile, setProfile] = useState<Profile | null>(null)
  const [notice, setNotice] = useState("")

  useEffect(() => {
    const search = input.trim()
    if (search === query.search) return
    const timer = window.setTimeout(() => {
      setQuery(prev => ({ ...prev, search, page: 1 }))
    }, 300)
    return () => window.clearTimeout(timer)
  }, [input, query.search])

  useEffect(() => {
    const controller = new AbortController()
    const { page, pageSize, search, sort } = query
    listBusinessCustomers(businessId, {
      page, pageSize, search, sortBy: sort.columnId, sortDirection: sort.direction,
    }, controller.signal).then(data => {
      if (controller.signal.aborted) return
      // An edit can move the last matching customer off the last page.
      if (page > Math.max(1, data.totalPages)) {
        setQuery(prev => ({ ...prev, page: Math.max(1, data.totalPages) }))
        return
      }
      setResult({ query, data })
    }).catch(error => {
      if (controller.signal.aborted) return
      setResult({
        query,
        error: isApiError(error) && error.status === 403
          ? "You do not have permission to browse these customers."
          : "Could not load customers. Please try again.",
      })
    })
    return () => controller.abort()
  }, [businessId, query])

  const current = result?.query === query ? result : undefined
  const data = current?.data
  const refresh = () => setQuery(prev => ({ ...prev, revision: prev.revision + 1 }))
  const add = () => setProfile({ mode: "create" })
  const clear = () => {
    setInput("")
    setQuery(prev => ({ ...prev, search: "", page: 1 }))
  }
  const openHistory = (id: string) => navigate(`/b/${encodeURIComponent(businessId)}/customers/${encodeURIComponent(id)}`)
  const columns: DataTableColumn<BusinessCustomerResponse>[] = [
    {
      id: "fullName", header: "Customer", sortable: true, minWidth: "190px",
      cell: row => (
        <div className="flex items-center gap-3">
          <InitialsAvatar name={row.fullName} />
          <span className="font-semibold [overflow-wrap:anywhere]">{row.fullName}</span>
        </div>
      ),
    },
    {
      id: "email", header: "Contact information", sortable: true, minWidth: "180px",
      cell: row => (
        <div className="space-y-1 [overflow-wrap:anywhere]">
          {row.email && <p>{row.email}</p>}
          {row.phone && <p className="text-on-surface-variant tabular-nums">{row.phone}</p>}
          {!row.email && !row.phone && <span className="text-on-surface-variant">No contact details</span>}
        </div>
      ),
    },
    {
      id: "type", header: "Type",
      cell: row => <Badge variant={row.userId ? "info" : "default"} dot>{row.userId ? "Registered" : "Guest"}</Badge>,
    },
    {
      id: "createdAt", header: "Customer since", sortable: true,
      cell: row => <time dateTime={row.createdAtUtc} className="whitespace-nowrap tabular-nums">
        {formatTimestampDate(row.createdAtUtc, { timeZone })}
      </time>,
    },
    {
      id: "actions", header: "Actions", align: "right",
      cell: row => (
        <div className="flex flex-wrap justify-end gap-2">
          <Button size="sm" variant="outline" onClick={() => setProfile({ mode: "view", id: row.id })}>View</Button>
          <Button size="sm" variant="outline" onClick={() => setProfile({ mode: "edit", id: row.id })}>Edit</Button>
          <Button size="sm" variant="outline"
            onClick={() => openHistory(row.id)}>
            History
          </Button>
        </div>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      <PageHeader eyebrow="Resource management" title="Customers"
        description="Manage customer profiles, contact details and private notes."
        actions={<div className="flex flex-wrap gap-2">
          <Button variant="outline" disabled={!data?.items.length} onClick={() => data && exportPage(data.items)}>Export page CSV</Button>
          <Button onClick={add}>+ Add Customer</Button>
        </div>} />
      <FadeIn className="space-y-4">
        <StaggerList className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          {[
            [query.search ? "Matching customers" : "Total customers", data?.totalCount, "group"],
            ["Registered on page", data?.items.filter(row => row.userId).length, "person_check"],
            ["Guests on page", data?.items.filter(row => !row.userId).length, "person"],
            ["With email on page", data?.items.filter(row => row.email).length, "mail"],
          ].map(([label, count, icon]) => (
            <StaggerItem key={label}>
              <div className="rounded-card border border-outline-variant/80 bg-surface p-4 shadow-[var(--shadow-card)]">
                <p className="flex items-start justify-between gap-1 text-sm text-on-surface-variant">
                  {label}<span aria-hidden="true" className="material-symbols-outlined rounded-control bg-primary-soft p-1 text-primary">{icon}</span>
                </p>
                <p className="mt-1 text-2xl font-semibold tabular-nums">{count ?? "—"}</p>
              </div>
            </StaggerItem>
          ))}
        </StaggerList>
        <Card variant="outlined" padding="md" className="flex flex-wrap items-center gap-3">
          <div className="min-w-0 grow basis-64">
            <Input type="search" name="customerSearch" aria-label="Search customers" maxLength={200}
              placeholder="Search by name, email or phone" value={input}
              leadingIcon={<span aria-hidden="true" className="material-symbols-outlined">search</span>}
              onChange={event => setInput(event.target.value)} />
          </div>
          <select aria-label="Sort customers" className="min-h-11 max-w-full rounded-control border border-outline-variant bg-surface px-3 text-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
            value={query.sort.columnId + ":" + query.sort.direction}
            onChange={event => {
              const [columnId, direction] = event.target.value.split(":") as [Sort["columnId"], Sort["direction"]]
              setQuery(prev => ({ ...prev, page: 1, sort: { columnId, direction } }))
            }}>
            <option value="fullName:asc">Name A–Z</option><option value="fullName:desc">Name Z–A</option>
            <option value="createdAt:desc">Recently added</option><option value="createdAt:asc">Oldest first</option>
            <option value="email:asc">Email A–Z</option><option value="email:desc">Email Z–A</option>
          </select>
          {input && <Button variant="outline" onClick={clear}>Clear</Button>}
          {data && <Badge variant="info">{data.totalCount} {query.search ? "matching " : ""}customer{data.totalCount === 1 ? "" : "s"}</Badge>}
        </Card>
        {current?.error ? (
          <Alert variant="error" title={current.error} actionLabel="Retry" onAction={refresh} />
        ) : (
          <><h2 className="sr-only">Customer directory</h2>
          <DataTable columns={columns} data={data?.items ?? []} getRowKey={row => row.id}
            ariaLabel="Customers" loading={!current} manualSorting sortState={query.sort}
            onSortChange={next => {
              const id = next?.columnId
              const sort: Sort = next && (id === "fullName" || id === "email" || id === "createdAt")
                ? { columnId: id, direction: next.direction } : defaultSort
              setQuery(prev => ({ ...prev, sort, page: 1 }))
            }}
            onRowClick={row => openHistory(row.id)}
            emptyState={<EmptyState iconName={query.search ? "search_off" : "group"}
              title={query.search ? "No matching customers" : "No customers yet"}
              description={query.search ? "Try another name, email or phone number." : "Add a customer to start your directory."}
              actionLabel={query.search ? "Clear search" : "Add Customer"}
              onAction={query.search ? clear : add} />} /></>
        )}
        {data && data.totalCount > 0 && (
          <Pagination currentPage={data.page} pageSize={data.pageSize} totalCount={data.totalCount}
            totalPages={data.totalPages} pageSizeOptions={[10, 20, 50, 100]} showPageSizeSelector
            showResultsSummary itemLabel="customers"
            onPageChange={page => setQuery(prev => ({ ...prev, page }))}
            onPageSizeChange={pageSize => setQuery(prev => ({ ...prev, pageSize, page: 1 }))} />
        )}
      </FadeIn>
      {profile && (
        <CustomerProfileModal businessId={businessId} timeZone={timeZone}
          customerId={profile.mode === "create" ? undefined : profile.id}
          initialMode={profile.mode} onClose={() => setProfile(null)}
          onSaved={() => {
            setNotice(profile.mode === "create" ? "Customer created" : "Customer updated")
            setProfile(null)
            refresh()
          }} />
      )}
      <Toast isOpen={Boolean(notice)} variant="success" message={notice} onClose={() => setNotice("")} />
    </div>
  )
}

import { useEffect, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import { FadeIn } from "../../components/motion"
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
      <PageContainer>
        <EmptyState iconName="lock" title="Customer directory restricted"
          description="Only workspace owners and admins can manage customers." />
      </PageContainer>
    )
  }

  return <Directory key={workspace.id} businessId={workspace.id} timeZone={workspace.timeZone} />
}

type Profile = { mode: "create" } | { mode: "view" | "edit"; id: string }
type Sort = { columnId: "fullName" | "email" | "createdAt"; direction: "asc" | "desc" }
const defaultSort: Sort = { columnId: "fullName", direction: "asc" }

function Directory({ businessId, timeZone }: { businessId: string; timeZone: string }) {
  const navigate = useNavigate()
  const [input, setInput] = useState("")
  const [query, setQuery] = useState({ search: "", page: 1, pageSize: 20, sort: defaultSort, revision: 0 })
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
      id: "email", header: "Email / phone", sortable: true, minWidth: "180px",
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
      id: "createdAt", header: "Created", sortable: true,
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
            onClick={() => navigate(`/b/${encodeURIComponent(businessId)}/customers/${encodeURIComponent(row.id)}`)}>
            History
          </Button>
        </div>
      ),
    },
  ]

  return (
    <PageContainer className="space-y-6 py-6">
      <PageHeader eyebrow="Resource management" title="Customers"
        description="Manage customer profiles, contact details and private notes."
        actions={<Button onClick={add}>+ Add Customer</Button>} />
      <FadeIn className="space-y-4">
        <Card variant="outlined" padding="md" className="flex flex-wrap items-center gap-3">
          <div className="min-w-0 grow basis-64">
            <Input type="search" name="customerSearch" aria-label="Search customers" maxLength={200}
              placeholder="Search by name, email or phone" value={input}
              leadingIcon={<span aria-hidden="true" className="material-symbols-outlined">search</span>}
              onChange={event => setInput(event.target.value)} />
          </div>
          {input && <Button variant="outline" onClick={clear}>Clear</Button>}
          {data && <Badge variant="info">{data.totalCount} {query.search ? "matching " : ""}customer{data.totalCount === 1 ? "" : "s"}</Badge>}
        </Card>
        {current?.error ? (
          <Alert variant="error" title={current.error} actionLabel="Retry" onAction={refresh} />
        ) : (
          <DataTable columns={columns} data={data?.items ?? []} getRowKey={row => row.id}
            ariaLabel="Customers" loading={!current} manualSorting sortState={query.sort}
            onSortChange={next => {
              const id = next?.columnId
              const sort: Sort = next && (id === "fullName" || id === "email" || id === "createdAt")
                ? { columnId: id, direction: next.direction } : defaultSort
              setQuery(prev => ({ ...prev, sort, page: 1 }))
            }}
            onRowClick={row => setProfile({ mode: "view", id: row.id })}
            emptyState={<EmptyState iconName={query.search ? "search_off" : "group"}
              title={query.search ? "No matching customers" : "No customers yet"}
              description={query.search ? "Try another name, email or phone number." : "Add a customer to start your directory."}
              actionLabel={query.search ? "Clear search" : "Add Customer"}
              onAction={query.search ? clear : add} />} />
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
    </PageContainer>
  )
}

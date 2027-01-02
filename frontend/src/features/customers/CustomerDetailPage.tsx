import { useEffect, useState } from "react"
import { useLocation, useNavigate, useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import { FadeIn } from "../../components/motion"
import Alert from "../../components/ui/Alert"
import AppointmentCard from "../../components/ui/AppointmentCard"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import EmptyState from "../../components/ui/EmptyState"
import InitialsAvatar from "../../components/ui/InitialsAvatar"
import LoadingState from "../../components/ui/LoadingState"
import Pagination from "../../components/ui/Pagination"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import { formatMoney, formatTimestampDate, formatTimestampTime } from "../../lib/format"
import type { PagedResponse } from "../../types/api"
import { toUiAppointmentStatus, type AppointmentListItem } from "../appointments/appointmentsApi"
import { getBusinessCustomer, listCustomerAppointments, type BusinessCustomerResponse } from "./customersApi"

export default function CustomerDetailPage() {
  const { businessId, customerId } = useParams()
  const { workspaces, isLoading, error, reloadWorkspaces } = useWorkspace()
  const workspace = workspaces.find(item => item.id === businessId)

  if (isLoading) return <LoadingState message="Checking workspace access…" />
  if (error) {
    return <Alert variant="error" title="Could not verify workspace access" actionLabel="Retry" onAction={reloadWorkspaces} />
  }
  if (!workspace || !customerId || !["owner", "admin", "staff"].includes(workspace.role)) {
    return <EmptyState iconName="lock" title="Customer history unavailable"
      description="Check that you have access to this workspace." />
  }

  return <CustomerHistory key={`${workspace.id}:${customerId}:${workspace.role}`}
    businessId={workspace.id} customerId={customerId} staff={workspace.role === "staff"} />
}

type HistoryProps = { businessId: string; customerId: string; staff: boolean }
type HistoryResult =
  | { data: PagedResponse<AppointmentListItem>; profile?: BusinessCustomerResponse }
  | { error: string; retryable: boolean }

function CustomerHistory({ businessId, customerId, staff }: HistoryProps) {
  const navigate = useNavigate()
  const { state } = useLocation()
  const base = `/b/${encodeURIComponent(businessId)}`
  const origin = state?.fromAppointmentId
  const fromAppointment = typeof origin === "string" &&
    /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(origin)
  const back = fromAppointment ? `appointments/${origin}` : staff ? "appointments" : "customers"
  const [page, setPage] = useState(1)
  const [attempt, setAttempt] = useState(0)
  const [result, setResult] = useState<HistoryResult>()

  useEffect(() => {
    const controller = new AbortController()
    const { signal } = controller
    async function load() {
      try {
        // Staff must never request the management profile, even on direct URL entry.
        const [data, profile] = await Promise.all([
          listCustomerAppointments(businessId, customerId, {
            page, pageSize: 10, sortBy: "startsAtUtc", sortDirection: "desc",
          }, signal),
          staff ? undefined : getBusinessCustomer(businessId, customerId, signal),
        ])
        if (signal.aborted) return
        // Reassignment can remove the last visible appointment on a later page.
        if (page > 1 && page > data.totalPages) {
          setPage(Math.max(1, data.totalPages))
          return
        }
        setResult({ data, profile })
      } catch (error) {
        if (signal.aborted) return
        const unavailable = isApiError(error) && [403, 404].includes(error.status)
        setResult({
          error: unavailable ? "Customer history is unavailable in this workspace." : "Could not load appointment history.",
          retryable: !unavailable,
        })
      }
    }
    void load()
    return () => controller.abort()
  }, [businessId, customerId, staff, page, attempt])

  const history = result && "data" in result ? result : undefined
  const data = history?.data
  const profile = history?.profile
  const customer = profile ?? data?.items[0]?.customer

  return (
    <PageContainer className="space-y-6 py-6">
      <Button variant="outline" size="sm" onClick={() => navigate(`${base}/${back}`)}>
        <span className="material-symbols-outlined" aria-hidden="true">arrow_back</span>
        Back to {fromAppointment ? "Appointment" : staff ? "Appointments" : "Customers"}
      </Button>
      <PageHeader eyebrow="Resource management" title="Customer Details"
        description={staff ? "Only appointments assigned to you are shown." : "Past and upcoming appointments in this workspace."} />

      {!result && <LoadingState message="Loading customer history…" />}
      {result && "error" in result && (
        <Alert variant="error" title={result.error}
          actionLabel={result.retryable ? "Retry" : undefined}
          onAction={() => { setResult(undefined); setAttempt(value => value + 1) }} />
      )}
      {customer && (
        <FadeIn>
          <Card variant="outlined" padding="lg" className="flex flex-wrap items-center gap-5 [overflow-wrap:anywhere]">
            <InitialsAvatar name={customer.fullName} />
            <div className="min-w-0 grow basis-48 space-y-1">
              <h2 className="text-lg font-semibold">{customer.fullName}</h2>
              {profile && <Badge variant={profile.userId ? "info" : "default"} dot>
                {profile.userId ? "Registered" : "Guest"}
              </Badge>}
            </div>
            <dl className="grid min-w-0 grow basis-80 gap-4 text-sm sm:grid-cols-2">
              <div><dt className="text-on-surface-variant">Email</dt><dd>{customer.email ?? "Not provided"}</dd></div>
              <div><dt className="text-on-surface-variant">Phone</dt><dd>{customer.phone ?? "Not provided"}</dd></div>
            </dl>
          </Card>
        </FadeIn>
      )}
      {data && (
        <section className="space-y-4" aria-labelledby="history-title">
          <div className="flex items-center gap-3">
            <h2 id="history-title" className="text-lg font-semibold">Appointment History</h2>
            <Badge variant="default">{data.totalCount}</Badge>
          </div>
          {data.totalCount === 0 ? (
            <EmptyState iconName="event_busy" title={staff ? "No visible appointments" : "No appointments yet"}
              description={staff ? "No appointments are available to you for this customer."
                : "This customer has no appointments with this business."} />
          ) : (
            <>
              <div className="grid gap-4 lg:grid-cols-2">
                {data.items.map(item => (
                  <HistoryCard key={item.id} item={item}
                    onView={id => navigate(`${base}/appointments/${encodeURIComponent(id)}`)} />
                ))}
              </div>
              <Pagination currentPage={data.page} pageSize={data.pageSize} totalCount={data.totalCount}
                totalPages={data.totalPages} showResultsSummary itemLabel="appointments"
                onPageChange={next => { if (next !== page) { setResult(undefined); setPage(next) } }} />
            </>
          )}
        </section>
      )}
    </PageContainer>
  )
}

function HistoryCard({ item, onView }: { item: AppointmentListItem; onView: (id: string) => void }) {
  const options = { timeZone: item.businessTimeZoneId }
  const services = [...item.services].sort((a, b) => a.sequenceOrder - b.sequenceOrder)
  return (
    <AppointmentCard id={item.id} customerName={item.customer.fullName}
      services={services.map(segment => ({
        name: `${segment.serviceName} · ${segment.durationMinutes} min · ${formatMoney(segment.unitPrice)}`,
        staffName: segment.staffName,
      }))}
      date={formatTimestampDate(item.startsAtUtc, options)}
      startTime={formatTimestampTime(item.startsAtUtc, options)}
      endTime={formatTimestampTime(item.endsAtUtc, options)}
      status={toUiAppointmentStatus(item.status)}
      totalAmount={item.totalAmount.amount} currency={item.totalAmount.currency}
      onView={onView} />
  )
}

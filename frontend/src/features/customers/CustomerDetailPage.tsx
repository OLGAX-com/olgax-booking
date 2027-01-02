import { lazy, Suspense, useEffect, useState } from "react"
import { useLocation, useNavigate, useParams } from "react-router-dom"
import { FadeIn } from "../../components/motion"
import Alert from "../../components/ui/Alert"
import AppointmentStatus from "../../components/ui/AppointmentStatus"
import CustomerProfileModal from "./CustomerProfileModal"
import { formatShortReference } from "../payments/paymentsApi"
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

const CreateAppointmentModal = lazy(() => import("../appointments/CreateAppointmentModal"))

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
    timeZone={workspace.timeZone} businessId={workspace.id} customerId={customerId} staff={workspace.role === "staff"} />
}

type HistoryProps = { businessId: string; customerId: string; staff: boolean; timeZone: string }
type HistoryResult =
  | { data: PagedResponse<AppointmentListItem>; profile?: BusinessCustomerResponse }
  | { error: string; retryable: boolean }

function CustomerHistory({ businessId, customerId, staff, timeZone }: HistoryProps) {
  const navigate = useNavigate()
  const { state } = useLocation()
  const base = `/b/${encodeURIComponent(businessId)}`
  const origin = state?.fromAppointmentId
  const fromAppointment = typeof origin === "string" &&
    /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(origin)
  const back = fromAppointment ? `appointments/${origin}` : staff ? "appointments" : "customers"
  const [action, setAction] = useState<"edit" | "book" | null>(null)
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
    <FadeIn className="space-y-6">
      <Button variant="outline" size="sm" onClick={() => navigate(`${base}/${back}`)}>
        <span className="material-symbols-outlined" aria-hidden="true">arrow_back</span>
        Back to {fromAppointment ? "Appointment" : staff ? "Appointments" : "Customers"}
      </Button>
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="min-w-0 [overflow-wrap:anywhere]">
          <div className="flex flex-wrap items-center gap-3">
            {customer && <InitialsAvatar name={customer.fullName} />}
            <h1 className="text-2xl font-bold tracking-tight">{customer?.fullName ?? "Customer history"}</h1>
            {profile && <Badge variant={profile.userId ? "success" : "default"}>
              {profile.userId ? "Registered" : "Guest"}
            </Badge>}
          </div>
          {customer && <p className="mt-1 text-sm text-on-surface-variant">
            {[customer.email, customer.phone].filter(Boolean).join(" · ") || "No contact details"}
          </p>}
        </div>
        {profile && <div className="flex flex-wrap gap-2">
          <Button variant="outline" onClick={() => setAction("edit")}>Edit Profile</Button>
          <Button onClick={() => setAction("book")}>+ New Appointment</Button>
        </div>}
      </div>
      {!result && <LoadingState message="Loading customer history…" />}
      {result && "error" in result && (
        <Alert variant="error" title={result.error}
          actionLabel={result.retryable ? "Retry" : undefined}
          onAction={() => { setResult(undefined); setAttempt(value => value + 1) }} />
      )}
      {profile && data && (
        <Card variant="outlined" padding="lg" className="space-y-4">
          <h2 className="text-lg font-semibold">Customer Overview &amp; Notes</h2>
          <dl className="grid gap-3 sm:grid-cols-3">
            {[
              ["Total appointments", data.totalCount],
              ["Customer since", formatTimestampDate(profile.createdAtUtc, { timeZone })],
              ["Last profile update", formatTimestampDate(profile.updatedAtUtc, { timeZone })],
            ].map(([label, value]) => (
              <div key={label} className="rounded-control bg-surface-container-low p-4">
                <dt className="text-sm text-on-surface-variant">{label}</dt>
                <dd className="mt-1 font-semibold tabular-nums">{value}</dd>
              </div>
            ))}
          </dl>
          <p className="whitespace-pre-wrap text-sm [overflow-wrap:anywhere]"><strong>Private notes:</strong> {profile.notes || "No notes yet."}</p>
        </Card>
      )}
      {profile && action === "edit" && <CustomerProfileModal initialMode="edit" businessId={businessId}
        timeZone={timeZone} customerId={customerId} onClose={() => setAction(null)}
        onSaved={() => { setAction(null); setAttempt(value => value + 1) }} />}
      {profile && action === "book" && <Suspense fallback={<LoadingState message="Loading booking form…" />}><CreateAppointmentModal isOpen businessId={businessId}
        canBrowseCustomers initialCustomer={profile} onClose={() => setAction(null)}
        onCreated={booking => navigate(`${base}/appointments/${booking.appointmentId}`)} /></Suspense>}
      {data && (
        <Card variant="outlined" padding="lg" className="space-y-4" aria-labelledby="history-title">
          <div className="flex items-center gap-3">
            <h2 id="history-title" className="text-lg font-semibold">Appointment History</h2>
            <Badge variant="default">{data.totalCount}</Badge>
          </div>
          <p className="text-sm text-on-surface-variant">
            {staff && "Only appointments assigned to you are shown. "}Service names, durations and prices reflect the original booking.
          </p>
          {data.totalCount === 0 ? (
            <EmptyState iconName="event_busy" title={staff ? "No visible appointments" : "No appointments yet"}
              description={staff ? "No appointments are available to you for this customer."
                : "This customer has no appointments with this business."} />
          ) : (
            <>
              <div className="grid min-w-0 gap-3">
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
        </Card>
      )}
    </FadeIn>
  )
}

function HistoryCard({ item, onView }: { item: AppointmentListItem; onView: (id: string) => void }) {
  const options = { timeZone: item.businessTimeZoneId }
  const services = [...item.services].sort((a, b) => a.sequenceOrder - b.sequenceOrder)
  return (
    <article className="min-w-0 space-y-2 rounded-card border border-outline-variant/80 bg-surface p-4 text-sm shadow-[var(--shadow-card)] transition-colors hover:border-primary-border [overflow-wrap:anywhere]">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="font-semibold">
          {formatShortReference(item.id, "APT")} · {formatTimestampDate(item.startsAtUtc, options)}, {formatTimestampTime(item.startsAtUtc, options)}
        </h3>
        <AppointmentStatus status={toUiAppointmentStatus(item.status)} />
      </div>
      <ul>
        {services.map(segment => <li key={segment.sequenceOrder}>
          {segment.serviceName} ({segment.durationMinutes} min) — {segment.staffName} · {formatMoney(segment.unitPrice)}
        </li>)}
      </ul>
      <div className="flex flex-wrap items-center justify-between gap-2 border-t border-outline-variant/40 pt-2">
        <span className="tabular-nums">Total {formatMoney(item.totalAmount)}</span>
        <button type="button" className="min-h-9 rounded font-semibold text-primary hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
          onClick={() => onView(item.id)}>View Appointment Details →</button>
      </div>
    </article>
  )
}

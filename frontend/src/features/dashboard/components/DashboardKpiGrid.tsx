import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import AppointmentStatus from "../../../components/ui/AppointmentStatus"
import { formatMoney, mapAppointmentStatusToUi } from "../mappers"
import type {
  ApiAppointmentStatus,
  AppointmentStatusBreakdown,
  BusinessRole,
  DashboardActiveCounts,
  DashboardRevenueSummary,
  RevenueSummaryPeriod,
} from "../types"

interface DashboardKpiGridProps {
  viewerRole: BusinessRole
  todayAppointmentCount: number
  statusBreakdown: AppointmentStatusBreakdown
  activeCounts?: DashboardActiveCounts | null
  settledRevenue?: DashboardRevenueSummary | null
  revenuePeriod: RevenueSummaryPeriod
  onRevenuePeriodChange?: (period: RevenueSummaryPeriod) => void
}

const statusOrder: readonly ApiAppointmentStatus[] = [
  "pending",
  "confirmed",
  "completed",
  "cancelled",
  "noShow",
]

const periodOptions: readonly { value: RevenueSummaryPeriod; label: string }[] =
  [
    { value: "today", label: "Today" },
    { value: "week", label: "Week" },
    { value: "month", label: "Month" },
  ]

/**
 * Displays the Module 5 overview summary KPIs (`M5-F01`), respecting `D2` role
 * visibility so `Staff` members do not see business-wide revenue or admin totals.
 */
function DashboardKpiGrid({
  viewerRole,
  todayAppointmentCount,
  statusBreakdown,
  activeCounts,
  settledRevenue,
  revenuePeriod,
  onRevenuePeriodChange,
}: DashboardKpiGridProps) {
  const isAdminOrOwner = viewerRole === "Owner" || viewerRole === "Admin"
  const activeRevenue = settledRevenue?.[revenuePeriod]

  const kpiCardClass =
    "flex flex-col justify-between gap-3 border border-outline-variant/60 transition-all duration-200 hover:-translate-y-0.5 hover:border-primary/30 hover:shadow-[var(--shadow-dialog)]/25"

  return (
    <section aria-label="Dashboard key metrics" className="space-y-4">
      <div
        className={[
          "grid grid-cols-1 gap-4 sm:grid-cols-2",
          isAdminOrOwner ? "xl:grid-cols-4" : "xl:grid-cols-3",
        ].join(" ")}
      >
        {/* Appointments Today */}
        <Card variant="elevated" padding="md" className={kpiCardClass}>
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm font-medium text-on-surface-variant">
              {isAdminOrOwner ? "Appointments Today" : "My Appointments Today"}
            </span>
            <span
              aria-hidden="true"
              className="flex size-9 items-center justify-center rounded-control bg-primary/10 text-primary ring-1 ring-primary/15"
            >
              <span className="material-symbols-outlined text-[18px]">
                calendar_today
              </span>
            </span>
          </div>
          <p className="text-3xl font-bold tracking-tight tabular-nums text-on-surface">
            {todayAppointmentCount}
          </p>
          <p className="text-xs text-on-surface-variant">
            {isAdminOrOwner
              ? "Scheduled in business timezone"
              : "Assigned to your schedule"}
          </p>
        </Card>

        {/* Pending Requests */}
        <Card variant="elevated" padding="md" className={kpiCardClass}>
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm font-medium text-on-surface-variant">
              Pending Requests
            </span>
            <span
              aria-hidden="true"
              className="flex size-9 items-center justify-center rounded-control bg-amber-50 text-amber-700 ring-1 ring-amber-200/80"
            >
              <span className="material-symbols-outlined text-[18px]">
                schedule
              </span>
            </span>
          </div>
          <div className="flex items-center gap-2.5">
            <p className="text-3xl font-bold tracking-tight tabular-nums text-on-surface">
              {statusBreakdown.pending}
            </p>
            {statusBreakdown.pending > 0 && (
              <Badge variant="warning" size="sm" dot>
                Needs review
              </Badge>
            )}
          </div>
          <p className="text-xs text-on-surface-variant">
            Awaiting confirmation
          </p>
        </Card>

        {/* Completed Today */}
        <Card variant="elevated" padding="md" className={kpiCardClass}>
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm font-medium text-on-surface-variant">
              Completed Today
            </span>
            <span
              aria-hidden="true"
              className="flex size-9 items-center justify-center rounded-control bg-teal-50 text-teal-800 ring-1 ring-teal-200/80"
            >
              <span className="material-symbols-outlined text-[18px]">
                check_circle
              </span>
            </span>
          </div>
          <p className="text-3xl font-bold tracking-tight tabular-nums text-on-surface">
            {statusBreakdown.completed}
          </p>
          <p className="text-xs tabular-nums text-on-surface-variant">
            {statusBreakdown.confirmed} confirmed remaining
          </p>
        </Card>

        {/* Recorded Settled Revenue (Owner / Admin only per D2) */}
        {isAdminOrOwner && (
          <Card variant="elevated" padding="md" className={kpiCardClass}>
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <span
                  aria-hidden="true"
                  className="flex size-7 items-center justify-center rounded-control bg-green-50 text-green-700 ring-1 ring-green-200/80"
                >
                  <span className="material-symbols-outlined text-[16px]">
                    payments
                  </span>
                </span>
                <span className="text-sm font-medium text-on-surface-variant">
                  Settled Payments
                </span>
              </div>
              <div
                role="group"
                aria-label="Revenue summary period"
                className="inline-flex rounded-control border border-outline-variant/80 bg-background p-0.5"
              >
                {periodOptions.map((option) => {
                  const isActive = revenuePeriod === option.value
                  return (
                    <button
                      key={option.value}
                      type="button"
                      onClick={() => onRevenuePeriodChange?.(option.value)}
                      className={[
                        "rounded-[6px] px-2 py-0.5 text-[11px] font-medium transition-colors",
                        isActive
                          ? "bg-primary text-white shadow-xs"
                          : "text-on-surface-variant hover:text-on-surface",
                      ].join(" ")}
                    >
                      {option.label}
                    </button>
                  )
                })}
              </div>
            </div>
            <p className="text-2xl font-bold tracking-tight tabular-nums text-on-surface">
              {formatMoney(activeRevenue)}
            </p>
            <p className="text-xs text-on-surface-variant">
              Recorded succeeded payments ({revenuePeriod})
            </p>
          </Card>
        )}
      </div>

      {/* Status breakdown + active catalog/directory summary strip */}
      <Card
        variant="outlined"
        padding="sm"
        className="border-outline-variant/80 bg-surface"
      >
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex flex-wrap items-center gap-2">
            <span className="mr-1 text-xs font-semibold text-on-surface-variant">
              Today&apos;s status breakdown:
            </span>
            {statusOrder.map((status) => (
              <span
                key={status}
                className="inline-flex items-center gap-1.5 rounded-full border border-outline-variant/60 bg-background/80 px-2.5 py-0.5"
              >
                <AppointmentStatus
                  status={mapAppointmentStatusToUi(status)}
                  size="sm"
                />
                <span className="text-xs font-semibold tabular-nums text-on-surface">
                  {statusBreakdown[status]}
                </span>
              </span>
            ))}
          </div>

          {isAdminOrOwner && activeCounts && (
            <div className="flex flex-wrap items-center gap-2 border-t border-outline-variant/70 pt-2 text-xs text-on-surface-variant lg:border-t-0 lg:pt-0">
              <span className="rounded-control bg-surface-container-low/70 px-2.5 py-1 tabular-nums">
                <strong className="font-semibold text-on-surface">
                  {activeCounts.services}
                </strong>{" "}
                active services
              </span>
              <span className="rounded-control bg-surface-container-low/70 px-2.5 py-1 tabular-nums">
                <strong className="font-semibold text-on-surface">
                  {activeCounts.staffMembers}
                </strong>{" "}
                active staff
              </span>
              <span className="rounded-control bg-surface-container-low/70 px-2.5 py-1 tabular-nums">
                <strong className="font-semibold text-on-surface">
                  {activeCounts.customers}
                </strong>{" "}
                customers
              </span>
            </div>
          )}
        </div>
      </Card>
    </section>
  )
}

export default DashboardKpiGrid

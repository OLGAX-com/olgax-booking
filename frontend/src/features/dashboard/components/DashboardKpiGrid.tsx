import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import { formatMoney } from "../mappers"
import type {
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

const periodOptions: readonly { value: RevenueSummaryPeriod; label: string }[] =
  [
    { value: "today", label: "Today" },
    { value: "week", label: "Week" },
    { value: "month", label: "Month" },
  ]

function formatCount(value: number): string {
  return value > 0 && value < 10 ? `0${value}` : String(value)
}

/**
 * Displays the Module 5 overview summary KPIs (`M5-F01`), matching the crisp
 * 4-card `(D01)` hierarchy while keeping `Staff` revenue visibility restricted (`D2`).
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
    "flex flex-col justify-between gap-3 rounded-2xl border border-outline-variant/70 bg-surface transition-all duration-200 hover:-translate-y-0.5 hover:border-primary/35 hover:shadow-md"

  return (
    <section aria-label="Dashboard key metrics">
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
              className="flex size-8 items-center justify-center rounded-lg border border-primary/15 bg-teal-50/80 text-primary"
            >
              <span className="material-symbols-outlined text-[17px]">
                calendar_today
              </span>
            </span>
          </div>
          <div>
            <p className="text-3xl font-bold tracking-tight tabular-nums text-on-surface">
              {formatCount(todayAppointmentCount)}
            </p>
            <p className="mt-1 text-xs text-on-surface-variant">
              {isAdminOrOwner
                ? "Scheduled for today"
                : "Assigned to your schedule"}
            </p>
          </div>
          <div className="flex items-center gap-1.5 border-t border-outline-variant/50 pt-2.5 text-xs font-medium text-primary">
            <span className="material-symbols-outlined text-[15px]">
              trending_up
            </span>
            <span className="tabular-nums">
              {statusBreakdown.confirmed} confirmed · {statusBreakdown.completed}{" "}
              done
            </span>
          </div>
        </Card>

        {/* Pending Requests */}
        <Card variant="elevated" padding="md" className={kpiCardClass}>
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm font-medium text-on-surface-variant">
              Pending Requests
            </span>
            <span
              aria-hidden="true"
              className="flex size-8 items-center justify-center rounded-lg border border-amber-200/80 bg-amber-50 text-amber-700"
            >
              <span className="material-symbols-outlined text-[17px]">
                schedule
              </span>
            </span>
          </div>
          <div>
            <div className="flex items-center gap-2.5">
              <p className="text-3xl font-bold tracking-tight tabular-nums text-on-surface">
                {formatCount(statusBreakdown.pending)}
              </p>
              {statusBreakdown.pending > 0 && (
                <Badge variant="warning" size="sm">
                  Action needed
                </Badge>
              )}
            </div>
            <p className="mt-1 text-xs text-on-surface-variant">
              Awaiting confirmation
            </p>
          </div>
          <div className="flex items-center gap-1.5 border-t border-outline-variant/50 pt-2.5 text-xs font-medium text-amber-700">
            <span className="material-symbols-outlined text-[15px]">
              priority_high
            </span>
            <span>
              {statusBreakdown.pending > 0
                ? "Needs confirmation review"
                : "All caught up"}
            </span>
          </div>
        </Card>

        {/* Completed Today */}
        <Card variant="elevated" padding="md" className={kpiCardClass}>
          <div className="flex items-center justify-between gap-2">
            <span className="text-sm font-medium text-on-surface-variant">
              Completed Today
            </span>
            <span
              aria-hidden="true"
              className="flex size-8 items-center justify-center rounded-lg border border-emerald-200/80 bg-emerald-50 text-emerald-700"
            >
              <span className="material-symbols-outlined text-[17px]">
                check_circle
              </span>
            </span>
          </div>
          <div>
            <p className="text-3xl font-bold tracking-tight tabular-nums text-on-surface">
              {formatCount(statusBreakdown.completed)}
            </p>
            <p className="mt-1 text-xs text-on-surface-variant">
              Appointments completed
            </p>
          </div>
          <div className="flex items-center gap-1.5 border-t border-outline-variant/50 pt-2.5 text-xs font-medium text-emerald-700">
            <span className="material-symbols-outlined text-[15px]">
              verified
            </span>
            <span className="tabular-nums">
              {todayAppointmentCount > 0
                ? `${Math.round((statusBreakdown.completed / todayAppointmentCount) * 100)}% daily fulfillment`
                : "Ready for today"}
            </span>
          </div>
        </Card>

        {/* Recorded Revenue Collected (Owner / Admin only per D2) */}
        {isAdminOrOwner && (
          <Card variant="elevated" padding="md" className={kpiCardClass}>
            <div className="flex items-center justify-between gap-2">
              <span className="text-sm font-medium text-on-surface-variant">
                Revenue Collected
              </span>
              <div
                role="group"
                aria-label="Revenue summary period"
                className="inline-flex rounded-lg border border-outline-variant/80 bg-background p-0.5"
              >
                {periodOptions.map((option) => {
                  const isActive = revenuePeriod === option.value
                  return (
                    <button
                      key={option.value}
                      type="button"
                      onClick={() => onRevenuePeriodChange?.(option.value)}
                      className={[
                        "rounded-[6px] px-1.5 py-0.5 text-[10px] font-semibold transition-colors",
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
            <div>
              <p className="text-2xl font-bold tracking-tight tabular-nums text-on-surface">
                {formatMoney(activeRevenue)}
              </p>
              <p className="mt-1 text-xs text-on-surface-variant">
                Payments recorded ({revenuePeriod})
              </p>
            </div>
            <div className="flex items-center gap-1.5 border-t border-outline-variant/50 pt-2.5 text-xs text-on-surface-variant">
              <span className="material-symbols-outlined text-[15px] text-primary">
                storefront
              </span>
              <span className="truncate tabular-nums">
                {activeCounts
                  ? `${activeCounts.services} services · ${activeCounts.staffMembers} staff · ${activeCounts.customers} clients`
                  : "Verified settled receipts"}
              </span>
            </div>
          </Card>
        )}
      </div>
    </section>
  )
}

export default DashboardKpiGrid

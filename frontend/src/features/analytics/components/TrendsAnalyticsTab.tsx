import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import DataTable, { type DataTableColumn } from "../../../components/ui/DataTable"
import EmptyState from "../../../components/ui/EmptyState"
import Select from "../../../components/ui/Select"
import { formatCurrency } from "../../../lib/format"
import type {
  AnalyticsGranularity,
  AnalyticsTrendPoint,
  AnalyticsTrendsResponse,
} from "../types"

interface TrendsAnalyticsTabProps {
  data: AnalyticsTrendsResponse
  granularity: AnalyticsGranularity
  onGranularityChange: (granularity: AnalyticsGranularity) => void
  loading?: boolean
}

function TrendBarChart({
  title,
  subtitle,
  points,
  getValue,
  formatValue,
  barColorClass,
}: {
  title: string
  subtitle: string
  points: readonly AnalyticsTrendPoint[]
  getValue: (point: AnalyticsTrendPoint) => number
  formatValue: (value: number) => string
  barColorClass: string
}) {
  const maxValue = Math.max(1, ...points.map((point) => Math.max(0, getValue(point))))

  return (
    <Card variant="outlined" padding="md" className="min-w-0 tabular-nums shadow-[var(--shadow-card)]">
      <div className="mb-4 flex items-start justify-between gap-2">
        <div>
          <h3 className="text-base font-semibold text-on-surface">{title}</h3>
          <p className="text-xs text-on-surface-variant">{subtitle}</p>
        </div>
        <Badge variant="default">{points.length} periods</Badge>
      </div>

      <div className="overflow-x-auto pb-2">
        <div
          className="flex h-48 items-end gap-2"
          style={{ minWidth: `${Math.max(points.length * 42, 320)}px` }}
        >
          {points.map((point) => {
            const raw = Math.max(0, getValue(point))
            const heightPercent = Math.max(raw > 0 ? 8 : 2, (raw / maxValue) * 100)
            return (
              <div
                key={point.bucketStart}
                className="flex flex-1 flex-col items-center gap-1.5"
                title={`${point.label}: ${formatValue(raw)}`}
              >
                <span className="text-[11px] font-medium tabular-nums text-on-surface-variant">
                  {raw > 0 ? formatValue(raw) : "0"}
                </span>
                <div className="flex h-32 w-full items-end justify-center rounded-sm bg-surface-container-low px-1">
                  <div
                    className={`w-full max-w-[32px] rounded-t-sm transition-all ${barColorClass}`}
                    style={{ height: `${heightPercent}%` }}
                  />
                </div>
                <span className="max-w-full truncate text-[11px] text-on-surface-variant">
                  {point.label}
                </span>
              </div>
            )
          })}
        </div>
      </div>
    </Card>
  )
}

function TrendsAnalyticsTab({
  data,
  granularity,
  onGranularityChange,
  loading = false,
}: TrendsAnalyticsTabProps) {
  const hasActivity = data.points.some(
    (point) => point.appointmentCount > 0 || point.settledRevenue > 0,
  )

  const columns: DataTableColumn<AnalyticsTrendPoint>[] = [
    {
      id: "period",
      header: "Period",
      accessorKey: "bucketStart",
      sortable: true,
      cell: (row) => <span className="font-medium text-on-surface">{row.label}</span>,
    },
    {
      id: "appointments",
      header: "Appointments",
      accessorKey: "appointmentCount",
      align: "right",
      sortable: true,
    },
    {
      id: "completed",
      header: "Completed",
      accessorKey: "completedCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-success">{row.completedCount}</span>
      ),
    },
    {
      id: "cancelled",
      header: "Cancel / No-Show",
      accessorKey: "cancelledOrNoShowCount",
      align: "right",
      sortable: true,
    },
    {
      id: "settled",
      header: "Settled Revenue",
      accessorKey: "settledRevenue",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums">
          {formatCurrency(row.settledRevenue, { currency: data.currency })}
        </span>
      ),
    },
    {
      id: "refunded",
      header: "Refunded",
      accessorKey: "refundedAmount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface-variant">
          {formatCurrency(row.refundedAmount, { currency: data.currency })}
        </span>
      ),
    },
    {
      id: "net",
      header: "Net Revenue",
      accessorKey: "netRevenue",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="font-semibold tabular-nums text-on-surface">
          {formatCurrency(row.netRevenue, { currency: data.currency })}
        </span>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="text-base font-semibold text-on-surface">
            Appointment Volume &amp; Settled Revenue Trends
          </h2>
          <p className="text-xs text-on-surface-variant">
            Time-bucketed in workspace timezone ({data.timeZoneId}) for{" "}
            {data.currency}.
          </p>
        </div>

        <div className="w-44">
          <Select
            label="Granularity"
            placeholder="Default (daily)"
            value={granularity}
            onChange={(event) =>
              onGranularityChange((event.target.value || "day") as AnalyticsGranularity)
            }
            options={[
              { label: "Daily", value: "day" },
              { label: "Weekly", value: "week" },
              { label: "Monthly", value: "month" },
            ]}
          />
        </div>
      </div>

      {!hasActivity ? (
        <Card variant="outlined" padding="md" className="min-w-0 tabular-nums shadow-[var(--shadow-card)]">
          <EmptyState
            title="No trend activity in this period"
            description="No appointments or settled payments were recorded in the selected window."
          />
        </Card>
      ) : (
        <div className="grid gap-6 lg:grid-cols-2">
          <TrendBarChart
            title="Appointment Volume"
            subtitle="Total booked appointments per period"
            points={data.points}
            getValue={(point) => point.appointmentCount}
            formatValue={(value) => String(value)}
            barColorClass="bg-primary"
          />

          <TrendBarChart
            title={`Net Settled Revenue (${data.currency})`}
            subtitle="Settled payments minus succeeded refunds"
            points={data.points}
            getValue={(point) => point.netRevenue}
            formatValue={(value) =>
              formatCurrency(value, {
                currency: data.currency,
                maximumFractionDigits: 0,
              })
            }
            barColorClass="bg-success"
          />
        </div>
      )}

      <Card variant="outlined" padding="md" className="min-w-0 tabular-nums shadow-[var(--shadow-card)]">
        <h3 className="mb-3 text-base font-semibold text-on-surface">
          Period-by-Period Breakdown
        </h3>
        <DataTable
          columns={columns}
          data={data.points}
          getRowKey={(row) => row.bucketStart}
          loading={loading}
          ariaLabel="Analytics trend series table"
        />
      </Card>
    </div>
  )
}

export default TrendsAnalyticsTab

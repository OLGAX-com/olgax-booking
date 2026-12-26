import { useState } from "react"
import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import EmptyState from "../../../components/ui/EmptyState"
import { formatCurrency, formatDateOnly } from "../../../lib/format"
import type {
  AnalyticsOverviewResponse,
  AnalyticsTrendPoint,
  AnalyticsTrendsResponse,
  RevenueAnalyticsResponse,
  ServicePerformanceAnalyticsResponse,
} from "../types"

interface BookingStatisticsOverviewTabProps {
  overview: AnalyticsOverviewResponse
  trends: AnalyticsTrendsResponse
  revenue: RevenueAnalyticsResponse
  services: ServicePerformanceAnalyticsResponse
}

type VolumeChartMode = "line" | "bar"

const DONUT_COLORS = [
  "#0F766E", // Completed - primary teal
  "#2563EB", // Confirmed - blue
  "#D97706", // Pending - amber
  "#DC2626", // Cancelled / No-Show - red
]

function VolumeAreaLineSvg({
  points,
}: {
  points: readonly AnalyticsTrendPoint[]
}) {
  const width = 640
  const height = 210
  const padLeft = 28
  const padRight = 18
  const padTop = 24
  const padBottom = 28
  const chartW = width - padLeft - padRight
  const chartH = height - padTop - padBottom

  const maxVal = Math.max(2, ...points.map((p) => p.appointmentCount))
  const stepX = points.length > 1 ? chartW / (points.length - 1) : 0

  const coords = points.map((point, index) => {
    const x =
      points.length === 1 ? padLeft + chartW / 2 : padLeft + index * stepX
    const y = padTop + chartH - (point.appointmentCount / maxVal) * chartH
    return { x, y, point }
  })

  const linePath = coords
    .map((c, idx) => `${idx === 0 ? "M" : "L"} ${c.x.toFixed(1)} ${c.y.toFixed(1)}`)
    .join(" ")

  const areaPath =
    coords.length > 0
      ? `${linePath} L ${coords[coords.length - 1].x.toFixed(1)} ${(padTop + chartH).toFixed(1)} L ${coords[0].x.toFixed(1)} ${(padTop + chartH).toFixed(1)} Z`
      : ""

  const labelStep = Math.max(1, Math.ceil(points.length / 8))

  return (
    <svg
      viewBox={`0 0 ${width} ${height}`}
      className="h-56 w-full overflow-visible"
      role="img"
      aria-label="Booking volume trend line chart"
    >
      <defs>
        <linearGradient id="olgaxTrendArea" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#0F766E" stopOpacity="0.24" />
          <stop offset="100%" stopColor="#0F766E" stopOpacity="0.02" />
        </linearGradient>
      </defs>

      {[0, 0.25, 0.5, 0.75, 1].map((ratio) => {
        const y = padTop + chartH * (1 - ratio)
        const tick = Math.round(maxVal * ratio)
        return (
          <g key={ratio}>
            <line
              x1={padLeft}
              y1={y}
              x2={width - padRight}
              y2={y}
              stroke="#E2E8F0"
              strokeDasharray="3 3"
            />
            <text
              x={padLeft - 6}
              y={y + 3}
              textAnchor="end"
              className="fill-on-surface-variant text-[10px]"
            >
              {tick}
            </text>
          </g>
        )
      })}

      {areaPath && <path d={areaPath} fill="url(#olgaxTrendArea)" />}
      {linePath && (
        <path
          d={linePath}
          fill="none"
          stroke="#0F766E"
          strokeWidth="2.5"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      )}

      {coords.map(({ x, y, point }, index) => (
        <g key={point.bucketStart}>
          <circle
            cx={x}
            cy={y}
            r={point.appointmentCount > 0 ? 4 : 2.5}
            fill={point.appointmentCount > 0 ? "#0F766E" : "#94A3B8"}
            stroke="#FFFFFF"
            strokeWidth="1.5"
          >
            <title>{`${point.label}: ${point.appointmentCount} bookings`}</title>
          </circle>
          {(index % labelStep === 0 || index === coords.length - 1) && (
            <text
              x={x}
              y={height - 6}
              textAnchor="middle"
              className="fill-on-surface-variant text-[10px]"
            >
              {point.label}
            </text>
          )}
        </g>
      ))}
    </svg>
  )
}

function StatusDonutChart({
  overview,
}: {
  overview: AnalyticsOverviewResponse
}) {
  const size = 168
  const strokeWidth = 22
  const radius = (size - strokeWidth) / 2
  const circumference = 2 * Math.PI * radius
  const total = Math.max(0, overview.totalBookings)

  const segments = overview.statusDistribution.reduce<
    Array<{
      status: string
      count: number
      percentage: number
      dashLength: number
      offset: number
      color: string
    }>
  >((acc, item, idx) => {
    const prevOffset =
      acc.length === 0
        ? 0
        : acc[acc.length - 1].offset + acc[acc.length - 1].dashLength
    const fraction = total > 0 ? item.count / total : 0
    const dashLength = fraction * circumference
    acc.push({
      status: item.status,
      count: item.count,
      percentage: item.percentage,
      dashLength,
      offset: prevOffset,
      color: DONUT_COLORS[idx % DONUT_COLORS.length],
    })
    return acc
  }, [])

  return (
    <div className="flex flex-col items-center">
      <div className="relative flex items-center justify-center">
        <svg
          width={size}
          height={size}
          viewBox={`0 0 ${size} ${size}`}
          className="-rotate-90"
          role="img"
          aria-label="Booking status distribution donut chart"
        >
          <circle
            cx={size / 2}
            cy={size / 2}
            r={radius}
            fill="none"
            stroke="#E2E8F0"
            strokeWidth={strokeWidth}
          />
          {total > 0 &&
            segments.map(
              (seg) =>
                seg.dashLength > 0 && (
                  <circle
                    key={seg.status}
                    cx={size / 2}
                    cy={size / 2}
                    r={radius}
                    fill="none"
                    stroke={seg.color}
                    strokeWidth={strokeWidth}
                    strokeDasharray={`${seg.dashLength} ${circumference}`}
                    strokeDashoffset={-seg.offset}
                  />
                ),
            )}
        </svg>

        <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center text-center">
          <span className="text-3xl font-bold tabular-nums text-on-surface">
            {overview.totalBookings}
          </span>
          <span className="text-[11px] font-medium text-on-surface-variant">
            Total Bookings
          </span>
        </div>
      </div>

      <div className="mt-5 w-full space-y-2.5">
        {segments.map((seg) => (
          <div
            key={seg.status}
            className="flex items-center justify-between text-xs"
          >
            <div className="flex items-center gap-2">
              <span
                className="h-2.5 w-2.5 rounded-full"
                style={{ backgroundColor: seg.color }}
              />
              <span className="font-medium text-on-surface">{seg.status}</span>
            </div>
            <div className="flex items-center gap-3 tabular-nums">
              <span className="font-semibold text-on-surface">{seg.count}</span>
              <span className="w-11 text-right text-on-surface-variant">
                {seg.percentage.toFixed(0)}%
              </span>
            </div>
          </div>
        ))}
      </div>
    </div>
  )
}

function BookingStatisticsOverviewTab({
  overview,
  trends,
  revenue,
  services,
}: BookingStatisticsOverviewTabProps) {
  const [chartMode, setChartMode] = useState<VolumeChartMode>("line")

  const primaryCurrency =
    revenue.currencies.find((c) => c.currency === overview.currency) ??
    revenue.currencies[0]

  const topServices = services.items.slice(0, 5)
  const maxServiceBookings = Math.max(
    1,
    ...topServices.map((s) => s.bookingCount),
  )

  const topService = services.items[0]
  const onlineSource = overview.bookingSources.find(
    (s) => s.sourceKey === "public_booking",
  )

  const kpiCards = [
    {
      label: "Total Bookings",
      value: String(overview.totalBookings),
      subtext: `${overview.dailyAverageBookings.toFixed(1)} avg bookings / day`,
      badgeText: `${trends.points.length}d window`,
      badgeVariant: "info" as const,
      border: "border-t-4 border-t-primary",
    },
    {
      label: "Completed Appointments",
      value: String(overview.completedBookings),
      subtext: `${overview.completionRatePercent.toFixed(1)}% completion rate`,
      badgeText: "Fulfilled",
      badgeVariant: "success" as const,
      border: "border-t-4 border-t-success",
    },
    {
      label: "Confirmed & Pending",
      value: String(overview.confirmedBookings + overview.pendingBookings),
      subtext: `${overview.confirmedBookings} confirmed · ${overview.pendingBookings} pending`,
      badgeText: "Active Queue",
      badgeVariant: "warning" as const,
      border: "border-t-4 border-t-warning",
    },
    {
      label: "Net Collected Revenue",
      value: primaryCurrency
        ? formatCurrency(primaryCurrency.netCollected, {
            currency: primaryCurrency.currency,
          })
        : formatCurrency(0, { currency: overview.currency }),
      subtext: primaryCurrency
        ? `Gross ${formatCurrency(primaryCurrency.grossCollected, { currency: primaryCurrency.currency })} · Refunded ${formatCurrency(primaryCurrency.totalRefunded, { currency: primaryCurrency.currency })}`
        : "No settled payments yet",
      badgeText: "Settled",
      badgeVariant: "success" as const,
      border: "border-t-4 border-t-primary",
    },
  ]

  const barMax = Math.max(1, ...trends.points.map((p) => p.appointmentCount))

  return (
    <div className="space-y-6">
      {/* Row 1: 4 Figma (D04) KPI Cards */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {kpiCards.map((card) => (
          <Card key={card.label} padding="md" className={card.border}>
            <div className="flex items-start justify-between gap-2">
              <p className="text-xs font-medium text-on-surface-variant">
                {card.label}
              </p>
              <Badge variant={card.badgeVariant}>{card.badgeText}</Badge>
            </div>
            <p className="mt-2 text-3xl font-bold tabular-nums text-on-surface">
              {card.value}
            </p>
            <p className="mt-2 text-xs text-on-surface-variant">
              {card.subtext}
            </p>
          </Card>
        ))}
      </div>

      {/* Row 2: Booking Volume Trend (2/3) + Status Distribution Donut (1/3) */}
      <div className="grid gap-6 lg:grid-cols-3">
        <Card padding="md" className="lg:col-span-2">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
            <div>
              <div className="flex items-center gap-2">
                <h2 className="text-base font-semibold text-on-surface">
                  Booking Volume Trend
                </h2>
                <Badge variant="info">Live Data</Badge>
              </div>
              <p className="text-xs text-on-surface-variant">
                Daily booking counts in workspace timezone ({overview.timeZoneId})
              </p>
            </div>

            <div className="inline-flex rounded-lg border border-outline-variant bg-surface-container-low p-0.5">
              <button
                type="button"
                onClick={() => setChartMode("line")}
                className={`rounded-md px-3 py-1.5 text-xs font-medium transition-colors ${
                  chartMode === "line"
                    ? "bg-primary text-white shadow-xs"
                    : "text-on-surface-variant hover:text-on-surface"
                }`}
              >
                Line Chart
              </button>
              <button
                type="button"
                onClick={() => setChartMode("bar")}
                className={`rounded-md px-3 py-1.5 text-xs font-medium transition-colors ${
                  chartMode === "bar"
                    ? "bg-primary text-white shadow-xs"
                    : "text-on-surface-variant hover:text-on-surface"
                }`}
              >
                Bar Chart
              </button>
            </div>
          </div>

          {overview.totalBookings === 0 ? (
            <EmptyState
              title="No bookings in this period"
              description="Try expanding the date range preset to visualize booking volume."
            />
          ) : chartMode === "line" ? (
            <VolumeAreaLineSvg points={trends.points} />
          ) : (
            <div className="overflow-x-auto pb-2">
              <div
                className="flex h-56 items-end gap-2 pt-4"
                style={{ minWidth: `${Math.max(trends.points.length * 36, 320)}px` }}
              >
                {trends.points.map((point) => {
                  const pct = Math.max(
                    point.appointmentCount > 0 ? 8 : 2,
                    (point.appointmentCount / barMax) * 100,
                  )
                  return (
                    <div
                      key={point.bucketStart}
                      className="flex flex-1 flex-col items-center gap-1"
                      title={`${point.label}: ${point.appointmentCount} bookings`}
                    >
                      <span className="text-[11px] font-medium tabular-nums text-on-surface-variant">
                        {point.appointmentCount}
                      </span>
                      <div className="flex h-36 w-full items-end justify-center rounded-sm bg-surface-container-low px-1">
                        <div
                          className="w-full max-w-[26px] rounded-t-sm bg-primary transition-all"
                          style={{ height: `${pct}%` }}
                        />
                      </div>
                      <span className="max-w-full truncate text-[10px] text-on-surface-variant">
                        {point.label}
                      </span>
                    </div>
                  )
                })}
              </div>
            </div>
          )}

          <div className="mt-4 grid grid-cols-3 gap-3 rounded-lg bg-surface-container-low p-3 text-center">
            <div>
              <p className="text-[11px] text-on-surface-variant">Daily Average</p>
              <p className="mt-0.5 text-sm font-semibold tabular-nums text-on-surface">
                {overview.dailyAverageBookings.toFixed(1)} bookings
              </p>
            </div>
            <div>
              <p className="text-[11px] text-on-surface-variant">Weekend Share</p>
              <p className="mt-0.5 text-sm font-semibold tabular-nums text-on-surface">
                {overview.weekendSharePercent.toFixed(1)}%
              </p>
            </div>
            <div>
              <p className="text-[11px] text-on-surface-variant">Peak Day</p>
              <p className="mt-0.5 text-sm font-semibold tabular-nums text-on-surface">
                {overview.peakDayDate
                  ? `${formatDateOnly(overview.peakDayDate)} (${overview.peakDayBookings})`
                  : "N/A"}
              </p>
            </div>
          </div>
        </Card>

        <Card padding="md">
          <div className="mb-4">
            <h2 className="text-base font-semibold text-on-surface">
              Booking Status Distribution
            </h2>
            <p className="text-xs text-on-surface-variant">
              Lifecycle breakdown across all scheduled bookings
            </p>
          </div>
          <StatusDonutChart overview={overview} />
        </Card>
      </div>

      {/* Row 3: 3-Column Figma Bottom Insights */}
      <div className="grid gap-6 lg:grid-cols-3">
        {/* Most Popular Services */}
        <Card padding="md">
          <div className="mb-4 flex items-center justify-between gap-2">
            <div>
              <h3 className="text-base font-semibold text-on-surface">
                Most Popular Services
              </h3>
              <p className="text-xs text-on-surface-variant">
                Ranked by booking volume &amp; snapshot value
              </p>
            </div>
            <Badge variant="default">Top {topServices.length}</Badge>
          </div>

          {topServices.length === 0 ? (
            <EmptyState
              title="No services booked"
              description="Service rankings will appear once bookings are scheduled."
            />
          ) : (
            <div className="space-y-4">
              {topServices.map((svc) => {
                const widthPct = Math.round(
                  (svc.bookingCount / maxServiceBookings) * 100,
                )
                return (
                  <div key={svc.serviceId} className="space-y-1.5">
                    <div className="flex items-center justify-between gap-2 text-xs">
                      <span className="truncate font-medium text-on-surface">
                        {svc.serviceName}
                      </span>
                      <span className="shrink-0 tabular-nums text-on-surface-variant">
                        <strong className="text-on-surface">
                          {svc.bookingCount}
                        </strong>{" "}
                        ·{" "}
                        {formatCurrency(svc.bookedSnapshotValue, {
                          currency: svc.currency,
                          maximumFractionDigits: 0,
                        })}
                      </span>
                    </div>
                    <div className="h-2 w-full overflow-hidden rounded-full bg-surface-container-low">
                      <div
                        className="h-full rounded-full bg-primary transition-all"
                        style={{ width: `${Math.max(8, widthPct)}%` }}
                      />
                    </div>
                  </div>
                )
              })}
            </div>
          )}
        </Card>

        {/* Booking Sources */}
        <Card padding="md">
          <div className="mb-4">
            <h3 className="text-base font-semibold text-on-surface">
              Booking Sources
            </h3>
            <p className="text-xs text-on-surface-variant">
              Self-service online web vs staff-assisted intake
            </p>
          </div>

          <div className="space-y-4">
            {overview.bookingSources.map((src, index) => (
              <div
                key={src.sourceKey}
                className="rounded-lg border border-outline-variant/60 p-3"
              >
                <div className="flex items-center justify-between text-xs">
                  <span className="font-medium text-on-surface">
                    {src.label}
                  </span>
                  <span className="font-bold tabular-nums text-on-surface">
                    {src.count} ({src.percentage.toFixed(1)}%)
                  </span>
                </div>
                <div className="mt-2 h-2 w-full overflow-hidden rounded-full bg-surface-container-low">
                  <div
                    className={`h-full rounded-full transition-all ${
                      index === 0 ? "bg-primary" : "bg-teal-500"
                    }`}
                    style={{ width: `${Math.max(src.count > 0 ? 6 : 0, src.percentage)}%` }}
                  />
                </div>
              </div>
            ))}
          </div>

          <div className="mt-4 rounded-lg bg-teal-50/80 p-3 text-xs text-teal-900">
            {onlineSource && overview.totalBookings > 0
              ? `${onlineSource.percentage.toFixed(0)}% of appointments arrived through your public booking link.`
              : "Share your public booking link from the Dashboard to grow self-service bookings."}
          </div>
        </Card>

        {/* Key Operational Insights */}
        <Card padding="md">
          <div className="mb-4">
            <h3 className="text-base font-semibold text-on-surface">
              Key Operational Insights
            </h3>
            <p className="text-xs text-on-surface-variant">
              Derived directly from live booking and payment records
            </p>
          </div>

          <div className="space-y-3">
            <div className="rounded-lg bg-surface-container-low p-3">
              <p className="text-xs font-semibold text-on-surface">
                Peak Demand Window
              </p>
              <p className="mt-1 text-xs text-on-surface-variant">
                {overview.peakDayDate
                  ? `${formatDateOnly(overview.peakDayDate)} recorded the highest volume with ${overview.peakDayBookings} booking${overview.peakDayBookings === 1 ? "" : "s"} (${overview.weekendSharePercent.toFixed(0)}% on weekends).`
                  : "No peak day recorded in this range."}
              </p>
            </div>

            <div className="rounded-lg bg-surface-container-low p-3">
              <p className="text-xs font-semibold text-on-surface">
                Top Performing Service
              </p>
              <p className="mt-1 text-xs text-on-surface-variant">
                {topService
                  ? `${topService.serviceName} led with ${topService.bookingCount} booking${topService.bookingCount === 1 ? "" : "s"} (${formatCurrency(topService.bookedSnapshotValue, { currency: topService.currency })}).`
                  : "No service snapshots recorded in this window."}
              </p>
            </div>

            <div className="rounded-lg bg-surface-container-low p-3">
              <p className="text-xs font-semibold text-on-surface">
                Completion &amp; Collection Health
              </p>
              <p className="mt-1 text-xs text-on-surface-variant">
                {overview.completionRatePercent.toFixed(1)}% completed and{" "}
                {overview.cancellationOrNoShowRatePercent.toFixed(1)}% cancelled/no-show
                {primaryCurrency
                  ? ` · ${formatCurrency(primaryCurrency.unpaidBookedAmount, { currency: primaryCurrency.currency })} remaining unpaid.`
                  : "."}
              </p>
            </div>
          </div>
        </Card>
      </div>
    </div>
  )
}

export default BookingStatisticsOverviewTab

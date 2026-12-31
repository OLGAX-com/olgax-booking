import { useState } from "react"
import Card from "../../../components/ui/Card"
import type { BookingTrendPoint } from "../types"

interface BookingOverviewCardProps {
  points: readonly BookingTrendPoint[]
  points30d?: readonly BookingTrendPoint[] | null
  pointsMonth?: readonly BookingTrendPoint[] | null
}

type TrendRange = "7d" | "30d" | "month"

const rangeTabs: readonly { key: TrendRange; label: string; subtitle: string }[] = [
  {
    key: "7d",
    label: "Last 7 days",
    subtitle: "Daily appointment volume across the last 7 days.",
  },
  {
    key: "30d",
    label: "Last 30 days",
    subtitle: "Rolling 5-day booking volume over the past 30 days.",
  },
  {
    key: "month",
    label: "This month",
    subtitle: "Weekly appointment totals for the current calendar month.",
  },
]

/**
 * Interactive Booking Overview bar chart (`M5-F07`).
 * Renders only real series provided by the backend — never synthesizes fake trend data.
 */
function BookingOverviewCard({
  points,
  points30d,
  pointsMonth,
}: BookingOverviewCardProps) {
  const [range, setRange] = useState<TrendRange>("7d")
  const [hoveredLabel, setHoveredLabel] = useState<string | null>(null)

  const availableTabs = rangeTabs.filter((tab) => {
    if (tab.key === "30d") {
      return Boolean(points30d && points30d.length > 0)
    }
    if (tab.key === "month") {
      return Boolean(pointsMonth && pointsMonth.length > 0)
    }
    return true
  })

  const effectiveRange: TrendRange = availableTabs.some(
    (tab) => tab.key === range
  )
    ? range
    : "7d"

  const activePoints =
    effectiveRange === "30d" && points30d && points30d.length > 0
      ? points30d
      : effectiveRange === "month" && pointsMonth && pointsMonth.length > 0
        ? pointsMonth
        : points

  const maxCount = Math.max(1, ...activePoints.map((point) => point.count))
  const midCount = Math.round(maxCount / 2)
  const totalBookings = activePoints.reduce((sum, point) => sum + point.count, 0)
  const averagePerPeriod =
    activePoints.length > 0
      ? (totalBookings / activePoints.length).toFixed(1)
      : "0.0"

  const activeRangeMeta =
    availableTabs.find((tab) => tab.key === effectiveRange) ?? rangeTabs[0]

  return (
    <Card
      variant="elevated"
      padding="md"
      className="space-y-5 border border-outline-variant/60"
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="text-base font-semibold text-on-surface">
            Booking Overview
          </h2>
          <p className="mt-0.5 text-xs text-on-surface-variant">
            {activeRangeMeta.subtitle}
          </p>
        </div>

        {availableTabs.length > 1 ? (
          <div
            role="group"
            aria-label="Booking trend range"
            className="inline-flex rounded-control border border-outline-variant/80 bg-background p-0.5"
          >
            {availableTabs.map((tab) => {
              const active = effectiveRange === tab.key
              return (
                <button
                  key={tab.key}
                  type="button"
                  onClick={() => {
                    setRange(tab.key)
                    setHoveredLabel(null)
                  }}
                  className={[
                    "rounded-[6px] px-2.5 py-1 text-xs font-medium transition-all",
                    active
                      ? "bg-surface text-on-surface shadow-xs"
                      : "text-on-surface-variant hover:text-on-surface",
                  ].join(" ")}
                >
                  {tab.label}
                </button>
              )
            })}
          </div>
        ) : (
          <span className="rounded-control border border-outline-variant/80 bg-background px-2.5 py-1 text-xs font-medium text-on-surface-variant">
            {activeRangeMeta.label}
          </span>
        )}
      </div>

      {/* Responsive bar chart with horizontal gridlines + hover tooltips */}
      <div className="relative pt-8">
        <div className="relative flex h-48 items-end gap-3 pl-8">
          {/* Horizontal gridlines */}
          <div
            aria-hidden="true"
            className="pointer-events-none absolute inset-y-0 right-0 left-0 flex flex-col justify-between pb-7"
          >
            {[maxCount, midCount, 0].map((tick, index) => (
              <div
                key={`${tick}-${index}`}
                className="flex items-center gap-2"
              >
                <span className="w-6 text-right text-[10px] font-medium tabular-nums text-on-surface-variant">
                  {tick}
                </span>
                <div
                  className={[
                    "h-px flex-1",
                    tick === 0
                      ? "bg-outline-variant/80"
                      : "border-t border-dashed border-outline-variant/50",
                  ].join(" ")}
                />
              </div>
            ))}
          </div>

          {/* Bars */}
          <div className="relative z-10 flex h-full flex-1 items-end justify-between gap-3 px-2 pb-1">
            {activePoints.map((point) => {
              const heightPercent = Math.max(
                14,
                Math.round((point.count / maxCount) * 100)
              )
              const isHovered = hoveredLabel === point.label
              const showCallout = isHovered || Boolean(point.isCurrentDay)

              return (
                <div
                  key={`${range}-${point.label}`}
                  className="group relative flex h-full min-w-0 flex-1 flex-col items-center justify-end gap-2"
                  onMouseEnter={() => setHoveredLabel(point.label)}
                  onMouseLeave={() => setHoveredLabel(null)}
                >
                  <div className="relative flex h-full w-full items-end justify-center pb-0.5">
                    <button
                      type="button"
                      aria-label={`${point.label}: ${point.count} bookings`}
                      onFocus={() => setHoveredLabel(point.label)}
                      onBlur={() => setHoveredLabel(null)}
                      className={[
                        "relative w-full max-w-10 cursor-pointer rounded-t-md motion-safe:transition-[height,background-color] motion-safe:duration-300 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
                        point.isCurrentDay
                          ? "bg-primary hover:bg-primary"
                          : isHovered
                            ? "bg-teal-600"
                            : "bg-primary-border hover:bg-teal-500",
                      ].join(" ")}
                      style={{ height: `${heightPercent}%` }}
                    >
                      {showCallout && (
                        <span
                          className={[
                            "pointer-events-none absolute -top-7 left-1/2 z-20 -translate-x-1/2 whitespace-nowrap rounded-md px-2 py-0.5 text-[10px] font-semibold tabular-nums shadow-xs transition-all duration-200",
                            point.isCurrentDay && !isHovered
                              ? "bg-primary text-white"
                              : "bg-on-surface text-white",
                          ].join(" ")}
                        >
                          {point.isCurrentDay && !isHovered
                            ? `${point.count} Today`
                            : `${point.count}`}
                        </span>
                      )}
                    </button>
                  </div>

                  <span
                    className={[
                      "text-[11px] font-medium transition-colors",
                      isHovered || point.isCurrentDay
                        ? "font-semibold text-on-surface"
                        : "text-on-surface-variant",
                    ].join(" ")}
                  >
                    {point.label}
                  </span>
                </div>
              )
            })}
          </div>
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3 border-t border-outline-variant/60 pt-3 text-xs text-on-surface-variant">
        <div className="flex items-center gap-4">
          <span className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-xs bg-teal-600/50" />
            Previous Periods
          </span>
          <span className="inline-flex items-center gap-1.5">
            <span className="size-2.5 rounded-xs bg-primary" />
            Current Period
          </span>
        </div>

        <div className="flex flex-wrap items-center gap-3 tabular-nums">
          <span>
            Avg:{" "}
            <strong className="font-semibold text-on-surface">
              {averagePerPeriod}
            </strong>
          </span>
          <span aria-hidden="true">•</span>
          <span className="font-semibold text-on-surface">
            {totalBookings} Total Bookings
          </span>
        </div>
      </div>
    </Card>
  )
}

export default BookingOverviewCard

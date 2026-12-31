import Card from "../../../components/ui/Card"
import EmptyState from "../../../components/ui/EmptyState"
import type { DashboardActivityItem } from "../types"

interface RecentActivityCardProps {
  items: readonly DashboardActivityItem[]
}

const toneIconMap: Record<
  NonNullable<DashboardActivityItem["tone"]>,
  { icon: string; badgeClass: string }
> = {
  success: {
    icon: "check_circle",
    badgeClass: "bg-green-100 text-green-700",
  },
  info: {
    icon: "schedule",
    badgeClass: "bg-surface-container-low text-primary",
  },
  warning: {
    icon: "edit_note",
    badgeClass: "bg-amber-100 text-amber-800",
  },
}

/**
 * Displays recent workspace audit/activity entries (`M5-F06` preview) on the
 * right rail of the Owner/Admin dashboard.
 */
function RecentActivityCard({ items }: RecentActivityCardProps) {
  return (
    <Card
      variant="elevated"
      padding="md"
      className="space-y-4 border border-outline-variant/60"
    >
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-base font-semibold text-on-surface">
          Recent Activity
        </h2>
        <span
          aria-hidden="true"
          className="flex size-7 items-center justify-center rounded-control bg-surface-container-low text-on-surface-variant"
        >
          <span className="material-symbols-outlined text-[16px]">
            history
          </span>
        </span>
      </div>

      {items.length === 0 ? (
        <EmptyState
          size="sm"
          iconName="history"
          title="No activity yet"
          description="Recent bookings and business updates will appear here."
        />
      ) : (
        <ul className="relative space-y-2 before:absolute before:top-4 before:bottom-4 before:left-[13px] before:w-px before:bg-primary-border/70">
          {items.map((item) => {
            const toneMeta = toneIconMap[item.tone ?? "info"]

            return (
              <li
                key={item.id}
                className="relative -mx-2 flex items-start gap-3 rounded-control p-2 transition-colors hover:bg-surface-container-low/60"
              >
                <span
                  aria-hidden="true"
                  className={[
                    "mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full ring-1 ring-inset ring-black/5",
                    toneMeta.badgeClass,
                  ].join(" ")}
                >
                  <span className="material-symbols-outlined text-[15px]">
                    {toneMeta.icon}
                  </span>
                </span>

                <div className="min-w-0 flex-1">
                  <div className="flex flex-wrap items-baseline justify-between gap-1">
                    <p className="line-clamp-2 break-words text-sm font-semibold text-on-surface">
                      {item.title}
                    </p>
                    <span className="shrink-0 text-[11px] tabular-nums text-on-surface-variant">
                      {item.timeAgo}
                    </span>
                  </div>
                  <p className="mt-0.5 line-clamp-2 text-xs leading-relaxed text-on-surface-variant">
                    {item.description}
                  </p>
                </div>
              </li>
            )
          })}
        </ul>
      )}
    </Card>
  )
}

export default RecentActivityCard

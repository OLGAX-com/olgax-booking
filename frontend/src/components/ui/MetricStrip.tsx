import { StaggerItem, StaggerList } from "../motion"
import Card from "./Card"

interface Metric {
  label: string
  value: string | number
  hint?: string
  icon?: string
}

export default function MetricStrip({ metrics }: { metrics: Metric[] }) {
  return (
    <StaggerList className={`grid gap-4 sm:grid-cols-2 ${metrics.length === 3 ? "lg:grid-cols-3" : "xl:grid-cols-4"}`}>
      {metrics.map(({ label, value, hint, icon }) => (
        <StaggerItem key={label} className="min-w-0">
          <Card variant="outlined" padding="md" className="h-full space-y-2 shadow-[var(--shadow-card)]">
            <div className="flex items-center justify-between gap-2">
              <p className="text-sm font-medium text-on-surface-variant">{label}</p>
              {icon && (
                <span className="grid size-9 shrink-0 place-items-center rounded-control bg-primary-soft">
                  <img src={icon} alt="" />
                </span>
              )}
            </div>
            <p className="text-2xl font-bold tracking-tight text-on-surface tabular-nums [overflow-wrap:anywhere]">{value}</p>
            {hint && <p className="text-xs text-on-surface-variant">{hint}</p>}
          </Card>
        </StaggerItem>
      ))}
    </StaggerList>
  )
}

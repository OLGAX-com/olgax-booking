import { StaggerItem, StaggerList } from "../../components/motion"
import Card from "../../components/ui/Card"
import services from "./assets/services.svg?no-inline"
import active from "./assets/active.svg?no-inline"
import inactive from "./assets/inactive.svg?no-inline"
import staff from "./assets/staff.svg?no-inline"
import team from "./assets/team.svg?no-inline"
import linked from "./assets/linked.svg?no-inline"
import days from "./assets/days.svg?no-inline"
import hours from "./assets/hours.svg?no-inline"
import shifts from "./assets/shifts.svg?no-inline"

const icons = { services, active, inactive, staff, team, linked, days, hours, shifts }

interface Metric {
  label: string
  value: number | string
  icon: keyof typeof icons
}

export default function CatalogSummary({ metrics }: { metrics: Metric[] }) {
  return (
    <StaggerList className={`grid grid-cols-2 gap-3 ${metrics.length === 4 ? "lg:grid-cols-4" : "sm:grid-cols-3"}`}>
      {metrics.map(({ label, value, icon }) => (
        <StaggerItem key={icon}>
          <Card variant="outlined" padding="md" className="relative h-full bg-linear-to-br from-surface to-primary-soft/25">
            <div className="flex items-start justify-between gap-1">
              <span className="text-xs font-medium text-on-surface-variant">{label}</span>
              <span className="grid size-8 shrink-0 place-items-center rounded-control bg-primary-soft">
                <img src={icons[icon]} alt="" />
              </span>
            </div>
            <p className="text-xl font-semibold tracking-tight tabular-nums">{value}</p>
          </Card>
        </StaggerItem>
      ))}
    </StaggerList>
  )
}

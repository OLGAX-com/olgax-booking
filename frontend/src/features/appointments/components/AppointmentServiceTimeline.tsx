import Card from "../../../components/ui/Card"
import { formatMoney, formatTimestampTime } from "../../../lib/format"
import type { AppointmentDetail } from "../appointmentsApi"

export default function AppointmentServiceTimeline({ appointment }: { appointment: AppointmentDetail }) {
  const segments = [...appointment.services].sort((a, b) => a.sequenceOrder - b.sequenceOrder)
  const timeZone = appointment.businessTimeZoneId
  const minutes = segments.reduce((total, segment) => total + segment.durationMinutes, 0)

  return (
    <Card variant="outlined" padding="none" className="overflow-hidden">
      <header className="flex flex-wrap items-center justify-between gap-3 border-b border-primary-border/50 bg-linear-to-r from-white to-primary-soft p-5">
        <div>
          <h2 className="text-lg font-semibold">Service timeline</h2>
          <p className="mt-1 text-sm text-on-surface-variant">
            {segments.length} {segments.length === 1 ? "service" : "services"} · {minutes} min · {timeZone}
          </p>
        </div>
        <strong className="text-xl tabular-nums text-primary">{formatMoney(appointment.totalAmount)}</strong>
      </header>
      <ol className="p-5">
        {segments.map((segment, index) => (
          <li key={segment.sequenceOrder} className="relative flex gap-3 pb-5 last:pb-0">
            {index < segments.length - 1 && <span aria-hidden="true" className="absolute top-7 bottom-0 left-3.5 border-l border-primary-border" />}
            <span className="grid size-7 shrink-0 place-items-center rounded-full bg-primary-soft text-xs font-semibold text-primary">{index + 1}</span>
            <div className="min-w-0 flex-1 space-y-1 text-sm">
              <div className="flex flex-wrap justify-between gap-2 font-semibold">
                <span className="break-words">{segment.serviceName}</span>
                <span className="tabular-nums">{formatMoney(segment.unitPrice)}</span>
              </div>
              <p className="text-on-surface-variant">
                {formatTimestampTime(segment.startsAtUtc, { timeZone })} – {formatTimestampTime(segment.endsAtUtc, { timeZone })} · {segment.durationMinutes} min
              </p>
              <p className="break-words text-primary">{segment.staffName}</p>
            </div>
          </li>
        ))}
      </ol>
    </Card>
  )
}

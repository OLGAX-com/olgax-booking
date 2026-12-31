import TimeSlot from "../../../components/ui/TimeSlot"
import { DEFAULT_TIMEZONE, formatTimestampTime } from "../../../lib/format"
import type { AvailabilitySlotDto } from "../../booking/publicBookingApi"

interface Props {
  slots: AvailabilitySlotDto[]
  timeZone?: string
  selected?: string
  current?: string
  disabled: boolean
  onSelect: (slot: AvailabilitySlotDto) => void
}

export default function AppointmentSlotGroups({
  slots, timeZone = DEFAULT_TIMEZONE, selected, current, disabled, onSelect,
}: Props) {
  // Group in the workspace's local day, keeping UTC timestamps as slot identifiers.
  const clock = new Intl.DateTimeFormat("en-GB", { hour: "2-digit", hourCycle: "h23", timeZone })
  const groups: Record<string, AvailabilitySlotDto[]> = { Morning: [], Afternoon: [], Evening: [] }
  for (const slot of slots) {
    const hour = Number(clock.format(new Date(slot.startsAtUtc)))
    groups[hour < 12 ? "Morning" : hour < 17 ? "Afternoon" : "Evening"].push(slot)
  }

  return (
    <div className="max-h-72 space-y-4 overflow-y-auto p-1">
      {Object.entries(groups).map(([label, options]) => options.length > 0 && (
        <fieldset key={label} className="min-w-0">
          <legend className="mb-2 text-xs font-semibold text-on-surface-variant">{label} · {options.length}</legend>
          <div className="grid grid-cols-[repeat(auto-fit,minmax(min(7rem,100%),1fr))] gap-2">
            {options.map(slot => {
              const start = formatTimestampTime(slot.startsAtUtc, { timeZone })
              const isCurrent = current && Date.parse(current) === Date.parse(slot.startsAtUtc)
              return (
                <TimeSlot key={slot.startsAtUtc}
                  time={isCurrent ? `${start} (Current)` : start}
                  endTime={formatTimestampTime(slot.endsAtUtc, { timeZone })}
                  selected={slot.startsAtUtc === selected}
                  disabled={disabled}
                  onSelect={() => onSelect(slot)}
                />
              )
            })}
          </div>
        </fieldset>
      ))}
    </div>
  )
}

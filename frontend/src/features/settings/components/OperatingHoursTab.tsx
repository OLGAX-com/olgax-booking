import { useRef, useState } from "react"
import Alert from "../../../components/ui/Alert"
import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import SettingsSwitch from "./SettingsSwitch"
import Divider from "../../../components/ui/Divider"
import EmptyState from "../../../components/ui/EmptyState"
import Input from "../../../components/ui/Input"
import type {
  BusinessHolidayItem,
  CreateBusinessHolidayRequest,
  DayOperatingHours,
  OperatingHourPeriod,
  OperatingHoursValidationErrors,
  WeekDayKey,
} from "../types"
import { WEEKDAY_METADATA, validateNewHoliday } from "../validation"

export interface OperatingHoursTabProps {
  businessTimeZone: string
  days: readonly DayOperatingHours[]
  holidays: readonly BusinessHolidayItem[]
  errors?: OperatingHoursValidationErrors
  disabled?: boolean
  isAddingHoliday?: boolean
  removingHolidayId?: string | null
  onDaysChange: (nextDays: DayOperatingHours[]) => void
  onAddHoliday: (request: CreateBusinessHolidayRequest) => Promise<void> | void
  onRemoveHoliday: (holidayId: string) => Promise<void> | void
}

function suggestNextPeriod(
  existingPeriods: readonly OperatingHourPeriod[],
  nextId: string
): OperatingHourPeriod {
  if (existingPeriods.length === 0) {
    return { id: nextId, startTime: "09:00", endTime: "17:00" }
  }

  const last = existingPeriods[existingPeriods.length - 1]
  if (last.endTime <= "13:00") {
    return { id: nextId, startTime: "14:00", endTime: "18:00" }
  }

  const [hoursStr, minutesStr] = last.endTime.split(":")
  const startMinutes = Number(hoursStr) * 60 + Number(minutesStr) + 60
  if (Number.isFinite(startMinutes) && startMinutes + 60 <= 23 * 60 + 59) {
    const startH = String(Math.floor(startMinutes / 60)).padStart(2, "0")
    const startM = String(startMinutes % 60).padStart(2, "0")
    const endMinutes = Math.min(startMinutes + 120, 23 * 60 + 59)
    const endH = String(Math.floor(endMinutes / 60)).padStart(2, "0")
    const endM = String(endMinutes % 60).padStart(2, "0")
    return {
      id: nextId,
      startTime: `${startH}:${startM}`,
      endTime: `${endH}:${endM}`,
    }
  }

  return { id: nextId, startTime: "18:00", endTime: "20:00" }
}

/**
 * Module 5 Operating Hours & Holidays Tab (`M5-F05` / Task `68`).
 * Manages weekly non-overlapping periods (`StartTime < EndTime`) in `Business.TimeZone`
 * and full-day business closure holidays (`DateOnly`).
 */
function OperatingHoursTab({
  businessTimeZone,
  days,
  holidays,
  errors,
  disabled = false,
  isAddingHoliday = false,
  removingHolidayId = null,
  onDaysChange,
  onAddHoliday,
  onRemoveHoliday,
}: OperatingHoursTabProps) {
  const [newHolidayDate, setNewHolidayDate] = useState("")
  const [newHolidayName, setNewHolidayName] = useState("")
  const [holidayDateError, setHolidayDateError] = useState<string | undefined>(
    undefined
  )
  const periodCounterRef = useRef(1)

  const createPeriodId = (dayKey: WeekDayKey) => {
    const count = periodCounterRef.current
    periodCounterRef.current += 1
    return `${dayKey}-period-${count}`
  }

  const getPeriodsForDay = (dayKey: WeekDayKey): readonly OperatingHourPeriod[] =>
    days.find((entry) => entry.dayOfWeek === dayKey)?.periods ?? []

  const updateDayPeriods = (
    dayKey: WeekDayKey,
    nextPeriods: readonly OperatingHourPeriod[]
  ) => {
    const nextDays: DayOperatingHours[] = WEEKDAY_METADATA.map(({ key }) => {
      if (key === dayKey) {
        return { dayOfWeek: key, periods: [...nextPeriods] }
      }
      return {
        dayOfWeek: key,
        periods: [...getPeriodsForDay(key)],
      }
    })
    onDaysChange(nextDays)
  }

  const handleToggleDayOpen = (dayKey: WeekDayKey, isOpen: boolean) => {
    if (!isOpen) {
      updateDayPeriods(dayKey, [])
      return
    }

    const existing = getPeriodsForDay(dayKey)
    if (existing.length > 0) {
      return
    }

    updateDayPeriods(dayKey, [
      { id: createPeriodId(dayKey), startTime: "09:00", endTime: "17:00" },
    ])
  }

  const handlePeriodTimeChange = (
    dayKey: WeekDayKey,
    periodId: string,
    field: "startTime" | "endTime",
    value: string
  ) => {
    const nextPeriods = getPeriodsForDay(dayKey).map((period) =>
      period.id === periodId ? { ...period, [field]: value } : period
    )
    updateDayPeriods(dayKey, nextPeriods)
  }

  const handleAddPeriod = (dayKey: WeekDayKey) => {
    const current = getPeriodsForDay(dayKey)
    const nextPeriod = suggestNextPeriod(current, createPeriodId(dayKey))
    updateDayPeriods(dayKey, [...current, nextPeriod])
  }

  const handleRemovePeriod = (dayKey: WeekDayKey, periodId: string) => {
    const nextPeriods = getPeriodsForDay(dayKey).filter(
      (period) => period.id !== periodId
    )
    updateDayPeriods(dayKey, nextPeriods)
  }

  const handleAddHolidaySubmit = async () => {
    if (disabled || isAddingHoliday) {
      return
    }

    const dateError = validateNewHoliday(newHolidayDate, holidays)
    if (dateError) {
      setHolidayDateError(dateError)
      return
    }

    setHolidayDateError(undefined)
    const trimmedName = newHolidayName.trim()
    await onAddHoliday({
      date: newHolidayDate,
      name: trimmedName.length > 0 ? trimmedName : null,
    })
    setNewHolidayDate("")
    setNewHolidayName("")
  }

  const sortedHolidays = [...holidays].sort((a, b) =>
    a.date.localeCompare(b.date)
  )

  return (
    <div className="space-y-6">
      {/* Card 1: Weekly Operating Hours */}
      <Card variant="outlined" padding="lg">
        <div className="space-y-5">
          <div>
            <h2 className="text-base font-semibold text-on-surface">
              Weekly Operating Hours
              <span className="ml-2 inline-block rounded-full bg-primary-soft px-3 py-1 text-xs font-semibold text-primary tabular-nums">
                {WEEKDAY_METADATA.filter(day => getPeriodsForDay(day.key).length > 0).length} of 7 days open
              </span>
            </h2>
            <p className="mt-1 text-sm text-on-surface-variant">
              Set opening and closing periods for each weekday in{" "}
              <span className="font-medium text-on-surface">
                {businessTimeZone}
              </span>
              . Days toggled off are treated as closed.
            </p>
          </div>

          <Alert
            variant="info"
            title="Schedule rules"
            description="Closing time must be later than opening time, and periods on the same day cannot overlap."
          />

          <Divider />

          <div className="space-y-3">
            {WEEKDAY_METADATA.map((dayMeta) => {
              const periods = getPeriodsForDay(dayMeta.key)
              const isOpen = periods.length > 0
              const dayError = errors?.[dayMeta.key]

              return (
                <div
                  key={dayMeta.key}
                  className={[
                    "rounded-card border p-4 transition-colors hover:border-primary-border",
                    dayError
                      ? "border-error/60 bg-error/5"
                      : "border-outline-variant/80 bg-surface",
                  ].join(" ")}
                >
                  <div className="flex flex-col gap-3 lg:flex-row lg:items-start lg:justify-between">
                    {/* Day Toggle & Status */}
                    <div className="flex min-w-56 items-center justify-between gap-3 pt-1">
                      <SettingsSwitch
                        name={`day-open-${dayMeta.key}`}
                        label={dayMeta.label}
                        checked={isOpen}
                        disabled={disabled}
                        onChange={(event) =>
                          handleToggleDayOpen(dayMeta.key, event.target.checked)
                        }
                      />

                      <Badge
                        variant={isOpen ? "success" : "default"}
                        size="sm"
                        dot
                      >
                        {isOpen ? "Open" : "Closed"}
                      </Badge>
                    </div>

                    {/* Periods or Closed Note */}
                    <div className="flex-1 space-y-2.5">
                      {!isOpen ? (
                        <div className="flex flex-wrap items-center justify-between gap-2 py-1">
                          <span className="text-sm text-on-surface-variant">
                            Closed — no public or internal bookings accepted
                          </span>
                        </div>
                      ) : (
                        <>
                          {periods.map((period, index) => (
                            <div
                              key={period.id}
                              className="flex flex-wrap items-center gap-2.5"
                            >
                              <div className="w-32 tabular-nums sm:w-36 [&_input]:rounded-full [&_input]:bg-primary-soft/30">
                                <Input
                                  name={`${dayMeta.key}-start-${index}`}
                                  type="time"
                                  inputSize="sm"
                                  aria-label={`${dayMeta.label} period ${index + 1} opening time`}
                                  value={period.startTime}
                                  disabled={disabled}
                                  onChange={(event) =>
                                    handlePeriodTimeChange(
                                      dayMeta.key,
                                      period.id,
                                      "startTime",
                                      event.target.value
                                    )
                                  }
                                />
                              </div>

                              <span className="text-xs font-medium text-on-surface-variant">
                                to
                              </span>

                              <div className="w-32 tabular-nums sm:w-36 [&_input]:rounded-full [&_input]:bg-primary-soft/30">
                                <Input
                                  name={`${dayMeta.key}-end-${index}`}
                                  type="time"
                                  inputSize="sm"
                                  aria-label={`${dayMeta.label} period ${index + 1} closing time`}
                                  value={period.endTime}
                                  disabled={disabled}
                                  onChange={(event) =>
                                    handlePeriodTimeChange(
                                      dayMeta.key,
                                      period.id,
                                      "endTime",
                                      event.target.value
                                    )
                                  }
                                />
                              </div>

                              {periods.length > 1 && (
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  disabled={disabled}
                                  aria-label={`Remove ${dayMeta.label} period ${index + 1}`}
                                  onClick={() =>
                                    handleRemovePeriod(dayMeta.key, period.id)
                                  }
                                  icon={
                                    <span className="material-symbols-outlined text-[16px]">
                                      delete
                                    </span>
                                  }
                                >
                                  Remove
                                </Button>
                              )}
                            </div>
                          ))}

                          <div className="pt-0.5">
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              disabled={disabled}
                              onClick={() => handleAddPeriod(dayMeta.key)}
                              icon={
                                <span className="material-symbols-outlined text-[16px]">
                                  add
                                </span>
                              }
                            >
                              Add Period
                            </Button>
                          </div>
                        </>
                      )}

                      {dayError && (
                        <p className="text-xs font-medium text-error" role="alert">
                          {dayError}
                        </p>
                      )}
                    </div>
                  </div>
                </div>
              )
            })}
          </div>
        </div>
      </Card>

      {/* Card 2: Business Holidays & Closures */}
      <Card variant="outlined" padding="lg">
        <div className="space-y-5">
          <div>
            <h2 className="text-base font-semibold text-on-surface">
              Business Holidays &amp; Closures
            </h2>
            <p className="mt-1 text-sm text-on-surface-variant">
              Add full-day closures (such as public holidays or studio breaks).
              Duplicate holiday dates are not allowed.
            </p>
          </div>

          <Divider />

          {sortedHolidays.length === 0 ? (
            <EmptyState
              size="sm"
              iconName="event_busy"
              title="No holidays scheduled"
              description="Add a full-day closure date below whenever your business is closed."
            />
          ) : (
            <ul className="divide-y divide-outline-variant/60 rounded-control border border-outline-variant/80 bg-surface">
              {sortedHolidays.map((holiday) => (
                <li
                  key={holiday.id}
                  className="flex flex-wrap items-center justify-between gap-3 px-4 py-3"
                >
                  <div className="flex min-w-0 flex-wrap items-center gap-2.5">
                    <span className="text-sm font-medium tabular-nums text-on-surface">
                      {holiday.date}
                    </span>
                    <span className="text-on-surface-variant">—</span>
                    <span className="truncate text-sm text-on-surface">
                      {holiday.name?.trim() || "Business Closure"}
                    </span>
                    <Badge variant="warning" size="sm">
                      Full-Day Closure
                    </Badge>
                  </div>

                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={disabled || removingHolidayId === holiday.id}
                    loading={removingHolidayId === holiday.id}
                    onClick={() => onRemoveHoliday(holiday.id)}
                  >
                    Remove
                  </Button>
                </li>
              ))}
            </ul>
          )}

          <Divider />

          {/* Add Holiday Form (kept as div to avoid nested <form> inside BusinessSettingsPage) */}
          <div className="grid grid-cols-1 items-start gap-4 md:grid-cols-12">
            <div className="md:col-span-4">
              <Input
                name="holidayDate"
                type="date"
                label="Holiday Date"
                required
                value={newHolidayDate}
                error={holidayDateError}
                disabled={disabled || isAddingHoliday}
                onChange={(event) => {
                  setNewHolidayDate(event.target.value)
                  if (holidayDateError) {
                    setHolidayDateError(undefined)
                  }
                }}
              />
            </div>

            <div className="md:col-span-5">
              <Input
                name="holidayName"
                type="text"
                label="Holiday Name / Reason"
                placeholder="e.g. Christmas Day"
                value={newHolidayName}
                disabled={disabled || isAddingHoliday}
                onChange={(event) => setNewHolidayName(event.target.value)}
                onKeyDown={(event) => {
                  if (event.key === "Enter") {
                    event.preventDefault()
                    void handleAddHolidaySubmit()
                  }
                }}
              />
            </div>

            <div className="md:col-span-3 md:pt-7">
              <Button
                type="button"
                variant="primary"
                size="md"
                fullWidth
                disabled={disabled}
                loading={isAddingHoliday}
                onClick={() => void handleAddHolidaySubmit()}
              >
                + Add Holiday
              </Button>
            </div>
          </div>
        </div>
      </Card>
    </div>
  )
}

export default OperatingHoursTab

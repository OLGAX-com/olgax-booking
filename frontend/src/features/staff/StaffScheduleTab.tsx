import { useCallback, useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Checkbox from "../../components/ui/Checkbox"
import LoadingState from "../../components/ui/LoadingState"
import Toast from "../../components/ui/Toast"
import { isApiError } from "../../lib/apiClient"
import {
  getStaffSchedule,
  replaceStaffSchedule,
  type StaffDaySchedule,
  type StaffScheduleResponse,
} from "./staffScheduleApi"

export interface StaffScheduleTabProps {
  businessId: string
  staffMemberId: string
  canEdit?: boolean
  onSaved?: (schedule: StaffScheduleResponse) => void
}

const WEEKDAY_LABELS: Record<string, string> = {
  monday: "Monday",
  tuesday: "Tuesday",
  wednesday: "Wednesday",
  thursday: "Thursday",
  friday: "Friday",
  saturday: "Saturday",
  sunday: "Sunday",
}

const DEFAULT_SHIFT = { startTime: "09:00", endTime: "17:00" }

function serializeDays(days: readonly StaffDaySchedule[]): string {
  return JSON.stringify(
    days.map((day) => ({
      dayOfWeek: day.dayOfWeek,
      shifts: day.shifts.map((shift) => ({
        startTime: shift.startTime,
        endTime: shift.endTime,
        effectiveFrom: shift.effectiveFrom ?? null,
        effectiveTo: shift.effectiveTo ?? null,
      })),
    }))
  )
}

/**
 * Reusable Working Hours tab editor for a staff member (`M3-F05` / Task 50).
 * Stores local clock times (`HH:mm`) without UTC offset conversion.
 */
function StaffScheduleTab({
  businessId,
  staffMemberId,
  canEdit = true,
  onSaved,
}: StaffScheduleTabProps) {
  const [businessTimeZone, setBusinessTimeZone] = useState("Asia/Colombo")
  const [savedDays, setSavedDays] = useState<StaffDaySchedule[]>([])
  const [draftDays, setDraftDays] = useState<StaffDaySchedule[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [toastMessage, setToastMessage] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const requestKey =
    businessId && staffMemberId
      ? `${businessId}:${staffMemberId}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    getStaffSchedule(businessId, staffMemberId, controller.signal)
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setBusinessTimeZone(response.businessTimeZone)
        setSavedDays(response.days)
        setDraftDays(response.days)
        setLoadError(null)
        setSaveError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to load recurring staff schedule."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, staffMemberId, requestKey])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

  const hasChanges = useMemo(
    () => serializeDays(savedDays) !== serializeDays(draftDays),
    [savedDays, draftDays]
  )

  const handleToggleDay = useCallback((dayOfWeek: string, enabled: boolean) => {
    setSaveError(null)
    setDraftDays((prev) =>
      prev.map((day) => {
        if (day.dayOfWeek !== dayOfWeek) {
          return day
        }

        return {
          ...day,
          shifts: enabled ? [{ ...DEFAULT_SHIFT }] : [],
        }
      })
    )
  }, [])

  const handleAddShift = useCallback((dayOfWeek: string) => {
    setSaveError(null)
    setDraftDays((prev) =>
      prev.map((day) => {
        if (day.dayOfWeek !== dayOfWeek) {
          return day
        }

        return {
          ...day,
          shifts: [...day.shifts, { startTime: "13:00", endTime: "17:00" }],
        }
      })
    )
  }, [])

  const handleRemoveShift = useCallback((dayOfWeek: string, index: number) => {
    setSaveError(null)
    setDraftDays((prev) =>
      prev.map((day) => {
        if (day.dayOfWeek !== dayOfWeek) {
          return day
        }

        return {
          ...day,
          shifts: day.shifts.filter((_, idx) => idx !== index),
        }
      })
    )
  }, [])

  const handleShiftTimeChange = useCallback(
    (
      dayOfWeek: string,
      index: number,
      field: "startTime" | "endTime",
      value: string
    ) => {
      setSaveError(null)
      setDraftDays((prev) =>
        prev.map((day) => {
          if (day.dayOfWeek !== dayOfWeek) {
            return day
          }

          return {
            ...day,
            shifts: day.shifts.map((shift, idx) =>
              idx === index ? { ...shift, [field]: value } : shift
            ),
          }
        })
      )
    },
    []
  )

  const handleSave = useCallback(async () => {
    if (!canEdit || saving) {
      return
    }

    setSaving(true)
    setSaveError(null)

    try {
      const updated = await replaceStaffSchedule(businessId, staffMemberId, {
        days: draftDays.map((day) => ({
          dayOfWeek: day.dayOfWeek,
          shifts: day.shifts.map((shift) => ({
            startTime: shift.startTime,
            endTime: shift.endTime,
            effectiveFrom: shift.effectiveFrom ?? null,
            effectiveTo: shift.effectiveTo ?? null,
          })),
        })),
      })

      setBusinessTimeZone(updated.businessTimeZone)
      setSavedDays(updated.days)
      setDraftDays(updated.days)
      setToastMessage("Working hours updated.")
      onSaved?.(updated)
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Failed to save staff schedule."
      setSaveError(message)
    } finally {
      setSaving(false)
    }
  }, [businessId, staffMemberId, draftDays, canEdit, saving, onSaved])

  if (loading) {
    return (
      <LoadingState
        variant="spinner"
        title="Loading working hours..."
        size="sm"
      />
    )
  }

  if (loadError) {
    return (
      <Alert
        variant="error"
        title="Unable to load staff schedule"
        description={loadError}
        actionLabel="Retry"
        onAction={() => setReloadNonce((nonce) => nonce + 1)}
      />
    )
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h3 className="text-sm font-semibold text-on-surface">
            Recurring Weekly Working Hours
          </h3>
          <p className="text-xs text-on-surface-variant">
            Configure weekly recurring shifts using business-local clock times.
          </p>
        </div>

        <Badge variant="info" size="sm">
          {businessTimeZone}
        </Badge>
      </div>

      {saveError && (
        <Alert
          variant="error"
          title="Could not save working hours"
          description={saveError}
          dismissible
          onDismiss={() => setSaveError(null)}
        />
      )}

      <div className="divide-y divide-outline-variant/40 rounded-card border border-outline-variant/60 bg-surface">
        {draftDays.map((day) => {
          const isWorking = day.shifts.length > 0
          const dayLabel = WEEKDAY_LABELS[day.dayOfWeek] ?? day.dayOfWeek

          return (
            <div
              key={day.dayOfWeek}
              className="flex flex-col gap-3 px-4 py-3 sm:flex-row sm:items-start sm:justify-between"
            >
              <div className="min-w-36 pt-1">
                <Checkbox
                  id={`staff-day-${staffMemberId}-${day.dayOfWeek}`}
                  name={`staff-day-${day.dayOfWeek}`}
                  checked={isWorking}
                  disabled={!canEdit || saving}
                  onChange={(event) =>
                    handleToggleDay(day.dayOfWeek, event.target.checked)
                  }
                  label={dayLabel}
                  fullWidth={false}
                />
              </div>

              <div className="flex flex-1 flex-col gap-2">
                {!isWorking ? (
                  <span className="pt-1 text-xs text-on-surface-variant">
                    Day off
                  </span>
                ) : (
                  day.shifts.map((shift, index) => (
                    <div
                      key={`${day.dayOfWeek}-${index}`}
                      className="flex flex-wrap items-center gap-2"
                    >
                      <input
                        type="time"
                        aria-label={`${dayLabel} shift ${index + 1} start time`}
                        value={shift.startTime}
                        disabled={!canEdit || saving}
                        onChange={(event) =>
                          handleShiftTimeChange(
                            day.dayOfWeek,
                            index,
                            "startTime",
                            event.target.value
                          )
                        }
                        className="min-h-9 rounded-control border border-outline-variant bg-surface px-2.5 text-sm text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50"
                      />
                      <span className="text-xs text-on-surface-variant">
                        to
                      </span>
                      <input
                        type="time"
                        aria-label={`${dayLabel} shift ${index + 1} end time`}
                        value={shift.endTime}
                        disabled={!canEdit || saving}
                        onChange={(event) =>
                          handleShiftTimeChange(
                            day.dayOfWeek,
                            index,
                            "endTime",
                            event.target.value
                          )
                        }
                        className="min-h-9 rounded-control border border-outline-variant bg-surface px-2.5 text-sm text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary disabled:opacity-50"
                      />

                      {canEdit && (
                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          disabled={saving}
                          onClick={() =>
                            handleRemoveShift(day.dayOfWeek, index)
                          }
                        >
                          Remove
                        </Button>
                      )}
                    </div>
                  ))
                )}

                {canEdit && isWorking && (
                  <div>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      disabled={saving}
                      onClick={() => handleAddShift(day.dayOfWeek)}
                    >
                      + Add shift
                    </Button>
                  </div>
                )}
              </div>
            </div>
          )
        })}
      </div>

      {canEdit && (
        <div className="flex items-center justify-end gap-2 pt-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={!hasChanges || saving}
            onClick={() => {
              setSaveError(null)
              setDraftDays(savedDays)
            }}
          >
            Reset
          </Button>
          <Button
            type="button"
            variant="primary"
            size="sm"
            loading={saving}
            disabled={!hasChanges}
            onClick={() => void handleSave()}
          >
            Save Schedule
          </Button>
        </div>
      )}

      <Toast
        isOpen={toastMessage !== null}
        variant="success"
        title="Saved"
        message={toastMessage ?? ""}
        onClose={() => setToastMessage(null)}
      />
    </div>
  )
}

export default StaffScheduleTab

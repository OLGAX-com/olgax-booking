import { useCallback, useEffect, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import ConfirmationDialog from "../../components/ui/ConfirmationDialog"
import EmptyState from "../../components/ui/EmptyState"
import LoadingState from "../../components/ui/LoadingState"
import Modal from "../../components/ui/Modal"
import Select from "../../components/ui/Select"
import Textarea from "../../components/ui/Textarea"
import Toast from "../../components/ui/Toast"
import { isApiError } from "../../lib/apiClient"
import { formatDateTime } from "../../lib/format"
import {
  createStaffException,
  deleteStaffException,
  listStaffExceptions,
  type StaffExceptionItem,
  type StaffExceptionType,
} from "./staffExceptionsApi"

export interface StaffExceptionsTabProps {
  businessId: string
  staffMemberId: string
  businessTimeZone?: string
  canEdit?: boolean
  onChanged?: () => void
}

const EXCEPTION_TYPE_OPTIONS = [
  { label: "Extra Availability", value: "extraAvailability" },
]

/**
 * Reusable Staff Time Off & Availability Exceptions panel (`M3-F06` / Task 51).
 */
function StaffExceptionsTab({
  businessId,
  staffMemberId,
  businessTimeZone,
  canEdit = true,
  onChanged,
}: StaffExceptionsTabProps) {
  const [items, setItems] = useState<StaffExceptionItem[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const [isAddOpen, setIsAddOpen] = useState(false)
  const [exceptionType, setExceptionType] =
    useState<StaffExceptionType>("blocked")
  const [startLocal, setStartLocal] = useState("")
  const [endLocal, setEndLocal] = useState("")
  const [reason, setReason] = useState("")
  const [formError, setFormError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const [pendingDelete, setPendingDelete] =
    useState<StaffExceptionItem | null>(null)
  const [deleting, setDeleting] = useState(false)
  const [toastMessage, setToastMessage] = useState<string | null>(null)

  const requestKey =
    businessId && staffMemberId
      ? `${businessId}:${staffMemberId}:${reloadNonce}`
      : null

  useEffect(() => {
    if (!requestKey) {
      return
    }

    const controller = new AbortController()

    listStaffExceptions(businessId, staffMemberId, undefined, controller.signal)
      .then((data) => {
        if (controller.signal.aborted) {
          return
        }

        setItems(data)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message = isApiError(error)
          ? error.detail || error.message
          : "Unable to load availability exceptions."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, staffMemberId, requestKey])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

  const handleOpenAdd = useCallback(() => {
    setExceptionType("blocked")
    setStartLocal("")
    setEndLocal("")
    setReason("")
    setFormError(null)
    setIsAddOpen(true)
  }, [])

  const handleCreate = useCallback(async () => {
    if (!canEdit || submitting) {
      return
    }

    if (!startLocal || !endLocal) {
      setFormError("Please specify both start and end date/time.")
      return
    }

    const startDate = new Date(startLocal)
    const endDate = new Date(endLocal)
    if (Number.isNaN(startDate.getTime()) || Number.isNaN(endDate.getTime())) {
      setFormError("Please enter valid start and end timestamps.")
      return
    }

    if (endDate <= startDate) {
      setFormError("End timestamp must be later than start timestamp.")
      return
    }

    setSubmitting(true)
    setFormError(null)

    try {
      const created = await createStaffException(businessId, staffMemberId, {
        startAt: startDate.toISOString(),
        endAt: endDate.toISOString(),
        exceptionType,
        reason: reason.trim() || null,
      })

      setItems((prev) =>
        [...prev, created].sort((a, b) => a.startAt.localeCompare(b.startAt))
      )
      setIsAddOpen(false)
      setToastMessage("Availability exception added.")
      onChanged?.()
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Unable to create availability exception."
      setFormError(message)
    } finally {
      setSubmitting(false)
    }
  }, [
    businessId,
    staffMemberId,
    canEdit,
    submitting,
    startLocal,
    endLocal,
    exceptionType,
    reason,
    onChanged,
  ])

  const handleConfirmDelete = useCallback(async () => {
    if (!pendingDelete || deleting) {
      return
    }

    setDeleting(true)
    try {
      await deleteStaffException(businessId, staffMemberId, pendingDelete.id)
      setItems((prev) => prev.filter((item) => item.id !== pendingDelete.id))
      setPendingDelete(null)
      setToastMessage("Availability exception removed.")
      onChanged?.()
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Unable to delete availability exception."
      setLoadError(message)
      setPendingDelete(null)
    } finally {
      setDeleting(false)
    }
  }, [businessId, staffMemberId, pendingDelete, deleting, onChanged])

  if (loading) {
    return (
      <LoadingState
        variant="spinner"
        title="Loading time off & exceptions..."
        size="sm"
      />
    )
  }

  if (loadError) {
    return (
      <Alert
        variant="error"
        title="Unable to load availability exceptions"
        description={loadError}
        actionLabel="Retry"
        onAction={() => setReloadNonce((nonce) => nonce + 1)}
      />
    )
  }

  const clock = new Intl.DateTimeFormat("en-GB", {
    timeZone: businessTimeZone, hour: "2-digit", minute: "2-digit", hourCycle: "h23",
  })

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h3 className="text-sm font-semibold text-on-surface">
            Time Off &amp; Availability Exceptions
          </h3>
          <p className="text-xs text-on-surface-variant">
            Block specific dates/hours for leave or grant extra availability
            outside weekly hours. Times shown in {clock.resolvedOptions().timeZone}.
          </p>
        </div>

        {canEdit && (
          <Button
            type="button"
            variant="primary"
            size="sm"
            onClick={handleOpenAdd}
          >
            Add Exception
          </Button>
        )}
      </div>

      {items.length === 0 ? (
        <EmptyState
          size="sm"
          title="No availability exceptions"
          description="This staff member currently follows their recurring weekly schedule with no overrides."
          actionLabel={canEdit ? "Add Exception" : undefined}
          onAction={canEdit ? handleOpenAdd : undefined}
        />
      ) : (
        <div className="space-y-3">
          {items.map((item) => {
            const isBlocked = item.exceptionType === "blocked"
            const fullDay = isBlocked && clock.format(new Date(item.startAt)) === "00:00" &&
              clock.format(new Date(item.endAt)) === "00:00"
            return (
              <div
                key={item.id}
                className={`flex flex-col gap-3 rounded-card border border-outline-variant/60 border-l-4 bg-surface p-4 sm:flex-row sm:items-center sm:justify-between ${isBlocked ? "border-l-amber-400" : "border-l-primary"}`}
              >
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge variant={isBlocked ? "warning" : "success"} size="sm">
                      {fullDay ? "Day off" : isBlocked ? "Time off" : "Custom hours"}
                    </Badge>
                    <span className="text-sm font-medium text-on-surface tabular-nums">
                      {formatDateTime(item.startAt, {
                        timeZone: businessTimeZone,
                      })}{" "}
                      &ndash;{" "}
                      {formatDateTime(item.endAt, {
                        timeZone: businessTimeZone,
                      })}
                    </span>
                  </div>

                  {item.reason && (
                    <p className="break-all text-sm text-on-surface-variant">
                      {item.reason}
                    </p>
                  )}
                </div>

                {canEdit && (
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => setPendingDelete(item)}
                  >
                    Remove
                  </Button>
                )}
              </div>
            )
          })}
        </div>
      )}

      <Modal
        isOpen={isAddOpen}
        onClose={() => !submitting && setIsAddOpen(false)}
        title="Add Availability Exception"
        description={`Enter times in your device time zone (${Intl.DateTimeFormat().resolvedOptions().timeZone}).`}
        footer={
          <div className="flex items-center justify-end gap-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              disabled={submitting}
              onClick={() => setIsAddOpen(false)}
            >
              Cancel
            </Button>
            <Button
              type="button"
              variant="primary"
              size="sm"
              loading={submitting}
              onClick={() => void handleCreate()}
            >
              Save Exception
            </Button>
          </div>
        }
      >
        <div className="space-y-4">
          {formError && (
            <Alert variant="error" title="Invalid exception" description={formError} />
          )}

          <Select
            label="Exception Type"
            name="exceptionType"
            placeholder="Time off / Blocked"
            value={exceptionType === "blocked" ? "" : exceptionType}
            options={EXCEPTION_TYPE_OPTIONS}
            onChange={(event) =>
              setExceptionType((event.target.value || "blocked") as StaffExceptionType)
            }
          />

          <div className="grid gap-3 sm:grid-cols-2">
            <div className="space-y-1">
              <label
                htmlFor={`exc-start-${staffMemberId}`}
                className="block text-sm font-medium text-on-surface"
              >
                Start Date &amp; Time
              </label>
              <input
                id={`exc-start-${staffMemberId}`}
                type="datetime-local"
                value={startLocal}
                onChange={(event) => setStartLocal(event.target.value)}
                className="min-h-10 w-full rounded-control border border-outline-variant bg-surface px-3 text-sm text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
              />
            </div>

            <div className="space-y-1">
              <label
                htmlFor={`exc-end-${staffMemberId}`}
                className="block text-sm font-medium text-on-surface"
              >
                End Date &amp; Time
              </label>
              <input
                id={`exc-end-${staffMemberId}`}
                type="datetime-local"
                value={endLocal}
                onChange={(event) => setEndLocal(event.target.value)}
                className="min-h-10 w-full rounded-control border border-outline-variant bg-surface px-3 text-sm text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary"
              />
            </div>
          </div>

          <Textarea
            label="Reason (Optional)"
            name="reason"
            placeholder="e.g., Annual leave, medical appointment, or weekend overtime"
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            rows={3}
          />
        </div>
      </Modal>

      <ConfirmationDialog
        isOpen={pendingDelete !== null}
        onClose={() => !deleting && setPendingDelete(null)}
        onConfirm={() => void handleConfirmDelete()}
        variant="danger"
        title="Remove availability exception?"
        description="Removing this override immediately restores the staff member's underlying weekly schedule for that window."
        confirmText="Remove Exception"
        loading={deleting}
      />

      <Toast
        isOpen={toastMessage !== null}
        variant="success"
        title="Updated"
        message={toastMessage ?? ""}
        onClose={() => setToastMessage(null)}
      />
    </div>
  )
}

export default StaffExceptionsTab

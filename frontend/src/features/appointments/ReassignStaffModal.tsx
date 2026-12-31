import { useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import LoadingState from "../../components/ui/LoadingState"
import Modal from "../../components/ui/Modal"
import Select from "../../components/ui/Select"
import { isApiError } from "../../lib/apiClient"
import { formatTimestampTime } from "../../lib/format"
import { listStaff, type StaffMemberItem } from "../staff/staffApi"
import {
  reassignAppointmentStaff,
  type AppointmentDetail,
} from "./appointmentsApi"

export interface ReassignStaffModalProps {
  isOpen: boolean
  businessId: string
  appointment: AppointmentDetail
  onClose: () => void
  onReassigned: (updated: AppointmentDetail) => void
}

/**
 * Owner/Admin modal for reassigning eligible, available staff members to service segments
 * on a `Pending` or `Confirmed` appointment (`M2-F07` / `OLGAXBOOK-41`).
 */
function ReassignStaffModal({
  isOpen,
  businessId,
  appointment,
  onClose,
  onReassigned,
}: ReassignStaffModalProps) {
  const orderedSegments = useMemo(
    () =>
      [...appointment.services].sort(
        (a, b) => a.sequenceOrder - b.sequenceOrder
      ),
    [appointment.services]
  )

  const initialDraft = useMemo(() => {
    const map: Record<number, string> = {}
    for (const seg of orderedSegments) {
      map[seg.sequenceOrder] = seg.staffMemberId
    }
    return map
  }, [orderedSegments])

  const [staffMembers, setStaffMembers] = useState<StaffMemberItem[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [draftAssignments, setDraftAssignments] =
    useState<Record<number, string>>(initialDraft)
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)

  const requestKey = isOpen && businessId ? `${businessId}:${appointment.id}` : null

  useEffect(() => {
    if (!requestKey || !businessId) {
      return
    }

    const controller = new AbortController()

    listStaff(
      businessId,
      {
        isActive: true,
        page: 1,
        pageSize: 100,
        sortBy: "fullName",
        sortDirection: "asc",
      },
      controller.signal
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }
        setStaffMembers(response.items)
        setDraftAssignments(initialDraft)
        setLoadError(null)
        setSubmitError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        setLoadError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to load active staff members."
        )
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, initialDraft, requestKey])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

  const staffOptions = useMemo(
    () =>
      staffMembers.map((member) => ({
        label: member.jobTitle
          ? `${member.fullName} — ${member.jobTitle}`
          : member.fullName,
        value: member.id,
      })),
    [staffMembers]
  )

  const hasChanges = orderedSegments.some(
    (seg) =>
      (draftAssignments[seg.sequenceOrder] ?? seg.staffMemberId) !==
      seg.staffMemberId
  )

  const handleClose = () => {
    if (isSubmitting) {
      return
    }
    setSubmitError(null)
    onClose()
  }

  const handleSubmit = async () => {
    setSubmitError(null)

    const assignments = orderedSegments.map((seg) => ({
      sequenceOrder: seg.sequenceOrder,
      staffMemberId: draftAssignments[seg.sequenceOrder] ?? seg.staffMemberId,
    }))

    if (assignments.some((a) => !a.staffMemberId)) {
      setSubmitError("Select a staff member for every service segment.")
      return
    }

    setIsSubmitting(true)

    try {
      const updated = await reassignAppointmentStaff(
        businessId,
        appointment.id,
        { assignments }
      )
      onReassigned(updated)
    } catch (error: unknown) {
      if (isApiError(error)) {
        setSubmitError(
          error.detail ||
            error.message ||
            "Unable to reassign staff. Check eligibility and availability."
        )
      } else {
        setSubmitError("Unable to reassign staff. Please try again.")
      }
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <Modal
      isOpen={isOpen}
      onClose={handleClose}
      title="Reassign Staff"
      description="Assign eligible, available staff members to each service segment. Historical pricing snapshots stay unchanged."
      size="md"
      closeOnBackdropClick={!isSubmitting}
      closeOnEscape={!isSubmitting}
      footer={
        <>
          <Button
            type="button"
            variant="outline"
            disabled={isSubmitting}
            onClick={handleClose}
          >
            Cancel
          </Button>
          <Button
            type="button"
            variant="primary"
            loading={isSubmitting}
            disabled={isSubmitting || loading || !hasChanges}
            onClick={handleSubmit}
          >
            Save Assignments
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        {loadError && (
          <Alert
            variant="error"
            title="Could not load staff"
            description={loadError}
          />
        )}

        {submitError && (
          <Alert
            variant="error"
            title="Could not reassign staff"
            description={submitError}
          />
        )}

        {loading ? (
          <LoadingState
            variant="spinner"
            title="Loading active staff..."
            size="sm"
          />
        ) : (
          <ul className="space-y-3">
            {orderedSegments.map((segment) => {
              const startLabel = formatTimestampTime(segment.startsAtUtc, {
                timeZone: appointment.businessTimeZoneId,
              })
              const endLabel = formatTimestampTime(segment.endsAtUtc, {
                timeZone: appointment.businessTimeZoneId,
              })

              const currentValue =
                draftAssignments[segment.sequenceOrder] ?? segment.staffMemberId

              const optionsForSegment = staffOptions.some(
                (opt) => opt.value === segment.staffMemberId
              )
                ? staffOptions
                : [
                    {
                      label: `${segment.staffName} (Current)`,
                      value: segment.staffMemberId,
                    },
                    ...staffOptions,
                  ]

              return (
                <li
                  key={segment.sequenceOrder}
                  className={`space-y-3 rounded-card border p-4 ${currentValue === segment.staffMemberId
                    ? "border-outline-variant/60 bg-surface"
                    : "border-primary-border bg-primary-soft/60"}`}
                >
                  <div>
                    <p className="text-sm font-medium text-on-surface">
                      {segment.serviceName}
                      {currentValue !== segment.staffMemberId && <span className="ml-2 text-xs text-primary">Changed</span>}
                    </p>
                    <p className="text-xs text-on-surface-variant">
                      {startLabel} – {endLabel} ({segment.durationMinutes} min) · Currently {segment.staffName}
                    </p>
                  </div>

                  <Select
                    label="Assigned Staff Member"
                    name={`reassign-segment-${segment.sequenceOrder}`}
                    options={optionsForSegment}
                    value={currentValue}
                    disabled={isSubmitting}
                    onChange={(event) => {
                      const nextStaffId = event.target.value
                      setDraftAssignments((current) => ({
                        ...current,
                        [segment.sequenceOrder]: nextStaffId,
                      }))
                      setSubmitError(null)
                    }}
                  />
                </li>
              )
            })}
          </ul>
        )}
      </div>
    </Modal>
  )
}

export default ReassignStaffModal

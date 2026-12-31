import { useCallback, useEffect, useMemo, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Checkbox from "../../components/ui/Checkbox"
import EmptyState from "../../components/ui/EmptyState"
import LoadingState from "../../components/ui/LoadingState"
import Toast from "../../components/ui/Toast"
import { isApiError } from "../../lib/apiClient"
import { formatMoney } from "../../lib/format"
import {
  getSelectableBusinessServices,
  getStaffAssignedServices,
  replaceStaffAssignedServices,
  type SelectableBusinessService,
} from "./staffServicesApi"

export interface StaffServicesTabProps {
  businessId: string
  staffMemberId: string
  canEdit?: boolean
  onSaved?: (serviceIds: string[]) => void
}

function areIdSetsEqual(left: readonly string[], right: readonly string[]): boolean {
  if (left.length !== right.length) {
    return false
  }
  const rightSet = new Set(right)
  return left.every((id) => rightSet.has(id))
}

/**
 * Reusable Assigned Services panel for a staff member's profile (`M3-F04` / Task 49).
 * Lets Owners/Admins toggle which business services a staff member is qualified to perform.
 */
function StaffServicesTab({
  businessId,
  staffMemberId,
  canEdit = true,
  onSaved,
}: StaffServicesTabProps) {
  const [services, setServices] = useState<SelectableBusinessService[]>([])
  const [savedServiceIds, setSavedServiceIds] = useState<string[]>([])
  const [selectedServiceIds, setSelectedServiceIds] = useState<string[]>([])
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

    Promise.all([
      getSelectableBusinessServices(businessId, controller.signal),
      getStaffAssignedServices(businessId, staffMemberId, controller.signal),
    ])
      .then(([catalogServices, assignedResponse]) => {
        if (controller.signal.aborted) {
          return
        }

        const assignedIds = assignedResponse.services.map(
          (service) => service.serviceId
        )
        setServices(catalogServices)
        setSavedServiceIds(assignedIds)
        setSelectedServiceIds(assignedIds)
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
          : "Unable to load services for this staff member."
        setLoadError(message)
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, staffMemberId, requestKey])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

  const hasChanges = useMemo(
    () => !areIdSetsEqual(savedServiceIds, selectedServiceIds),
    [savedServiceIds, selectedServiceIds]
  )

  const handleToggleService = useCallback((serviceId: string) => {
    setSaveError(null)
    setSelectedServiceIds((prev) =>
      prev.includes(serviceId)
        ? prev.filter((id) => id !== serviceId)
        : [...prev, serviceId]
    )
  }, [])

  const handleSave = useCallback(async () => {
    if (!canEdit || saving) {
      return
    }

    setSaving(true)
    setSaveError(null)

    try {
      const updated = await replaceStaffAssignedServices(
        businessId,
        staffMemberId,
        selectedServiceIds
      )
      const nextIds = updated.services.map((service) => service.serviceId)
      setSavedServiceIds(nextIds)
      setSelectedServiceIds(nextIds)
      setToastMessage("Assigned services updated.")
      onSaved?.(nextIds)
    } catch (error: unknown) {
      const message = isApiError(error)
        ? error.detail || error.message
        : "Failed to save assigned services."
      setSaveError(message)
    } finally {
      setSaving(false)
    }
  }, [businessId, staffMemberId, selectedServiceIds, canEdit, saving, onSaved])

  if (loading) {
    return (
      <LoadingState
        variant="spinner"
        title="Loading assigned services..."
        size="sm"
      />
    )
  }

  if (loadError) {
    return (
      <Alert
        variant="error"
        title="Unable to load service assignments"
        description={loadError}
        actionLabel="Retry"
        onAction={() => setReloadNonce((nonce) => nonce + 1)}
      />
    )
  }

  if (services.length === 0) {
    return (
      <EmptyState
        size="sm"
        title="No services configured yet"
        description="Create at least one service in your catalogue before assigning services to staff members."
      />
    )
  }

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h3 className="text-sm font-semibold text-on-surface">
            Assigned Services
          </h3>
          <p className="text-xs text-on-surface-variant">
            Select which services this staff member is qualified to perform.
          </p>
        </div>

        <Badge variant="info" size="sm">
          {selectedServiceIds.length} selected
        </Badge>
      </div>

      {saveError && (
        <Alert
          variant="error"
          title="Could not update assignments"
          description={saveError}
          dismissible
          onDismiss={() => setSaveError(null)}
        />
      )}

      <div className="grid gap-3 sm:grid-cols-2">
        {services.map((service) => {
          const isChecked = selectedServiceIds.includes(service.id)
          return (
            <div
              key={service.id}
              className={`flex flex-wrap items-center justify-between gap-2 rounded-card border p-4 tabular-nums transition-colors ${isChecked
                ? "border-primary-border bg-primary-soft/50"
                : "border-outline-variant/60 bg-surface hover:border-primary-border"
              }`}
            >
              <Checkbox
                id={`staff-service-${staffMemberId}-${service.id}`}
                name={`staff-service-${service.id}`}
                checked={isChecked}
                disabled={!canEdit || saving}
                onChange={() => handleToggleService(service.id)}
                label={service.name}
                helperText={`${service.durationMinutes} min • ${formatMoney(service.price)}`}
                fullWidth={false}
              />

              <Badge
                variant={service.isActive ? "success" : "default"}
                size="sm"
              >
                {service.isActive ? "Active" : "Inactive"}
              </Badge>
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
              setSelectedServiceIds(savedServiceIds)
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
            Save Assignments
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

export default StaffServicesTab

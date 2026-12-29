import { useCallback, useEffect, useRef, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import Toast from "../../components/ui/Toast"
import {
  useWorkspace,
  type BusinessRole as WorkspaceRole,
} from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import {
  getBusinessProfile,
  toWorkspaceSummary,
  updateBusinessProfile,
  updateBusinessStatus,
  type BusinessProfileResponse,
  type UpdateBusinessProfileRequest,
} from "../workspaces/workspacesApi"
import BusinessSettingsPage from "./BusinessSettingsPage"
import BusinessProfileTab from "./components/BusinessProfileTab"
import {
  createBusinessHoliday,
  deleteBusinessHoliday,
  getBusinessAuditLogs,
  getBusinessHolidays,
  getBusinessOperatingHours,
  getBusinessSettings,
  updateBusinessOperatingHours,
  updateBusinessSettings,
} from "./settingsApi"
import type {
  AuditLogQueryParams,
  AuditLogsResponse,
  BusinessHolidayItem,
  BusinessRole as SettingsRole,
  BusinessSettingsResponse,
  CreateBusinessHolidayRequest,
  DayOperatingHours,
  SettingsToastState,
  UpdateBusinessOperatingHoursRequest,
  UpdateBusinessSettingsRequest,
} from "./types"

function mapWorkspaceRole(role?: WorkspaceRole): SettingsRole {
  switch (role) {
    case "admin":
      return "Admin"
    case "staff":
      return "Staff"
    case "owner":
    default:
      return "Owner"
  }
}

/**
 * Route-connected container for `/b/:businessId/settings` (`M5-F04`, `M5-F05`, `M5-F06`).
 * Loads and saves live workspace operational settings, weekly operating hours,
 * full-day holidays, and read-only audit logs via `apiClient`.
 */
function SettingsPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const navigate = useNavigate()
  const { workspaces, activeWorkspace, updateWorkspace, removeWorkspace } =
    useWorkspace()

  const [profile, setProfile] = useState<BusinessProfileResponse | null>(null)
  const [profileToast, setProfileToast] = useState<SettingsToastState | null>(
    null
  )
  const [settings, setSettings] = useState<BusinessSettingsResponse | null>(
    null
  )
  const [operatingHours, setOperatingHours] = useState<
    readonly DayOperatingHours[] | null
  >(null)
  const [holidays, setHolidays] = useState<
    readonly BusinessHolidayItem[] | null
  >(null)
  const [loadedBusinessId, setLoadedBusinessId] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const [auditQuery, setAuditQuery] = useState<AuditLogQueryParams>({
    page: 1,
    pageSize: 20,
  })
  const [auditLogsData, setAuditLogsData] =
    useState<AuditLogsResponse | null>(null)
  const [loadedAuditKey, setLoadedAuditKey] = useState<string | null>(null)
  const [auditLogsError, setAuditLogsError] = useState<string | null>(null)
  const [auditReloadNonce, setAuditReloadNonce] = useState(0)

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace
  const latestWorkspaceRef = useRef(currentWorkspace)
  useEffect(() => {
    latestWorkspaceRef.current = currentWorkspace
  }, [currentWorkspace])
  const viewerRole = mapWorkspaceRole(currentWorkspace?.role)
  const canViewAuditLogs = viewerRole === "Owner" || viewerRole === "Admin"
  const activeAuditKey = canViewAuditLogs
    ? `${businessId}:${JSON.stringify(auditQuery)}:${auditReloadNonce}`
    : null

  useEffect(() => {
    if (!businessId) {
      return
    }

    const controller = new AbortController()

    const profilePromise = getBusinessProfile(businessId, controller.signal).catch(
      (error: unknown) => {
        const workspaceSnapshot = latestWorkspaceRef.current
        if (
          isApiError(error) &&
          (error.status === 404 || error.status === 405) &&
          workspaceSnapshot
        ) {
          const nowIso = new Date().toISOString()
          return {
            id: workspaceSnapshot.id,
            name: workspaceSnapshot.name,
            slug: workspaceSnapshot.slug,
            timeZone: workspaceSnapshot.timeZone,
            currency: workspaceSnapshot.currency,
            isActive: true,
            role: workspaceSnapshot.role,
            createdAtUtc: nowIso,
            updatedAtUtc: nowIso,
          } satisfies BusinessProfileResponse
        }
        throw error
      }
    )

    Promise.all([
      profilePromise,
      getBusinessSettings(businessId, { signal: controller.signal }),
      getBusinessOperatingHours(businessId, { signal: controller.signal }),
      getBusinessHolidays(businessId, { signal: controller.signal }),
    ])
      .then(([profileData, settingsData, hoursData, holidaysData]) => {
        if (controller.signal.aborted) {
          return
        }

        setProfile(profileData)
        setSettings(settingsData)
        setOperatingHours(hoursData.days)
        setHolidays(holidaysData)
        setErrorMessage(null)
        setLoadedBusinessId(businessId)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message =
          error instanceof Error
            ? error.message
            : "Unable to load business settings from the server."
        setErrorMessage(message)
        setLoadedBusinessId(businessId)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, reloadNonce])

  useEffect(() => {
    if (!businessId || !activeAuditKey) {
      return
    }

    const controller = new AbortController()

    getBusinessAuditLogs(businessId, auditQuery, { signal: controller.signal })
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setAuditLogsData(response)
        setAuditLogsError(null)
        setLoadedAuditKey(activeAuditKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        const message =
          error instanceof Error
            ? error.message
            : "Unable to load business audit logs."
        setAuditLogsError(message)
        setLoadedAuditKey(activeAuditKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, activeAuditKey, auditQuery])

  const isLoading =
    Boolean(businessId) &&
    loadedBusinessId !== businessId &&
    errorMessage === null
  const auditLogsLoading =
    Boolean(businessId && activeAuditKey) &&
    loadedAuditKey !== activeAuditKey &&
    auditLogsError === null

  const refreshAuditLogs = useCallback(() => {
    if (canViewAuditLogs) {
      setAuditLogsError(null)
      setAuditReloadNonce((nonce) => nonce + 1)
    }
  }, [canViewAuditLogs])

  const handleRetry = useCallback(() => {
    if (!businessId) {
      return
    }

    setErrorMessage(null)
    setLoadedBusinessId(null)
    setReloadNonce((nonce) => nonce + 1)
    refreshAuditLogs()
  }, [businessId, refreshAuditLogs])

  const handleSaveProfile = useCallback(
    async (payload: UpdateBusinessProfileRequest) => {
      const updated = await updateBusinessProfile(businessId, payload)
      setProfile(updated)
      setSettings((prev) =>
        prev
          ? {
              ...prev,
              businessName: updated.name,
              businessTimeZone: updated.timeZone,
            }
          : prev
      )
      updateWorkspace(toWorkspaceSummary(updated))
      refreshAuditLogs()
      return updated
    },
    [businessId, refreshAuditLogs, updateWorkspace]
  )

  const handleDeactivateBusiness = useCallback(async () => {
    await updateBusinessStatus(businessId, { isActive: false })
    const remainingWorkspaces = workspaces.filter(
      (workspace) => workspace.id !== businessId
    )
    removeWorkspace(businessId)

    const nextWorkspace = remainingWorkspaces[0] ?? null
    if (nextWorkspace) {
      navigate(`/b/${encodeURIComponent(nextWorkspace.id)}/dashboard`, {
        replace: true,
      })
    } else {
      navigate("/workspaces", { replace: true })
    }
  }, [businessId, navigate, removeWorkspace, workspaces])

  const handleSaveSettings = useCallback(
    async (payload: UpdateBusinessSettingsRequest) => {
      const updated = await updateBusinessSettings(businessId, payload)
      setSettings(updated)
      refreshAuditLogs()
      return updated
    },
    [businessId, refreshAuditLogs]
  )

  const handleSaveOperatingHours = useCallback(
    async (payload: UpdateBusinessOperatingHoursRequest) => {
      const updated = await updateBusinessOperatingHours(businessId, payload)
      setOperatingHours(updated.days)
      refreshAuditLogs()
      return updated
    },
    [businessId, refreshAuditLogs]
  )

  const handleAddHoliday = useCallback(
    async (payload: CreateBusinessHolidayRequest) => {
      const created = await createBusinessHoliday(businessId, payload)
      setHolidays((prev) =>
        [...(prev ?? []), created].sort((a, b) => a.date.localeCompare(b.date))
      )
      refreshAuditLogs()
      return created
    },
    [businessId, refreshAuditLogs]
  )

  const handleRemoveHoliday = useCallback(
    async (holidayId: string) => {
      await deleteBusinessHoliday(businessId, holidayId)
      setHolidays((prev) =>
        (prev ?? []).filter((holiday) => holiday.id !== holidayId)
      )
      refreshAuditLogs()
    },
    [businessId, refreshAuditLogs]
  )

  const handleAuditLogsQueryChange = useCallback(
    (nextQuery: {
      page: number
      pageSize: number
      sortBy?: "occurredAtUtc" | "entityType" | "action"
      sortDirection?: "asc" | "desc"
      entityType: string
      startDate: string
      endDate: string
      actor: string
    }) => {
      setAuditLogsError(null)
      setAuditQuery({
        page: nextQuery.page,
        pageSize: nextQuery.pageSize,
        sortBy: nextQuery.sortBy,
        sortDirection: nextQuery.sortDirection,
        entityType: nextQuery.entityType || undefined,
        startDate: nextQuery.startDate || undefined,
        endDate: nextQuery.endDate || undefined,
        actor: nextQuery.actor || undefined,
      })
    },
    []
  )

  return (
    <>
      <BusinessSettingsPage
        initialData={settings}
        viewerRole={viewerRole}
        loading={isLoading}
        errorMessage={errorMessage}
        onRetry={handleRetry}
        onSaveSettings={handleSaveSettings}
        profileContent={
          <BusinessProfileTab
            profile={profile}
            viewerRole={viewerRole}
            onSaveProfile={handleSaveProfile}
            onDeactivateBusiness={handleDeactivateBusiness}
            onNotify={setProfileToast}
          />
        }
        initialOperatingHours={operatingHours}
        initialHolidays={holidays}
        onSaveOperatingHours={handleSaveOperatingHours}
        onAddHoliday={handleAddHoliday}
        onRemoveHoliday={handleRemoveHoliday}
        auditLogsData={canViewAuditLogs ? auditLogsData : null}
        auditLogsLoading={auditLogsLoading}
        auditLogsError={auditLogsError}
        onRetryAuditLogs={refreshAuditLogs}
        onAuditLogsQueryChange={handleAuditLogsQueryChange}
        showPreviewControls={false}
      />

      {profileToast && (
        <Toast
          isOpen
          variant={profileToast.variant}
          title={profileToast.title}
          message={profileToast.message}
          onClose={() => setProfileToast(null)}
        />
      )}
    </>
  )
}

export default SettingsPage

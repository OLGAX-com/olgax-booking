import { useEffect, useRef, useState } from "react"
import type { FormEvent, ReactNode } from "react"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import EmptyState from "../../components/ui/EmptyState"
import LoadingState from "../../components/ui/LoadingState"
import Tabs from "../../components/ui/Tabs"
import type { TabItem } from "../../components/ui/Tabs"
import Toast from "../../components/ui/Toast"
import AuditLogsTab from "./components/AuditLogsTab"
import type { AuditLogsTabProps } from "./components/AuditLogsTab"
import BookingPoliciesTab from "./components/BookingPoliciesTab"
import NotificationPoliciesTab from "./components/NotificationPoliciesTab"
import OperatingHoursTab from "./components/OperatingHoursTab"
import {
  mockBusinessHolidays,
  mockBusinessSettings,
  mockDefaultBusinessSettings,
  mockDefaultOperatingHoursDays,
  mockOperatingHoursDays,
  mockServerValidationProblem,
} from "./mockSettingsData"
import { SettingsApiError } from "./settingsApi"
import type {
  AuditLogsResponse,
  BusinessHolidayItem,
  BusinessOperatingHoursResponse,
  BusinessRole,
  BusinessSettingsResponse,
  BusinessSettingsTabId,
  CreateBusinessHolidayRequest,
  DayOperatingHours,
  OperatingHoursValidationErrors,
  SettingsToastState,
  SettingsValidationErrors,
  UpdateBusinessOperatingHoursRequest,
  UpdateBusinessSettingsRequest,
} from "./types"
import {
  areOperatingHoursEqual,
  areSettingsEqual,
  createEmptyValidationErrors,
  mapValidationProblemDetails,
  normalizeBusinessSettingsRequest,
  validateBusinessSettings,
  validateOperatingHours,
} from "./validation"

type PreviewScenario = "loaded" | "defaults" | "loading" | "error" | "staff"

export interface BusinessSettingsPageProps {
  /** Settings payload from `M5-F04`; defaults to mock data for isolated UI preview. */
  initialData?: BusinessSettingsResponse | null
  viewerRole?: BusinessRole
  loading?: boolean
  errorMessage?: string | null
  onRetry?: () => void
  onSaveSettings?: (
    payload: UpdateBusinessSettingsRequest
  ) => Promise<BusinessSettingsResponse>
  activeTab?: BusinessSettingsTabId
  defaultTab?: BusinessSettingsTabId
  onTabChange?: (tabId: BusinessSettingsTabId) => void
  /** Optional slot for Module 1 Business Profile (`M1-F06`). */
  profileContent?: ReactNode
  /** Optional slot for Module 5 Operating Hours & Holidays (`M5-F05` / Task `68`). */
  operatingHoursContent?: ReactNode
  /** Optional initial weekly operating hours (`M5-F05`). */
  initialOperatingHours?: readonly DayOperatingHours[] | null
  /** Optional initial business holidays (`M5-F05`). */
  initialHolidays?: readonly BusinessHolidayItem[] | null
  onSaveOperatingHours?: (
    payload: UpdateBusinessOperatingHoursRequest
  ) => Promise<BusinessOperatingHoursResponse>
  onAddHoliday?: (
    payload: CreateBusinessHolidayRequest
  ) => Promise<BusinessHolidayItem>
  onRemoveHoliday?: (holidayId: string) => Promise<void>
  /** Optional override slot for Module 5 Audit Logs (`M5-F06`). */
  auditLogsContent?: ReactNode
  /** Optional server-paginated audit log response for `AuditLogsTab` (`M5-F06`). */
  auditLogsData?: AuditLogsResponse | null
  auditLogsLoading?: boolean
  auditLogsError?: string | null
  onRetryAuditLogs?: () => void
  onAuditLogsQueryChange?: AuditLogsTabProps["onQueryChange"]
  /** Shows preview state toggles when rendering without a live backend handler. */
  showPreviewControls?: boolean
}

function cloneOperatingHours(
  days: readonly DayOperatingHours[]
): DayOperatingHours[] {
  return days.map((day) => ({
    dayOfWeek: day.dayOfWeek,
    periods: day.periods.map((period) => ({ ...period })),
  }))
}

function toOperatingHoursPayload(
  days: readonly DayOperatingHours[]
): UpdateBusinessOperatingHoursRequest {
  return {
    days: days.map((day) => ({
      dayOfWeek: day.dayOfWeek,
      periods: day.periods.map((period) => ({
        startTime: period.startTime,
        endTime: period.endTime,
      })),
    })),
  }
}

function toRequestPayload(
  settings: BusinessSettingsResponse
): UpdateBusinessSettingsRequest {
  return {
    bookingPolicies: { ...settings.bookingPolicies },
    notificationPolicies: { ...settings.notificationPolicies },
  }
}

function formatUpdatedTimestamp(updatedAtUtc: string | null): string {
  if (!updatedAtUtc) {
    return "Using workspace defaults (not yet customized)"
  }

  const parsed = new Date(updatedAtUtc)
  if (Number.isNaN(parsed.getTime())) {
    return `Last updated: ${updatedAtUtc}`
  }

  return `Last updated: ${parsed.toLocaleString(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  })}`
}

function renderTabPlaceholder(
  iconName: string,
  title: string,
  description: string
): ReactNode {
  return (
    <Card variant="outlined" padding="lg">
      <EmptyState
        iconName={iconName}
        title={title}
        description={description}
      />
    </Card>
  )
}

/**
 * Module 5 Business Settings Shell (`M5-F04` / Task `66`).
 * Provides the five-tab settings workspace (`Profile`, `Booking Policies`,
 * `Notifications`, `Operating Hours`, `Audit Logs`) with policy editing,
 * loading, error, validation, role restriction (`D2`), and save/discard flows.
 */
function BusinessSettingsPage({
  initialData,
  viewerRole = "Owner",
  loading = false,
  errorMessage = null,
  onRetry,
  onSaveSettings,
  activeTab: controlledTab,
  defaultTab = "booking-policies",
  onTabChange,
  profileContent,
  operatingHoursContent,
  initialOperatingHours,
  initialHolidays,
  onSaveOperatingHours,
  onAddHoliday,
  onRemoveHoliday,
  auditLogsContent,
  auditLogsData,
  auditLogsLoading = false,
  auditLogsError = null,
  onRetryAuditLogs,
  onAuditLogsQueryChange,
  showPreviewControls = !onSaveSettings,
}: BusinessSettingsPageProps) {
  const [previewScenario, setPreviewScenario] =
    useState<PreviewScenario>("loaded")
  const [internalTab, setInternalTab] =
    useState<BusinessSettingsTabId>(defaultTab)

  const fallbackSettings = showPreviewControls ? mockBusinessSettings : null
  const fallbackHours = showPreviewControls ? mockOperatingHoursDays : []
  const fallbackHolidays = showPreviewControls ? mockBusinessHolidays : []

  const activeScenarioData =
    showPreviewControls && previewScenario === "defaults"
      ? mockDefaultBusinessSettings
      : (initialData ?? fallbackSettings)

  const [savedSettings, setSavedSettings] =
    useState<BusinessSettingsResponse | null>(() => activeScenarioData ?? null)
  const [draft, setDraft] = useState<UpdateBusinessSettingsRequest>(() =>
    toRequestPayload(activeScenarioData ?? mockDefaultBusinessSettings)
  )
  const [validationErrors, setValidationErrors] =
    useState<SettingsValidationErrors>(createEmptyValidationErrors)
  const [validationSummary, setValidationSummary] = useState<string[]>([])
  const [isSaving, setIsSaving] = useState(false)
  const [simulateServerValidation, setSimulateServerValidation] =
    useState(false)
  const [savedHours, setSavedHours] = useState<DayOperatingHours[]>(() =>
    cloneOperatingHours(initialOperatingHours ?? fallbackHours)
  )
  const [draftHours, setDraftHours] = useState<DayOperatingHours[]>(() =>
    cloneOperatingHours(initialOperatingHours ?? fallbackHours)
  )
  const [hoursErrors, setHoursErrors] = useState<OperatingHoursValidationErrors>(
    {}
  )
  const [hoursValidationSummary, setHoursValidationSummary] = useState<
    string[]
  >([])
  const [isSavingHours, setIsSavingHours] = useState(false)
  const [holidays, setHolidays] = useState<BusinessHolidayItem[]>(() => [
    ...(initialHolidays ?? fallbackHolidays),
  ])
  const [isAddingHoliday, setIsAddingHoliday] = useState(false)
  const [removingHolidayId, setRemovingHolidayId] = useState<string | null>(
    null
  )
  const [toastState, setToastState] = useState<SettingsToastState | null>(null)
  const [prevInitialData, setPrevInitialData] = useState(initialData)
  const [prevInitialHours, setPrevInitialHours] = useState(
    initialOperatingHours
  )
  const [prevInitialHolidays, setPrevInitialHolidays] =
    useState(initialHolidays)
  const previewTimerRef = useRef<number | null>(null)
  const holidayCounterRef = useRef(1)

  const shouldSyncFromInitialData =
    !showPreviewControls ||
    previewScenario === "loaded" ||
    previewScenario === "staff"

  if (initialData !== prevInitialData) {
    setPrevInitialData(initialData)
    const hasMeaningfulChange =
      (savedSettings === null && initialData !== null) ||
      (savedSettings !== null && initialData === null) ||
      (savedSettings !== null &&
        initialData != null &&
        (savedSettings.businessId !== initialData.businessId ||
          savedSettings.updatedAtUtc !== initialData.updatedAtUtc ||
          !areSettingsEqual(
            toRequestPayload(savedSettings),
            toRequestPayload(initialData)
          )))

    if (shouldSyncFromInitialData && hasMeaningfulChange) {
      setSavedSettings(initialData ?? null)
      setDraft(toRequestPayload(initialData ?? mockDefaultBusinessSettings))
      setValidationErrors(createEmptyValidationErrors())
      setValidationSummary([])
    }
  }

  if (initialOperatingHours !== prevInitialHours) {
    setPrevInitialHours(initialOperatingHours)
    if (shouldSyncFromInitialData) {
      const nextHours = cloneOperatingHours(
        initialOperatingHours ??
          (showPreviewControls ? mockDefaultOperatingHoursDays : [])
      )
      setSavedHours(nextHours)
      setDraftHours(cloneOperatingHours(nextHours))
      setHoursErrors({})
      setHoursValidationSummary([])
    }
  }

  if (initialHolidays !== prevInitialHolidays) {
    setPrevInitialHolidays(initialHolidays)
    if (shouldSyncFromInitialData) {
      setHolidays([...(initialHolidays ?? [])])
    }
  }

  useEffect(() => {
    return () => {
      if (previewTimerRef.current !== null) {
        window.clearTimeout(previewTimerRef.current)
      }
    }
  }, [])

  const activeTab = controlledTab ?? internalTab
  const isEffectiveLoading =
    loading || (showPreviewControls && previewScenario === "loading")
  const effectiveErrorMessage =
    errorMessage ??
    (showPreviewControls && previewScenario === "error"
      ? "Unable to load business settings from the server. (Trace ID: 00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00)"
      : null)
  const effectiveRole: BusinessRole =
    showPreviewControls && previewScenario === "staff" ? "Staff" : viewerRole
  const canEdit = effectiveRole === "Owner" || effectiveRole === "Admin"

  const baselinePayload = toRequestPayload(
    savedSettings ?? activeScenarioData ?? mockDefaultBusinessSettings
  )
  const isDirty = !areSettingsEqual(draft, baselinePayload)
  const isHoursDirty = !areOperatingHoursEqual(draftHours, savedHours)
  const hasAnyUnsavedChanges = isDirty || isHoursDirty

  const handleTabSelect = (nextTab: string) => {
    const typedTab = nextTab as BusinessSettingsTabId
    if (controlledTab === undefined) {
      setInternalTab(typedTab)
    }
    onTabChange?.(typedTab)
  }

  const handleScenarioChange = (scenario: PreviewScenario) => {
    if (previewTimerRef.current !== null) {
      window.clearTimeout(previewTimerRef.current)
      previewTimerRef.current = null
    }

    setPreviewScenario(scenario)
    setValidationErrors(createEmptyValidationErrors())
    setValidationSummary([])
    setHoursErrors({})
    setHoursValidationSummary([])
    setIsSaving(false)
    setIsSavingHours(false)

    if (scenario === "defaults") {
      setSavedSettings(mockDefaultBusinessSettings)
      setDraft(toRequestPayload(mockDefaultBusinessSettings))
      const defaultHours = cloneOperatingHours(mockDefaultOperatingHoursDays)
      setSavedHours(defaultHours)
      setDraftHours(cloneOperatingHours(defaultHours))
      setHolidays([])
    } else if (scenario === "loaded" || scenario === "staff") {
      const targetData = initialData ?? mockBusinessSettings
      setSavedSettings(targetData)
      setDraft(toRequestPayload(targetData))
      const targetHours = cloneOperatingHours(
        initialOperatingHours ?? mockOperatingHoursDays
      )
      setSavedHours(targetHours)
      setDraftHours(cloneOperatingHours(targetHours))
      setHolidays([...(initialHolidays ?? mockBusinessHolidays)])
    }
  }

  const handleResetHours = () => {
    setDraftHours(cloneOperatingHours(savedHours))
    setHoursErrors({})
    setHoursValidationSummary([])
    setToastState({
      variant: "info",
      title: "Changes discarded",
      message: "Reverted weekly operating hours to the last saved schedule.",
    })
  }

  const handleSaveHours = async () => {
    if (!canEdit || isSavingHours) {
      return
    }

    if (!isHoursDirty) {
      setToastState({
        variant: "info",
        title: "No changes to save",
        message: "Weekly operating hours already match the saved schedule.",
      })
      return
    }

    const validation = validateOperatingHours(draftHours)
    if (!validation.isValid) {
      setHoursErrors(validation.errors)
      setHoursValidationSummary(validation.summaryMessages)
      setToastState({
        variant: "warning",
        title: "Check operating hours",
        message: "Please fix the highlighted schedule errors before saving.",
      })
      return
    }

    setHoursErrors({})
    setHoursValidationSummary([])
    setIsSavingHours(true)

    try {
      const payload = toOperatingHoursPayload(draftHours)
      if (onSaveOperatingHours) {
        const updated = await onSaveOperatingHours(payload)
        const nextSaved = cloneOperatingHours(updated.days)
        setSavedHours(nextSaved)
        setDraftHours(cloneOperatingHours(nextSaved))
        setToastState({
          variant: "success",
          title: "Operating hours saved",
          message: "Weekly business opening hours have been updated.",
        })
        return
      }

      await new Promise<void>((resolve) => {
        previewTimerRef.current = window.setTimeout(() => {
          previewTimerRef.current = null
          resolve()
        }, 400)
      })

      const nextSaved = cloneOperatingHours(draftHours)
      setSavedHours(nextSaved)
      setDraftHours(cloneOperatingHours(nextSaved))
      setToastState({
        variant: "success",
        title: "Operating hours saved",
        message: "Weekly business opening hours updated (preview mock state).",
      })
    } catch (error) {
      setToastState({
        variant: "error",
        title: "Unable to save operating hours",
        message:
          error instanceof Error
            ? error.message
            : "An unexpected error occurred while saving operating hours.",
      })
    } finally {
      setIsSavingHours(false)
    }
  }

  const handleAddHolidayItem = async (
    request: CreateBusinessHolidayRequest
  ) => {
    if (!canEdit || isAddingHoliday) {
      return
    }

    setIsAddingHoliday(true)
    try {
      if (onAddHoliday) {
        const created = await onAddHoliday(request)
        setHolidays((prev) => [...prev, created])
      } else {
        await new Promise<void>((resolve) => {
          previewTimerRef.current = window.setTimeout(() => {
            previewTimerRef.current = null
            resolve()
          }, 250)
        })
        const nextId = `hol-${request.date}-${holidayCounterRef.current}`
        holidayCounterRef.current += 1
        setHolidays((prev) => [
          ...prev,
          { id: nextId, date: request.date, name: request.name ?? null },
        ])
      }

      setToastState({
        variant: "success",
        title: "Holiday added",
        message: `Added full-day closure for ${request.date}.`,
      })
    } catch (error) {
      setToastState({
        variant: "error",
        title: "Unable to add holiday",
        message:
          error instanceof Error
            ? error.message
            : "Failed to add business holiday.",
      })
    } finally {
      setIsAddingHoliday(false)
    }
  }

  const handleRemoveHolidayItem = async (holidayId: string) => {
    if (!canEdit || removingHolidayId) {
      return
    }

    setRemovingHolidayId(holidayId)
    try {
      if (onRemoveHoliday) {
        await onRemoveHoliday(holidayId)
      } else {
        await new Promise<void>((resolve) => {
          previewTimerRef.current = window.setTimeout(() => {
            previewTimerRef.current = null
            resolve()
          }, 250)
        })
      }

      setHolidays((prev) => prev.filter((item) => item.id !== holidayId))
      setToastState({
        variant: "info",
        title: "Holiday removed",
        message: "The full-day closure has been removed.",
      })
    } catch (error) {
      setToastState({
        variant: "error",
        title: "Unable to remove holiday",
        message:
          error instanceof Error
            ? error.message
            : "Failed to remove business holiday.",
      })
    } finally {
      setRemovingHolidayId(null)
    }
  }

  const handleReset = () => {
    setDraft(
      toRequestPayload(
        savedSettings ?? activeScenarioData ?? mockDefaultBusinessSettings
      )
    )
    setValidationErrors(createEmptyValidationErrors())
    setValidationSummary([])
    setToastState({
      variant: "info",
      title: "Changes discarded",
      message: "Reverted settings to the last saved values.",
    })
  }

  const handleRetry = () => {
    if (onRetry) {
      onRetry()
      return
    }
    handleScenarioChange("loaded")
  }

  const applyServerValidation = (error: SettingsApiError) => {
    if (error.validationErrors) {
      setValidationErrors(error.validationErrors)
      const fieldMessages = [
        ...Object.values(error.validationErrors.bookingPolicies),
        ...Object.values(error.validationErrors.notificationPolicies),
        ...error.unmatchedValidationMessages,
      ].filter((msg): msg is string => Boolean(msg))

      setValidationSummary(
        fieldMessages.length > 0 ? fieldMessages : [error.message]
      )

      if (Object.keys(error.validationErrors.bookingPolicies).length > 0) {
        handleTabSelect("booking-policies")
      } else if (
        Object.keys(error.validationErrors.notificationPolicies).length > 0
      ) {
        handleTabSelect("notifications")
      }
    }

    setToastState({
      variant: "error",
      title: "Unable to save settings",
      message: error.message,
    })
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()

    if (!canEdit || isSaving) {
      return
    }

    if (!isDirty && !simulateServerValidation) {
      setToastState({
        variant: "info",
        title: "No changes to save",
        message: "All settings already match the saved configuration.",
      })
      return
    }

    const submissionPayload = normalizeBusinessSettingsRequest(
      draft,
      baselinePayload
    )

    const clientValidation = validateBusinessSettings(submissionPayload)
    if (!clientValidation.isValid) {
      setValidationErrors(clientValidation.errors)
      setValidationSummary(clientValidation.summaryMessages)
      if (clientValidation.firstInvalidTab) {
        handleTabSelect(clientValidation.firstInvalidTab)
      }
      setToastState({
        variant: "warning",
        title: "Check settings values",
        message: "Please resolve the highlighted validation errors.",
      })
      return
    }

    setValidationErrors(createEmptyValidationErrors())
    setValidationSummary([])
    setIsSaving(true)

    try {
      if (onSaveSettings) {
        const updated = await onSaveSettings(submissionPayload)
        setSavedSettings(updated)
        setDraft(toRequestPayload(updated))
        setToastState({
          variant: "success",
          title: "Settings saved",
          message:
            "Booking and notification policies have been updated for this workspace.",
        })
        return
      }

      await new Promise<void>((resolve) => {
        previewTimerRef.current = window.setTimeout(() => {
          previewTimerRef.current = null
          resolve()
        }, 450)
      })

      if (simulateServerValidation) {
        const mapped = mapValidationProblemDetails(mockServerValidationProblem)
        throw new SettingsApiError(
          mockServerValidationProblem.detail ??
            "Server validation failed for one or more settings.",
          400,
          mockServerValidationProblem,
          mapped.errors,
          mapped.unmatchedMessages
        )
      }

      const nextSaved: BusinessSettingsResponse = {
        ...(savedSettings ?? mockBusinessSettings),
        bookingPolicies: { ...submissionPayload.bookingPolicies },
        notificationPolicies: { ...submissionPayload.notificationPolicies },
        updatedAtUtc: new Date().toISOString(),
      }
      setSavedSettings(nextSaved)
      setDraft(toRequestPayload(nextSaved))
      setToastState({
        variant: "success",
        title: "Settings saved",
        message:
          "Booking and notification policies updated (preview mock state).",
      })
    } catch (error) {
      if (error instanceof SettingsApiError) {
        applyServerValidation(error)
      } else {
        setToastState({
          variant: "error",
          title: "Unable to save settings",
          message:
            error instanceof Error
              ? error.message
              : "An unexpected error occurred while saving business settings.",
        })
      }
    } finally {
      setIsSaving(false)
    }
  }

  const bookingErrorCount = Object.keys(validationErrors.bookingPolicies).length
  const notificationErrorCount = Object.keys(
    validationErrors.notificationPolicies
  ).length
  const hoursErrorCount = Object.keys(hoursErrors).length
  const isPolicyTabActive =
    activeTab === "booking-policies" || activeTab === "notifications"
  const isHoursTabActive = activeTab === "operating-hours"
  const activeTimeZone =
    savedSettings?.businessTimeZone ??
    (showPreviewControls ? mockBusinessSettings.businessTimeZone : "UTC")

  const tabs: TabItem[] = [
    {
      id: "profile",
      label: "Profile",
      icon: (
        <span className="material-symbols-outlined text-[18px]">
          storefront
        </span>
      ),
      content:
        profileContent ??
        renderTabPlaceholder(
          "storefront",
          "Business profile settings",
          "Core business identity details (name, category, timezone, currency, and slug) are managed by Module 1 and will connect here once available."
        ),
    },
    {
      id: "booking-policies",
      label: "Booking Policies",
      badge: bookingErrorCount > 0 ? bookingErrorCount : undefined,
      icon: (
        <span className="material-symbols-outlined text-[18px]">
          event_available
        </span>
      ),
      content: (
        <BookingPoliciesTab
          value={draft.bookingPolicies}
          errors={validationErrors.bookingPolicies}
          businessTimeZone={activeTimeZone}
          disabled={!canEdit || isSaving}
          onChange={(nextBookingPolicies) => {
            setDraft((prev) => ({
              ...prev,
              bookingPolicies: nextBookingPolicies,
            }))
            if (bookingErrorCount > 0) {
              setValidationErrors((prev) => ({
                ...prev,
                bookingPolicies: {},
              }))
              setValidationSummary([])
            }
          }}
        />
      ),
    },
    {
      id: "notifications",
      label: "Notifications",
      badge: notificationErrorCount > 0 ? notificationErrorCount : undefined,
      icon: (
        <span className="material-symbols-outlined text-[18px]">
          notifications_active
        </span>
      ),
      content: (
        <NotificationPoliciesTab
          value={draft.notificationPolicies}
          errors={validationErrors.notificationPolicies}
          disabled={!canEdit || isSaving}
          onChange={(nextNotificationPolicies) => {
            setDraft((prev) => ({
              ...prev,
              notificationPolicies: nextNotificationPolicies,
            }))
            if (notificationErrorCount > 0) {
              setValidationErrors((prev) => ({
                ...prev,
                notificationPolicies: {},
              }))
              setValidationSummary([])
            }
          }}
        />
      ),
    },
    {
      id: "operating-hours",
      label: "Operating Hours",
      badge: hoursErrorCount > 0 ? hoursErrorCount : undefined,
      icon: (
        <span className="material-symbols-outlined text-[18px]">
          schedule
        </span>
      ),
      content:
        operatingHoursContent ?? (
          <OperatingHoursTab
            businessTimeZone={activeTimeZone}
            days={draftHours}
            holidays={holidays}
            errors={hoursErrors}
            disabled={!canEdit || isSavingHours}
            isAddingHoliday={isAddingHoliday}
            removingHolidayId={removingHolidayId}
            onDaysChange={(nextDays) => {
              setDraftHours(nextDays)
              if (hoursErrorCount > 0) {
                setHoursErrors({})
                setHoursValidationSummary([])
              }
            }}
            onAddHoliday={handleAddHolidayItem}
            onRemoveHoliday={handleRemoveHolidayItem}
          />
        ),
    },
    {
      id: "audit-logs",
      label: "Audit Logs",
      icon: (
        <span className="material-symbols-outlined text-[18px]">
          history
        </span>
      ),
      content: !canEdit ? (
        <Alert
          variant="warning"
          title="Restricted to Owners and Admins"
          description="Only workspace Owners and Admins can view business audit logs."
        />
      ) : (
        auditLogsContent ?? (
          <AuditLogsTab
            businessTimeZone={activeTimeZone}
            data={auditLogsData}
            mockItems={previewScenario === "defaults" ? [] : undefined}
            loading={auditLogsLoading}
            errorMessage={auditLogsError}
            onRetry={onRetryAuditLogs}
            onQueryChange={onAuditLogsQueryChange}
          />
        )
      ),
    },
  ]

  const settingsHeaderProps = {
    eyebrow: "Business Administration",
    title: "Business Settings",
    description:
      "Configure booking rules, notification preferences, operating hours, and workspace audit logs.",
  } as const

  return (
    <PageContainer className="space-y-6">
      {showPreviewControls && (
        <Card variant="outlined" padding="sm" className="bg-surface-container-low/50">
          <div className="flex flex-wrap items-center justify-between gap-3 text-xs">
            <div className="flex flex-wrap items-center gap-2">
              <span className="font-semibold text-on-surface">
                Task 66 UI Preview State:
              </span>
              {(
                [
                  { id: "loaded", label: "Loaded (Owner)" },
                  { id: "defaults", label: "Defaults" },
                  { id: "loading", label: "Loading" },
                  { id: "error", label: "API Error" },
                  { id: "staff", label: "Staff (403 Read-Only)" },
                ] as const
              ).map((item) => (
                <button
                  key={item.id}
                  type="button"
                  onClick={() => handleScenarioChange(item.id)}
                  className={[
                    "rounded-control px-2.5 py-1 font-medium transition-colors",
                    previewScenario === item.id
                      ? "bg-primary text-white"
                      : "border border-outline-variant bg-surface text-on-surface hover:bg-surface-container-low",
                  ].join(" ")}
                >
                  {item.label}
                </button>
              ))}
            </div>

            <label className="inline-flex cursor-pointer items-center gap-2 text-on-surface-variant">
              <input
                type="checkbox"
                checked={simulateServerValidation}
                onChange={(event) =>
                  setSimulateServerValidation(event.target.checked)
                }
                className="size-3.5 accent-primary"
              />
              <span>Simulate server 400 validation on save</span>
            </label>
          </div>
        </Card>
      )}

      {isEffectiveLoading ? (
        <>
          <PageHeader {...settingsHeaderProps} />
          <div className="space-y-4">
            <LoadingState
              variant="skeleton"
              lines={1}
              height={40}
              ariaLabel="Loading settings tabs"
            />
            <Card variant="outlined" padding="lg">
              <LoadingState
                variant="skeleton"
                shape="rectangle"
                height={220}
                ariaLabel="Loading booking policy settings"
              />
            </Card>
            <Card variant="outlined" padding="lg">
              <LoadingState
                variant="skeleton"
                shape="rectangle"
                height={160}
                ariaLabel="Loading notification policy settings"
              />
            </Card>
          </div>
        </>
      ) : effectiveErrorMessage ? (
        <>
          <PageHeader {...settingsHeaderProps} />
          <Alert
            variant="error"
            title="Unable to load business settings"
            description={effectiveErrorMessage}
            actionLabel="Retry"
            onAction={handleRetry}
          />
        </>
      ) : (
        <form
          id="business-settings-form"
          noValidate
          onSubmit={handleSubmit}
          className="space-y-6"
        >
          <PageHeader
            {...settingsHeaderProps}
            actions={
              <div className="flex flex-wrap items-center gap-2">
                <Badge variant="info" size="md">
                  {activeTimeZone}
                </Badge>
                {canEdit &&
                  (isPolicyTabActive ||
                    isHoursTabActive ||
                    hasAnyUnsavedChanges) && (
                    <>
                      {hasAnyUnsavedChanges && (
                        <Badge variant="warning" size="sm" dot>
                          Unsaved changes
                        </Badge>
                      )}
                      {isPolicyTabActive && (
                        <>
                          {isDirty && (
                            <Button
                              type="button"
                              variant="outline"
                              size="md"
                              disabled={isSaving}
                              title={
                                isSaving
                                  ? "Saving settings..."
                                  : "Discard unsaved changes"
                              }
                              onClick={handleReset}
                              className="min-h-10 cursor-pointer border! border-[#D1D5DB]! bg-[#F3F4F6]! px-4 py-2 text-[#374151]! hover:border-[#9CA3AF]! hover:bg-[#E5E7EB]! hover:text-[#1F2937]! disabled:pointer-events-auto! disabled:cursor-not-allowed! disabled:opacity-50! disabled:hover:border-[#D1D5DB]! disabled:hover:bg-[#F3F4F6]! disabled:hover:text-[#374151]!"
                            >
                              Discard Changes
                            </Button>
                          )}
                          <Button
                            type="submit"
                            variant="primary"
                            size="md"
                            loading={isSaving}
                            disabled={isSaving}
                          >
                            Save Settings
                          </Button>
                        </>
                      )}
                      {isHoursTabActive && (
                        <>
                          {isHoursDirty && (
                            <Button
                              type="button"
                              variant="outline"
                              size="md"
                              disabled={isSavingHours}
                              title={
                                isSavingHours
                                  ? "Saving operating hours..."
                                  : "Discard unsaved hours changes"
                              }
                              onClick={handleResetHours}
                              className="min-h-10 cursor-pointer border! border-[#D1D5DB]! bg-[#F3F4F6]! px-4 py-2 text-[#374151]! hover:border-[#9CA3AF]! hover:bg-[#E5E7EB]! hover:text-[#1F2937]! disabled:pointer-events-auto! disabled:cursor-not-allowed! disabled:opacity-50! disabled:hover:border-[#D1D5DB]! disabled:hover:bg-[#F3F4F6]! disabled:hover:text-[#374151]!"
                            >
                              Discard Changes
                            </Button>
                          )}
                          <Button
                            type="button"
                            variant="primary"
                            size="md"
                            loading={isSavingHours}
                            disabled={isSavingHours}
                            onClick={() => void handleSaveHours()}
                          >
                            Save Hours
                          </Button>
                        </>
                      )}
                    </>
                  )}
              </div>
            }
          />

          {!canEdit && (isPolicyTabActive || isHoursTabActive) && (
            <Alert
              variant="warning"
              title="Read-only permissions"
              description={
                isHoursTabActive
                  ? "Only workspace Owners and Admins can modify operating hours and holidays."
                  : "Only workspace Owners and Admins can modify booking and notification settings."
              }
            />
          )}

          {isPolicyTabActive && validationSummary.length > 0 && (
            <Alert
              variant="error"
              title="Please correct the highlighted fields"
            >
              <ul className="list-disc space-y-1 pl-5">
                {validationSummary.map((message, index) => (
                  <li key={`${message}-${index}`}>{message}</li>
                ))}
              </ul>
            </Alert>
          )}

          {isHoursTabActive && hoursValidationSummary.length > 0 && (
            <Alert
              variant="error"
              title="Please fix the operating hours schedule"
            >
              <ul className="list-disc space-y-1 pl-5">
                {hoursValidationSummary.map((message, index) => (
                  <li key={`${message}-${index}`}>{message}</li>
                ))}
              </ul>
            </Alert>
          )}

          <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-on-surface-variant">
            <span>
              Workspace:{" "}
              <strong className="font-medium text-on-surface">
                {savedSettings?.businessName ??
                  (showPreviewControls
                    ? mockBusinessSettings.businessName
                    : "Current Workspace")}
              </strong>{" "}
              ({activeTimeZone})
            </span>
            {savedSettings?.updatedAtUtc ? (
              <span>
                {formatUpdatedTimestamp(savedSettings.updatedAtUtc)}
              </span>
            ) : (
              <Badge variant="default" size="sm">
                <span
                  aria-hidden="true"
                  className="material-symbols-outlined text-[14px]"
                >
                  info
                </span>
                {formatUpdatedTimestamp(null)}
              </Badge>
            )}
          </div>

          <Tabs
            tabs={tabs}
            value={activeTab}
            onChange={handleTabSelect}
            variant="underline"
            tabListClassName="flex-wrap rounded-card border border-outline-variant/60 bg-surface p-1 shadow-[var(--shadow-card)]"
            panelClassName="pt-2"
            ariaLabel="Business settings policy sections"
          />
        </form>
      )}

      {toastState && (
        <Toast
          isOpen
          variant={toastState.variant}
          title={toastState.title}
          message={toastState.message}
          onClose={() => setToastState(null)}
        />
      )}
    </PageContainer>
  )
}

export default BusinessSettingsPage

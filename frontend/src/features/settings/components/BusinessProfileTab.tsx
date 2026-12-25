import { useEffect, useRef, useState } from "react"
import { Link } from "react-router-dom"
import Alert from "../../../components/ui/Alert"
import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import ConfirmationDialog from "../../../components/ui/ConfirmationDialog"
import Divider from "../../../components/ui/Divider"
import Input from "../../../components/ui/Input"
import Select from "../../../components/ui/Select"
import { isApiError } from "../../../lib/apiClient"
import {
  CURRENCY_OPTIONS,
  getTimeZoneOptions,
  mapBusinessValidationErrors,
  slugifyBusinessName,
  validateBusinessForm,
  type BusinessFieldErrors,
  type BusinessFieldName,
} from "../../workspaces/businessValidation"
import type {
  BusinessProfileResponse,
  UpdateBusinessProfileRequest,
} from "../../workspaces/workspacesApi"
import type { BusinessRole } from "../types"

export interface BusinessProfileTabProps {
  profile: BusinessProfileResponse | null
  viewerRole: BusinessRole
  disabled?: boolean
  onSaveProfile?: (
    payload: UpdateBusinessProfileRequest,
  ) => Promise<BusinessProfileResponse>
  onDeactivateBusiness?: () => Promise<void>
  onNotify?: (toast: {
    variant: "success" | "error" | "warning" | "info"
    title: string
    message: string
  }) => void
}

function buildInitials(name: string): string {
  const letters = name
    .trim()
    .split(/\s+/)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()

  return letters || "WS"
}

function formatDateTime(isoUtc: string | null | undefined): string {
  if (!isoUtc) {
    return "Just now"
  }

  const parsed = new Date(isoUtc)
  if (Number.isNaN(parsed.getTime())) {
    return isoUtc
  }

  return parsed.toLocaleString(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  })
}

function toDraft(profile: BusinessProfileResponse): UpdateBusinessProfileRequest {
  return {
    name: profile.name,
    slug: profile.slug,
    timeZone: profile.timeZone,
    currency: profile.currency,
  }
}

/**
 * Module 1 Business Profile tab (`M1-F06`) rendered inside Business Settings.
 * Displays a live workspace identity summary, public booking link quick-share,
 * and an editable profile form for `Owner` / `Admin` roles.
 */
function BusinessProfileTab({
  profile,
  viewerRole,
  disabled = false,
  onSaveProfile,
  onDeactivateBusiness,
  onNotify,
}: BusinessProfileTabProps) {
  const [savedProfile, setSavedProfile] =
    useState<BusinessProfileResponse | null>(profile)
  const [draft, setDraft] = useState<UpdateBusinessProfileRequest>(() =>
    profile
      ? toDraft(profile)
      : {
          name: "",
          slug: "",
          timeZone: "Asia/Colombo",
          currency: "LKR",
        },
  )
  const [fieldErrors, setFieldErrors] = useState<BusinessFieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [isSaving, setIsSaving] = useState(false)
  const [confirmDeactivateOpen, setConfirmDeactivateOpen] = useState(false)
  const [isDeactivating, setIsDeactivating] = useState(false)
  const [copiedLink, setCopiedLink] = useState(false)
  const [prevProfileProp, setPrevProfileProp] = useState(profile)
  const copyTimerRef = useRef<number | null>(null)

  if (profile !== prevProfileProp) {
    setPrevProfileProp(profile)
    setSavedProfile(profile)
    if (profile) {
      setDraft(toDraft(profile))
    }
    setFieldErrors({})
    setFormError(null)
  }

  useEffect(() => {
    return () => {
      if (copyTimerRef.current !== null) {
        window.clearTimeout(copyTimerRef.current)
      }
    }
  }, [])

  if (!savedProfile) {
    return (
      <Card variant="outlined" padding="lg">
        <Alert
          variant="info"
          title="Business profile unavailable"
          description="Workspace profile details are still loading or unavailable."
        />
      </Card>
    )
  }

  const canEdit =
    !disabled && (viewerRole === "Owner" || viewerRole === "Admin")
  const baseline = toDraft(savedProfile)
  const isDirty =
    draft.name.trim() !== baseline.name ||
    draft.slug.trim().toLowerCase() !== baseline.slug ||
    draft.timeZone.trim() !== baseline.timeZone ||
    draft.currency.trim().toUpperCase() !== baseline.currency

  const previewSlug = draft.slug.trim().toLowerCase() || savedProfile.slug
  const bookingPath = `/book/${encodeURIComponent(previewSlug)}`
  const timeZoneOptions = getTimeZoneOptions(draft.timeZone)

  const clearFieldError = (field: BusinessFieldName) => {
    if (!fieldErrors[field]) {
      return
    }
    setFieldErrors((prev) => {
      const next = { ...prev }
      delete next[field]
      return next
    })
  }

  const handleCopyBookingLink = () => {
    const fullUrl = `${window.location.origin}${bookingPath}`
    if (navigator.clipboard?.writeText) {
      void navigator.clipboard.writeText(fullUrl).then(() => {
        setCopiedLink(true)
        if (copyTimerRef.current !== null) {
          window.clearTimeout(copyTimerRef.current)
        }
        copyTimerRef.current = window.setTimeout(() => {
          setCopiedLink(false)
          copyTimerRef.current = null
        }, 2000)
      })
    }
  }

  const handleDiscard = () => {
    setDraft(toDraft(savedProfile))
    setFieldErrors({})
    setFormError(null)
    onNotify?.({
      variant: "info",
      title: "Changes discarded",
      message: "Reverted business profile to the last saved values.",
    })
  }

  const handleSave = async () => {
    if (!canEdit || isSaving) {
      return
    }

    if (!isDirty) {
      onNotify?.({
        variant: "info",
        title: "No changes to save",
        message: "Business profile details already match the saved workspace.",
      })
      return
    }

    const clientErrors = validateBusinessForm(
      draft.name,
      draft.slug,
      draft.timeZone,
      draft.currency,
    )
    if (Object.keys(clientErrors).length > 0) {
      setFieldErrors(clientErrors)
      setFormError("Please fix the highlighted business profile fields.")
      onNotify?.({
        variant: "warning",
        title: "Check profile details",
        message: "Please resolve the highlighted validation errors.",
      })
      return
    }

    setFieldErrors({})
    setFormError(null)
    setIsSaving(true)

    const payload: UpdateBusinessProfileRequest = {
      name: draft.name.trim(),
      slug: draft.slug.trim().toLowerCase(),
      timeZone: draft.timeZone.trim(),
      currency: draft.currency.trim().toUpperCase(),
    }

    try {
      if (onSaveProfile) {
        const updated = await onSaveProfile(payload)
        setSavedProfile(updated)
        setDraft(toDraft(updated))
      } else {
        const updated: BusinessProfileResponse = {
          ...savedProfile,
          ...payload,
          updatedAtUtc: new Date().toISOString(),
        }
        setSavedProfile(updated)
        setDraft(toDraft(updated))
      }

      onNotify?.({
        variant: "success",
        title: "Business profile updated",
        message: "Core business identity details have been saved.",
      })
    } catch (error) {
      if (isApiError(error)) {
        if (error.status === 400 && error.validationErrors) {
          const { fieldErrors: mapped, unmappedMessages } =
            mapBusinessValidationErrors(error.validationErrors)
          setFieldErrors(mapped)
          setFormError(
            unmappedMessages[0] ??
              error.detail ??
              "Please correct the highlighted fields.",
          )
          return
        }

        if (error.status === 409) {
          const conflictMessage =
            error.detail ??
            "This booking slug is already taken. Please choose another one."
          setFieldErrors({ slug: conflictMessage })
          setFormError(conflictMessage)
          return
        }

        const msg = error.detail || error.message || "Unable to save profile."
        setFormError(msg)
        onNotify?.({
          variant: "error",
          title: "Unable to save profile",
          message: msg,
        })
        return
      }

      const fallbackMessage =
        error instanceof Error
          ? error.message
          : "An unexpected error occurred while saving your profile."
      setFormError(fallbackMessage)
      onNotify?.({
        variant: "error",
        title: "Unable to save profile",
        message: fallbackMessage,
      })
    } finally {
      setIsSaving(false)
    }
  }

  const isOwner = !disabled && viewerRole === "Owner"

  const handleConfirmDeactivate = async () => {
    if (!isOwner || !onDeactivateBusiness || isDeactivating) {
      return
    }

    setIsDeactivating(true)
    setFormError(null)
    try {
      await onDeactivateBusiness()
      setConfirmDeactivateOpen(false)
    } catch (error) {
      const msg = isApiError(error)
        ? error.detail || error.message || "Unable to deactivate business."
        : error instanceof Error
          ? error.message
          : "Unable to deactivate business."
      setFormError(msg)
      onNotify?.({
        variant: "error",
        title: "Unable to deactivate business",
        message: msg,
      })
      setConfirmDeactivateOpen(false)
    } finally {
      setIsDeactivating(false)
    }
  }

  return (
    <div className="space-y-6">
      {/* Identity Preview & Public Booking Link Hero Card */}
      <Card
        variant="elevated"
        padding="lg"
        className="relative overflow-hidden border border-primary/15 bg-gradient-to-br from-surface via-surface to-primary/[0.04]"
      >
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -top-14 -right-14 size-44 rounded-full bg-primary/[0.06] blur-2xl"
        />
        <div className="relative flex flex-col gap-5 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex min-w-0 items-start gap-4">
            <div className="flex size-14 shrink-0 items-center justify-center rounded-card bg-primary text-lg font-bold tracking-tight text-white shadow-xs">
              {buildInitials(draft.name || savedProfile.name)}
            </div>

            <div className="min-w-0 space-y-2">
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="truncate text-lg font-semibold text-on-surface">
                  {draft.name.trim() || savedProfile.name}
                </h2>
                <Badge
                  variant={savedProfile.isActive ? "success" : "warning"}
                  size="sm"
                  dot
                >
                  {savedProfile.isActive ? "Active Workspace" : "Inactive"}
                </Badge>
                <Badge variant="info" size="sm">
                  {viewerRole} View
                </Badge>
              </div>

              <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-on-surface-variant">
                <span className="inline-flex items-center gap-1.5">
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[15px] text-primary"
                  >
                    schedule
                  </span>
                  {draft.timeZone}
                </span>
                <span className="inline-flex items-center gap-1.5">
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[15px] text-primary"
                  >
                    payments
                  </span>
                  {draft.currency}
                </span>
                <span className="inline-flex items-center gap-1.5">
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[15px] text-primary"
                  >
                    calendar_today
                  </span>
                  Created {formatDateTime(savedProfile.createdAtUtc)}
                </span>
              </div>
            </div>
          </div>

          <div className="flex flex-col gap-2 rounded-control border border-outline-variant/80 bg-surface/90 p-3 shadow-xs sm:min-w-72">
            <div className="flex items-center justify-between gap-2">
              <span className="text-[11px] font-semibold uppercase tracking-wider text-on-surface-variant">
                Public Booking Link
              </span>
              {isDirty && draft.slug.trim().toLowerCase() !== baseline.slug && (
                <Badge variant="warning" size="sm">
                  Preview
                </Badge>
              )}
            </div>
            <div className="flex items-center justify-between gap-2">
              <code className="truncate rounded bg-surface-container-low/70 px-2 py-1 text-xs font-medium text-on-surface">
                {bookingPath}
              </code>
              <div className="flex shrink-0 items-center gap-1.5">
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={handleCopyBookingLink}
                  icon={
                    <span className="material-symbols-outlined text-[16px]">
                      {copiedLink ? "check" : "content_copy"}
                    </span>
                  }
                >
                  {copiedLink ? "Copied" : "Copy"}
                </Button>
                <Link
                  to={bookingPath}
                  className="inline-flex min-h-9 items-center gap-1 rounded-control border border-outline-variant bg-surface px-2.5 text-sm font-medium text-on-surface transition-colors hover:bg-surface-container-low focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
                  title="Open public booking page"
                >
                  <span className="material-symbols-outlined text-[16px]">
                    open_in_new
                  </span>
                </Link>
              </div>
            </div>
          </div>
        </div>
      </Card>

      {!canEdit && (
        <Alert
          variant="warning"
          title="Read-only permissions"
          description="Only workspace Owners and Admins can modify business profile identity details."
        />
      )}

      {formError && (
        <Alert
          variant="error"
          title="Unable to save business profile"
          description={formError}
        />
      )}

      {/* Core Business Identity Form Card */}
      <Card variant="outlined" padding="lg">
        <div className="space-y-6">
          <div>
            <h3 className="text-base font-semibold text-on-surface">
              Core Business Identity
            </h3>
            <p className="mt-1 text-sm text-on-surface-variant">
              Manage your workspace display name, public booking URL slug,
              operating time zone, and billing currency.
            </p>
          </div>

          <Divider />

          <div className="grid grid-cols-1 gap-5 md:grid-cols-2">
            <Input
              name="businessName"
              label="Business name"
              required
              maxLength={200}
              value={draft.name}
              error={fieldErrors.name}
              helperText="Displayed to customers on your public booking page, dashboard, and emails."
              disabled={!canEdit || isSaving}
              onChange={(event) => {
                setDraft((prev) => ({ ...prev, name: event.target.value }))
                clearFieldError("name")
                setFormError(null)
              }}
            />

            <div className="space-y-1.5">
              <Input
                name="businessSlug"
                label="Booking URL slug"
                required
                maxLength={100}
                value={draft.slug}
                error={fieldErrors.slug}
                helperText={`Public link: /book/${previewSlug}`}
                disabled={!canEdit || isSaving}
                onChange={(event) => {
                  setDraft((prev) => ({
                    ...prev,
                    slug: event.target.value.toLowerCase(),
                  }))
                  clearFieldError("slug")
                  setFormError(null)
                }}
              />
              {canEdit && (
                <button
                  type="button"
                  disabled={isSaving || draft.name.trim().length === 0}
                  onClick={() => {
                    const generated = slugifyBusinessName(draft.name)
                    if (generated) {
                      setDraft((prev) => ({ ...prev, slug: generated }))
                      clearFieldError("slug")
                      setFormError(null)
                    }
                  }}
                  className="inline-flex cursor-pointer items-center gap-1 text-xs font-medium text-primary hover:underline disabled:cursor-not-allowed disabled:opacity-45"
                >
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[14px]"
                  >
                    auto_fix_high
                  </span>
                  Generate slug from business name
                </button>
              )}
            </div>

            <Select
              name="businessTimeZone"
              label="Business time zone"
              required
              options={timeZoneOptions}
              value={draft.timeZone}
              error={fieldErrors.timeZone}
              helperText="Governs operating hours, booking slot windows, and reminder schedules."
              disabled={!canEdit || isSaving}
              onChange={(event) => {
                setDraft((prev) => ({ ...prev, timeZone: event.target.value }))
                clearFieldError("timeZone")
                setFormError(null)
              }}
            />

            <Select
              name="businessCurrency"
              label="Currency"
              required
              options={CURRENCY_OPTIONS}
              value={draft.currency}
              error={fieldErrors.currency}
              helperText="Used across service pricing, deposits, and recorded payments."
              disabled={!canEdit || isSaving}
              onChange={(event) => {
                setDraft((prev) => ({ ...prev, currency: event.target.value }))
                clearFieldError("currency")
                setFormError(null)
              }}
            />
          </div>

          <Divider />

          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex flex-wrap items-center gap-2 text-xs text-on-surface-variant">
              {isDirty ? (
                <Badge variant="warning" size="sm" dot>
                  Unsaved profile changes
                </Badge>
              ) : (
                <span>
                  Last updated: {formatDateTime(savedProfile.updatedAtUtc)}
                </span>
              )}
            </div>

            {canEdit && (
              <div className="flex flex-wrap items-center gap-2">
                {isDirty && (
                  <Button
                    type="button"
                    variant="outline"
                    size="md"
                    disabled={isSaving}
                    onClick={handleDiscard}
                    className="border-[#D1D5DB] bg-[#F3F4F6] text-[#374151] hover:border-[#9CA3AF] hover:bg-[#E5E7EB] hover:text-[#1F2937]"
                  >
                    Discard Changes
                  </Button>
                )}
                <Button
                  type="button"
                  variant="primary"
                  size="md"
                  loading={isSaving}
                  disabled={isSaving}
                  onClick={() => void handleSave()}
                >
                  Save Profile
                </Button>
              </div>
            )}
          </div>
        </div>
      </Card>

      {isOwner && onDeactivateBusiness && (
        <Card
          variant="outlined"
          padding="lg"
          className="border-error/30 bg-error/[0.02]"
        >
          <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="space-y-1">
              <div className="flex flex-wrap items-center gap-2">
                <h3 className="text-base font-semibold text-on-surface">
                  Business Status &amp; Removal
                </h3>
                <Badge
                  variant={savedProfile.isActive ? "success" : "warning"}
                  size="sm"
                  dot
                >
                  {savedProfile.isActive ? "Active" : "Inactive"}
                </Badge>
              </div>
              <p className="text-sm text-on-surface-variant">
                Deactivating <strong>{savedProfile.name}</strong> sets its
                status to Inactive and removes it from your active businesses.
                Any other businesses you own remain active, and existing
                booking and payment history is safely preserved.
              </p>
            </div>

            <Button
              type="button"
              variant="outline"
              size="md"
              disabled={isSaving || isDeactivating || !savedProfile.isActive}
              onClick={() => setConfirmDeactivateOpen(true)}
              className="shrink-0 border-error/40 text-error hover:bg-error/10"
            >
              Deactivate Business
            </Button>
          </div>
        </Card>
      )}

      <ConfirmationDialog
        isOpen={confirmDeactivateOpen}
        onClose={() => setConfirmDeactivateOpen(false)}
        onConfirm={() => void handleConfirmDeactivate()}
        variant="danger"
        loading={isDeactivating}
        title={`Deactivate "${savedProfile.name}"?`}
        description="This business will immediately become inactive and disappear from your active workspace switcher. Other businesses you own will not be affected, and past appointments and payments will be preserved."
        confirmText="Deactivate Business"
        cancelText="Keep Active"
      />
    </div>
  )
}

export default BusinessProfileTab

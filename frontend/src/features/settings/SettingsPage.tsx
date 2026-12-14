import { useCallback, useEffect, useState } from "react"
import { useParams } from "react-router-dom"
import {
  useWorkspace,
  type BusinessRole as WorkspaceRole,
} from "../../contexts/workspaceContextStore"
import BusinessSettingsPage from "./BusinessSettingsPage"
import { getBusinessSettings, updateBusinessSettings } from "./settingsApi"
import type {
  BusinessRole as SettingsRole,
  BusinessSettingsResponse,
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
 * Route-connected container for `/b/:businessId/settings` (`M5-F04` / `OLGAXBOOK-66`).
 * Loads and saves live workspace operational settings via `apiClient` and passes
 * the active member role from `WorkspaceContext` into `BusinessSettingsPage`.
 */
function SettingsPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const { workspaces, activeWorkspace } = useWorkspace()

  const [settings, setSettings] = useState<BusinessSettingsResponse | null>(
    null
  )
  const [loadedBusinessId, setLoadedBusinessId] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace
  const viewerRole = mapWorkspaceRole(currentWorkspace?.role)

  useEffect(() => {
    if (!businessId) {
      return
    }

    const controller = new AbortController()

    getBusinessSettings(businessId, { signal: controller.signal })
      .then((data) => {
        if (controller.signal.aborted) {
          return
        }

        setSettings(data)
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

  const isLoading =
    Boolean(businessId) &&
    loadedBusinessId !== businessId &&
    errorMessage === null

  const handleRetry = useCallback(() => {
    if (!businessId) {
      return
    }

    setErrorMessage(null)
    setLoadedBusinessId(null)
    setReloadNonce((nonce) => nonce + 1)
  }, [businessId])

  const handleSaveSettings = useCallback(
    async (payload: UpdateBusinessSettingsRequest) => {
      const updated = await updateBusinessSettings(businessId, payload)
      setSettings(updated)
      return updated
    },
    [businessId]
  )

  return (
    <BusinessSettingsPage
      initialData={settings}
      viewerRole={viewerRole}
      loading={isLoading}
      errorMessage={errorMessage}
      onRetry={handleRetry}
      onSaveSettings={handleSaveSettings}
      showPreviewControls={false}
    />
  )
}

export default SettingsPage

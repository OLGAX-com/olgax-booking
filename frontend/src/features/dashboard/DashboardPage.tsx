import { useCallback, useEffect, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import Toast from "../../components/ui/Toast"
import { getDashboardOverview } from "./dashboardApi"
import DashboardOverviewPage from "./DashboardOverviewPage"
import type { BusinessDashboardOverview } from "./types"

/**
 * Route-connected container for `/b/:businessId/dashboard` (`M5-F01` / Tasks 71 & 72).
 * Loads live dashboard overview metrics from the backend and routes Quick Actions
 * and Setup Checklist navigation to workspace pages.
 */
function DashboardPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const navigate = useNavigate()

  const [overview, setOverview] = useState<BusinessDashboardOverview | null>(
    null
  )
  const [loadedBusinessId, setLoadedBusinessId] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)
  const [toastMessage, setToastMessage] = useState<string | null>(null)

  useEffect(() => {
    if (!businessId) {
      return
    }

    const controller = new AbortController()

    getDashboardOverview(businessId, { signal: controller.signal })
      .then((data) => {
        if (controller.signal.aborted) {
          return
        }

        setOverview(data)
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
            : "Unable to load dashboard overview from the server."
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

  const handleShareBookingPage = useCallback(() => {
    if (!businessId) {
      setToastMessage("Public booking link is not configured yet.")
      return
    }

    const bookingUrl = `${window.location.origin}/book/${encodeURIComponent(businessId)}`
    if (navigator.clipboard?.writeText) {
      void navigator.clipboard
        .writeText(bookingUrl)
        .then(() => {
          setToastMessage(`Copied public booking URL: ${bookingUrl}`)
        })
        .catch(() => {
          setToastMessage(`Public booking URL: ${bookingUrl}`)
        })
      return
    }

    setToastMessage(`Public booking URL: ${bookingUrl}`)
  }, [businessId])

  const handleViewBookingPage = useCallback(() => {
    if (businessId) {
      navigate(`/book/${encodeURIComponent(businessId)}`)
    }
  }, [businessId, navigate])

  return (
    <>
      <DashboardOverviewPage
        data={overview}
        loading={isLoading}
        errorMessage={errorMessage}
        onRetry={handleRetry}
        onContinueSetup={() => navigate(`/b/${businessId}/settings`)}
        onViewBookingPage={businessId ? handleViewBookingPage : undefined}
        onCreateAppointment={() => navigate(`/b/${businessId}/appointments`, {
          state: { createAppointment: true },
        })}
        onViewAllAppointments={() => navigate(`/b/${businessId}/appointments`)}
        onSelectAppointment={(appointmentId) =>
          navigate(
            `/b/${encodeURIComponent(businessId)}/appointments/${encodeURIComponent(appointmentId)}`
          )
        }
        onAddService={() => navigate(`/b/${businessId}/services`)}
        onAddStaffMember={() => navigate(`/b/${businessId}/staff`)}
        onShareBookingPage={handleShareBookingPage}
      />

      {toastMessage && (
        <Toast
          isOpen
          variant="info"
          title="Booking link"
          message={toastMessage}
          onClose={() => setToastMessage(null)}
        />
      )}
    </>
  )
}

export default DashboardPage

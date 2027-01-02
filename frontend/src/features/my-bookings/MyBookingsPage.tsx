import { useEffect, useState, type FormEvent } from "react"
import { useNavigate } from "react-router-dom"
import { FadeIn, StaggerItem, StaggerList } from "../../components/motion"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Pagination from "../../components/ui/Pagination"
import { useAuth } from "../../contexts/authContextStore"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import { formatMoney, formatTimestampTime } from "../../lib/format"
import type { PagedResponse } from "../../types/api"
import { logoutSession } from "../auth/authApi"
import {
  getMyAppointments,
  type MyAppointmentItem,
  type MyAppointmentsScope,
} from "./myBookingsApi"

const PAGE_SIZE = 10

const SCOPE_TABS: readonly { value: MyAppointmentsScope; label: string }[] = [
  { value: "upcoming", label: "Upcoming" },
  { value: "past", label: "Past" },
  { value: "all", label: "All" },
]

function formatAppointmentDate(isoUtc: string, timeZone: string): string {
  try {
    return new Intl.DateTimeFormat("en-LK", {
      timeZone,
      weekday: "short",
      year: "numeric",
      month: "short",
      day: "numeric",
    }).format(new Date(isoUtc))
  } catch {
    return isoUtc.slice(0, 10)
  }
}

function getStatusPresentation(status: string): {
  label: string
  variant: "default" | "success" | "warning" | "error" | "info"
} {
  switch (status.toLowerCase()) {
    case "confirmed":
      return { label: "Confirmed", variant: "success" }
    case "pending":
      return { label: "Pending", variant: "warning" }
    case "completed":
      return { label: "Completed", variant: "info" }
    case "cancelled":
      return { label: "Cancelled", variant: "error" }
    case "noshow":
    case "no_show":
      return { label: "No-show", variant: "error" }
    default:
      return { label: status, variant: "default" }
  }
}

function MyBookingsPage() {
  const navigate = useNavigate()
  const { user, clearSession } = useAuth()
  const { workspaces, clearWorkspaces } = useWorkspace()

  const [scope, setScope] = useState<MyAppointmentsScope>("upcoming")
  const [page, setPage] = useState(1)
  const [data, setData] = useState<PagedResponse<MyAppointmentItem> | null>(null)
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)
  const [isSigningOut, setIsSigningOut] = useState(false)
  const [slugInput, setSlugInput] = useState("")

  const requestKey = `${scope}:${page}:${reloadNonce}`

  useEffect(() => {
    const controller = new AbortController()

    getMyAppointments({ scope, page, pageSize: PAGE_SIZE }, controller.signal)
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }

        setData(response)
        setErrorMessage(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        setErrorMessage(
          isApiError(error)
            ? error.detail || error.message
            : "Could not load your appointments. Please try again.",
        )
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [page, requestKey, scope])

  const isLoading = loadedKey !== requestKey

  const handleScopeChange = (nextScope: MyAppointmentsScope) => {
    if (nextScope === scope) {
      return
    }
    setScope(nextScope)
    setPage(1)
  }

  const handleGoToSlug = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    const normalized = slugInput.trim().toLowerCase()
    if (!normalized) {
      return
    }
    navigate(`/book/${encodeURIComponent(normalized)}`)
  }

  const handleSignOut = async () => {
    if (isSigningOut) {
      return
    }

    setIsSigningOut(true)
    try {
      await logoutSession()
    } catch {
      // Clear local state even if server logout fails.
    } finally {
      clearWorkspaces()
      clearSession()
      setIsSigningOut(false)
      navigate("/login", { replace: true })
    }
  }

  const items = data?.items ?? []

  return (
    <div className="min-h-screen bg-background">
      <header className="border-b border-outline-variant bg-surface">
        <div className="mx-auto flex max-w-5xl items-center justify-between gap-4 px-6 py-4">
          <div className="flex min-w-0 items-center gap-3">
            <div className="flex size-9 shrink-0 items-center justify-center rounded-control bg-primary text-white">
              <span className="material-symbols-outlined text-xl" aria-hidden="true">
                event_note
              </span>
            </div>
            <div className="min-w-0">
              <p className="text-sm font-semibold text-on-surface">Olgax Book</p>
              <button
                type="button"
                onClick={() => navigate("/profile")}
                className="block max-w-full truncate text-xs text-primary hover:underline"
              >
                {user?.fullName || user?.email || "My account"}
              </button>
            </div>
          </div>

          <div className="flex shrink-0 items-center gap-2">
            {workspaces.length > 0 && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => navigate("/workspaces")}
              >
                Workspaces
              </Button>
            )}
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleSignOut}
              disabled={isSigningOut}
            >
              {isSigningOut ? "Signing out..." : "Sign out"}
            </Button>
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-5xl space-y-6 px-5 py-8 sm:py-12">
        <FadeIn className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <p className="mb-1 text-xs font-semibold uppercase tracking-widest text-primary">
              Customer Portal
            </p>
            <h1 className="text-3xl font-bold tracking-tight text-on-surface">
              My Bookings
            </h1>
            <p className="mt-1 text-sm text-on-surface-variant">
              View your upcoming and past appointments across businesses.
            </p>
          </div>

          <div
            role="tablist"
            aria-label="Appointment filter"
            className="inline-flex w-fit rounded-control border border-outline-variant bg-surface p-1"
          >
            {SCOPE_TABS.map((tab) => {
              const active = scope === tab.value
              return (
                <button
                  key={tab.value}
                  type="button"
                  role="tab"
                  aria-selected={active}
                  onClick={() => handleScopeChange(tab.value)}
                  className={[
                    "rounded-control px-3.5 py-1.5 text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary",
                    active
                      ? "bg-primary text-white"
                      : "text-on-surface-variant hover:bg-surface-container-low hover:text-on-surface",
                  ].join(" ")}
                >
                  {tab.label}
                </button>
              )
            })}
          </div>
        </FadeIn>

        {isLoading ? (
          <div className="space-y-4">
            {Array.from({ length: 3 }, (_, idx) => (
              <Card key={idx} variant="elevated" padding="md">
                <LoadingState
                  variant="skeleton"
                  shape="rectangle"
                  height={96}
                  ariaLabel="Loading appointment"
                />
              </Card>
            ))}
          </div>
        ) : errorMessage ? (
          <Alert
            variant="error"
            title="Unable to load your bookings"
            description={errorMessage}
            actionLabel="Retry"
            onAction={() => setReloadNonce((n) => n + 1)}
          />
        ) : items.length === 0 ? (
          <Card variant="outlined" padding="lg" className="space-y-6">
            <EmptyState
              iconName="event_busy"
              title={
                scope === "upcoming"
                  ? "No upcoming appointments"
                  : scope === "past"
                    ? "No past appointments yet"
                    : "You haven't booked any appointments yet"
              }
              description="When you book online while signed in with your account email, your appointments automatically appear here."
            />

            <form
              onSubmit={handleGoToSlug}
              className="mx-auto flex max-w-md flex-col gap-3 sm:flex-row sm:items-end"
            >
              <div className="flex-1">
                <Input
                  name="bookingSlug"
                  label="Have a business booking link?"
                  placeholder="e.g. bloom-studio"
                  value={slugInput}
                  onChange={(event) => setSlugInput(event.target.value)}
                />
              </div>
              <Button type="submit" variant="primary" disabled={!slugInput.trim()}>
                Book Now
              </Button>
            </form>

            {workspaces.length === 0 && (
              <p className="text-center text-xs text-on-surface-variant">
                Running a business?{" "}
                <button
                  type="button"
                  onClick={() => navigate("/workspaces")}
                  className="font-medium text-primary hover:underline"
                >
                  Create a business workspace
                </button>
              </p>
            )}
          </Card>
        ) : (
          <>
            <StaggerList className="space-y-4">
              {items.map((item) => {
                const statusInfo = getStatusPresentation(item.status)
                const timeRange = `${formatTimestampTime(item.startsAtUtc, {
                  timeZone: item.businessTimeZoneId,
                })} – ${formatTimestampTime(item.endsAtUtc, {
                  timeZone: item.businessTimeZoneId,
                })}`

                return (
                  <StaggerItem key={item.appointmentId}>
                    <Card
                      variant="elevated"
                      padding="lg"
                      className="border border-outline-variant/70"
                    >
                      <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
                        <div className="min-w-0 space-y-2">
                          <div className="flex flex-wrap items-center gap-2">
                            <h2 className="truncate text-lg font-semibold text-on-surface">
                              {item.businessName}
                            </h2>
                            <Badge variant={statusInfo.variant} dot>
                              {statusInfo.label}
                            </Badge>
                          </div>

                          <p className="text-sm font-medium text-on-surface">
                            {formatAppointmentDate(
                              item.startsAtUtc,
                              item.businessTimeZoneId,
                            )}{" "}
                            · {timeRange}{" "}
                            <span className="text-xs font-normal text-on-surface-variant">
                              ({item.businessTimeZoneId})
                            </span>
                          </p>

                          <ul className="space-y-1 text-sm text-on-surface-variant">
                            {item.services.map((service, idx) => (
                              <li key={`${item.appointmentId}-svc-${idx}`}>
                                <span className="font-medium text-on-surface">
                                  {service.serviceName}
                                </span>{" "}
                                · {service.durationMinutes} min · with{" "}
                                {service.staffName}
                              </li>
                            ))}
                          </ul>

                          {item.customerNotes && (
                            <p className="rounded-control bg-surface-container-low px-3 py-2 text-xs text-on-surface-variant">
                              Note: {item.customerNotes}
                            </p>
                          )}
                        </div>

                        <div className="flex shrink-0 flex-row items-center justify-between gap-3 sm:flex-col sm:items-end">
                          <p className="text-lg font-bold tabular-nums text-primary">
                            {formatMoney(item.totalAmount)}
                          </p>

                          <Button
                            type="button"
                            variant="outline"
                            size="sm"
                            onClick={() =>
                              navigate(
                                `/book/${encodeURIComponent(item.businessSlug)}`,
                              )
                            }
                          >
                            Book Again
                          </Button>
                        </div>
                      </div>
                    </Card>
                  </StaggerItem>
                )
              })}
            </StaggerList>

            {data && data.totalPages > 1 && (
              <Pagination
                currentPage={data.page}
                totalPages={data.totalPages}
                totalCount={data.totalCount}
                pageSize={data.pageSize}
                onPageChange={setPage}
              />
            )}
          </>
        )}
      </main>
    </div>
  )
}

export default MyBookingsPage

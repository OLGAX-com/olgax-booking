import { useCallback, useEffect, useMemo, useState } from "react"
import { Link, useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import { AnimatedStep } from "../../components/motion"
import Alert from "../../components/ui/Alert"
import BookingSummary, {
  type BookingSummaryService,
} from "../../components/ui/BookingSummary"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import LoadingState from "../../components/ui/LoadingState"
import { useAuth } from "../../contexts/authContextStore"
import { isApiError } from "../../lib/apiClient"
import {
  DEFAULT_CURRENCY,
  formatDateOnly,
  formatMoney,
  formatTimestampTime,
} from "../../lib/format"
import type {
  GuestDetailsFormValues,
  GuestFieldErrors,
  GuestFieldName,
} from "./GuestCheckoutStep"
import ServiceSelectionStep from "./ServiceSelectionStep"
import {
  formatDurationLabel,
  getLocalDateIso,
  type BookingWizardStep,
  type SelectedBookingService,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"
import {
  createPublicAppointment,
  getPublicServices,
  resolvePublicBusiness,
  type PublicAppointmentConfirmationResponse,
  type PublicBusinessSummary,
  type PublicServiceItem,
} from "./publicBookingApi"

function buildBusinessInitials(name?: string | null): string {
  const trimmed = name?.trim()
  if (!trimmed) {
    return "OB"
  }

  const initials = trimmed
    .split(/\s+/)
    .filter(Boolean)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()

  return initials || "OB"
}

const WIZARD_STEPS: readonly {
  step: BookingWizardStep
  label: string
  shortLabel: string
}[] = [
  { step: 1, label: "Service", shortLabel: "Service" },
  { step: 2, label: "Staff", shortLabel: "Staff" },
  { step: 3, label: "Date & Time", shortLabel: "Time" },
  { step: 4, label: "Your Details", shortLabel: "Details" },
  { step: 5, label: "Review", shortLabel: "Review" },
]

const EMPTY_GUEST_DETAILS: GuestDetailsFormValues = {
  fullName: "",
  email: "",
  phone: "",
  customerNotes: "",
}

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const MAX_NOTES_LENGTH = 1000

function mapValidationErrors(
  validationErrors?: Record<string, string[]>
): GuestFieldErrors {
  if (!validationErrors) {
    return {}
  }

  const mapped: GuestFieldErrors = {}
  for (const [rawKey, messages] of Object.entries(validationErrors)) {
    const firstMessage = messages[0]
    if (!firstMessage) {
      continue
    }

    const normalizedKey = rawKey.trim().toLowerCase()
    if (normalizedKey === "fullname" || normalizedKey === "customer.fullname") {
      mapped.fullName = firstMessage
    } else if (
      normalizedKey === "email" ||
      normalizedKey === "customer.email"
    ) {
      mapped.email = firstMessage
    } else if (
      normalizedKey === "phone" ||
      normalizedKey === "customer.phone"
    ) {
      mapped.phone = firstMessage
    } else if (normalizedKey === "customernotes") {
      mapped.customerNotes = firstMessage
    }
  }

  return mapped
}

/**
 * Public Guest Booking Wizard (`/book/:businessIdentifier`) accepting either a slug
 * (e.g. `/book/bloom-studio`) or a business UUID, implementing the 5-step Figma flow (`B02`–`B07` + `B06a`).
 */
function PublicBookingPage() {
  const { businessIdentifier = "" } = useParams<{ businessIdentifier: string }>()
  const trimmedIdentifier = businessIdentifier.trim()
  const { isAuthenticated, user } = useAuth()

  const [business, setBusiness] = useState<PublicBusinessSummary | null>(null)
  const [services, setServices] = useState<PublicServiceItem[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const validBusinessId = business?.id ?? null

  const [step, setStep] = useState<BookingWizardStep>(1)
  const [steps, setSteps] = useState<typeof import("./bookingSteps") | null>(null)
  const [stepLoadFailures, setStepLoadFailures] = useState(0)
  const [isLoadingSteps, setIsLoadingSteps] = useState(false)
  const [stepDirection, setStepDirection] = useState<1 | -1>(1)
  const [selectedServices, setSelectedServices] = useState<
    SelectedBookingService[]
  >([])
  const [selectedDate, setSelectedDate] = useState(() => getLocalDateIso(0))
  const [selectedSlot, setSelectedSlot] = useState<SelectedBookingSlot | null>(
    null
  )
  const [guestOverrides, setGuestOverrides] =
    useState<Partial<GuestDetailsFormValues>>({})

  const guestDetails = useMemo<GuestDetailsFormValues>(
    () => ({
      fullName:
        guestOverrides.fullName ??
        (isAuthenticated && user?.fullName ? user.fullName : EMPTY_GUEST_DETAILS.fullName),
      email:
        guestOverrides.email ??
        (isAuthenticated && user?.email ? user.email : EMPTY_GUEST_DETAILS.email),
      phone: guestOverrides.phone ?? EMPTY_GUEST_DETAILS.phone,
      customerNotes:
        guestOverrides.customerNotes ?? EMPTY_GUEST_DETAILS.customerNotes,
    }),
    [guestOverrides, isAuthenticated, user],
  )
  const [fieldErrors, setFieldErrors] = useState<GuestFieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [slotConflictNotice, setSlotConflictNotice] = useState<string | null>(
    null
  )
  const [conflictModalMessage, setConflictModalMessage] = useState<
    string | null
  >(null)
  const [slotRefreshNonce, setSlotRefreshNonce] = useState(0)
  const [confirmation, setConfirmation] =
    useState<PublicAppointmentConfirmationResponse | null>(null)

  const requestKey = trimmedIdentifier
    ? `${trimmedIdentifier}:${reloadNonce}`
    : null

  useEffect(() => {
    if (!requestKey || !trimmedIdentifier) {
      return
    }

    const controller = new AbortController()

    resolvePublicBusiness(trimmedIdentifier, controller.signal)
      .then(async (resolvedBusiness) => {
        if (controller.signal.aborted) {
          return
        }

        setBusiness(resolvedBusiness)

        if (!resolvedBusiness.publicBookingEnabled) {
          setServices([])
          setLoadError(null)
          setLoadedKey(requestKey)
          return
        }

        const catalog = await getPublicServices(
          resolvedBusiness.id,
          controller.signal
        )
        if (controller.signal.aborted) {
          return
        }

        setServices(catalog)
        setLoadError(null)
        setLoadedKey(requestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        setBusiness(null)
        setServices([])
        if (isApiError(error) && error.status === 404) {
          setLoadError(
            "This booking page could not be found or is currently inactive."
          )
        } else {
          setLoadError(
            isApiError(error)
              ? error.detail || error.message
              : "Unable to load booking services. Please try again."
          )
        }
        setLoadedKey(requestKey)
      })

    return () => {
      controller.abort()
    }
  }, [requestKey, trimmedIdentifier])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

  async function loadBookingSteps() {
    if (isLoadingSteps) return
    setIsLoadingSteps(true)
    try {
      setSteps(await import("./bookingSteps"))
      setStepLoadFailures(0)
    } catch {
      setStepLoadFailures((count) => count + 1)
    } finally {
      setIsLoadingSteps(false)
    }
  }

  const goToStep = useCallback(
    (nextStep: BookingWizardStep) => {
      setStepDirection(nextStep >= step ? 1 : -1)
      setStep(nextStep)
      setSubmitError(null)
      if (typeof window !== "undefined") {
        window.scrollTo({ top: 0, behavior: "smooth" })
      }
    },
    [step]
  )

  const handleToggleService = useCallback((service: PublicServiceItem) => {
    setSelectedSlot(null)
    setSelectedServices((current) => {
      const exists = current.some((item) => item.service.id === service.id)
      if (exists) {
        return current.filter((item) => item.service.id !== service.id)
      }

      return [
        ...current,
        {
          service,
          staffMemberId: null,
          staffMemberName: null,
        },
      ]
    })
  }, [])

  const handleMoveService = useCallback(
    (index: number, direction: "up" | "down") => {
      setSelectedSlot(null)
      setSelectedServices((current) => {
        const targetIndex = direction === "up" ? index - 1 : index + 1
        if (targetIndex < 0 || targetIndex >= current.length) {
          return current
        }

        const copy = [...current]
        const [moved] = copy.splice(index, 1)
        copy.splice(targetIndex, 0, moved)
        return copy
      })
    },
    []
  )

  const handleRemoveService = useCallback((serviceId: string) => {
    setSelectedSlot(null)
    setSelectedServices((current) =>
      current.filter((item) => item.service.id !== serviceId)
    )
  }, [])

  const handleSelectStaff = useCallback(
    (
      serviceId: string,
      staffMemberId: string | null,
      staffMemberName: string | null
    ) => {
      setSelectedSlot(null)
      setSelectedServices((current) =>
        current.map((item) =>
          item.service.id === serviceId
            ? {
                ...item,
                staffMemberId,
                staffMemberName,
              }
            : item
        )
      )
    },
    []
  )

  const handleChangeDate = useCallback((nextDate: string) => {
    setSelectedDate(nextDate)
    setSelectedSlot(null)
    setSlotConflictNotice(null)
  }, [])

  const handleSelectSlot = useCallback((slot: SelectedBookingSlot) => {
    setSelectedSlot(slot)
    setSlotConflictNotice(null)
  }, [])

  const handleChangeGuestField = useCallback(
    (field: GuestFieldName, value: string) => {
      setGuestOverrides((current) => ({ ...current, [field]: value }))
      setFieldErrors((current) => {
        if (!current[field]) {
          return current
        }
        const next = { ...current }
        delete next[field]
        return next
      })
      setSubmitError(null)
    },
    []
  )

  const validateGuestDetails = useCallback((): GuestFieldErrors => {
    const errors: GuestFieldErrors = {}
    const trimmedName = guestDetails.fullName.trim()
    const trimmedEmail = guestDetails.email.trim()
    const trimmedNotes = guestDetails.customerNotes.trim()

    if (!trimmedName) {
      errors.fullName = "Full name is required."
    }

    if (!trimmedEmail) {
      errors.email = "Email address is required."
    } else if (!EMAIL_PATTERN.test(trimmedEmail)) {
      errors.email = "Please enter a valid email address."
    }

    if (trimmedNotes.length > MAX_NOTES_LENGTH) {
      errors.customerNotes = `Notes must not exceed ${MAX_NOTES_LENGTH} characters.`
    }

    return errors
  }, [guestDetails])

  const handleContinueToReview = useCallback(() => {
    const errors = validateGuestDetails()
    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      return
    }
    setFieldErrors({})
    goToStep(5)
  }, [goToStep, validateGuestDetails])

  const handleConfirmBooking = useCallback(async () => {
    if (
      isSubmitting ||
      !validBusinessId ||
      !selectedSlot ||
      selectedServices.length === 0
    ) {
      return
    }

    const errors = validateGuestDetails()
    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      goToStep(4)
      return
    }

    const trimmedName = guestDetails.fullName.trim()
    const trimmedEmail = guestDetails.email.trim()
    const trimmedPhone = guestDetails.phone.trim()
    const trimmedNotes = guestDetails.customerNotes.trim()

    setIsSubmitting(true)
    setSubmitError(null)
    setFieldErrors({})

    try {
      const result = await createPublicAppointment(validBusinessId, {
        startsAtUtc: selectedSlot.slot.startsAtUtc,
        services: selectedServices.map((item) => ({
          serviceId: item.service.id,
          staffMemberId: item.staffMemberId,
        })),
        customer: {
          fullName: trimmedName,
          email: trimmedEmail,
          phone: trimmedPhone || null,
        },
        customerNotes: trimmedNotes || null,
      })

      setConfirmation(result)
      setSlotConflictNotice(null)
      setConflictModalMessage(null)
      if (typeof window !== "undefined") {
        window.scrollTo({ top: 0, behavior: "smooth" })
      }
    } catch (error: unknown) {
      if (isApiError(error)) {
        if (error.status === 409) {
          if (error.code === "PUBLIC_BOOKING_DISABLED") {
            setSubmitError(
              error.detail ||
                "Online booking is currently disabled for this business."
            )
          } else {
            setConflictModalMessage(
              error.detail ||
                "Another booking reserved one of your sequential segments just before confirmation completed. Your appointment was not created."
            )
          }
        } else if (error.status === 400) {
          const mapped = mapValidationErrors(error.validationErrors)
          if (Object.keys(mapped).length > 0) {
            setFieldErrors(mapped)
            goToStep(4)
          }
          setSubmitError(
            error.detail || "Please review your booking details and try again."
          )
        } else if (error.status === 429) {
          setSubmitError(
            "Too many booking requests right now. Please wait a moment and try again."
          )
        } else {
          setSubmitError(
            error.detail ||
              error.message ||
              "Unable to complete your booking. Please try again."
          )
        }
      } else {
        setSubmitError("Unable to complete your booking. Please try again.")
      }
    } finally {
      setIsSubmitting(false)
    }
  }, [
    goToStep,
    guestDetails,
    isSubmitting,
    selectedServices,
    selectedSlot,
    validBusinessId,
    validateGuestDetails,
  ])

  const handleResolveConflictToSlots = useCallback(() => {
    const notice =
      conflictModalMessage ||
      "That time slot was just booked by someone else. We've refreshed available times — please select another slot."
    setConflictModalMessage(null)
    setSelectedSlot(null)
    setSlotConflictNotice(notice)
    setSlotRefreshNonce((n) => n + 1)
    goToStep(3)
  }, [conflictModalMessage, goToStep])

  const handleBookAnother = useCallback(() => {
    setConfirmation(null)
    setSelectedServices([])
    setSelectedSlot(null)
    setSelectedDate(getLocalDateIso(0))
    setGuestOverrides({})
    setFieldErrors({})
    setSubmitError(null)
    setSlotConflictNotice(null)
    setConflictModalMessage(null)
    setStepDirection(-1)
    setStep(1)
    if (typeof window !== "undefined") {
      window.scrollTo({ top: 0, behavior: "smooth" })
    }
  }, [])

  const summaryServices = useMemo<BookingSummaryService[]>(
    () =>
      selectedServices.map((item) => ({
        id: item.service.id,
        name: item.service.name,
        durationMinutes: item.service.durationMinutes,
        unitPrice: item.service.price.amount,
        staffName: item.staffMemberName ?? "Any available",
      })),
    [selectedServices]
  )

  const summaryCurrency =
    selectedServices[0]?.service.price.currency ??
    services[0]?.price.currency ??
    business?.currency ??
    DEFAULT_CURRENCY

  const businessName = business?.name ?? "Olgax Book"
  const businessInitials = buildBusinessInitials(business?.name)
  const businessSubtitle = business?.timeZone
    ? `Online Appointment Booking · ${business.timeZone}`
    : "Online Appointment Booking"
  const isBookingAvailable = Boolean(
    business && business.publicBookingEnabled && validBusinessId
  )

  const totalAmount = useMemo(
    () =>
      selectedServices.reduce(
        (sum, item) => sum + item.service.price.amount,
        0
      ),
    [selectedServices]
  )

  const totalDurationMinutes = useMemo(
    () =>
      selectedServices.reduce(
        (sum, item) => sum + item.service.durationMinutes,
        0
      ),
    [selectedServices]
  )

  return (
    <div className="flex min-h-screen flex-col bg-background">
      {/* Public Brand Header */}
      <header className="sticky top-0 z-30 border-b border-outline-variant/80 bg-surface/90 backdrop-blur-md">
        <PageContainer className="flex items-center justify-between gap-4 py-3.5">
          <div className="flex min-w-0 items-center gap-3">
            <div className="flex size-9 shrink-0 items-center justify-center rounded-control bg-primary text-xs font-bold tracking-tight text-white">
              {businessInitials}
            </div>
            <div className="min-w-0">
              <p className="truncate text-sm font-semibold leading-tight text-on-surface">
                {businessName}
              </p>
              <h1 className="truncate text-xs text-on-surface-variant">
                {businessSubtitle}
              </h1>
            </div>
          </div>

          <div className="flex shrink-0 items-center gap-2 sm:gap-3">
            {isAuthenticated && user ? (
              <>
                <span className="hidden rounded-full bg-surface-container-low px-2.5 py-1 text-xs text-on-surface-variant md:inline-flex">
                  Signed in as {user.email}
                </span>
                <Link
                  to="/my-bookings"
                  className="text-xs font-semibold text-primary hover:underline"
                >
                  My Bookings
                </Link>
              </>
            ) : trimmedIdentifier ? (
              <Link
                to={`/login?next=${encodeURIComponent(`/book/${business?.slug || trimmedIdentifier}`)}`}
                className="text-xs font-semibold text-primary hover:underline"
              >
                Sign in
              </Link>
            ) : null}

            {!confirmation && isBookingAvailable && !loading && !loadError && (
              <span className="shrink-0 rounded-full border border-primary-border bg-primary-soft px-3 py-1 text-xs font-semibold text-primary">
                Step {step} of {WIZARD_STEPS.length}
              </span>
            )}
          </div>
        </PageContainer>

        {/* Connected 5-Step Progress Stepper */}
        {!confirmation && isBookingAvailable && !loading && !loadError && (
          <div className="border-t border-outline-variant/60 bg-surface">
            <PageContainer className="py-3">
              <nav aria-label="Booking progress">
                <ol className="flex items-center justify-between gap-1 sm:gap-2">
                  {WIZARD_STEPS.map((item, idx) => {
                    const isActive = step === item.step
                    const isCompleted = step > item.step
                    const canNavigate = isCompleted && !isSubmitting

                    return (
                      <li
                        key={item.step}
                        className={[
                          "flex items-center",
                          idx < WIZARD_STEPS.length - 1 ? "flex-1" : "shrink-0",
                        ].join(" ")}
                      >
                        <button
                          type="button"
                          disabled={!canNavigate}
                          aria-current={isActive ? "step" : undefined}
                          onClick={() => {
                            if (canNavigate) {
                              goToStep(item.step)
                            }
                          }}
                          className={[
                            "group flex shrink-0 items-center gap-2 rounded-control px-1.5 py-1 text-left transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary",
                            canNavigate ? "cursor-pointer hover:bg-surface-container-low" : "cursor-default",
                          ].join(" ")}
                        >
                          <span
                            className={[
                              "flex size-7 shrink-0 items-center justify-center rounded-full text-xs font-bold transition-colors",
                              isActive
                                ? "bg-primary text-white shadow-[var(--shadow-card)]"
                                : isCompleted
                                  ? "bg-primary-soft text-primary"
                                  : "bg-surface-container text-on-surface-variant",
                            ].join(" ")}
                          >
                            {isCompleted ? (
                              <span
                                className="material-symbols-outlined"
                                style={{ fontSize: "15px" }}
                                aria-hidden="true"
                              >
                                check
                              </span>
                            ) : (
                              item.step
                            )}
                          </span>

                          <span className="hidden min-w-0 sm:block">
                            <span
                              className={[
                                "block text-[10px] font-semibold uppercase tracking-wide leading-none",
                                isActive
                                  ? "text-primary"
                                  : "text-on-surface-variant",
                              ].join(" ")}
                            >
                              Step {item.step}
                            </span>
                            <span
                              className={[
                                "mt-0.5 block truncate text-xs font-semibold leading-tight",
                                isActive
                                  ? "text-on-surface"
                                  : isCompleted
                                    ? "text-on-surface"
                                    : "text-on-surface-variant",
                              ].join(" ")}
                            >
                              {item.label}
                            </span>
                          </span>
                        </button>

                        {idx < WIZARD_STEPS.length - 1 && (
                          <div
                            className="mx-1.5 h-0.5 flex-1 overflow-hidden rounded-full bg-outline-variant/60 sm:mx-3"
                            aria-hidden="true"
                          >
                            <div
                              className={[
                                "h-full rounded-full bg-primary transition-all duration-300",
                                isCompleted ? "w-full" : "w-0",
                              ].join(" ")}
                            />
                          </div>
                        )}
                      </li>
                    )
                  })}
                </ol>
              </nav>
            </PageContainer>
          </div>
        )}
      </header>

      <main className="flex-1">
        <PageContainer
          className={[
            "py-8",
            !confirmation && selectedServices.length > 0
              ? "pb-24 lg:pb-8"
              : "",
          ]
            .filter(Boolean)
            .join(" ")}
        >
          {!trimmedIdentifier ? (
            <Alert
              variant="info"
              title="Booking link incomplete"
              description="Please check your booking URL. It should include a business slug or ID (for example, /book/your-business-slug)."
            />
          ) : loading ? (
            <LoadingState
              variant="skeleton"
              title="Loading online booking catalog..."
              size="md"
              lines={5}
            />
          ) : loadError ? (
            <Alert
              variant="error"
              title="Unable to load booking page"
              description={loadError}
              actionLabel="Retry"
              onAction={() => setReloadNonce((n) => n + 1)}
            />
          ) : business && !business.publicBookingEnabled ? (
            <Alert
              variant="info"
              title="Online booking is currently unavailable"
              description={`${business.name} is not accepting online bookings right now. Please contact the business directly.`}
            />
          ) : !validBusinessId ? (
            <Alert
              variant="error"
              title="Unable to load booking page"
              description="This booking page could not be found or is currently inactive."
              actionLabel="Retry"
              onAction={() => setReloadNonce((n) => n + 1)}
            />
          ) : confirmation && steps ? (
            <div className="mx-auto max-w-3xl">
              <steps.BookingConfirmationStep
                businessId={validBusinessId}
                confirmation={confirmation}
                onBookAnother={handleBookAnother}
              />
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
              {/* Left Column: Active Animated Wizard Step */}
              <div className="min-w-0">
                <Card
                  variant="outlined"
                  padding="lg"
                  className="shadow-[var(--shadow-card)]"
                >
                  <AnimatedStep stepKey={step} direction={stepDirection}>
                    {step === 1 && (
                      <ServiceSelectionStep
                        services={services}
                        selectedServices={selectedServices}
                        onToggleService={handleToggleService}
                        onMoveService={handleMoveService}
                        onRemoveService={handleRemoveService}
                        onContinue={() => {
                          if (!steps) void loadBookingSteps()
                          goToStep(2)
                        }}
                      />
                    )}

                    {step === 2 && !steps && (
                      stepLoadFailures > 0 && !isLoadingSteps ? (
                        <Alert
                          variant="error"
                          title="Unable to load booking steps"
                          description={
                            stepLoadFailures > 1
                              ? "Retry keeps your selections. Reloading gets the latest page and clears your selections."
                              : "Check your connection and try again. Your selections are saved on this page."
                          }
                        >
                          <div className="flex flex-wrap gap-2 pt-2">
                            <Button size="sm" variant="outline" onClick={loadBookingSteps}>
                              Retry
                            </Button>
                            {stepLoadFailures > 1 && (
                              <Button
                                size="sm"
                                variant="outline"
                                onClick={() => window.location.reload()}
                              >
                                Reload page
                              </Button>
                            )}
                          </div>
                        </Alert>
                      ) : (
                        <LoadingState message="Loading booking steps" />
                      )
                    )}

                    {step === 2 && steps && (
                      <steps.StaffSelectionStep
                        businessId={validBusinessId}
                        selectedServices={selectedServices}
                        onSelectStaff={handleSelectStaff}
                        onBack={() => goToStep(1)}
                        onContinue={() => goToStep(3)}
                      />
                    )}

                    {step === 3 && steps && (
                      <steps.SlotSelectionStep
                        businessId={validBusinessId}
                        selectedServices={selectedServices}
                        selectedDate={selectedDate}
                        selectedSlot={selectedSlot}
                        externalRefreshNonce={slotRefreshNonce}
                        conflictNotice={slotConflictNotice}
                        onDismissConflictNotice={() =>
                          setSlotConflictNotice(null)
                        }
                        onChangeDate={handleChangeDate}
                        onSelectSlot={handleSelectSlot}
                        onBack={() => goToStep(2)}
                        onContinue={() => goToStep(4)}
                      />
                    )}

                    {step === 4 && steps && selectedSlot && (
                      <steps.GuestCheckoutStep
                        selectedSlot={selectedSlot}
                        selectedServicesCount={selectedServices.length}
                        totalDurationMinutes={totalDurationMinutes}
                        guestDetails={guestDetails}
                        fieldErrors={fieldErrors}
                        submitError={submitError}
                        isSubmitting={isSubmitting}
                        onChangeField={handleChangeGuestField}
                        onBack={() => goToStep(3)}
                        onSubmit={handleContinueToReview}
                      />
                    )}

                    {step === 5 && steps && selectedSlot && (
                      <steps.BookingReviewStep
                        selectedServices={selectedServices}
                        selectedSlot={selectedSlot}
                        guestDetails={guestDetails}
                        totalDurationMinutes={totalDurationMinutes}
                        totalAmount={totalAmount}
                        currency={summaryCurrency}
                        submitError={submitError}
                        isSubmitting={isSubmitting}
                        onEditServices={() => goToStep(1)}
                        onEditStaff={() => goToStep(2)}
                        onEditSlot={() => goToStep(3)}
                        onEditDetails={() => goToStep(4)}
                        onBack={() => goToStep(4)}
                        onConfirm={() => {
                          void handleConfirmBooking()
                        }}
                      />
                    )}
                  </AnimatedStep>
                </Card>
              </div>

              {/* Right Column: Sticky Live Booking Summary */}
              <aside className="hidden lg:block lg:sticky lg:top-36 lg:self-start">
                <BookingSummary
                  services={summaryServices}
                  date={
                    selectedSlot ? formatDateOnly(selectedSlot.date) : undefined
                  }
                  startTime={
                    selectedSlot
                      ? formatTimestampTime(selectedSlot.slot.startsAtUtc, {
                          timeZone: selectedSlot.businessTimeZoneId,
                        })
                      : undefined
                  }
                  endTime={
                    selectedSlot
                      ? formatTimestampTime(selectedSlot.slot.endsAtUtc, {
                          timeZone: selectedSlot.businessTimeZoneId,
                        })
                      : undefined
                  }
                  customerName={guestDetails.fullName.trim() || undefined}
                  currency={summaryCurrency}
                  subtotal={
                    selectedServices.length > 0 ? totalAmount : undefined
                  }
                  totalAmount={
                    selectedServices.length > 0 ? totalAmount : undefined
                  }
                  notes={guestDetails.customerNotes.trim() || undefined}
                  compact
                  liveSummaryBadge
                  onEditServices={
                    !isSubmitting && selectedServices.length > 0 && step > 1
                      ? () => goToStep(1)
                      : undefined
                  }
                  onEditSlot={
                    !isSubmitting && selectedSlot && step > 3
                      ? () => goToStep(3)
                      : undefined
                  }
                  onConfirm={
                    step === 5 && selectedSlot
                      ? () => {
                          void handleConfirmBooking()
                        }
                      : undefined
                  }
                  isConfirming={isSubmitting}
                />
              </aside>
            </div>
          )}
        </PageContainer>
      </main>

      {/* Mobile Sticky Bottom Summary Bar */}
      {!confirmation && isBookingAvailable && !loading && !loadError && selectedServices.length > 0 && (
        <div className="fixed inset-x-0 bottom-0 z-30 border-t border-outline-variant/80 bg-surface/95 px-4 py-3 backdrop-blur-md lg:hidden">
          <div className="mx-auto flex max-w-7xl items-center justify-between gap-3">
            <div className="min-w-0">
              <p className="truncate text-xs font-medium text-on-surface-variant">
                {selectedServices.length}{" "}
                {selectedServices.length === 1 ? "service" : "services"} •{" "}
                {formatDurationLabel(totalDurationMinutes)}
              </p>
              <p className="text-base font-bold text-primary tabular-nums">
                {formatMoney({ amount: totalAmount, currency: summaryCurrency })}
              </p>
            </div>

            {step === 5 && selectedSlot && (
              <button
                type="button"
                disabled={isSubmitting}
                onClick={() => {
                  void handleConfirmBooking()
                }}
                className="shrink-0 rounded-control bg-primary px-4 py-2 text-sm font-semibold text-white transition-all hover:bg-primary-container active:scale-[0.98] disabled:opacity-50"
              >
                {isSubmitting ? "Confirming..." : "Confirm Booking"}
              </button>
            )}
          </div>
        </div>
      )}

      {/* Minimal Footer */}
      <footer className="border-t border-outline-variant/60 bg-surface">
        <PageContainer className="flex flex-wrap items-center justify-between gap-2 py-4 text-xs text-on-surface-variant">
          <p className="font-semibold text-primary">Olgax Book</p>
          <p>Powered by Olgax Book</p>
        </PageContainer>
      </footer>

      {/* 409 Conflict Modal (B06a) */}
      {steps && (
        <steps.BookingConflictModal
          isOpen={Boolean(conflictModalMessage)}
          conflictMessage={conflictModalMessage}
          selectedSlot={selectedSlot}
          selectedServices={selectedServices}
          guestDetails={guestDetails}
          totalAmount={totalAmount}
          currency={summaryCurrency}
          onRefreshSlots={handleResolveConflictToSlots}
          onChooseAnotherTime={handleResolveConflictToSlots}
        />
      )}
    </div>
  )
}

export default PublicBookingPage

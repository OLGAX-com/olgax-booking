import { useCallback, useEffect, useMemo, useState } from "react"
import { useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import BookingSummary, {
  type BookingSummaryService,
} from "../../components/ui/BookingSummary"
import Card from "../../components/ui/Card"
import LoadingState from "../../components/ui/LoadingState"
import { isApiError } from "../../lib/apiClient"
import {
  DEFAULT_CURRENCY,
  formatDateOnly,
  formatTimestampTime,
} from "../../lib/format"
import BookingConfirmationStep from "./BookingConfirmationStep"
import GuestCheckoutStep, {
  type GuestDetailsFormValues,
  type GuestFieldErrors,
  type GuestFieldName,
} from "./GuestCheckoutStep"
import ServiceSelectionStep from "./ServiceSelectionStep"
import SlotSelectionStep from "./SlotSelectionStep"
import StaffSelectionStep from "./StaffSelectionStep"
import {
  getLocalDateIso,
  type BookingWizardStep,
  type SelectedBookingService,
  type SelectedBookingSlot,
} from "./bookingWizardTypes"
import {
  createPublicAppointment,
  getPublicServices,
  isUuid,
  type PublicAppointmentConfirmationResponse,
  type PublicServiceItem,
} from "./publicBookingApi"

const WIZARD_STEPS: readonly { step: BookingWizardStep; label: string }[] = [
  { step: 1, label: "Services" },
  { step: 2, label: "Staff" },
  { step: 3, label: "Date & Time" },
  { step: 4, label: "Details" },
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
 * Public Guest Booking Wizard (`/book/:businessId`) implementing Steps 1–2 (`OLGAXBOOK-29` / `M2-F01`),
 * with clean mount points prepared for Step 3 (`OLGAXBOOK-33`) and Step 4 (`OLGAXBOOK-36`).
 */
function PublicBookingPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const validBusinessId = isUuid(businessId) ? businessId.trim() : null

  const [services, setServices] = useState<PublicServiceItem[]>([])
  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [loadError, setLoadError] = useState<string | null>(null)
  const [reloadNonce, setReloadNonce] = useState(0)

  const [step, setStep] = useState<BookingWizardStep>(1)
  const [selectedServices, setSelectedServices] = useState<
    SelectedBookingService[]
  >([])
  const [selectedDate, setSelectedDate] = useState(() => getLocalDateIso(0))
  const [selectedSlot, setSelectedSlot] = useState<SelectedBookingSlot | null>(
    null
  )
  const [guestDetails, setGuestDetails] =
    useState<GuestDetailsFormValues>(EMPTY_GUEST_DETAILS)
  const [fieldErrors, setFieldErrors] = useState<GuestFieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [slotConflictNotice, setSlotConflictNotice] = useState<string | null>(
    null
  )
  const [slotRefreshNonce, setSlotRefreshNonce] = useState(0)
  const [confirmation, setConfirmation] =
    useState<PublicAppointmentConfirmationResponse | null>(null)

  const requestKey = validBusinessId
    ? `${validBusinessId}:${reloadNonce}`
    : null

  useEffect(() => {
    if (!requestKey || !validBusinessId) {
      return
    }

    const controller = new AbortController()

    getPublicServices(validBusinessId, controller.signal)
      .then((catalog) => {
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
  }, [requestKey, validBusinessId])

  const loading = Boolean(requestKey) && loadedKey !== requestKey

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
      setGuestDetails((current) => ({ ...current, [field]: value }))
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

  const handleConfirmBooking = useCallback(async () => {
    if (
      isSubmitting ||
      !validBusinessId ||
      !selectedSlot ||
      selectedServices.length === 0
    ) {
      return
    }

    const errors: GuestFieldErrors = {}
    const trimmedName = guestDetails.fullName.trim()
    const trimmedEmail = guestDetails.email.trim()
    const trimmedPhone = guestDetails.phone.trim()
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

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      return
    }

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
    } catch (error: unknown) {
      if (isApiError(error)) {
        if (error.status === 409) {
          if (error.code === "PUBLIC_BOOKING_DISABLED") {
            setSubmitError(
              error.detail ||
                "Online booking is currently disabled for this business."
            )
          } else {
            setSelectedSlot(null)
            setSlotConflictNotice(
              error.detail ||
                "That time slot was just booked by someone else. We've refreshed available times — please select another slot."
            )
            setSlotRefreshNonce((n) => n + 1)
            setStep(3)
          }
        } else if (error.status === 400) {
          const mapped = mapValidationErrors(error.validationErrors)
          if (Object.keys(mapped).length > 0) {
            setFieldErrors(mapped)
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
  }, [guestDetails, isSubmitting, selectedServices, selectedSlot, validBusinessId])

  const handleBookAnother = useCallback(() => {
    setConfirmation(null)
    setSelectedServices([])
    setSelectedSlot(null)
    setSelectedDate(getLocalDateIso(0))
    setGuestDetails(EMPTY_GUEST_DETAILS)
    setFieldErrors({})
    setSubmitError(null)
    setSlotConflictNotice(null)
    setStep(1)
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
    DEFAULT_CURRENCY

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
    <div className="min-h-screen bg-surface-container-low/40">
      {/* Public Brand Header */}
      <header className="border-b border-outline-variant/60 bg-surface">
        <PageContainer className="flex flex-wrap items-center justify-between gap-3 py-4">
          <div className="space-y-0.5">
            <p className="text-xs font-semibold uppercase tracking-wider text-primary">
              Olgax Book
            </p>
            <h1 className="text-xl font-semibold tracking-tight text-on-surface">
              Book an Appointment
            </h1>
          </div>

          {/* 4-Step Progress Indicator */}
          <nav aria-label="Booking progress">
            <ol className="flex flex-wrap items-center gap-2">
              {WIZARD_STEPS.map((item) => {
                const isActive = !confirmation && step === item.step
                const isCompleted = Boolean(confirmation) || step > item.step
                return (
                  <li key={item.step} className="flex items-center gap-1.5">
                    <Badge
                      variant={
                        isActive
                          ? "info"
                          : isCompleted
                            ? "success"
                            : "default"
                      }
                      size="sm"
                    >
                      {item.step}. {item.label}
                    </Badge>
                  </li>
                )
              })}
            </ol>
          </nav>
        </PageContainer>
      </header>

      <PageContainer className="py-8">
        {!validBusinessId ? (
          <Alert
            variant="info"
            title="Business ID required in booking link"
            description="Public booking currently resolves workspaces by business ID (/book/{businessId}). Slug-based links will be enabled once public slug lookup (M1-F04 / by-slug) is added."
          />
        ) : loading ? (
          <LoadingState
            variant="skeleton"
            title="Loading online booking catalog..."
            size="md"
          />
        ) : loadError ? (
          <Alert
            variant="error"
            title="Unable to load booking page"
            description={loadError}
            actionLabel="Retry"
            onAction={() => setReloadNonce((n) => n + 1)}
          />
        ) : confirmation ? (
          <div className="mx-auto max-w-3xl">
            <BookingConfirmationStep
              confirmation={confirmation}
              onBookAnother={handleBookAnother}
            />
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_360px]">
            {/* Left Column: Active Wizard Step */}
            <main>
              <Card variant="outlined" padding="lg">
                {step === 1 && (
                  <ServiceSelectionStep
                    services={services}
                    selectedServices={selectedServices}
                    onToggleService={handleToggleService}
                    onMoveService={handleMoveService}
                    onRemoveService={handleRemoveService}
                    onContinue={() => setStep(2)}
                  />
                )}

                {step === 2 && (
                  <StaffSelectionStep
                    businessId={validBusinessId}
                    selectedServices={selectedServices}
                    onSelectStaff={handleSelectStaff}
                    onBack={() => setStep(1)}
                    onContinue={() => setStep(3)}
                  />
                )}

                {step === 3 && (
                  <SlotSelectionStep
                    businessId={validBusinessId}
                    selectedServices={selectedServices}
                    selectedDate={selectedDate}
                    selectedSlot={selectedSlot}
                    externalRefreshNonce={slotRefreshNonce}
                    conflictNotice={slotConflictNotice}
                    onDismissConflictNotice={() => setSlotConflictNotice(null)}
                    onChangeDate={handleChangeDate}
                    onSelectSlot={handleSelectSlot}
                    onBack={() => setStep(2)}
                    onContinue={() => setStep(4)}
                  />
                )}

                {step === 4 && selectedSlot && (
                  <GuestCheckoutStep
                    selectedSlot={selectedSlot}
                    selectedServicesCount={selectedServices.length}
                    totalDurationMinutes={totalDurationMinutes}
                    guestDetails={guestDetails}
                    fieldErrors={fieldErrors}
                    submitError={submitError}
                    isSubmitting={isSubmitting}
                    onChangeField={handleChangeGuestField}
                    onBack={() => setStep(3)}
                    onSubmit={handleConfirmBooking}
                  />
                )}
              </Card>
            </main>

            {/* Right Column: Live Booking Summary */}
            <aside className="lg:sticky lg:top-6 lg:self-start">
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
                subtotal={selectedServices.length > 0 ? totalAmount : undefined}
                totalAmount={
                  selectedServices.length > 0 ? totalAmount : undefined
                }
                notes={guestDetails.customerNotes.trim() || undefined}
                compact
                onEdit={
                  !isSubmitting && selectedServices.length > 0 && step > 1
                    ? () => setStep(1)
                    : undefined
                }
                onConfirm={
                  step === 4 && selectedSlot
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
    </div>
  )
}

export default PublicBookingPage

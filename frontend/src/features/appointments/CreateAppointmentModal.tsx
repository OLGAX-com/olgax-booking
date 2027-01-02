import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import BookingSummary, {
  type BookingSummaryService,
} from "../../components/ui/BookingSummary"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Modal from "../../components/ui/Modal"
import Select from "../../components/ui/Select"
import Textarea from "../../components/ui/Textarea"
import AppointmentSlotGroups from "./components/AppointmentSlotGroups"
import { isApiError } from "../../lib/apiClient"
import {
  formatMoney,
  formatTimestampDate,
  formatTimestampTime,
} from "../../lib/format"
import type {
  AvailabilityResponse,
  AvailabilitySlotDto,
} from "../booking/publicBookingApi"
import { listServices, type ServiceItem } from "../services/servicesApi"
import { listStaff, type StaffMemberItem } from "../staff/staffApi"
import {
  createInternalAppointment,
  listBusinessCustomers,
  queryInternalAvailability,
  type BusinessCustomerListItem,
  type InternalBookingConfirmation,
} from "./appointmentsApi"

export interface CreateAppointmentModalProps {
  isOpen: boolean
  businessId: string
  canBrowseCustomers: boolean
  initialCustomer?: BusinessCustomerListItem
  onClose: () => void
  onCreated: (confirmation: InternalBookingConfirmation) => void
}

interface SelectedServiceLine {
  lineId: string
  serviceId: string
  staffMemberId: string
}

type CustomerMode = "existing" | "new"

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const MAX_NOTES_LENGTH = 1000

function getTodayIsoDate(): string {
  const now = new Date()
  const year = now.getFullYear()
  const month = String(now.getMonth() + 1).padStart(2, "0")
  const day = String(now.getDate()).padStart(2, "0")
  return `${year}-${month}-${day}`
}

/**
 * Staff internal / walk-in booking modal (`M2-F04` / `OLGAXBOOK-37`).
 * Reuses `Modal`, `Select`, `Input`, `Textarea`, `TimeSlot`, and `BookingSummary`.
 */
function CreateAppointmentModal({
  isOpen,
  businessId,
  canBrowseCustomers,
  initialCustomer,
  onClose,
  onCreated,
}: CreateAppointmentModalProps) {
  const nextLineIdRef = useRef(1)

  const [services, setServices] = useState<ServiceItem[]>([])
  const [staffMembers, setStaffMembers] = useState<StaffMemberItem[]>([])
  const [catalogLoadedKey, setCatalogLoadedKey] = useState<string | null>(null)
  const [catalogError, setCatalogError] = useState<string | null>(null)

  const [servicePickerId, setServicePickerId] = useState("")
  const [selectedLines, setSelectedLines] = useState<SelectedServiceLine[]>([])
  const [selectedDate, setSelectedDate] = useState<string>(getTodayIsoDate)

  const [availability, setAvailability] = useState<AvailabilityResponse | null>(
    null
  )
  const [availabilityLoadedKey, setAvailabilityLoadedKey] = useState<
    string | null
  >(null)
  const [availabilityError, setAvailabilityError] = useState<string | null>(null)
  const [availabilityReloadNonce, setAvailabilityReloadNonce] = useState(0)
  const [selectedSlotStartUtc, setSelectedSlotStartUtc] = useState("")

  const [customerMode, setCustomerMode] = useState<CustomerMode>(
    canBrowseCustomers ? "existing" : "new"
  )
  const [customerSearchInput, setCustomerSearchInput] = useState("")
  const [debouncedCustomerSearch, setDebouncedCustomerSearch] = useState("")
  const [customers, setCustomers] = useState<BusinessCustomerListItem[]>([])
  const [customersLoadedKey, setCustomersLoadedKey] = useState<string | null>(
    null
  )
  const [customersError, setCustomersError] = useState<string | null>(null)
  const [selectedCustomerId, setSelectedCustomerId] = useState(canBrowseCustomers ? initialCustomer?.id ?? "" : "")

  const [newFullName, setNewFullName] = useState("")
  const [newEmail, setNewEmail] = useState("")
  const [newPhone, setNewPhone] = useState("")
  const [customerNotes, setCustomerNotes] = useState("")

  const [formErrors, setFormErrors] = useState<Record<string, string>>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)

  const effectiveCustomerMode: CustomerMode = canBrowseCustomers
    ? customerMode
    : "new"

  const resetForm = useCallback(() => {
    setServicePickerId("")
    setSelectedLines([])
    setSelectedDate(getTodayIsoDate())
    setAvailability(null)
    setAvailabilityLoadedKey(null)
    setAvailabilityError(null)
    setSelectedSlotStartUtc("")
    setCustomerMode(canBrowseCustomers ? "existing" : "new")
    setCustomerSearchInput("")
    setDebouncedCustomerSearch("")
    setSelectedCustomerId("")
    setNewFullName("")
    setNewEmail("")
    setNewPhone("")
    setCustomerNotes("")
    setFormErrors({})
    setSubmitError(null)
    setIsSubmitting(false)
  }, [canBrowseCustomers])

  const handleClose = useCallback(() => {
    if (isSubmitting) {
      return
    }
    resetForm()
    onClose()
  }, [isSubmitting, onClose, resetForm])

  // Load active services and active staff when the modal opens.
  const catalogRequestKey = isOpen && businessId ? businessId : null

  useEffect(() => {
    if (!catalogRequestKey || !businessId) {
      return
    }

    const controller = new AbortController()

    Promise.all([
      listServices(
        businessId,
        {
          isActive: true,
          page: 1,
          pageSize: 100,
          sortBy: "name",
          sortDirection: "asc",
        },
        controller.signal
      ),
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
      ),
    ])
      .then(([servicesRes, staffRes]) => {
        if (controller.signal.aborted) {
          return
        }
        setServices(servicesRes.items)
        setStaffMembers(staffRes.items)
        setCatalogError(null)
        setCatalogLoadedKey(catalogRequestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        setCatalogError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to load active services and staff."
        )
        setCatalogLoadedKey(catalogRequestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, catalogRequestKey])

  const isLoadingCatalog =
    Boolean(catalogRequestKey) && catalogLoadedKey !== catalogRequestKey

  // Debounce customer picker search for Owner/Admin.
  useEffect(() => {
    if (!isOpen || !canBrowseCustomers || effectiveCustomerMode !== "existing") {
      return
    }

    const timer = window.setTimeout(() => {
      setDebouncedCustomerSearch(customerSearchInput.trim())
    }, 250)

    return () => {
      window.clearTimeout(timer)
    }
  }, [canBrowseCustomers, customerSearchInput, effectiveCustomerMode, isOpen])

  const customersRequestKey =
    isOpen &&
    businessId &&
    canBrowseCustomers &&
    effectiveCustomerMode === "existing"
      ? `${businessId}:${debouncedCustomerSearch}`
      : null

  useEffect(() => {
    if (!customersRequestKey || !businessId) {
      return
    }

    const controller = new AbortController()

    listBusinessCustomers(
      businessId,
      {
        page: 1,
        pageSize: 100,
        search: debouncedCustomerSearch || undefined,
      },
      controller.signal
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }
        // Keep the originating profile selectable even when it is beyond the first 100 results.
        const includeOrigin = initialCustomer && !debouncedCustomerSearch &&
          !response.items.some(item => item.id === initialCustomer.id)
        setCustomers(includeOrigin ? [initialCustomer, ...response.items] : response.items)
        setCustomersError(null)
        setCustomersLoadedKey(customersRequestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        setCustomersError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to load customers."
        )
        setCustomersLoadedKey(customersRequestKey)
      })

    return () => {
      controller.abort()
    }
  }, [businessId, customersRequestKey, debouncedCustomerSearch, initialCustomer])

  const isLoadingCustomers =
    Boolean(customersRequestKey) && customersLoadedKey !== customersRequestKey

  // Query authenticated internal availability whenever services, staff preferences, or date change.
  const linesSignature = useMemo(
    () =>
      selectedLines
        .map((line) => `${line.serviceId}:${line.staffMemberId || "any"}`)
        .join("|"),
    [selectedLines]
  )

  const availabilityRequestKey =
    isOpen && businessId && selectedLines.length > 0 && selectedDate
      ? `${businessId}:${selectedDate}:${linesSignature}:${availabilityReloadNonce}`
      : null

  useEffect(() => {
    if (!availabilityRequestKey || !businessId || !selectedDate) {
      return
    }

    const controller = new AbortController()

    queryInternalAvailability(
      businessId,
      {
        date: selectedDate,
        services: selectedLines.map((line) => ({
          serviceId: line.serviceId,
          staffMemberId: line.staffMemberId || null,
        })),
      },
      controller.signal
    )
      .then((response) => {
        if (controller.signal.aborted) {
          return
        }
        setAvailability(response)
        setAvailabilityError(null)
        setAvailabilityLoadedKey(availabilityRequestKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }
        setAvailability(null)
        setAvailabilityError(
          isApiError(error)
            ? error.detail || error.message
            : "Unable to load available time slots."
        )
        setAvailabilityLoadedKey(availabilityRequestKey)
      })

    return () => {
      controller.abort()
    }
  }, [availabilityRequestKey, businessId, selectedDate, selectedLines])

  const isLoadingAvailability =
    Boolean(availabilityRequestKey) &&
    availabilityLoadedKey !== availabilityRequestKey

  const visibleSlots = useMemo<AvailabilitySlotDto[]>(() => {
    if (
      !availabilityRequestKey ||
      availabilityLoadedKey !== availabilityRequestKey ||
      !availability
    ) {
      return []
    }
    return availability.slots
  }, [availability, availabilityLoadedKey, availabilityRequestKey])

  const selectedSlot = useMemo(
    () =>
      visibleSlots.find((slot) => slot.startsAtUtc === selectedSlotStartUtc) ??
      null,
    [selectedSlotStartUtc, visibleSlots]
  )

  const serviceById = useMemo(
    () => new Map(services.map((service) => [service.id, service])),
    [services]
  )

  const staffById = useMemo(
    () => new Map(staffMembers.map((member) => [member.id, member])),
    [staffMembers]
  )

  const selectedCustomer = useMemo(
    () =>
      customers.find((customer) => customer.id === selectedCustomerId) ?? null,
    [customers, selectedCustomerId]
  )

  const servicePickerOptions = useMemo(
    () =>
      services.map((service) => ({
        label: `${service.name} (${service.durationMinutes} min · ${formatMoney(service.price)})`,
        value: service.id,
      })),
    [services]
  )

  const staffSelectOptions = useMemo(
    () =>
      staffMembers.map((member) => ({
        label: member.jobTitle
          ? `${member.fullName} — ${member.jobTitle}`
          : member.fullName,
        value: member.id,
      })),
    [staffMembers]
  )

  const customerSelectOptions = useMemo(
    () =>
      customers.map((customer) => {
        const contact = customer.email ?? customer.phone ?? "Walk-in (no email)"
        return {
          label: `${customer.fullName} (${contact})`,
          value: customer.id,
        }
      }),
    [customers]
  )

  const handleAddService = () => {
    if (!servicePickerId) {
      return
    }
    const lineId = `line-${nextLineIdRef.current++}`
    setSelectedLines((current) => [
      ...current,
      { lineId, serviceId: servicePickerId, staffMemberId: "" },
    ])
    setServicePickerId("")
    setSelectedSlotStartUtc("")
    setFormErrors((current) => ({ ...current, services: "", slot: "" }))
    setSubmitError(null)
  }

  const handleRemoveLine = (lineId: string) => {
    setSelectedLines((current) =>
      current.filter((line) => line.lineId !== lineId)
    )
    setSelectedSlotStartUtc("")
    setFormErrors((current) => ({ ...current, slot: "" }))
    setSubmitError(null)
  }

  const handleLineStaffChange = (lineId: string, staffMemberId: string) => {
    setSelectedLines((current) =>
      current.map((line) =>
        line.lineId === lineId ? { ...line, staffMemberId } : line
      )
    )
    setSelectedSlotStartUtc("")
    setFormErrors((current) => ({ ...current, slot: "" }))
    setSubmitError(null)
  }

  const summaryServices = useMemo<BookingSummaryService[]>(() => {
    const items: BookingSummaryService[] = []

    selectedLines.forEach((line, index) => {
      const service = serviceById.get(line.serviceId)
      if (!service) {
        return
      }

      const matchedSegment = selectedSlot?.serviceSegments.find(
        (segment) => segment.sequenceOrder === index + 1
      )
      const resolvedStaffId =
        matchedSegment?.availableStaffMemberId || line.staffMemberId
      const staffName = resolvedStaffId
        ? (staffById.get(resolvedStaffId)?.fullName ?? "Assigned staff")
        : "Any available"

      items.push({
        id: line.lineId,
        name: service.name,
        durationMinutes: service.durationMinutes,
        unitPrice: service.price.amount,
        staffName,
      })
    })

    return items
  }, [selectedLines, selectedSlot, serviceById, staffById])

  const summaryCurrency = useMemo(() => {
    for (const line of selectedLines) {
      const currency = serviceById.get(line.serviceId)?.price.currency
      if (currency) {
        return currency
      }
    }
    return undefined
  }, [selectedLines, serviceById])

  const summaryTotal = useMemo(
    () => summaryServices.reduce((sum, item) => sum + item.unitPrice, 0),
    [summaryServices]
  )

  const summaryCustomerName =
    effectiveCustomerMode === "existing"
      ? selectedCustomer?.fullName
      : newFullName.trim() || undefined

  const businessTimeZoneId = availability?.businessTimeZoneId

  const summaryDateLabel = selectedSlot
    ? formatTimestampDate(selectedSlot.startsAtUtc, {
        timeZone: businessTimeZoneId,
      })
    : undefined

  const summaryStartTime = selectedSlot
    ? formatTimestampTime(selectedSlot.startsAtUtc, {
        timeZone: businessTimeZoneId,
      })
    : undefined

  const summaryEndTime = selectedSlot
    ? formatTimestampTime(selectedSlot.endsAtUtc, {
        timeZone: businessTimeZoneId,
      })
    : undefined

  const validateBeforeSubmit = (): boolean => {
    const errors: Record<string, string> = {}

    if (selectedLines.length === 0) {
      errors.services = "Add at least one service."
    }

    if (!selectedDate) {
      errors.date = "Select an appointment date."
    }

    if (!selectedSlotStartUtc) {
      errors.slot = "Select an available time slot."
    }

    if (effectiveCustomerMode === "existing") {
      if (!selectedCustomerId) {
        errors.customerId = "Select an existing customer."
      }
    } else {
      const trimmedName = newFullName.trim()
      if (!trimmedName) {
        errors.fullName = "Customer full name is required."
      }

      const trimmedEmail = newEmail.trim()
      if (trimmedEmail && !EMAIL_PATTERN.test(trimmedEmail)) {
        errors.email = "Enter a valid email address or leave it blank."
      }
    }

    if (customerNotes.trim().length > MAX_NOTES_LENGTH) {
      errors.customerNotes = `Notes must not exceed ${MAX_NOTES_LENGTH} characters.`
    }

    setFormErrors(errors)
    return Object.keys(errors).length === 0
  }

  const handleSubmit = async () => {
    setSubmitError(null)
    if (!validateBeforeSubmit()) {
      return
    }

    setIsSubmitting(true)

    try {
      const trimmedNotes = customerNotes.trim()
      const confirmation = await createInternalAppointment(businessId, {
        startsAtUtc: selectedSlotStartUtc,
        services: selectedLines.map((line) => ({
          serviceId: line.serviceId,
          staffMemberId: line.staffMemberId || null,
        })),
        customerId:
          effectiveCustomerMode === "existing" ? selectedCustomerId : null,
        customer:
          effectiveCustomerMode === "new"
            ? {
                fullName: newFullName.trim(),
                email: newEmail.trim() || null,
                phone: newPhone.trim() || null,
              }
            : null,
        customerNotes: trimmedNotes || null,
      })

      resetForm()
      onCreated(confirmation)
    } catch (error: unknown) {
      if (isApiError(error) && error.status === 409) {
        setSubmitError(
          error.detail ||
            "That time slot is no longer available. Please select another time."
        )
        setSelectedSlotStartUtc("")
        setAvailabilityReloadNonce((n) => n + 1)
      } else if (isApiError(error)) {
        setSubmitError(
          error.detail ||
            error.message ||
            "Unable to create appointment. Please check your details."
        )
      } else {
        setSubmitError("Unable to create appointment. Please try again.")
      }
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <Modal
      isOpen={isOpen}
      onClose={handleClose}
      title="New Appointment"
      description="Create an internal staff, phone, or walk-in appointment. Customer email is optional."
      size="xl"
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
            disabled={isSubmitting || isLoadingCatalog}
            onClick={handleSubmit}
          >
            Create Appointment
          </Button>
        </>
      }
    >
      <div className="space-y-6">
        {submitError && (
          <Alert
            variant="error"
            title="Could not create appointment"
            description={submitError}
          />
        )}

        {catalogError && (
          <Alert
            variant="error"
            title="Could not load catalog"
            description={catalogError}
          />
        )}

        {isLoadingCatalog ? (
          <LoadingState
            variant="spinner"
            title="Loading services and staff..."
            size="md"
          />
        ) : (
          <div className="grid grid-cols-1 gap-6 lg:grid-cols-5">
            <div className="min-w-0 space-y-4 lg:col-span-3">
              {/* 1. Services & Staff Preferences */}
              <section className="space-y-4 rounded-card border border-slate-200 bg-surface p-4 shadow-xs">
                <div className="flex items-center justify-between gap-2">
                  <h3 className="flex items-center gap-2 text-sm font-semibold text-on-surface">
                    <span className="grid size-7 place-items-center rounded-control bg-primary-soft text-primary">1</span>
                    Services &amp; Staff
                  </h3>
                  {selectedLines.length > 0 && (
                    <Badge variant="default" size="sm">
                      {selectedLines.length}{" "}
                      {selectedLines.length === 1 ? "service" : "services"}
                    </Badge>
                  )}
                </div>

                <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
                  <div className="min-w-0 flex-1">
                    <Select
                      label="Add Service"
                      name="internalBookingServicePicker"
                      placeholder="Select a service to add..."
                      options={servicePickerOptions}
                      value={servicePickerId}
                      disabled={services.length === 0}
                      error={formErrors.services}
                      onChange={(event) => {
                        setServicePickerId(event.target.value)
                        setFormErrors((current) => ({
                          ...current,
                          services: "",
                        }))
                      }}
                    />
                  </div>
                  <Button
                    type="button"
                    variant="secondary"
                    disabled={!servicePickerId}
                    onClick={handleAddService}
                  >
                    Add
                  </Button>
                </div>

                {services.length === 0 && !catalogError && (
                  <p className="text-xs text-on-surface-variant">
                    No active services found. Add a service in the Services page
                    first.
                  </p>
                )}

                {selectedLines.length > 0 && (
                  <ul className="space-y-2.5">
                    {selectedLines.map((line, index) => {
                      const service = serviceById.get(line.serviceId)
                      if (!service) {
                        return null
                      }
                      return (
                        <li
                          key={line.lineId}
                          className="rounded-control border border-outline-variant bg-surface-container-low/40 p-3"
                        >
                          <div className="flex flex-wrap items-start justify-between gap-2">
                            <div className="min-w-0">
                              <p className="text-sm font-medium text-on-surface">
                                {index + 1}. {service.name}
                              </p>
                              <p className="text-xs text-on-surface-variant">
                                {service.durationMinutes} min ·{" "}
                                {formatMoney(service.price)}
                              </p>
                            </div>
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => handleRemoveLine(line.lineId)}
                            >
                              Remove
                            </Button>
                          </div>

                          <div className="mt-2.5">
                            <Select
                              label="Preferred Staff"
                              name={`staff-${line.lineId}`}
                              placeholder="Any available"
                              options={staffSelectOptions}
                              value={line.staffMemberId}
                              onChange={(event) =>
                                handleLineStaffChange(
                                  line.lineId,
                                  event.target.value
                                )
                              }
                            />
                          </div>
                        </li>
                      )
                    })}
                  </ul>
                )}
              </section>

              {/* 2. Date & Available Time Slots */}
              <section className="space-y-4 rounded-card border border-slate-200 bg-surface p-4 shadow-xs">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="flex items-center gap-2 text-sm font-semibold text-on-surface">
                    <span className="grid size-7 place-items-center rounded-control bg-primary-soft text-primary">2</span>
                    Date &amp; Time Slot
                  </h3>
                  {businessTimeZoneId && (
                    <span className="text-xs text-on-surface-variant">
                      {businessTimeZoneId}
                    </span>
                  )}
                </div>

                <Input
                  label="Appointment Date"
                  name="internalBookingDate"
                  type="date"
                  value={selectedDate}
                  error={formErrors.date}
                  onChange={(event) => {
                    setSelectedDate(event.target.value)
                    setSelectedSlotStartUtc("")
                    setFormErrors((current) => ({
                      ...current,
                      date: "",
                      slot: "",
                    }))
                    setSubmitError(null)
                  }}
                />

                {selectedLines.length === 0 ? (
                  <p className="text-xs text-on-surface-variant">
                    Add at least one service above to view available time slots.
                  </p>
                ) : isLoadingAvailability ? (
                  <LoadingState
                    variant="spinner"
                    title="Checking available times..."
                    size="sm"
                  />
                ) : availabilityError ? (
                  <Alert
                    variant="error"
                    title="Availability error"
                    description={availabilityError}
                    actionLabel="Retry"
                    onAction={() => setAvailabilityReloadNonce((n) => n + 1)}
                  />
                ) : visibleSlots.length === 0 ? (
                  <p className="rounded-control border border-dashed border-outline-variant bg-surface-container-low/40 px-3 py-4 text-center text-xs text-on-surface-variant">
                    No available time slots for this date and selection. Try a
                    different date or choose &quot;Any available&quot;.
                  </p>
                ) : (
                  <AppointmentSlotGroups
                    slots={visibleSlots}
                    timeZone={businessTimeZoneId}
                    selected={selectedSlotStartUtc}
                    disabled={isSubmitting}
                    onSelect={slot => {
                      setSelectedSlotStartUtc(slot.startsAtUtc)
                      setFormErrors(current => ({ ...current, slot: "" }))
                      setSubmitError(null)
                    }}
                  />
                )}

                {formErrors.slot && (
                  <p className="text-xs text-error">{formErrors.slot}</p>
                )}
              </section>

              {/* 3. Customer Details & Notes */}
              <section className="space-y-4 rounded-card border border-slate-200 bg-surface p-4 shadow-xs">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="flex items-center gap-2 text-sm font-semibold text-on-surface">
                    <span className="grid size-7 place-items-center rounded-control bg-primary-soft text-primary">3</span>
                    Customer Details
                  </h3>

                  {canBrowseCustomers && (
                    <div
                      className="inline-flex rounded-control border border-outline-variant bg-surface p-0.5"
                      role="group"
                      aria-label="Customer selection mode"
                    >
                      <Button
                        type="button"
                        variant={
                          effectiveCustomerMode === "existing"
                            ? "primary"
                            : "outline"
                        }
                        size="sm"
                        className="border-0"
                        onClick={() => {
                          setCustomerMode("existing")
                          setFormErrors((current) => ({
                            ...current,
                            fullName: "",
                            email: "",
                            customerId: "",
                          }))
                        }}
                      >
                        Existing
                      </Button>
                      <Button
                        type="button"
                        variant={
                          effectiveCustomerMode === "new"
                            ? "primary"
                            : "outline"
                        }
                        size="sm"
                        className="border-0"
                        onClick={() => {
                          setCustomerMode("new")
                          setFormErrors((current) => ({
                            ...current,
                            fullName: "",
                            email: "",
                            customerId: "",
                          }))
                        }}
                      >
                        New / Walk-in
                      </Button>
                    </div>
                  )}
                </div>

                {effectiveCustomerMode === "existing" ? (
                  <div className="space-y-3">
                    <Input
                      label="Search Customers"
                      name="internalBookingCustomerSearch"
                      type="search"
                      placeholder="Filter by name, email, or phone..."
                      value={customerSearchInput}
                      onChange={(event) =>
                        setCustomerSearchInput(event.target.value)
                      }
                    />

                    {customersError && (
                      <Alert
                        variant="error"
                        title="Could not load customers"
                        description={customersError}
                      />
                    )}

                    <Select
                      label="Customer"
                      name="internalBookingCustomerId"
                      placeholder="Select an existing customer..."
                      options={customerSelectOptions}
                      value={selectedCustomerId}
                      disabled={isLoadingCustomers}
                      error={formErrors.customerId}
                      helperText={
                        isLoadingCustomers
                          ? "Loading customers..."
                          : customers.length === 0
                            ? "No matching customers found. Switch to New / Walk-in to create one."
                            : undefined
                      }
                      onChange={(event) => {
                        setSelectedCustomerId(event.target.value)
                        setFormErrors((current) => ({
                          ...current,
                          customerId: "",
                        }))
                      }}
                    />
                  </div>
                ) : (
                  <div className="space-y-3">
                    {!canBrowseCustomers && (
                      <p className="text-xs text-on-surface-variant">
                        Enter the customer&apos;s details below. Email is
                        optional for walk-in bookings; matching emails reuse the
                        existing customer record automatically.
                      </p>
                    )}

                    <Input
                      label="Full Name"
                      name="internalBookingCustomerName"
                      required
                      placeholder="Walk-in guest name"
                      value={newFullName}
                      error={formErrors.fullName}
                      onChange={(event) => {
                        setNewFullName(event.target.value)
                        setFormErrors((current) => ({
                          ...current,
                          fullName: "",
                        }))
                      }}
                    />

                    <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                      <Input
                        label="Email (optional)"
                        name="internalBookingCustomerEmail"
                        type="email"
                        placeholder="guest@example.com"
                        value={newEmail}
                        error={formErrors.email}
                        onChange={(event) => {
                          setNewEmail(event.target.value)
                          setFormErrors((current) => ({
                            ...current,
                            email: "",
                          }))
                        }}
                      />

                      <Input
                        label="Phone (optional)"
                        name="internalBookingCustomerPhone"
                        type="tel"
                        placeholder="+94771234567"
                        value={newPhone}
                        onChange={(event) => setNewPhone(event.target.value)}
                      />
                    </div>
                  </div>
                )}

                <Textarea
                  label="Customer Notes (optional)"
                  name="internalBookingNotes"
                  rows={3}
                  maxLength={MAX_NOTES_LENGTH}
                  placeholder="Special requests or internal booking notes..."
                  value={customerNotes}
                  error={formErrors.customerNotes}
                  helperText={`${customerNotes.length}/${MAX_NOTES_LENGTH}`}
                  onChange={(event) => {
                    setCustomerNotes(event.target.value)
                    setFormErrors((current) => ({
                      ...current,
                      customerNotes: "",
                    }))
                  }}
                />
              </section>
            </div>

            {/* 4. Live Booking Summary */}
            <aside className="lg:col-span-2">
              <div className="lg:sticky lg:top-0">
                <BookingSummary
                  services={summaryServices}
                  date={summaryDateLabel}
                  startTime={summaryStartTime}
                  endTime={summaryEndTime}
                  customerName={summaryCustomerName}
                  currency={summaryCurrency}
                  totalAmount={summaryTotal}
                  notes={customerNotes.trim() || undefined}
                  compact
                />
              </div>
            </aside>
          </div>
        )}
      </div>
    </Modal>
  )
}

export default CreateAppointmentModal

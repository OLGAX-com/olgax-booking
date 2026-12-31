import { formatMoney } from "../../lib/format"
import { useState, type FormEvent } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import Modal from "../../components/ui/Modal"
import Textarea from "../../components/ui/Textarea"
import { isApiError } from "../../lib/apiClient"
import type { SaveServicePayload, ServiceItem } from "./servicesApi"

export interface ServiceFormModalProps {
  isOpen: boolean
  service: ServiceItem | null
  currency: string
  onClose: () => void
  onSubmit: (payload: SaveServicePayload) => Promise<void>
}

interface FieldErrors {
  name?: string
  description?: string
  durationMinutes?: string
  price?: string
}

const MAX_NAME_LENGTH = 200
const MAX_DESCRIPTION_LENGTH = 2000
const MAX_PRICE = 9_999_999_999.99

function mapApiValidationErrors(
  validationErrors?: Record<string, string[]>
): FieldErrors {
  if (!validationErrors) {
    return {}
  }

  const mapped: FieldErrors = {}
  for (const [key, messages] of Object.entries(validationErrors)) {
    const first = messages[0]
    if (!first) {
      continue
    }

    switch (key.toLowerCase()) {
      case "name":
        mapped.name = first
        break
      case "description":
        mapped.description = first
        break
      case "durationminutes":
        mapped.durationMinutes = first
        break
      case "price":
        mapped.price = first
        break
    }
  }
  return mapped
}

/**
 * Create/Edit Modal for a business service (`M3-F01` / Task 46).
 * Validates inputs client-side and surfaces server `ValidationProblemDetails` per field.
 */
function ServiceFormModal({
  isOpen,
  service,
  currency,
  onClose,
  onSubmit,
}: ServiceFormModalProps) {
  const isEditing = service !== null

  const [name, setName] = useState(service?.name ?? "")
  const [description, setDescription] = useState(service?.description ?? "")
  const [durationInput, setDurationInput] = useState(
    service ? String(service.durationMinutes) : "30"
  )
  const [priceInput, setPriceInput] = useState(
    service ? String(service.price.amount) : "0"
  )
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const parsedDuration = Number(durationInput)
  const parsedPrice = Number(priceInput)
  const validDuration = Number.isInteger(parsedDuration) && parsedDuration > 0
  const validPrice = priceInput.trim() && parsedPrice >= 0 && parsedPrice <= MAX_PRICE &&
    (priceInput.split(".")[1]?.length ?? 0) <= 2

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    if (submitting) {
      return
    }

    const errors: FieldErrors = {}
    const trimmedName = name.trim()
    const trimmedDescription = description.trim()

    if (!trimmedName) {
      errors.name = "Service name is required."
    } else if (trimmedName.length > MAX_NAME_LENGTH) {
      errors.name = `Service name must not exceed ${MAX_NAME_LENGTH} characters.`
    }

    if (trimmedDescription.length > MAX_DESCRIPTION_LENGTH) {
      errors.description = `Description must not exceed ${MAX_DESCRIPTION_LENGTH} characters.`
    }

    if (!validDuration) {
      errors.durationMinutes = "Duration must be a whole number greater than zero."
    }

    if (!priceInput.trim() || Number.isNaN(parsedPrice) || parsedPrice < 0) {
      errors.price = "Price cannot be negative."
    } else if (parsedPrice > MAX_PRICE) {
      errors.price = `Price must not exceed ${MAX_PRICE.toFixed(2)}.`
    } else if (Math.round(parsedPrice * 100) !== Math.round(parsedPrice * 100 + Number.EPSILON)) {
      errors.price = "Price can have at most 2 decimal places."
    } else {
      const decimalPart = priceInput.trim().split(".")[1]
      if (decimalPart && decimalPart.length > 2) {
        errors.price = "Price can have at most 2 decimal places."
      }
    }

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      setSubmitError(null)
      return
    }

    setSubmitting(true)
    setFieldErrors({})
    setSubmitError(null)

    try {
      await onSubmit({
        name: trimmedName,
        description: trimmedDescription.length > 0 ? trimmedDescription : null,
        durationMinutes: parsedDuration,
        price: parsedPrice,
      })
    } catch (error: unknown) {
      if (isApiError(error)) {
        const mapped = mapApiValidationErrors(error.validationErrors)
        setFieldErrors(mapped)
        if (Object.keys(mapped).length === 0) {
          setSubmitError(error.detail || error.message)
        }
      } else {
        setSubmitError("Unable to save service. Please try again.")
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal
      isOpen={isOpen}
      onClose={() => !submitting && onClose()}
      title={isEditing ? "Edit Service" : "Add New Service"}
      description={
        isEditing
          ? "Update this service's details, duration, or pricing."
          : "Create a new bookable service for your business catalogue."
      }
      footer={
        <div className="flex items-center justify-end gap-2">
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={submitting}
            onClick={onClose}
          >
            Cancel
          </Button>
          <Button
            type="submit"
            form="service-form-modal"
            variant="primary"
            size="sm"
            loading={submitting}
          >
            {isEditing ? "Save Changes" : "Create Service"}
          </Button>
        </div>
      }
    >
      <form
        id="service-form-modal"
        noValidate
        onSubmit={(event) => void handleSubmit(event)}
        className="space-y-4"
      >
        {submitError && (
          <Alert
            variant="error"
            title="Could not save service"
            description={submitError}
          />
        )}

        <h3 className="text-sm font-semibold text-on-surface">Service details</h3>
        <Input
          label="Service Name"
          name="name"
          placeholder="e.g., Signature Haircut"
          required
          value={name}
          onChange={(event) => {
            setName(event.target.value)
            setFieldErrors((prev) => ({ ...prev, name: undefined }))
          }}
          error={fieldErrors.name}
        />

        <Textarea
          label="Description (Optional)"
          name="description"
          placeholder="Describe what is included in this service..."
          value={description}
          onChange={(event) => {
            setDescription(event.target.value)
            setFieldErrors((prev) => ({ ...prev, description: undefined }))
          }}
          error={fieldErrors.description}
          rows={3}
        />

        <h3 className="border-t border-outline-variant/60 pt-4 text-sm font-semibold">Duration &amp; pricing</h3>
        <div className="grid gap-4 sm:grid-cols-2">
          <Input
            label="Duration (Minutes)"
            name="durationMinutes"
            type="number"
            min={1}
            step={5}
            required
            value={durationInput}
            onChange={(event) => {
              setDurationInput(event.target.value)
              setFieldErrors((prev) => ({
                ...prev,
                durationMinutes: undefined,
              }))
            }}
            error={fieldErrors.durationMinutes}
          />

          <Input
            label={`Price (${currency})`}
            name="price"
            type="number"
            min={0}
            step="0.01"
            required
            value={priceInput}
            onChange={(event) => {
              setPriceInput(event.target.value)
              setFieldErrors((prev) => ({ ...prev, price: undefined }))
            }}
            error={fieldErrors.price}
          />
        </div>
        <section className="space-y-2 rounded-card border border-primary-border bg-primary-soft/50 p-4">
          <h3 className="text-xs font-semibold uppercase tracking-wide text-primary">Live preview</h3>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="min-w-0">
              <p className="break-words font-semibold">{name.trim() || "Service name"}</p>
              <p className="text-sm text-on-surface-variant tabular-nums">
                {validDuration ? parsedDuration + " min" : "Set a duration"}
              </p>
            </div>
            <output className="text-lg font-semibold text-primary tabular-nums">
              {validPrice ? formatMoney({ amount: parsedPrice, currency }) : "—"}
            </output>
          </div>
        </section>
      </form>
    </Modal>
  )
}

export default ServiceFormModal

import validationIcon from "../auth/assets/validation.svg"
import { useState, type FormEvent } from "react"
import { useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import Modal from "../../components/ui/Modal"
import Select from "../../components/ui/Select"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import { DEFAULT_CURRENCY, DEFAULT_TIMEZONE } from "../../lib/format"
import {
  CURRENCY_OPTIONS,
  MAX_BUSINESS_NAME_LENGTH,
  MAX_BUSINESS_SLUG_LENGTH,
  TIMEZONE_OPTIONS,
  mapBusinessValidationErrors,
  slugifyBusinessName,
  validateBusinessForm,
  type BusinessFieldErrors,
  type BusinessFieldName,
} from "./businessValidation"
import {
  createBusiness,
  toWorkspaceSummary,
  type BusinessResponse,
} from "./workspacesApi"

export interface CreateBusinessModalProps {
  isOpen: boolean
  onClose: () => void
  onCreated?: (business: BusinessResponse) => void
}

interface FormErrorBanner {
  title: string
  description: string
}

interface CreateBusinessFormBodyProps {
  onClose: () => void
  onCreated?: (business: BusinessResponse) => void
}

function CreateBusinessFormBody({
  onClose,
  onCreated,
}: CreateBusinessFormBodyProps) {
  const navigate = useNavigate()
  const { workspaces, setWorkspaces } = useWorkspace()

  const [name, setName] = useState("")
  const [slug, setSlug] = useState("")
  const [hasEditedSlug, setHasEditedSlug] = useState(false)
  const [timeZone, setTimeZone] = useState(DEFAULT_TIMEZONE)
  const [currency, setCurrency] = useState(DEFAULT_CURRENCY)
  const [fieldErrors, setFieldErrors] = useState<BusinessFieldErrors>({})
  const [formError, setFormError] = useState<FormErrorBanner | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)

  const clearFieldError = (field: BusinessFieldName) => {
    if (!fieldErrors[field]) {
      return
    }

    setFieldErrors((previous) => {
      const next = { ...previous }
      delete next[field]
      return next
    })
  }

  const handleNameChange = (nextName: string) => {
    setName(nextName)
    clearFieldError("name")

    if (!hasEditedSlug) {
      setSlug(slugifyBusinessName(nextName))
      clearFieldError("slug")
    }
  }

  const handleSlugChange = (nextSlug: string) => {
    setHasEditedSlug(true)
    setSlug(nextSlug)
    clearFieldError("slug")
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setFormError(null)

    const clientErrors = validateBusinessForm(name, slug, timeZone, currency)
    if (Object.keys(clientErrors).length > 0) {
      setFieldErrors(clientErrors)
      return
    }

    setFieldErrors({})
    setIsSubmitting(true)

    try {
      const created = await createBusiness({
        name: name.trim(),
        slug: slug.trim().toLowerCase(),
        timeZone: timeZone.trim(),
        currency: currency.trim().toUpperCase(),
      })

      const summary = toWorkspaceSummary(created)
      const nextWorkspaces = [
        ...workspaces.filter((workspace) => workspace.id !== summary.id),
        summary,
      ]

      setWorkspaces(nextWorkspaces, summary.id)
      onCreated?.(created)
      onClose()
      navigate(`/b/${created.id}/dashboard`)
    } catch (error) {
      if (isApiError(error)) {
        if (error.status === 400 && error.isValidationError && error.validationErrors) {
          const { fieldErrors: mapped, unmappedMessages } =
            mapBusinessValidationErrors(error.validationErrors)
          setFieldErrors(mapped)
          setFormError({
            title: "Please check your business details",
            description:
              unmappedMessages[0] ??
              error.detail ??
              "Please correct the highlighted fields and try again.",
          })
          return
        }

        if (error.status === 409) {
          const conflictDetail =
            error.detail ??
            "This booking slug is already taken. Please choose another one."
          setFieldErrors({ slug: conflictDetail })
          setFormError({
            title: "Slug already in use",
            description: conflictDetail,
          })
          return
        }

        if (error.status === 401) {
          setFormError({
            title: "Session expired",
            description:
              "Your sign-in session expired. Please sign in again and retry.",
          })
          return
        }

        if (error.status === 403) {
          setFormError({
            title: "Action not allowed",
            description:
              error.detail ??
              "Your account does not currently have permission to create a business.",
          })
          return
        }

        setFormError({
          title: error.isNetworkError
            ? "Connection error"
            : "Could not create business",
          description: error.message,
        })
        return
      }

      setFormError({
        title: "Could not create business",
        description:
          "An unexpected error occurred while creating your workspace. Please try again.",
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  const previewSlug = slug.trim().toLowerCase() || "your-business-slug"

  return (
    <form
      id="create-business-form"
      noValidate
      onSubmit={handleSubmit}
      className="space-y-4"
    >
      {formError && (
        <Alert
          variant="error"
          icon={<img src={validationIcon} alt="" />}
          title={formError.title}
          description={formError.description}
        />
      )}

      <Input
        name="businessName"
        leadingIcon={<span className="material-symbols-outlined text-lg">storefront</span>}
        label="Business name"
        placeholder="e.g. Serene Glow Salon"
        value={name}
        onChange={(event) => handleNameChange(event.target.value)}
        error={fieldErrors.name}
        maxLength={MAX_BUSINESS_NAME_LENGTH}
        disabled={isSubmitting}
        required
      />

      <Input
        name="businessSlug"
        leadingIcon={<span className="material-symbols-outlined text-lg">link</span>}
        label="Booking URL slug"
        placeholder="serene-glow-salon"
        value={slug}
        onChange={(event) => handleSlugChange(event.target.value)}
        error={fieldErrors.slug}
        helperText="Use lowercase letters, numbers and hyphens. You cannot change this slug later."
        maxLength={MAX_BUSINESS_SLUG_LENGTH}
        disabled={isSubmitting}
        required
      />

      <div className="rounded-control border border-primary-border bg-primary-soft p-3 text-sm text-primary">
        <p className="text-xs font-semibold">Public booking link</p>
        <p className="mt-1 break-all">/book/{previewSlug}</p>
      </div>

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Select
          name="timeZone"
          label="Business time zone"
          options={TIMEZONE_OPTIONS.map(({ value }) => ({ value, label: value }))}
          value={timeZone}
          onChange={(event) => {
            setTimeZone(event.target.value)
            clearFieldError("timeZone")
          }}
          error={fieldErrors.timeZone}
          helperText={TIMEZONE_OPTIONS.find(option => option.value === timeZone)?.label}
          disabled={isSubmitting}
          required
        />

        <Select
          name="currency"
          label="Currency"
          options={CURRENCY_OPTIONS}
          value={currency}
          onChange={(event) => {
            setCurrency(event.target.value)
            clearFieldError("currency")
          }}
          error={fieldErrors.currency}
          helperText="Prices are shown in Sri Lankan rupees."
          disabled={isSubmitting}
          required
        />
      </div>

      <div className="flex flex-wrap items-center justify-end gap-3 border-t border-outline-variant pt-4">
        <Button
          type="button"
          variant="outline"
          onClick={onClose}
          disabled={isSubmitting}
        >
          Cancel
        </Button>

        <Button
          type="submit"
          variant="primary"
          loading={isSubmitting}
        >
          Create business
        </Button>
      </div>
    </form>
  )
}

function CreateBusinessModal({
  isOpen,
  onClose,
  onCreated,
}: CreateBusinessModalProps) {
  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title="Create business workspace"
      description="Set up your workspace name, booking URL slug, time zone, and currency."
      size="md"
    >
      {isOpen && (
        <CreateBusinessFormBody
          onClose={onClose}
          onCreated={onCreated}
        />
      )}
    </Modal>
  )
}

export default CreateBusinessModal

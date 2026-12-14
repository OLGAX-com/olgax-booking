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
  createBusiness,
  toWorkspaceSummary,
  type BusinessResponse,
} from "./workspacesApi"

export interface CreateBusinessModalProps {
  isOpen: boolean
  onClose: () => void
  onCreated?: (business: BusinessResponse) => void
}

type BusinessFieldName = "name" | "slug" | "timeZone" | "currency"

type FieldErrors = Partial<Record<BusinessFieldName, string>>

interface FormErrorBanner {
  title: string
  description: string
}

const MAX_NAME_LENGTH = 200
const MAX_SLUG_LENGTH = 100
const SLUG_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/

const RESERVED_SLUGS = new Set([
  "admin",
  "api",
  "auth",
  "login",
  "register",
  "settings",
  "public",
  "health",
  "book",
  "app",
])

const TIMEZONE_OPTIONS = [
  { value: "Asia/Colombo", label: "Asia/Colombo (Sri Lanka, UTC+05:30)" },
  { value: "UTC", label: "UTC (Coordinated Universal Time)" },
  { value: "Asia/Kolkata", label: "Asia/Kolkata (India, UTC+05:30)" },
  { value: "Asia/Singapore", label: "Asia/Singapore (UTC+08:00)" },
  { value: "Asia/Dubai", label: "Asia/Dubai (UTC+04:00)" },
  { value: "Europe/London", label: "Europe/London (UK)" },
  { value: "America/New_York", label: "America/New_York (US Eastern)" },
  { value: "America/Los_Angeles", label: "America/Los_Angeles (US Pacific)" },
  { value: "Australia/Sydney", label: "Australia/Sydney (Australia)" },
]

const CURRENCY_OPTIONS = [
  { value: "LKR", label: "LKR — Sri Lankan Rupee (Rs.)" },
]

function slugifyBusinessName(name: string): string {
  return name
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, MAX_SLUG_LENGTH)
}

function validateForm(
  name: string,
  slug: string,
  timeZone: string,
  currency: string,
): FieldErrors {
  const errors: FieldErrors = {}

  const trimmedName = name.trim()
  if (trimmedName.length === 0) {
    errors.name = "Business name is required."
  } else if (trimmedName.length > MAX_NAME_LENGTH) {
    errors.name = `Business name must not exceed ${MAX_NAME_LENGTH} characters.`
  }

  const normalizedSlug = slug.trim().toLowerCase()
  if (normalizedSlug.length === 0) {
    errors.slug = "Business slug is required."
  } else if (normalizedSlug.length > MAX_SLUG_LENGTH) {
    errors.slug = `Business slug must not exceed ${MAX_SLUG_LENGTH} characters.`
  } else if (!SLUG_PATTERN.test(normalizedSlug)) {
    errors.slug =
      "Use only lowercase letters, numbers, and single hyphens (no leading or trailing hyphen)."
  } else if (RESERVED_SLUGS.has(normalizedSlug)) {
    errors.slug = "This business slug is reserved and cannot be used."
  }

  if (timeZone.trim().length === 0) {
    errors.timeZone = "Please select an IANA time zone."
  }

  const normalizedCurrency = currency.trim().toUpperCase()
  if (normalizedCurrency.length === 0) {
    errors.currency = "Please select a currency."
  } else if (normalizedCurrency !== DEFAULT_CURRENCY) {
    errors.currency = `Only ${DEFAULT_CURRENCY} is supported in the MVP.`
  }

  return errors
}

function mapServerValidationErrors(validationErrors: Record<string, string[]>): {
  fieldErrors: FieldErrors
  unmappedMessages: string[]
} {
  const fieldErrors: FieldErrors = {}
  const unmappedMessages: string[] = []

  for (const [rawKey, messages] of Object.entries(validationErrors)) {
    const firstMessage = messages[0]?.trim()
    if (!firstMessage) {
      continue
    }

    switch (rawKey.toLowerCase()) {
      case "name":
        fieldErrors.name = firstMessage
        break
      case "slug":
        fieldErrors.slug = firstMessage
        break
      case "timezone":
        fieldErrors.timeZone = firstMessage
        break
      case "currency":
        fieldErrors.currency = firstMessage
        break
      default:
        unmappedMessages.push(firstMessage)
        break
    }
  }

  return { fieldErrors, unmappedMessages }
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
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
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

    const clientErrors = validateForm(name, slug, timeZone, currency)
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
            mapServerValidationErrors(error.validationErrors)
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
          title={formError.title}
          description={formError.description}
        />
      )}

      <Input
        name="businessName"
        label="Business name"
        placeholder="e.g. Serene Glow Salon"
        value={name}
        onChange={(event) => handleNameChange(event.target.value)}
        error={fieldErrors.name}
        maxLength={MAX_NAME_LENGTH}
        disabled={isSubmitting}
        required
      />

      <Input
        name="businessSlug"
        label="Booking URL slug"
        placeholder="serene-glow-salon"
        value={slug}
        onChange={(event) => handleSlugChange(event.target.value)}
        error={fieldErrors.slug}
        helperText={`Public booking link: /book/${previewSlug} (cannot be changed later in MVP)`}
        maxLength={MAX_SLUG_LENGTH}
        disabled={isSubmitting}
        required
      />

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
        <Select
          name="timeZone"
          label="Business time zone"
          options={TIMEZONE_OPTIONS}
          value={timeZone}
          onChange={(event) => {
            setTimeZone(event.target.value)
            clearFieldError("timeZone")
          }}
          error={fieldErrors.timeZone}
          helperText="All appointment slots follow this IANA time zone."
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
          helperText="MVP supports LKR pricing."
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

import Badge from "../../components/ui/Badge"
import { useState, type FormEvent } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import Modal from "../../components/ui/Modal"
import { isApiError } from "../../lib/apiClient"
import {
  createStaff,
  updateStaff,
  type StaffMemberItem,
  type UpsertStaffPayload,
} from "./staffApi"

export interface StaffFormModalProps {
  isOpen: boolean
  businessId: string
  staffMember: StaffMemberItem | null
  onClose: () => void
  onSaved: (saved: StaffMemberItem, mode: "create" | "edit") => void
}

interface FieldErrors {
  fullName?: string
  jobTitle?: string
  email?: string
  phone?: string
}

// Keep aligned with backend `StaffService` limits.
const MAX_FULL_NAME_LENGTH = 200
const MAX_JOB_TITLE_LENGTH = 150
const MAX_EMAIL_LENGTH = 256
const MAX_PHONE_LENGTH = 50
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

function normalizeOptionalInput(value: string): string | null {
  const trimmed = value.trim()
  return trimmed.length > 0 ? trimmed : null
}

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
      case "fullname":
        mapped.fullName = first
        break
      case "jobtitle":
        mapped.jobTitle = first
        break
      case "email":
        mapped.email = first
        break
      case "phone":
        mapped.phone = first
        break
    }
  }
  return mapped
}

/**
 * Create/Edit Modal for a business staff profile (`M3-F03` / Task 48).
 * Email, phone, and job title are optional so bookable-only staff without login
 * credentials can be created and managed cleanly.
 */
function StaffFormModal({
  isOpen,
  businessId,
  staffMember,
  onClose,
  onSaved,
}: StaffFormModalProps) {
  const isEditing = staffMember !== null

  const [fullName, setFullName] = useState(staffMember?.fullName ?? "")
  const [jobTitle, setJobTitle] = useState(staffMember?.jobTitle ?? "")
  const [email, setEmail] = useState(staffMember?.email ?? "")
  const [phone, setPhone] = useState(staffMember?.phone ?? "")
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [submitError, setSubmitError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    if (submitting) {
      return
    }

    const errors: FieldErrors = {}
    const trimmedName = fullName.trim()
    const normalizedJobTitle = normalizeOptionalInput(jobTitle)
    const normalizedEmail = normalizeOptionalInput(email)
    const normalizedPhone = normalizeOptionalInput(phone)

    if (!trimmedName) {
      errors.fullName = "Full name is required."
    } else if (trimmedName.length > MAX_FULL_NAME_LENGTH) {
      errors.fullName = `Full name must not exceed ${MAX_FULL_NAME_LENGTH} characters.`
    }

    if (
      normalizedJobTitle !== null &&
      normalizedJobTitle.length > MAX_JOB_TITLE_LENGTH
    ) {
      errors.jobTitle = `Job title must not exceed ${MAX_JOB_TITLE_LENGTH} characters.`
    }

    if (normalizedEmail !== null) {
      if (normalizedEmail.length > MAX_EMAIL_LENGTH) {
        errors.email = `Email address must not exceed ${MAX_EMAIL_LENGTH} characters.`
      } else if (!EMAIL_PATTERN.test(normalizedEmail)) {
        errors.email = "Please provide a valid email address."
      }
    }

    if (
      normalizedPhone !== null &&
      normalizedPhone.length > MAX_PHONE_LENGTH
    ) {
      errors.phone = `Phone number must not exceed ${MAX_PHONE_LENGTH} characters.`
    }

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors)
      setSubmitError(null)
      return
    }

    const payload: UpsertStaffPayload = {
      fullName: trimmedName,
      jobTitle: normalizedJobTitle,
      email: normalizedEmail,
      phone: normalizedPhone,
    }

    setSubmitting(true)
    setFieldErrors({})
    setSubmitError(null)

    try {
      const saved = isEditing
        ? await updateStaff(businessId, staffMember.id, payload)
        : await createStaff(businessId, payload)
      onSaved(saved, isEditing ? "edit" : "create")
    } catch (error: unknown) {
      if (isApiError(error)) {
        const mapped = mapApiValidationErrors(error.validationErrors)
        if (Object.keys(mapped).length > 0) {
          setFieldErrors(mapped)
        }
        setSubmitError(error.message)
      } else {
        setSubmitError("Could not save the staff profile. Please try again.")
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal
      isOpen={isOpen}
      onClose={() => !submitting && onClose()}
      title={isEditing ? "Edit Staff Member" : "Add Staff Member"}
      description={
        isEditing
          ? "Update contact details and role information for this team member."
          : "Create a bookable staff profile."
      }
      size="md"
      closeOnBackdropClick={!submitting}
      closeOnEscape={!submitting}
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
            form="staff-form-modal"
            variant="primary"
            size="sm"
            loading={submitting}
          >
            {isEditing ? "Save Changes" : "Add Staff Member"}
          </Button>
        </div>
      }
    >
      <form
        id="staff-form-modal"
        className="space-y-4"
        onSubmit={(event) => void handleSubmit(event)}
        noValidate
      >
        {submitError && (
          <Alert variant="error" title="Could not save staff member" description={submitError} />
        )}

        {!isEditing && (
          <Alert
            variant="info"
            title="No login account required"
            description="You can assign services and shifts without inviting this person to the workspace."
          />
        )}
        <Input
          label="Full Name"
          name="fullName"
          required
          maxLength={MAX_FULL_NAME_LENGTH}
          placeholder="e.g. Kasun Perera"
          value={fullName}
          onChange={(event) => setFullName(event.target.value)}
          error={fieldErrors.fullName}
          disabled={submitting}
        />

        <Input
          label="Job Title"
          name="jobTitle"
          maxLength={MAX_JOB_TITLE_LENGTH}
          placeholder="e.g. Senior Barber"
          helperText="Optional — shown to customers on your public booking page."
          value={jobTitle}
          onChange={(event) => setJobTitle(event.target.value)}
          error={fieldErrors.jobTitle}
          disabled={submitting}
        />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <Input
            label="Email Address"
            name="email"
            type="email"
            maxLength={MAX_EMAIL_LENGTH}
            placeholder="e.g. kasun@salon.lk"
            helperText="Optional. Entering an email does not send an invitation."
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            error={fieldErrors.email}
            disabled={submitting}
          />

          <Input
            label="Phone Number"
            name="phone"
            type="tel"
            maxLength={MAX_PHONE_LENGTH}
            placeholder="e.g. +94 77 123 4567"
            helperText="Optional internal contact number."
            value={phone}
            onChange={(event) => setPhone(event.target.value)}
            error={fieldErrors.phone}
            disabled={submitting}
          />
        </div>
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-control bg-surface-container-low p-3 text-sm">
          Workspace login
          <Badge variant={staffMember?.userId ? "info" : "default"} dot>
            {staffMember?.userId ? "Linked" : "Not linked"}
          </Badge>
        </div>
      </form>
    </Modal>
  )
}

export default StaffFormModal

import { useEffect, useState, type FormEvent } from "react"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import InitialsAvatar from "../../components/ui/InitialsAvatar"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Modal from "../../components/ui/Modal"
import Textarea from "../../components/ui/Textarea"
import { isApiError } from "../../lib/apiClient"
import { formatDateTime } from "../../lib/format"
import {
  createBusinessCustomer,
  getBusinessCustomer,
  updateBusinessCustomer,
  type BusinessCustomerResponse,
  type SaveCustomerRequest,
} from "./customersApi"

interface Props {
  businessId: string
  timeZone: string
  customerId?: string
  initialMode: "create" | "view" | "edit"
  onClose: () => void
  onSaved: () => void
}

type Field = keyof SaveCustomerRequest
type Errors = Partial<Record<Field, string>>
const limits = { fullName: 200, email: 256, phone: 50, notes: 2000 }

function toDraft(customer: BusinessCustomerResponse) {
  return {
    fullName: customer.fullName,
    email: customer.email ?? "",
    phone: customer.phone ?? "",
    notes: customer.notes ?? "",
  }
}

function validate(data: SaveCustomerRequest) {
  const errors: Errors = {}
  if (!data.fullName) errors.fullName = "Full name is required."
  if (data.email && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(data.email)) {
    errors.email = "Enter a valid email address."
  }
  for (const field of Object.keys(limits) as Field[]) {
    if ((data[field]?.length ?? 0) > limits[field]) {
      errors[field] = `Enter no more than ${limits[field]} characters.`
    }
  }
  return errors
}

function ProfileDetails({ customer, timeZone }: { customer: BusinessCustomerResponse; timeZone: string }) {
  return (
    <div className="space-y-5 [overflow-wrap:anywhere]">
      <div className="flex flex-wrap items-center gap-3 rounded-card border border-primary-border/60 bg-linear-to-r from-primary-soft to-surface p-4">
        <InitialsAvatar name={customer.fullName} />
        <h3 className="min-w-0 flex-1 text-lg font-semibold">{customer.fullName}</h3>
        <Badge variant={customer.userId ? "info" : "default"} dot>
          {customer.userId ? "Registered" : "Guest"}
        </Badge>
      </div>
      <dl className="grid gap-4 text-sm sm:grid-cols-2">
        <div><dt className="text-on-surface-variant">Email</dt><dd>{customer.email || "Not provided"}</dd></div>
        <div><dt className="text-on-surface-variant">Phone</dt><dd>{customer.phone || "Not provided"}</dd></div>
        <div className="rounded-control bg-surface-container-low p-4 sm:col-span-2">
          <dt className="font-semibold">Private notes</dt>
          <dd className="mt-2 whitespace-pre-wrap">{customer.notes || "No notes yet."}</dd>
        </div>
        <div><dt className="text-on-surface-variant">Created</dt><dd>{formatDateTime(customer.createdAtUtc, { timeZone })}</dd></div>
        <div><dt className="text-on-surface-variant">Last updated</dt><dd>{formatDateTime(customer.updatedAtUtc, { timeZone })}</dd></div>
      </dl>
    </div>
  )
}

export default function CustomerProfileModal({
  businessId, timeZone, customerId, initialMode, onClose, onSaved,
}: Props) {
  const [mode, setMode] = useState(initialMode)
  const [customer, setCustomer] = useState<BusinessCustomerResponse>()
  const [loadError, setLoadError] = useState("")
  const [attempt, setAttempt] = useState(0)
  const [draft, setDraft] = useState({ fullName: "", email: "", phone: "", notes: "" })
  const [errors, setErrors] = useState<Errors>({})
  const [saveError, setSaveError] = useState("")
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    if (!customerId) return
    const controller = new AbortController()
    getBusinessCustomer(businessId, customerId, controller.signal).then(data => {
      if (controller.signal.aborted) return
      setCustomer(data)
      setDraft(toDraft(data))
    }).catch(error => {
      if (controller.signal.aborted) return
      setLoadError(isApiError(error) && [403, 404].includes(error.status)
        ? "This profile is unavailable in this workspace."
        : "Could not load the customer profile.")
    })
    return () => controller.abort()
  }, [businessId, customerId, attempt])

  function change(field: Field, value: string) {
    setDraft(prev => ({ ...prev, [field]: value }))
    setErrors(prev => ({ ...prev, [field]: undefined }))
    setSaveError("")
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (saving || mode === "view") return
    const payload = {
      fullName: draft.fullName.trim(),
      email: draft.email.trim() || null,
      phone: draft.phone.trim() || null,
      notes: draft.notes.trim() || null,
    }
    const invalid = validate(payload)
    setErrors(invalid)
    if (Object.keys(invalid).length) return
    setSaving(true)
    setSaveError("")
    try {
      if (customerId) await updateBusinessCustomer(businessId, customerId, payload)
      else await createBusinessCustomer(businessId, payload)
      onSaved()
    } catch (error) {
      if (isApiError(error) && error.status === 409) {
        setErrors({ email: "Another customer in this business already uses this email." })
      } else if (isApiError(error) && error.status === 400 && error.validationErrors) {
        const mapped: Errors = {}
        for (const [key, messages] of Object.entries(error.validationErrors)) {
          const field = (Object.keys(limits) as Field[]).find(name => name.toLowerCase() === key.toLowerCase())
          if (field && messages[0]) mapped[field] = messages[0]
        }
        setErrors(mapped)
        if (!Object.keys(mapped).length) setSaveError("Check the customer details and try again.")
      } else if (isApiError(error) && [403, 404].includes(error.status)) {
        setSaveError("This customer cannot be saved in this workspace.")
      } else {
        setSaveError("Could not save the customer. Check your connection and try again.")
      }
    } finally {
      setSaving(false)
    }
  }

  function cancel() {
    if (mode !== "edit" || !customer) return onClose()
    setDraft(toDraft(customer))
    setSaveError("")
    setErrors({})
    setMode("view")
  }

  const viewing = mode === "view"
  const ready = !customerId || Boolean(customer)
  return (
    <Modal isOpen onClose={() => !saving && onClose()} closeOnEscape={!saving}
      closeOnBackdropClick={!saving} showCloseButton={!saving}
      title={viewing ? "Customer Profile" : customerId ? "Edit Customer" : "Add Customer"}
      footer={
        <>
          <Button variant="outline" disabled={saving} onClick={cancel}>
            {viewing || !ready ? "Close" : "Cancel"}
          </Button>
          {ready && (viewing
            ? <Button key="edit" type="button" onClick={() => setMode("edit")}>Edit Profile</Button>
            : <Button key="save" type="submit" form="customer-profile" loading={saving} disabled={saving}>
                {customerId ? "Save Changes" : "Create Customer"}
              </Button>)}
        </>
      }
    >
      {loadError ? (
        <Alert variant="error" title={loadError} actionLabel="Retry"
          onAction={() => { setLoadError(""); setAttempt(prev => prev + 1) }} />
      ) : !ready ? (
        <LoadingState message="Loading customer…" />
      ) : viewing && customer ? (
        <ProfileDetails customer={customer} timeZone={timeZone} />
      ) : (
        <form id="customer-profile" noValidate onSubmit={submit} className="space-y-4">
          {saveError && <Alert variant="error" title={saveError} />}
          {customer?.userId && (
            <Alert variant="info" title="Registered customer"
              description="Changes apply to this business profile only. The customer's login stays the same." />
          )}
          <Input required label="Full name" name="fullName" autoComplete="off"
            maxLength={limits.fullName} value={draft.fullName} error={errors.fullName}
            disabled={saving} onChange={e => change("fullName", e.target.value)} />
          <div className="grid gap-4 sm:grid-cols-2">
            <Input label="Email (optional)" name="email" type="email" autoComplete="off"
              maxLength={limits.email} value={draft.email} error={errors.email}
              disabled={saving} onChange={e => change("email", e.target.value)} />
            <Input label="Phone (optional)" name="phone" type="tel" autoComplete="off"
              maxLength={limits.phone} value={draft.phone} error={errors.phone}
              disabled={saving} onChange={e => change("phone", e.target.value)} />
          </div>
          <Textarea label="Private notes (optional)" name="notes" rows={5}
            maxLength={limits.notes} value={draft.notes} error={errors.notes}
            helperText={`Owners and admins only · ${draft.notes.length} / ${limits.notes}`}
            disabled={saving} onChange={e => change("notes", e.target.value)} />
        </form>
      )}
    </Modal>
  )
}

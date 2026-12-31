import emailIcon from "../auth/assets/mail.svg"
import { useEffect, useState, type FormEvent } from "react"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import Modal from "../../components/ui/Modal"
import Select from "../../components/ui/Select"
import { apiClient, ApiError } from "../../lib/apiClient"
import { listStaff, type StaffMemberItem } from "../staff/staffApi"

interface Props {
  businessId: string
  canInviteOwner: boolean
  onClose: () => void
  onCreated: (email: string) => void
}

export default function InviteMemberModal({ businessId, canInviteOwner, onClose, onCreated }: Props) {
  const [staff, setStaff] = useState<StaffMemberItem[] | null>(null)
  const [staffError, setStaffError] = useState(false)
  const [email, setEmail] = useState("")
  const [role, setRole] = useState("staff")
  const [staffMemberId, setStaffMemberId] = useState("")
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      const rows: StaffMemberItem[] = []
      for (let page = 1; ; page++) {
        const data = await listStaff(businessId, { page, pageSize: 100, isActive: true }, controller.signal)
        rows.push(...data.items.filter(item => item.isActive && !item.userId))
        if (page >= data.totalPages) break
      }
      if (!controller.signal.aborted) setStaff(rows)
    }
    load().catch(() => { if (!controller.signal.aborted) setStaffError(true) })
    return () => controller.abort()
  }, [businessId])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    setBusy(true)
    setError("")
    try {
      await apiClient.post(`/api/v1/businesses/${encodeURIComponent(businessId)}/members/invitations`, {
        email: email.trim(), role, staffMemberId: staffMemberId || null,
      })
      onCreated(email.trim())
    } catch (err) {
      setError(err instanceof ApiError
        ? Object.values(err.validationErrors ?? {}).flat()[0] || err.detail || err.message
        : "Unable to create an invitation. Please try again.")
    } finally {
      setBusy(false)
    }
  }

  const close = () => { if (!busy) onClose() }
  return (
    <Modal isOpen onClose={close} title="Invite team member"
      footer={<>
        <Button variant="outline" onClick={close} disabled={busy}>Cancel</Button>
        <Button type="submit" form="invite-member" loading={busy}>Send invitation</Button>
      </>}>
      <form id="invite-member" onSubmit={submit} className="space-y-4">
        {error && <Alert variant="error" title="Invitation not created" description={error} />}
        <Input required type="email" name="inviteEmail" leadingIcon={<img src={emailIcon} alt="" />} placeholder="name@example.com" label="Email address" maxLength={256}
          value={email} onChange={e => setEmail(e.target.value)} />
        <Select required name="inviteRole" helperText="Choose the level of access this member needs." label="Workspace role" value={role} onChange={e => setRole(e.target.value)}
          options={[{ value: "staff", label: "Staff" }, { value: "admin", label: "Admin" },
            ...(canInviteOwner ? [{ value: "owner", label: "Owner" }] : [])]} />
        {role === "owner" && <Alert variant="warning" title="Owners can change other owners’ access." />}
        <Select name="staffMemberId" label="Staff profile (optional)" value={staffMemberId}
          disabled={!staff?.length} onChange={e => setStaffMemberId(e.target.value)}
          placeholder={staff || staffError ? "No staff link" : "Loading profiles…"}
          options={(staff ?? []).map(item => ({ value: item.id, label: [item.fullName, item.email].filter(Boolean).join(" · ") }))}
          helperText={staffError ? "Profiles could not load. Reopen to retry, or invite without a profile."
            : "Link this account to an existing staff schedule. Only active, unlinked profiles are listed."} />
        <Alert variant="info" title="Invitation link expiry" description="The recipient will get a single-use email link valid for seven days." />
      </form>
    </Modal>
  )
}

import InitialsAvatar from "../../components/ui/InitialsAvatar"
import Alert from "../../components/ui/Alert"
import { FadeIn } from "../../components/motion"
import { useEffect, useState } from "react"
import { useNavigate, useParams } from "react-router-dom"
import PageHeader from "../../components/layout/PageHeader"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import ConfirmationDialog from "../../components/ui/ConfirmationDialog"
import DataTable, { type DataTableColumn } from "../../components/ui/DataTable"
import DropdownMenu, { type DropdownMenuEntry } from "../../components/ui/DropdownMenu"
import Input from "../../components/ui/Input"
import Modal from "../../components/ui/Modal"
import Pagination from "../../components/ui/Pagination"
import Select from "../../components/ui/Select"
import Toast from "../../components/ui/Toast"
import { useAuth } from "../../contexts/authContextStore"
import { useWorkspace, type BusinessRole } from "../../contexts/workspaceContextStore"
import { ApiError } from "../../lib/apiClient"
import { listMembers, revokeMember, updateMember, type Member } from "./membersApi"
import InviteMemberModal from "./InviteMemberModal"

const roles = { owner: "Owner", admin: "Admin", staff: "Staff" }
const statuses = { active: "Active", suspended: "Suspended", revoked: "Revoked" }
const actions = {
  role: "Edit role", suspend: "Suspend access", restore: "Restore access", remove: "Remove member",
}
type Action = keyof typeof actions
type Dialog = { action: Action; member: Member; role: BusinessRole }
const pageSize = 10
const joinedDate = new Intl.DateTimeFormat(undefined, { dateStyle: "medium" })

function errorMessage(error: unknown) {
  if (error instanceof ApiError) {
    if (error.status === 403) return "You don’t have permission to manage these members."
    if (error.status === 409) return "Keep at least one active owner. Promote another member first."
    return error.detail || error.message
  }
  return "Could not reach the workspace. Please try again."
}

export default function MembersPage() {
  const { businessId = "" } = useParams()
  const { user } = useAuth()
  const { reloadWorkspaces } = useWorkspace()
  const navigate = useNavigate()
  const [members, setMembers] = useState<Member[] | null>(null)
  const [error, setError] = useState("")
  const [refresh, setRefresh] = useState(0)
  const [query, setQuery] = useState("")
  const [roleFilter, setRoleFilter] = useState("")
  const [page, setPage] = useState(1)
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [saving, setSaving] = useState(false)
  const [inviting, setInviting] = useState(false)
  const [notice, setNotice] = useState<{ message: string; variant: "success" | "error" } | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    listMembers(businessId, controller.signal).then(rows => {
      if (!controller.signal.aborted) setMembers(rows)
    }).catch(err => {
      if (!controller.signal.aborted) setError(errorMessage(err))
    })
    return () => controller.abort()
  }, [businessId, refresh])

  function reload() {
    setMembers(null)
    setError("")
    setRefresh(value => value + 1)
  }

  const rows = members ?? []
  const viewer = rows.find(row => row.userId === user?.id && row.status === "active")
  const ownerCount = rows.filter(row => row.role === "owner" && row.status === "active").length
  const filtered = rows.filter(row =>
    (!roleFilter || row.role === roleFilter) &&
    `${row.fullName} ${row.email} ${row.role} ${row.status}`.toLowerCase().includes(query.trim().toLowerCase()),
  )
  const current = Math.min(page, Math.max(1, Math.ceil(filtered.length / pageSize)))

  function controls(member: Member) {
    if (!viewer || viewer.role === "staff" || (viewer.role === "admin" && member.role === "owner")) {
      return <span className="text-xs text-on-surface-variant">View only</span>
    }
    if (member.role === "owner" && member.status === "active" && ownerCount === 1) {
      return <span className="text-xs font-medium text-on-surface-variant">Only active owner</span>
    }
    const item = (action: Action): DropdownMenuEntry => ({
      id: action, label: actions[action],
      variant: action === "remove" ? "danger" : "default",
      onSelect: () => setDialog({ action, member, role: member.role }),
    })
    return <DropdownMenu align="end" triggerLabel="Manage" triggerAriaLabel={`Manage ${member.email}`}
      items={member.status === "revoked" ? [item("restore")] : [
        item("role"), item(member.status === "active" ? "suspend" : "restore"), item("remove"),
      ]} />
  }

  async function submit() {
    if (!dialog || saving) return
    const { action, member, role } = dialog
    setSaving(true)
    setNotice(null)
    try {
      if (action === "remove") await revokeMember(businessId, member)
      else await updateMember(businessId, member, action === "role"
        ? { role } : { status: action === "restore" ? "active" : "suspended" })
      setDialog(null)
      if (member.userId === user?.id) {
        reloadWorkspaces()
        navigate(action === "role" ? `/b/${businessId}/dashboard` : "/workspaces", { replace: true })
        return
      }
      const outcome = { role: "Role updated", suspend: "Access suspended", restore: "Access restored", remove: "Member removed" }
      setNotice({ variant: "success", message: `${outcome[action]} · ${member.fullName}` })
      reload()
    } catch (err) {
      setDialog(null)
      setNotice({ variant: "error", message: errorMessage(err) })
      reload()
    } finally {
      setSaving(false)
    }
  }

  const columns: DataTableColumn<Member>[] = [
    { id: "member", header: "Member", cell: member => (
      <div className="flex items-center gap-3">
        <InitialsAvatar name={member.fullName || member.email} />
        <div>
          <div className="font-medium">{member.fullName} {member.userId === user?.id && <Badge size="sm">You</Badge>}</div>
          <div className="text-xs text-on-surface-variant">{member.email}</div>
        </div>
      </div>
    ) },
    { id: "role", header: "Role", cell: row => (
      <Badge variant={row.role === "owner" ? "info" : "default"}
        className={row.role === "admin" ? "bg-sky-100! text-sky-800!" : ""}>
        {roles[row.role]}
      </Badge>
    ) },
    { id: "status", header: "Status", cell: row => (
      <Badge dot variant={row.status === "active" ? "success" : row.status === "suspended" ? "warning" : "default"}>
        {statuses[row.status]}
      </Badge>
    ) },
    { id: "joined", header: "Joined", cell: row => <time dateTime={row.joinedAtUtc}>{joinedDate.format(new Date(row.joinedAtUtc))}</time> },
    { id: "actions", header: "Actions", align: "right", cell: controls },
  ]

  const close = () => { if (!saving) setDialog(null) }
  return (
    <FadeIn className="min-w-0 space-y-6">
      <PageHeader title="Workspace members" description="Manage owners, admins and staff access for this workspace."
        actions={viewer && viewer.role !== "staff" && (
          <Button icon={<span aria-hidden="true" className="text-lg leading-none">+</span>} onClick={() => setInviting(true)}>Invite member</Button>
        )} />
      {inviting && viewer && viewer.role !== "staff" && (
        <InviteMemberModal businessId={businessId} canInviteOwner={viewer.role === "owner"}
          onClose={() => setInviting(false)}
          onCreated={email => {
            setInviting(false)
            setNotice({ variant: "success", message: `Invitation created for ${email}.` })
          }} />
      )}
      {viewer && viewer.role !== "staff" && (
        <Alert variant="info" title="Sole-owner protection"
          description="At least one active owner must remain. Promote another member before removing or demoting the last owner." />
      )}
      {error ? (
        <Card variant="outlined"><p role="alert" className="mb-3">{error}</p>
          <Button variant="outline" onClick={reload}>Retry</Button>
        </Card>
      ) : (
        <Card variant="outlined" padding="none" className="overflow-hidden">
          <div className="flex flex-wrap items-center justify-between gap-3 p-5">
            <h2 className="font-semibold">All members {members && <Badge>{rows.length}</Badge>}</h2>
            <div className="flex max-w-full flex-wrap items-center gap-3">
              <div className="w-36">
                <Select name="roleFilter" aria-label="Filter by role" value={roleFilter}
                  onChange={event => { setRoleFilter(event.target.value); setPage(1) }}
                  placeholder="All roles" options={Object.entries(roles).map(([value, label]) => ({ value, label }))} />
              </div>
              <Input name="memberSearch" aria-label="Search members" placeholder="Search members"
                fullWidth={false} className="sm:w-72" value={query}
                onChange={e => { setQuery(e.target.value); setPage(1) }} />
            </div>
          </div>
          <DataTable columns={columns} data={filtered.slice((current - 1) * pageSize, current * pageSize)}
            getRowKey={row => row.membershipId} ariaLabel="Workspace members" loading={!members}
            emptyTitle={query || roleFilter ? "No matching members" : "No members found"} />
          {filtered.length > pageSize && <Pagination currentPage={current} totalCount={filtered.length}
            pageSize={pageSize} onPageChange={setPage} itemLabel="members" className="p-4" />}
        </Card>
      )}
      {dialog?.action === "role" && (
        <Modal isOpen onClose={close} title="Edit role" description={`${dialog.member.fullName} · ${dialog.member.email}`}
          footer={<><Button variant="outline" disabled={saving} onClick={close}>Cancel</Button>
            <Button disabled={dialog.role === dialog.member.role} loading={saving} onClick={submit}>Save role</Button></>}>
          <Select label="Workspace role" name="memberRole" value={dialog.role}
            options={Object.entries(roles).filter(([key]) => key !== "owner" || viewer?.role === "owner")
              .map(([value, label]) => ({ value, label }))}
            onChange={e => setDialog({ ...dialog, role: e.target.value as BusinessRole })} />
          {dialog.role === "owner" && <p className="mt-3 text-sm">Owners can manage other owners and workspace access.</p>}
        </Modal>
      )}
      {dialog && dialog.action !== "role" && (
        <ConfirmationDialog isOpen onClose={close} onConfirm={submit} loading={saving}
          variant={dialog.action === "restore" ? "default" : "danger"}
          title={actions[dialog.action]} confirmText={actions[dialog.action]}
          description={`${dialog.member.email} will ${dialog.action === "restore" ? "regain" : "lose"} access to this workspace.`} />
      )}
      {notice && <Toast isOpen variant={notice.variant} message={notice.message} onClose={() => setNotice(null)} />}
    </FadeIn>
  )
}

import { useState } from "react"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Modal from "../../components/ui/Modal"
import Tabs, { type TabItem } from "../../components/ui/Tabs"
import { formatDateTime } from "../../lib/format"
import StaffExceptionsTab from "./StaffExceptionsTab"
import StaffScheduleTab from "./StaffScheduleTab"
import StaffServicesTab from "./StaffServicesTab"
import type { StaffMemberItem } from "./staffApi"

export interface StaffProfileModalProps {
  isOpen: boolean
  businessId: string
  businessTimeZone?: string
  staffMember: StaffMemberItem
  canManage: boolean
  onClose: () => void
  onEdit: (staff: StaffMemberItem) => void
  onToggleStatus: (staff: StaffMemberItem) => void
  onInviteToWorkspace: (staff: StaffMemberItem) => void
}

type ProfileTabId = "overview" | "services" | "schedule" | "exceptions"

/**
 * Tabbed Staff Profile Modal (`M3-F03` / Task 48) combining:
 * - Overview (details, active/login status badges, edit/deactivate, and M1-F08 invite action)
 * - Assigned Services (`StaffServicesTab` / Task 49)
 * - Working Hours (`StaffScheduleTab` / Task 50)
 * - Time Off & Exceptions (`StaffExceptionsTab` / Task 51)
 */
function StaffProfileModal({
  isOpen,
  businessId,
  businessTimeZone,
  staffMember,
  canManage,
  onClose,
  onEdit,
  onToggleStatus,
  onInviteToWorkspace,
}: StaffProfileModalProps) {
  const [activeTab, setActiveTab] = useState<ProfileTabId>("overview")

  const hasLoginLink = staffMember.userId !== null

  const tabs: TabItem[] = [
    {
      id: "overview",
      label: "Overview",
      content: (
        <div className="space-y-6 pt-2">
          {/* Status & Login Summary */}
          <div className="flex flex-wrap items-center justify-between gap-3 rounded-card border border-outline-variant/60 bg-surface-container-low/50 p-4">
            <div className="space-y-1">
              <p className="text-base font-semibold text-on-surface">
                {staffMember.fullName}
              </p>
              <p className="text-sm text-on-surface-variant">
                {staffMember.jobTitle ?? "No job title specified"}
              </p>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <Badge
                variant={staffMember.isActive ? "success" : "default"}
                dot
              >
                {staffMember.isActive ? "Active" : "Inactive"}
              </Badge>
              <Badge variant={hasLoginLink ? "info" : "default"}>
                {hasLoginLink
                  ? "Workspace login linked"
                  : "Bookable staff (no login)"}
              </Badge>
            </div>
          </div>

          {/* Contact & Profile Metadata */}
          <dl className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div className="rounded-control border border-outline-variant/60 bg-surface p-3.5">
              <dt className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                Email Address
              </dt>
              <dd className="mt-1 break-all text-sm text-on-surface">
                {staffMember.email ?? "No email on file"}
              </dd>
            </div>

            <div className="rounded-control border border-outline-variant/60 bg-surface p-3.5">
              <dt className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                Phone Number
              </dt>
              <dd className="mt-1 text-sm text-on-surface">
                {staffMember.phone ?? "No phone on file"}
              </dd>
            </div>

            <div className="rounded-control border border-outline-variant/60 bg-surface p-3.5">
              <dt className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                Created
              </dt>
              <dd className="mt-1 text-sm text-on-surface">
                {formatDateTime(staffMember.createdAt, {
                  timeZone: businessTimeZone,
                })}
              </dd>
            </div>

            <div className="rounded-control border border-outline-variant/60 bg-surface p-3.5">
              <dt className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
                Last Updated
              </dt>
              <dd className="mt-1 text-sm text-on-surface">
                {formatDateTime(staffMember.updatedAt, {
                  timeZone: businessTimeZone,
                })}
              </dd>
            </div>
          </dl>

          {/* Workspace Invitation Hook (M1-F08) + Quick Management Actions */}
          {canManage && (
            <div className="flex flex-col gap-3 rounded-card border border-outline-variant/60 bg-surface p-4 sm:flex-row sm:items-center sm:justify-between">
              <div className="space-y-0.5">
                <p className="text-sm font-medium text-on-surface">
                  Profile Actions
                </p>
                <p className="text-xs text-on-surface-variant">
                  {hasLoginLink
                    ? "This staff member is already linked to a workspace user account."
                    : "You can edit this profile, change availability status, or invite them to log in."}
                </p>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => onEdit(staffMember)}
                >
                  Edit Profile
                </Button>

                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => onToggleStatus(staffMember)}
                >
                  {staffMember.isActive ? "Deactivate" : "Reactivate"}
                </Button>

                {!hasLoginLink && (
                  <Button
                    type="button"
                    variant="primary"
                    size="sm"
                    onClick={() => onInviteToWorkspace(staffMember)}
                  >
                    Invite to Workspace
                  </Button>
                )}
              </div>
            </div>
          )}
        </div>
      ),
    },
    {
      id: "services",
      label: "Assigned Services",
      content: (
        <div className="pt-2">
          <StaffServicesTab
            businessId={businessId}
            staffMemberId={staffMember.id}
            canEdit={canManage}
          />
        </div>
      ),
    },
    {
      id: "schedule",
      label: "Working Hours",
      content: (
        <div className="pt-2">
          <StaffScheduleTab
            businessId={businessId}
            staffMemberId={staffMember.id}
            canEdit={canManage}
          />
        </div>
      ),
    },
    {
      id: "exceptions",
      label: "Time Off & Exceptions",
      content: (
        <div className="pt-2">
          <StaffExceptionsTab
            businessId={businessId}
            staffMemberId={staffMember.id}
            businessTimeZone={businessTimeZone}
            canEdit={canManage}
          />
        </div>
      ),
    },
  ]

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={staffMember.fullName}
      description={
        staffMember.jobTitle
          ? `${staffMember.jobTitle} — Staff Profile & Availability`
          : "Staff Profile & Availability"
      }
      size="xl"
      footer={
        <div className="flex items-center justify-end">
          <Button type="button" variant="outline" size="sm" onClick={onClose}>
            Close
          </Button>
        </div>
      }
    >
      <Tabs
        tabs={tabs}
        value={activeTab}
        onChange={(nextTab) => setActiveTab(nextTab as ProfileTabId)}
        variant="underline"
        ariaLabel={`Profile sections for ${staffMember.fullName}`}
      />
    </Modal>
  )
}

export default StaffProfileModal

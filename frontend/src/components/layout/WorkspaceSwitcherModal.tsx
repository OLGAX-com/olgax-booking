import type {
  BusinessRole,
  WorkspaceSummary,
} from "../../contexts/workspaceContextStore"
import Button from "../ui/Button"
import Modal from "../ui/Modal"

export interface WorkspaceSwitcherModalProps {
  isOpen: boolean
  onClose: () => void
  workspaces: WorkspaceSummary[]
  activeWorkspaceId: string
  onSelectWorkspace: (workspaceId: string) => void
  onCreateWorkspace: () => void
}

function formatRoleLabel(role: BusinessRole): string {
  switch (role) {
    case "owner":
      return "Owner"
    case "admin":
      return "Admin"
    case "staff":
      return "Staff"
  }
}

function getWorkspaceInitials(workspace: WorkspaceSummary): string {
  if (workspace.initials && workspace.initials.trim()) {
    return workspace.initials.trim().slice(0, 2).toUpperCase()
  }

  const initials = workspace.name
    .trim()
    .split(/\s+/)
    .map((part) => part[0])
    .join("")
    .slice(0, 2)
    .toUpperCase()

  return initials || "WS"
}

/**
 * Multi-business workspace switcher modal matching Figma (D01a).
 * Displays accessible workspaces from WorkspaceContext and triggers workspace creation.
 */
function WorkspaceSwitcherModal({
  isOpen,
  onClose,
  workspaces,
  activeWorkspaceId,
  onSelectWorkspace,
  onCreateWorkspace,
}: WorkspaceSwitcherModalProps) {
  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title="Switch Business Workspace"
      description="Multi-business access • Select an active workspace"
      size="sm"
      className="max-w-lg"
      footer={
        <div className="flex w-full flex-wrap items-center justify-between gap-3">
          <Button
            variant="primary"
            size="md"
            icon={
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                add
              </span>
            }
            onClick={() => {
              onClose()
              onCreateWorkspace()
            }}
          >
            Create New Business Workspace
          </Button>

          <Button variant="outline" size="md" onClick={onClose}>
            Cancel
          </Button>
        </div>
      }
    >
      <div className="space-y-3">
        {workspaces.length === 0 ? (
          <div className="rounded-card border border-outline-variant/80 bg-surface-container-low/50 p-4 text-center text-sm text-on-surface-variant">
            No workspaces found for your account yet.
          </div>
        ) : (
          <ul className="space-y-2.5" role="list">
            {workspaces.map((workspace) => {
              const isCurrent = workspace.id === activeWorkspaceId
              const initials = getWorkspaceInitials(workspace)

              return (
                <li key={workspace.id}>
                  <button
                    type="button"
                    onClick={() => {
                      if (!isCurrent) {
                        onSelectWorkspace(workspace.id)
                      }
                      onClose()
                    }}
                    className={[
                      "flex w-full items-center justify-between gap-3 rounded-card border p-3.5 text-left transition-all duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
                      isCurrent
                        ? "border-primary bg-primary-soft/45"
                        : "border-outline-variant/80 bg-surface hover:border-primary-border hover:bg-surface-container-low/60",
                    ].join(" ")}
                  >
                    <div className="flex min-w-0 items-center gap-3">
                      <span
                        className={[
                          "flex size-10 shrink-0 items-center justify-center rounded-control text-sm font-semibold",
                          isCurrent
                            ? "bg-primary text-white"
                            : "bg-surface-container-low text-primary",
                        ].join(" ")}
                        aria-hidden="true"
                      >
                        {initials}
                      </span>

                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold text-on-surface">
                          {workspace.name}
                        </p>
                        <p className="truncate text-xs text-on-surface-variant">
                          {workspace.slug
                            ? `/${workspace.slug} • ${workspace.timeZone}`
                            : workspace.timeZone}
                        </p>
                      </div>
                    </div>

                    <div className="flex shrink-0 items-center gap-2">
                      <span className="rounded-full bg-surface-container-low px-2.5 py-0.5 text-xs font-medium text-on-surface">
                        {formatRoleLabel(workspace.role)}
                      </span>

                      {isCurrent ? (
                        <span className="rounded-full border border-primary-border bg-primary-soft px-2.5 py-0.5 text-xs font-semibold text-primary">
                          Current
                        </span>
                      ) : (
                        <span className="inline-flex items-center gap-1 text-xs font-semibold text-primary">
                          Switch
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "15px" }}
                            aria-hidden="true"
                          >
                            arrow_forward
                          </span>
                        </span>
                      )}
                    </div>
                  </button>
                </li>
              )
            })}
          </ul>
        )}

        <div className="rounded-control bg-surface-container-low/70 px-3.5 py-2.5 text-xs leading-relaxed text-on-surface-variant">
          Workspace membership and role permissions are validated server-side
          for each business workspace.
        </div>
      </div>
    </Modal>
  )
}

export default WorkspaceSwitcherModal


import type { HTMLAttributes } from "react"

export interface Workspace {
  id: string
  name: string
  initials?: string
}

interface WorkspaceSwitcherProps
  extends HTMLAttributes<HTMLDivElement> {
  workspaces: Workspace[]
  activeWorkspaceId: string
  onWorkspaceChange?: (workspaceId: string) => void
}

function WorkspaceSwitcher({
  workspaces,
  activeWorkspaceId,
  onWorkspaceChange,
  className = "",
  ...props
}: WorkspaceSwitcherProps) {
  const activeWorkspace = workspaces.find(
    (workspace) => workspace.id === activeWorkspaceId
  )

  return (
    <div
      className={className}
      style={{ width: "100%", minWidth: "280px" }}
      {...props}
    >
      <label
        htmlFor="workspace-switcher"
        className="mb-2 block text-sm font-medium text-on-surface-variant"
      >
        Current Workspace
      </label>

      <div className="flex w-full items-center gap-3 rounded-card border border-outline-variant bg-surface p-3">
        <div className="flex size-10 shrink-0 items-center justify-center rounded-control bg-primary text-sm font-semibold text-white">
          {activeWorkspace?.initials || "WS"}
        </div>

        <select
          id="workspace-switcher"
          value={activeWorkspaceId}
          onChange={(event) =>
            onWorkspaceChange?.(event.target.value)
          }
          disabled={workspaces.length === 0}
          className="block w-full min-w-0 flex-1 rounded-control border border-outline-variant bg-surface px-3 py-2 text-sm text-on-surface"
        >
          {workspaces.map((workspace) => (
            <option key={workspace.id} value={workspace.id}>
              {workspace.name}
            </option>
          ))}
        </select>
      </div>

      <p className="mt-2 text-xs text-on-surface-variant">
        Managing {activeWorkspace?.name ?? "No workspace selected"}
      </p>
    </div>
  )
}

export default WorkspaceSwitcher

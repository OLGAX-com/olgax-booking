import type { BusinessRole } from "../contexts/workspaceContextStore"

/**
 * Canonical workspace navigation section keys rendered in AppShell.
 */
export type WorkspaceSectionKey =
  | "dashboard"
  | "appointments"
  | "services"
  | "staff"
  | "customers"
  | "payments"
  | "notifications"
  | "analytics"
  | "members"
  | "settings"

/**
 * Roles permitted to manage business-wide configuration, catalog, customers,
 * payments, analytics, and team membership (aligned with backend D2 matrix).
 */
export const OWNER_ADMIN_ROLES: readonly BusinessRole[] = ["owner", "admin"]

/**
 * All active workspace membership roles.
 */
export const ALL_WORKSPACE_ROLES: readonly BusinessRole[] = [
  "owner",
  "admin",
  "staff",
]

/**
 * Maps each workspace section to the business roles allowed to navigate to it.
 *
 * - Owner / Admin: full business control across all 10 sections.
 * - Staff: scoped strictly to their own Dashboard, Appointments, and Notifications.
 */
const SECTION_ALLOWED_ROLES: Record<
  WorkspaceSectionKey,
  readonly BusinessRole[]
> = {
  dashboard: ALL_WORKSPACE_ROLES,
  appointments: ALL_WORKSPACE_ROLES,
  notifications: ALL_WORKSPACE_ROLES,
  services: OWNER_ADMIN_ROLES,
  staff: OWNER_ADMIN_ROLES,
  customers: OWNER_ADMIN_ROLES,
  payments: OWNER_ADMIN_ROLES,
  analytics: OWNER_ADMIN_ROLES,
  members: OWNER_ADMIN_ROLES,
  settings: OWNER_ADMIN_ROLES,
}

export function isOwnerOrAdmin(role?: BusinessRole | null): boolean {
  return role === "owner" || role === "admin"
}

export function isWorkspaceSectionKey(
  value: string,
): value is WorkspaceSectionKey {
  return Object.prototype.hasOwnProperty.call(SECTION_ALLOWED_ROLES, value)
}

/**
 * Returns true when the given role is allowed to access the workspace section.
 * Fails closed when role is unknown/missing so restricted nav items never flash.
 */
export function canAccessWorkspaceSection(
  section: WorkspaceSectionKey,
  role?: BusinessRole | null,
): boolean {
  if (!role) {
    return false
  }

  return SECTION_ALLOWED_ROLES[section].includes(role)
}

import type { BusinessRole } from "../../contexts/workspaceContextStore"
import { apiClient } from "../../lib/apiClient"

export type MemberStatus = "active" | "suspended" | "revoked"

export interface Member {
  membershipId: string
  userId: string
  fullName: string
  email: string
  role: BusinessRole
  status: MemberStatus
  joinedAtUtc: string
  revokedAtUtc: string | null
}

const path = (businessId: string) =>
  `/api/v1/businesses/${encodeURIComponent(businessId)}/members`

// The last-owner guard and search must include members outside the visible page.
export async function listMembers(businessId: string, signal: AbortSignal) {
  const members: Member[] = []
  for (let page = 1; ; page++) {
    const result = await apiClient.get<{ items: Member[]; totalPages: number }>(
      `${path(businessId)}?page=${page}&pageSize=100`, { signal },
    )
    members.push(...result.items)
    if (page >= result.totalPages) return members
  }
}

export function updateMember(businessId: string, member: Member, change: Partial<Pick<Member, "role" | "status">>) {
  return apiClient.patch<Member>(`${path(businessId)}/${member.membershipId}`, change)
}

export function revokeMember(businessId: string, member: Member) {
  return apiClient.delete(`${path(businessId)}/${member.membershipId}`)
}

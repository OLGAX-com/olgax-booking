import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import type { BusinessDashboardOverview } from "../types"

interface WorkspaceExperienceCardProps {
  data: BusinessDashboardOverview
  onManagePolicies?: () => void
}

function StudioIllustration() {
  return (
    <svg
      viewBox="0 0 220 132"
      className="h-28 w-full shrink-0 rounded-xl border border-stone-200/70 bg-stone-100 sm:w-52"
      role="img"
      aria-label="Workspace studio illustration"
    >
      <defs>
        <linearGradient id="olgaxStudioWall" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#F5F2EB" />
          <stop offset="100%" stopColor="#E6DFD3" />
        </linearGradient>
        <linearGradient id="olgaxArchGlow" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#FFFFFF" stopOpacity="0.9" />
          <stop offset="100%" stopColor="#EDE6DA" stopOpacity="0.8" />
        </linearGradient>
      </defs>

      <rect width="220" height="132" fill="url(#olgaxStudioWall)" />
      {/* Warm architectural arches matching serene studio theme */}
      <path d="M 16 112 V 56 A 26 26 0 0 1 68 56 V 112 Z" fill="url(#olgaxArchGlow)" />
      <path d="M 84 112 V 44 A 26 26 0 0 1 136 44 V 112 Z" fill="#FAF8F4" stroke="#DED6C8" strokeWidth="1.5" />
      <path d="M 152 112 V 56 A 26 26 0 0 1 204 56 V 112 Z" fill="url(#olgaxArchGlow)" />

      {/* Floor & subtle center counter */}
      <rect x="0" y="106" width="220" height="26" fill="#DDD3C4" />
      <rect x="78" y="84" width="64" height="24" rx="4" fill="#C7B299" />
      <rect x="82" y="80" width="56" height="5" rx="2" fill="#E9E0D3" />

      {/* Accent botanical & mirror detail */}
      <circle cx="110" cy="60" r="14" fill="#D9F0EC" stroke="#0F766E" strokeWidth="1.5" />
      <ellipse cx="42" cy="94" rx="7" ry="12" fill="#6B8E78" />
      <rect x="38" y="102" width="8" height="8" rx="1.5" fill="#B59B7C" />
      <ellipse cx="178" cy="96" rx="6" ry="10" fill="#6B8E78" />
      <rect x="174" y="102" width="8" height="8" rx="1.5" fill="#B59B7C" />
    </svg>
  )
}

function WorkspaceExperienceCard({
  data,
  onManagePolicies,
}: WorkspaceExperienceCardProps) {
  const isOwnerOrAdmin =
    data.viewerRole === "Owner" || data.viewerRole === "Admin"

  const pendingNote =
    data.statusBreakdown.pending > 0
      ? `${data.statusBreakdown.pending} pending booking${data.statusBreakdown.pending === 1 ? "" : "s"} await confirmation.`
      : "All scheduled bookings are up to date."

  const serviceSummary = data.activeCounts
    ? `Operating ${data.activeCounts.services} active service${data.activeCounts.services === 1 ? "" : "s"} with ${data.activeCounts.staffMembers} team member${data.activeCounts.staffMembers === 1 ? "" : "s"} in ${data.businessTimeZone}.`
    : `Active schedule synced in ${data.businessTimeZone}.`

  return (
    <Card variant="outlined" padding="md" className="bg-surface">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex flex-col gap-4 sm:flex-row sm:items-center">
          <StudioIllustration />

          <div className="min-w-0 space-y-1.5">
            <div className="flex flex-wrap items-center gap-2">
              <Badge variant="info">{data.businessName}</Badge>
              <span className="text-xs font-medium text-on-surface-variant">
                Client Flow &amp; Schedule Note
              </span>
            </div>

            <h3 className="text-base font-semibold text-on-surface">
              Keep Every Session Smooth &amp; Guest-Ready
            </h3>

            <p className="max-w-2xl text-xs leading-relaxed text-on-surface-variant sm:text-sm">
              {serviceSummary} {pendingNote}
            </p>
          </div>
        </div>

        {isOwnerOrAdmin && onManagePolicies && (
          <div className="shrink-0">
            <Button variant="outline" size="sm" onClick={onManagePolicies}>
              Review Policies
            </Button>
          </div>
        )}
      </div>
    </Card>
  )
}

export default WorkspaceExperienceCard

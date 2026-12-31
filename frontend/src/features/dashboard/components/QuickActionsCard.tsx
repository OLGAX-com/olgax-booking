import shareIcon from "../assets/share.svg?no-inline"
import staffIcon from "../assets/staff.svg?no-inline"
import serviceIcon from "../assets/service.svg?no-inline"
import appointmentIcon from "../assets/appointment.svg?no-inline"
import Card from "../../../components/ui/Card"

interface QuickActionItem {
  key: string
  title: string
  description: string
  icon: string
  onClick?: () => void
}

interface QuickActionsCardProps {
  onCreateAppointment?: () => void
  onAddService?: () => void
  onAddStaffMember?: () => void
  onShareBookingPage?: () => void
}

/**
 * Renders Owner/Admin shortcut actions for common setup and booking flows.
 */
function QuickActionsCard({
  onCreateAppointment,
  onAddService,
  onAddStaffMember,
  onShareBookingPage,
}: QuickActionsCardProps) {
  const actions: readonly QuickActionItem[] = [
    {
      key: "create-appointment",
      title: "Create Appointment",
      description: "Create a booking manually",
      icon: appointmentIcon,
      onClick: onCreateAppointment,
    },
    {
      key: "add-service",
      title: "Add Service",
      description: "Add a bookable service",
      icon: serviceIcon,
      onClick: onAddService,
    },
    {
      key: "add-staff",
      title: "Add Staff Member",
      description: "Add a team member",
      icon: staffIcon,
      onClick: onAddStaffMember,
    },
    {
      key: "share-booking-page",
      title: "Share Booking Page",
      description: "Copy public booking link",
      icon: shareIcon,
      onClick: onShareBookingPage,
    },
  ]

  return (
    <Card
      variant="elevated"
      padding="md"
      className="space-y-3.5 border border-outline-variant/60"
    >
      <div className="flex items-center justify-between gap-2">
        <h2 className="text-base font-semibold text-on-surface">
          Quick Actions
        </h2>
        <span
          aria-hidden="true"
          className="material-symbols-outlined text-[18px] text-on-surface-variant"
        >
          bolt
        </span>
      </div>

      <div className="space-y-2">
        {actions.map((action) => (
          <button
            key={action.key}
            type="button"
            disabled={!action.onClick}
            onClick={action.onClick}
            className="group flex w-full items-center justify-between gap-3 rounded-control border border-outline-variant/80 bg-surface px-3 py-2.5 text-left transition-all duration-200 hover:border-primary/35 hover:bg-primary-soft/50 focus-visible:ring-2 focus-visible:ring-primary hover:shadow-xs disabled:cursor-default disabled:opacity-75"
          >
            <div className="flex min-w-0 items-center gap-3">
              <span
                aria-hidden="true"
                className="flex size-9 shrink-0 items-center justify-center rounded-control bg-surface-container-low transition-colors group-hover:bg-primary-soft"
              >
                <img alt="" src={action.icon} />
              </span>

              <span className="min-w-0">
                <span className="block text-sm font-medium text-on-surface">
                  {action.title}
                </span>
                <span className="block truncate text-xs text-on-surface-variant">
                  {action.description}
                </span>
              </span>
            </div>

            <span
              aria-hidden="true"
              className="material-symbols-outlined shrink-0 text-[18px] text-on-surface-variant transition-transform duration-200 group-hover:translate-x-0.5 group-hover:text-primary"
            >
              chevron_right
            </span>
          </button>
        ))}
      </div>
    </Card>
  )
}

export default QuickActionsCard

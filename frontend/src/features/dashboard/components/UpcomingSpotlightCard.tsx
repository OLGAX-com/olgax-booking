import AppointmentCard from "../../../components/ui/AppointmentCard"
import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import EmptyState from "../../../components/ui/EmptyState"
import { getPaymentStatusMeta, mapAppointmentStatusToUi } from "../mappers"
import type { DashboardAppointmentItem } from "../types"

interface UpcomingSpotlightCardProps {
  appointment?: DashboardAppointmentItem | null
  onViewAppointment?: (appointmentId: string) => void
}

/**
 * Highlights the next upcoming appointment using the shared `AppointmentCard`
 * and displays its aggregate payment status (`D4`).
 */
function UpcomingSpotlightCard({
  appointment,
  onViewAppointment,
}: UpcomingSpotlightCardProps) {
  const paymentMeta = appointment
    ? getPaymentStatusMeta(appointment.paymentStatus)
    : null

  return (
    <Card
      variant="elevated"
      padding="md"
      className="space-y-4 border border-primary-border/60 bg-linear-to-bl from-primary-soft/80 via-surface to-surface"
    >
      <div className="flex items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <span
            aria-hidden="true"
            className="flex size-7 items-center justify-center rounded-control bg-primary/10 text-primary"
          >
            <span className="material-symbols-outlined text-[16px]">
              upcoming
            </span>
          </span>
          <h2 className="text-xs font-semibold uppercase tracking-wider text-primary">
            Upcoming Spotlight
          </h2>
        </div>
        {paymentMeta && (
          <Badge variant={paymentMeta.variant} size="sm" dot>
            {paymentMeta.label}
          </Badge>
        )}
      </div>

      {!appointment ? (
        <EmptyState
          size="sm"
          iconName="schedule"
          title="No upcoming appointment"
          description="Your next scheduled booking will be highlighted here."
        />
      ) : (
        <AppointmentCard
          id={appointment.id}
          customerName={appointment.customerName}
          date={appointment.dateLabel}
          startTime={appointment.startTime}
          endTime={appointment.endTime}
          status={mapAppointmentStatusToUi(appointment.status)}
          totalAmount={appointment.totalAmount?.amount}
          currency={appointment.totalAmount?.currency}
          notes={
            appointment.isGuest
              ? `Guest · ${appointment.referenceCode}`
              : appointment.referenceCode
          }
          services={appointment.services.map((line) => ({
            name: line.serviceName,
            staffName: line.staffName ?? undefined,
          }))}
          onView={onViewAppointment}
        />
      )}
    </Card>
  )
}

export default UpcomingSpotlightCard

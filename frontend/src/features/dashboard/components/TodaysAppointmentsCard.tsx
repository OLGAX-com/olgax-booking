import InitialsAvatar from "../../../components/ui/InitialsAvatar"
import AppointmentStatus from "../../../components/ui/AppointmentStatus"
import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import DataTable from "../../../components/ui/DataTable"
import type { DataTableColumn } from "../../../components/ui/DataTable"
import EmptyState from "../../../components/ui/EmptyState"
import {
  formatAssignedStaffSummary,
  formatServiceSummary,
  mapAppointmentStatusToUi,
} from "../mappers"
import type { DashboardAppointmentItem } from "../types"

interface TodaysAppointmentsCardProps {
  appointments: readonly DashboardAppointmentItem[]
  onViewAll?: () => void
  onSelectAppointment?: (appointmentId: string) => void
  onCreateAppointment?: () => void
}

/**
 * Displays today's upcoming appointments inside `DataTable` using shared
 * customer avatars, staff chips, status badges, and an explicit `EmptyState`.
 */
function TodaysAppointmentsCard({
  appointments,
  onViewAll,
  onSelectAppointment,
  onCreateAppointment,
}: TodaysAppointmentsCardProps) {
  const columns: readonly DataTableColumn<DashboardAppointmentItem>[] = [
    {
      id: "time",
      header: "Time",
      cell: (row) => (
        <span className="whitespace-nowrap text-xs font-medium tabular-nums text-on-surface-variant">
          {row.startTime}
          {row.endTime && <span className="block font-normal">– {row.endTime}</span>}
        </span>
      ),
    },
    {
      id: "customer",
      header: "Customer",
      minWidth: "160px",
      cell: (row) => (
        <div className="flex min-w-0 items-center gap-2.5">
          <InitialsAvatar name={row.customerName} />
          <span className="truncate text-sm font-medium text-on-surface">
            {row.customerName}
          </span>
        </div>
      ),
    },
    {
      id: "service",
      header: "Service & staff",
      cell: (row) => (
        <div className="min-w-28 break-words">
          <p className="line-clamp-1 text-sm">{formatServiceSummary(row.services)}</p>
          <p className="text-xs text-on-surface-variant">
            {formatAssignedStaffSummary(row.services)}
          </p>
        </div>
      ),
    },
    {
      id: "status",
      header: "Status",
      cell: (row) => (
        <AppointmentStatus
          status={mapAppointmentStatusToUi(row.status)}
          size="sm"
        />
      ),
    },
  ]

  return (
    <Card
      variant="elevated"
      padding="md"
      className="space-y-4 border border-outline-variant/60"
    >
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2.5">
          <span
            aria-hidden="true"
            className="flex size-8 items-center justify-center rounded-control bg-primary/10 text-primary"
          >
            <span className="material-symbols-outlined text-[18px]">
              calendar_month
            </span>
          </span>
          <h2 className="text-base font-semibold text-on-surface">
            Today&apos;s Appointments
          </h2>
          <Badge variant="default" size="sm" className="tabular-nums">
            {appointments.length} Total
          </Badge>
        </div>

        {onViewAll && (
          <Button variant="outline" size="sm" onClick={onViewAll}>
            View all appointments →
          </Button>
        )}
      </div>

      {appointments.length === 0 ? (
        <EmptyState
          size="sm"
          iconName="event_available"
          title="No appointments scheduled today"
          description="Upcoming bookings for the selected date will appear here."
          actionLabel={onCreateAppointment ? "Create Appointment" : undefined}
          onAction={onCreateAppointment}
        />
      ) : (
        <DataTable
          columns={columns}
          data={appointments}
          getRowKey={(row) => row.id}
          ariaLabel="Today's appointments"
          onRowClick={
            onSelectAppointment ? (row) => onSelectAppointment(row.id) : undefined
          }
        />
      )}
    </Card>
  )
}

export default TodaysAppointmentsCard

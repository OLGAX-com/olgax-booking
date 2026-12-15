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
  getInitials,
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
      minWidth: "145px",
      cell: (row) => (
        <span className="whitespace-nowrap text-xs font-medium tabular-nums text-on-surface-variant">
          {row.endTime ? `${row.startTime} – ${row.endTime}` : row.startTime}
        </span>
      ),
    },
    {
      id: "customer",
      header: "Customer",
      minWidth: "160px",
      cell: (row) => (
        <div className="flex min-w-0 items-center gap-2.5">
          <span
            aria-hidden="true"
            className="flex size-7 shrink-0 items-center justify-center rounded-full bg-surface-container-low text-[11px] font-semibold text-primary"
          >
            {getInitials(row.customerName)}
          </span>
          <span className="truncate text-sm font-medium text-on-surface">
            {row.customerName}
          </span>
        </div>
      ),
    },
    {
      id: "service",
      header: "Service",
      minWidth: "170px",
      cell: (row) => (
        <span className="line-clamp-1 text-sm text-on-surface-variant">
          {formatServiceSummary(row.services)}
        </span>
      ),
    },
    {
      id: "staff",
      header: "Staff Member",
      minWidth: "140px",
      cell: (row) => (
        <span className="inline-flex items-center rounded-control border border-outline-variant/80 bg-surface-container-low/60 px-2.5 py-0.5 text-xs font-medium text-on-surface">
          {formatAssignedStaffSummary(row.services)}
        </span>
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

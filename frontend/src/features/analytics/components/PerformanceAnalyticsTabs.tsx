import Badge from "../../../components/ui/Badge"
import Card from "../../../components/ui/Card"
import DataTable, { type DataTableColumn } from "../../../components/ui/DataTable"
import EmptyState from "../../../components/ui/EmptyState"
import { formatCurrency } from "../../../lib/format"
import type {
  ServicePerformanceAnalyticsResponse,
  ServicePerformanceItem,
  StaffPerformanceAnalyticsResponse,
  StaffPerformanceItem,
} from "../types"

function formatDurationMinutes(totalMinutes: number): string {
  const hours = Math.floor(totalMinutes / 60)
  const minutes = totalMinutes % 60
  if (hours === 0) {
    return `${minutes}m`
  }
  return minutes === 0 ? `${hours}h` : `${hours}h ${minutes}m`
}

interface SummaryTile {
  label: string
  value: string
}

function PerformanceSummaryStrip({ tiles }: { tiles: SummaryTile[] }) {
  return (
    <div className="grid gap-4 sm:grid-cols-3">
      {tiles.map((tile) => (
        <Card key={tile.label} padding="md">
          <p className="text-xs font-medium uppercase tracking-wide text-on-surface-variant">
            {tile.label}
          </p>
          <p className="mt-2 text-2xl font-bold tabular-nums text-on-surface">
            {tile.value}
          </p>
        </Card>
      ))}
    </div>
  )
}

export function ServicePerformanceTab({
  data,
  loading = false,
}: {
  data: ServicePerformanceAnalyticsResponse
  loading?: boolean
}) {
  const columns: DataTableColumn<ServicePerformanceItem>[] = [
    {
      id: "service",
      header: "Service",
      accessorKey: "serviceName",
      sortable: true,
      cell: (row) => (
        <div className="flex items-center gap-2">
          <span className="font-medium text-on-surface">{row.serviceName}</span>
          {!row.isCatalogActive && <Badge variant="default">Archived</Badge>}
        </div>
      ),
    },
    {
      id: "bookings",
      header: "Bookings",
      accessorKey: "bookingCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums font-medium">{row.bookingCount}</span>
      ),
    },
    {
      id: "completed",
      header: "Completed",
      accessorKey: "completedCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-success">{row.completedCount}</span>
      ),
    },
    {
      id: "cancellations",
      header: "Cancel / No-Show",
      accessorFn: (row) => row.cancelledCount + row.noShowCount,
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface-variant">
          {row.cancelledCount} / {row.noShowCount}
        </span>
      ),
    },
    {
      id: "completionRate",
      header: "Completion",
      accessorKey: "completionRatePercent",
      align: "right",
      sortable: true,
      cell: (row) => (
        <Badge
          variant={
            row.completionRatePercent >= 80
              ? "success"
              : row.completionRatePercent >= 50
                ? "warning"
                : "default"
          }
        >
          {row.completionRatePercent.toFixed(1)}%
        </Badge>
      ),
    },
    {
      id: "duration",
      header: "Booked Time",
      accessorKey: "totalDurationMinutes",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface-variant">
          {formatDurationMinutes(row.totalDurationMinutes)}
        </span>
      ),
    },
    {
      id: "value",
      header: "Snapshot Value",
      accessorKey: "bookedSnapshotValue",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="font-semibold tabular-nums text-on-surface">
          {formatCurrency(row.bookedSnapshotValue, { currency: row.currency })}
        </span>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      <PerformanceSummaryStrip
        tiles={[
          { label: "Services Booked", value: String(data.totalServicesTracked) },
          { label: "Service Lines", value: String(data.totalServiceLines) },
          {
            label: "Booked Snapshot Value",
            value: formatCurrency(data.totalBookedSnapshotValue, {
              currency: data.currency,
            }),
          },
        ]}
      />

      <Card padding="md">
        <div className="mb-4">
          <h3 className="text-base font-semibold text-on-surface">
            Service Performance Breakdown
          </h3>
          <p className="text-xs text-on-surface-variant">
            Uses booking-time service name and unit price snapshots so
            historical totals stay accurate even after catalog price updates.
          </p>
        </div>

        {data.items.length === 0 ? (
          <EmptyState
            title="No service bookings found"
            description="No appointment service lines match the selected date range."
          />
        ) : (
          <DataTable
            columns={columns}
            data={data.items}
            getRowKey={(row) => `${row.serviceId}-${row.serviceName}`}
            loading={loading}
            ariaLabel="Service performance table"
          />
        )}
      </Card>
    </div>
  )
}

export function StaffPerformanceTab({
  data,
  loading = false,
}: {
  data: StaffPerformanceAnalyticsResponse
  loading?: boolean
}) {
  const columns: DataTableColumn<StaffPerformanceItem>[] = [
    {
      id: "staff",
      header: "Staff Member",
      accessorKey: "staffName",
      sortable: true,
      cell: (row) => (
        <div className="flex flex-wrap items-center gap-2">
          <div>
            <p className="font-medium text-on-surface">{row.staffName}</p>
            {row.jobTitle && (
              <p className="text-xs text-on-surface-variant">{row.jobTitle}</p>
            )}
          </div>
          {!row.isActive && <Badge variant="default">Inactive</Badge>}
        </div>
      ),
    },
    {
      id: "appointments",
      header: "Appointments",
      accessorKey: "uniqueAppointmentCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums font-medium">
          {row.uniqueAppointmentCount}
        </span>
      ),
    },
    {
      id: "lines",
      header: "Service Lines",
      accessorKey: "assignedServiceLineCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface-variant">
          {row.assignedServiceLineCount}
        </span>
      ),
    },
    {
      id: "completed",
      header: "Completed",
      accessorKey: "completedCount",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-success">{row.completedCount}</span>
      ),
    },
    {
      id: "cancellations",
      header: "Cancel / No-Show",
      accessorFn: (row) => row.cancelledCount + row.noShowCount,
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface-variant">
          {row.cancelledCount} / {row.noShowCount}
        </span>
      ),
    },
    {
      id: "completionRate",
      header: "Completion",
      accessorKey: "completionRatePercent",
      align: "right",
      sortable: true,
      cell: (row) => (
        <Badge
          variant={
            row.completionRatePercent >= 80
              ? "success"
              : row.completionRatePercent >= 50
                ? "warning"
                : "default"
          }
        >
          {row.completionRatePercent.toFixed(1)}%
        </Badge>
      ),
    },
    {
      id: "minutes",
      header: "Scheduled Time",
      accessorKey: "totalScheduledMinutes",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="tabular-nums text-on-surface-variant">
          {formatDurationMinutes(row.totalScheduledMinutes)}
        </span>
      ),
    },
    {
      id: "value",
      header: "Booked Value",
      accessorKey: "bookedSnapshotValue",
      align: "right",
      sortable: true,
      cell: (row) => (
        <span className="font-semibold tabular-nums text-on-surface">
          {formatCurrency(row.bookedSnapshotValue, { currency: row.currency })}
        </span>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      <PerformanceSummaryStrip
        tiles={[
          { label: "Active & Historical Staff", value: String(data.totalStaffTracked) },
          { label: "Assigned Service Lines", value: String(data.totalServiceLines) },
          {
            label: "Booked Snapshot Value",
            value: formatCurrency(data.totalBookedSnapshotValue, {
              currency: data.currency,
            }),
          },
        ]}
      />

      <Card padding="md">
        <div className="mb-4">
          <h3 className="text-base font-semibold text-on-surface">
            Staff Performance Summary
          </h3>
          <p className="text-xs text-on-surface-variant">
            Aggregates appointments and service line value per assigned staff
            member, preserving deactivated staff history.
          </p>
        </div>

        {data.items.length === 0 ? (
          <EmptyState
            title="No staff activity found"
            description="No assigned service lines match the selected date range."
          />
        ) : (
          <DataTable
            columns={columns}
            data={data.items}
            getRowKey={(row) => row.staffMemberId}
            loading={loading}
            ariaLabel="Staff performance table"
          />
        )}
      </Card>
    </div>
  )
}

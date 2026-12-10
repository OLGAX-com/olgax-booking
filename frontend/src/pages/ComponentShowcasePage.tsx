
import Button from "../components/ui/Button"
import Input from "../components/ui/Input"
import Textarea from "../components/ui/Textarea"
import Select from "../components/ui/Select"
import Checkbox from "../components/ui/Checkbox"
import Badge from "../components/ui/Badge"
import Card from "../components/ui/Card"
import Divider from "../components/ui/Divider"
import { useEffect, useRef, useState } from "react"
import type { FormEvent } from "react"
import AppSidebar from "../components/layout/AppSidebar"
import type { SidebarItem } from "../components/layout/AppSidebar"
import AppHeader from "../components/layout/AppHeader"
import WorkspaceSwitcher from "../components/layout/WorkspaceSwitcher"
import type { Workspace } from "../components/layout/WorkspaceSwitcher"
import PageHeader from "../components/layout/PageHeader"
import PageContainer from "../components/layout/PageContainer"
import DataTable from "../components/ui/DataTable"
import type {
  DataTableColumn,
  DataTableSortState,
} from "../components/ui/DataTable"
import Modal from "../components/ui/Modal"
import type { ModalSize } from "../components/ui/Modal"
import ConfirmationDialog from "../components/ui/ConfirmationDialog"
import DropdownMenu from "../components/ui/DropdownMenu"
import type { DropdownMenuEntry } from "../components/ui/DropdownMenu"
import Toast from "../components/ui/Toast"
import type {
  ToastAction,
  ToastPosition,
  ToastVariant,
} from "../components/ui/Toast"
import Alert from "../components/ui/Alert"
import LoadingState from "../components/ui/LoadingState"
import EmptyState from "../components/ui/EmptyState"
import Pagination from "../components/ui/Pagination"
import Tabs from "../components/ui/Tabs"
import type { TabItem } from "../components/ui/Tabs"
import ServiceCard from "../components/ui/ServiceCard"
import type { ServiceCardStatus } from "../components/ui/ServiceCard"
import StaffCard from "../components/ui/StaffCard"
import type { StaffCardStatus } from "../components/ui/StaffCard"
import TimeSlot from "../components/ui/TimeSlot"
import AppointmentCard from "../components/ui/AppointmentCard"
import type {
  AppointmentCardService,
  AppointmentCardStatus,
} from "../components/ui/AppointmentCard"
import AppointmentStatusBadge from "../components/ui/AppointmentStatus"
import type { AppointmentStatusType } from "../components/ui/AppointmentStatus"
import BookingSummary from "../components/ui/BookingSummary"
import type { BookingSummaryService } from "../components/ui/BookingSummary"
import PaymentSummary from "../components/ui/PaymentSummary"

type AppointmentStatus =
  | "confirmed"
  | "pending"
  | "in_progress"
  | "completed"
  | "cancelled"

interface AppointmentRecord {
  id: string
  customerName: string
  customerEmail: string
  service: string
  scheduledAt: string
  formattedDate: string
  staffMember: string
  price: number
  status: AppointmentStatus
}

const appointmentStatusMeta: Record<
  AppointmentStatus,
  {
    label: string
    variant: "default" | "success" | "warning" | "error" | "info"
  }
> = {
  confirmed: { label: "Confirmed", variant: "success" },
  pending: { label: "Pending", variant: "warning" },
  in_progress: { label: "In Progress", variant: "info" },
  completed: { label: "Completed", variant: "default" },
  cancelled: { label: "Cancelled", variant: "error" },
}

const sampleAppointments: AppointmentRecord[] = [
  {
    id: "apt-1001",
    customerName: "Sarah Jenkins",
    customerEmail: "sarah.j@example.com",
    service: "Haircut & Styling",
    scheduledAt: "2026-11-30T09:30:00Z",
    formattedDate: "Nov 30, 2026 · 09:30 AM",
    staffMember: "Maya Lin",
    price: 65,
    status: "confirmed",
  },
  {
    id: "apt-1002",
    customerName: "Daniel Carter",
    customerEmail: "d.carter@example.com",
    service: "Deep Tissue Massage",
    scheduledAt: "2026-11-30T11:00:00Z",
    formattedDate: "Nov 30, 2026 · 11:00 AM",
    staffMember: "Liam Brooks",
    price: 110,
    status: "in_progress",
  },
  {
    id: "apt-1003",
    customerName: "Nadia Patel",
    customerEmail: "nadia.patel@example.com",
    service: "Skin Consultation",
    scheduledAt: "2026-11-30T13:15:00Z",
    formattedDate: "Nov 30, 2026 · 01:15 PM",
    staffMember: "Elena Vance",
    price: 85,
    status: "pending",
  },
  {
    id: "apt-1004",
    customerName: "Omar Hassan",
    customerEmail: "omar.h@example.com",
    service: "Beard Grooming",
    scheduledAt: "2026-12-01T10:00:00Z",
    formattedDate: "Dec 01, 2026 · 10:00 AM",
    staffMember: "Maya Lin",
    price: 40,
    status: "completed",
  },
  {
    id: "apt-1005",
    customerName: "Chloe Bennett",
    customerEmail: "chloe.b@example.com",
    service: "Full Color Treatment",
    scheduledAt: "2026-12-01T14:30:00Z",
    formattedDate: "Dec 01, 2026 · 02:30 PM",
    staffMember: "Elena Vance",
    price: 145,
    status: "cancelled",
  },
  {
    id: "apt-1006",
    customerName: "Lucas Meyer",
    customerEmail: "lucas.m@example.com",
    service: "Express Facial",
    scheduledAt: "2026-12-02T16:00:00Z",
    formattedDate: "Dec 02, 2026 · 04:00 PM",
    staffMember: "Liam Brooks",
    price: 75,
    status: "confirmed",
  },
]

const appointmentColumns: DataTableColumn<AppointmentRecord>[] = [
  {
    id: "customer",
    header: "Customer",
    accessorKey: "customerName",
    sortable: true,
    minWidth: "190px",
    cell: (row) => (
      <div className="min-w-0">
        <p className="font-medium text-on-surface">{row.customerName}</p>
        <p className="text-xs text-on-surface-variant">{row.customerEmail}</p>
      </div>
    ),
  },
  {
    id: "service",
    header: "Service",
    accessorKey: "service",
    sortable: true,
    minWidth: "170px",
  },
  {
    id: "date",
    header: "Date",
    accessorKey: "scheduledAt",
    sortable: true,
    minWidth: "185px",
    cell: (row) => (
      <span className="whitespace-nowrap text-on-surface-variant">
        {row.formattedDate}
      </span>
    ),
  },
  {
    id: "staffMember",
    header: "Staff Member",
    accessorKey: "staffMember",
    sortable: true,
    minWidth: "150px",
  },
  {
    id: "price",
    header: "Price",
    accessorKey: "price",
    align: "right",
    width: "100px",
    sortable: true,
    cell: (row) => (
      <span className="font-medium tabular-nums">
        ${row.price.toFixed(2)}
      </span>
    ),
  },
  {
    id: "status",
    header: "Status",
    accessorKey: "status",
    align: "center",
    width: "145px",
    sortable: true,
    cell: (row) => {
      const statusInfo = appointmentStatusMeta[row.status]
      return (
        <Badge variant={statusInfo.variant} dot>
          {statusInfo.label}
        </Badge>
      )
    },
  },
]

interface DemoTimeSlot {
  id: string
  time: string
  endTime: string
  available?: boolean
  disabled?: boolean
}

const demoTimeSlots: DemoTimeSlot[] = [
  { id: "slot-0900", time: "09:00 AM", endTime: "09:45 AM" },
  { id: "slot-0945", time: "09:45 AM", endTime: "10:30 AM", available: false },
  { id: "slot-1030", time: "10:30 AM", endTime: "11:15 AM" },
  { id: "slot-1115", time: "11:15 AM", endTime: "12:00 PM" },
  { id: "slot-1300", time: "01:00 PM", endTime: "01:45 PM" },
  { id: "slot-1345", time: "01:45 PM", endTime: "02:30 PM", available: false },
  { id: "slot-1430", time: "02:30 PM", endTime: "03:15 PM" },
  { id: "slot-1515", time: "03:15 PM", endTime: "04:00 PM", disabled: true },
]

interface DemoAppointmentCardItem {
  id: string
  customerName: string
  customerImageUrl?: string
  customerImageAlt?: string
  services: readonly AppointmentCardService[]
  staffName?: string
  date: string
  startTime: string
  endTime?: string
  status: AppointmentCardStatus
  totalAmount?: number
  currency?: string
  notes?: string
}

const sarahAvatarDataUri =
  "data:image/svg+xml;utf8," +
  encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><defs><linearGradient id="b" x1="0%" y1="0%" x2="100%" y2="100%"><stop offset="0%" stop-color="#224E47"/><stop offset="100%" stop-color="#0F766E"/></linearGradient></defs><rect width="128" height="128" rx="64" fill="url(#b)"/><circle cx="64" cy="48" r="20" fill="#FFFFFF" fill-opacity="0.9"/><path d="M28 112c4-22 20-34 36-34s32 12 36 34" fill="#FFFFFF" fill-opacity="0.9"/></svg>'
  )

const staticDemoAppointments: DemoAppointmentCardItem[] = [
  {
    id: "apt-confirmed",
    customerName: "Sarah Jenkins",
    customerImageUrl: sarahAvatarDataUri,
    customerImageAlt: "Sarah Jenkins avatar",
    services: ["Haircut & Styling"],
    staffName: "Maya Lin",
    date: "Nov 30, 2026",
    startTime: "09:30 AM",
    endTime: "10:15 AM",
    status: "confirmed",
    totalAmount: 65,
    currency: "USD",
    notes: "Prefers warm water rinse and fringe trim.",
  },
  {
    id: "apt-pending",
    customerName: "Nimal Perera",
    services: [
      { name: "Initial Consultation", staffName: "Dr. Ruwan Silva" },
      { name: "Follow-up Therapy", staffName: "Kasun Perera" },
      { name: "Posture Assessment" },
    ],
    date: "Nov 30, 2026",
    startTime: "11:00 AM",
    endTime: "12:30 PM",
    status: "pending",
    totalAmount: 6000,
    currency: "LKR",
  },
  {
    id: "apt-completed",
    customerName: "Daniel Carter",
    services: ["Deep Tissue Massage"],
    staffName: "Liam Brooks",
    date: "Nov 29, 2026",
    startTime: "02:00 PM",
    endTime: "03:00 PM",
    status: "completed",
    totalAmount: 95,
    currency: "EUR",
    notes: "Focused on upper shoulder tension; follow-up booked next month.",
  },
  {
    id: "apt-cancelled",
    customerName: "Chloe Bennett",
    services: ["Full Color Treatment", "Blowout & Finish"],
    date: "Dec 01, 2026",
    startTime: "02:30 PM",
    status: "cancelled",
    totalAmount: 145,
    currency: "USD",
    notes: "Customer requested cancellation 24 hours before arrival.",
  },
  {
    id: "apt-noshow",
    customerName: "Lucas Meyer",
    services: ["Express Facial"],
    date: "Nov 28, 2026",
    startTime: "04:00 PM",
    endTime: "04:30 PM",
    status: "no-show",
  },
  {
    id: "apt-long",
    customerName: "Dr. Alexandrina Bartholomew-Montgomery III",
    services: [
      "Comprehensive Executive Architectural & Organizational Diagnostic Consultation",
      "Cross-Departmental Operational Readiness Workshop Session",
    ],
    staffName: "Dr. Tharindu Chamara Jayawardena",
    date: "Dec 03, 2026",
    startTime: "10:00 AM",
    endTime: "01:00 PM",
    status: "confirmed",
    totalAmount: 450,
    currency: "GBP",
    notes:
      "Multi-branch operational review covering room allocation, staff roster templates, and guest intake workflows across regional locations.",
  },
]

const initialInteractiveAppointments: DemoAppointmentCardItem[] = [
  {
    id: "apt-demo-1",
    customerName: "Amaya Fernando",
    services: ["Signature Haircut", "Botanical Scalp Treatment"],
    staffName: "Maya Lin",
    date: "Dec 02, 2026",
    startTime: "10:30 AM",
    endTime: "12:00 PM",
    status: "confirmed",
    totalAmount: 120,
    currency: "USD",
    notes: "Arriving 10 minutes early for patch check.",
  },
  {
    id: "apt-demo-2",
    customerName: "David Kalu",
    services: ["Laptop Thermal Service", "RAM Diagnostic Check"],
    date: "Dec 02, 2026",
    startTime: "03:00 PM",
    endTime: "04:00 PM",
    status: "pending",
    totalAmount: 4500,
    currency: "LKR",
  },
]

const allAppointmentStatuses: readonly AppointmentStatusType[] = [
  "pending",
  "confirmed",
  "completed",
  "cancelled",
  "no-show",
]

interface AppointmentStatusTableRow {
  id: string
  customerName: string
  serviceSummary: string
  schedule: string
  status: AppointmentStatusType
}

const appointmentStatusTableRows: AppointmentStatusTableRow[] = [
  {
    id: "st-1",
    customerName: "Nimal Perera",
    serviceSummary: "Initial Consultation",
    schedule: "Nov 30, 2026 · 11:00 AM",
    status: "pending",
  },
  {
    id: "st-2",
    customerName: "Sarah Jenkins",
    serviceSummary: "Haircut & Styling",
    schedule: "Nov 30, 2026 · 09:30 AM",
    status: "confirmed",
  },
  {
    id: "st-3",
    customerName: "Daniel Carter",
    serviceSummary: "Deep Tissue Massage",
    schedule: "Nov 29, 2026 · 02:00 PM",
    status: "completed",
  },
  {
    id: "st-4",
    customerName: "Chloe Bennett",
    serviceSummary: "Full Color Treatment",
    schedule: "Dec 01, 2026 · 02:30 PM",
    status: "cancelled",
  },
  {
    id: "st-5",
    customerName: "Lucas Meyer",
    serviceSummary: "Express Facial",
    schedule: "Nov 28, 2026 · 04:00 PM",
    status: "no-show",
  },
]

const appointmentStatusTableColumns: DataTableColumn<AppointmentStatusTableRow>[] =
  [
    {
      id: "customerName",
      header: "Customer",
      accessorKey: "customerName",
      minWidth: "150px",
    },
    {
      id: "serviceSummary",
      header: "Service",
      accessorKey: "serviceSummary",
      minWidth: "160px",
    },
    {
      id: "schedule",
      header: "Scheduled",
      accessorKey: "schedule",
      minWidth: "175px",
      cell: (row) => (
        <span className="whitespace-nowrap text-on-surface-variant">
          {row.schedule}
        </span>
      ),
    },
    {
      id: "status",
      header: "Status",
      accessorKey: "status",
      width: "145px",
      cell: (row) => <AppointmentStatusBadge status={row.status} size="sm" />,
    },
  ]

const singleBookingService: BookingSummaryService[] = [
  {
    id: "bs-1",
    name: "Signature Haircut & Blowout",
    durationMinutes: 60,
    unitPrice: 80,
    staffName: "Maya Lin",
  },
]

const multiStaffBookingServices: BookingSummaryService[] = [
  {
    id: "bs-m1",
    name: "Initial Diagnostic Consultation",
    durationMinutes: 45,
    unitPrice: 3500,
    staffName: "Dr. Ruwan Silva",
  },
  {
    id: "bs-m2",
    name: "Deep Tissue Recovery Therapy",
    durationMinutes: 60,
    unitPrice: 5500,
    staffName: "Liam Brooks",
  },
  {
    id: "bs-m3",
    name: "Follow-up Care Kit",
    durationMinutes: 15,
    unitPrice: 1200,
  },
]

const compactUnassignedBookingServices: BookingSummaryService[] = [
  {
    id: "bs-c1",
    name: "Express Facial",
    durationMinutes: 30,
    unitPrice: 45,
  },
  {
    id: "bs-c2",
    name: "Eyebrow Shaping",
    durationMinutes: 15,
    unitPrice: 20,
  },
]

const longNameBookingServices: BookingSummaryService[] = [
  {
    id: "bs-l1",
    name: "Comprehensive Multi-Departmental Operational Readiness & Scheduling Workshop",
    durationMinutes: 120,
    unitPrice: 300,
    staffName: "Dr. Tharindu Chamara Jayawardena",
  },
  {
    id: "bs-l2",
    name: "Post-Deployment Architecture & Staff Workflow Alignment Review",
    durationMinutes: 60,
    unitPrice: 150,
  },
]

const interactiveBookingServices: BookingSummaryService[] = [
  {
    id: "bs-i1",
    name: "Classic Manicure & Polish",
    durationMinutes: 45,
    unitPrice: 55,
    staffName: "Maya Lin",
  },
  {
    id: "bs-i2",
    name: "Hydrating Paraffin Finish",
    durationMinutes: 20,
    unitPrice: 25,
    staffName: "Heshani Wijesinghe",
  },
]

function ComponentShowcasePage() {
  const sidebarItems: SidebarItem[] = [
    { key: "dashboard", label: "Dashboard", icon: "dashboard" },
    { key: "appointments", label: "Appointments", icon: "calendar_month" },
    { key: "customers", label: "Customers", icon: "group" },
    { key: "services", label: "Services", icon: "design_services" },
    { key: "staff", label: "Staff", icon: "badge" },
    { key: "payments", label: "Payments", icon: "payments" },
    { key: "settings", label: "Settings", icon: "settings" },
    { key: "reports", label: "Reports", icon: "analytics", }
  ]

  const [activeItem, setActiveItem] = useState("dashboard")
  const handleSearch = () => {
  alert("Search button clicked!")
}

const handleNotifications = () => {
  alert("Notifications button clicked!")
}

const handleProfileClick = () => {
  alert("Profile button clicked!")
}

const workspaces: Workspace[] = [
  {
    id: "workspace-1",
    name: "Aakil's Studio",
    initials: "AS",
  },
  {
    id: "workspace-2",
    name: "Olgax Learning Center",
    initials: "OL",
  },
  {
    id: "workspace-3",
    name: "Tech Repair Hub",
    initials: "TR",
  },
]

const [activeWorkspaceId, setActiveWorkspaceId] = useState("workspace-1")
const [tableDemoMode, setTableDemoMode] = useState<
  "default" | "loading" | "empty"
>("default")
const [selectedAppointmentIds, setSelectedAppointmentIds] = useState<string[]>([])
const [appointmentSort, setAppointmentSort] =
  useState<DataTableSortState | null>(null)
const [lastClickedAppointment, setLastClickedAppointment] =
  useState<AppointmentRecord | null>(null)
const [isBasicModalOpen, setIsBasicModalOpen] = useState(false)
const [isFormModalOpen, setIsFormModalOpen] = useState(false)
const [isConfirmModalOpen, setIsConfirmModalOpen] = useState(false)
const [activeSizeModal, setActiveSizeModal] = useState<ModalSize | null>(null)
const [modalCustomerName, setModalCustomerName] = useState("")
const [modalCustomerEmail, setModalCustomerEmail] = useState("")
const [modalService, setModalService] = useState("haircut")
const [lastModalSubmission, setLastModalSubmission] = useState<string | null>(
  null
)

const handleFormModalSubmit = (event: FormEvent<HTMLFormElement>) => {
  event.preventDefault()

  const trimmedName = modalCustomerName.trim() || "Walk-in Customer"
  const trimmedEmail = modalCustomerEmail.trim() || "no-email@example.com"

  setLastModalSubmission(
    `Created booking for ${trimmedName} (${trimmedEmail}) — service: ${modalService}.`
  )
  setModalCustomerName("")
  setModalCustomerEmail("")
  setModalService("haircut")
  setIsFormModalOpen(false)
}

const [isNormalConfirmOpen, setIsNormalConfirmOpen] = useState(false)
const [isDangerConfirmOpen, setIsDangerConfirmOpen] = useState(false)
const [isLoadingConfirmOpen, setIsLoadingConfirmOpen] = useState(false)
const [isConfirmSubmitting, setIsConfirmSubmitting] = useState(false)
const [isDisabledConfirmOpen, setIsDisabledConfirmOpen] = useState(false)
const [isDangerAckChecked, setIsDangerAckChecked] = useState(false)
const [lastConfirmationMessage, setLastConfirmationMessage] = useState<
  string | null
>(null)
const confirmTimerRef = useRef<number | null>(null)

useEffect(() => {
  return () => {
    if (confirmTimerRef.current !== null) {
      window.clearTimeout(confirmTimerRef.current)
    }
  }
}, [])

const handleSimulatedAsyncConfirm = () => {
  if (confirmTimerRef.current !== null) {
    window.clearTimeout(confirmTimerRef.current)
  }

  setIsConfirmSubmitting(true)
  confirmTimerRef.current = window.setTimeout(() => {
    confirmTimerRef.current = null
    setIsConfirmSubmitting(false)
    setIsLoadingConfirmOpen(false)
    setLastConfirmationMessage(
      "Simulated async cancellation completed for appointment #apt-1002."
    )
  }, 1200)
}

const [lastDropdownAction, setLastDropdownAction] = useState<string | null>(
  null
)
const [lastRowTableEvent, setLastRowTableEvent] = useState<string | null>(null)
const [isControlledMenuOpen, setIsControlledMenuOpen] = useState(false)

const basicDropdownItems: DropdownMenuEntry[] = [
  {
    id: "view",
    label: "View appointment",
    onSelect: () => setLastDropdownAction("Selected: View appointment"),
  },
  {
    id: "edit",
    label: "Edit appointment",
    onSelect: () => setLastDropdownAction("Selected: Edit appointment"),
  },
  {
    id: "reschedule",
    label: "Reschedule",
    onSelect: () => setLastDropdownAction("Selected: Reschedule"),
  },
]

const richDropdownItems: DropdownMenuEntry[] = [
  {
    type: "label",
    id: "booking-section",
    label: "Appointment",
  },
  {
    id: "view-rich",
    label: "View appointment",
    shortcut: "V",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        visibility
      </span>
    ),
    onSelect: () =>
      setLastDropdownAction("Selected: View appointment (#apt-1001)"),
  },
  {
    id: "edit-rich",
    label: "Edit appointment",
    shortcut: "E",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        edit
      </span>
    ),
    onSelect: () =>
      setLastDropdownAction("Selected: Edit appointment (#apt-1001)"),
  },
  {
    id: "reschedule-rich",
    label: "Reschedule",
    shortcut: "R",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        event_repeat
      </span>
    ),
    onSelect: () => setLastDropdownAction("Selected: Reschedule (#apt-1001)"),
  },
  {
    id: "sms-disabled",
    label: "Send SMS reminder",
    disabled: true,
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        sms
      </span>
    ),
    onSelect: () => setLastDropdownAction("Disabled item should not fire"),
  },
  {
    type: "divider",
    id: "danger-divider",
  },
  {
    type: "label",
    id: "danger-section",
    label: "Danger Zone",
  },
  {
    id: "cancel-rich",
    label: "Cancel appointment",
    variant: "danger",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        event_busy
      </span>
    ),
    onSelect: () =>
      setLastDropdownAction("Danger action: Cancel appointment (#apt-1001)"),
  },
  {
    id: "delete-rich",
    label: "Delete appointment",
    shortcut: "⌫",
    variant: "danger",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        delete
      </span>
    ),
    onSelect: () =>
      setLastDropdownAction("Danger action: Delete appointment (#apt-1001)"),
  },
]

const rowActionColumns: DataTableColumn<AppointmentRecord>[] = [
  {
    id: "customer",
    header: "Customer",
    accessorKey: "customerName",
    minWidth: "160px",
  },
  {
    id: "service",
    header: "Service",
    accessorKey: "service",
    minWidth: "160px",
  },
  {
    id: "status",
    header: "Status",
    accessorKey: "status",
    align: "center",
    width: "140px",
    cell: (row) => {
      const statusInfo = appointmentStatusMeta[row.status]
      return (
        <Badge variant={statusInfo.variant} dot>
          {statusInfo.label}
        </Badge>
      )
    },
  },
  {
    id: "actions",
    header: "Actions",
    align: "right",
    width: "80px",
    cell: (row) => (
      <DropdownMenu
        align="end"
        triggerAriaLabel={`Actions for ${row.customerName}`}
        menuAriaLabel={`Appointment actions for ${row.customerName}`}
        trigger={
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "18px" }}
          >
            more_vert
          </span>
        }
        items={[
          {
            id: `${row.id}-view`,
            label: "View appointment",
            icon: (
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                visibility
              </span>
            ),
            onSelect: () =>
              setLastRowTableEvent(
                `Row menu: View appointment for ${row.customerName}`
              ),
          },
          {
            id: `${row.id}-edit`,
            label: "Edit appointment",
            icon: (
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                edit
              </span>
            ),
            onSelect: () =>
              setLastRowTableEvent(
                `Row menu: Edit appointment for ${row.customerName}`
              ),
          },
          {
            id: `${row.id}-reschedule`,
            label: "Reschedule",
            icon: (
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                event_repeat
              </span>
            ),
            onSelect: () =>
              setLastRowTableEvent(
                `Row menu: Reschedule for ${row.customerName}`
              ),
          },
          {
            type: "divider",
            id: `${row.id}-divider`,
          },
          {
            id: `${row.id}-cancel`,
            label: "Cancel appointment",
            variant: "danger",
            icon: (
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                event_busy
              </span>
            ),
            onSelect: () =>
              setLastRowTableEvent(
                `Row menu (danger): Cancel appointment for ${row.customerName}`
              ),
          },
          {
            id: `${row.id}-delete`,
            label: "Delete appointment",
            variant: "danger",
            icon: (
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "18px" }}
              >
                delete
              </span>
            ),
            onSelect: () =>
              setLastRowTableEvent(
                `Row menu (danger): Delete appointment for ${row.customerName}`
              ),
          },
        ]}
      />
    ),
  },
]

const [toastPosition, setToastPosition] = useState<ToastPosition>("top-right")
const [toastDemo, setToastDemo] = useState<{
  id: number
  isOpen: boolean
  variant: ToastVariant
  title?: string
  message: string
  duration: number
  showCloseButton: boolean
  action?: ToastAction
} | null>(null)
const [lastToastEvent, setLastToastEvent] = useState<string | null>(null)

const showDemoToast = (config: {
  variant: ToastVariant
  title?: string
  message: string
  duration: number
  showCloseButton?: boolean
  action?: ToastAction
}) => {
  setToastDemo((prev) => ({
    id: (prev?.id ?? 0) + 1,
    isOpen: true,
    variant: config.variant,
    title: config.title,
    message: config.message,
    duration: config.duration,
    showCloseButton: config.showCloseButton ?? true,
    action: config.action,
  }))
}

const [isDismissibleAlertVisible, setIsDismissibleAlertVisible] =
  useState(true)
const [lastAlertAction, setLastAlertAction] = useState<string | null>(null)
const [isFullPageLoadingPreview, setIsFullPageLoadingPreview] = useState(false)
const [lastEmptyStateAction, setLastEmptyStateAction] = useState<string | null>(
  null
)
const [basicPage, setBasicPage] = useState(1)
const [largePage, setLargePage] = useState(10)
const [summaryPage, setSummaryPage] = useState(1)
const [selectorPage, setSelectorPage] = useState(1)
const [selectorPageSize, setSelectorPageSize] = useState(10)
const [compactPage, setCompactPage] = useState(2)
const [tablePage, setTablePage] = useState(1)
const [tablePageSize, setTablePageSize] = useState(2)
const [narrowPage, setNarrowPage] = useState(1)

const paginatedAppointments = sampleAppointments.slice(
  (tablePage - 1) * tablePageSize,
  tablePage * tablePageSize
)

const [appointmentTab, setAppointmentTab] = useState("all")

const settingsUnderlineTabs: TabItem[] = [
  {
    id: "general",
    label: "General",
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        <p className="font-semibold text-on-surface">Workspace Identity</p>
        <p className="mt-1">
          Configure business name, public slug, contact email, and IANA time
          zone for Aakil&apos;s Studio.
        </p>
      </div>
    ),
  },
  {
    id: "working-hours",
    label: "Working Hours",
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        <p className="font-semibold text-on-surface">Weekly Opening Hours</p>
        <p className="mt-1">
          Mon–Fri: 09:00 AM – 06:00 PM · Sat: 10:00 AM – 04:00 PM · Sun: Closed.
        </p>
      </div>
    ),
  },
  {
    id: "booking-rules",
    label: "Booking Rules",
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        <p className="font-semibold text-on-surface">Scheduling Policies</p>
        <p className="mt-1">
          Minimum 2 hours advance notice, 15-minute transition buffer, and
          24-hour cancellation window.
        </p>
      </div>
    ),
  },
]

const appointmentPillsTabs: TabItem[] = [
  {
    id: "all",
    label: "All",
    badge: 128,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        Showing all <span className="font-semibold text-on-surface">128</span>{" "}
        appointments across Aakil&apos;s Studio.
      </div>
    ),
  },
  {
    id: "upcoming",
    label: "Upcoming",
    badge: 14,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        <span className="font-semibold text-on-surface">14</span> upcoming
        appointments scheduled for the next 7 days.
      </div>
    ),
  },
  {
    id: "completed",
    label: "Completed",
    badge: 102,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        <span className="font-semibold text-on-surface">102</span> completed
        appointments with preserved service snapshots.
      </div>
    ),
  },
  {
    id: "cancelled",
    label: "Cancelled",
    badge: 12,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        <span className="font-semibold text-on-surface">12</span> cancelled
        bookings with released staff time slots.
      </div>
    ),
  },
  {
    id: "archived",
    label: "Archived",
    disabled: true,
    badge: 0,
    content: (
      <div className="rounded-card border border-outline-variant p-4 text-sm">
        Archived bookings are currently disabled.
      </div>
    ),
  },
]

const staffContainedTabs: TabItem[] = [
  {
    id: "all-staff",
    label: "All",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        group
      </span>
    ),
    badge: 8,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        All 8 staff profiles registered in this business workspace.
      </div>
    ),
  },
  {
    id: "active-staff",
    label: "Active",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        verified_user
      </span>
    ),
    badge: 6,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        6 active staff members eligible for public and internal bookings.
      </div>
    ),
  },
  {
    id: "inactive-staff",
    label: "Inactive",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        person_off
      </span>
    ),
    badge: 2,
    content: (
      <div className="rounded-card border border-outline-variant bg-surface-container-low/40 p-4 text-sm text-on-surface-variant">
        2 inactive staff profiles excluded from new appointment slots.
      </div>
    ),
  },
]

const fullWidthAppointmentTabs: TabItem[] = [
  { id: "fw-all", label: "All" },
  { id: "fw-upcoming", label: "Upcoming" },
  { id: "fw-completed", label: "Completed" },
  { id: "fw-cancelled", label: "Cancelled" },
]

const verticalSettingsTabs: TabItem[] = [
  {
    id: "v-general",
    label: "General",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        tune
      </span>
    ),
    content: (
      <Card variant="outlined" padding="md">
        <h3 className="text-sm font-semibold text-on-surface">
          General Business Settings
        </h3>
        <p className="mt-1.5 text-sm text-on-surface-variant">
          Manage currency (USD), timezone (Asia/Colombo), and guest customer
          booking preferences.
        </p>
      </Card>
    ),
  },
  {
    id: "v-hours",
    label: "Working Hours",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        schedule
      </span>
    ),
    content: (
      <Card variant="outlined" padding="md">
        <h3 className="text-sm font-semibold text-on-surface">
          Business & Staff Working Hours
        </h3>
        <p className="mt-1.5 text-sm text-on-surface-variant">
          Configure recurring weekday schedules and dated staff availability
          exceptions.
        </p>
      </Card>
    ),
  },
  {
    id: "v-rules",
    label: "Booking Rules",
    icon: (
      <span className="material-symbols-outlined" style={{ fontSize: "18px" }}>
        rule
      </span>
    ),
    content: (
      <Card variant="outlined" padding="md">
        <h3 className="text-sm font-semibold text-on-surface">
          Booking & Cancellation Rules
        </h3>
        <p className="mt-1.5 text-sm text-on-surface-variant">
          Set maximum advance booking window (60 days), deposit rules, and
          rescheduling cutoffs.
        </p>
      </Card>
    ),
  },
]

interface DemoServiceItem {
  id: string
  name: string
  description?: string
  category?: string
  price: number
  currency: string
  durationMinutes: number
  status: ServiceCardStatus
  iconName?: string
  imageUrl?: string
  imageAlt?: string
  staffCount?: number
}

const haircutBannerDataUri =
  "data:image/svg+xml;utf8," +
  encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 640 360"><defs><linearGradient id="g" x1="0%" y1="0%" x2="100%" y2="100%"><stop offset="0%" stop-color="#005C55"/><stop offset="100%" stop-color="#0F766E"/></linearGradient></defs><rect width="640" height="360" fill="url(#g)"/><circle cx="520" cy="80" r="110" fill="#FFFFFF" fill-opacity="0.08"/><circle cx="140" cy="300" r="140" fill="#FFFFFF" fill-opacity="0.06"/><text x="48" y="175" font-family="Inter, sans-serif" font-size="30" font-weight="600" fill="#FFFFFF">Haircut &amp; Styling</text><text x="48" y="212" font-family="Inter, sans-serif" font-size="16" fill="#F2F3FF">Studio Signature Service · 45 min</text></svg>'
  )

const initialDemoServices: DemoServiceItem[] = [
  {
    id: "svc-haircut",
    name: "Haircut & Styling",
    description:
      "Precision consultation, wash, tailored cut, and signature blow-dry finish for any hair type.",
    category: "Hair & Beauty",
    price: 4500,
    currency: "LKR",
    durationMinutes: 45,
    status: "active",
    imageUrl: haircutBannerDataUri,
    imageAlt: "Haircut and styling studio service banner",
    staffCount: 3,
  },
  {
    id: "svc-dental",
    name: "Dental Cleaning",
    description:
      "Routine ultrasonic scaling, plaque removal, and preventive oral hygiene polish.",
    category: "Dental Care",
    price: 120,
    currency: "USD",
    durationMinutes: 60,
    status: "inactive",
    iconName: "medical_services",
    staffCount: 2,
  },
  {
    id: "svc-consultation",
    name: "Consultation",
    price: 3500,
    currency: "LKR",
    durationMinutes: 30,
    status: "active",
  },
  {
    id: "svc-math-tuition",
    name: "Advanced Level Combined Mathematics & Exam Preparation Tuition",
    description:
      "Intensive small-group tutoring covering pure mathematics, applied mechanics, past-paper problem solving, and weekly timed mock review sessions tailored for upcoming national examinations.",
    category: "Education",
    price: 45,
    currency: "GBP",
    durationMinutes: 90,
    status: "active",
    iconName: "school",
    staffCount: 1,
  },
  {
    id: "svc-laptop-repair",
    name: "Laptop Repair",
    description:
      "Hardware diagnostics, thermal repasting, SSD/RAM upgrades, and component-level troubleshooting.",
    category: "Tech Repair",
    price: 89.5,
    currency: "EUR",
    durationMinutes: 120,
    status: "active",
    iconName: "laptop_mac",
    staffCount: 4,
  },
]

const [demoServices, setDemoServices] = useState<DemoServiceItem[]>(
  initialDemoServices
)
const [lastServiceCardEvent, setLastServiceCardEvent] = useState<string | null>(
  null
)

const handleToggleServiceStatus = (serviceId: string) => {
  const target = demoServices.find((item) => item.id === serviceId)
  if (!target) {
    return
  }

  const nextStatus: ServiceCardStatus =
    target.status === "active" ? "inactive" : "active"

  setDemoServices((prev) =>
    prev.map((item) =>
      item.id === serviceId ? { ...item, status: nextStatus } : item
    )
  )
  setLastServiceCardEvent(
    `Status toggled: ${target.name} is now ${nextStatus}.`
  )
}

const handleDeleteDemoService = (serviceId: string) => {
  const target = demoServices.find((item) => item.id === serviceId)
  if (target) {
    setLastServiceCardEvent(`Deleted demo service: ${target.name}.`)
  }
  setDemoServices((prev) => prev.filter((item) => item.id !== serviceId))
}

interface DemoStaffItem {
  id: string
  name: string
  role?: string
  description?: string
  imageUrl?: string
  imageAlt?: string
  email?: string
  phone?: string
  status: StaffCardStatus
  serviceCount?: number
  appointmentCount?: number
  availabilityLabel?: string
}

const mayaAvatarDataUri =
  "data:image/svg+xml;utf8," +
  encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><defs><linearGradient id="a" x1="0%" y1="0%" x2="100%" y2="100%"><stop offset="0%" stop-color="#005C55"/><stop offset="100%" stop-color="#0F766E"/></linearGradient></defs><rect width="128" height="128" rx="64" fill="url(#a)"/><circle cx="64" cy="48" r="20" fill="#FFFFFF" fill-opacity="0.9"/><path d="M28 112c4-22 20-34 36-34s32 12 36 34" fill="#FFFFFF" fill-opacity="0.9"/></svg>'
  )

const initialDemoStaff: DemoStaffItem[] = [
  {
    id: "staff-maya",
    name: "Maya Lin",
    role: "Senior Hair Stylist",
    description:
      "Lead stylist specializing in precision cuts, color consultations, and keratin care.",
    imageUrl: mayaAvatarDataUri,
    imageAlt: "Maya Lin profile photo",
    email: "maya.lin@olgaxstudio.example",
    phone: "+94 77 412 8890",
    status: "active",
    serviceCount: 6,
    appointmentCount: 18,
    availabilityLabel: "Mon–Fri · 9:00 AM – 5:00 PM",
  },
  {
    id: "staff-nadeesha",
    name: "Nadeesha Silva",
    role: "Dental Assistant",
    description:
      "Supports preventive cleanings, chairside preparation, and sterilization workflows.",
    email: "nadeesha.s@olgaxdental.example",
    phone: "+94 71 204 5531",
    status: "inactive",
    serviceCount: 3,
    appointmentCount: 0,
    availabilityLabel: "On leave until Dec 10",
  },
  {
    id: "staff-kasun",
    name: "Kasun Perera",
    role: "IT Repair Technician",
    description:
      "Hardware bench specialist operating with a staff profile and no workspace login account.",
    status: "active",
    serviceCount: 4,
    appointmentCount: 9,
    availabilityLabel: "Tue–Sat · 10:00 AM – 6:00 PM",
  },
  {
    id: "staff-heshani",
    name: "Heshani Wijesinghe",
    role: "Mathematics Tutor",
    email: "heshani.w@olgaxacademy.example",
    status: "active",
    serviceCount: 0,
    appointmentCount: 0,
    availabilityLabel: "Schedule pending",
  },
  {
    id: "staff-tharindu",
    name: "Dr. Tharindu Chamara Jayawardena",
    role: "Lead Enterprise Operations & Digital Transformation Business Consultant",
    description:
      "Advises multi-branch service businesses on capacity planning, appointment routing, and team utilization workflows.",
    email: "tharindu.jayawardena@olgaxadvisory.example",
    phone: "+94 77 980 1122",
    status: "active",
    serviceCount: 2,
    appointmentCount: 11,
    availabilityLabel: "By appointment",
  },
]

const [demoStaff, setDemoStaff] = useState<DemoStaffItem[]>(initialDemoStaff)
const [lastStaffCardEvent, setLastStaffCardEvent] = useState<string | null>(
  null
)

const handleToggleStaffStatus = (staffId: string) => {
  const target = demoStaff.find((item) => item.id === staffId)
  if (!target) {
    return
  }

  const nextStatus: StaffCardStatus =
    target.status === "active" ? "inactive" : "active"

  setDemoStaff((prev) =>
    prev.map((item) =>
      item.id === staffId ? { ...item, status: nextStatus } : item
    )
  )
  setLastStaffCardEvent(
    `Status toggled: ${target.name} is now ${nextStatus}.`
  )
}

const handleDeleteDemoStaff = (staffId: string) => {
  const target = demoStaff.find((item) => item.id === staffId)
  if (target) {
    setLastStaffCardEvent(`Removed demo staff profile: ${target.name}.`)
  }
  setDemoStaff((prev) => prev.filter((item) => item.id !== staffId))
}

const [selectedTimeSlotId, setSelectedTimeSlotId] = useState<string | null>(
  "slot-1030"
)
const selectedTimeSlot =
  demoTimeSlots.find((slot) => slot.id === selectedTimeSlotId) ?? null

const [interactiveAppointments, setInteractiveAppointments] = useState<
  DemoAppointmentCardItem[]
>(initialInteractiveAppointments)
const [lastAppointmentCardEvent, setLastAppointmentCardEvent] = useState<
  string | null
>(null)

const hasCancelledInteractiveAppointment = interactiveAppointments.some(
  (item) => item.status === "cancelled"
)

const handleCancelDemoAppointment = (appointmentId: string) => {
  const target = interactiveAppointments.find(
    (item) => item.id === appointmentId
  )
  if (!target) {
    return
  }

  setInteractiveAppointments((prev) =>
    prev.map((item) =>
      item.id === appointmentId ? { ...item, status: "cancelled" } : item
    )
  )
  setLastAppointmentCardEvent(
    `Cancelled appointment for ${target.customerName} (${appointmentId}).`
  )
}

const handleResetDemoAppointments = () => {
  setInteractiveAppointments(initialInteractiveAppointments)
  setLastAppointmentCardEvent("Interactive appointment demos restored.")
}

const [isBookingConfirming, setIsBookingConfirming] = useState(false)
const [lastBookingSummaryEvent, setLastBookingSummaryEvent] = useState<
  string | null
>(null)
const bookingConfirmTimerRef = useRef<number | null>(null)

useEffect(() => {
  return () => {
    if (bookingConfirmTimerRef.current !== null) {
      window.clearTimeout(bookingConfirmTimerRef.current)
    }
  }
}, [])

const handleInteractiveBookingEdit = () => {
  setLastBookingSummaryEvent(
    "Edit requested — ready to adjust selected services or time slot."
  )
}

const handleInteractiveBookingConfirm = () => {
  if (isBookingConfirming) {
    return
  }

  setIsBookingConfirming(true)
  setLastBookingSummaryEvent("Confirming booking...")

  if (bookingConfirmTimerRef.current !== null) {
    window.clearTimeout(bookingConfirmTimerRef.current)
  }

  bookingConfirmTimerRef.current = window.setTimeout(() => {
    setIsBookingConfirming(false)
    setLastBookingSummaryEvent(
      "Booking confirmation callback completed in local demo state."
    )
    bookingConfirmTimerRef.current = null
  }, 1200)
}

const [isPaymentRetrying, setIsPaymentRetrying] = useState(false)
const [lastPaymentSummaryEvent, setLastPaymentSummaryEvent] = useState<
  string | null
>(null)
const paymentRetryTimerRef = useRef<number | null>(null)

useEffect(() => {
  return () => {
    if (paymentRetryTimerRef.current !== null) {
      window.clearTimeout(paymentRetryTimerRef.current)
    }
  }
}, [])

const handlePaymentViewDetails = () => {
  setLastPaymentSummaryEvent(
    "Opened payment details for failed transaction (ref: ch_demo_failed_9941)."
  )
}

const handlePaymentRetry = () => {
  if (isPaymentRetrying) {
    return
  }

  setIsPaymentRetrying(true)
  setLastPaymentSummaryEvent("Retrying payment...")

  if (paymentRetryTimerRef.current !== null) {
    window.clearTimeout(paymentRetryTimerRef.current)
  }

  paymentRetryTimerRef.current = window.setTimeout(() => {
    setIsPaymentRetrying(false)
    setLastPaymentSummaryEvent(
      "Retry callback completed in local demo state (no payment gateway call made)."
    )
    paymentRetryTimerRef.current = null
  }, 1200)
}

  return (
    <main className="min-h-screen bg-background px-6 py-12 text-on-surface">
      <div className="mx-auto max-w-4xl space-y-10">

        <header className="space-y-2">
          <p className="text-sm font-semibold uppercase tracking-wider text-primary">
            Olgax Book · Design System
          </p>
          <h1 className="text-3xl font-bold tracking-tight">
            Shared UI Components
          </h1>
          <p className="text-on-surface-variant">
            Testing reusable components for all five modules.
          </p>
        </header>

        <section className="space-y-4 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Buttons</h2>
          <div className="flex flex-wrap items-center gap-4">
            <Button>Primary</Button>
            <Button variant="secondary">Secondary</Button>
            <Button variant="outline">Outline</Button>
            <Button disabled>Disabled</Button>
            <Button loading>Loading</Button>
          </div>
        </section>

        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Inputs</h2>
          <Input label="Full Name" placeholder="Enter your full name" required />
          <Input
            label="Email Address"
            type="email"
            placeholder="name@example.com"
            leadingIcon={<span className="material-symbols-outlined">mail</span>}
            helperText="We'll use this email for account notifications."
          />
          <Input
            label="Email with Error"
            type="email"
            error="Please enter a valid email address."
          />
        </section>

        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Textarea</h2>
          <Textarea
            label="Service Description"
            placeholder="Describe your service..."
            required
            helperText="Provide a short description of this service."
          />
          <Textarea
            label="Cancellation Reason"
            error="Please provide a cancellation reason."
          />
        </section>

        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Select</h2>
          <Select
            label="Select Business"
            name="business"
            options={[
              { label: "Olgax Salon", value: "salon" },
              { label: "Olgax Medical Centre", value: "medical" },
              { label: "Olgax Academy", value: "academy" },
            ]}
          />
          <Select
            label="Appointment Status"
            name="status"
            options={[
              { label: "Pending", value: "pending" },
              { label: "Confirmed", value: "confirmed" },
              { label: "Completed", value: "completed" },
            ]}
          />
        </section>

        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Checkbox</h2>

          <Checkbox
            label="Accept Terms and Conditions"
            required
            helperText="You must accept the terms before continuing."
          />

          <Checkbox
            label="Enable appointment notifications"
            defaultChecked
            helperText="Receive updates about upcoming appointments."
          />

          <Checkbox
            label="Confirm payment received"
          />

          <Checkbox
            label="This option is disabled"
            disabled
          />

          <Checkbox
            label="Checkbox with error"
            error="Please confirm this option."
          />
        </section>


        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Badge Components</h2>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Status Variants
            </h3>

            <div className="flex flex-wrap items-center gap-3">
              <Badge variant="default">Draft</Badge>
              <Badge variant="success">Confirmed</Badge>
              <Badge variant="warning">Pending</Badge>
              <Badge variant="error">Cancelled</Badge>
              <Badge variant="info">In Progress</Badge>
            </div>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Badges with Status Dots
            </h3>

            <div className="flex flex-wrap items-center gap-3">
              <Badge variant="success" dot>Paid</Badge>
              <Badge variant="warning" dot>Awaiting Payment</Badge>
              <Badge variant="error" dot>Failed</Badge>
              <Badge variant="info" dot>Processing</Badge>
            </div>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Badge Sizes
            </h3>

            <div className="flex flex-wrap items-center gap-3">
              <Badge size="sm" variant="success">Small Badge</Badge>
              <Badge size="md" variant="success">Medium Badge</Badge>
            </div>
          </div>
        </section>


        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Card Components</h2>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Card Variants
            </h3>

            <div className="grid gap-4 md:grid-cols-3">
              <Card variant="default">
                <h4 className="font-semibold">Default Card</h4>
                <p className="mt-2 text-sm text-on-surface-variant">
                  A clean card with no visible border.
                </p>
              </Card>

              <Card variant="outlined">
                <h4 className="font-semibold">Outlined Card</h4>
                <p className="mt-2 text-sm text-on-surface-variant">
                  A card with a subtle outline.
                </p>
              </Card>

              <Card variant="elevated">
                <h4 className="font-semibold">Elevated Card</h4>
                <p className="mt-2 text-sm text-on-surface-variant">
                  A card with a subtle shadow.
                </p>
              </Card>
            </div>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Card Padding Sizes
            </h3>

            <div className="grid gap-4 md:grid-cols-2">
              <Card padding="none">
                <div className="rounded-control bg-surface-container-low p-3">
                  <p className="font-medium">No Padding</p>
                  <p className="text-sm text-on-surface-variant">
                    padding="none"
                  </p>
                </div>
              </Card>

              <Card padding="sm">
                <p className="font-medium">Small Padding</p>
                <p className="text-sm text-on-surface-variant">
                  padding="sm"
                </p>
              </Card>

              <Card padding="md">
                <p className="font-medium">Medium Padding</p>
                <p className="text-sm text-on-surface-variant">
                  padding="md"
                </p>
              </Card>

              <Card padding="lg">
                <p className="font-medium">Large Padding</p>
                <p className="text-sm text-on-surface-variant">
                  padding="lg"
                </p>
              </Card>
            </div>
          </div>
        </section>


        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">Divider Components</h2>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Horizontal Divider
            </h3>

            <div className="space-y-3">
              <p className="text-sm">Appointment Details</p>

              <Divider />

              <p className="text-sm">Customer Information</p>

              <Divider />

              <p className="text-sm">Payment Information</p>
            </div>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Vertical Divider
            </h3>

            <div className="flex h-16 items-center gap-4">
              <span className="text-sm">Appointments</span>

              <Divider orientation="vertical" />

              <span className="text-sm">Customers</span>

              <Divider orientation="vertical" />

              <span className="text-sm">Services</span>
            </div>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-medium text-on-surface-variant">
              Custom Styling
            </h3>

            <Divider className="bg-primary" />

            <Divider className="h-0.5 bg-primary" />
          </div>
        </section>


        <section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
          <h2 className="text-lg font-semibold">AppSidebar Component</h2>

          <div className="flex min-h-[520px] overflow-hidden rounded-card border border-outline-variant">
            <AppSidebar
              businessName="Aakil's Studio"
              items={sidebarItems}
              activeItem={activeItem}
              onNavigate={setActiveItem}
            />

            <div className="min-w-0 flex-1 bg-background p-6">
              <h3 className="text-xl font-semibold">
                {sidebarItems.find((item) => item.key === activeItem)?.label}
              </h3>

              <p className="mt-2 text-sm text-on-surface-variant">
                You selected the {activeItem} navigation item.
              </p>
            </div>
          </div>
        </section>


<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <h2 className="text-lg font-semibold">AppHeader Component</h2>

  <div className="overflow-hidden rounded-card border border-outline-variant">
    <AppHeader
      title="Appointments"
      businessName="Aakil's Studio"
      userName="Aakil"
      userRole="Business Owner"
      notificationCount={5}
      onSearch={handleSearch}
      onNotifications={handleNotifications}
      onProfileClick={handleProfileClick}
    />

    <div className="bg-background p-6">
      <h3 className="font-semibold">Page Content</h3>
      <p className="mt-2 text-sm text-on-surface-variant">
        This is a preview of the content below the application header.
      </p>
    </div>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Notification Count Variations
    </h3>

    <div className="space-y-3">
      <AppHeader
        title="Dashboard"
        notificationCount={0}
        userName="Aakil"
      />

      <AppHeader
        title="Dashboard"
        notificationCount={3}
        userName="Aakil"
      />

      <AppHeader
        title="Dashboard"
        notificationCount={15}
        userName="Aakil"
      />
    </div>
  </div>
</section>


<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <h2 className="text-lg font-semibold">
    WorkspaceSwitcher Component
  </h2>

  <div className="max-w-sm space-y-4">
    <WorkspaceSwitcher
      workspaces={workspaces}
      activeWorkspaceId={activeWorkspaceId}
      onWorkspaceChange={setActiveWorkspaceId}
    />

    <div className="rounded-card bg-surface-container-low p-4">
      <p className="text-sm font-medium text-on-surface">
        Current Workspace ID
      </p>

      <p className="mt-1 text-sm text-on-surface-variant">
        {activeWorkspaceId}
      </p>

      <p className="mt-3 text-sm font-medium text-on-surface">
        Selected Business
      </p>

      <p className="mt-1 text-sm text-on-surface-variant">
        {workspaces.find(
          (workspace) => workspace.id === activeWorkspaceId
        )?.name}
      </p>
    </div>
  </div>
</section>


<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <h2 className="text-lg font-semibold">PageHeader Component</h2>

  {/* Full Page Header */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      With Title, Description and Actions
    </h3>

    <div className="rounded-card border border-outline-variant bg-surface p-5">
      <PageHeader
        eyebrow="Booking Management"
        title="Appointments"
        description="Manage your bookings, schedules and customer appointments."
        actions={
          <>
            <button
              type="button"
              className="rounded-control border border-outline-variant px-4 py-2 text-sm font-medium hover:bg-surface-container-low"
            >
              Export
            </button>

            <button
              type="button"
              className="rounded-control bg-primary px-4 py-2 text-sm font-medium text-white hover:bg-primary-container"
            >
              + New Appointment
            </button>
          </>
        }
      />
    </div>
  </div>

  {/* Title Only */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Title Only
    </h3>

    <div className="rounded-card border border-outline-variant bg-surface p-5">
      <PageHeader title="Dashboard" />
    </div>
  </div>

  {/* Without Eyebrow */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Without Eyebrow
    </h3>

    <div className="rounded-card border border-outline-variant bg-surface p-5">
      <PageHeader
        title="Services"
        description="Manage the services your business offers."
      />
    </div>
  </div>
</section>


<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <h2 className="text-lg font-semibold">PageContainer Component</h2>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Default Width (7xl)
    </h3>

    <div className="rounded-card border border-outline-variant bg-surface-container-low">
      <PageContainer>
        <div className="rounded-card border border-outline-variant bg-surface p-5">
          <h4 className="font-semibold text-on-surface">Default Container</h4>
          <p className="mt-2 text-sm text-on-surface-variant">
            This container uses the default 7xl maximum width with responsive
            horizontal and vertical padding.
          </p>
        </div>
      </PageContainer>
    </div>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Full Width
    </h3>

    <div className="rounded-card border border-outline-variant bg-surface-container-low">
      <PageContainer maxWidth="full">
        <div className="rounded-card border border-outline-variant bg-surface p-5">
          <h4 className="font-semibold text-on-surface">Full Width Container</h4>
          <p className="mt-2 text-sm text-on-surface-variant">
            This container expands to use the available width.
          </p>
        </div>
      </PageContainer>
    </div>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Compact Width (4xl)
    </h3>

    <div className="rounded-card border border-outline-variant bg-surface-container-low">
      <PageContainer maxWidth="4xl">
        <div className="rounded-card border border-outline-variant bg-surface p-5">
          <h4 className="font-semibold text-on-surface">Compact Container</h4>
          <p className="mt-2 text-sm text-on-surface-variant">
            Useful for forms and focused content layouts.
          </p>
        </div>
      </PageContainer>
    </div>
  </div>
</section>

<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">DataTable Component</h2>
    <p className="text-sm text-on-surface-variant">
      Reusable sortable and selectable appointment table using existing Badge,
      Button, and Checkbox primitives.
    </p>
  </div>

  <div className="flex flex-wrap items-center justify-between gap-3">
    <div className="flex flex-wrap items-center gap-2">
      <Button
        size="sm"
        variant={tableDemoMode === "default" ? "primary" : "outline"}
        onClick={() => setTableDemoMode("default")}
      >
        Default
      </Button>
      <Button
        size="sm"
        variant={tableDemoMode === "loading" ? "primary" : "outline"}
        onClick={() => setTableDemoMode("loading")}
      >
        Loading
      </Button>
      <Button
        size="sm"
        variant={tableDemoMode === "empty" ? "primary" : "outline"}
        onClick={() => setTableDemoMode("empty")}
      >
        Empty
      </Button>
    </div>

    <div className="flex items-center gap-3 text-sm text-on-surface-variant">
      <span>
        {selectedAppointmentIds.length} selected
      </span>
      {selectedAppointmentIds.length > 0 && (
        <Button
          size="sm"
          variant="outline"
          onClick={() => setSelectedAppointmentIds([])}
        >
          Clear selection
        </Button>
      )}
    </div>
  </div>

  <DataTable
    ariaLabel="Sample appointments table"
    columns={appointmentColumns}
    data={tableDemoMode === "empty" ? [] : sampleAppointments}
    getRowKey={(row) => row.id}
    loading={tableDemoMode === "loading"}
    sortState={appointmentSort}
    onSortChange={setAppointmentSort}
    selectable
    selectedRowKeys={selectedAppointmentIds}
    onSelectionChange={(keys) => setSelectedAppointmentIds(keys)}
    getRowSelectionLabel={(row) =>
      `Select appointment for ${row.customerName}`
    }
    onRowClick={(row) => setLastClickedAppointment(row)}
    emptyTitle="No appointments scheduled"
    emptyDescription="New customer bookings will appear here once scheduled."
    emptyAction={
      <Button
        size="sm"
        variant="outline"
        onClick={() => setTableDemoMode("default")}
      >
        Show sample appointments
      </Button>
    }
  />

  <div className="flex flex-wrap items-center justify-between gap-2 rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    <span>
      {lastClickedAppointment
        ? `Last clicked: ${lastClickedAppointment.customerName} — ${lastClickedAppointment.service}`
        : "Tip: Click a column header to sort, check rows to select, or click any row to inspect."}
    </span>
    <span>
      Sort:{" "}
      {appointmentSort
        ? `${appointmentSort.columnId} (${appointmentSort.direction})`
        : "none"}
    </span>
  </div>
</section>

<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">Modal Component</h2>
    <p className="text-sm text-on-surface-variant">
      Accessible controlled dialog supporting focus trapping, body scroll lock,
      Escape/backdrop dismissal, custom footers, and responsive sizes.
    </p>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Modal Variants
    </h3>

    <div className="flex flex-wrap items-center gap-3">
      <Button
        variant="outline"
        onClick={() => setIsBasicModalOpen(true)}
      >
        Basic Modal
      </Button>

      <Button
        variant="primary"
        onClick={() => setIsFormModalOpen(true)}
      >
        Form Modal
      </Button>

      <Button
        variant="secondary"
        onClick={() => setIsConfirmModalOpen(true)}
      >
        Footer Actions Modal
      </Button>
    </div>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Modal Sizes
    </h3>

    <div className="flex flex-wrap items-center gap-2">
      {(["sm", "md", "lg", "xl"] as const).map((sizeOption) => (
        <Button
          key={sizeOption}
          size="sm"
          variant="outline"
          onClick={() => setActiveSizeModal(sizeOption)}
        >
          Size: {sizeOption.toUpperCase()}
        </Button>
      ))}
    </div>
  </div>

  <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    {lastModalSubmission ??
      "Open a modal to test keyboard focus trapping, Escape, close button, and backdrop dismissal."}
  </div>

  {/* 1. Basic Modal */}
  <Modal
    isOpen={isBasicModalOpen}
    onClose={() => setIsBasicModalOpen(false)}
    title="Appointment Summary"
    description="Review booking details before confirming the schedule."
  >
    <div className="space-y-4 text-sm text-on-surface">
      <p>
        This basic modal can be dismissed using the header close button,
        pressing <kbd className="rounded border border-outline-variant bg-surface-container-low px-1.5 py-0.5 text-xs font-medium">Esc</kbd>, or clicking the backdrop.
      </p>

      <div className="rounded-card border border-outline-variant bg-surface-container-low/50 p-4 space-y-2">
        <div className="flex items-center justify-between">
          <span className="text-on-surface-variant">Service</span>
          <span className="font-medium">Haircut & Styling</span>
        </div>
        <div className="flex items-center justify-between">
          <span className="text-on-surface-variant">Duration</span>
          <span className="font-medium">45 minutes</span>
        </div>
        <div className="flex items-center justify-between">
          <span className="text-on-surface-variant">Staff</span>
          <span className="font-medium">Maya Lin</span>
        </div>
      </div>
    </div>
  </Modal>

  {/* 2. Form Modal (Backdrop click disabled to prevent accidental form loss) */}
  <Modal
    isOpen={isFormModalOpen}
    onClose={() => setIsFormModalOpen(false)}
    title="New Appointment"
    description="Enter customer details to create a quick booking. Backdrop click is disabled; use Cancel, Close, or Esc."
    closeOnBackdropClick={false}
    footer={
      <>
        <Button
          variant="outline"
          onClick={() => setIsFormModalOpen(false)}
        >
          Cancel
        </Button>
        <Button type="submit" form="quick-booking-form">
          Create Booking
        </Button>
      </>
    }
  >
    <form
      id="quick-booking-form"
      onSubmit={handleFormModalSubmit}
      className="space-y-4"
    >
      <Input
        id="modal-customer-name"
        label="Customer Name"
        placeholder="e.g. Sarah Jenkins"
        value={modalCustomerName}
        onChange={(event) => setModalCustomerName(event.target.value)}
        required
      />

      <Input
        id="modal-customer-email"
        label="Email Address"
        type="email"
        placeholder="customer@example.com"
        value={modalCustomerEmail}
        onChange={(event) => setModalCustomerEmail(event.target.value)}
        required
      />

      <Select
        id="modal-service"
        name="modalService"
        label="Service"
        value={modalService}
        onChange={(event) => setModalService(event.target.value)}
        options={[
          { label: "Haircut & Styling ($65)", value: "haircut" },
          { label: "Deep Tissue Massage ($110)", value: "massage" },
          { label: "Skin Consultation ($85)", value: "consultation" },
        ]}
      />
    </form>
  </Modal>

  {/* 3. Footer Actions & Header Badge Modal */}
  <Modal
    isOpen={isConfirmModalOpen}
    onClose={() => setIsConfirmModalOpen(false)}
    size="sm"
    title="Cancel Appointment?"
    description="This will release the reserved time slot for other bookings."
    headerActions={
      <Badge variant="warning" dot>
        Action Required
      </Badge>
    }
    footer={
      <>
        <Button
          variant="outline"
          onClick={() => {
            setLastModalSubmission("Kept appointment #apt-1001 scheduled.")
            setIsConfirmModalOpen(false)
          }}
        >
          Keep Appointment
        </Button>
        <Button
          variant="primary"
          onClick={() => {
            setLastModalSubmission("Confirmed cancellation for #apt-1001.")
            setIsConfirmModalOpen(false)
          }}
        >
          Confirm Cancellation
        </Button>
      </>
    }
  >
    <p className="text-sm text-on-surface-variant">
      Customer <strong className="font-medium text-on-surface">Sarah Jenkins</strong> will
      be notified about the schedule update once cancellation is confirmed.
    </p>
  </Modal>

  {/* 4. Sizes & Scrollable Content Modal */}
  <Modal
    isOpen={activeSizeModal !== null}
    onClose={() => setActiveSizeModal(null)}
    size={activeSizeModal ?? "md"}
    title={`Modal Size: ${(activeSizeModal ?? "md").toUpperCase()}`}
    description="Responsive dialog container with internal scrolling when content exceeds viewport height."
    footer={
      <Button
        variant="outline"
        onClick={() => setActiveSizeModal(null)}
      >
        Close Preview
      </Button>
    }
  >
    <div className="space-y-4 text-sm text-on-surface">
      <p className="text-on-surface-variant">
        Currently previewing the{" "}
        <span className="font-semibold text-on-surface">
          {activeSizeModal}
        </span>{" "}
        width preset. Resize the viewport to observe responsive padding and
        scrollable body overflow.
      </p>

      <div className="grid gap-3 sm:grid-cols-2">
        {sampleAppointments.map((appointment) => (
          <div
            key={appointment.id}
            className="rounded-control border border-outline-variant p-3"
          >
            <div className="flex items-center justify-between gap-2">
              <p className="font-medium text-on-surface">
                {appointment.customerName}
              </p>
              <Badge variant={appointmentStatusMeta[appointment.status].variant}>
                {appointmentStatusMeta[appointment.status].label}
              </Badge>
            </div>
            <p className="mt-1 text-xs text-on-surface-variant">
              {appointment.service} · {appointment.formattedDate}
            </p>
          </div>
        ))}
      </div>
    </div>
  </Modal>
</section>

<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">ConfirmationDialog Component</h2>
    <p className="text-sm text-on-surface-variant">
      Reusable confirmation dialog built on top of Modal and Button for
      standard, destructive, async loading, and guarded confirmation flows.
    </p>
  </div>

  <div className="flex flex-wrap items-center gap-3">
    <Button
      variant="outline"
      onClick={() => setIsNormalConfirmOpen(true)}
    >
      Normal Confirmation
    </Button>

    <Button
      variant="secondary"
      onClick={() => setIsDangerConfirmOpen(true)}
    >
      Destructive Confirmation
    </Button>

    <Button
      variant="primary"
      onClick={() => setIsLoadingConfirmOpen(true)}
    >
      Loading State
    </Button>

    <Button
      variant="outline"
      onClick={() => {
        setIsDangerAckChecked(false)
        setIsDisabledConfirmOpen(true)
      }}
    >
      Disabled State
    </Button>
  </div>

  <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    {lastConfirmationMessage ??
      "Trigger a confirmation dialog to test default, danger, loading, and disabled states."}
  </div>

  {/* 1. Normal Confirmation */}
  <ConfirmationDialog
    isOpen={isNormalConfirmOpen}
    onClose={() => setIsNormalConfirmOpen(false)}
    onConfirm={() => {
      setLastConfirmationMessage(
        "Simulated action: Published weekly staff schedule changes."
      )
      setIsNormalConfirmOpen(false)
    }}
    title="Publish Schedule Changes"
    description="Updated working hours for Maya Lin and Liam Brooks will become visible on your public booking page."
    confirmText="Publish Schedule"
    cancelText="Cancel"
  />

  {/* 2. Destructive Confirmation */}
  <ConfirmationDialog
    isOpen={isDangerConfirmOpen}
    onClose={() => setIsDangerConfirmOpen(false)}
    onConfirm={() => {
      setLastConfirmationMessage(
        "Simulated action: Marked 'Full Color Treatment' service as deleted."
      )
      setIsDangerConfirmOpen(false)
    }}
    variant="danger"
    title="Delete Service?"
    description="Deleting this service removes it from future public bookings. Existing historical appointments will keep their booking-time snapshots."
    confirmText="Delete Service"
    cancelText="Keep Service"
  >
    <div className="rounded-control border border-outline-variant bg-surface-container-low/50 p-3 text-xs text-on-surface-variant">
      Service: <span className="font-medium text-on-surface">Full Color Treatment</span> · $145.00
    </div>
  </ConfirmationDialog>

  {/* 3. Loading State Confirmation */}
  <ConfirmationDialog
    isOpen={isLoadingConfirmOpen}
    onClose={() => setIsLoadingConfirmOpen(false)}
    onConfirm={handleSimulatedAsyncConfirm}
    variant="danger"
    loading={isConfirmSubmitting}
    title="Cancel Appointment?"
    description="Confirming starts a simulated 1.2s request. The dialog stays open and prevents duplicate clicks or dismissal until the parent completes."
    confirmText="Cancel Appointment"
    cancelText="Back"
  />

  {/* 4. Disabled State Confirmation */}
  <ConfirmationDialog
    isOpen={isDisabledConfirmOpen}
    onClose={() => {
      setIsDangerAckChecked(false)
      setIsDisabledConfirmOpen(false)
    }}
    onConfirm={() => {
      setLastConfirmationMessage(
        "Simulated action: Confirmed staff profile removal after acknowledgment."
      )
      setIsDangerAckChecked(false)
      setIsDisabledConfirmOpen(false)
    }}
    variant="danger"
    disabled={!isDangerAckChecked}
    title="Remove Staff Member?"
    description="This action revokes workspace scheduling access for Elena Vance. Check the confirmation box below to enable the confirm button."
    confirmText="Remove Staff"
    cancelText="Cancel"
  >
    <Checkbox
      id="confirm-remove-staff-ack"
      label="I understand this action cannot be undone"
      checked={isDangerAckChecked}
      onChange={(event) => setIsDangerAckChecked(event.target.checked)}
    />
  </ConfirmationDialog>
</section>

<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">DropdownMenu Component</h2>
    <p className="text-sm text-on-surface-variant">
      Accessible portaled menu button supporting custom triggers, icons,
      shortcuts, dividers, section labels, danger actions, and DataTable row
      integration.
    </p>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Variants, Alignment & Controlled Trigger
    </h3>

    <div className="flex flex-wrap items-center gap-3">
      <DropdownMenu
        triggerLabel="Basic Actions"
        items={basicDropdownItems}
      />

      <DropdownMenu
        triggerLabel="Manage Booking"
        items={richDropdownItems}
      />

      <DropdownMenu
        align="start"
        trigger={
          <Button variant="outline" size="sm">
            Align Start
          </Button>
        }
        items={basicDropdownItems}
      />

      <DropdownMenu
        align="end"
        isOpen={isControlledMenuOpen}
        onOpenChange={setIsControlledMenuOpen}
        trigger={
          <Button variant="primary" size="sm">
            Align End (Controlled)
          </Button>
        }
        items={richDropdownItems}
      />

      <DropdownMenu
        disabled
        triggerLabel="Disabled Menu"
        items={basicDropdownItems}
      />
    </div>
  </div>

  <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    {lastDropdownAction ??
      "Open a menu with Click, Enter, Space, or Arrow keys. Use Esc or Tab to dismiss."}
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      DataTable Row Actions Integration
    </h3>

    <DataTable
      ariaLabel="Appointments with row action menus"
      columns={rowActionColumns}
      data={sampleAppointments.slice(0, 3)}
      getRowKey={(row) => row.id}
      onRowClick={(row) =>
        setLastRowTableEvent(`Row clicked: ${row.customerName} (${row.service})`)
      }
    />

    <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
      {lastRowTableEvent ??
        "Click a row to trigger onRowClick, or click the three-dot menu to test isolated row actions."}
    </div>
  </div>
</section>

<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">Toast Component</h2>
    <p className="text-sm text-on-surface-variant">
      Accessible notification toast supporting success, error, warning, and
      info variants, auto-dismiss timers, persistent mode, custom actions, and
      corner positioning.
    </p>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Position
    </h3>

    <div className="flex flex-wrap items-center gap-2">
      {(
        [
          { value: "top-right", label: "Top Right" },
          { value: "top-left", label: "Top Left" },
          { value: "bottom-right", label: "Bottom Right" },
          { value: "bottom-left", label: "Bottom Left" },
        ] as const
      ).map((option) => (
        <Button
          key={option.value}
          size="sm"
          variant={toastPosition === option.value ? "primary" : "outline"}
          onClick={() => setToastPosition(option.value)}
        >
          {option.label}
        </Button>
      ))}
    </div>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Toast Variations
    </h3>

    <div className="flex flex-wrap items-center gap-3">
      <Button
        variant="primary"
        size="sm"
        onClick={() => {
          setLastToastEvent("Triggered: Success toast (auto-dismiss 4s)")
          showDemoToast({
            variant: "success",
            title: "Appointment confirmed",
            message:
              "Booking #apt-1001 for Sarah Jenkins has been confirmed.",
            duration: 4000,
          })
        }}
      >
        Success Toast
      </Button>

      <Button
        variant="secondary"
        size="sm"
        onClick={() => {
          setLastToastEvent("Triggered: Error toast (role=alert, 5s)")
          showDemoToast({
            variant: "error",
            title: "Booking conflict detected",
            message: "Maya Lin is already scheduled for that time slot.",
            duration: 5000,
          })
        }}
      >
        Error Toast
      </Button>

      <Button
        variant="outline"
        size="sm"
        onClick={() => {
          setLastToastEvent("Triggered: Warning toast (5s)")
          showDemoToast({
            variant: "warning",
            title: "Schedule almost full",
            message:
              "Only 2 appointment slots remain available for tomorrow.",
            duration: 5000,
          })
        }}
      >
        Warning Toast
      </Button>

      <Button
        variant="outline"
        size="sm"
        onClick={() => {
          setLastToastEvent("Triggered: Info toast (4s)")
          showDemoToast({
            variant: "info",
            title: "Reminder queued",
            message:
              "Automated email reminder scheduled 24 hours before arrival.",
            duration: 4000,
          })
        }}
      >
        Info Toast
      </Button>

      <Button
        variant="outline"
        size="sm"
        onClick={() => {
          setLastToastEvent("Triggered: Dismissible toast without title")
          showDemoToast({
            variant: "info",
            message:
              "Customer profile notes updated for Daniel Carter.",
            duration: 6000,
            showCloseButton: true,
          })
        }}
      >
        Dismissible Toast
      </Button>

      <Button
        variant="outline"
        size="sm"
        onClick={() => {
          setLastToastEvent(
            "Triggered: Persistent toast (duration=0, manual dismiss)"
          )
          showDemoToast({
            variant: "warning",
            title: "Unsaved schedule changes",
            message:
              "Duration is set to 0. Dismiss manually using the close button or Esc.",
            duration: 0,
            showCloseButton: true,
          })
        }}
      >
        Persistent Toast
      </Button>

      <Button
        variant="outline"
        size="sm"
        onClick={() => {
          setLastToastEvent("Triggered: Action toast with Undo callback")
          showDemoToast({
            variant: "info",
            title: "Appointment cancelled",
            message: "Slot for Chloe Bennett was released.",
            duration: 6000,
            action: {
              label: "Undo",
              ariaLabel: "Undo appointment cancellation",
              onClick: () => {
                setLastToastEvent(
                  "Action clicked: Restored appointment for Chloe Bennett."
                )
                setToastDemo((prev) =>
                  prev ? { ...prev, isOpen: false } : null
                )
              },
            },
          })
        }}
      >
        Action Toast
      </Button>
    </div>
  </div>

  <div className="flex flex-wrap items-center justify-between gap-2 rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    <span>
      {lastToastEvent ??
        "Trigger any toast above. Hover or focus the toast to pause auto-dismiss."}
    </span>
    <span>Position: {toastPosition}</span>
  </div>

  {toastDemo && (
    <Toast
      key={toastDemo.id}
      isOpen={toastDemo.isOpen}
      variant={toastDemo.variant}
      title={toastDemo.title}
      message={toastDemo.message}
      duration={toastDemo.duration}
      showCloseButton={toastDemo.showCloseButton}
      action={toastDemo.action}
      position={toastPosition}
      onClose={() => {
        setToastDemo((prev) => (prev ? { ...prev, isOpen: false } : null))
        setLastToastEvent("Notification dismissed.")
      }}
    />
  )}
</section>

<section className="space-y-5 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">Alert Component</h2>
    <p className="text-sm text-on-surface-variant">
      Inline semantic feedback banners for status updates, validation warnings,
      booking conflicts, and contextual actions.
    </p>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Alert Variants
    </h3>

    <div className="space-y-3">
      <Alert
        variant="success"
        title="Schedule published"
        description="Your updated staff availability for Aakil's Studio is now live on the public booking page."
      />

      <Alert
        variant="error"
        title="Unable to confirm appointment"
        description="The selected time slot conflicts with an existing booking for Maya Lin."
      />

      <Alert
        variant="warning"
        title="Payment gateway disconnected"
        description="Online deposit collection is temporarily paused. Customers can still request bookings without prepayment."
      />

      <Alert
        variant="info"
        title="Reminder settings active"
        description="Customers automatically receive email reminders 24 hours before their scheduled appointment."
      />
    </div>
  </div>

  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Without Title, Dismissible, Action & Long Description
    </h3>

    <div className="space-y-3">
      {/* 5. Alert without a title */}
      <Alert
        variant="info"
        description="Guest booking is enabled for this workspace. Customers do not need an account to schedule a service."
      />

      {/* 6. Dismissible alert */}
      {isDismissibleAlertVisible ? (
        <Alert
          variant="warning"
          dismissible
          onDismiss={() => setIsDismissibleAlertVisible(false)}
          title="Staff profile missing login access"
          description="Elena Vance can be assigned to services now and invited to create a workspace login later."
        />
      ) : (
        <div className="flex items-center justify-between rounded-card border border-outline-variant bg-surface-container-low/50 px-4 py-3 text-sm text-on-surface-variant">
          <span>Dismissible alert was closed.</span>
          <Button
            size="sm"
            variant="outline"
            onClick={() => setIsDismissibleAlertVisible(true)}
          >
            Restore Alert
          </Button>
        </div>
      )}

      {/* 7. Alert with an action button */}
      <Alert
        variant="error"
        title="Double-booking risk detected"
        description="Room 2 has overlapping reservations on Dec 01, 2026 between 10:00 AM and 10:45 AM."
        actionLabel="Review schedule"
        onAction={() =>
          setLastAlertAction(
            "Action clicked: Opened schedule conflict review for Room 2."
          )
        }
      />

      {/* 8. Alert with a longer description */}
      <Alert
        variant="info"
        title="Multi-service appointment snapshot policy"
        description="Each appointment line item stores a booking-time snapshot of the service name, duration, and price. Updating service prices or durations in your catalog will automatically apply to future bookings while keeping historical appointment records, invoices, and customer receipts accurate across all business workspaces."
      />
    </div>

    {lastAlertAction && (
      <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
        {lastAlertAction}
      </div>
    )}
  </div>
</section>

<section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">LoadingState Component</h2>
    <p className="text-sm text-on-surface-variant">
      Accessible loading indicators supporting spinners, content skeletons, and
      section or full-page loading states with reduced-motion support.
    </p>
  </div>

  {/* Spinners */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Spinner Sizes
    </h3>

    <div className="flex flex-wrap items-center gap-6 rounded-card border border-outline-variant bg-background p-4">
      <LoadingState size="sm" ariaLabel="Loading small indicator" />

      <LoadingState size="md" message="Loading appointments..." />

      <LoadingState size="lg" ariaLabel="Loading large indicator" />
    </div>
  </div>

  {/* Skeletons */}
  <div className="space-y-4">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Skeleton Shapes
    </h3>

    <div className="grid gap-4 md:grid-cols-2">
      {/* 4. Single-line text skeleton */}
      <div className="space-y-2 rounded-card border border-outline-variant bg-surface p-4">
        <p className="text-xs font-medium text-on-surface-variant">
          Text Skeleton
        </p>
        <LoadingState variant="skeleton" shape="text" />
      </div>

      {/* 5. Multi-line text skeleton */}
      <div className="space-y-2 rounded-card border border-outline-variant bg-background p-4">
        <p className="text-xs font-medium text-on-surface-variant">
          Multi-line Text Skeleton
        </p>
        <LoadingState variant="skeleton" shape="text" lines={3} />
      </div>

      {/* 6. Circular skeleton */}
      <div className="space-y-3 rounded-card border border-outline-variant bg-surface p-4">
        <p className="text-xs font-medium text-on-surface-variant">
          Circular Skeleton
        </p>
        <div className="flex items-center gap-3">
          <LoadingState variant="skeleton" shape="circle" size="md" />
          <div className="min-w-0 flex-1">
            <LoadingState variant="skeleton" shape="text" lines={2} size="sm" />
          </div>
        </div>
      </div>

      {/* 7. Rectangular skeleton */}
      <div className="space-y-2 rounded-card border border-outline-variant bg-surface p-4">
        <p className="text-xs font-medium text-on-surface-variant">
          Rectangular Skeleton
        </p>
        <LoadingState variant="skeleton" shape="rectangle" height={96} />
      </div>
    </div>
  </div>

  {/* Section & Full-Page Loading */}
  <div className="space-y-3">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <h3 className="text-sm font-medium text-on-surface-variant">
        Section & Full-Page Presentation
      </h3>

      <Button
        size="sm"
        variant="outline"
        onClick={() => setIsFullPageLoadingPreview(true)}
      >
        Preview Full-Page Loading
      </Button>
    </div>

    {/* 8. Section loading state */}
    <div className="rounded-card border border-outline-variant bg-background">
      <LoadingState
        variant="page"
        minHeight={220}
        title="Loading schedule"
        description="Fetching staff availability and appointments for Aakil's Studio."
      />
    </div>
  </div>

  {/* 9. Full-page loading presentation */}
  {isFullPageLoadingPreview && (
    <div className="fixed inset-0 z-50 bg-background">
      <div className="fixed right-6 top-6 z-10">
        <Button
          size="sm"
          variant="outline"
          onClick={() => setIsFullPageLoadingPreview(false)}
        >
          Exit Full-Page Preview
        </Button>
      </div>

      <LoadingState
        variant="page"
        fullScreen
        title="Preparing workspace"
        description="Loading your Olgax Book workspace settings and active bookings..."
      />
    </div>
  )}
</section>

<section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">EmptyState Component</h2>
    <p className="text-sm text-on-surface-variant">
      Centered empty-state placeholders for pages, cards, widgets, and search
      results with configurable sizes and optional primary/secondary actions.
    </p>
  </div>

  <div className="grid gap-4 md:grid-cols-2">
    {/* 1. Default empty state — No appointments */}
    <Card variant="outlined" padding="none">
      <EmptyState
        title="No appointments scheduled"
        description="New customer bookings for Aakil's Studio will appear here once scheduled."
      />
    </Card>

    {/* 2. Empty state with custom icon */}
    <Card variant="outlined" padding="none">
      <EmptyState
        icon={
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "24px" }}
          >
            design_services
          </span>
        }
        title="No services created"
        description="Add your first bookable service with duration and pricing to start accepting bookings."
      />
    </Card>

    {/* 3. Empty state with primary action */}
    <Card variant="outlined" padding="none">
      <EmptyState
        iconName="badge"
        title="No staff members added"
        description="Create staff profiles to assign services and configure weekly working schedules."
        actionLabel="Add Staff Member"
        onAction={() =>
          setLastEmptyStateAction("Action clicked: Open Add Staff Member modal.")
        }
      />
    </Card>

    {/* 4. Empty state with primary and secondary actions */}
    <Card variant="outlined" padding="none">
      <EmptyState
        iconName="calendar_month"
        title="No appointments scheduled"
        description="Create a booking manually or share your public booking link with customers."
        actionLabel="New Appointment"
        onAction={() =>
          setLastEmptyStateAction("Action clicked: Open New Appointment form.")
        }
        secondaryActionLabel="Copy Booking Link"
        onSecondaryAction={() =>
          setLastEmptyStateAction("Secondary clicked: Copied public booking link.")
        }
      />
    </Card>

    {/* 5. Search results not found */}
    <Card variant="outlined" padding="none">
      <EmptyState
        iconName="search_off"
        title="No matching search results"
        description='We could not find any appointments matching "keratin treatment". Try adjusting your filters or search terms.'
        actionLabel="Clear Filters"
        onAction={() =>
          setLastEmptyStateAction("Action clicked: Cleared appointment search filters.")
        }
      />
    </Card>

    {/* 6. Compact empty state (sm) */}
    <Card variant="outlined" padding="none">
      <EmptyState
        size="sm"
        iconName="notifications_none"
        title="No unread notifications"
        description="Booking confirmations and reminders will appear here."
      />
    </Card>
  </div>

  {/* 7. Large empty state (lg) */}
  <div className="rounded-card border border-outline-variant bg-background">
    <EmptyState
      size="lg"
      iconName="storefront"
      title="Set up your service catalog"
      description="Define your services, staff schedules, and bookable resources so customers can schedule appointments online."
      actionLabel="Create First Service"
      onAction={() =>
        setLastEmptyStateAction("Action clicked: Start service catalog setup.")
      }
      secondaryActionLabel="Import Catalog"
      onSecondaryAction={() =>
        setLastEmptyStateAction("Secondary clicked: Open catalog import.")
      }
    />
  </div>

  {/* 8. Informational empty state without action buttons */}
  <div className="rounded-card border border-outline-variant bg-surface-container-low/40">
    <EmptyState
      iconName="history"
      title="No past appointments yet"
      description="Completed and cancelled bookings will be archived here automatically for historical reporting."
    />
  </div>

  <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    {lastEmptyStateAction ??
      "Click any EmptyState action button above to test callback integration."}
  </div>
</section>

<section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">Pagination Component</h2>
    <p className="text-sm text-on-surface-variant">
      Controlled 1-based pagination with ellipsis truncation, results
      summaries, page-size selection, compact mode, and DataTable integration.
    </p>
  </div>

  <div className="space-y-4">
    {/* 1. Basic pagination (5 pages) */}
    <div className="space-y-2 rounded-card border border-outline-variant p-4">
      <p className="text-xs font-medium text-on-surface-variant">
        1. Basic Pagination (5 pages)
      </p>
      <Pagination
        currentPage={basicPage}
        totalPages={5}
        pageSize={10}
        onPageChange={setBasicPage}
        ariaLabel="Basic 5-page pagination"
      />
    </div>

    {/* 2. Large dataset pagination with ellipses */}
    <div className="space-y-2 rounded-card border border-outline-variant p-4">
      <p className="text-xs font-medium text-on-surface-variant">
        2. Large Dataset with Ellipses (25 pages)
      </p>
      <Pagination
        currentPage={largePage}
        totalCount={248}
        pageSize={10}
        onPageChange={setLargePage}
        ariaLabel="Large dataset pagination"
      />
    </div>

    {/* 3. Pagination with results summary */}
    <div className="space-y-2 rounded-card border border-outline-variant p-4">
      <p className="text-xs font-medium text-on-surface-variant">
        3. With Results Summary (Appointments)
      </p>
      <Pagination
        currentPage={summaryPage}
        totalCount={125}
        pageSize={10}
        showResultsSummary
        itemLabel="appointments"
        onPageChange={setSummaryPage}
        ariaLabel="Appointments summary pagination"
      />
    </div>

    {/* 4. Pagination with page-size selector */}
    <div className="space-y-2 rounded-card border border-outline-variant p-4">
      <p className="text-xs font-medium text-on-surface-variant">
        4. With Page-Size Selector (Customers)
      </p>
      <Pagination
        currentPage={selectorPage}
        totalCount={125}
        pageSize={selectorPageSize}
        showResultsSummary
        showPageSizeSelector
        itemLabel="customers"
        onPageChange={setSelectorPage}
        onPageSizeChange={(nextSize) => {
          setSelectorPageSize(nextSize)
          setSelectorPage(1)
        }}
        ariaLabel="Customers list pagination"
      />
    </div>

    <div className="grid gap-4 md:grid-cols-2">
      {/* 5. Compact pagination */}
      <div className="space-y-2 rounded-card border border-outline-variant p-4">
        <p className="text-xs font-medium text-on-surface-variant">
          5. Compact Mode
        </p>
        <Pagination
          compact
          currentPage={compactPage}
          totalCount={42}
          pageSize={10}
          showResultsSummary
          itemLabel="appointments"
          onPageChange={setCompactPage}
          ariaLabel="Compact appointment pagination"
        />
      </div>

      {/* 6. Single-page dataset */}
      <div className="space-y-2 rounded-card border border-outline-variant p-4">
        <p className="text-xs font-medium text-on-surface-variant">
          6. Single-Page Dataset (6 staff members)
        </p>
        <Pagination
          currentPage={1}
          totalCount={6}
          pageSize={10}
          showResultsSummary
          itemLabel="staff members"
          onPageChange={() => {}}
          ariaLabel="Single-page staff pagination"
        />
      </div>
    </div>

    {/* 7. Empty dataset */}
    <div className="space-y-2 rounded-card border border-outline-variant p-4">
      <p className="text-xs font-medium text-on-surface-variant">
        7. Empty Dataset (0 records)
      </p>
      <Pagination
        currentPage={1}
        totalCount={0}
        pageSize={10}
        showResultsSummary
        itemLabel="appointments"
        onPageChange={() => {}}
        ariaLabel="Empty dataset pagination"
      />
    </div>

    {/* 8. Responsive & DataTable composition */}
    <div className="space-y-4 rounded-card border border-outline-variant bg-background p-4">
      <div className="space-y-1">
        <p className="text-xs font-medium text-on-surface-variant">
          8. Responsive & DataTable Integration
        </p>
        <p className="text-xs text-on-surface-variant">
          Composed cleanly below DataTable using shared page and pageSize state.
        </p>
      </div>

      <DataTable
        ariaLabel="Paginated appointment records"
        columns={appointmentColumns}
        data={paginatedAppointments}
        getRowKey={(row) => row.id}
      />

      <Pagination
        currentPage={tablePage}
        totalCount={sampleAppointments.length}
        pageSize={tablePageSize}
        pageSizeOptions={[2, 3, 6]}
        showResultsSummary
        showPageSizeSelector
        itemLabel="appointments"
        onPageChange={setTablePage}
        onPageSizeChange={(nextSize) => {
          setTablePageSize(nextSize)
          setTablePage(1)
        }}
        ariaLabel="Appointment table pagination"
      />

      <Card variant="outlined" padding="sm" className="max-w-xs">
        <p className="mb-2 text-xs font-medium text-on-surface-variant">
          Narrow Container (max-w-xs)
        </p>
        <Pagination
          compact
          currentPage={narrowPage}
          totalCount={30}
          pageSize={5}
          showResultsSummary
          itemLabel="bookings"
          onPageChange={setNarrowPage}
          ariaLabel="Narrow container pagination"
        />
      </Card>
    </div>
  </div>
</section>

<section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
  <div className="space-y-1">
    <h2 className="text-lg font-semibold">Tabs Component</h2>
    <p className="text-sm text-on-surface-variant">
      Accessible WAI-ARIA tabs supporting underline, pills, and contained
      variants, controlled/uncontrolled modes, icons, badges, disabled states,
      full-width layouts, and vertical orientation.
    </p>
  </div>

  {/* 1. Basic Underline Tabs (Uncontrolled) */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Underline Variant — Uncontrolled Settings Tabs
    </h3>
    <Tabs
      variant="underline"
      defaultValue="general"
      tabs={settingsUnderlineTabs}
      ariaLabel="Workspace settings tabs"
    />
  </div>

  {/* 2. Pills Tabs with Badges & Disabled Tab (Controlled) */}
  <div className="space-y-3">
    <div className="flex flex-wrap items-center justify-between gap-3">
      <h3 className="text-sm font-medium text-on-surface-variant">
        Pills Variant — Controlled Appointments Tabs (with Badges & Disabled)
      </h3>

      <div className="flex items-center gap-2">
        <Button
          size="sm"
          variant="outline"
          onClick={() => setAppointmentTab("upcoming")}
        >
          Jump to Upcoming
        </Button>
        <Button
          size="sm"
          variant="outline"
          onClick={() => setAppointmentTab("completed")}
        >
          Jump to Completed
        </Button>
      </div>
    </div>

    <Tabs
      variant="pills"
      value={appointmentTab}
      onChange={setAppointmentTab}
      tabs={appointmentPillsTabs}
      ariaLabel="Appointment status filter tabs"
    />
  </div>

  {/* 3. Contained Tabs with Icons & Badges */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Contained Variant — Staff Tabs with Icons
    </h3>
    <Tabs
      variant="contained"
      defaultValue="all-staff"
      tabs={staffContainedTabs}
      ariaLabel="Staff status tabs"
    />
  </div>

  {/* 4. Full-Width Tabs */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Full-Width Tabs
    </h3>
    <Tabs
      variant="contained"
      fullWidth
      defaultValue="fw-all"
      tabs={fullWidthAppointmentTabs}
      ariaLabel="Full-width appointment tabs"
    />
  </div>

  {/* 5. Vertical Tabs */}
  <div className="space-y-3">
    <h3 className="text-sm font-medium text-on-surface-variant">
      Vertical Orientation
    </h3>
    <Tabs
      variant="underline"
      orientation="vertical"
      defaultValue="v-general"
      tabs={verticalSettingsTabs}
      ariaLabel="Vertical workspace settings tabs"
    />
  </div>
</section>

<section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
  <div className="flex flex-wrap items-start justify-between gap-3">
    <div className="space-y-1">
      <h2 className="text-lg font-semibold">ServiceCard Component</h2>
      <p className="text-sm text-on-surface-variant">
        Presentational service cards displaying pricing, ISO currencies,
        durations, optional imagery/staff counts, status badges, and contextual
        actions.
      </p>
    </div>

    <Button
      size="sm"
      variant="outline"
      onClick={() => {
        setDemoServices(initialDemoServices)
        setLastServiceCardEvent("Reset demo services catalog.")
      }}
    >
      Reset Services
    </Button>
  </div>

  {demoServices.length === 0 ? (
    <Card variant="outlined" padding="none">
      <EmptyState
        iconName="design_services"
        title="All demo services removed"
        description="Reset the showcase catalog to preview active, inactive, multi-currency, and media-enabled ServiceCards."
        actionLabel="Restore Demo Services"
        onAction={() => {
          setDemoServices(initialDemoServices)
          setLastServiceCardEvent("Restored demo services catalog.")
        }}
      />
    </Card>
  ) : (
    <div className="grid gap-5 md:grid-cols-2">
      {demoServices.map((service) => (
        <ServiceCard
          key={service.id}
          id={service.id}
          name={service.name}
          description={service.description}
          category={service.category}
          price={service.price}
          currency={service.currency}
          durationMinutes={service.durationMinutes}
          status={service.status}
          imageUrl={service.imageUrl}
          imageAlt={service.imageAlt}
          staffCount={service.staffCount}
          icon={
            service.iconName ? (
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "20px" }}
              >
                {service.iconName}
              </span>
            ) : undefined
          }
          onView={(id) =>
            setLastServiceCardEvent(
              `View clicked: ${service.name} (${id})`
            )
          }
          onEdit={(id) =>
            setLastServiceCardEvent(
              `Edit clicked: ${service.name} (${id})`
            )
          }
          onToggleStatus={handleToggleServiceStatus}
          onDelete={handleDeleteDemoService}
        />
      ))}
    </div>
  )}

  <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    {lastServiceCardEvent ??
      "Use View, Edit, or the three-dot menu to test status toggling, viewing, editing, and deletion."}
  </div>
</section>

<section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
  <div className="flex flex-wrap items-start justify-between gap-3">
    <div className="space-y-1">
      <h2 className="text-lg font-semibold">StaffCard Component</h2>
      <p className="text-sm text-on-surface-variant">
        Presentational staff profile cards supporting optional login/contact
        fields, image or initials avatars, service/appointment counts, status
        badges, and contextual actions.
      </p>
    </div>

    <Button
      size="sm"
      variant="outline"
      onClick={() => {
        setDemoStaff(initialDemoStaff)
        setLastStaffCardEvent("Reset demo staff profiles.")
      }}
    >
      Reset Staff
    </Button>
  </div>

  {demoStaff.length === 0 ? (
    <Card variant="outlined" padding="none">
      <EmptyState
        iconName="badge"
        title="All demo staff removed"
        description="Reset the showcase directory to preview active, inactive, avatar-fallback, and loginless staff cards."
        actionLabel="Restore Demo Staff"
        onAction={() => {
          setDemoStaff(initialDemoStaff)
          setLastStaffCardEvent("Restored demo staff profiles.")
        }}
      />
    </Card>
  ) : (
    <div className="grid gap-5 md:grid-cols-2">
      {demoStaff.map((member) => (
        <StaffCard
          key={member.id}
          id={member.id}
          name={member.name}
          role={member.role}
          description={member.description}
          imageUrl={member.imageUrl}
          imageAlt={member.imageAlt}
          email={member.email}
          phone={member.phone}
          status={member.status}
          serviceCount={member.serviceCount}
          appointmentCount={member.appointmentCount}
          availabilityLabel={member.availabilityLabel}
          onView={(id) =>
            setLastStaffCardEvent(
              `View profile clicked: ${member.name} (${id})`
            )
          }
          onEdit={(id) =>
            setLastStaffCardEvent(
              `Edit staff clicked: ${member.name} (${id})`
            )
          }
          onToggleStatus={handleToggleStaffStatus}
          onDelete={handleDeleteDemoStaff}
        />
      ))}
    </div>
  )}

  <div className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant">
    {lastStaffCardEvent ??
      "Use View, Edit, or the three-dot menu to test staff profile actions."}
  </div>
</section>

        <section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
          <div className="space-y-1">
            <h2 className="text-lg font-semibold">TimeSlot Component</h2>
            <p className="text-sm text-on-surface-variant">
              Selectable appointment time slot button supporting available,
              selected, unavailable, and disabled states with optional start and
              end times.
            </p>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-semibold text-on-surface">
              States &amp; Display Variants
            </h3>
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
              <div className="space-y-1.5">
                <p className="text-xs font-medium text-on-surface-variant">
                  Available
                </p>
                <TimeSlot time="09:00 AM" />
              </div>

              <div className="space-y-1.5">
                <p className="text-xs font-medium text-on-surface-variant">
                  Selected
                </p>
                <TimeSlot time="10:30 AM" selected />
              </div>

              <div className="space-y-1.5">
                <p className="text-xs font-medium text-on-surface-variant">
                  Unavailable
                </p>
                <TimeSlot time="11:15 AM" available={false} />
              </div>

              <div className="space-y-1.5">
                <p className="text-xs font-medium text-on-surface-variant">
                  Disabled
                </p>
                <TimeSlot time="03:15 PM" disabled />
              </div>

              <div className="space-y-1.5">
                <p className="text-xs font-medium text-on-surface-variant">
                  Start &amp; End Time
                </p>
                <TimeSlot time="01:00 PM" endTime="01:45 PM" />
              </div>

              <div className="space-y-1.5">
                <p className="text-xs font-medium text-on-surface-variant">
                  Extended Label
                </p>
                <TimeSlot
                  time="12:30 PM (Extended)"
                  endTime="02:00 PM EST"
                />
              </div>
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h3 className="text-sm font-semibold text-on-surface">
                  Interactive Responsive Grid
                </h3>
                <p className="text-xs text-on-surface-variant">
                  Click or focus and press Enter or Space to select an available
                  time slot.
                </p>
              </div>
              {selectedTimeSlot && (
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => setSelectedTimeSlotId(null)}
                >
                  Clear selection
                </Button>
              )}
            </div>

            <div
              role="group"
              aria-label="Available appointment time slots"
              className="grid grid-cols-2 gap-3 sm:grid-cols-3 md:grid-cols-4"
            >
              {demoTimeSlots.map((slot) => (
                <TimeSlot
                  key={slot.id}
                  time={slot.time}
                  endTime={slot.endTime}
                  available={slot.available}
                  disabled={slot.disabled}
                  selected={selectedTimeSlotId === slot.id}
                  onSelect={() => setSelectedTimeSlotId(slot.id)}
                />
              ))}
            </div>

            <div
              aria-live="polite"
              className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant"
            >
              {selectedTimeSlot ? (
                <span>
                  Selected time slot:{" "}
                  <strong className="font-semibold text-on-surface">
                    {selectedTimeSlot.time} – {selectedTimeSlot.endTime}
                  </strong>
                </span>
              ) : (
                "No time slot selected. Choose an available slot above."
              )}
            </div>
          </div>
        </section>

        <section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
          <div className="space-y-1">
            <h2 className="text-lg font-semibold">AppointmentCard Component</h2>
            <p className="text-sm text-on-surface-variant">
              Compact appointment summary cards showing customer avatar/initials,
              multi-service lists, optional staff assignment, status badges,
              amounts, notes, and contextual actions.
            </p>
          </div>

          <div className="space-y-3">
            <h3 className="text-sm font-semibold text-on-surface">
              Statuses, Multi-Service &amp; Edge Cases
            </h3>
            <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
              {staticDemoAppointments.map((appointment) => (
                <AppointmentCard
                  key={appointment.id}
                  id={appointment.id}
                  customerName={appointment.customerName}
                  customerImageUrl={appointment.customerImageUrl}
                  customerImageAlt={appointment.customerImageAlt}
                  services={appointment.services}
                  staffName={appointment.staffName}
                  date={appointment.date}
                  startTime={appointment.startTime}
                  endTime={appointment.endTime}
                  status={appointment.status}
                  totalAmount={appointment.totalAmount}
                  currency={appointment.currency}
                  notes={appointment.notes}
                />
              ))}
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <h3 className="text-sm font-semibold text-on-surface">
                  Interactive Actions Demo
                </h3>
                <p className="text-xs text-on-surface-variant">
                  Trigger View, Edit, or Cancel via action buttons or the
                  contextual dropdown menu.
                </p>
              </div>
              {hasCancelledInteractiveAppointment && (
                <Button
                  variant="outline"
                  size="sm"
                  onClick={handleResetDemoAppointments}
                >
                  Reset demo
                </Button>
              )}
            </div>

            <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
              {interactiveAppointments.map((appointment) => (
                <AppointmentCard
                  key={appointment.id}
                  id={appointment.id}
                  customerName={appointment.customerName}
                  services={appointment.services}
                  staffName={appointment.staffName}
                  date={appointment.date}
                  startTime={appointment.startTime}
                  endTime={appointment.endTime}
                  status={appointment.status}
                  totalAmount={appointment.totalAmount}
                  currency={appointment.currency}
                  notes={appointment.notes}
                  onView={(id) =>
                    setLastAppointmentCardEvent(
                      `View appointment clicked: ${appointment.customerName} (${id})`
                    )
                  }
                  onEdit={(id) =>
                    setLastAppointmentCardEvent(
                      `Edit appointment clicked: ${appointment.customerName} (${id})`
                    )
                  }
                  onCancel={
                    appointment.status !== "cancelled"
                      ? handleCancelDemoAppointment
                      : undefined
                  }
                />
              ))}
            </div>

            <div
              aria-live="polite"
              className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant"
            >
              {lastAppointmentCardEvent ??
                "Use View, Edit, Cancel, or the three-dot menu to test appointment actions."}
            </div>
          </div>
        </section>

        <section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
          <div className="space-y-1">
            <h2 className="text-lg font-semibold">AppointmentStatus Component</h2>
            <p className="text-sm text-on-surface-variant">
              Standardized appointment lifecycle indicators built on Badge for
              cards, tables, and detail headers.
            </p>
          </div>

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">Sizes</h3>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-on-surface-variant">
                Medium (Default)
              </p>
              <div className="flex flex-wrap items-center gap-2.5">
                {allAppointmentStatuses.map((status) => (
                  <AppointmentStatusBadge
                    key={`md-${status}`}
                    status={status}
                    size="md"
                  />
                ))}
              </div>
            </div>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-on-surface-variant">
                Small
              </p>
              <div className="flex flex-wrap items-center gap-2">
                {allAppointmentStatuses.map((status) => (
                  <AppointmentStatusBadge
                    key={`sm-${status}`}
                    status={status}
                    size="sm"
                  />
                ))}
              </div>
            </div>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-on-surface-variant">
                Large
              </p>
              <div className="flex flex-wrap items-center gap-3">
                {allAppointmentStatuses.map((status) => (
                  <AppointmentStatusBadge
                    key={`lg-${status}`}
                    status={status}
                    size="lg"
                  />
                ))}
              </div>
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">
              Icon &amp; Label Presentations
            </h3>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-on-surface-variant">
                With Icons
              </p>
              <div className="flex flex-wrap items-center gap-2.5">
                {allAppointmentStatuses.map((status) => (
                  <AppointmentStatusBadge
                    key={`with-icon-${status}`}
                    status={status}
                    showIcon
                  />
                ))}
              </div>
            </div>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-on-surface-variant">
                Without Icons
              </p>
              <div className="flex flex-wrap items-center gap-2.5">
                {allAppointmentStatuses.map((status) => (
                  <AppointmentStatusBadge
                    key={`no-icon-${status}`}
                    status={status}
                    showIcon={false}
                  />
                ))}
              </div>
            </div>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-on-surface-variant">
                Label-Free (with accessible sr-only text &amp; title tooltip)
              </p>
              <div className="flex flex-wrap items-center gap-2.5">
                {allAppointmentStatuses.map((status) => (
                  <AppointmentStatusBadge
                    key={`no-label-${status}`}
                    status={status}
                    showLabel={false}
                  />
                ))}
              </div>
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <div className="space-y-1">
              <h3 className="text-sm font-semibold text-on-surface">
                In Context — Detail Header &amp; Table Layout
              </h3>
              <p className="text-xs text-on-surface-variant">
                Consistent status indicators across an appointment summary bar
                and a DataTable listing.
              </p>
            </div>

            <div className="flex flex-wrap items-center justify-between gap-3 rounded-control border border-outline-variant bg-surface-container-low/60 px-4 py-3">
              <div className="min-w-0">
                <p className="text-sm font-semibold text-on-surface">
                  Appointment #APT-2048 · Sarah Jenkins
                </p>
                <p className="text-xs text-on-surface-variant">
                  Nov 30, 2026 · 09:30 AM – 10:15 AM · Haircut &amp; Styling
                </p>
              </div>
              <AppointmentStatusBadge status="confirmed" size="lg" />
            </div>

            <DataTable
              columns={appointmentStatusTableColumns}
              data={appointmentStatusTableRows}
              getRowKey={(row) => row.id}
              ariaLabel="Appointments with AppointmentStatus badges"
            />
          </div>
        </section>

        <section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
          <div className="space-y-1">
            <h2 className="text-lg font-semibold">BookingSummary Component</h2>
            <p className="text-sm text-on-surface-variant">
              Reusable booking summary card displaying appointment schedule,
              selected service snapshots, optional per-service staff assignment,
              multi-currency price breakdowns, notes, and actions.
            </p>
          </div>

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">
              Standard, Multi-Service, Pricing &amp; Compact Variants
            </h3>

            <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-2">
              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  1. Complete Single-Service Booking (USD, Discount, Deposit
                  &amp; Notes)
                </p>
                <BookingSummary
                  services={singleBookingService}
                  customerName="Sarah Jenkins"
                  date="Dec 04, 2026"
                  startTime="09:30 AM"
                  endTime="10:30 AM"
                  currency="USD"
                  subtotal={80}
                  discount={10}
                  depositAmount={25}
                  totalAmount={70}
                  notes="Client prefers fragrance-free styling products."
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  2. Multi-Service, Mixed/Unassigned Staff &amp; Zero Values
                  (LKR)
                </p>
                <BookingSummary
                  services={multiStaffBookingServices}
                  customerName="Nimal Perera"
                  date="Dec 05, 2026"
                  startTime="11:00 AM"
                  endTime="01:00 PM"
                  currency="LKR"
                  subtotal={10200}
                  discount={0}
                  depositAmount={0}
                  totalAmount={10200}
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  3. Compact Summary, Unassigned Staff &amp; No Customer Details
                  (EUR)
                </p>
                <BookingSummary
                  services={compactUnassignedBookingServices}
                  date="Dec 06, 2026"
                  startTime="02:15 PM"
                  endTime="03:00 PM"
                  currency="EUR"
                  totalAmount={65}
                  compact
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  4. Long Customer &amp; Service Names (GBP)
                </p>
                <BookingSummary
                  services={longNameBookingServices}
                  customerName="Dr. Alexandrina Bartholomew-Montgomery III"
                  date="Dec 07, 2026"
                  startTime="10:00 AM"
                  endTime="01:00 PM"
                  currency="GBP"
                  subtotal={450}
                  discount={45}
                  depositAmount={100}
                  totalAmount={405}
                  notes="Ensure Conference Suite B projector and printed handouts are prepared prior to guest arrival."
                />
              </div>
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">
              Interactive Actions &amp; Confirming State
            </h3>

            <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-2">
              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  Interactive Edit &amp; Confirm Booking
                </p>
                <BookingSummary
                  services={interactiveBookingServices}
                  customerName="Amaya Fernando"
                  date="Dec 08, 2026"
                  startTime="03:30 PM"
                  endTime="04:35 PM"
                  currency="USD"
                  subtotal={80}
                  totalAmount={80}
                  notes="Arriving 5 minutes before appointment."
                  onEdit={handleInteractiveBookingEdit}
                  onConfirm={handleInteractiveBookingConfirm}
                  isConfirming={isBookingConfirming}
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  Confirming / Loading Button State Preview (Compact)
                </p>
                <BookingSummary
                  services={compactUnassignedBookingServices}
                  customerName="Lucas Meyer"
                  date="Dec 09, 2026"
                  startTime="04:00 PM"
                  currency="EUR"
                  subtotal={65}
                  depositAmount={20}
                  totalAmount={65}
                  compact
                  isConfirming
                  onEdit={() => {}}
                  onConfirm={() => {}}
                />
              </div>
            </div>

            <div
              aria-live="polite"
              className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant"
            >
              {lastBookingSummaryEvent ??
                "Use Edit or Confirm Booking above to test BookingSummary action states."}
            </div>
          </div>
        </section>

        <section className="space-y-6 rounded-card border border-outline-variant bg-surface p-6">
          <div className="space-y-1">
            <h2 className="text-lg font-semibold">PaymentSummary Component</h2>
            <p className="text-sm text-on-surface-variant">
              Reusable payment summary displaying total amounts, payment
              statuses, optional deposits and refunds, safe remaining balance
              derivation, transaction metadata, and retry or details actions.
            </p>
          </div>

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">
              Payment Statuses, Deposits, References &amp; Zero Values
            </h3>

            <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-2">
              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  1. Fully Paid with Deposit &amp; Reference (USD)
                </p>
                <PaymentSummary
                  currency="USD"
                  totalAmount={120}
                  depositAmount={30}
                  paidAmount={120}
                  status="paid"
                  paymentMethod="Visa •••• 4242"
                  transactionReference="txn_9f4a21c8b7"
                  paymentDate="Dec 01, 2026 · 09:42 AM"
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  2. Unpaid with Zero Paid &amp; Zero Refunded (LKR)
                </p>
                <PaymentSummary
                  currency="LKR"
                  totalAmount={7500}
                  paidAmount={0}
                  refundedAmount={0}
                  status="unpaid"
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  3. Pending (Unknown Paid Amount Omitted, EUR)
                </p>
                <PaymentSummary
                  currency="EUR"
                  totalAmount={85}
                  status="pending"
                  paymentMethod="Bank Transfer"
                  transactionReference="ref_sepa_20261202_004"
                  paymentDate="Dec 02, 2026 · 11:15 AM"
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  4. Partially Paid Deposit (USD)
                </p>
                <PaymentSummary
                  currency="USD"
                  totalAmount={150}
                  depositAmount={45}
                  paidAmount={45}
                  status="partially-paid"
                  paymentMethod="Mastercard •••• 8819"
                  transactionReference="dep_4c89e1a032"
                  paymentDate="Dec 02, 2026 · 01:05 PM"
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  5. Failed Payment with Long Reference (GBP)
                </p>
                <PaymentSummary
                  currency="GBP"
                  totalAmount={95}
                  paidAmount={0}
                  status="failed"
                  paymentMethod="Card •••• 1104"
                  transactionReference="pi_3Qx8Lk92mNpQrStUvWxYz0123456789abcdef9876543210"
                  paymentDate="Dec 02, 2026 · 02:20 PM"
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  6. Refunded Payment (USD)
                </p>
                <PaymentSummary
                  currency="USD"
                  totalAmount={110}
                  paidAmount={110}
                  refundedAmount={110}
                  status="refunded"
                  paymentMethod="Visa •••• 4242"
                  transactionReference="re_7b31d8f402"
                  paymentDate="Dec 03, 2026 · 04:10 PM"
                />
              </div>
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">
              Compact &amp; Hidden Breakdown Layouts
            </h3>

            <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-2">
              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  Compact Presentation
                </p>
                <PaymentSummary
                  currency="USD"
                  totalAmount={200}
                  depositAmount={50}
                  paidAmount={50}
                  status="partially-paid"
                  paymentMethod="Visa •••• 4242"
                  compact
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  Breakdown Hidden (showBreakdown=false)
                </p>
                <PaymentSummary
                  currency="EUR"
                  totalAmount={65}
                  paidAmount={65}
                  status="paid"
                  paymentMethod="Apple Pay"
                  transactionReference="ap_20261203_8831"
                  paymentDate="Dec 03, 2026 · 05:00 PM"
                  showBreakdown={false}
                />
              </div>
            </div>
          </div>

          <Divider />

          <div className="space-y-4">
            <h3 className="text-sm font-semibold text-on-surface">
              Interactive Retry, View Details &amp; Processing State
            </h3>

            <div className="grid grid-cols-1 items-start gap-6 lg:grid-cols-2">
              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  Interactive Failed Payment Actions
                </p>
                <PaymentSummary
                  currency="USD"
                  totalAmount={135}
                  paidAmount={0}
                  status="failed"
                  paymentMethod="Card •••• 9012"
                  transactionReference="ch_demo_failed_9941"
                  paymentDate="Dec 03, 2026 · 06:15 PM"
                  onRetry={handlePaymentRetry}
                  onViewDetails={handlePaymentViewDetails}
                  isProcessing={isPaymentRetrying}
                />
              </div>

              <div className="space-y-2">
                <p className="text-xs font-medium text-on-surface-variant">
                  Processing / Loading State Preview (Compact)
                </p>
                <PaymentSummary
                  currency="GBP"
                  totalAmount={95}
                  paidAmount={0}
                  status="failed"
                  paymentMethod="Card •••• 1104"
                  compact
                  isProcessing
                  onRetry={() => {}}
                  onViewDetails={() => {}}
                />
              </div>
            </div>

            <div
              aria-live="polite"
              className="rounded-control bg-surface-container-low px-4 py-2.5 text-xs text-on-surface-variant"
            >
              {lastPaymentSummaryEvent ??
                "Use View Details or Retry Payment above to test PaymentSummary actions."}
            </div>
          </div>
        </section>

        <footer className="text-center text-sm text-on-surface-variant">
          Olgax Book · Shared UI Foundation
        </footer>

      </div>
    </main>
  )
}

export default ComponentShowcasePage

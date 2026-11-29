
import Button from "./components/ui/Button"
import Input from "./components/ui/Input"
import Textarea from "./components/ui/Textarea"
import Select from "./components/ui/Select"
import Checkbox from "./components/ui/Checkbox"
import Badge from "./components/ui/Badge"
import Card from "./components/ui/Card"
import Divider from "./components/ui/Divider"
import { useEffect, useRef, useState } from "react"
import type { FormEvent } from "react"
import AppSidebar from "./components/layout/AppSidebar"
import type { SidebarItem } from "./components/layout/AppSidebar"
import AppHeader from "./components/layout/AppHeader"
import WorkspaceSwitcher from "./components/layout/WorkspaceSwitcher"
import type { Workspace } from "./components/layout/WorkspaceSwitcher"
import PageHeader from "./components/layout/PageHeader"
import PageContainer from "./components/layout/PageContainer"
import DataTable from "./components/ui/DataTable"
import type {
  DataTableColumn,
  DataTableSortState,
} from "./components/ui/DataTable"
import Modal from "./components/ui/Modal"
import type { ModalSize } from "./components/ui/Modal"
import ConfirmationDialog from "./components/ui/ConfirmationDialog"
import DropdownMenu from "./components/ui/DropdownMenu"
import type { DropdownMenuEntry } from "./components/ui/DropdownMenu"
import Toast from "./components/ui/Toast"
import type {
  ToastAction,
  ToastPosition,
  ToastVariant,
} from "./components/ui/Toast"
import Alert from "./components/ui/Alert"
import LoadingState from "./components/ui/LoadingState"
import EmptyState from "./components/ui/EmptyState"
import Pagination from "./components/ui/Pagination"
import Tabs from "./components/ui/Tabs"
import type { TabItem } from "./components/ui/Tabs"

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

function App() {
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

        <footer className="text-center text-sm text-on-surface-variant">
          Olgax Book · Shared UI Foundation
        </footer>

      </div>
    </main>
  )
}

export default App

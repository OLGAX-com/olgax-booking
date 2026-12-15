import { useState } from "react"
import AppHeader from "../../components/layout/AppHeader"
import AppSidebar from "../../components/layout/AppSidebar"
import type { SidebarItem } from "../../components/layout/AppSidebar"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Toast from "../../components/ui/Toast"
import DashboardOverviewPage from "./DashboardOverviewPage"
import {
  mockEmptyDashboardOverview,
  mockOwnerDashboardOverview,
  mockStaffDashboardOverview,
} from "./mockDashboardData"

type PreviewDatasetKey = "owner" | "staff" | "empty"

const sidebarItems: SidebarItem[] = [
  { key: "dashboard", label: "Dashboard", icon: "dashboard" },
  { key: "appointments", label: "Appointments", icon: "calendar_month" },
  { key: "customers", label: "Customers", icon: "group" },
  { key: "services", label: "Services", icon: "design_services" },
  { key: "staff", label: "Staff", icon: "badge" },
  { key: "payments", label: "Payments", icon: "payments" },
  { key: "notifications", label: "Notifications", icon: "notifications" },
  { key: "analytics", label: "Analytics", icon: "bar_chart" },
  { key: "members", label: "Members", icon: "manage_accounts" },
  { key: "settings", label: "Settings", icon: "settings" },
]

const datasetMap = {
  owner: mockOwnerDashboardOverview,
  staff: mockStaffDashboardOverview,
  empty: mockEmptyDashboardOverview,
}

/**
 * Isolated full-shell preview wrapper for Module 5 Dashboard (`M5-F01`),
 * combining the shared `AppSidebar` and `AppHeader` with `DashboardOverviewPage`
 * so the layout matches the Figma design without modifying `App.tsx`.
 */
function DashboardPreviewShell() {
  const [activeDataset, setActiveDataset] =
    useState<PreviewDatasetKey>("owner")
  const [activeNav, setActiveNav] = useState("dashboard")
  const [toastMessage, setToastMessage] = useState<string | null>(null)

  const currentData = datasetMap[activeDataset]

  const notifyAction = (label: string) => {
    setToastMessage(`${label} (preview action — connects after SF-08 & Task 71)`)
  }

  return (
    <div className="flex min-h-screen bg-background text-on-surface">
      <AppSidebar
        businessName={currentData.businessName}
        items={sidebarItems}
        activeItem={activeNav}
        onNavigate={(key) => {
          setActiveNav(key)
          if (key !== "dashboard") {
            notifyAction(`Navigate to ${key}`)
          }
        }}
        className="hidden lg:flex"
      />

      <div className="flex min-w-0 flex-1 flex-col">
        <AppHeader
          title="Workspace / Overview"
          businessName={currentData.businessName}
          userName={currentData.viewerFullName ?? currentData.viewerDisplayName}
          userRole={currentData.viewerRole}
          notificationCount={2}
          onSearch={() => notifyAction("Search")}
          onNotifications={() => notifyAction("Notifications")}
          onProfileClick={() => notifyAction("Profile menu")}
          actions={
            <div className="flex items-center gap-2">
              <Badge variant="default" size="sm" className="hidden md:inline-flex">
                {currentData.businessTimeZone}
              </Badge>
              <Button
                variant="primary"
                size="sm"
                onClick={() => notifyAction("New Appointment")}
              >
                + New Appointment
              </Button>
            </div>
          }
        />

        {/* Preview State Switcher Bar */}
        <div className="border-b border-outline-variant bg-surface-container-low/60 px-6 py-2">
          <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-2 text-xs">
            <span className="font-medium text-on-surface-variant">
              Module 5 UI Preview Mode:
            </span>
            <div className="flex flex-wrap items-center gap-1.5">
              {(
                [
                  { key: "owner", label: "Owner View (Figma)" },
                  { key: "staff", label: "Staff View (D2)" },
                  { key: "empty", label: "New Business Empty State" },
                ] as const
              ).map((mode) => (
                <button
                  key={mode.key}
                  type="button"
                  onClick={() => setActiveDataset(mode.key)}
                  className={[
                    "rounded-control px-2.5 py-1 text-xs font-medium transition-colors",
                    activeDataset === mode.key
                      ? "bg-primary text-white"
                      : "border border-outline-variant bg-surface text-on-surface hover:bg-surface-container-low",
                  ].join(" ")}
                >
                  {mode.label}
                </button>
              ))}
            </div>
          </div>
        </div>

        <main className="flex-1">
          <DashboardOverviewPage
            data={currentData}
            onContinueSetup={() => notifyAction("Continue setup")}
            onViewBookingPage={() => notifyAction("View Booking Page")}
            onCreateAppointment={() => notifyAction("Create Appointment")}
            onViewAllAppointments={() => notifyAction("View all appointments")}
            onSelectAppointment={(id) => notifyAction(`Open appointment ${id}`)}
            onAddService={() => notifyAction("Add Service")}
            onAddStaffMember={() => notifyAction("Add Staff Member")}
            onShareBookingPage={() => notifyAction("Share Booking Page")}
          />
        </main>

        <footer className="border-t border-outline-variant bg-surface px-6 py-4 text-xs text-on-surface-variant">
          <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-2">
            <span>
              {currentData.businessName} · Powered by Olgax Book Architecture
            </span>
            <span>Module 5 Dashboard Preview (`M5-F01`)</span>
          </div>
        </footer>
      </div>

      {toastMessage && (
        <Toast
          isOpen
          variant="info"
          title="Preview interaction"
          message={toastMessage}
          onClose={() => setToastMessage(null)}
        />
      )}
    </div>
  )
}

export default DashboardPreviewShell

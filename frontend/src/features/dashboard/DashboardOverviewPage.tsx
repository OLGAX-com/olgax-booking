import { FadeIn } from "../../components/motion"
import { useState } from "react"
import PageContainer from "../../components/layout/PageContainer"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import EmptyState from "../../components/ui/EmptyState"
import LoadingState from "../../components/ui/LoadingState"
import BookingOverviewCard from "./components/BookingOverviewCard"
import DashboardKpiGrid from "./components/DashboardKpiGrid"
import QuickActionsCard from "./components/QuickActionsCard"
import RecentActivityCard from "./components/RecentActivityCard"
import SetupChecklistCard from "./components/SetupChecklistCard"
import TodaysAppointmentsCard from "./components/TodaysAppointmentsCard"
import UpcomingSpotlightCard from "./components/UpcomingSpotlightCard"
import WorkspaceExperienceCard from "./components/WorkspaceExperienceCard"
import { getTimeOfDayGreeting } from "./mappers"
import type { BusinessDashboardOverview, RevenueSummaryPeriod } from "./types"

export interface DashboardOverviewPageProps {
  /** Overview payload from `M5-F01`. */
  data?: BusinessDashboardOverview | null
  loading?: boolean
  errorMessage?: string | null
  onRetry?: () => void
  onContinueSetup?: () => void
  onViewBookingPage?: () => void
  onCreateAppointment?: () => void
  onViewAllAppointments?: () => void
  onSelectAppointment?: (appointmentId: string) => void
  onAddService?: () => void
  onAddStaffMember?: () => void
  onShareBookingPage?: () => void
}

/**
 * Module 5 Business Overview Dashboard (`M5-F01` / Task `72`).
 * Renders inside the shared `SF-08` app shell and gracefully handles loading,
 * error, empty new-business, and `Staff` role-scoped states.
 */
function DashboardOverviewPage({
  data = null,
  loading = false,
  errorMessage = null,
  onRetry,
  onContinueSetup,
  onViewBookingPage,
  onCreateAppointment,
  onViewAllAppointments,
  onSelectAppointment,
  onAddService,
  onAddStaffMember,
  onShareBookingPage,
}: DashboardOverviewPageProps) {
  const [revenuePeriod, setRevenuePeriod] =
    useState<RevenueSummaryPeriod>("today")
  const [setupDismissed, setSetupDismissed] = useState(false)

  if (loading) {
    return (
      <PageContainer className="space-y-6">
        <LoadingState
          variant="skeleton"
          lines={2}
          height={28}
          ariaLabel="Loading dashboard header"
        />
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {Array.from({ length: 4 }, (_, index) => (
            <Card key={index} variant="elevated" padding="md">
              <LoadingState
                variant="skeleton"
                shape="rectangle"
                height={96}
                ariaLabel="Loading metric card"
              />
            </Card>
          ))}
        </div>
        <Card variant="elevated" padding="md">
          <LoadingState
            variant="skeleton"
            shape="rectangle"
            height={240}
            ariaLabel="Loading today's appointments"
          />
        </Card>
      </PageContainer>
    )
  }

  if (errorMessage) {
    return (
      <PageContainer>
        <Alert
          variant="error"
          title="Unable to load dashboard overview"
          description={errorMessage}
          actionLabel={onRetry ? "Retry" : undefined}
          onAction={onRetry}
        />
      </PageContainer>
    )
  }

  if (!data) {
    return (
      <PageContainer>
        <Card variant="outlined" padding="lg">
          <EmptyState
            iconName="dashboard"
            title="No workspace data available"
            description="Select or create a business workspace to view your operational overview."
          />
        </Card>
      </PageContainer>
    )
  }

  const isAdminOrOwner =
    data.viewerRole === "Owner" || data.viewerRole === "Admin"
  const isNewlyCreatedBusiness =
    isAdminOrOwner &&
    data.todayAppointmentCount === 0 &&
    data.upcomingAppointments.length === 0 &&
    (data.activeCounts?.services ?? 0) === 0 &&
    (data.activeCounts?.staffMembers ?? 0) === 0

  const greeting = getTimeOfDayGreeting(data.businessTimeZone)
  const todaysAppointments = data.upcomingAppointments.filter(
    (item) => item.dateLabel === data.formattedDate
  )
  const spotlightAppointment = data.upcomingAppointments[0] ?? null
  const showSetupBanner =
    isAdminOrOwner &&
    !setupDismissed &&
    Boolean(data.setupProgress) &&
    (data.setupProgress?.completedCount ?? 0) <
      (data.setupProgress?.totalCount ?? 0)

  return (
    <PageContainer className="space-y-6">
      {/* Hero Greeting Card */}
      <FadeIn>
        <Card
          variant="elevated"
          padding="lg"
          className="relative overflow-hidden border border-primary-border/60 bg-linear-to-r from-surface via-surface to-teal-50"
        >
          <div
            aria-hidden="true"
            className="pointer-events-none absolute -top-16 -right-16 size-56 rounded-full bg-primary/[0.06] blur-2xl"
          />
          <div className="relative flex flex-col gap-5 xl:flex-row xl:items-center xl:justify-between">
            <div className="min-w-0 space-y-2.5">
              <div className="flex flex-wrap items-center gap-2">
                <Badge variant="info" size="sm" dot>
                  {data.businessCategory
                    ? `${data.businessName} · ${data.businessCategory}`
                    : data.businessName}
                </Badge>
                <Badge variant="default" size="sm">
                  {data.viewerRole} View
                </Badge>
              </div>

              <h1 className="break-words text-2xl font-bold tracking-tight text-on-surface sm:text-3xl">
                {greeting}, {data.viewerDisplayName}!
              </h1>

              <p className="max-w-2xl text-sm leading-relaxed text-on-surface-variant">
                Here&apos;s what&apos;s happening at{" "}
                <strong className="font-semibold text-on-surface">
                  {data.businessName}
                </strong>{" "}
                today.
              </p>

              <div className="flex flex-wrap items-center gap-2.5 pt-1 text-xs text-on-surface-variant">
                <span className="inline-flex items-center gap-1.5 rounded-full border border-outline-variant/70 bg-surface/90 px-3 py-1 font-medium text-on-surface">
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[15px] text-primary"
                  >
                    calendar_today
                  </span>
                  {data.formattedDate} ({data.businessTimeZone})
                </span>
                <span className="inline-flex items-center gap-1.5 rounded-full border border-primary/20 bg-primary/8 px-3 py-1 font-semibold tabular-nums text-primary">
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[15px]"
                  >
                    event_available
                  </span>
                  {data.todayAppointmentCount} Bookings scheduled
                </span>
              </div>
            </div>

            <div className="flex shrink-0 flex-wrap items-center gap-2.5">
              {isAdminOrOwner && onViewBookingPage && (
                <Button
                  variant="outline"
                  size="md"
                  onClick={onViewBookingPage}
                  className="bg-surface/90 shadow-xs"
                  icon={
                    <span className="material-symbols-outlined text-[18px]">
                      open_in_new
                    </span>
                  }
                >
                  View Booking Page
                </Button>
              )}
              {onCreateAppointment && (
                <Button
                  variant="primary"
                  size="md"
                  onClick={onCreateAppointment}
                  className="shadow-xs"
                  icon={
                    <span className="material-symbols-outlined text-[18px]">
                      add
                    </span>
                  }
                >
                  New Appointment
                </Button>
              )}
            </div>
          </div>
        </Card>
      </FadeIn>

      {/* Setup Checklist Banner (Owner/Admin with incomplete setup) */}
      {showSetupBanner && data.setupProgress && (
        <SetupChecklistCard
          progress={data.setupProgress}
          onContinueSetup={onContinueSetup}
          onDismiss={() => setSetupDismissed(true)}
        />
      )}

      {/* KPI Cards + Status Breakdown */}
      <DashboardKpiGrid
        viewerRole={data.viewerRole}
        todayAppointmentCount={data.todayAppointmentCount}
        statusBreakdown={data.statusBreakdown}
        activeCounts={data.activeCounts}
        settledRevenue={data.settledRevenue}
        revenuePeriod={revenuePeriod}
        onRevenuePeriodChange={setRevenuePeriod}
      />

      {isNewlyCreatedBusiness ? (
        <Card variant="outlined" padding="lg">
          <EmptyState
            size="lg"
            iconName="storefront"
            title="Your workspace is ready for setup"
            description="Add your services, staff members, and operating hours to start accepting appointments."
            actionLabel={onAddService ? "Add Your First Service" : undefined}
            onAction={onAddService}
            secondaryActionLabel={
              onAddStaffMember ? "Add Staff Member" : undefined
            }
            onSecondaryAction={onAddStaffMember}
          />
        </Card>
      ) : (
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-3">
          {/* Left 2 Columns: Today's Appointments + Optional Trend Preview */}
          <div className="space-y-6 min-w-0 lg:col-span-2">
            <TodaysAppointmentsCard
              appointments={todaysAppointments}
              onViewAll={onViewAllAppointments}
              onSelectAppointment={onSelectAppointment}
              onCreateAppointment={onCreateAppointment}
            />

            {data.bookingTrend && data.bookingTrend.length > 0 && (
              <BookingOverviewCard
                points={data.bookingTrend}
                points30d={data.bookingTrend30d}
                pointsMonth={data.bookingTrendMonth}
              />
            )}

            <WorkspaceExperienceCard
              data={data}
              onManagePolicies={onContinueSetup}
            />
          </div>

          {/* Right Column: Upcoming Spotlight, Quick Actions, Recent Activity */}
          <div className="space-y-6">
            <UpcomingSpotlightCard
              appointment={spotlightAppointment}
              onViewAppointment={onSelectAppointment}
            />

            {isAdminOrOwner && (
              <QuickActionsCard
                onCreateAppointment={onCreateAppointment}
                onAddService={onAddService}
                onAddStaffMember={onAddStaffMember}
                onShareBookingPage={onShareBookingPage}
              />
            )}

            {isAdminOrOwner && data.recentActivity && (
              <RecentActivityCard items={data.recentActivity} />
            )}
          </div>
        </div>
      )}
    </PageContainer>
  )
}

export default DashboardOverviewPage

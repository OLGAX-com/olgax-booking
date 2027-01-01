import { useCallback, useEffect, useState } from "react"
import { useParams } from "react-router-dom"
import PageContainer from "../../components/layout/PageContainer"
import PageHeader from "../../components/layout/PageHeader"
import Alert from "../../components/ui/Alert"
import Badge from "../../components/ui/Badge"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import EmptyState from "../../components/ui/EmptyState"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import Select from "../../components/ui/Select"
import Tabs, { type TabItem } from "../../components/ui/Tabs"
import Toast from "../../components/ui/Toast"
import { useAuth } from "../../contexts/authContextStore"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { isApiError } from "../../lib/apiClient"
import {
  downloadOperationalCsvReport,
  getAnalyticsOverview,
  getAnalyticsTrends,
  getRevenueAnalytics,
  getServicePerformance,
  getStaffPerformance,
} from "./analyticsApi"
import BookingStatisticsOverviewTab from "./components/BookingStatisticsOverviewTab"
import {
  ServicePerformanceTab,
  StaffPerformanceTab,
} from "./components/PerformanceAnalyticsTabs"
import RevenueAnalyticsTab from "./components/RevenueAnalyticsTab"
import TrendsAnalyticsTab from "./components/TrendsAnalyticsTab"
import type {
  AnalyticsDateRange,
  AnalyticsGranularity,
  AnalyticsOverviewResponse,
  AnalyticsTabId,
  AnalyticsTrendsResponse,
  DateRangePresetId,
  RevenueAnalyticsResponse,
  ServicePerformanceAnalyticsResponse,
  StaffPerformanceAnalyticsResponse,
} from "./types"

function formatLocalIsoDate(date: Date): string {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, "0")
  const day = String(date.getDate()).padStart(2, "0")
  return `${year}-${month}-${day}`
}

function buildPresetRange(preset: Exclude<DateRangePresetId, "custom">): AnalyticsDateRange {
  const end = new Date()
  const start = new Date(end)
  const offsetDays = preset === "7d" ? 6 : preset === "90d" ? 89 : 29
  start.setDate(start.getDate() - offsetDays)

  return {
    startDate: formatLocalIsoDate(start),
    endDate: formatLocalIsoDate(end),
  }
}

/**
 * Route-connected Business Analytics & Operational Reports workspace
 * (`/b/:businessId/analytics`) covering `M5-F02`, `M5-F03`, `M5-F07`, and `M5-F08`.
 */
function AnalyticsPage() {
  const { businessId = "" } = useParams<{ businessId: string }>()
  const { accessToken } = useAuth()
  const { workspaces, activeWorkspace } = useWorkspace()

  const currentWorkspace =
    workspaces.find((workspace) => workspace.id === businessId) ??
    activeWorkspace
  const isStaffMember = currentWorkspace?.role === "staff"

  const [activeTab, setActiveTab] = useState<AnalyticsTabId>("overview")
  const [preset, setPreset] = useState<DateRangePresetId>("30d")
  const [range, setRange] = useState<AnalyticsDateRange>(() =>
    buildPresetRange("30d"),
  )
  const [granularity, setGranularity] = useState<AnalyticsGranularity>("day")
  const [reloadNonce, setReloadNonce] = useState(0)

  const [overviewData, setOverviewData] =
    useState<AnalyticsOverviewResponse | null>(null)
  const [revenueData, setRevenueData] = useState<RevenueAnalyticsResponse | null>(null)
  const [servicesData, setServicesData] =
    useState<ServicePerformanceAnalyticsResponse | null>(null)
  const [staffData, setStaffData] =
    useState<StaffPerformanceAnalyticsResponse | null>(null)
  const [trendsData, setTrendsData] = useState<AnalyticsTrendsResponse | null>(null)

  const [loadedKey, setLoadedKey] = useState<string | null>(null)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const [forbiddenMessage, setForbiddenMessage] = useState<string | null>(null)
  const [exportingKind, setExportingKind] = useState<"appointments" | "payments" | null>(
    null,
  )
  const [toast, setToast] = useState<{
    variant: "success" | "error"
    message: string
  } | null>(null)

  const rangeValidationError =
    range.startDate && range.endDate && range.startDate > range.endDate
      ? "Start date must be on or before end date."
      : null

  const activeQueryKey = `${businessId}|${range.startDate}|${range.endDate}|${granularity}|${reloadNonce}`
  const loading =
    Boolean(businessId) &&
    !isStaffMember &&
    !rangeValidationError &&
    loadedKey !== activeQueryKey

  useEffect(() => {
    if (!businessId || isStaffMember || rangeValidationError) {
      return
    }

    const controller = new AbortController()

    Promise.all([
      getAnalyticsOverview(businessId, range, { signal: controller.signal }),
      getRevenueAnalytics(businessId, range, { signal: controller.signal }),
      getServicePerformance(businessId, range, { signal: controller.signal }),
      getStaffPerformance(businessId, range, { signal: controller.signal }),
      getAnalyticsTrends(businessId, range, granularity, {
        signal: controller.signal,
      }),
    ])
      .then(([overview, revenue, services, staff, trends]) => {
        if (controller.signal.aborted) {
          return
        }

        setOverviewData(overview)
        setRevenueData(revenue)
        setServicesData(services)
        setStaffData(staff)
        setTrendsData(trends)
        setErrorMessage(null)
        setForbiddenMessage(null)
        setLoadedKey(activeQueryKey)
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) {
          return
        }

        if (isApiError(error) && error.status === 403) {
          setForbiddenMessage(
            error.message ||
              "Analytics and operational exports are restricted to business Owners and Admins.",
          )
        } else if (error instanceof Error) {
          setErrorMessage(error.message)
        } else {
          setErrorMessage("Unable to load analytics from the server.")
        }
        setLoadedKey(activeQueryKey)
      })

    return () => {
      controller.abort()
    }
  }, [
    businessId,
    isStaffMember,
    range,
    granularity,
    reloadNonce,
    rangeValidationError,
    activeQueryKey,
  ])

  const triggerReload = useCallback(() => {
    setErrorMessage(null)
    setForbiddenMessage(null)
    setReloadNonce((n) => n + 1)
  }, [])

  const handlePresetChange = (nextPreset: DateRangePresetId) => {
    setErrorMessage(null)
    setPreset(nextPreset)
    if (nextPreset !== "custom") {
      setRange(buildPresetRange(nextPreset))
    }
  }

  const handleExportCsv = useCallback(
    async (kind: "appointments" | "payments") => {
      if (!businessId || rangeValidationError) {
        return
      }

      setExportingKind(kind)
      try {
        const fileName = await downloadOperationalCsvReport(
          businessId,
          kind,
          range,
          accessToken,
        )
        setToast({
          variant: "success",
          message: `Downloaded ${fileName}`,
        })
      } catch (error: unknown) {
        setToast({
          variant: "error",
          message:
            error instanceof Error
              ? error.message
              : `Unable to export ${kind} CSV report.`,
        })
      } finally {
        setExportingKind(null)
      }
    },
    [businessId, range, accessToken, rangeValidationError],
  )

  if (isStaffMember || forbiddenMessage) {
    return (
      <PageContainer maxWidth="5xl">
        <PageHeader
          title="Booking statistics & analytics"
          description="Business financial and operational performance summaries."
        />
        <Card padding="lg">
          <EmptyState
            title="Owner or Admin Access Required"
            description={
              forbiddenMessage ??
              "Business-wide revenue analytics, staff metrics, and CSV exports are restricted to Owners and Admins (D2)."
            }
          />
        </Card>
      </PageContainer>
    )
  }

  const tabs: TabItem[] = [
    {
      id: "overview",
      label: "Booking Statistics",
      badge: overviewData ? (
        <Badge variant="info">{overviewData.totalBookings}</Badge>
      ) : undefined,
      content:
        overviewData && trendsData && revenueData && servicesData ? (
          <BookingStatisticsOverviewTab
            overview={overviewData}
            trends={trendsData}
            revenue={revenueData}
            services={servicesData}
          />
        ) : (
          <LoadingState message="Loading booking statistics..." />
        ),
    },
    {
      id: "revenue",
      label: "Revenue & Payments",
      content: revenueData ? (
        <RevenueAnalyticsTab data={revenueData} loading={loading} />
      ) : (
        <LoadingState message="Loading revenue analytics..." />
      ),
    },
    {
      id: "services",
      label: "Service Performance",
      badge: servicesData ? (
        <Badge variant="default">{servicesData.totalServicesTracked}</Badge>
      ) : undefined,
      content: servicesData ? (
        <ServicePerformanceTab data={servicesData} loading={loading} />
      ) : (
        <LoadingState message="Loading service metrics..." />
      ),
    },
    {
      id: "staff",
      label: "Staff Performance",
      badge: staffData ? (
        <Badge variant="default">{staffData.totalStaffTracked}</Badge>
      ) : undefined,
      content: staffData ? (
        <StaffPerformanceTab data={staffData} loading={loading} />
      ) : (
        <LoadingState message="Loading staff metrics..." />
      ),
    },
    {
      id: "trends",
      label: "Trends & Volume",
      content: trendsData ? (
        <TrendsAnalyticsTab
          data={trendsData}
          granularity={granularity}
          onGranularityChange={setGranularity}
          loading={loading}
        />
      ) : (
        <LoadingState message="Loading trend series..." />
      ),
    },
  ]

  return (
    <PageContainer maxWidth="7xl">
      <div className="space-y-6">
        <PageHeader
          title="Booking statistics & analytics"
          description={
            currentWorkspace
              ? `Settled payments, service snapshots, staff activity, and CSV exports for ${currentWorkspace.name}.`
              : "Settled payments, service snapshots, staff activity, and CSV exports."
          }
          actions={
            <div className="flex flex-wrap items-center gap-2">
              <Button
                variant="outline"
                size="sm"
                loading={exportingKind === "appointments"}
                disabled={Boolean(rangeValidationError) || exportingKind !== null}
                onClick={() => void handleExportCsv("appointments")}
              >
                Export Appointments CSV
              </Button>
              <Button
                variant="outline"
                size="sm"
                loading={exportingKind === "payments"}
                disabled={Boolean(rangeValidationError) || exportingKind !== null}
                onClick={() => void handleExportCsv("payments")}
              >
                Export Payments CSV
              </Button>
            </div>
          }
        />

        <Card variant="outlined" padding="md" className="border-primary-border/60 bg-linear-to-r from-primary-soft/40 to-surface">
          <h2 className="mb-3 text-sm font-semibold text-primary">Reporting period</h2>
          <div className="grid gap-4 md:grid-cols-4 md:items-end">
            <Select
              label="Date range"
              placeholder="Custom range"
              value={preset === "custom" ? "" : preset}
              onChange={(event) =>
                handlePresetChange((event.target.value || "custom") as DateRangePresetId)
              }
              options={[
                { label: "Last 7 days", value: "7d" },
                { label: "Last 30 days", value: "30d" },
                { label: "Last 90 days", value: "90d" },
              ]}
            />
            <Input
              label="Start Date"
              type="date"
              value={range.startDate}
              onChange={(event) => {
                setPreset("custom")
                setRange((prev) => ({ ...prev, startDate: event.target.value }))
              }}
            />
            <Input
              label="End Date"
              type="date"
              value={range.endDate}
              onChange={(event) => {
                setPreset("custom")
                setRange((prev) => ({ ...prev, endDate: event.target.value }))
              }}
            />
            <div className="flex items-center justify-end gap-2">
              <Button
                variant="secondary"
                size="md"
                loading={loading}
                disabled={Boolean(rangeValidationError)}
                onClick={triggerReload}
              >
                Refresh
              </Button>
            </div>
          </div>
          {rangeValidationError && (
            <p className="mt-2 text-xs font-medium text-error">
              {rangeValidationError}
            </p>
          )}
        </Card>

        {errorMessage && (
          <Alert
            variant="error"
            title="Unable to load analytics"
            actionLabel="Retry"
            onAction={triggerReload}
          >
            {errorMessage}
          </Alert>
        )}

        {loading && !revenueData ? (
          <LoadingState message="Loading workspace analytics..." />
        ) : (
          <Tabs
            tabs={tabs}
            value={activeTab}
            onChange={(tabId) => setActiveTab(tabId as AnalyticsTabId)}
            tabListClassName="flex-wrap"
            panelClassName="pt-2"
            ariaLabel="Business analytics sections"
          />
        )}
      </div>

      {toast && (
        <div className="fixed right-4 bottom-4 z-50">
          <Toast
            variant={toast.variant}
            message={toast.message}
            onClose={() => setToast(null)}
          />
        </div>
      )}
    </PageContainer>
  )
}

export default AnalyticsPage

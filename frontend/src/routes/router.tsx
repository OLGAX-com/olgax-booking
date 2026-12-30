import { createElement, lazy, Suspense } from "react"
import {
  createBrowserRouter,
  Navigate,
  type RouteObject,
} from "react-router-dom"
import AppShell from "../components/layout/AppShell"
import LoadingState from "../components/ui/LoadingState"
import LoginPage from "../features/auth/LoginPage"
import ProfilePage from "../features/auth/ProfilePage"
import AnalyticsPage from "../features/analytics/AnalyticsPage"
import RegisterPage from "../features/auth/RegisterPage"
import AppointmentsPage from "../features/appointments/AppointmentsPage"
import AppointmentDetailPage from "../features/appointments/AppointmentDetailPage"
import PublicBookingPage from "../features/booking/PublicBookingPage"
import DashboardPage from "../features/dashboard/DashboardPage"
import NotificationsPage from "../features/notifications/NotificationsPage"
import CheckoutPage from "../features/payments/CheckoutPage"
import PaymentResultPage from "../features/payments/PaymentResultPage"
import PaymentsPage from "../features/payments/PaymentsPage"
import ServicesPage from "../features/services/ServicesPage"
import SettingsPage from "../features/settings/SettingsPage"
import StaffPage from "../features/staff/StaffPage"
import WorkspaceSelectPage from "../features/workspaces/WorkspaceSelectPage"
import NotFoundPage from "../pages/NotFoundPage"
import RoutePlaceholderPage from "../pages/RoutePlaceholderPage"
import ProtectedRoute from "./ProtectedRoute"

const publicRoutes: RouteObject[] = [
  {
    path: "/",
    element: <Navigate to="/login" replace />,
  },
  {
    path: "/login",
    element: <LoginPage />,
  },
  {
    path: "/register",
    element: <RegisterPage />,
  },
  {
    path: "/book/:businessId",
    element: <PublicBookingPage />,
  },
  {
    path: "/book/:businessId/appointments/:appointmentId/checkout",
    element: <CheckoutPage />,
  },
  {
    path: "/book/:businessId/appointments/:appointmentId/payment-result",
    element: <PaymentResultPage />,
  },
]

const workspaceRoutes: RouteObject[] = [
  {
    element: <ProtectedRoute />,
    children: [
      { path: "/profile", element: <ProfilePage /> },
      {
        path: "/workspaces",
        element: <WorkspaceSelectPage />,
      },
      {
        path: "/b/:businessId",
        element: <AppShell />,
        children: [
          {
            index: true,
            element: <Navigate to="dashboard" replace />,
          },
          {
            path: "dashboard",
            element: <DashboardPage />,
          },
          {
            path: "appointments",
            element: <AppointmentsPage />,
          },
          {
            path: "appointments/:appointmentId",
            element: <AppointmentDetailPage />,
          },
          {
            path: "services",
            element: <ServicesPage />,
          },
          {
            path: "staff",
            element: <StaffPage />,
          },
          {
            path: "customers",
            element: (
              <RoutePlaceholderPage
                title="Customers"
                description="Placeholder route for business customers directory (OLGAXBOOK-53)."
                showParams
              />
            ),
          },
          {
            path: "payments",
            element: <PaymentsPage />,
          },
          {
            path: "notifications",
            element: <NotificationsPage />,
          },
          {
            path: "analytics",
            element: <AnalyticsPage />,
          },
          {
            path: "members",
            element: (
              <RoutePlaceholderPage
                title="Members"
                description="Placeholder route for workspace members & invitations (OLGAXBOOK-26)."
                showParams
              />
            ),
          },
          {
            path: "settings",
            element: <SettingsPage />,
          },
        ],
      },
    ],
  },
]

const devRoutes: RouteObject[] = import.meta.env.DEV
  ? [
      {
        path: "/dev/ui",
        element: (
          <Suspense
            fallback={
              <LoadingState
                variant="page"
                fullScreen
                title="Loading UI Showcase"
              />
            }
          >
            {createElement(
              lazy(() => import("../pages/ComponentShowcasePage")),
            )}
          </Suspense>
        ),
      },
    ]
  : []

export const router = createBrowserRouter([
  ...publicRoutes,
  ...workspaceRoutes,
  ...devRoutes,
  {
    path: "*",
    element: <NotFoundPage />,
  },
])

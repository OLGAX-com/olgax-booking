import { createElement, lazy, Suspense, type ComponentType } from "react"
import {
  createBrowserRouter,
  Navigate,
  type RouteObject,
} from "react-router-dom"
import Alert from "../components/ui/Alert"
import LoadingState from "../components/ui/LoadingState"
import PublicBookingPage from "../features/booking/PublicBookingPage"
import {
  ALL_WORKSPACE_ROLES,
  OWNER_ADMIN_ROLES,
} from "../lib/workspacePermissions"
import NotFoundPage from "../pages/NotFoundPage"
import ProtectedRoute from "./ProtectedRoute"
import RequireWorkspaceRole from "./RequireWorkspaceRole"

// Keep the shell mounted while a nested business page loads.
function lazyRoute(
  load: () => Promise<{ default: ComponentType }>,
  title: string,
  layout: "screen" | "content" = "content",
) {
  const Page = lazy(() =>
    load().catch((error: unknown) => {
      console.error("Unable to load route module", error)
      // A reload fetches the current entry and chunk URLs after a deployment.
      return {
        default: () => (
          <Alert
            variant="error"
            title="Unable to load this page"
            description="Check your connection and reload the page to try again."
            actionLabel="Reload page"
            onAction={() => window.location.reload()}
          />
        ),
      }
    }),
  )

  return (
    <Suspense
      fallback={
        <LoadingState
          variant="page"
          fullScreen={layout === "screen"}
          title={title}
        />
      }
    >
      <Page />
    </Suspense>
  )
}

const publicRoutes: RouteObject[] = [
  {
    path: "/invitations/accept",
    element: lazyRoute(
      () => import("../features/workspaces/AcceptInvitationPage"),
      "Loading invitation",
      "screen",
    ),
  },
  {
    path: "/",
    element: <Navigate to="/login" replace />,
  },
  {
    path: "/login",
    element: lazyRoute(
      () => import("../features/auth/LoginPage"),
      "Loading sign in",
      "screen",
    ),
  },
  {
    path: "/register",
    element: lazyRoute(
      () => import("../features/auth/RegisterPage"),
      "Loading registration",
      "screen",
    ),
  },
  {
    path: "/verify-email",
    element: lazyRoute(
      () => import("../features/auth/EmailVerificationPage"),
      "Loading email verification",
      "screen",
    ),
  },
  {
    path: "/book/:businessIdentifier",
    element: <PublicBookingPage />,
  },
  {
    path: "/book/:businessId/appointments/:appointmentId/checkout",
    element: lazyRoute(
      () => import("../features/payments/CheckoutPage"),
      "Loading checkout",
      "screen",
    ),
  },
  {
    path: "/book/:businessId/appointments/:appointmentId/payment-result",
    element: lazyRoute(
      () => import("../features/payments/PaymentResultPage"),
      "Loading payment result",
      "screen",
    ),
  },
]

const workspaceRoutes: RouteObject[] = [
  {
    element: <ProtectedRoute />,
    children: [
      {
        path: "/profile",
        element: lazyRoute(
          () => import("../features/auth/ProfilePage"),
          "Loading profile",
          "screen",
        ),
      },
      {
        path: "/my-bookings",
        element: lazyRoute(
          () => import("../features/my-bookings/MyBookingsPage"),
          "Loading your bookings",
          "screen",
        ),
      },
      {
        path: "/workspaces",
        element: lazyRoute(
          () => import("../features/workspaces/WorkspaceSelectPage"),
          "Loading workspaces",
          "screen",
        ),
      },
      {
        path: "/b/:businessId",
        element: lazyRoute(
          () => import("../components/layout/AppShell"),
          "Loading workspace",
          "screen",
        ),
        children: [
          {
            element: <RequireWorkspaceRole allowedRoles={ALL_WORKSPACE_ROLES} />,
            children: [
              {
                index: true,
                element: <Navigate to="dashboard" replace />,
              },
              {
                path: "dashboard",
                element: lazyRoute(
                  () => import("../features/dashboard/DashboardPage"),
                  "Loading dashboard",
                ),
              },
              {
                path: "appointments",
                element: lazyRoute(
                  () => import("../features/appointments/AppointmentsPage"),
                  "Loading appointments",
                ),
              },
              {
                path: "appointments/:appointmentId",
                element: lazyRoute(
                  () => import("../features/appointments/AppointmentDetailPage"),
                  "Loading appointment details",
                ),
              },
              {
                path: "customers/:customerId",
                element: lazyRoute(
                  () => import("../features/customers/CustomerDetailPage"),
                  "Loading customer history",
                ),
              },
              {
                path: "notifications",
                element: lazyRoute(
                  () => import("../features/notifications/NotificationsPage"),
                  "Loading notifications",
                ),
              },
              {
                element: <RequireWorkspaceRole allowedRoles={OWNER_ADMIN_ROLES} />,
                children: [
                  {
                    path: "services",
                    element: lazyRoute(
                      () => import("../features/services/ServicesPage"),
                      "Loading services",
                    ),
                  },
                  {
                    path: "staff",
                    element: lazyRoute(
                      () => import("../features/staff/StaffPage"),
                      "Loading staff",
                    ),
                  },
                  {
                    path: "customers",
                    element: lazyRoute(
                      () => import("../features/customers/CustomersPage"),
                      "Loading customers",
                    ),
                  },
                  {
                    path: "payments",
                    element: lazyRoute(
                      () => import("../features/payments/PaymentsPage"),
                      "Loading payments",
                    ),
                  },
                  {
                    path: "analytics",
                    element: lazyRoute(
                      () => import("../features/analytics/AnalyticsPage"),
                      "Loading analytics",
                    ),
                  },
                  {
                    path: "members",
                    element: lazyRoute(
                      () => import("../features/workspaces/MembersPage"),
                      "Loading members",
                    ),
                  },
                  {
                    path: "settings",
                    element: lazyRoute(
                      () => import("../features/settings/SettingsPage"),
                      "Loading settings",
                    ),
                  },
                ],
              },
            ],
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

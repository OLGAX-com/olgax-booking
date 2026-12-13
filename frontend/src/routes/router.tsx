import { createElement, lazy, Suspense } from "react"
import {
  createBrowserRouter,
  Navigate,
  type RouteObject,
} from "react-router-dom"
import AppShell from "../components/layout/AppShell"
import LoadingState from "../components/ui/LoadingState"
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
    element: (
      <RoutePlaceholderPage
        title="Sign In"
        description="Placeholder route for user login (OLGAXBOOK-19)."
      />
    ),
  },
  {
    path: "/register",
    element: (
      <RoutePlaceholderPage
        title="Create Account"
        description="Placeholder route for user registration (OLGAXBOOK-16)."
      />
    ),
  },
  {
    path: "/book/:businessSlug",
    element: (
      <RoutePlaceholderPage
        title="Public Booking"
        description="Placeholder route for public guest booking (OLGAXBOOK-29)."
        showParams
      />
    ),
  },
]

const workspaceRoutes: RouteObject[] = [
  {
    element: <ProtectedRoute />,
    children: [
      {
        path: "/workspaces",
        element: (
          <RoutePlaceholderPage
            title="Workspaces"
            description="Placeholder route for workspace selection and onboarding (OLGAXBOOK-22 / 23)."
          />
        ),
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
            element: (
              <RoutePlaceholderPage
                title="Dashboard"
                description="Placeholder route for business overview dashboard (OLGAXBOOK-72)."
                showParams
              />
            ),
          },
          {
            path: "appointments",
            element: (
              <RoutePlaceholderPage
                title="Appointments"
                description="Placeholder route for appointments management (OLGAXBOOK-39)."
                showParams
              />
            ),
          },
          {
            path: "services",
            element: (
              <RoutePlaceholderPage
                title="Services"
                description="Placeholder route for service catalogue management (OLGAXBOOK-46)."
                showParams
              />
            ),
          },
          {
            path: "staff",
            element: (
              <RoutePlaceholderPage
                title="Staff"
                description="Placeholder route for staff directory & schedules (OLGAXBOOK-48)."
                showParams
              />
            ),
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
            element: (
              <RoutePlaceholderPage
                title="Payments"
                description="Placeholder route for recorded payments & refunds (OLGAXBOOK-61)."
                showParams
              />
            ),
          },
          {
            path: "notifications",
            element: (
              <RoutePlaceholderPage
                title="Notifications"
                description="Placeholder route for notification history (OLGAXBOOK-58)."
                showParams
              />
            ),
          },
          {
            path: "analytics",
            element: (
              <RoutePlaceholderPage
                title="Analytics"
                description="Placeholder route for revenue & performance analytics (OLGAXBOOK-74 / 76)."
                showParams
              />
            ),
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
            element: (
              <RoutePlaceholderPage
                title="Settings"
                description="Placeholder route for business profile, hours & policies (OLGAXBOOK-66 / 68)."
                showParams
              />
            ),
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

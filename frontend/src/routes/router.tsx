import { createElement, lazy, Suspense } from "react"
import {
  createBrowserRouter,
  Navigate,
  type RouteObject,
} from "react-router-dom"
import LoadingState from "../components/ui/LoadingState"
import NotFoundPage from "../pages/NotFoundPage"
import RoutePlaceholderPage from "../pages/RoutePlaceholderPage"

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

// OLGAXBOOK-10 will wrap these workspace routes with ProtectedRoute and AppShell
// inside this single router configuration without creating a second router.
const workspaceRoutes: RouteObject[] = [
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
    path: "/b/:businessId/*",
    element: (
      <RoutePlaceholderPage
        title="Business Workspace"
        description="Placeholder route for authenticated business modules."
        showParams
      />
    ),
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

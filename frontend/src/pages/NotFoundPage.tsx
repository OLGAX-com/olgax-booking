import { Link, useLocation } from "react-router-dom"
import Card from "../components/ui/Card"

function NotFoundPage() {
  const location = useLocation()

  return (
    <main className="flex min-h-screen items-center justify-center bg-background p-6">
      <Card variant="elevated" padding="lg" className="w-full max-w-md space-y-4">
        <div className="space-y-1">
          <p className="text-xs font-semibold uppercase tracking-wide text-error">
            404 · Page Not Found
          </p>
          <h1 className="text-2xl font-semibold text-on-surface">
            Route not found
          </h1>
          <p className="text-sm text-on-surface-variant">
            No page matches <code>{location.pathname}</code>.
          </p>
        </div>

        <div className="flex flex-wrap gap-3 pt-1 text-sm font-medium">
          <Link to="/login" className="text-primary hover:underline">
            Go to Login
          </Link>
          {import.meta.env.DEV ? (
            <Link to="/dev/ui" className="text-secondary hover:underline">
              Component Showcase
            </Link>
          ) : null}
        </div>
      </Card>
    </main>
  )
}

export default NotFoundPage

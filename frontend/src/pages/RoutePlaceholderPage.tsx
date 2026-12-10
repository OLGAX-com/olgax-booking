import { Link, useLocation, useParams } from "react-router-dom"
import Card from "../components/ui/Card"

interface RoutePlaceholderPageProps {
  title: string
  description: string
  showParams?: boolean
}

function RoutePlaceholderPage({
  title,
  description,
  showParams = false,
}: RoutePlaceholderPageProps) {
  const location = useLocation()
  const params = useParams()
  const paramEntries = Object.entries(params).filter(
    ([, value]) => value !== undefined,
  )

  return (
    <main className="flex min-h-screen items-center justify-center bg-background p-6">
      <Card variant="elevated" padding="lg" className="w-full max-w-lg space-y-4">
        <div className="space-y-1">
          <p className="text-xs font-semibold uppercase tracking-wide text-primary">
            Olgax Book · Route Placeholder
          </p>
          <h1 className="text-2xl font-semibold text-on-surface">{title}</h1>
          <p className="text-sm text-on-surface-variant">{description}</p>
        </div>

        <div className="rounded-control bg-surface-container-low p-3 text-xs text-on-surface-variant space-y-1">
          <div>
            <span className="font-medium text-on-surface">Current path:</span>{" "}
            <code>{location.pathname}</code>
          </div>
          {showParams && paramEntries.length > 0 ? (
            <div>
              <span className="font-medium text-on-surface">Route params:</span>{" "}
              <code>{JSON.stringify(Object.fromEntries(paramEntries))}</code>
            </div>
          ) : null}
        </div>

        <p className="text-xs text-on-surface-variant">
          This placeholder confirms route wiring only. Feature UI and API
          integration are implemented in subsequent tasks.
        </p>

        <nav className="flex flex-wrap gap-3 pt-1 text-sm font-medium">
          <Link to="/login" className="text-primary hover:underline">
            Login
          </Link>
          <Link to="/register" className="text-primary hover:underline">
            Register
          </Link>
          <Link to="/workspaces" className="text-primary hover:underline">
            Workspaces
          </Link>
          {import.meta.env.DEV ? (
            <Link to="/dev/ui" className="text-secondary hover:underline">
              Component Showcase (/dev/ui)
            </Link>
          ) : null}
        </nav>
      </Card>
    </main>
  )
}

export default RoutePlaceholderPage

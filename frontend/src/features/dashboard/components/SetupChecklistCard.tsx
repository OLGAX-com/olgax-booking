import Badge from "../../../components/ui/Badge"
import Button from "../../../components/ui/Button"
import Card from "../../../components/ui/Card"
import type { DashboardSetupProgress } from "../types"

interface SetupChecklistCardProps {
  progress: DashboardSetupProgress
  onContinueSetup?: () => void
  onDismiss?: () => void
}

/**
 * Onboarding setup progress banner matching the uploaded Dashboard design.
 * Only rendered for Owner/Admin when workspace configuration is incomplete.
 */
function SetupChecklistCard({
  progress,
  onContinueSetup,
  onDismiss,
}: SetupChecklistCardProps) {
  const percentage =
    progress.totalCount > 0
      ? Math.round((progress.completedCount / progress.totalCount) * 100)
      : 0

  return (
    <Card
      variant="outlined"
      padding="md"
      className="border-primary/20 bg-gradient-to-r from-surface-container-low/80 via-surface to-primary/[0.05] shadow-xs"
    >
      <div className="flex flex-col gap-4 lg:flex-row lg:items-center lg:justify-between">
        <div className="flex min-w-0 flex-1 items-start gap-3.5">
          <div
            aria-hidden="true"
            className="flex size-10 shrink-0 items-center justify-center rounded-control bg-primary text-white shadow-xs"
          >
            <span className="material-symbols-outlined text-[20px]">
              checklist
            </span>
          </div>

          <div className="min-w-0 flex-1 space-y-2.5">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-sm font-semibold text-on-surface">
                Complete your business setup
              </h2>
              <Badge variant="info" size="sm" className="tabular-nums">
                {progress.completedCount} of {progress.totalCount} completed (
                {percentage}%)
              </Badge>
            </div>

            <p className="text-xs text-on-surface-variant">
              Finish configuring your services, staff rates, and operating hours
              to enable seamless client self-booking.
            </p>

            <div className="flex flex-wrap items-center gap-2 text-xs">
              {progress.steps.map((step) => (
                <span
                  key={step.key}
                  className={[
                    "inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5",
                    step.completed
                      ? "border-primary/20 bg-primary/8 font-medium text-primary"
                      : "border-outline-variant/70 bg-surface text-on-surface-variant",
                  ].join(" ")}
                >
                  <span
                    aria-hidden="true"
                    className="material-symbols-outlined text-[14px]"
                  >
                    {step.completed ? "check_circle" : "radio_button_unchecked"}
                  </span>
                  {step.label}
                </span>
              ))}
            </div>

            <div
              role="progressbar"
              aria-valuetext={`${progress.completedCount} of ${progress.totalCount} steps completed`}
              aria-valuenow={percentage}
              aria-valuemin={0}
              aria-valuemax={100}
              aria-label="Business setup completion"
              className="h-2 w-full overflow-hidden rounded-full bg-surface-container-low"
            >
              <div
                className="h-full rounded-full bg-linear-to-r from-primary to-primary-container motion-safe:transition-[width] motion-safe:duration-300"
                style={{ width: `${percentage}%` }}
              />
            </div>
          </div>
        </div>

        <div className="flex shrink-0 items-center gap-2 self-end lg:self-center">
          {onContinueSetup && (
            <Button variant="primary" size="sm" onClick={onContinueSetup}>
              Continue setup →
            </Button>
          )}
          {onDismiss && (
            <button
              type="button"
              onClick={onDismiss}
              aria-label="Dismiss setup checklist"
              className="flex size-8 items-center justify-center rounded-control text-on-surface-variant transition-colors hover:bg-surface hover:text-on-surface"
            >
              <span className="material-symbols-outlined text-[18px]">
                close
              </span>
            </button>
          )}
        </div>
      </div>
    </Card>
  )
}

export default SetupChecklistCard

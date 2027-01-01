import Card from "../../../components/ui/Card"
import SettingsSwitch from "./SettingsSwitch"
import Divider from "../../../components/ui/Divider"
import Input from "../../../components/ui/Input"
import Select from "../../../components/ui/Select"
import type { BookingPolicyErrors, BookingPolicySettings } from "../types"
import { SETTINGS_BOUNDS, SLOT_INTERVAL_MINUTES_OPTIONS } from "../validation"

export interface BookingPoliciesTabProps {
  value: BookingPolicySettings
  errors?: BookingPolicyErrors
  businessTimeZone: string
  disabled?: boolean
  onChange: (next: BookingPolicySettings) => void
}

function parseIntegerInput(rawValue: string): number {
  if (rawValue.trim() === "") {
    return Number.NaN
  }
  return Number(rawValue)
}

function formatNumericValue(numericValue: number): string {
  return Number.isNaN(numericValue) ? "" : String(numericValue)
}

/**
 * Booking Policies tab (`M5-F04`) governing public booking availability,
 * lead time, advance window, slot interval, cancellation notice, and deposit rules.
 */
function BookingPoliciesTab({
  value,
  errors,
  businessTimeZone,
  disabled = false,
  onChange,
}: BookingPoliciesTabProps) {
  return (
    <Card variant="outlined" padding="lg">
      <div className="space-y-6">
        <div>
          <h2 className="text-base font-semibold text-on-surface">
            Basic Booking Policy Settings
          </h2>
          <p className="mt-1 text-sm text-on-surface-variant">
            Configure online booking availability, slot scheduling windows in{" "}
            <span className="font-medium text-on-surface">
              {businessTimeZone}
            </span>
            , cancellation notice, and deposit requirements.
          </p>
        </div>

        <Divider />

        <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 xl:grid-cols-4">
          <Select
            name="slotIntervalMinutes"
            label="Slot step interval"
            required
            options={[...SLOT_INTERVAL_MINUTES_OPTIONS]}
            value={String(value.slotIntervalMinutes)}
            error={errors?.slotIntervalMinutes}
            helperText="Increment between bookable slot start times."
            disabled={disabled}
            onChange={(event) =>
              onChange({
                ...value,
                slotIntervalMinutes: Number(event.target.value),
              })
            }
          />

          <Input
            name="minLeadTimeMinutes"
            type="number"
            label="Minimum lead time (minutes)"
            required
            min={SETTINGS_BOUNDS.minLeadTimeMinutes.min}
            max={SETTINGS_BOUNDS.minLeadTimeMinutes.max}
            step={1}
            value={formatNumericValue(value.minLeadTimeMinutes)}
            error={errors?.minLeadTimeMinutes}
            helperText="Minimum notice before an appointment starts (0 = immediate)."
            disabled={disabled}
            onChange={(event) =>
              onChange({
                ...value,
                minLeadTimeMinutes: parseIntegerInput(event.target.value),
              })
            }
          />

          <Input
            name="maxAdvanceDays"
            type="number"
            label="Max advance window (days)"
            required
            min={SETTINGS_BOUNDS.maxAdvanceDays.min}
            max={SETTINGS_BOUNDS.maxAdvanceDays.max}
            step={1}
            value={formatNumericValue(value.maxAdvanceDays)}
            error={errors?.maxAdvanceDays}
            helperText="How many days ahead customers can search and book slots."
            disabled={disabled}
            onChange={(event) =>
              onChange({
                ...value,
                maxAdvanceDays: parseIntegerInput(event.target.value),
              })
            }
          />

          <Input
            name="cancellationNoticeHours"
            type="number"
            label="Cancellation notice window (hours)"
            required
            min={SETTINGS_BOUNDS.cancellationNoticeHours.min}
            max={SETTINGS_BOUNDS.cancellationNoticeHours.max}
            step={1}
            value={formatNumericValue(value.cancellationNoticeHours)}
            error={errors?.cancellationNoticeHours}
            helperText="Hours before start time when cancellations are permitted."
            disabled={disabled}
            onChange={(event) =>
              onChange({
                ...value,
                cancellationNoticeHours: parseIntegerInput(event.target.value),
              })
            }
          />
        </div>

        <Divider />

        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          <div
            className={[
              "rounded-card border p-4 transition-colors hover:border-primary-border",
              value.publicBookingEnabled
                ? "border-primary-border bg-primary-soft/50"
                : "border-outline-variant bg-surface-container-low/40",
            ].join(" ")}
          >
            <SettingsSwitch
              name="publicBookingEnabled"
              label="Enable public online booking"
              helperText="Allow guests and customers to query availability and submit bookings from your public booking page."
              checked={value.publicBookingEnabled}
              disabled={disabled}
              onChange={(event) =>
                onChange({
                  ...value,
                  publicBookingEnabled: event.target.checked,
                })
              }
            />
          </div>

          <div
            className={[
              "rounded-card border p-4 transition-colors hover:border-primary-border",
              value.requireDeposit
                ? "border-primary-border bg-primary-soft/50"
                : "border-outline-variant bg-surface-container-low/40",
            ].join(" ")}
          >
            <SettingsSwitch
              name="requireDeposit"
              label="Require deposit for bookings"
              helperText="Flags bookings as requiring a manual deposit payment before full settlement."
              checked={value.requireDeposit}
              disabled={disabled}
              onChange={(event) =>
                onChange({
                  ...value,
                  requireDeposit: event.target.checked,
                })
              }
            />
          </div>
        </div>
      </div>
    </Card>
  )
}

export default BookingPoliciesTab

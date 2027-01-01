import Alert from "../../../components/ui/Alert"
import Card from "../../../components/ui/Card"
import SettingsSwitch from "./SettingsSwitch"
import Input from "../../../components/ui/Input"
import type {
  NotificationPolicyErrors,
  NotificationPolicySettings,
} from "../types"
import { DEFAULT_REMINDER_LEAD_HOURS, SETTINGS_BOUNDS } from "../validation"

export interface NotificationPoliciesTabProps {
  value: NotificationPolicySettings
  errors?: NotificationPolicyErrors
  disabled?: boolean
  onChange: (next: NotificationPolicySettings) => void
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

function resolveReminderLeadOnDisable(
  currentValue: number,
  nextRemindersActive: boolean
): number {
  if (nextRemindersActive) {
    return currentValue
  }

  const isValidReminderLead =
    Number.isInteger(currentValue) &&
    currentValue >= SETTINGS_BOUNDS.reminderLeadHours.min &&
    currentValue <= SETTINGS_BOUNDS.reminderLeadHours.max

  return isValidReminderLead ? currentValue : DEFAULT_REMINDER_LEAD_HOURS
}

/**
 * Notification Policies tab (`M5-F04`) governing MVP email notifications
 * and reminder lead hours consumed by Module 4.
 */
function NotificationPoliciesTab({
  value,
  errors,
  disabled = false,
  onChange,
}: NotificationPoliciesTabProps) {
  const emailControlsDisabled = disabled || !value.emailEnabled
  const reminderLeadDisabled =
    disabled || !value.emailEnabled || !value.sendReminderEmail

  return (
    <div className="space-y-6">
      <Card variant="outlined" padding="lg">
        <div className="space-y-5">
          <div>
            <h2 className="text-base font-semibold text-on-surface">
              Email Notifications
            </h2>
            <p className="mt-1 text-sm text-on-surface-variant">
              Configure automated booking confirmation and lifecycle emails for
              this business workspace.
            </p>
          </div>

          <div className={`w-full rounded-card border p-4 transition-colors ${value.emailEnabled ? "border-primary-border bg-primary-soft/40" : "border-outline-variant"}`}>
            <SettingsSwitch
              name="emailEnabled"
              label="Enable email notifications"
              helperText="Master switch for automated customer booking emails sent by this business."
              checked={value.emailEnabled}
              disabled={disabled}
              onChange={(event) => {
                const nextEmailEnabled = event.target.checked
                onChange({
                  ...value,
                  emailEnabled: nextEmailEnabled,
                  reminderLeadHours: resolveReminderLeadOnDisable(
                    value.reminderLeadHours,
                    nextEmailEnabled && value.sendReminderEmail
                  ),
                })
              }}
            />
          </div>

          {!value.emailEnabled && (
            <Alert
              variant="info"
              title="Email notifications are currently disabled"
              description="Confirmation and reminder emails will not be queued until email notifications are enabled."
            />
          )}

          <div className={`w-full rounded-card border p-4 transition-colors ${value.sendConfirmationEmail ? "border-primary-border bg-primary-soft/40" : "border-outline-variant"}`}>
            <SettingsSwitch
              name="sendConfirmationEmail"
              label="Send booking confirmation emails"
              helperText="Automatically email customers when a booking is created, rescheduled, or cancelled."
              checked={value.sendConfirmationEmail}
              disabled={emailControlsDisabled}
              onChange={(event) =>
                onChange({
                  ...value,
                  sendConfirmationEmail: event.target.checked,
                })
              }
            />
          </div>
        </div>
      </Card>

      <Card variant="outlined" padding="lg">
        <div className="space-y-5">
          <div>
            <h2 className="text-base font-semibold text-on-surface">
              Appointment Reminders
            </h2>
            <p className="mt-1 text-sm text-on-surface-variant">
              Send scheduled reminder emails before an appointment begins.
            </p>
          </div>

          <div className="grid grid-cols-1 gap-5 md:grid-cols-2">
            <div className="flex items-start">
              <div className={`w-full rounded-card border p-4 transition-colors ${value.sendReminderEmail ? "border-primary-border bg-primary-soft/40" : "border-outline-variant"}`}>
                <SettingsSwitch
                  name="sendReminderEmail"
                  label="Send appointment reminder emails"
                  helperText="Queue an automated reminder email before upcoming confirmed appointments."
                  checked={value.sendReminderEmail}
                  disabled={emailControlsDisabled}
                  onChange={(event) => {
                    const nextSendReminder = event.target.checked
                    onChange({
                      ...value,
                      sendReminderEmail: nextSendReminder,
                      reminderLeadHours: resolveReminderLeadOnDisable(
                        value.reminderLeadHours,
                        value.emailEnabled && nextSendReminder
                      ),
                    })
                  }}
                />
              </div>
            </div>

            <Input
              name="reminderLeadHours"
              type="number"
              label="Reminder lead time (hours)"
              required={value.emailEnabled && value.sendReminderEmail}
              min={SETTINGS_BOUNDS.reminderLeadHours.min}
              max={SETTINGS_BOUNDS.reminderLeadHours.max}
              step={1}
              value={formatNumericValue(value.reminderLeadHours)}
              error={errors?.reminderLeadHours}
              helperText="Hours before appointment start time to deliver the reminder email."
              disabled={reminderLeadDisabled}
              onChange={(event) =>
                onChange({
                  ...value,
                  reminderLeadHours: parseIntegerInput(event.target.value),
                })
              }
            />
          </div>
        </div>
      </Card>
    </div>
  )
}

export default NotificationPoliciesTab

import type { AppointmentCardStatus } from "../../components/ui/AppointmentCard"
import type {
  ApiAppointmentPaymentStatus,
  ApiAppointmentStatus,
  MoneyResponse,
} from "./types"

type BadgeVariant = "default" | "success" | "warning" | "error" | "info"

interface PaymentStatusMeta {
  label: string
  variant: BadgeVariant
}

const apiToUiAppointmentStatusMap: Record<
  ApiAppointmentStatus,
  AppointmentCardStatus
> = {
  pending: "pending",
  confirmed: "confirmed",
  completed: "completed",
  cancelled: "cancelled",
  noShow: "no-show",
}

const paymentStatusMetaMap: Record<
  ApiAppointmentPaymentStatus,
  PaymentStatusMeta
> = {
  unpaid: { label: "Unpaid", variant: "default" },
  pending: { label: "Payment Pending", variant: "warning" },
  failed: { label: "Payment Failed", variant: "error" },
  partiallyPaid: { label: "Partially Paid", variant: "info" },
  paid: { label: "Paid", variant: "success" },
  partiallyRefunded: { label: "Partially Refunded", variant: "warning" },
  refunded: { label: "Refunded", variant: "default" },
}

/** Maps API `camelCase` appointment status (`noShow`) to shared UI kebab-case (`no-show`) per `D4`. */
export function mapAppointmentStatusToUi(
  status: ApiAppointmentStatus
): AppointmentCardStatus {
  return apiToUiAppointmentStatusMap[status]
}

/** Returns display label and badge variant for an aggregate `AppointmentPaymentStatus` (`D4`). */
export function getPaymentStatusMeta(
  status: ApiAppointmentPaymentStatus
): PaymentStatusMeta {
  return paymentStatusMetaMap[status]
}

/** Formats a `MoneyResponse` (`{ amount, currency }`) consistently (`D6`). */
export function formatMoney(money?: MoneyResponse | null): string {
  if (!money) {
    return "—"
  }

  const safeAmount = Number.isFinite(money.amount) ? money.amount : 0
  const currency = money.currency.trim().toUpperCase() || "LKR"

  try {
    return new Intl.NumberFormat(undefined, {
      style: "currency",
      currency,
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }).format(safeAmount)
  } catch {
    return `${currency} ${safeAmount.toFixed(2)}`
  }
}

/** Formats service line items into a concise comma-separated summary. */
export function formatServiceSummary(
  services: readonly { serviceName: string }[]
): string {
  if (services.length === 0) {
    return "—"
  }

  return services.map((item) => item.serviceName).join(" + ")
}

/** Collects unique assigned staff names across service lines, or returns `"Unassigned"`. */
export function formatAssignedStaffSummary(
  services: readonly { staffName?: string | null }[]
): string {
  const names = Array.from(
    new Set(
      services
        .map((item) => item.staffName?.trim())
        .filter((name): name is string => Boolean(name))
    )
  )

  return names.length > 0 ? names.join(", ") : "Unassigned"
}

/** Extracts up to two initials from a display name for avatar chips. */
export function getInitials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) {
    return "U"
  }
  if (parts.length === 1) {
    return parts[0].slice(0, 2).toUpperCase()
  }
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase()
}

/**
 * Returns a localized time-of-day greeting (`Good morning`, `Good afternoon`, `Good evening`)
 * evaluated in the business's IANA timezone, falling back to browser local time if invalid.
 */
export function getTimeOfDayGreeting(
  timeZone?: string,
  now: Date = new Date()
): string {
  let hour = now.getHours()

  if (timeZone?.trim()) {
    try {
      const formattedHour = new Intl.DateTimeFormat("en-US", {
        hour: "numeric",
        hour12: false,
        timeZone: timeZone.trim(),
      }).format(now)
      const parsed = Number.parseInt(formattedHour, 10)
      if (Number.isFinite(parsed)) {
        hour = parsed === 24 ? 0 : parsed
      }
    } catch {
      // Fallback to browser local hour when timezone identifier is unsupported.
    }
  }

  if (hour >= 5 && hour < 12) {
    return "Good morning"
  }
  if (hour >= 12 && hour < 17) {
    return "Good afternoon"
  }
  return "Good evening"
}

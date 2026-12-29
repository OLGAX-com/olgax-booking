import { DEFAULT_CURRENCY } from "../../lib/format"

export type BusinessFieldName = "name" | "slug" | "timeZone" | "currency"

export type BusinessFieldErrors = Partial<Record<BusinessFieldName, string>>

export const MAX_BUSINESS_NAME_LENGTH = 200
export const MAX_BUSINESS_SLUG_LENGTH = 100
export const SLUG_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/

export const RESERVED_BUSINESS_SLUGS = new Set([
  "admin",
  "api",
  "auth",
  "login",
  "register",
  "settings",
  "public",
  "health",
  "book",
  "app",
])

export const TIMEZONE_OPTIONS = [
  { value: "Asia/Colombo", label: "Asia/Colombo (Sri Lanka, UTC+05:30)" },
  { value: "UTC", label: "UTC (Coordinated Universal Time)" },
  { value: "Asia/Kolkata", label: "Asia/Kolkata (India, UTC+05:30)" },
  { value: "Asia/Singapore", label: "Asia/Singapore (UTC+08:00)" },
  { value: "Asia/Dubai", label: "Asia/Dubai (UTC+04:00)" },
  { value: "Europe/London", label: "Europe/London (UK)" },
  { value: "America/New_York", label: "America/New_York (US Eastern)" },
  { value: "America/Los_Angeles", label: "America/Los_Angeles (US Pacific)" },
  { value: "Australia/Sydney", label: "Australia/Sydney (Australia)" },
]

export const CURRENCY_OPTIONS = [
  { value: "LKR", label: "LKR — Sri Lankan Rupee (Rs.)" },
]

export function getTimeZoneOptions(currentTimeZone?: string) {
  const trimmed = currentTimeZone?.trim()
  if (!trimmed || TIMEZONE_OPTIONS.some((opt) => opt.value === trimmed)) {
    return TIMEZONE_OPTIONS
  }
  return [{ value: trimmed, label: trimmed }, ...TIMEZONE_OPTIONS]
}

export function slugifyBusinessName(name: string): string {
  return name
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, MAX_BUSINESS_SLUG_LENGTH)
}

export function validateBusinessForm(
  name: string,
  slug: string,
  timeZone: string,
  currency: string,
): BusinessFieldErrors {
  const errors: BusinessFieldErrors = {}

  const trimmedName = name.trim()
  if (trimmedName.length === 0) {
    errors.name = "Business name is required."
  } else if (trimmedName.length > MAX_BUSINESS_NAME_LENGTH) {
    errors.name = `Business name must not exceed ${MAX_BUSINESS_NAME_LENGTH} characters.`
  }

  const normalizedSlug = slug.trim().toLowerCase()
  if (normalizedSlug.length === 0) {
    errors.slug = "Business slug is required."
  } else if (normalizedSlug.length > MAX_BUSINESS_SLUG_LENGTH) {
    errors.slug = `Business slug must not exceed ${MAX_BUSINESS_SLUG_LENGTH} characters.`
  } else if (!SLUG_PATTERN.test(normalizedSlug)) {
    errors.slug =
      "Use only lowercase letters, numbers, and single hyphens (no leading or trailing hyphen)."
  } else if (RESERVED_BUSINESS_SLUGS.has(normalizedSlug)) {
    errors.slug = "This business slug is reserved and cannot be used."
  }

  if (timeZone.trim().length === 0) {
    errors.timeZone = "Please select an IANA time zone."
  }

  const normalizedCurrency = currency.trim().toUpperCase()
  if (normalizedCurrency.length === 0) {
    errors.currency = "Please select a currency."
  } else if (normalizedCurrency !== DEFAULT_CURRENCY) {
    errors.currency = `Only ${DEFAULT_CURRENCY} is supported in the MVP.`
  }

  return errors
}

export function mapBusinessValidationErrors(
  validationErrors: Record<string, string[]>,
): {
  fieldErrors: BusinessFieldErrors
  unmappedMessages: string[]
} {
  const fieldErrors: BusinessFieldErrors = {}
  const unmappedMessages: string[] = []

  for (const [rawKey, messages] of Object.entries(validationErrors)) {
    const firstMessage = messages[0]?.trim()
    if (!firstMessage) {
      continue
    }

    switch (rawKey.toLowerCase()) {
      case "name":
        fieldErrors.name = firstMessage
        break
      case "slug":
        fieldErrors.slug = firstMessage
        break
      case "timezone":
        fieldErrors.timeZone = firstMessage
        break
      case "currency":
        fieldErrors.currency = firstMessage
        break
      default:
        unmappedMessages.push(firstMessage)
        break
    }
  }

  return { fieldErrors, unmappedMessages }
}

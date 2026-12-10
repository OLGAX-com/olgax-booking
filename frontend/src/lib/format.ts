import type { MoneyResponse } from "../types/api"

export const DEFAULT_LOCALE = "en-LK"
export const DEFAULT_TIMEZONE = "Asia/Colombo"
export const DEFAULT_CURRENCY = "LKR"

export interface DateFormatOptions {
  locale?: string
  dateStyle?: "short" | "medium" | "long" | "full"
}

export interface TimeFormatOptions {
  locale?: string
  hour12?: boolean
}

export interface DateTimeFormatOptions {
  locale?: string
  timeZone?: string
  dateStyle?: "short" | "medium" | "long" | "full"
  timeStyle?: "short" | "medium"
}

export interface CurrencyFormatOptions {
  locale?: string
  currency?: string
  minimumFractionDigits?: number
  maximumFractionDigits?: number
}

const DATE_ONLY_PATTERN = /^(\d{4})-(\d{2})-(\d{2})$/
const TIME_ONLY_PATTERN = /^(\d{2}):(\d{2})(?::(\d{2}))?$/
const UTC_TIMESTAMP_PATTERN =
  /^([0-9]{4})-([0-9]{2})-([0-9]{2})[Tt]([0-9]{2}):([0-9]{2})(?::([0-9]{2})(?:[.][0-9]{1,9})?)?(?:Z|z|[+-](?:[01][0-9]|2[0-3]):?[0-5][0-9])$/
const ISO_CURRENCY_PATTERN = /^[A-Z]{3}$/

function createUtcCalendarDate(
  year: number,
  month: number,
  day: number,
): Date | null {
  if (year < 1 || year > 9999 || month < 1 || month > 12 || day < 1 || day > 31) {
    return null
  }

  const utcDate = new Date(0)
  utcDate.setUTCFullYear(year, month - 1, day)

  if (
    utcDate.getUTCFullYear() !== year ||
    utcDate.getUTCMonth() !== month - 1 ||
    utcDate.getUTCDate() !== day
  ) {
    return null
  }

  return utcDate
}

function isValidCalendarDate(year: number, month: number, day: number): boolean {
  return createUtcCalendarDate(year, month, day) !== null
}

function createDateTimeFormatter(
  locale: string | undefined,
  options: Intl.DateTimeFormatOptions,
): Intl.DateTimeFormat {
  const preferredLocale = locale?.trim() || DEFAULT_LOCALE

  try {
    return new Intl.DateTimeFormat(preferredLocale, options)
  } catch {
    return new Intl.DateTimeFormat(DEFAULT_LOCALE, options)
  }
}

function resolveTimeZone(timeZone?: string): string {
  const candidate = timeZone?.trim()
  if (!candidate) {
    return DEFAULT_TIMEZONE
  }

  try {
    new Intl.DateTimeFormat(DEFAULT_LOCALE, { timeZone: candidate })
    return candidate
  } catch {
    return DEFAULT_TIMEZONE
  }
}

function parseUtcTimestamp(utcTimestamp: string | Date): Date | null {
  if (utcTimestamp instanceof Date) {
    return Number.isNaN(utcTimestamp.getTime()) ? null : utcTimestamp
  }

  if (typeof utcTimestamp !== "string") {
    return null
  }

  const trimmed = utcTimestamp.trim()
  const match = UTC_TIMESTAMP_PATTERN.exec(trimmed)
  if (!match) {
    return null
  }

  const year = Number(match[1])
  const month = Number(match[2])
  const day = Number(match[3])
  const hours = Number(match[4])
  const minutes = Number(match[5])
  const seconds = match[6] !== undefined ? Number(match[6]) : 0

  if (
    !isValidCalendarDate(year, month, day) ||
    hours > 23 ||
    minutes > 59 ||
    seconds > 59
  ) {
    return null
  }

  const parsed = new Date(trimmed)
  return Number.isNaN(parsed.getTime()) ? null : parsed
}

export function formatDateOnly(
  dateOnly: string,
  options?: DateFormatOptions,
): string {
  if (typeof dateOnly !== "string") {
    return ""
  }

  const match = DATE_ONLY_PATTERN.exec(dateOnly.trim())
  if (!match) {
    return ""
  }

  const year = Number(match[1])
  const month = Number(match[2])
  const day = Number(match[3])

  const utcAnchor = createUtcCalendarDate(year, month, day)
  if (!utcAnchor) {
    return ""
  }

  return createDateTimeFormatter(options?.locale, {
    dateStyle: options?.dateStyle ?? "medium",
    timeZone: "UTC",
  }).format(utcAnchor)
}

export function formatTimeOnly(
  timeOnly: string,
  options?: TimeFormatOptions,
): string {
  if (typeof timeOnly !== "string") {
    return ""
  }

  const match = TIME_ONLY_PATTERN.exec(timeOnly.trim())
  if (!match) {
    return ""
  }

  const hours = Number(match[1])
  const minutes = Number(match[2])
  const seconds = match[3] !== undefined ? Number(match[3]) : 0

  if (hours > 23 || minutes > 59 || seconds > 59) {
    return ""
  }

  const utcAnchor = new Date(Date.UTC(2000, 0, 1, hours, minutes, seconds))
  const formatOptions: Intl.DateTimeFormatOptions = {
    hour: "2-digit",
    minute: "2-digit",
    timeZone: "UTC",
  }

  if (options?.hour12 !== undefined) {
    formatOptions.hour12 = options.hour12
  }

  return createDateTimeFormatter(options?.locale, formatOptions).format(
    utcAnchor,
  )
}

export function formatDateTime(
  utcTimestamp: string | Date,
  options?: DateTimeFormatOptions,
): string {
  const instant = parseUtcTimestamp(utcTimestamp)
  if (!instant) {
    return ""
  }

  return createDateTimeFormatter(options?.locale, {
    dateStyle: options?.dateStyle ?? "medium",
    timeStyle: options?.timeStyle ?? "short",
    timeZone: resolveTimeZone(options?.timeZone),
  }).format(instant)
}

export function formatTimestampDate(
  utcTimestamp: string | Date,
  options?: Pick<DateTimeFormatOptions, "locale" | "timeZone" | "dateStyle">,
): string {
  const instant = parseUtcTimestamp(utcTimestamp)
  if (!instant) {
    return ""
  }

  return createDateTimeFormatter(options?.locale, {
    dateStyle: options?.dateStyle ?? "medium",
    timeZone: resolveTimeZone(options?.timeZone),
  }).format(instant)
}

export function formatTimestampTime(
  utcTimestamp: string | Date,
  options?: Pick<DateTimeFormatOptions, "locale" | "timeZone" | "timeStyle">,
): string {
  const instant = parseUtcTimestamp(utcTimestamp)
  if (!instant) {
    return ""
  }

  return createDateTimeFormatter(options?.locale, {
    timeStyle: options?.timeStyle ?? "short",
    timeZone: resolveTimeZone(options?.timeZone),
  }).format(instant)
}

function buildNumberFormatOptions(
  options?: CurrencyFormatOptions,
): Intl.NumberFormatOptions {
  const numberOptions: Intl.NumberFormatOptions = {}

  if (options?.minimumFractionDigits !== undefined) {
    numberOptions.minimumFractionDigits = options.minimumFractionDigits
  }

  if (options?.maximumFractionDigits !== undefined) {
    numberOptions.maximumFractionDigits = options.maximumFractionDigits
  }

  return numberOptions
}

export function formatCurrency(
  amount: number,
  options?: CurrencyFormatOptions,
): string {
  if (typeof amount !== "number" || !Number.isFinite(amount)) {
    return ""
  }

  const normalizedCurrency =
    options?.currency === undefined
      ? DEFAULT_CURRENCY
      : options.currency.trim().toUpperCase()
  const preferredLocale = options?.locale?.trim() || DEFAULT_LOCALE
  const fractionOptions = buildNumberFormatOptions(options)

  if (ISO_CURRENCY_PATTERN.test(normalizedCurrency)) {
    const currencyOptions: Intl.NumberFormatOptions = {
      ...fractionOptions,
      style: "currency",
      currency: normalizedCurrency,
    }

    try {
      return new Intl.NumberFormat(preferredLocale, currencyOptions).format(
        amount,
      )
    } catch {
      if (preferredLocale !== DEFAULT_LOCALE) {
        try {
          return new Intl.NumberFormat(DEFAULT_LOCALE, currencyOptions).format(
            amount,
          )
        } catch {
          // Fall through to plain decimal fallback below.
        }
      }
    }
  }

  const fallbackOptions: Intl.NumberFormatOptions = {
    minimumFractionDigits: options?.minimumFractionDigits ?? 2,
    maximumFractionDigits: options?.maximumFractionDigits ?? 2,
  }

  let formattedNumber: string
  try {
    formattedNumber = new Intl.NumberFormat(
      preferredLocale,
      fallbackOptions,
    ).format(amount)
  } catch {
    formattedNumber = new Intl.NumberFormat(
      DEFAULT_LOCALE,
      fallbackOptions,
    ).format(amount)
  }

  return normalizedCurrency.length > 0
    ? `${normalizedCurrency} ${formattedNumber}`
    : formattedNumber
}

export function formatMoney(
  money: MoneyResponse,
  options?: Omit<CurrencyFormatOptions, "currency">,
): string {
  return formatCurrency(money.amount, {
    ...options,
    currency: money.currency,
  })
}

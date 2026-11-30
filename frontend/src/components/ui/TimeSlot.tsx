export interface TimeSlotProps {
  /** Primary display time (for example, `"09:00 AM"` or `"14:30"`). */
  time: string
  /** Optional end time displayed subtly below the primary time. */
  endTime?: string
  /** Whether the slot can currently be booked. Defaults to `true`. */
  available?: boolean
  /** Whether the slot is currently selected. Defaults to `false`. */
  selected?: boolean
  /** Whether interaction is disabled independently of availability. Defaults to `false`. */
  disabled?: boolean
  /** Callback invoked when an available, enabled slot is activated. */
  onSelect?: () => void
  /** Additional classes merged onto the underlying button element. */
  className?: string
  /** Accessible label override; defaults to a descriptive time and status label. */
  ariaLabel?: string
}

const baseStyles =
  "inline-flex w-full min-w-0 min-h-12 flex-col items-center justify-center rounded-control border px-3 py-2 text-center transition-colors duration-150 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"

function getStateStyles(
  isUnavailable: boolean,
  disabled: boolean,
  isSelected: boolean
): string {
  if (isUnavailable) {
    return "cursor-not-allowed border-dashed border-outline-variant bg-surface-container-low/75 text-on-surface-variant"
  }

  if (disabled && isSelected) {
    return "cursor-not-allowed border-primary/50 bg-primary/65 text-white opacity-60"
  }

  if (disabled) {
    return "cursor-not-allowed border-outline-variant bg-surface-container-low/40 text-on-surface-variant opacity-50"
  }

  if (isSelected) {
    return "cursor-pointer border-primary bg-primary text-white shadow-[var(--shadow-card)] hover:bg-primary-container"
  }

  return "cursor-pointer border-outline-variant bg-surface text-on-surface hover:border-primary hover:bg-surface-container-low/60"
}

/**
 * Reusable selectable button representing a single appointment time slot.
 */
function TimeSlot({
  time,
  endTime,
  available = true,
  selected = false,
  disabled = false,
  onSelect,
  className = "",
  ariaLabel,
}: TimeSlotProps) {
  const isUnavailable = !available
  const isNonInteractive = disabled || isUnavailable
  // Unavailable slots cannot appear active/selected even if stale state is passed.
  const isSelected = available && selected

  const trimmedEndTime = endTime?.trim()
  const timeRangeLabel = trimmedEndTime ? `${time} to ${trimmedEndTime}` : time
  const computedAriaLabel =
    ariaLabel ??
    (isUnavailable ? `${timeRangeLabel}, unavailable` : timeRangeLabel)

  const handleClick = () => {
    if (isNonInteractive) {
      return
    }
    onSelect?.()
  }

  const buttonClasses = [
    baseStyles,
    getStateStyles(isUnavailable, disabled, isSelected),
    className,
  ]
    .filter(Boolean)
    .join(" ")

  return (
    <button
      type="button"
      className={buttonClasses}
      disabled={isNonInteractive}
      aria-pressed={isSelected}
      aria-label={computedAriaLabel}
      onClick={handleClick}
    >
      <span
        className={[
          "block w-full max-w-full text-sm font-semibold leading-snug tabular-nums break-words",
          isUnavailable ? "line-through decoration-on-surface-variant/70" : "",
        ]
          .filter(Boolean)
          .join(" ")}
      >
        {time}
      </span>

      {trimmedEndTime && (
        <span
          className={[
            "mt-0.5 block w-full max-w-full text-xs font-normal leading-tight tabular-nums break-words",
            isSelected ? "text-white/85" : "text-on-surface-variant",
          ]
            .filter(Boolean)
            .join(" ")}
        >
          – {trimmedEndTime}
        </span>
      )}
    </button>
  )
}

export default TimeSlot


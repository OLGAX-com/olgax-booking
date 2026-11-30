
import type {
  SelectHTMLAttributes,
  ReactNode,
} from "react"

interface SelectOption {
  label: string
  value: string
  disabled?: boolean
}

interface SelectProps
  extends Omit<SelectHTMLAttributes<HTMLSelectElement>, "size"> {
  label?: string
  helperText?: string
  error?: string
  options: SelectOption[]
  placeholder?: string
  leadingIcon?: ReactNode
  fullWidth?: boolean
}

function Select({
  label,
  helperText,
  error,
  options,
  placeholder = "Select an option",
  leadingIcon,
  fullWidth = true,
  id,
  name,
  className = "",
  disabled = false,
  required = false,
  ...props
}: SelectProps) {
  const generatedId = id ?? `select-${name ?? "field"}`
  const messageId = `${generatedId}-message`

  const selectClasses = [
    "h-11 w-full appearance-none rounded-control border bg-surface px-3 pr-10 text-sm text-on-surface outline-none transition-colors",
    "focus:border-primary focus:ring-2 focus:ring-primary/15",
    "disabled:cursor-not-allowed disabled:bg-surface-container-low disabled:opacity-60",
    leadingIcon ? "pl-10" : "",
    error
      ? "border-error focus:border-error focus:ring-error/15"
      : "border-outline-variant",
    className,
  ]
    .filter(Boolean)
    .join(" ")

  return (
    <div className={fullWidth ? "w-full" : "w-fit"}>
      {label && (
        <label
          htmlFor={generatedId}
          className="mb-1.5 block text-sm font-medium text-on-surface"
        >
          {label}
          {required && (
            <span className="ml-1 text-error" aria-hidden="true">
              *
            </span>
          )}
        </label>
      )}

      <div className="relative">
        {leadingIcon && (
          <span
            className="pointer-events-none absolute inset-y-0 left-3 z-10 flex items-center text-on-surface-variant"
            aria-hidden="true"
          >
            {leadingIcon}
          </span>
        )}

        <select
          id={generatedId}
          name={name}
          className={selectClasses}
          disabled={disabled}
          required={required}
          aria-invalid={Boolean(error)}
          aria-describedby={error || helperText ? messageId : undefined}
          {...props}
        >
          <option value="">{placeholder}</option>

          {options.map((option) => (
            <option
              key={option.value}
              value={option.value}
              disabled={option.disabled}
            >
              {option.label}
            </option>
          ))}
        </select>

        <span
          className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-on-surface-variant"
          aria-hidden="true"
        >
          <span className="material-symbols-outlined">
            expand_more
          </span>
        </span>
      </div>

      {(error || helperText) && (
        <p
          id={messageId}
          className={`mt-1.5 text-xs ${
            error ? "text-error" : "text-on-surface-variant"
          }`}
          role={error ? "alert" : undefined}
        >
          {error || helperText}
        </p>
      )}
    </div>
  )
}

export default Select


import type {
  InputHTMLAttributes,
  ReactNode,
} from "react"

type InputSize = "sm" | "md" | "lg"

interface InputProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, "size"> {
  label?: string
  helperText?: string
  error?: string
  leadingIcon?: ReactNode
  trailingIcon?: ReactNode
  trailingAction?: ReactNode
  inputSize?: InputSize
  fullWidth?: boolean
}

const sizeStyles: Record<InputSize, string> = {
  sm: "h-9 px-3 text-sm",
  md: "h-11 px-3 text-sm",
  lg: "h-12 px-4 text-base",
}

function Input({
  label,
  helperText,
  error,
  leadingIcon,
  trailingIcon,
  trailingAction,
  inputSize = "md",
  fullWidth = true,
  id,
  className = "",
  disabled = false,
  required = false,
  ...props
}: InputProps) {
  const generatedId = id ?? `input-${props.name ?? "field"}`
  const messageId = `${generatedId}-message`

  const inputClasses = [
    "w-full rounded-control border bg-surface text-on-surface outline-none transition-colors",
    "placeholder:text-on-surface-variant",
    "focus:border-primary focus:ring-2 focus:ring-primary/15",
    "disabled:cursor-not-allowed disabled:bg-surface-container-low disabled:opacity-60",
    sizeStyles[inputSize],
    error
      ? "border-error focus:border-error focus:ring-error/15"
      : "border-outline-variant",
    leadingIcon ? "pl-10" : "",
    trailingAction ? "pr-12" : trailingIcon ? "pr-10" : "",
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
            className="pointer-events-none absolute inset-y-0 left-3 flex items-center text-on-surface-variant"
            aria-hidden="true"
          >
            {leadingIcon}
          </span>
        )}

        <input
          id={generatedId}
          className={inputClasses}
          disabled={disabled}
          required={required}
          aria-invalid={Boolean(error)}
          aria-describedby={error || helperText ? messageId : undefined}
          {...props}
        />

        {trailingAction && <div className="absolute inset-y-0 right-0 flex items-center">{trailingAction}</div>}
        {!trailingAction && trailingIcon && (
          <span
            className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-on-surface-variant"
            aria-hidden="true"
          >
            {trailingIcon}
          </span>
        )}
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

export default Input

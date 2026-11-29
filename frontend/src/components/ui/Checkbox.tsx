
import type {
  InputHTMLAttributes,
} from "react"

interface CheckboxProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, "type" | "size"> {
  label?: string
  helperText?: string
  error?: string
  fullWidth?: boolean
}

function Checkbox({
  label,
  helperText,
  error,
  fullWidth = true,
  id,
  name,
  className = "",
  disabled = false,
  required = false,
  ...props
}: CheckboxProps) {
  const generatedId = id ?? `checkbox-${name ?? "field"}`
  const messageId = `${generatedId}-message`

  return (
    <div className={fullWidth ? "w-full" : "w-fit"}>
      <div className="flex items-start gap-3">
        <input
          id={generatedId}
          name={name}
          type="checkbox"
          className={[
            "mt-0.5 size-4 shrink-0 cursor-pointer rounded border-outline-variant accent-primary",
            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
            "disabled:cursor-not-allowed disabled:opacity-50",
            error ? "outline outline-1 outline-error" : "",
            className,
          ]
            .filter(Boolean)
            .join(" ")}
          disabled={disabled}
          required={required}
          aria-invalid={Boolean(error)}
          aria-describedby={error || helperText ? messageId : undefined}
          {...props}
        />

        {label && (
          <label
            htmlFor={generatedId}
            className={[
              "text-sm font-medium text-on-surface",
              disabled ? "cursor-not-allowed opacity-50" : "cursor-pointer",
            ].join(" ")}
          >
            {label}
            {required && (
              <span className="ml-1 text-error" aria-hidden="true">
                *
              </span>
            )}
          </label>
        )}
      </div>

      {(error || helperText) && (
        <p
          id={messageId}
          className={`ml-7 mt-1.5 text-xs ${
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

export default Checkbox

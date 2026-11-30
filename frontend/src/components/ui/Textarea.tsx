
import type {
    TextareaHTMLAttributes,
} from "react"

interface TextareaProps
    extends TextareaHTMLAttributes<HTMLTextAreaElement> {
    label?: string
    helperText?: string
    error?: string
    fullWidth?: boolean
}

function Textarea({
    label,
    helperText,
    error,
    fullWidth = true,
    id,
    name,
    className = "",
    disabled = false,
    required = false,
    rows = 4,
    ...props
}: TextareaProps) {
    const generatedId = id ?? `textarea-${name ?? "field"}`
    const messageId = `${generatedId}-message`

    const textareaClasses = [
        "min-h-24 w-full resize-y rounded-control border bg-surface px-3 py-3 text-sm text-on-surface outline-none transition-colors",
        "placeholder:text-on-surface-variant",
        "focus:border-primary focus:ring-2 focus:ring-primary/15",
        "disabled:cursor-not-allowed disabled:bg-surface-container-low disabled:opacity-60",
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

            <textarea
                id={generatedId}
                name={name}
                rows={rows}
                className={textareaClasses}
                disabled={disabled}
                required={required}
                aria-invalid={Boolean(error)}
                aria-describedby={error || helperText ? messageId : undefined}
                {...props}
            />

            {(error || helperText) && (
                <p
                    id={messageId}
                    className={`mt-1.5 text-xs ${error ? "text-error" : "text-on-surface-variant"
                        }`}
                    role={error ? "alert" : undefined}
                >
                    {error || helperText}
                </p>
            )}
        </div>
    )
}

export default Textarea

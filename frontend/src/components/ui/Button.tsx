
import type {
    ButtonHTMLAttributes,
    ReactNode,
} from "react"

type ButtonVariant = "primary" | "secondary" | "outline"
type ButtonSize = "sm" | "md" | "lg"

interface ButtonProps
    extends ButtonHTMLAttributes<HTMLButtonElement> {
    variant?: ButtonVariant
    size?: ButtonSize
    loading?: boolean
    fullWidth?: boolean
    icon?: ReactNode
    iconPosition?: "start" | "end"
}

const baseStyles =
    "inline-flex items-center justify-center gap-2 rounded-control font-medium transition-all duration-150 active:scale-[0.98] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2 disabled:pointer-events-none disabled:opacity-50 disabled:active:scale-100"

const variantStyles: Record<ButtonVariant, string> = {
    primary:
        "bg-primary text-white shadow-[var(--shadow-card)] hover:bg-primary-container hover:shadow-[var(--shadow-card-hover)]",
    secondary:
        "bg-secondary text-white shadow-[var(--shadow-card)] hover:bg-primary hover:shadow-[var(--shadow-card-hover)]",
    outline:
        "border border-outline-variant bg-surface text-on-surface hover:bg-surface-container-low",
}

const sizeStyles: Record<ButtonSize, string> = {
    sm: "min-h-9 px-3 text-sm",
    md: "min-h-10 px-4 text-sm",
    lg: "min-h-12 px-6 text-base",
}

function Button({
    children,
    variant = "primary",
    size = "md",
    loading = false,
    fullWidth = false,
    icon,
    iconPosition = "start",
    disabled = false,
    className = "",
    type = "button",
    ...props
}: ButtonProps) {
    const buttonClasses = [
        baseStyles,
        variantStyles[variant],
        sizeStyles[size],
        fullWidth ? "w-full" : "",
        className,
    ]
        .filter(Boolean)
        .join(" ")

    return (
        <button
            type={type}
            className={buttonClasses}
            disabled={disabled || loading}
            aria-busy={loading}
            {...props}
        >
            {loading ? (
                <span
                    className="size-4 animate-spin rounded-full border-2 border-current border-r-transparent"
                    aria-hidden="true"
                />
            ) : (
                icon && iconPosition === "start" && (
                    <span className="inline-flex" aria-hidden="true">
                        {icon}
                    </span>
                )
            )}

            {children}

            {!loading && icon && iconPosition === "end" && (
                <span className="inline-flex" aria-hidden="true">
                    {icon}
                </span>
            )}
        </button>
    )
}

export default Button


import type { HTMLAttributes } from "react"

type BadgeVariant =
    | "default"
    | "success"
    | "warning"
    | "error"
    | "info"

type BadgeSize = "sm" | "md"

interface BadgeProps extends HTMLAttributes<HTMLSpanElement> {
    variant?: BadgeVariant
    size?: BadgeSize
    dot?: boolean
}

const variantStyles: Record<BadgeVariant, string> = {
    default: "bg-surface-container-low text-on-surface-variant",
    success: "bg-green-100 text-green-800",
    warning: "bg-amber-100 text-amber-800",
    error: "bg-red-100 text-red-800",
    info: "bg-teal-100 text-teal-800",
}

const dotStyles: Record<BadgeVariant, string> = {
    default: "bg-on-surface-variant",
    success: "bg-green-600",
    warning: "bg-amber-600",
    error: "bg-red-600",
    info: "bg-teal-600",
}

const sizeStyles: Record<BadgeSize, string> = {
    sm: "px-2 py-0.5 text-xs",
    md: "px-2.5 py-1 text-sm",
}

function Badge({
    children,
    variant = "default",
    size = "sm",
    dot = false,
    className = "",
    ...props
}: BadgeProps) {
    return (
        <span
            className={[
                "inline-flex w-fit items-center gap-1.5 rounded-full font-medium",
                variantStyles[variant],
                sizeStyles[size],
                className,
            ]
                .filter(Boolean)
                .join(" ")}
            {...props}
        >
            {dot && (
                <span
                    className={`size-1.5 shrink-0 rounded-full ${dotStyles[variant]}`}
                    aria-hidden="true"
                />
            )}
            {children}
        </span>
    )
}

export default Badge


import type { HTMLAttributes } from "react"

type CardVariant = "default" | "outlined" | "elevated"

type CardPadding = "none" | "sm" | "md" | "lg"

interface CardProps extends HTMLAttributes<HTMLDivElement> {
  variant?: CardVariant
  padding?: CardPadding
  interactive?: boolean
}

const variantStyles: Record<CardVariant, string> = {
  default: "border border-transparent bg-surface",
  outlined: "border border-outline-variant/80 bg-surface",
  elevated: "border border-transparent bg-surface shadow-[var(--shadow-card)]",
}

const paddingStyles: Record<CardPadding, string> = {
  none: "p-0",
  sm: "p-3",
  md: "p-4",
  lg: "p-6",
}

function Card({
  children,
  variant = "outlined",
  padding = "md",
  interactive = false,
  className = "",
  ...props
}: CardProps) {
  return (
    <div
      className={[
        "rounded-card",
        variantStyles[variant],
        paddingStyles[padding],
        interactive
          ? "transition-all duration-200 hover:-translate-y-0.5 hover:border-primary-border hover:shadow-[var(--shadow-card-hover)]"
          : "",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {children}
    </div>
  )
}

export default Card

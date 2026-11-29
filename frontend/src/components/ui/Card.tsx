
import type { HTMLAttributes } from "react"

type CardVariant = "default" | "outlined" | "elevated"

type CardPadding = "none" | "sm" | "md" | "lg"

interface CardProps extends HTMLAttributes<HTMLDivElement> {
  variant?: CardVariant
  padding?: CardPadding
}

const variantStyles: Record<CardVariant, string> = {
  default: "border border-transparent bg-surface",
  outlined: "border border-outline-variant bg-surface",
  elevated: "border border-transparent bg-surface shadow-card",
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
  className = "",
  ...props
}: CardProps) {
  return (
    <div
      className={[
        "rounded-card",
        variantStyles[variant],
        paddingStyles[padding],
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

import type { HTMLAttributes, ReactNode } from "react"
import Button from "./Button"

export type EmptyStateSize = "sm" | "md" | "lg"

export type EmptyStateHeadingLevel = "h2" | "h3" | "h4" | "p"

export interface EmptyStateProps
  extends Omit<HTMLAttributes<HTMLDivElement>, "title"> {
  icon?: ReactNode
  iconName?: string
  showIcon?: boolean
  title: string
  headingLevel?: EmptyStateHeadingLevel
  description?: ReactNode
  actionLabel?: string
  onAction?: () => void
  actionAriaLabel?: string
  secondaryActionLabel?: string
  onSecondaryAction?: () => void
  secondaryActionAriaLabel?: string
  actions?: ReactNode
  size?: EmptyStateSize
  className?: string
}

interface EmptyStateSizeConfig {
  containerClass: string
  iconBadgeClass: string
  iconFontSize: string
  titleClass: string
  descriptionClass: string
  buttonSize: "sm" | "md"
}

const sizeStyles: Record<EmptyStateSize, EmptyStateSizeConfig> = {
  sm: {
    containerClass: "gap-3 px-4 py-6",
    iconBadgeClass: "size-10",
    iconFontSize: "20px",
    titleClass: "text-sm font-semibold",
    descriptionClass: "max-w-xs text-xs leading-5",
    buttonSize: "sm",
  },
  md: {
    containerClass: "gap-4 px-6 py-10",
    iconBadgeClass: "size-12",
    iconFontSize: "24px",
    titleClass: "text-base font-semibold",
    descriptionClass: "max-w-sm text-sm leading-6",
    buttonSize: "md",
  },
  lg: {
    containerClass: "gap-5 px-8 py-14",
    iconBadgeClass: "size-14",
    iconFontSize: "28px",
    titleClass: "text-lg font-semibold",
    descriptionClass: "max-w-md text-sm leading-6",
    buttonSize: "md",
  },
}

function EmptyState({
  icon,
  iconName = "inbox",
  showIcon = true,
  title,
  headingLevel = "h3",
  description,
  actionLabel,
  onAction,
  actionAriaLabel,
  secondaryActionLabel,
  onSecondaryAction,
  secondaryActionAriaLabel,
  actions,
  size = "md",
  className = "",
  ...props
}: EmptyStateProps) {
  const sizeConfig = sizeStyles[size]
  const HeadingTag = headingLevel
  const hasDescription =
    description !== undefined && description !== null && description !== ""
  const hasCustomIcon = icon !== undefined && icon !== null
  const hasActions = Boolean(actionLabel || secondaryActionLabel || actions)

  return (
    <div
      className={[
        "flex w-full min-w-0 flex-col items-center justify-center text-center",
        sizeConfig.containerClass,
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {showIcon && (
        <div
          aria-hidden="true"
          className={[
            "flex shrink-0 items-center justify-center rounded-full bg-surface-container-low text-primary",
            sizeConfig.iconBadgeClass,
          ].join(" ")}
        >
          {hasCustomIcon ? (
            icon
          ) : (
            <span
              className="material-symbols-outlined"
              style={{ fontSize: sizeConfig.iconFontSize }}
            >
              {iconName}
            </span>
          )}
        </div>
      )}

      <div className="min-w-0 max-w-full space-y-1.5 break-words">
        <HeadingTag className={["text-on-surface", sizeConfig.titleClass].join(" ")}>
          {title}
        </HeadingTag>

        {hasDescription && (
          <p
            className={[
              "mx-auto text-on-surface-variant",
              sizeConfig.descriptionClass,
            ].join(" ")}
          >
            {description}
          </p>
        )}
      </div>

      {hasActions && (
        <div className="flex flex-wrap items-center justify-center gap-2.5">
          {actionLabel && (
            <Button
              variant="primary"
              size={sizeConfig.buttonSize}
              onClick={onAction}
              aria-label={actionAriaLabel}
            >
              {actionLabel}
            </Button>
          )}

          {secondaryActionLabel && (
            <Button
              variant="outline"
              size={sizeConfig.buttonSize}
              onClick={onSecondaryAction}
              aria-label={secondaryActionAriaLabel}
            >
              {secondaryActionLabel}
            </Button>
          )}

          {actions}
        </div>
      )}
    </div>
  )
}

export default EmptyState


import type { CSSProperties, HTMLAttributes } from "react"

export type LoadingVariant = "spinner" | "skeleton" | "page"

export type LoadingSize = "sm" | "md" | "lg"

export type SkeletonShape = "text" | "circle" | "rectangle"

export interface LoadingStateProps
  extends Omit<HTMLAttributes<HTMLDivElement>, "title"> {
  variant?: LoadingVariant
  size?: LoadingSize
  message?: string
  title?: string
  description?: string
  shape?: SkeletonShape
  width?: string | number
  height?: string | number
  lines?: number
  rounded?: boolean
  centered?: boolean
  fullScreen?: boolean
  minHeight?: string | number
  ariaLabel?: string
  className?: string
}

const spinnerSizeStyles: Record<LoadingSize, string> = {
  sm: "size-4 border-2",
  md: "size-6 border-2",
  lg: "size-10 border-[3px]",
}

const textHeightStyles: Record<LoadingSize, string> = {
  sm: "h-3",
  md: "h-4",
  lg: "h-5",
}

const circleSizeStyles: Record<LoadingSize, string> = {
  sm: "size-8",
  md: "size-11",
  lg: "size-14",
}

const rectangleHeightStyles: Record<LoadingSize, string> = {
  sm: "h-20",
  md: "h-32",
  lg: "h-44",
}

function toCssDimension(value?: string | number): string | undefined {
  if (value === undefined) {
    return undefined
  }

  return typeof value === "number" ? `${value}px` : value
}

function LoadingState({
  variant = "spinner",
  size,
  message,
  title,
  description,
  shape = "text",
  width,
  height,
  lines = 1,
  rounded = true,
  centered = false,
  fullScreen = false,
  minHeight,
  ariaLabel,
  className = "",
  style,
  ...props
}: LoadingStateProps) {
  const resolvedSize: LoadingSize =
    size ?? (variant === "page" ? "lg" : "md")

  if (variant === "skeleton") {
    const resolvedWidth = toCssDimension(width)
    const resolvedHeight = toCssDimension(height)
    const safeLines = Math.max(1, Math.floor(lines))
    const accessibleLabel = ariaLabel ?? message ?? "Loading content..."

    if (shape === "circle") {
      const circleWidth = resolvedWidth ?? resolvedHeight
      const circleHeight = resolvedHeight ?? resolvedWidth
      const circleStyle: CSSProperties = {
        ...style,
        ...(circleWidth !== undefined ? { width: circleWidth } : {}),
        ...(circleHeight !== undefined ? { height: circleHeight } : {}),
      }

      return (
        <div
          role="status"
          aria-live="polite"
          aria-busy="true"
          className={["inline-flex items-center", className]
            .filter(Boolean)
            .join(" ")}
          style={circleStyle}
          {...props}
        >
          <span className="sr-only">{accessibleLabel}</span>
          <div
            aria-hidden="true"
            className={[
              "shrink-0 rounded-full bg-outline-variant/35 motion-safe:animate-pulse",
              circleWidth === undefined && circleHeight === undefined
                ? circleSizeStyles[resolvedSize]
                : "size-full",
            ].join(" ")}
          />
        </div>
      )
    }

    if (shape === "rectangle") {
      const rectangleStyle: CSSProperties = {
        ...style,
        ...(resolvedWidth !== undefined ? { width: resolvedWidth } : {}),
        ...(resolvedHeight !== undefined ? { height: resolvedHeight } : {}),
      }

      return (
        <div
          role="status"
          aria-live="polite"
          aria-busy="true"
          className={[
            resolvedWidth === undefined ? "w-full" : "",
            className,
          ]
            .filter(Boolean)
            .join(" ")}
          style={rectangleStyle}
          {...props}
        >
          <span className="sr-only">{accessibleLabel}</span>
          <div
            aria-hidden="true"
            className={[
              "w-full bg-outline-variant/35 motion-safe:animate-pulse",
              rounded ? "rounded-card" : "rounded-none",
              resolvedHeight === undefined
                ? rectangleHeightStyles[resolvedSize]
                : "h-full",
            ].join(" ")}
          />
        </div>
      )
    }

    const textContainerStyle: CSSProperties = {
      ...style,
      ...(resolvedWidth !== undefined ? { width: resolvedWidth } : {}),
    }

    return (
      <div
        role="status"
        aria-live="polite"
        aria-busy="true"
        className={[
          resolvedWidth === undefined ? "w-full" : "",
          className,
        ]
          .filter(Boolean)
          .join(" ")}
        style={textContainerStyle}
        {...props}
      >
        <span className="sr-only">{accessibleLabel}</span>
        <div aria-hidden="true" className="w-full space-y-2">
          {Array.from({ length: safeLines }).map((_, lineIndex) => {
            const isLastMultiLine =
              safeLines > 1 &&
              lineIndex === safeLines - 1 &&
              resolvedWidth === undefined

            return (
              <div
                key={`skeleton-line-${lineIndex}`}
                style={
                  resolvedHeight !== undefined
                    ? { height: resolvedHeight }
                    : undefined
                }
                className={[
                  "bg-outline-variant/35 motion-safe:animate-pulse",
                  rounded ? "rounded" : "rounded-none",
                  resolvedHeight === undefined
                    ? textHeightStyles[resolvedSize]
                    : "",
                  isLastMultiLine ? "w-3/4" : "w-full",
                ]
                  .filter(Boolean)
                  .join(" ")}
              />
            )
          })}
        </div>
      </div>
    )
  }

  if (variant === "page") {
    const resolvedTitle = title ?? message ?? "Loading..."
    const resolvedDescription =
      description ?? (title && message ? message : undefined)
    const resolvedMinHeight = toCssDimension(minHeight)
    const pageStyle: CSSProperties = {
      ...style,
      ...(resolvedMinHeight !== undefined
        ? { minHeight: resolvedMinHeight }
        : {}),
    }

    return (
      <div
        role="status"
        aria-live="polite"
        aria-busy="true"
        aria-label={ariaLabel}
        style={pageStyle}
        className={[
          "flex w-full flex-col items-center justify-center px-6 py-10 text-center",
          fullScreen ? "min-h-screen bg-background" : "min-h-56",
          className,
        ]
          .filter(Boolean)
          .join(" ")}
        {...props}
      >
        <span
          aria-hidden="true"
          className={[
            "inline-block shrink-0 rounded-full border-outline-variant/40 border-t-primary motion-safe:animate-spin",
            spinnerSizeStyles[resolvedSize],
          ].join(" ")}
        />

        <p className="mt-4 text-base font-semibold text-on-surface">
          {resolvedTitle}
        </p>

        {resolvedDescription && (
          <p className="mt-1.5 max-w-sm text-sm leading-6 text-on-surface-variant">
            {resolvedDescription}
          </p>
        )}
      </div>
    )
  }

  const accessibleSpinnerLabel = ariaLabel ?? message ?? "Loading..."

  return (
    <div
      role="status"
      aria-live="polite"
      aria-busy="true"
      style={style}
      className={[
        centered
          ? "flex w-full items-center justify-center gap-2.5"
          : "inline-flex items-center gap-2.5",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      <span
        aria-hidden="true"
        className={[
          "inline-block shrink-0 rounded-full border-outline-variant/40 border-t-primary motion-safe:animate-spin",
          spinnerSizeStyles[resolvedSize],
        ].join(" ")}
      />

      {message ? (
        <span className="text-sm font-medium text-on-surface-variant">
          {message}
        </span>
      ) : (
        <span className="sr-only">{accessibleSpinnerLabel}</span>
      )}
    </div>
  )
}

export default LoadingState


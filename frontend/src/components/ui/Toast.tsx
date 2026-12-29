import { useEffect, useId, useRef, useState } from "react"
import type { FocusEvent, KeyboardEvent, ReactNode } from "react"
import { createPortal } from "react-dom"
import { AnimatePresence, m } from "motion/react"
import { TRANSITION_BASE, TRANSITION_FAST } from "../../lib/motion"
import Button from "./Button"

export type ToastVariant = "success" | "error" | "warning" | "info"

export type ToastPosition =
  | "top-right"
  | "top-left"
  | "bottom-right"
  | "bottom-left"

export interface ToastAction {
  label: string
  onClick: () => void
  ariaLabel?: string
}

export interface ToastProps {
  isOpen?: boolean
  onClose?: () => void
  variant?: ToastVariant
  title?: ReactNode
  message: ReactNode
  icon?: ReactNode
  showIcon?: boolean
  showCloseButton?: boolean
  closeButtonLabel?: string
  action?: ToastAction
  duration?: number
  position?: ToastPosition
  className?: string
}

interface ToastVariantStyle {
  accentBorderClass: string
  iconContainerClass: string
  defaultIconName: string
}

const positionStyles: Record<ToastPosition, string> = {
  "top-right": "top-4 right-4 sm:top-6 sm:right-6",
  "top-left": "top-4 left-4 sm:top-6 sm:left-6",
  "bottom-right": "bottom-4 right-4 sm:bottom-6 sm:right-6",
  "bottom-left": "bottom-4 left-4 sm:bottom-6 sm:left-6",
}

const variantStyles: Record<ToastVariant, ToastVariantStyle> = {
  success: {
    accentBorderClass: "border-l-success",
    iconContainerClass: "bg-success-soft text-success",
    defaultIconName: "check_circle",
  },
  error: {
    accentBorderClass: "border-l-error",
    iconContainerClass: "bg-error-soft text-error",
    defaultIconName: "error",
  },
  warning: {
    accentBorderClass: "border-l-warning",
    iconContainerClass: "bg-warning-soft text-warning",
    defaultIconName: "warning",
  },
  info: {
    accentBorderClass: "border-l-primary",
    iconContainerClass: "bg-primary-soft text-primary",
    defaultIconName: "info",
  },
}

interface ToastPanelProps {
  onClose?: () => void
  variant: ToastVariant
  title?: ReactNode
  message: ReactNode
  icon?: ReactNode
  showIcon: boolean
  showCloseButton: boolean
  closeButtonLabel: string
  action?: ToastAction
  duration: number
  position: ToastPosition
  className: string
}

function ToastPanel({
  onClose,
  variant,
  title,
  message,
  icon,
  showIcon,
  showCloseButton,
  closeButtonLabel,
  action,
  duration,
  position,
  className,
}: ToastPanelProps) {
  const toastId = useId()
  const titleId = `${toastId}-title`
  const messageId = `${toastId}-message`

  const [isPaused, setIsPaused] = useState(false)
  const onCloseRef = useRef(onClose)
  const remainingMsRef = useRef(duration)

  useEffect(() => {
    onCloseRef.current = onClose
  }, [onClose])

  useEffect(() => {
    remainingMsRef.current = duration
  }, [duration])

  useEffect(() => {
    if (duration <= 0 || isPaused) {
      return
    }

    const delay =
      remainingMsRef.current > 0 ? remainingMsRef.current : duration
    const startedAt = Date.now()

    const timerId = window.setTimeout(() => {
      remainingMsRef.current = 0
      onCloseRef.current?.()
    }, delay)

    return () => {
      window.clearTimeout(timerId)
      const elapsed = Date.now() - startedAt
      remainingMsRef.current = Math.max(0, delay - elapsed)
    }
  }, [duration, isPaused])

  const hasTitle = title !== undefined && title !== null && title !== ""
  const isError = variant === "error"
  const styleConfig = variantStyles[variant]

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === "Escape" && onCloseRef.current) {
      event.preventDefault()
      event.stopPropagation()
      onCloseRef.current()
    }
  }

  const handleBlur = (event: FocusEvent<HTMLDivElement>) => {
    if (
      event.relatedTarget instanceof Node &&
      event.currentTarget.contains(event.relatedTarget)
    ) {
      return
    }
    setIsPaused(false)
  }

  const isTop = position.startsWith("top-")

  return (
    <m.div
      initial={{ opacity: 0, y: isTop ? -12 : 12, scale: 0.96 }}
      animate={{ opacity: 1, y: 0, scale: 1, transition: TRANSITION_BASE }}
      exit={{ opacity: 0, y: isTop ? -8 : 8, scale: 0.96, transition: TRANSITION_FAST }}
      role={isError ? "alert" : "status"}
      aria-live={isError ? "assertive" : "polite"}
      aria-atomic="true"
      aria-labelledby={hasTitle ? titleId : undefined}
      aria-describedby={messageId}
      onMouseEnter={() => setIsPaused(true)}
      onMouseLeave={() => setIsPaused(false)}
      onFocus={() => setIsPaused(true)}
      onBlur={handleBlur}
      onKeyDown={handleKeyDown}
      className={[
        "fixed z-[70] flex w-[calc(100vw-2rem)] max-w-sm items-start gap-3 rounded-card border border-outline-variant/80 border-l-4 bg-surface p-4 text-on-surface shadow-[var(--shadow-popover)]",
        positionStyles[position],
        styleConfig.accentBorderClass,
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      {showIcon && (
        <div
          aria-hidden="true"
          className={[
            "flex size-9 shrink-0 items-center justify-center rounded-full",
            styleConfig.iconContainerClass,
          ].join(" ")}
        >
          {icon ?? (
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "20px" }}
            >
              {styleConfig.defaultIconName}
            </span>
          )}
        </div>
      )}

      <div className="min-w-0 flex-1">
        {hasTitle && (
          <p
            id={titleId}
            className="text-sm font-semibold leading-5 text-on-surface"
          >
            {title}
          </p>
        )}

        <p
          id={messageId}
          className={[
            "text-sm leading-5 text-on-surface-variant",
            hasTitle ? "mt-1" : "",
          ]
            .filter(Boolean)
            .join(" ")}
        >
          {message}
        </p>

        {action && (
          <div className="mt-3">
            <Button
              variant="outline"
              size="sm"
              onClick={action.onClick}
              aria-label={action.ariaLabel}
            >
              {action.label}
            </Button>
          </div>
        )}
      </div>

      {showCloseButton && (
        <button
          type="button"
          onClick={() => onCloseRef.current?.()}
          aria-label={closeButtonLabel}
          className="flex size-8 shrink-0 items-center justify-center rounded-control text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
        >
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "18px" }}
            aria-hidden="true"
          >
            close
          </span>
        </button>
      )}
    </m.div>
  )
}

function Toast({
  isOpen = true,
  onClose,
  variant = "info",
  title,
  message,
  icon,
  showIcon = true,
  showCloseButton = true,
  closeButtonLabel = "Dismiss notification",
  action,
  duration = 5000,
  position = "top-right",
  className = "",
}: ToastProps) {
  if (typeof document === "undefined") {
    return null
  }

  return createPortal(
    <AnimatePresence>
      {isOpen && (
        <ToastPanel
          key="toast-panel"
          onClose={onClose}
          variant={variant}
          title={title}
          message={message}
          icon={icon}
          showIcon={showIcon}
          showCloseButton={showCloseButton}
          closeButtonLabel={closeButtonLabel}
          action={action}
          duration={duration}
          position={position}
          className={className}
        />
      )}
    </AnimatePresence>,
    document.body
  )
}

export default Toast


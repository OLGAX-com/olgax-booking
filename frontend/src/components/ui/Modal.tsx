import { useEffect, useId, useRef } from "react"
import type { MouseEvent, ReactNode } from "react"
import { createPortal } from "react-dom"
import { AnimatePresence, m } from "motion/react"
import { TRANSITION_FAST, scaleInVariants } from "../../lib/motion"

export type ModalSize = "sm" | "md" | "lg" | "xl"

export interface ModalProps {
  isOpen: boolean
  onClose: () => void
  title?: ReactNode
  description?: ReactNode
  ariaLabel?: string
  children: ReactNode
  footer?: ReactNode
  headerActions?: ReactNode
  size?: ModalSize
  closeOnBackdropClick?: boolean
  closeOnEscape?: boolean
  showCloseButton?: boolean
  closeButtonLabel?: string
  className?: string
  bodyClassName?: string
}

const sizeStyles: Record<ModalSize, string> = {
  sm: "max-w-2xl",
  md: "max-w-2xl",
  lg: "max-w-2xl",
  xl: "max-w-4xl",
}

const focusableSelector = [
  "a[href]",
  "area[href]",
  'button:not([disabled]):not([tabindex="-1"])',
  'input:not([disabled]):not([type="hidden"]):not([tabindex="-1"])',
  'select:not([disabled]):not([tabindex="-1"])',
  'textarea:not([disabled]):not([tabindex="-1"])',
  "iframe",
  '[contenteditable="true"]',
  '[tabindex]:not([tabindex="-1"])',
].join(", ")

let openModalCount = 0
let previousBodyOverflow = ""
let previousBodyPaddingRight = ""
const openModalStack: HTMLElement[] = []

function lockBodyScroll(): void {
  if (openModalCount === 0) {
    previousBodyOverflow = document.body.style.overflow
    previousBodyPaddingRight = document.body.style.paddingRight

    const scrollbarWidth =
      window.innerWidth - document.documentElement.clientWidth

    if (scrollbarWidth > 0) {
      const computedPaddingRight =
        Number.parseFloat(window.getComputedStyle(document.body).paddingRight) ||
        0
      document.body.style.paddingRight = `${computedPaddingRight + scrollbarWidth}px`
    }

    document.body.style.overflow = "hidden"
  }

  openModalCount += 1
}

function unlockBodyScroll(): void {
  openModalCount = Math.max(0, openModalCount - 1)

  if (openModalCount === 0) {
    document.body.style.overflow = previousBodyOverflow
    document.body.style.paddingRight = previousBodyPaddingRight
  }
}

function getFocusableElements(container: HTMLElement): HTMLElement[] {
  return Array.from(
    container.querySelectorAll<HTMLElement>(focusableSelector)
  ).filter(
    (element) =>
      element.getClientRects().length > 0 &&
      window.getComputedStyle(element).visibility !== "hidden" &&
      !element.closest("[inert]")
  )
}

function Modal({
  isOpen,
  onClose,
  title,
  description,
  ariaLabel,
  children,
  footer,
  headerActions,
  size = "md",
  closeOnBackdropClick = true,
  closeOnEscape = true,
  showCloseButton = true,
  closeButtonLabel = "Close modal",
  className = "",
  bodyClassName = "",
}: ModalProps) {
  const modalId = useId()
  const dialogRef = useRef<HTMLDivElement>(null)
  const onCloseRef = useRef(onClose)
  const isBackdropMouseDownRef = useRef(false)

  useEffect(() => {
    onCloseRef.current = onClose
  }, [onClose])

  useEffect(() => {
    if (!isOpen) {
      return
    }

    lockBodyScroll()

    return () => {
      unlockBodyScroll()
    }
  }, [isOpen])

  useEffect(() => {
    if (!isOpen) {
      return
    }

    const dialog = dialogRef.current
    if (!dialog) {
      return
    }

    openModalStack.push(dialog)

    const previouslyFocused =
      document.activeElement instanceof HTMLElement &&
      !dialog.contains(document.activeElement)
        ? document.activeElement
        : null

    if (!dialog.contains(document.activeElement)) {
      const focusableElements = getFocusableElements(dialog)
      const initialFocusTarget = focusableElements[0] ?? dialog
      initialFocusTarget.focus()
    }

    const handleFocusIn = (event: FocusEvent) => {
      if (openModalStack[openModalStack.length - 1] !== dialog) {
        return
      }

      if (event.target instanceof Node && !dialog.contains(event.target)) {
        const focusableElements = getFocusableElements(dialog)
        const fallbackTarget = focusableElements[0] ?? dialog
        fallbackTarget.focus()
      }
    }

    const handleTabKeyDown = (event: KeyboardEvent) => {
      if (event.key !== "Tab") {
        return
      }

      if (openModalStack[openModalStack.length - 1] !== dialog) {
        return
      }

      const focusableElements = getFocusableElements(dialog)
      if (focusableElements.length === 0) {
        event.preventDefault()
        dialog.focus()
        return
      }

      const firstElement = focusableElements[0]
      const lastElement = focusableElements[focusableElements.length - 1]
      const activeElement = document.activeElement

      if (activeElement === dialog || !dialog.contains(activeElement)) {
        event.preventDefault()
        if (event.shiftKey) {
          lastElement.focus()
        } else {
          firstElement.focus()
        }
        return
      }

      if (event.shiftKey && activeElement === firstElement) {
        event.preventDefault()
        lastElement.focus()
      } else if (!event.shiftKey && activeElement === lastElement) {
        event.preventDefault()
        firstElement.focus()
      }
    }

    document.addEventListener("focusin", handleFocusIn)
    document.addEventListener("keydown", handleTabKeyDown)

    return () => {
      document.removeEventListener("focusin", handleFocusIn)
      document.removeEventListener("keydown", handleTabKeyDown)

      const stackIndex = openModalStack.lastIndexOf(dialog)
      if (stackIndex !== -1) {
        openModalStack.splice(stackIndex, 1)
      }

      if (previouslyFocused && previouslyFocused.isConnected) {
        previouslyFocused.focus()
      }
    }
  }, [isOpen])

  useEffect(() => {
    if (!isOpen || !closeOnEscape) {
      return
    }

    const handleEscape = (event: KeyboardEvent) => {
      if (event.key !== "Escape") {
        return
      }

      if (openModalStack[openModalStack.length - 1] !== dialogRef.current) {
        return
      }

      event.preventDefault()
      onCloseRef.current()
    }

    document.addEventListener("keydown", handleEscape)

    return () => {
      document.removeEventListener("keydown", handleEscape)
    }
  }, [isOpen, closeOnEscape])

  if (typeof document === "undefined") {
    return null
  }

  const titleId = `${modalId}-title`
  const descriptionId = `${modalId}-description`
  const hasTitle = title !== undefined && title !== null && title !== ""
  const hasDescription =
    description !== undefined && description !== null && description !== ""
  const showHeader = Boolean(
    hasTitle || hasDescription || headerActions || showCloseButton
  )

  const handleBackdropMouseDown = (event: MouseEvent<HTMLDivElement>) => {
    isBackdropMouseDownRef.current = event.target === event.currentTarget
  }

  const handleBackdropClick = (event: MouseEvent<HTMLDivElement>) => {
    if (
      closeOnBackdropClick &&
      isBackdropMouseDownRef.current &&
      event.target === event.currentTarget
    ) {
      onCloseRef.current()
    }

    isBackdropMouseDownRef.current = false
  }

  return createPortal(
    <AnimatePresence>
      {isOpen && (
        <m.div
          key="modal-backdrop"
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          exit={{ opacity: 0 }}
          transition={TRANSITION_FAST}
          className="fixed inset-0 z-50 flex items-center justify-center bg-on-surface/45 p-4 backdrop-blur-[2px] sm:p-6"
          onMouseDown={handleBackdropMouseDown}
          onClick={handleBackdropClick}
        >
          <m.div
            ref={dialogRef}
            role="dialog"
            aria-modal="true"
            aria-labelledby={hasTitle ? titleId : undefined}
            aria-label={!hasTitle ? (ariaLabel ?? "Dialog") : undefined}
            aria-describedby={hasDescription ? descriptionId : undefined}
            tabIndex={-1}
            variants={scaleInVariants}
            initial="hidden"
            animate="visible"
            exit="exit"
            className={[
              "flex max-h-[calc(100dvh-2rem)] w-full flex-col overflow-hidden rounded-panel border border-outline-variant/80 bg-surface text-on-surface shadow-[var(--shadow-dialog)] focus:outline-none sm:max-h-[calc(100dvh-3rem)]",
              sizeStyles[size],
              className,
            ]
              .filter(Boolean)
              .join(" ")}
          >
            {showHeader && (
              <div className="flex shrink-0 items-start justify-between gap-4 border-b border-outline-variant px-6 py-4">
                <div className="min-w-0 flex-1">
                  {hasTitle && (
                    <h2
                      id={titleId}
                      className="text-lg font-semibold leading-6 text-on-surface"
                    >
                      {title}
                    </h2>
                  )}

                  {hasDescription && (
                    <p
                      id={descriptionId}
                      className="mt-1 text-sm text-on-surface-variant"
                    >
                      {description}
                    </p>
                  )}
                </div>

                {(headerActions || showCloseButton) && (
                  <div className="flex shrink-0 items-center gap-2">
                    {headerActions}

                    {showCloseButton && (
                      <button
                        type="button"
                        onClick={onClose}
                        aria-label={closeButtonLabel}
                        className="flex size-9 items-center justify-center rounded-control text-on-surface-variant transition-colors hover:bg-surface-container-low hover:text-on-surface focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
                      >
                        <span
                          className="material-symbols-outlined"
                          style={{ fontSize: "20px" }}
                          aria-hidden="true"
                        >
                          close
                        </span>
                      </button>
                    )}
                  </div>
                )}
              </div>
            )}

            <div
              className={["min-h-0 flex-1 overflow-y-auto px-6 py-5", bodyClassName]
                .filter(Boolean)
                .join(" ")}
            >
              {children}
            </div>

            {footer && (
              <div className="flex shrink-0 flex-wrap items-center justify-end gap-3 border-t border-outline-variant bg-surface-container-low/40 px-6 py-4">
                {footer}
              </div>
            )}
          </m.div>
        </m.div>
      )}
    </AnimatePresence>,
    document.body
  )
}

export default Modal

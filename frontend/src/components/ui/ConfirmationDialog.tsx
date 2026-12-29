import type { ReactNode } from "react"
import Button from "./Button"
import Modal from "./Modal"

export type ConfirmationDialogVariant = "default" | "danger"

export interface ConfirmationDialogProps {
  isOpen: boolean
  onClose: () => void
  onConfirm: () => void
  title: ReactNode
  description?: ReactNode
  children?: ReactNode
  confirmText?: string
  cancelText?: string
  variant?: ConfirmationDialogVariant
  loading?: boolean
  disabled?: boolean
  icon?: ReactNode
  showIcon?: boolean
  closeOnBackdropClick?: boolean
  closeOnEscape?: boolean
  showCloseButton?: boolean
  className?: string
}

const dangerConfirmButtonClasses =
  "bg-error! text-white! hover:bg-error/90! focus-visible:ring-error!"

function ConfirmationDialog({
  isOpen,
  onClose,
  onConfirm,
  title,
  description,
  children,
  confirmText = "Confirm",
  cancelText = "Cancel",
  variant = "default",
  loading = false,
  disabled = false,
  icon,
  showIcon = true,
  closeOnBackdropClick = true,
  closeOnEscape = true,
  showCloseButton = true,
  className = "",
}: ConfirmationDialogProps) {
  const isDanger = variant === "danger"
  const hasDescription =
    description !== undefined && description !== null && description !== ""
  const hasChildren = children !== undefined && children !== null
  const hasBodyContent = showIcon || hasDescription || hasChildren

  const handleClose = () => {
    if (loading) {
      return
    }

    onClose()
  }

  const handleConfirm = () => {
    if (loading || disabled) {
      return
    }

    onConfirm()
  }

  return (
    <Modal
      isOpen={isOpen}
      onClose={handleClose}
      title={title}
      size="sm"
      closeOnBackdropClick={closeOnBackdropClick && !loading}
      closeOnEscape={closeOnEscape && !loading}
      showCloseButton={showCloseButton && !loading}
      className={["max-w-md", className].filter(Boolean).join(" ")}
      bodyClassName={!hasBodyContent ? "py-0!" : ""}
      footer={
        <>
          <Button
            variant="outline"
            onClick={handleClose}
            disabled={loading}
          >
            {cancelText}
          </Button>
          <Button
            variant="primary"
            onClick={handleConfirm}
            loading={loading}
            disabled={disabled || loading}
            className={isDanger ? dangerConfirmButtonClasses : ""}
          >
            {confirmText}
          </Button>
        </>
      }
    >
      {hasBodyContent && (
        <div className="flex items-start gap-3.5">
          {showIcon && (
            <div
              aria-hidden="true"
              className={[
                "flex size-10 shrink-0 items-center justify-center rounded-full",
                isDanger
                  ? "bg-error-soft text-error"
                  : "bg-primary-soft text-primary",
              ].join(" ")}
            >
              {icon ?? (
                <span
                  className="material-symbols-outlined"
                  style={{ fontSize: "20px" }}
                >
                  {isDanger ? "warning" : "help"}
                </span>
              )}
            </div>
          )}

          {(hasDescription || hasChildren) && (
            <div className="min-w-0 flex-1 space-y-3">
              {hasDescription && (
                <p className="text-sm leading-6 text-on-surface-variant">
                  {description}
                </p>
              )}

              {children}
            </div>
          )}
        </div>
      )}
    </Modal>
  )
}

export default ConfirmationDialog

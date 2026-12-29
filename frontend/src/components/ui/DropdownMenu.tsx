import {
  isValidElement,
  useCallback,
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
} from "react"
import type {
  ComponentProps,
  KeyboardEvent,
  MouseEvent,
  ReactElement,
  ReactNode,
} from "react"
import { createPortal } from "react-dom"
import { AnimatePresence, m } from "motion/react"
import { TRANSITION_FAST } from "../../lib/motion"
import Button from "./Button"
import Divider from "./Divider"

export type DropdownMenuAlign = "start" | "end"

export type DropdownMenuItemVariant = "default" | "danger"

export interface DropdownMenuActionItem {
  type?: "item"
  id: string
  label: string
  onSelect: () => void
  icon?: ReactNode
  shortcut?: string
  variant?: DropdownMenuItemVariant
  disabled?: boolean
}

export interface DropdownMenuDividerItem {
  type: "divider"
  id: string
}

export interface DropdownMenuLabelItem {
  type: "label"
  id: string
  label: string
}

export type DropdownMenuEntry =
  | DropdownMenuActionItem
  | DropdownMenuDividerItem
  | DropdownMenuLabelItem

export interface DropdownMenuProps {
  items: readonly DropdownMenuEntry[]
  trigger?: ReactNode
  triggerLabel?: string
  triggerAriaLabel?: string
  align?: DropdownMenuAlign
  isOpen?: boolean
  defaultOpen?: boolean
  onOpenChange?: (isOpen: boolean) => void
  disabled?: boolean
  closeOnSelect?: boolean
  menuAriaLabel?: string
  className?: string
  menuClassName?: string
}

const VIEWPORT_MARGIN = 8
const MENU_OFFSET = 6

function isCustomButtonComponent(
  node: ReactNode
): node is ReactElement<ComponentProps<typeof Button>> {
  return isValidElement(node) && node.type === Button
}

function isNativeButtonElement(
  node: ReactNode
): node is ReactElement<ComponentProps<"button">> {
  return isValidElement(node) && node.type === "button"
}

function isActionItem(
  entry: DropdownMenuEntry
): entry is DropdownMenuActionItem {
  return entry.type === undefined || entry.type === "item"
}

function DropdownMenu({
  items,
  trigger,
  triggerLabel = "Actions",
  triggerAriaLabel,
  align = "start",
  isOpen,
  defaultOpen = false,
  onOpenChange,
  disabled = false,
  closeOnSelect = true,
  menuAriaLabel,
  className = "",
  menuClassName = "",
}: DropdownMenuProps) {
  const baseId = useId()
  const generatedTriggerId = `${baseId}-trigger`
  const menuId = `${baseId}-menu`

  const [internalOpen, setInternalOpen] = useState(defaultOpen)
  const [portalTarget, setPortalTarget] = useState<HTMLElement | null>(null)

  const triggerContainerRef = useRef<HTMLDivElement | null>(null)
  const menuRef = useRef<HTMLDivElement>(null)
  const onOpenChangeRef = useRef(onOpenChange)
  const pendingFocusRef = useRef<"first" | "last" | "menu" | null>(null)

  const isControlled = isOpen !== undefined
  const open = disabled ? false : isControlled ? isOpen : internalOpen

  const customButtonTrigger = isCustomButtonComponent(trigger) ? trigger : null
  const nativeButtonTrigger = isNativeButtonElement(trigger) ? trigger : null

  const resolvedTriggerId =
    customButtonTrigger?.props.id ??
    nativeButtonTrigger?.props.id ??
    generatedTriggerId

  useEffect(() => {
    onOpenChangeRef.current = onOpenChange
  }, [onOpenChange])

  const setTriggerContainerNode = useCallback((node: HTMLDivElement | null) => {
    triggerContainerRef.current = node

    if (node) {
      const dialogHost = node.closest<HTMLElement>('[role="dialog"]')
      setPortalTarget(dialogHost ?? document.body)
    }
  }, [])

  const setOpen = useCallback(
    (nextOpen: boolean) => {
      if (disabled && nextOpen) {
        return
      }

      if (!isControlled) {
        setInternalOpen(nextOpen)
      }

      onOpenChangeRef.current?.(nextOpen)
    },
    [disabled, isControlled]
  )

  const focusTrigger = useCallback(() => {
    const triggerButton =
      triggerContainerRef.current?.querySelector<HTMLElement>(
        'button:not([disabled]), [role="button"], [tabindex]:not([tabindex="-1"])'
      )
    triggerButton?.focus()
  }, [])

  const getEnabledMenuItems = useCallback((): HTMLButtonElement[] => {
    const menuEl = menuRef.current
    if (!menuEl) {
      return []
    }

    return Array.from(
      menuEl.querySelectorAll<HTMLButtonElement>(
        'button[role="menuitem"]:not([disabled])'
      )
    )
  }, [])

  const focusEnabledMenuItem = useCallback(
    (target: "first" | "last" | "menu") => {
      const enabledItems = getEnabledMenuItems()

      if (target === "first" && enabledItems.length > 0) {
        enabledItems[0].focus()
        return
      }

      if (target === "last" && enabledItems.length > 0) {
        enabledItems[enabledItems.length - 1].focus()
        return
      }

      menuRef.current?.focus()
    },
    [getEnabledMenuItems]
  )

  const handleItemSelect = useCallback(
    (item: DropdownMenuActionItem) => {
      if (item.disabled) {
        return
      }

      if (closeOnSelect) {
        setOpen(false)
        focusTrigger()
      }

      item.onSelect()
    },
    [closeOnSelect, focusTrigger, setOpen]
  )

  useLayoutEffect(() => {
    if (!open) {
      return
    }

    const updatePosition = () => {
      const triggerEl = triggerContainerRef.current
      const menuEl = menuRef.current

      if (!triggerEl || !menuEl) {
        return
      }

      const triggerRect = triggerEl.getBoundingClientRect()
      const menuRect = menuEl.getBoundingClientRect()
      const viewportWidth = window.innerWidth
      const viewportHeight = window.innerHeight

      const spaceBelow = viewportHeight - triggerRect.bottom - VIEWPORT_MARGIN
      const spaceAbove = triggerRect.top - VIEWPORT_MARGIN

      const shouldPlaceBelow =
        spaceBelow >= menuRect.height + MENU_OFFSET || spaceBelow >= spaceAbove

      const rawTop = shouldPlaceBelow
        ? triggerRect.bottom + MENU_OFFSET
        : triggerRect.top - menuRect.height - MENU_OFFSET

      const maxTop = Math.max(
        VIEWPORT_MARGIN,
        viewportHeight - menuRect.height - VIEWPORT_MARGIN
      )
      const clampedTop = Math.min(Math.max(rawTop, VIEWPORT_MARGIN), maxTop)

      const rawLeft =
        align === "end"
          ? triggerRect.right - menuRect.width
          : triggerRect.left

      const maxLeft = Math.max(
        VIEWPORT_MARGIN,
        viewportWidth - menuRect.width - VIEWPORT_MARGIN
      )
      const clampedLeft = Math.min(Math.max(rawLeft, VIEWPORT_MARGIN), maxLeft)

      menuEl.style.top = `${Math.round(clampedTop)}px`
      menuEl.style.left = `${Math.round(clampedLeft)}px`
      menuEl.style.visibility = "visible"
    }

    updatePosition()

    window.addEventListener("resize", updatePosition)
    window.addEventListener("scroll", updatePosition, true)

    let resizeObserver: ResizeObserver | null = null
    if (typeof ResizeObserver !== "undefined") {
      resizeObserver = new ResizeObserver(updatePosition)
      if (menuRef.current) {
        resizeObserver.observe(menuRef.current)
      }
      if (triggerContainerRef.current) {
        resizeObserver.observe(triggerContainerRef.current)
      }
    }

    return () => {
      window.removeEventListener("resize", updatePosition)
      window.removeEventListener("scroll", updatePosition, true)
      resizeObserver?.disconnect()
    }
  }, [align, items, open])

  useEffect(() => {
    if (!open) {
      pendingFocusRef.current = null
      return
    }

    const focusMode = pendingFocusRef.current ?? "menu"
    pendingFocusRef.current = null
    focusEnabledMenuItem(focusMode)
  }, [focusEnabledMenuItem, open])

  useEffect(() => {
    if (!open) {
      return
    }

    const handleOutsidePointerDown = (event: PointerEvent) => {
      const target = event.target
      if (!(target instanceof Node)) {
        return
      }

      if (
        triggerContainerRef.current?.contains(target) ||
        menuRef.current?.contains(target)
      ) {
        return
      }

      setOpen(false)
    }

    const handleEscapeCapture = (event: globalThis.KeyboardEvent) => {
      if (event.key !== "Escape") {
        return
      }

      event.preventDefault()
      event.stopPropagation()
      event.stopImmediatePropagation()
      setOpen(false)
      focusTrigger()
    }

    document.addEventListener("pointerdown", handleOutsidePointerDown, true)
    document.addEventListener("keydown", handleEscapeCapture, true)

    return () => {
      document.removeEventListener(
        "pointerdown",
        handleOutsidePointerDown,
        true
      )
      document.removeEventListener("keydown", handleEscapeCapture, true)
    }
  }, [focusTrigger, open, setOpen])

  const handleTriggerClick = (event: MouseEvent<HTMLElement>) => {
    if (disabled) {
      return
    }

    if (open) {
      setOpen(false)
      return
    }

    pendingFocusRef.current = event.detail === 0 ? "first" : "menu"
    setOpen(true)
  }

  const handleTriggerKeyDown = (event: KeyboardEvent<HTMLElement>) => {
    if (disabled) {
      return
    }

    if (event.key === "ArrowDown") {
      event.preventDefault()
      if (open) {
        focusEnabledMenuItem("first")
        return
      }
      pendingFocusRef.current = "first"
      setOpen(true)
      return
    }

    if (event.key === "ArrowUp") {
      event.preventDefault()
      if (open) {
        focusEnabledMenuItem("last")
        return
      }
      pendingFocusRef.current = "last"
      setOpen(true)
      return
    }

    if (event.key === "Escape" && open) {
      event.preventDefault()
      event.stopPropagation()
      setOpen(false)
      focusTrigger()
    }
  }

  const handleMenuKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    const enabledItems = getEnabledMenuItems()
    const activeElement = document.activeElement
    const currentIndex =
      activeElement instanceof HTMLButtonElement
        ? enabledItems.indexOf(activeElement)
        : -1

    if (event.key === "ArrowDown") {
      event.preventDefault()
      if (enabledItems.length === 0) {
        return
      }
      const nextIndex =
        currentIndex === -1 ? 0 : (currentIndex + 1) % enabledItems.length
      enabledItems[nextIndex].focus()
      return
    }

    if (event.key === "ArrowUp") {
      event.preventDefault()
      if (enabledItems.length === 0) {
        return
      }
      const prevIndex =
        currentIndex <= 0 ? enabledItems.length - 1 : currentIndex - 1
      enabledItems[prevIndex].focus()
      return
    }

    if (event.key === "Home") {
      event.preventDefault()
      if (enabledItems.length > 0) {
        enabledItems[0].focus()
      }
      return
    }

    if (event.key === "End") {
      event.preventDefault()
      if (enabledItems.length > 0) {
        enabledItems[enabledItems.length - 1].focus()
      }
      return
    }

    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault()
      if (currentIndex === -1) {
        return
      }
      const itemId = enabledItems[currentIndex].dataset.menuItemId
      const matchedEntry = items.find(
        (entry): entry is DropdownMenuActionItem =>
          isActionItem(entry) && entry.id === itemId
      )
      if (matchedEntry) {
        handleItemSelect(matchedEntry)
      }
      return
    }

    if (event.key === "Tab") {
      focusTrigger()
      setOpen(false)
    }
  }

  let triggerElement: ReactNode

  if (trigger === undefined) {
    triggerElement = (
      <Button
        id={resolvedTriggerId}
        variant="outline"
        size="sm"
        disabled={disabled}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-label={triggerAriaLabel}
        onClick={handleTriggerClick}
        onKeyDown={handleTriggerKeyDown}
        className={
          open ? "border-primary! bg-surface-container-low!" : ""
        }
        icon={
          <span
            className={[
              "material-symbols-outlined transition-transform duration-150",
              open ? "rotate-180" : "",
            ]
              .filter(Boolean)
              .join(" ")}
            style={{ fontSize: "18px" }}
          >
            expand_more
          </span>
        }
        iconPosition="end"
      >
        {triggerLabel}
      </Button>
    )
  } else if (customButtonTrigger) {
    const existingProps = customButtonTrigger.props
    const mergedDisabled = Boolean(disabled || existingProps.disabled)

    triggerElement = (
      <Button
        {...existingProps}
        id={resolvedTriggerId}
        disabled={mergedDisabled}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-label={existingProps["aria-label"] ?? triggerAriaLabel}
        className={[existingProps.className, open ? "ring-2 ring-primary/20" : ""]
          .filter(Boolean)
          .join(" ")}
        onClick={(event) => {
          existingProps.onClick?.(event)
          if (!event.defaultPrevented && !mergedDisabled) {
            handleTriggerClick(event)
          }
        }}
        onKeyDown={(event) => {
          existingProps.onKeyDown?.(event)
          if (!event.defaultPrevented && !mergedDisabled) {
            handleTriggerKeyDown(event)
          }
        }}
      />
    )
  } else if (nativeButtonTrigger) {
    const existingProps = nativeButtonTrigger.props
    const mergedDisabled = Boolean(disabled || existingProps.disabled)

    triggerElement = (
      <button
        {...existingProps}
        type={existingProps.type ?? "button"}
        id={resolvedTriggerId}
        disabled={mergedDisabled}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-label={existingProps["aria-label"] ?? triggerAriaLabel}
        className={[existingProps.className, open ? "ring-2 ring-primary/20" : ""]
          .filter(Boolean)
          .join(" ")}
        onClick={(event) => {
          existingProps.onClick?.(event)
          if (!event.defaultPrevented && !mergedDisabled) {
            handleTriggerClick(event)
          }
        }}
        onKeyDown={(event) => {
          existingProps.onKeyDown?.(event)
          if (!event.defaultPrevented && !mergedDisabled) {
            handleTriggerKeyDown(event)
          }
        }}
      />
    )
  } else {
    triggerElement = (
      <button
        id={resolvedTriggerId}
        type="button"
        disabled={disabled}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-label={triggerAriaLabel ?? triggerLabel}
        onClick={handleTriggerClick}
        onKeyDown={handleTriggerKeyDown}
        className={[
          "inline-flex items-center justify-center rounded-control p-2 text-on-surface-variant transition-colors",
          "hover:bg-surface-container-low hover:text-on-surface",
          "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
          "disabled:pointer-events-none disabled:opacity-50",
          open ? "bg-surface-container-low text-on-surface" : "",
        ]
          .filter(Boolean)
          .join(" ")}
      >
        {trigger}
      </button>
    )
  }

  const resolvedPortalTarget =
    portalTarget ?? (typeof document !== "undefined" ? document.body : null)

  return (
    <div
      ref={setTriggerContainerNode}
      data-row-click-ignore="true"
      className={["relative inline-flex", className].filter(Boolean).join(" ")}
    >
      {triggerElement}

      {resolvedPortalTarget &&
        createPortal(
          <AnimatePresence>
            {open && (
              <m.div
                key={menuId}
                ref={menuRef}
                id={menuId}
                role="menu"
                tabIndex={-1}
                aria-label={menuAriaLabel}
                aria-labelledby={!menuAriaLabel ? resolvedTriggerId : undefined}
                onKeyDown={handleMenuKeyDown}
                initial={{ opacity: 0, scale: 0.96, y: -4 }}
                animate={{ opacity: 1, scale: 1, y: 0 }}
                exit={{ opacity: 0, scale: 0.96, y: -4 }}
                transition={TRANSITION_FAST}
                style={{ top: 0, left: 0, visibility: "hidden" }}
                className={[
                  "fixed z-[60] max-h-[calc(100dvh-1rem)] min-w-52 overflow-y-auto rounded-card border border-outline-variant/80 bg-surface p-1.5 text-on-surface shadow-[var(--shadow-popover)] focus:outline-none",
                  menuClassName,
                ]
                  .filter(Boolean)
                  .join(" ")}
              >
                {items.map((entry) => {
                  if (entry.type === "divider") {
                    return <Divider key={entry.id} className="my-1" />
                  }

                  if (entry.type === "label") {
                    return (
                      <div
                        key={entry.id}
                        role="presentation"
                        className="px-3 py-1.5 text-xs font-semibold uppercase tracking-wider text-on-surface-variant"
                      >
                        {entry.label}
                      </div>
                    )
                  }

                  const isDanger = entry.variant === "danger"

                  return (
                    <button
                      key={entry.id}
                      type="button"
                      role="menuitem"
                      tabIndex={-1}
                      data-menu-item-id={entry.id}
                      disabled={entry.disabled}
                      aria-disabled={entry.disabled || undefined}
                      onClick={() => handleItemSelect(entry)}
                      className={[
                        "flex w-full items-center justify-between gap-3 rounded-control px-3 py-2 text-left text-sm transition-colors",
                        "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset",
                        "disabled:pointer-events-none disabled:opacity-45",
                        isDanger
                          ? "text-error hover:bg-error/10 focus-visible:bg-error/10 focus-visible:ring-error"
                          : "text-on-surface hover:bg-surface-container-low focus-visible:bg-surface-container-low focus-visible:ring-primary",
                      ].join(" ")}
                    >
                      <span className="flex min-w-0 items-center gap-2.5">
                        {entry.icon && (
                          <span
                            aria-hidden="true"
                            className={[
                              "inline-flex shrink-0 items-center",
                              isDanger
                                ? "text-error"
                                : "text-on-surface-variant",
                            ].join(" ")}
                          >
                            {entry.icon}
                          </span>
                        )}
                        <span className="truncate font-medium">{entry.label}</span>
                      </span>

                      {entry.shortcut && (
                        <span
                          aria-hidden="true"
                          className="shrink-0 text-xs font-medium text-on-surface-variant"
                        >
                          {entry.shortcut}
                        </span>
                      )}
                    </button>
                  )
                })}
              </m.div>
            )}
          </AnimatePresence>,
          resolvedPortalTarget
        )}
    </div>
  )
}

export default DropdownMenu

import { useId, useRef, useState } from "react"
import type { KeyboardEvent, ReactNode } from "react"
import { m } from "motion/react"
import { TRANSITION_FAST, TRANSITION_SPRING_SNAPPY } from "../../lib/motion"

export type TabsVariant = "underline" | "pills" | "contained"

export type TabsOrientation = "horizontal" | "vertical"

export interface TabItem {
  id: string
  label: string
  content?: ReactNode
  icon?: ReactNode
  badge?: ReactNode
  disabled?: boolean
}

export interface TabsProps {
  tabs: readonly TabItem[]
  value?: string
  defaultValue?: string
  onChange?: (value: string) => void
  variant?: TabsVariant
  orientation?: TabsOrientation
  fullWidth?: boolean
  ariaLabel?: string
  className?: string
  tabListClassName?: string
  panelClassName?: string
}

function resolveValidTabId(
  tabs: readonly TabItem[],
  candidate?: string
): string | undefined {
  if (candidate !== undefined) {
    const matched = tabs.find((tab) => tab.id === candidate && !tab.disabled)
    if (matched) {
      return matched.id
    }
  }

  return tabs.find((tab) => !tab.disabled)?.id
}

function Tabs({
  tabs,
  value,
  defaultValue,
  onChange,
  variant = "underline",
  orientation = "horizontal",
  fullWidth = false,
  ariaLabel = "Tabs",
  className = "",
  tabListClassName = "",
  panelClassName = "",
}: TabsProps) {
  const baseId = useId()
  const tabListRef = useRef<HTMLDivElement>(null)

  const isControlled = value !== undefined
  const [internalValue, setInternalValue] = useState<string | undefined>(() =>
    resolveValidTabId(tabs, defaultValue)
  )

  const activeTabId = isControlled
    ? resolveValidTabId(tabs, value)
    : resolveValidTabId(tabs, internalValue)

  const activeIndex =
    activeTabId !== undefined
      ? tabs.findIndex((tab) => tab.id === activeTabId && !tab.disabled)
      : -1
  const activeTab = activeIndex !== -1 ? tabs[activeIndex] : undefined

  const isVertical = orientation === "vertical"

  const selectTab = (tabId: string) => {
    const targetTab = tabs.find((tab) => tab.id === tabId && !tab.disabled)
    if (!targetTab) {
      return
    }

    if (!isControlled) {
      setInternalValue(targetTab.id)
    }

    if (targetTab.id !== activeTabId) {
      onChange?.(targetTab.id)
    }
  }

  const handleTabKeyDown = (
    event: KeyboardEvent<HTMLButtonElement>,
    currentIndex: number
  ) => {
    const enabledIndices = tabs.reduce<number[]>((indices, tab, index) => {
      if (!tab.disabled) {
        indices.push(index)
      }
      return indices
    }, [])

    if (enabledIndices.length === 0) {
      return
    }

    const currentEnabledPosition = enabledIndices.indexOf(currentIndex)
    let nextTabIndex: number | undefined

    if (
      (!isVertical && event.key === "ArrowRight") ||
      (isVertical && event.key === "ArrowDown")
    ) {
      const nextPosition =
        currentEnabledPosition === -1
          ? 0
          : (currentEnabledPosition + 1) % enabledIndices.length
      nextTabIndex = enabledIndices[nextPosition]
    } else if (
      (!isVertical && event.key === "ArrowLeft") ||
      (isVertical && event.key === "ArrowUp")
    ) {
      const prevPosition =
        currentEnabledPosition <= 0
          ? enabledIndices.length - 1
          : currentEnabledPosition - 1
      nextTabIndex = enabledIndices[prevPosition]
    } else if (event.key === "Home") {
      nextTabIndex = enabledIndices[0]
    } else if (event.key === "End") {
      nextTabIndex = enabledIndices[enabledIndices.length - 1]
    }

    if (nextTabIndex === undefined) {
      return
    }

    event.preventDefault()
    selectTab(tabs[nextTabIndex].id)
    tabListRef.current
      ?.querySelector<HTMLButtonElement>(`button[data-tab-index="${nextTabIndex}"]`)
      ?.focus()
  }

  const getTabListClasses = (): string => {
    if (variant === "underline") {
      return isVertical
        ? "flex flex-col gap-1 border-b border-outline-variant pb-2 sm:border-b-0 sm:border-r sm:pb-0"
        : "flex items-center gap-1 overflow-x-auto border-b border-outline-variant"
    }

    if (variant === "pills") {
      return isVertical
        ? "flex flex-col gap-1.5"
        : "flex items-center gap-1.5 overflow-x-auto"
    }

    return isVertical
      ? "flex flex-col gap-1 rounded-card bg-surface-container-low p-1"
      : "flex items-center gap-1 overflow-x-auto rounded-card bg-surface-container-low p-1"
  }

  const getTabButtonClasses = (isActive: boolean): string => {
    const shared = [
      "relative inline-flex items-center gap-2 whitespace-nowrap text-sm transition-colors",
      "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-primary",
      "disabled:pointer-events-none disabled:opacity-45",
      isVertical
        ? "w-full justify-between text-left"
        : fullWidth
          ? "flex-1 justify-center"
          : "shrink-0",
    ]

    if (variant === "underline") {
      if (isVertical) {
        return [
          ...shared,
          "rounded-l-control px-3.5 py-2.5",
          isActive
            ? "sm:-mr-px bg-primary-soft/50 font-semibold text-primary"
            : "font-medium text-on-surface-variant hover:bg-surface-container-low/60 hover:text-on-surface",
        ].join(" ")
      }

      return [
        ...shared,
        "px-3.5 py-2.5",
        isActive
          ? "font-semibold text-primary"
          : "font-medium text-on-surface-variant hover:text-on-surface",
      ].join(" ")
    }

    if (variant === "pills") {
      return [
        ...shared,
        "rounded-full px-3.5 py-2",
        isActive
          ? "font-semibold text-primary"
          : "font-medium text-on-surface-variant hover:bg-surface-container-low hover:text-on-surface",
      ].join(" ")
    }

    return [
      ...shared,
      "rounded-control px-3.5 py-2",
      isActive
        ? "font-semibold text-on-surface"
        : "font-medium text-on-surface-variant hover:text-on-surface",
    ].join(" ")
  }

  const getBadgeClasses = (isActive: boolean): string => {
    const base =
      "inline-flex min-w-5 items-center justify-center rounded-full px-1.5 py-0.5 text-xs font-medium leading-none tabular-nums"

    if (isActive && variant === "pills") {
      return `${base} bg-primary/15 text-primary`
    }

    if (isActive && variant === "underline") {
      return `${base} bg-primary/10 text-primary`
    }

    if (!isActive && variant === "contained") {
      return `${base} bg-surface text-on-surface-variant`
    }

    return `${base} bg-surface-container-low text-on-surface-variant`
  }

  const activeTabDomId =
    activeIndex !== -1 ? `${baseId}-tab-${activeIndex}` : undefined
  const activePanelDomId =
    activeIndex !== -1 ? `${baseId}-panel-${activeIndex}` : undefined

  return (
    <div
      className={[
        "flex w-full min-w-0",
        isVertical
          ? "flex-col gap-5 sm:flex-row sm:items-start"
          : "flex-col",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      <div
        ref={tabListRef}
        role="tablist"
        aria-orientation={orientation}
        aria-label={ariaLabel}
        className={[
          getTabListClasses(),
          isVertical
            ? fullWidth
              ? "w-full"
              : "w-full sm:w-56 sm:shrink-0"
            : "w-full",
          tabListClassName,
        ]
          .filter(Boolean)
          .join(" ")}
      >
        {tabs.map((tab, index) => {
          const isActive = index === activeIndex
          const tabDomId = `${baseId}-tab-${index}`
          const panelDomId = `${baseId}-panel-${index}`
          const hasPrimitiveBadge =
            typeof tab.badge === "string" || typeof tab.badge === "number"

          return (
              <button
                key={`${tab.id}-${index}`}
                id={tabDomId}
                type="button"
                role="tab"
                data-tab-index={index}
                aria-selected={isActive}
                aria-controls={tab.content !== undefined ? panelDomId : undefined}
                tabIndex={isActive ? 0 : -1}
                disabled={Boolean(tab.disabled)}
                onClick={() => selectTab(tab.id)}
                onKeyDown={(event) => handleTabKeyDown(event, index)}
                className={getTabButtonClasses(isActive)}
              >
                {isActive && variant === "underline" && (
                  <m.span
                    layoutId={`${baseId}-tab-indicator`}
                    transition={TRANSITION_SPRING_SNAPPY}
                    aria-hidden="true"
                    className={
                      isVertical
                        ? "absolute inset-y-1 right-0 w-0.5 rounded-full bg-primary"
                        : "absolute inset-x-0 -bottom-px h-0.5 rounded-full bg-primary"
                    }
                  />
                )}

                {isActive && variant === "pills" && (
                  <m.span
                    layoutId={`${baseId}-tab-indicator`}
                    transition={TRANSITION_SPRING_SNAPPY}
                    aria-hidden="true"
                    className="absolute inset-0 rounded-full bg-primary-soft"
                  />
                )}

                {isActive && variant === "contained" && (
                  <m.span
                    layoutId={`${baseId}-tab-indicator`}
                    transition={TRANSITION_SPRING_SNAPPY}
                    aria-hidden="true"
                    className="absolute inset-0 rounded-control bg-surface shadow-[var(--shadow-card)]"
                  />
                )}

                <span className="relative z-10 inline-flex min-w-0 items-center gap-2">
                  {tab.icon && (
                    <span
                      aria-hidden="true"
                      className="inline-flex shrink-0 items-center"
                    >
                      {tab.icon}
                    </span>
                  )}
                  <span className="truncate">{tab.label}</span>
                </span>

                {tab.badge !== undefined &&
                  tab.badge !== null &&
                  (hasPrimitiveBadge ? (
                    <span className={`relative z-10 ${getBadgeClasses(isActive)}`}>
                      {tab.badge}
                    </span>
                  ) : (
                    <span className="relative z-10 inline-flex shrink-0 items-center">
                      {tab.badge}
                    </span>
                  ))}
              </button>
          )
        })}
      </div>

      {activeTab && activeTab.content !== undefined && activePanelDomId && activeTabDomId && (
        <m.div
          key={activePanelDomId}
          initial={{ opacity: 0, y: 4 }}
          animate={{ opacity: 1, y: 0 }}
          transition={TRANSITION_FAST}
          role="tabpanel"
          id={activePanelDomId}
          aria-labelledby={activeTabDomId}
          tabIndex={0}
          className={[
            "min-w-0 flex-1 rounded-card focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
            isVertical ? "" : "mt-4",
            panelClassName,
          ]
            .filter(Boolean)
            .join(" ")}
        >
          {activeTab.content}
        </m.div>
      )}
    </div>
  )
}

export default Tabs


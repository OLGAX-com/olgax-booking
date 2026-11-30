import { useId } from "react"

export type PaginationItem =
  | { type: "page"; page: number }
  | { type: "ellipsis"; id: "start-ellipsis" | "end-ellipsis" }

export interface PaginationProps {
  currentPage: number
  totalPages?: number
  totalCount?: number
  pageSize: number
  onPageChange: (page: number) => void
  onPageSizeChange?: (pageSize: number) => void
  pageSizeOptions?: readonly number[]
  showPageSizeSelector?: boolean
  showResultsSummary?: boolean
  showFirstLast?: boolean
  siblingCount?: number
  compact?: boolean
  disabled?: boolean
  ariaLabel?: string
  itemLabel?: string
  className?: string
}

const defaultPageSizeOptions = [10, 25, 50, 100]

function createPageRange(start: number, end: number): PaginationItem[] {
  const result: PaginationItem[] = []
  for (let page = start; page <= end; page += 1) {
    result.push({ type: "page", page })
  }
  return result
}

function buildPaginationItems(
  currentPage: number,
  totalPages: number,
  siblingCount: number
): PaginationItem[] {
  if (totalPages <= 0) {
    return []
  }

  const safeSiblings = Math.max(0, Math.floor(siblingCount))
  const totalSlotBudget = 2 * safeSiblings + 5

  if (totalPages <= totalSlotBudget) {
    return createPageRange(1, totalPages)
  }

  const leftSiblingIndex = Math.max(currentPage - safeSiblings, 1)
  const rightSiblingIndex = Math.min(currentPage + safeSiblings, totalPages)

  const showLeftEllipsis = leftSiblingIndex > 3
  const showRightEllipsis = rightSiblingIndex < totalPages - 2

  if (!showLeftEllipsis && showRightEllipsis) {
    const leftEnd = 3 + 2 * safeSiblings
    return [
      ...createPageRange(1, leftEnd),
      { type: "ellipsis", id: "end-ellipsis" },
      { type: "page", page: totalPages },
    ]
  }

  if (showLeftEllipsis && !showRightEllipsis) {
    const rightStart = totalPages - (3 + 2 * safeSiblings) + 1
    return [
      { type: "page", page: 1 },
      { type: "ellipsis", id: "start-ellipsis" },
      ...createPageRange(rightStart, totalPages),
    ]
  }

  return [
    { type: "page", page: 1 },
    { type: "ellipsis", id: "start-ellipsis" },
    ...createPageRange(leftSiblingIndex, rightSiblingIndex),
    { type: "ellipsis", id: "end-ellipsis" },
    { type: "page", page: totalPages },
  ]
}

const baseNavButtonClasses =
  "inline-flex items-center justify-center rounded-control border text-sm transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2 disabled:pointer-events-none disabled:opacity-45"

const defaultButtonClasses =
  "border-outline-variant bg-surface text-on-surface hover:bg-surface-container-low"

const activePageButtonClasses =
  "border-primary bg-primary font-semibold text-white hover:bg-primary-container"

function Pagination({
  currentPage,
  totalPages,
  totalCount,
  pageSize,
  onPageChange,
  onPageSizeChange,
  pageSizeOptions = defaultPageSizeOptions,
  showPageSizeSelector = false,
  showResultsSummary = false,
  showFirstLast = true,
  siblingCount = 1,
  compact = false,
  disabled = false,
  ariaLabel = "Pagination",
  itemLabel = "results",
  className = "",
}: PaginationProps) {
  const pageSizeSelectId = useId()

  const safePageSize = Math.max(1, Math.floor(pageSize))

  let resolvedTotalPages = 0
  if (totalPages !== undefined) {
    resolvedTotalPages = Math.max(0, Math.floor(totalPages))
  } else if (totalCount !== undefined) {
    resolvedTotalPages =
      totalCount > 0 ? Math.ceil(totalCount / safePageSize) : 0
  }

  const safeCurrentPage =
    resolvedTotalPages === 0
      ? 0
      : Math.min(Math.max(1, Math.floor(currentPage)), resolvedTotalPages)

  const paginationItems = compact
    ? []
    : buildPaginationItems(safeCurrentPage, resolvedTotalPages, siblingCount)

  const resolvedPageSizeOptions = Array.from(
    new Set([
      ...pageSizeOptions
        .map((option) => Math.floor(option))
        .filter((option) => option > 0),
      safePageSize,
    ])
  ).sort((a, b) => a - b)

  const isFirstOrEmpty = disabled || safeCurrentPage <= 1
  const isLastOrEmpty =
    disabled || resolvedTotalPages === 0 || safeCurrentPage >= resolvedTotalPages

  const goToPage = (targetPage: number) => {
    if (disabled || resolvedTotalPages <= 0) {
      return
    }

    const clampedPage = Math.min(
      Math.max(1, Math.floor(targetPage)),
      resolvedTotalPages
    )

    if (clampedPage !== safeCurrentPage) {
      onPageChange(clampedPage)
    }
  }

  const renderSummaryText = (): string => {
    if (totalCount !== undefined) {
      if (totalCount <= 0 || resolvedTotalPages === 0) {
        return `Showing 0 ${itemLabel}`
      }

      const startItem = (safeCurrentPage - 1) * safePageSize + 1
      const endItem = Math.min(safeCurrentPage * safePageSize, totalCount)
      return `Showing ${startItem}–${endItem} of ${totalCount} ${itemLabel}`
    }

    if (resolvedTotalPages === 0) {
      return "No pages"
    }

    return `Page ${safeCurrentPage} of ${resolvedTotalPages}`
  }

  const hasPageSizeControl = Boolean(showPageSizeSelector && onPageSizeChange)
  const hasMetaSection = showResultsSummary || hasPageSizeControl
  const controlSizeClass = compact ? "h-8 min-w-8 px-2" : "size-9"

  return (
    <nav
      aria-label={ariaLabel}
      className={[
        "flex w-full min-w-0 flex-col gap-3 sm:flex-row sm:items-center",
        hasMetaSection ? "sm:justify-between" : "sm:justify-end",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
    >
      {hasMetaSection && (
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2 text-sm text-on-surface-variant">
          {showResultsSummary && (
            <p className="tabular-nums">{renderSummaryText()}</p>
          )}

          {hasPageSizeControl && (
            <div className="flex items-center gap-2">
              <label
                htmlFor={pageSizeSelectId}
                className="whitespace-nowrap text-xs font-medium text-on-surface-variant"
              >
                Rows per page
              </label>

              <div className="relative">
                <select
                  id={pageSizeSelectId}
                  value={safePageSize}
                  disabled={disabled}
                  onChange={(event) => {
                    const nextSize = Number(event.target.value)
                    if (Number.isFinite(nextSize) && nextSize > 0) {
                      onPageSizeChange?.(nextSize)
                    }
                  }}
                  className="h-9 appearance-none rounded-control border border-outline-variant bg-surface pl-3 pr-8 text-sm text-on-surface transition-colors focus:border-primary focus:outline-none focus:ring-2 focus:ring-primary/15 disabled:cursor-not-allowed disabled:bg-surface-container-low disabled:opacity-50"
                >
                  {resolvedPageSizeOptions.map((option) => (
                    <option key={option} value={option}>
                      {option}
                    </option>
                  ))}
                </select>

                <span
                  aria-hidden="true"
                  className="pointer-events-none absolute inset-y-0 right-2 flex items-center text-on-surface-variant"
                >
                  <span
                    className="material-symbols-outlined"
                    style={{ fontSize: "18px" }}
                  >
                    expand_more
                  </span>
                </span>
              </div>
            </div>
          )}
        </div>
      )}

      <div className="flex flex-wrap items-center gap-1.5">
        {!compact && showFirstLast && (
          <button
            type="button"
            disabled={isFirstOrEmpty}
            onClick={() => goToPage(1)}
            aria-label="First page"
            className={[
              baseNavButtonClasses,
              defaultButtonClasses,
              controlSizeClass,
            ].join(" ")}
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
              aria-hidden="true"
            >
              first_page
            </span>
          </button>
        )}

        <button
          type="button"
          disabled={isFirstOrEmpty}
          onClick={() => goToPage(safeCurrentPage - 1)}
          aria-label="Previous page"
          className={[
            baseNavButtonClasses,
            defaultButtonClasses,
            controlSizeClass,
          ].join(" ")}
        >
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "18px" }}
            aria-hidden="true"
          >
            chevron_left
          </span>
        </button>

        {!compact &&
          paginationItems.map((item) => {
            if (item.type === "ellipsis") {
              return (
                <span
                  key={item.id}
                  aria-hidden="true"
                  className="hidden size-9 items-center justify-center text-sm text-on-surface-variant select-none sm:inline-flex"
                >
                  …
                </span>
              )
            }

            const isCurrent = item.page === safeCurrentPage

            return (
              <button
                key={item.page}
                type="button"
                disabled={disabled}
                onClick={() => goToPage(item.page)}
                aria-label={`Page ${item.page}`}
                aria-current={isCurrent ? "page" : undefined}
                className={[
                  "hidden sm:inline-flex",
                  baseNavButtonClasses,
                  "h-9 min-w-9 px-2.5 tabular-nums",
                  isCurrent ? activePageButtonClasses : defaultButtonClasses,
                ].join(" ")}
              >
                {item.page}
              </button>
            )
          })}

        <span
          className={[
            "px-2 text-xs font-medium text-on-surface-variant tabular-nums",
            compact ? "inline-flex items-center" : "inline-flex items-center sm:hidden",
          ].join(" ")}
        >
          {resolvedTotalPages === 0
            ? "No pages"
            : `Page ${safeCurrentPage} of ${resolvedTotalPages}`}
        </span>

        <button
          type="button"
          disabled={isLastOrEmpty}
          onClick={() => goToPage(safeCurrentPage + 1)}
          aria-label="Next page"
          className={[
            baseNavButtonClasses,
            defaultButtonClasses,
            controlSizeClass,
          ].join(" ")}
        >
          <span
            className="material-symbols-outlined"
            style={{ fontSize: "18px" }}
            aria-hidden="true"
          >
            chevron_right
          </span>
        </button>

        {!compact && showFirstLast && (
          <button
            type="button"
            disabled={isLastOrEmpty}
            onClick={() => goToPage(resolvedTotalPages)}
            aria-label="Last page"
            className={[
              baseNavButtonClasses,
              defaultButtonClasses,
              controlSizeClass,
            ].join(" ")}
          >
            <span
              className="material-symbols-outlined"
              style={{ fontSize: "18px" }}
              aria-hidden="true"
            >
              last_page
            </span>
          </button>
        )}
      </div>
    </nav>
  )
}

export default Pagination


import {
  isValidElement,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from "react"
import type { KeyboardEvent, MouseEvent, ReactNode } from "react"
import Checkbox from "./Checkbox"

export type DataTableAlignment = "left" | "center" | "right"

export type DataTableSortDirection = "asc" | "desc"

export interface DataTableSortState {
  columnId: string
  direction: DataTableSortDirection
}

export interface DataTableColumn<T> {
  id: string
  header: ReactNode
  headerLabel?: string
  accessorKey?: keyof T
  accessorFn?: (row: T) => unknown
  cell?: (row: T, rowIndex: number) => ReactNode
  width?: string
  minWidth?: string
  align?: DataTableAlignment
  sortable?: boolean
  sortFn?: (a: T, b: T) => number
  headerClassName?: string
  cellClassName?: string
}

export interface DataTableProps<T> {
  columns: readonly DataTableColumn<T>[]
  data: readonly T[]
  getRowKey: (row: T, rowIndex: number) => string
  caption?: string
  ariaLabel?: string
  loading?: boolean
  loadingRows?: number
  emptyTitle?: string
  emptyDescription?: string
  emptyIcon?: ReactNode
  emptyAction?: ReactNode
  emptyState?: ReactNode
  sortState?: DataTableSortState | null
  defaultSortState?: DataTableSortState | null
  onSortChange?: (sortState: DataTableSortState | null) => void
  manualSorting?: boolean
  selectable?: boolean
  selectedRowKeys?: readonly string[]
  defaultSelectedRowKeys?: readonly string[]
  onSelectionChange?: (selectedKeys: string[], selectedRows: T[]) => void
  getRowSelectionLabel?: (row: T, rowIndex: number) => string
  onRowClick?: (row: T, rowIndex: number) => void
  className?: string
}

const alignmentClasses: Record<DataTableAlignment, string> = {
  left: "text-left",
  center: "text-center",
  right: "text-right",
}

const headerFlexAlignmentClasses: Record<DataTableAlignment, string> = {
  left: "justify-start",
  center: "justify-center",
  right: "justify-end",
}

const skeletonAlignmentClasses: Record<DataTableAlignment, string> = {
  left: "mr-auto",
  center: "mx-auto",
  right: "ml-auto",
}

const skeletonWidths = ["w-3/4", "w-2/3", "w-4/5", "w-1/2", "w-5/6"]

function getColumnValue<T>(row: T, column: DataTableColumn<T>): unknown {
  if (column.accessorFn) {
    return column.accessorFn(row)
  }

  if (column.accessorKey !== undefined) {
    return row[column.accessorKey]
  }

  return undefined
}

function formatCellValue(value: unknown): ReactNode {
  if (value === null || value === undefined || value === "") {
    return <span className="text-on-surface-variant">—</span>
  }

  if (isValidElement(value)) {
    return value
  }

  if (typeof value === "string" || typeof value === "number") {
    return value
  }

  if (typeof value === "boolean") {
    return value ? "Yes" : "No"
  }

  if (value instanceof Date) {
    return value.toLocaleDateString()
  }

  return String(value)
}

function compareValues(a: unknown, b: unknown): number {
  const aEmpty = a === null || a === undefined || a === ""
  const bEmpty = b === null || b === undefined || b === ""

  if (aEmpty && bEmpty) {
    return 0
  }

  if (aEmpty) {
    return 1
  }

  if (bEmpty) {
    return -1
  }

  if (a instanceof Date && b instanceof Date) {
    return a.getTime() - b.getTime()
  }

  if (typeof a === "number" && typeof b === "number") {
    const aNaN = Number.isNaN(a)
    const bNaN = Number.isNaN(b)

    if (aNaN && bNaN) {
      return 0
    }

    if (aNaN) {
      return 1
    }

    if (bNaN) {
      return -1
    }

    return a - b
  }

  if (typeof a === "boolean" && typeof b === "boolean") {
    return Number(a) - Number(b)
  }

  return String(a).localeCompare(String(b), undefined, {
    numeric: true,
    sensitivity: "base",
  })
}

function isInteractiveTarget(
  target: EventTarget | null,
  currentTarget: EventTarget | null
): boolean {
  if (!(target instanceof Element)) {
    return false
  }

  const interactiveAncestor = target.closest(
    'button, a[href], input, select, textarea, label, [role="button"], [role="checkbox"], [role="link"], [data-row-click-ignore="true"]'
  )

  if (!interactiveAncestor) {
    return false
  }

  return interactiveAncestor !== currentTarget
}

function getHeaderAccessibleName<T>(column: DataTableColumn<T>): string {
  if (column.headerLabel) {
    return column.headerLabel
  }

  if (typeof column.header === "string") {
    return column.header
  }

  return column.id
}

function DataTable<T>({
  columns,
  data,
  getRowKey,
  caption,
  ariaLabel,
  loading = false,
  loadingRows = 5,
  emptyTitle = "No records found",
  emptyDescription = "There are no items to display right now.",
  emptyIcon,
  emptyAction,
  emptyState,
  sortState,
  defaultSortState = null,
  onSortChange,
  manualSorting = false,
  selectable = false,
  selectedRowKeys,
  defaultSelectedRowKeys = [],
  onSelectionChange,
  getRowSelectionLabel,
  onRowClick,
  className = "",
}: DataTableProps<T>) {
  const tableId = useId()
  const selectAllWrapperRef = useRef<HTMLDivElement>(null)

  const [internalSortState, setInternalSortState] =
    useState<DataTableSortState | null>(defaultSortState)
  const [internalSelectedKeys, setInternalSelectedKeys] = useState<string[]>(
    () => [...defaultSelectedRowKeys]
  )

  const isSortControlled = sortState !== undefined
  const activeSortState = isSortControlled ? sortState : internalSortState

  const isSelectionControlled = selectedRowKeys !== undefined
  const activeSelectedKeys = isSelectionControlled
    ? selectedRowKeys
    : internalSelectedKeys

  const sortedData = useMemo(() => {
    if (manualSorting || !activeSortState) {
      return data
    }

    const targetColumn = columns.find(
      (column) => column.id === activeSortState.columnId
    )

    if (!targetColumn || !targetColumn.sortable) {
      return data
    }

    const directionMultiplier = activeSortState.direction === "asc" ? 1 : -1

    return [...data].sort((rowA, rowB) => {
      if (targetColumn.sortFn) {
        return targetColumn.sortFn(rowA, rowB) * directionMultiplier
      }

      const valueA = getColumnValue(rowA, targetColumn)
      const valueB = getColumnValue(rowB, targetColumn)

      const aEmpty = valueA === null || valueA === undefined || valueA === ""
      const bEmpty = valueB === null || valueB === undefined || valueB === ""

      if (aEmpty && bEmpty) {
        return 0
      }

      if (aEmpty) {
        return 1
      }

      if (bEmpty) {
        return -1
      }

      return compareValues(valueA, valueB) * directionMultiplier
    })
  }, [activeSortState, columns, data, manualSorting])

  const visibleRowKeys = useMemo(
    () => sortedData.map((row, rowIndex) => getRowKey(row, rowIndex)),
    [getRowKey, sortedData]
  )

  const selectedKeySet = useMemo(
    () => new Set(activeSelectedKeys),
    [activeSelectedKeys]
  )

  const selectedVisibleCount = useMemo(
    () => visibleRowKeys.filter((key) => selectedKeySet.has(key)).length,
    [selectedKeySet, visibleRowKeys]
  )

  const allSelected =
    visibleRowKeys.length > 0 && selectedVisibleCount === visibleRowKeys.length
  const isIndeterminate =
    selectedVisibleCount > 0 && selectedVisibleCount < visibleRowKeys.length

  useEffect(() => {
    const input = selectAllWrapperRef.current?.querySelector<HTMLInputElement>(
      'input[type="checkbox"]'
    )

    if (input) {
      input.indeterminate = isIndeterminate
    }
  }, [isIndeterminate])

  const isRowInteractive = Boolean(onRowClick)
  const totalColumnCount = Math.max(columns.length + (selectable ? 1 : 0), 1)
  const safeLoadingRows = Math.max(loadingRows, 1)

  const handleSortToggle = (columnId: string) => {
    let nextSort: DataTableSortState | null

    if (activeSortState?.columnId !== columnId) {
      nextSort = { columnId, direction: "asc" }
    } else if (activeSortState.direction === "asc") {
      nextSort = { columnId, direction: "desc" }
    } else {
      nextSort = null
    }

    if (!isSortControlled) {
      setInternalSortState(nextSort)
    }

    onSortChange?.(nextSort)
  }

  const updateSelection = (nextKeys: string[]) => {
    if (!isSelectionControlled) {
      setInternalSelectedKeys(nextKeys)
    }

    if (onSelectionChange) {
      const nextKeySet = new Set(nextKeys)
      const selectedRows = sortedData.filter((row, rowIndex) =>
        nextKeySet.has(getRowKey(row, rowIndex))
      )
      onSelectionChange(nextKeys, selectedRows)
    }
  }

  const handleSelectAllToggle = () => {
    const visibleKeySet = new Set(visibleRowKeys)

    if (allSelected) {
      const remainingKeys = activeSelectedKeys.filter(
        (key) => !visibleKeySet.has(key)
      )
      updateSelection(remainingKeys)
      return
    }

    const mergedKeys = [...activeSelectedKeys]
    const existingKeySet = new Set(mergedKeys)

    for (const key of visibleRowKeys) {
      if (!existingKeySet.has(key)) {
        mergedKeys.push(key)
      }
    }

    updateSelection(mergedKeys)
  }

  const handleRowSelectionToggle = (rowKey: string) => {
    if (selectedKeySet.has(rowKey)) {
      updateSelection(activeSelectedKeys.filter((key) => key !== rowKey))
      return
    }

    updateSelection([...activeSelectedKeys, rowKey])
  }

  const handleRowClick = (
    event: MouseEvent<HTMLTableRowElement>,
    row: T,
    rowIndex: number
  ) => {
    if (!onRowClick) {
      return
    }

    if (isInteractiveTarget(event.target, event.currentTarget)) {
      return
    }

    onRowClick(row, rowIndex)
  }

  const handleRowKeyDown = (
    event: KeyboardEvent<HTMLTableRowElement>,
    row: T,
    rowIndex: number
  ) => {
    if (!onRowClick) {
      return
    }

    if (isInteractiveTarget(event.target, event.currentTarget)) {
      return
    }

    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault()
      onRowClick(row, rowIndex)
    }
  }

  return (
    <div
      className={[
        "w-full min-w-0 overflow-hidden rounded-card border border-outline-variant bg-surface",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      aria-busy={loading}
    >
      {loading && (
        <p className="sr-only" aria-live="polite">
          Loading table data...
        </p>
      )}

      <div className="w-full overflow-x-auto">
        <table
          className="w-full border-collapse text-sm text-on-surface"
          aria-label={ariaLabel}
        >
          {caption && <caption className="sr-only">{caption}</caption>}

          <thead className="border-b border-outline-variant bg-surface-container-low/60">
            <tr>
              {selectable && (
                <th
                  scope="col"
                  className="w-12 px-4 py-3 text-center align-middle"
                >
                  <div
                    ref={selectAllWrapperRef}
                    className="inline-flex items-center justify-center"
                  >
                    <Checkbox
                      id={`${tableId}-select-all`}
                      fullWidth={false}
                      checked={allSelected}
                      disabled={loading || visibleRowKeys.length === 0}
                      onChange={handleSelectAllToggle}
                      aria-label={
                        allSelected ? "Deselect all rows" : "Select all rows"
                      }
                    />
                  </div>
                </th>
              )}

              {columns.map((column) => {
                const align = column.align ?? "left"
                const isSorted = activeSortState?.columnId === column.id
                const sortDirection = isSorted
                  ? activeSortState.direction
                  : undefined
                const accessibleName = getHeaderAccessibleName(column)

                let ariaSort: "ascending" | "descending" | "none" | undefined
                if (column.sortable) {
                  if (sortDirection === "asc") {
                    ariaSort = "ascending"
                  } else if (sortDirection === "desc") {
                    ariaSort = "descending"
                  } else {
                    ariaSort = "none"
                  }
                }

                const sortIconName =
                  sortDirection === "asc"
                    ? "arrow_upward"
                    : sortDirection === "desc"
                      ? "arrow_downward"
                      : "swap_vert"

                const nextSortHint =
                  sortDirection === "asc"
                    ? `Sort ${accessibleName} descending`
                    : sortDirection === "desc"
                      ? `Clear ${accessibleName} sort`
                      : `Sort ${accessibleName} ascending`

                return (
                  <th
                    key={column.id}
                    scope="col"
                    aria-sort={ariaSort}
                    style={{
                      width: column.width,
                      minWidth: column.minWidth,
                    }}
                    className={[
                      "whitespace-nowrap px-4 py-3 text-xs font-semibold uppercase tracking-wider",
                      isSorted ? "text-primary" : "text-on-surface",
                      alignmentClasses[align],
                      column.headerClassName,
                    ]
                      .filter(Boolean)
                      .join(" ")}
                  >
                    {column.sortable ? (
                      <button
                        type="button"
                        disabled={loading}
                        onClick={() => handleSortToggle(column.id)}
                        aria-label={nextSortHint}
                        className={[
                          "inline-flex w-full items-center gap-1.5 rounded-control py-0.5 text-xs font-semibold uppercase tracking-wider transition-colors",
                          "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2",
                          "disabled:cursor-not-allowed disabled:opacity-60",
                          isSorted
                            ? "text-primary"
                            : "text-on-surface hover:text-primary",
                          headerFlexAlignmentClasses[align],
                        ].join(" ")}
                      >
                        <span>{column.header}</span>
                        <span
                          className={[
                            "material-symbols-outlined shrink-0",
                            isSorted ? "text-primary" : "text-on-surface-variant",
                          ].join(" ")}
                          style={{ fontSize: "18px" }}
                          aria-hidden="true"
                        >
                          {sortIconName}
                        </span>
                      </button>
                    ) : (
                      column.header
                    )}
                  </th>
                )
              })}
            </tr>
          </thead>

          <tbody className="divide-y divide-outline-variant/60 bg-surface">
            {loading ? (
              Array.from({ length: safeLoadingRows }).map((_, rowIndex) => (
                <tr key={`skeleton-row-${rowIndex}`} aria-hidden="true">
                  {selectable && (
                    <td className="w-12 px-4 py-3.5 text-center align-middle">
                      <div className="mx-auto size-4 animate-pulse rounded bg-surface-container-low" />
                    </td>
                  )}

                  {columns.map((column, colIndex) => {
                    const align = column.align ?? "left"
                    const barWidthClass =
                      skeletonWidths[(rowIndex + colIndex) % skeletonWidths.length]

                    return (
                      <td
                        key={`${column.id}-skeleton-${rowIndex}`}
                        className={[
                          "px-4 py-3.5 align-middle",
                          alignmentClasses[align],
                          column.cellClassName,
                        ]
                          .filter(Boolean)
                          .join(" ")}
                      >
                        <div
                          className={[
                            "h-4 animate-pulse rounded-control bg-surface-container-low",
                            barWidthClass,
                            skeletonAlignmentClasses[align],
                          ].join(" ")}
                        />
                      </td>
                    )
                  })}
                </tr>
              ))
            ) : sortedData.length === 0 ? (
              <tr>
                <td colSpan={totalColumnCount} className="px-6 py-12 text-center">
                  {emptyState ?? (
                    <div className="mx-auto flex max-w-sm flex-col items-center gap-3">
                      <div className="flex size-11 items-center justify-center rounded-full bg-surface-container-low text-on-surface-variant">
                        {emptyIcon ?? (
                          <span
                            className="material-symbols-outlined"
                            style={{ fontSize: "24px" }}
                            aria-hidden="true"
                          >
                            inbox
                          </span>
                        )}
                      </div>

                      <div className="space-y-1">
                        <p className="text-sm font-semibold text-on-surface">
                          {emptyTitle}
                        </p>
                        <p className="text-sm text-on-surface-variant">
                          {emptyDescription}
                        </p>
                      </div>

                      {emptyAction && <div className="mt-1">{emptyAction}</div>}
                    </div>
                  )}
                </td>
              </tr>
            ) : (
              sortedData.map((row, rowIndex) => {
                const rowKey = getRowKey(row, rowIndex)
                const isSelected = selectable && selectedKeySet.has(rowKey)
                const rowSelectionLabel =
                  getRowSelectionLabel?.(row, rowIndex) ??
                  `Select row ${rowIndex + 1}`

                return (
                  <tr
                    key={rowKey}
                    data-selected={isSelected ? "true" : undefined}
                    tabIndex={isRowInteractive ? 0 : undefined}
                    onClick={
                      isRowInteractive
                        ? (event) => handleRowClick(event, row, rowIndex)
                        : undefined
                    }
                    onKeyDown={
                      isRowInteractive
                        ? (event) => handleRowKeyDown(event, row, rowIndex)
                        : undefined
                    }
                    className={[
                      "transition-colors",
                      isSelected ? "bg-primary/5" : "",
                      isRowInteractive
                        ? [
                            "cursor-pointer",
                            isSelected
                              ? "hover:bg-primary/10"
                              : "hover:bg-surface-container-low/60",
                            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-primary",
                          ].join(" ")
                        : "",
                    ]
                      .filter(Boolean)
                      .join(" ")}
                  >
                    {selectable && (
                      <td
                        className="w-12 px-4 py-3.5 text-center align-middle"
                        onClick={(event) => event.stopPropagation()}
                        onKeyDown={(event) => {
                          if (event.key === " " || event.key === "Enter") {
                            event.stopPropagation()
                          }
                        }}
                      >
                        <div className="inline-flex items-center justify-center">
                          <Checkbox
                            id={`${tableId}-row-${rowIndex}`}
                            fullWidth={false}
                            checked={isSelected}
                            onChange={() => handleRowSelectionToggle(rowKey)}
                            aria-label={rowSelectionLabel}
                          />
                        </div>
                      </td>
                    )}

                    {columns.map((column) => {
                      const align = column.align ?? "left"
                      const cellContent = column.cell
                        ? column.cell(row, rowIndex)
                        : formatCellValue(getColumnValue(row, column))

                      return (
                        <td
                          key={column.id}
                          className={[
                            "px-4 py-3.5 align-middle text-sm text-on-surface",
                            alignmentClasses[align],
                            column.cellClassName,
                          ]
                            .filter(Boolean)
                            .join(" ")}
                        >
                          {cellContent}
                        </td>
                      )
                    })}
                  </tr>
                )
              })
            )}
          </tbody>
        </table>
      </div>
    </div>
  )
}

export default DataTable

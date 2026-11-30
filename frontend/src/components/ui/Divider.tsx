
import type { HTMLAttributes } from "react"

type DividerOrientation = "horizontal" | "vertical"

interface DividerProps extends HTMLAttributes<HTMLDivElement> {
  orientation?: DividerOrientation
}

function Divider({
  orientation = "horizontal",
  className = "",
  ...props
}: DividerProps) {
  const isHorizontal = orientation === "horizontal"

  return (
    <div
      role="separator"
      aria-orientation={orientation}
      className={[
        "shrink-0 bg-outline-variant",
        isHorizontal ? "h-px w-full" : "h-full w-px",
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    />
  )
}

export default Divider

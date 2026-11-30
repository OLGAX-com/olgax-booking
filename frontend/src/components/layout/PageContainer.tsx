
import type { HTMLAttributes, ReactNode } from "react"

interface PageContainerProps extends HTMLAttributes<HTMLDivElement> {
  children: ReactNode
  maxWidth?: "full" | "7xl" | "6xl" | "5xl" | "4xl"
}

const maxWidthClasses: Record<
  NonNullable<PageContainerProps["maxWidth"]>,
  string
> = {
  full: "max-w-none",
  "7xl": "max-w-7xl",
  "6xl": "max-w-6xl",
  "5xl": "max-w-5xl",
  "4xl": "max-w-4xl",
}

function PageContainer({
  children,
  maxWidth = "7xl",
  className = "",
  ...props
}: PageContainerProps) {
  return (
    <div
      className={[
        "mx-auto w-full px-4 py-6 sm:px-6 lg:px-8",
        maxWidthClasses[maxWidth],
        className,
      ]
        .filter(Boolean)
        .join(" ")}
      {...props}
    >
      {children}
    </div>
  )
}

export default PageContainer

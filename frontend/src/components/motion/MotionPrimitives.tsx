import type { ReactNode } from "react"
import { AnimatePresence, m } from "motion/react"
import {
  MOTION_DURATION,
  MOTION_EASE,
  fadeUpVariants,
  staggerContainerVariants,
  staggerItemVariants,
  stepSlideVariants,
} from "../../lib/motion"

export interface PageTransitionProps {
  children: ReactNode
  className?: string
}

/**
 * Subtle route/page entrance wrapper. Uses transform + opacity only.
 */
export function PageTransition({
  children,
  className = "",
}: PageTransitionProps) {
  return (
    <m.div
      variants={fadeUpVariants}
      initial="hidden"
      animate="visible"
      exit="exit"
      className={className}
    >
      {children}
    </m.div>
  )
}

export interface FadeInProps {
  children: ReactNode
  delay?: number
  y?: number
  className?: string
}

/**
 * Lightweight entrance wrapper for individual cards, banners, or sections.
 */
export function FadeIn({
  children,
  delay = 0,
  y = 8,
  className = "",
}: FadeInProps) {
  return (
    <m.div
      initial={{ opacity: 0, y }}
      animate={{ opacity: 1, y: 0 }}
      transition={{
        duration: MOTION_DURATION.base,
        delay,
        ease: MOTION_EASE,
      }}
      className={className}
    >
      {children}
    </m.div>
  )
}

export interface StaggerListProps {
  children: ReactNode
  className?: string
}

/**
 * Coordinates a crisp staggered entrance for KPI grids, service cards, or staff cards.
 */
export function StaggerList({ children, className = "" }: StaggerListProps) {
  return (
    <m.div
      variants={staggerContainerVariants}
      initial="hidden"
      animate="visible"
      className={className}
    >
      {children}
    </m.div>
  )
}

export interface StaggerItemProps {
  children: ReactNode
  className?: string
}

export function StaggerItem({ children, className = "" }: StaggerItemProps) {
  return (
    <m.div variants={staggerItemVariants} className={className}>
      {children}
    </m.div>
  )
}

export interface AnimatedStepProps {
  stepKey: string | number
  direction?: 1 | -1
  children: ReactNode
  className?: string
}

/**
 * Directional transition container for multi-step flows (e.g., Public Booking wizard).
 */
export function AnimatedStep({
  stepKey,
  direction = 1,
  children,
  className = "",
}: AnimatedStepProps) {
  return (
    <AnimatePresence mode="wait" initial={false} custom={direction}>
      <m.div
        key={stepKey}
        custom={direction}
        variants={stepSlideVariants}
        initial="enter"
        animate="center"
        exit="exit"
        className={className}
      >
        {children}
      </m.div>
    </AnimatePresence>
  )
}

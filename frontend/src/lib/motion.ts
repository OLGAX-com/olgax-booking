import type { Transition, Variants } from "motion/react"

/**
 * Shared Olgax Book motion timing tokens (in seconds).
 * Kept intentionally crisp for business SaaS workflows.
 */
export const MOTION_DURATION = {
  fast: 0.15,
  base: 0.22,
  smooth: 0.3,
} as const

/**
 * Standard deceleration curve: fast start, smooth settle without bounce.
 */
export const MOTION_EASE = [0.22, 1, 0.36, 1] as const

export const TRANSITION_FAST: Transition = {
  duration: MOTION_DURATION.fast,
  ease: MOTION_EASE,
}

export const TRANSITION_BASE: Transition = {
  duration: MOTION_DURATION.base,
  ease: MOTION_EASE,
}

export const TRANSITION_SMOOTH: Transition = {
  duration: MOTION_DURATION.smooth,
  ease: MOTION_EASE,
}

/**
 * Snappy spring for shared-element layoutId transitions (active sidebar pill, tab underline).
 */
export const TRANSITION_SPRING_SNAPPY: Transition = {
  type: "spring",
  stiffness: 420,
  damping: 34,
  mass: 0.8,
}

export const fadeInVariants: Variants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: TRANSITION_BASE,
  },
  exit: {
    opacity: 0,
    transition: TRANSITION_FAST,
  },
}

export const fadeUpVariants: Variants = {
  hidden: { opacity: 0, y: 8 },
  visible: {
    opacity: 1,
    y: 0,
    transition: TRANSITION_SMOOTH,
  },
  exit: {
    opacity: 0,
    y: -4,
    transition: TRANSITION_FAST,
  },
}

export const scaleInVariants: Variants = {
  hidden: { opacity: 0, scale: 0.96, y: 6 },
  visible: {
    opacity: 1,
    scale: 1,
    y: 0,
    transition: TRANSITION_BASE,
  },
  exit: {
    opacity: 0,
    scale: 0.97,
    y: 4,
    transition: TRANSITION_FAST,
  },
}

export const staggerContainerVariants: Variants = {
  hidden: { opacity: 0 },
  visible: {
    opacity: 1,
    transition: {
      staggerChildren: 0.035,
      delayChildren: 0.02,
    },
  },
}

export const staggerItemVariants: Variants = {
  hidden: { opacity: 0, y: 8 },
  visible: {
    opacity: 1,
    y: 0,
    transition: TRANSITION_BASE,
  },
}

/**
 * Directional horizontal transition for multi-step wizards (custom = 1 forward, -1 backward).
 */
export const stepSlideVariants: Variants = {
  enter: (direction: number = 1) => ({
    opacity: 0,
    x: direction >= 0 ? 18 : -18,
  }),
  center: {
    opacity: 1,
    x: 0,
    transition: TRANSITION_BASE,
  },
  exit: (direction: number = 1) => ({
    opacity: 0,
    x: direction >= 0 ? -18 : 18,
    transition: TRANSITION_FAST,
  }),
}

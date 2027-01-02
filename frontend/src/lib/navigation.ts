/**
 * Validates that a redirect target (`?next=...` or router state) is a safe
 * same-origin relative path and not an auth entry page.
 */
export function sanitizeNextPath(raw: string | null | undefined): string | null {
  if (!raw) {
    return null
  }

  const candidate = raw.trim()
  if (
    !candidate.startsWith("/") ||
    candidate.startsWith("//") ||
    candidate === "/login" ||
    candidate.startsWith("/login?") ||
    candidate === "/register" ||
    candidate.startsWith("/register?")
  ) {
    return null
  }

  return candidate
}

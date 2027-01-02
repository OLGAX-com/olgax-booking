import { useEffect, useState, type FormEvent } from "react"
import { Link, useLocation, useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import { useAuth } from "../../contexts/authContextStore"
import { isApiError } from "../../lib/apiClient"
import { sanitizeNextPath } from "../../lib/navigation"
import { resendVerificationEmail, verifyEmail } from "./authApi"
import emailIcon from "./assets/mail.svg"
import AuthLayout from "./components/AuthLayout"

type VerificationPhase = "verifying" | "verified" | "error" | "pending"

interface VerificationLocationState {
  registeredEmail?: string
  justRegistered?: boolean
  nextPath?: string
}

interface ParsedVerificationParams {
  userId: string
  token: string
  hasTokenInUrl: boolean
}

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/
const RESEND_COOLDOWN_SECONDS = 60

function parseVerificationParams(): ParsedVerificationParams {
  if (typeof window === "undefined") {
    return { userId: "", token: "", hasTokenInUrl: false }
  }

  const rawHash = window.location.hash.startsWith("#")
    ? window.location.hash.slice(1)
    : window.location.hash
  const hashParams = new URLSearchParams(rawHash)
  const searchParams = new URLSearchParams(window.location.search)

  const hashUserId = hashParams.get("userId")?.trim() ?? ""
  const hashToken = hashParams.get("token")?.trim() ?? ""
  const searchUserId = searchParams.get("userId")?.trim() ?? ""
  const searchToken = searchParams.get("token")?.trim() ?? ""

  const userId = hashUserId || searchUserId
  const token = hashToken || searchToken
  const hasTokenInUrl = Boolean(
    hashUserId || hashToken || searchUserId || searchToken,
  )

  return { userId, token, hasTokenInUrl }
}

/**
 * (A03) Email Verification page handling pending inbox instructions, automatic
 * token confirmation from `#userId=...&token=...`, expired/invalid token recovery,
 * and rate-limited resend actions.
 */
function EmailVerificationPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const { isAuthenticated, user } = useAuth()

  const locationState = (location.state as VerificationLocationState | null) ?? null
  const [parsedParams] = useState<ParsedVerificationParams>(() =>
    parseVerificationParams(),
  )

  const hasVerificationPair = Boolean(parsedParams.userId && parsedParams.token)

  const [phase, setPhase] = useState<VerificationPhase>(() =>
    hasVerificationPair ? "verifying" : "pending",
  )
  const [alreadyVerified, setAlreadyVerified] = useState(false)
  const [statusMessage, setStatusMessage] = useState("")
  const [email, setEmail] = useState(
    () => locationState?.registeredEmail?.trim() || user?.email || "",
  )
  const [emailError, setEmailError] = useState<string | undefined>(undefined)
  const [resendMessage, setResendMessage] = useState<string | null>(null)
  const [resendError, setResendError] = useState<string | null>(null)
  const [isResending, setIsResending] = useState(false)
  const [cooldownSeconds, setCooldownSeconds] = useState(0)

  // Clear verification secrets from the address bar once captured in state.
  useEffect(() => {
    if (parsedParams.hasTokenInUrl && typeof window !== "undefined") {
      window.history.replaceState(null, "", window.location.pathname)
    }
  }, [parsedParams.hasTokenInUrl])

  // Auto-submit the verification token once on arrival from an email link.
  useEffect(() => {
    if (!hasVerificationPair) {
      return
    }

    let cancelled = false

    verifyEmail({
      userId: parsedParams.userId,
      token: parsedParams.token,
    })
      .then((response) => {
        if (cancelled) {
          return
        }
        setAlreadyVerified(response.alreadyVerified)
        setStatusMessage(response.message)
        setPhase("verified")
      })
      .catch((error: unknown) => {
        if (cancelled) {
          return
        }

        if (isApiError(error)) {
          if (error.status === 429) {
            setStatusMessage(
              error.detail ||
                "Too many verification attempts. Please wait a minute and try again.",
            )
          } else {
            const firstTokenError =
              error.validationErrors?.token?.[0] ||
              error.validationErrors?.userId?.[0]
            setStatusMessage(
              firstTokenError ||
                error.detail ||
                "This verification link is invalid or has expired.",
            )
          }
        } else {
          setStatusMessage(
            "Unable to verify your email right now. Please try again or request a new link.",
          )
        }
        setPhase("error")
      })

    return () => {
      cancelled = true
    }
  }, [hasVerificationPair, parsedParams.token, parsedParams.userId])

  useEffect(() => {
    if (cooldownSeconds <= 0) {
      return
    }

    const timer = window.setInterval(() => {
      setCooldownSeconds((current) => Math.max(0, current - 1))
    }, 1000)

    return () => window.clearInterval(timer)
  }, [cooldownSeconds])

  const handleResend = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setResendMessage(null)
    setResendError(null)

    const trimmedEmail = email.trim()
    if (!trimmedEmail) {
      setEmailError("Email address is required.")
      return
    }

    if (!EMAIL_PATTERN.test(trimmedEmail)) {
      setEmailError("Please provide a valid email address.")
      return
    }

    setEmailError(undefined)
    setIsResending(true)

    try {
      const response = await resendVerificationEmail({ email: trimmedEmail })
      setResendMessage(response.message)
      setCooldownSeconds(RESEND_COOLDOWN_SECONDS)
    } catch (error: unknown) {
      if (isApiError(error)) {
        if (error.status === 429) {
          setResendError(
            error.detail ||
              "Too many requests. Please wait a minute before requesting another link.",
          )
        } else if (
          error.status === 400 &&
          error.validationErrors?.email?.[0]
        ) {
          setEmailError(error.validationErrors.email[0])
        } else {
          setResendError(
            error.detail ||
              error.message ||
              "Could not resend the verification email. Please try again.",
          )
        }
      } else {
        setResendError(
          "Could not resend the verification email. Please try again.",
        )
      }
    } finally {
      setIsResending(false)
    }
  }

  const nextPath = sanitizeNextPath(locationState?.nextPath)
  const primaryActionLabel = isAuthenticated
    ? nextPath?.startsWith("/book/")
      ? "Continue to Booking"
      : nextPath === "/my-bookings"
        ? "Go to My Bookings"
        : "Go to Workspaces"
    : "Continue to Sign In"
  const primaryActionTarget = isAuthenticated
    ? (nextPath ?? "/workspaces")
    : nextPath
      ? `/login?next=${encodeURIComponent(nextPath)}`
      : "/login"

  return (
    <AuthLayout verification>
      {phase === "verifying" && (
        <div className="space-y-4 py-6 text-center">
          <h1 className="text-2xl font-bold tracking-tight text-on-surface">
            Verifying your email
          </h1>
          <LoadingState
            variant="spinner"
            centered
            size="lg"
            message="Please wait while we confirm your verification link..."
          />
        </div>
      )}

      {phase === "verified" && (
        <div className="space-y-5">
          <div className="flex flex-col items-center gap-3 text-center">
            <span
              className="flex size-14 items-center justify-center rounded-full bg-primary-soft text-primary ring-8 ring-primary-soft/40"
              aria-hidden="true"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "28px" }}
              >
                mark_email_read
              </span>
            </span>
            <h1 className="text-2xl font-bold tracking-tight text-on-surface">
              {alreadyVerified ? "Email already verified" : "Email verified"}
            </h1>
            <p className="text-sm leading-relaxed text-on-surface-variant">
              {statusMessage ||
                "Your email address has been confirmed and your account is ready to use."}
            </p>
          </div>

          <Alert
            variant="success"
            title={alreadyVerified ? "Already confirmed" : "Verification complete"}
            description="You can now sign in and manage your business workspaces with a verified email."
          />

          <Button
            type="button"
            variant="primary"
            size="lg"
            fullWidth
            onClick={() =>
              navigate(primaryActionTarget, {
                replace: true,
                state: isAuthenticated
                  ? undefined
                  : {
                      registeredEmail: email.trim() || undefined,
                      nextPath: nextPath ?? undefined,
                    },
              })
            }
          >
            {primaryActionLabel}
          </Button>
        </div>
      )}

      {phase === "error" && (
        <div className="space-y-5">
          <div className="flex flex-col items-center gap-2 text-center">
            <span
              className="flex size-14 items-center justify-center rounded-full bg-error-soft text-error"
              aria-hidden="true"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "28px" }}
              >
                mark_email_unread
              </span>
            </span>
            <h1 className="text-2xl font-bold tracking-tight text-on-surface">
              Verification link expired
            </h1>
            <p className="text-sm leading-relaxed text-on-surface-variant">
              {statusMessage}
            </p>
          </div>

          <Alert
            variant="error"
            title="Could not verify email"
            description="Request a fresh verification link below. Links expire after 24 hours."
          />

          {resendMessage && (
            <Alert variant="success" title="Check your inbox" description={resendMessage} />
          )}
          {resendError && (
            <Alert variant="error" title="Could not resend link" description={resendError} />
          )}

          <form noValidate onSubmit={handleResend} className="space-y-4">
            <Input
              name="email"
              type="email"
              required
              autoComplete="email"
              leadingIcon={<img alt="" src={emailIcon} />}
              label="Email address"
              placeholder="you@example.com"
              value={email}
              error={emailError}
              disabled={isResending}
              onChange={(event) => {
                setEmail(event.target.value)
                setEmailError(undefined)
                setResendError(null)
              }}
            />

            <Button
              type="submit"
              variant="primary"
              size="lg"
              fullWidth
              loading={isResending}
              disabled={isResending || cooldownSeconds > 0}
            >
              {cooldownSeconds > 0
                ? `Resend link in ${cooldownSeconds}s`
                : "Send new verification link"}
            </Button>
          </form>

          <p className="border-t border-outline-variant/60 pt-4 text-center text-sm text-on-surface-variant">
            Verification is optional right now.{" "}
            <Link
              to={primaryActionTarget}
              className="font-semibold text-primary hover:underline"
            >
              {primaryActionLabel}
            </Link>
          </p>
        </div>
      )}

      {phase === "pending" && (
        <div className="space-y-5">
          <div className="flex flex-col items-center gap-3 text-center">
            <span
              className="flex size-14 items-center justify-center rounded-full bg-primary-soft text-primary ring-8 ring-primary-soft/40"
              aria-hidden="true"
            >
              <span
                className="material-symbols-outlined"
                style={{ fontSize: "28px" }}
              >
                mail
              </span>
            </span>
            <h1 className="text-2xl font-bold tracking-tight text-on-surface">
              Check your inbox
            </h1>
            <p className="text-sm leading-relaxed text-on-surface-variant">
              {locationState?.justRegistered && email ? (
                <>
                  Your account has been created! We&apos;ve sent a verification
                  link to{" "}
                  <strong className="font-semibold text-on-surface">
                    {email}
                  </strong>
                  .
                </>
              ) : (
                "Enter your email address below to request a verification link."
              )}
            </p>
          </div>

          {locationState?.justRegistered && (
            <Alert
              variant="info"
              title="Email verification is optional"
              description="You can click the link in your inbox now, or skip ahead and sign in immediately."
            />
          )}

          {resendMessage && (
            <Alert variant="success" title="Verification email sent" description={resendMessage} />
          )}
          {resendError && (
            <Alert variant="error" title="Could not resend link" description={resendError} />
          )}

          <form noValidate onSubmit={handleResend} className="space-y-4">
            <Input
              name="email"
              type="email"
              required
              autoComplete="email"
              leadingIcon={<img alt="" src={emailIcon} />}
              label="Email address"
              placeholder="you@example.com"
              value={email}
              error={emailError}
              disabled={isResending}
              onChange={(event) => {
                setEmail(event.target.value)
                setEmailError(undefined)
                setResendError(null)
              }}
            />

            <Button
              type="submit"
              variant="outline"
              size="lg"
              fullWidth
              loading={isResending}
              disabled={isResending || cooldownSeconds > 0}
            >
              {cooldownSeconds > 0
                ? `Resend link in ${cooldownSeconds}s`
                : "Resend verification email"}
            </Button>
          </form>

          <Button
            type="button"
            variant="primary"
            size="lg"
            fullWidth
            onClick={() =>
              navigate(primaryActionTarget, {
                replace: true,
                state: isAuthenticated
                  ? undefined
                  : {
                      registeredEmail: email.trim() || undefined,
                      registrationSuccess: Boolean(locationState?.justRegistered),
                      nextPath: nextPath ?? undefined,
                    },
              })
            }
          >
            {primaryActionLabel}
          </Button>
        </div>
      )}
    </AuthLayout>
  )
}

export default EmailVerificationPage

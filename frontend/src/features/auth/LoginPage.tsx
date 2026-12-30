import { useState, type FormEvent } from "react"
import { Link, Navigate, useLocation, useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import { useAuth } from "../../contexts/authContextStore"
import { isApiError } from "../../lib/apiClient"
import { loginUser } from "./authApi"

type LoginFieldName = "email" | "password"

type FieldErrors = Partial<Record<LoginFieldName, string>>

interface FormErrorBanner {
  title: string
  description: string
}

interface LoginLocationState {
  passwordChanged?: boolean
  registeredEmail?: string
  registrationSuccess?: boolean
  from?: {
    pathname?: string
    search?: string
    hash?: string
  }
}

const DEFAULT_REDIRECT_PATH = "/workspaces"
const MAX_EMAIL_LENGTH = 256
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

function resolveRedirectTarget(state: LoginLocationState | null): string {
  const from = state?.from
  if (!from?.pathname) {
    return DEFAULT_REDIRECT_PATH
  }

  const candidate = `${from.pathname}${from.search ?? ""}${from.hash ?? ""}`
  if (
    !candidate.startsWith("/") ||
    candidate.startsWith("//") ||
    candidate === "/login" ||
    candidate === "/register"
  ) {
    return DEFAULT_REDIRECT_PATH
  }

  return candidate
}

function validateForm(email: string, password: string): FieldErrors {
  const errors: FieldErrors = {}

  const trimmedEmail = email.trim()
  if (trimmedEmail.length === 0) {
    errors.email = "Email address is required."
  } else if (trimmedEmail.length > MAX_EMAIL_LENGTH) {
    errors.email = `Email address must not exceed ${MAX_EMAIL_LENGTH} characters.`
  } else if (!EMAIL_PATTERN.test(trimmedEmail)) {
    errors.email = "Please provide a valid email address."
  }

  if (password.length === 0) {
    errors.password = "Password is required."
  }

  return errors
}

function mapServerValidationErrors(validationErrors: Record<string, string[]>): {
  fieldErrors: FieldErrors
  unmappedMessages: string[]
} {
  const fieldErrors: FieldErrors = {}
  const unmappedMessages: string[] = []

  for (const [rawKey, messages] of Object.entries(validationErrors)) {
    const firstMessage = messages[0]?.trim()
    if (!firstMessage) {
      continue
    }

    switch (rawKey.toLowerCase()) {
      case "email":
        fieldErrors.email = firstMessage
        break
      case "password":
        fieldErrors.password = firstMessage
        break
      default:
        unmappedMessages.push(firstMessage)
        break
    }
  }

  return { fieldErrors, unmappedMessages }
}

function LoginPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const { status, isAuthenticated, setSession } = useAuth()

  const locationState = (location.state as LoginLocationState | null) ?? null
  const redirectTarget = resolveRedirectTarget(locationState)

  const [email, setEmail] = useState(
    () => locationState?.registeredEmail?.trim() ?? "",
  )
  const [password, setPassword] = useState("")
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<FormErrorBanner | null>(null)
  const [showRegistrationSuccess, setShowRegistrationSuccess] = useState(
    () => Boolean(locationState?.registrationSuccess),
  )
  const [isSubmitting, setIsSubmitting] = useState(false)

  if (status === "loading") {
    return (
      <LoadingState
        variant="page"
        fullScreen
        title="Checking session"
      />
    )
  }

  if (isAuthenticated) {
    return <Navigate to={redirectTarget} replace />
  }

  const clearFieldError = (field: LoginFieldName) => {
    if (!fieldErrors[field]) {
      return
    }

    setFieldErrors((previous) => {
      const next = { ...previous }
      delete next[field]
      return next
    })
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    setFormError(null)
    setShowRegistrationSuccess(false)

    const clientErrors = validateForm(email, password)
    if (Object.keys(clientErrors).length > 0) {
      setFieldErrors(clientErrors)
      return
    }

    setFieldErrors({})
    setIsSubmitting(true)

    try {
      const session = await loginUser({
        email: email.trim(),
        password,
      })

      setSession(
        {
          id: session.user.id,
          email: session.user.email,
          fullName: session.user.fullName,
        },
        session.accessToken,
      )

      navigate(redirectTarget, { replace: true })
    } catch (error) {
      if (isApiError(error)) {
        if (error.status === 400 && error.isValidationError && error.validationErrors) {
          const { fieldErrors: mapped, unmappedMessages } =
            mapServerValidationErrors(error.validationErrors)
          setFieldErrors(mapped)
          setFormError({
            title: "Please check your details",
            description:
              unmappedMessages[0] ??
              error.detail ??
              "Please correct the highlighted fields and try again.",
          })
          return
        }

        if (error.status === 401) {
          setFormError({
            title: "Invalid credentials",
            description: error.detail ?? "Invalid email or password.",
          })
          return
        }

        if (error.status === 403) {
          setFormError({
            title: "Account suspended",
            description:
              error.detail ??
              "Your account is suspended or inactive. Contact your administrator.",
          })
          return
        }

        if (error.status === 429) {
          setFormError({
            title: "Too many attempts",
            description:
              error.detail ??
              "You have made too many sign-in attempts. Please wait a minute and try again.",
          })
          return
        }

        setFormError({
          title: error.isNetworkError ? "Connection error" : "Sign in failed",
          description: error.message,
        })
        return
      }

      setFormError({
        title: "Sign in failed",
        description:
          "An unexpected error occurred while signing in. Please try again.",
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <div className="flex min-h-screen items-center justify-center bg-surface-container-lowest px-4 py-12">
      <div className="w-full max-w-md">
        <div className="mb-6 flex flex-col items-center text-center">
          <div className="mb-3 flex size-12 items-center justify-center rounded-card bg-primary text-white shadow-card">
            <span className="material-symbols-outlined text-2xl" aria-hidden="true">
              calendar_month
            </span>
          </div>

          <h1 className="text-2xl font-bold tracking-tight text-on-surface">
            Sign in to Olgax Book
          </h1>
          <p className="mt-1 text-sm text-on-surface-variant">
            Enter your credentials to access your workspaces and bookings.
          </p>
        </div>

        <Card variant="elevated" padding="lg">
          {locationState?.passwordChanged && !formError && (
            <Alert variant="success" title="Password changed" description="Sign in with your new password." className="mb-5" />
          )}
          {showRegistrationSuccess && !formError && (
            <Alert
              variant="success"
              title="Account created"
              description="Your account is ready. Sign in below to continue."
              className="mb-5"
            />
          )}

          {formError && (
            <Alert
              variant="error"
              title={formError.title}
              description={formError.description}
              className="mb-5"
            />
          )}

          <form noValidate onSubmit={handleSubmit} className="space-y-4">
            <Input
              name="email"
              type="email"
              label="Email address"
              placeholder="nimal@example.com"
              value={email}
              onChange={(event) => {
                setEmail(event.target.value)
                clearFieldError("email")
              }}
              error={fieldErrors.email}
              autoComplete="email"
              maxLength={MAX_EMAIL_LENGTH}
              disabled={isSubmitting}
              required
            />

            <Input
              name="password"
              type="password"
              label="Password"
              placeholder="Enter your password"
              value={password}
              onChange={(event) => {
                setPassword(event.target.value)
                clearFieldError("password")
              }}
              error={fieldErrors.password}
              autoComplete="current-password"
              disabled={isSubmitting}
              required
            />

            <Button
              type="submit"
              variant="primary"
              size="lg"
              fullWidth
              loading={isSubmitting}
              className="mt-2"
            >
              Sign in
            </Button>
          </form>

          <p className="mt-6 text-center text-sm text-on-surface-variant">
            New to Olgax Book?{" "}
            <Link
              to="/register"
              className="font-medium text-primary hover:underline"
            >
              Create an account
            </Link>
          </p>
        </Card>
      </div>
    </div>
  )
}

export default LoginPage

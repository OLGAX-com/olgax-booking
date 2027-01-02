import { useState, type FormEvent } from "react"
import {
  Link,
  Navigate,
  useLocation,
  useNavigate,
  useSearchParams,
} from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import AuthLayout from "./components/AuthLayout"
import PasswordInput from "./components/PasswordInput"
import arrow from "./assets/arrow.svg"
import emailIcon from "./assets/email.svg"
import Input from "../../components/ui/Input"
import LoadingState from "../../components/ui/LoadingState"
import { useAuth } from "../../contexts/authContextStore"
import { isApiError } from "../../lib/apiClient"
import { sanitizeNextPath } from "../../lib/navigation"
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
  nextPath?: string
  from?: {
    pathname?: string
    search?: string
    hash?: string
  }
}

const DEFAULT_REDIRECT_PATH = "/workspaces"
const MAX_EMAIL_LENGTH = 256
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

function resolveRedirectTarget(
  state: LoginLocationState | null,
  queryNext: string | null,
): string {
  const safeQueryNext = sanitizeNextPath(queryNext)
  if (safeQueryNext) {
    return safeQueryNext
  }

  const safeStateNext = sanitizeNextPath(state?.nextPath)
  if (safeStateNext) {
    return safeStateNext
  }

  const from = state?.from
  if (!from?.pathname) {
    return DEFAULT_REDIRECT_PATH
  }

  const candidate = `${from.pathname}${from.search ?? ""}${from.hash ?? ""}`
  return sanitizeNextPath(candidate) ?? DEFAULT_REDIRECT_PATH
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
  const [searchParams] = useSearchParams()
  const { status, isAuthenticated, setSession } = useAuth()

  const locationState = (location.state as LoginLocationState | null) ?? null
  const queryNext = sanitizeNextPath(searchParams.get("next"))
  const redirectTarget = resolveRedirectTarget(locationState, queryNext)
  const registerLinkTarget = queryNext
    ? `/register?next=${encodeURIComponent(queryNext)}`
    : "/register"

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
    <AuthLayout>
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
          leadingIcon={<img alt="" src={emailIcon} />}
          type="email"
          label="Email address"
          placeholder="you@example.com"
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

        <PasswordInput
          name="password"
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
          icon={<img alt="" src={arrow} />}
          iconPosition="end"
          className="mt-2 bg-primary-container! hover:bg-primary!"
        >
          Sign in
        </Button>
      </form>

      <p className="mt-6 border-t border-slate-200 pt-6 text-center text-sm text-on-surface-variant">
        New to Olgax Book?{" "}
        <Link
          to={registerLinkTarget}
          className="font-medium text-primary hover:underline"
        >
          Create an account
        </Link>
      </p>
    </AuthLayout>
  )
}

export default LoginPage

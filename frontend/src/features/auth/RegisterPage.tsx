import { useState, type FormEvent } from "react"
import { Link, useNavigate, useSearchParams } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import AuthLayout from "./components/AuthLayout"
import PasswordInput from "./components/PasswordInput"
import arrow from "./assets/arrow.svg"
import person from "./assets/person.svg"
import check from "./assets/check.svg"
import emailIcon from "./assets/mail.svg"
import Input from "../../components/ui/Input"
import { isApiError } from "../../lib/apiClient"
import { sanitizeNextPath } from "../../lib/navigation"
import { registerUser } from "./authApi"

type AccountIntent = "customer" | "owner"

type RegisterFieldName =
  | "fullName"
  | "email"
  | "password"
  | "confirmPassword"

type FieldErrors = Partial<Record<RegisterFieldName, string>>

interface FormErrorBanner {
  title: string
  description: string
}

const MAX_FULL_NAME_LENGTH = 200
const MAX_EMAIL_LENGTH = 256
const MIN_PASSWORD_LENGTH = 8
const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/

function validateForm(
  fullName: string,
  email: string,
  password: string,
  confirmPassword: string,
): FieldErrors {
  const errors: FieldErrors = {}

  const trimmedName = fullName.trim()
  if (trimmedName.length === 0) {
    errors.fullName = "Full name is required."
  } else if (trimmedName.length > MAX_FULL_NAME_LENGTH) {
    errors.fullName = `Full name must not exceed ${MAX_FULL_NAME_LENGTH} characters.`
  }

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
  } else if (password.length < MIN_PASSWORD_LENGTH) {
    errors.password = `Password must be at least ${MIN_PASSWORD_LENGTH} characters long.`
  } else if (
    !/[A-Z]/.test(password) ||
    !/[a-z]/.test(password) ||
    !/\d/.test(password)
  ) {
    errors.password =
      "Password must contain at least one uppercase letter, one lowercase letter, and one digit."
  }

  if (confirmPassword.length === 0) {
    errors.confirmPassword = "Please confirm your password."
  } else if (confirmPassword !== password) {
    errors.confirmPassword = "Passwords do not match."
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
      case "fullname":
        fieldErrors.fullName = firstMessage
        break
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

function RegisterPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const nextPath = sanitizeNextPath(searchParams.get("next"))

  const [intent, setIntent] = useState<AccountIntent>(() =>
    nextPath &&
    (nextPath.startsWith("/book/") || nextPath.startsWith("/my-bookings"))
      ? "customer"
      : "owner",
  )
  const [fullName, setFullName] = useState("")
  const [email, setEmail] = useState("")
  const [password, setPassword] = useState("")
  const [confirmPassword, setConfirmPassword] = useState("")
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({})
  const [formError, setFormError] = useState<FormErrorBanner | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)

  const clearFieldError = (field: RegisterFieldName) => {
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

    const clientErrors = validateForm(
      fullName,
      email,
      password,
      confirmPassword,
    )
    if (Object.keys(clientErrors).length > 0) {
      setFieldErrors(clientErrors)
      return
    }

    setFieldErrors({})
    setIsSubmitting(true)

    try {
      const createdUser = await registerUser({
        fullName: fullName.trim(),
        email: email.trim(),
        password,
      })

      const targetNextPath =
        nextPath ?? (intent === "customer" ? "/my-bookings" : undefined)

      navigate("/verify-email", {
        replace: true,
        state: {
          registeredEmail: createdUser.email,
          justRegistered: true,
          nextPath: targetNextPath,
        },
      })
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

        if (error.status === 409) {
          const conflictDetail =
            error.detail ??
            "An account with this email address already exists. Try signing in instead."
          setFieldErrors({ email: conflictDetail })
          setFormError({
            title: "Email already registered",
            description: conflictDetail,
          })
          return
        }

        if (error.status === 429) {
          setFormError({
            title: "Too many attempts",
            description:
              error.detail ??
              "You have made too many registration attempts. Please wait a minute and try again.",
          })
          return
        }

        setFormError({
          title: error.isNetworkError ? "Connection error" : "Registration failed",
          description: error.message,
        })
        return
      }

      setFormError({
        title: "Registration failed",
        description: "An unexpected error occurred while creating your account. Please try again.",
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <AuthLayout registration>
      {formError && (
        <Alert
          variant="error"
          title={formError.title}
          description={formError.description}
          className="mb-5"
        />
      )}

      <form noValidate onSubmit={handleSubmit} className="space-y-4">
        <div
          role="radiogroup"
          aria-label="Account type"
          className="grid grid-cols-2 gap-2 rounded-control border border-outline-variant bg-surface-container-low p-1"
        >
          {(
            [
              {
                value: "customer",
                label: "Book appointments",
                hint: "Customer",
              },
              {
                value: "owner",
                label: "Manage a business",
                hint: "Owner",
              },
            ] as const
          ).map((option) => {
            const active = intent === option.value
            return (
              <button
                key={option.value}
                type="button"
                role="radio"
                aria-checked={active}
                disabled={isSubmitting}
                onClick={() => setIntent(option.value)}
                className={[
                  "rounded-control px-3 py-2 text-left transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary",
                  active
                    ? "bg-surface text-on-surface shadow-xs ring-1 ring-primary-border"
                    : "text-on-surface-variant hover:text-on-surface",
                ].join(" ")}
              >
                <span className="block text-xs font-semibold text-primary">
                  {option.hint}
                </span>
                <span className="block text-xs font-medium">
                  {option.label}
                </span>
              </button>
            )
          })}
        </div>

        <Input
          name="fullName"
          leadingIcon={<img alt="" src={person} />}
          label="Full name"
          placeholder="Nimal Perera"
          value={fullName}
          onChange={(event) => {
            setFullName(event.target.value)
            clearFieldError("fullName")
          }}
          error={fieldErrors.fullName}
          autoComplete="name"
          maxLength={MAX_FULL_NAME_LENGTH}
          disabled={isSubmitting}
          required
        />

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
          placeholder="Create a strong password"
          value={password}
          onChange={(event) => {
            setPassword(event.target.value)
            clearFieldError("password")
          }}
          error={fieldErrors.password}
          helperText="At least 8 characters with uppercase, lowercase, and a number."
          autoComplete="new-password"
          disabled={isSubmitting}
          required
        />

        <PasswordInput
          name="confirmPassword"
          label="Confirm password"
          placeholder="Re-enter your password"
          value={confirmPassword}
          onChange={(event) => {
            setConfirmPassword(event.target.value)
            clearFieldError("confirmPassword")
          }}
          error={fieldErrors.confirmPassword}
          autoComplete="new-password"
          disabled={isSubmitting}
          required
        />

        {confirmPassword && password === confirmPassword && (
          <p role="status" className="flex items-center gap-2 text-sm text-primary"><img src={check} alt="" />Passwords match</p>
        )}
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
          {intent === "customer"
            ? "Create customer account"
            : "Create business account"}
        </Button>
      </form>

      <p className="mt-6 border-t border-slate-200 pt-6 text-center text-sm text-on-surface-variant">
        Already have an account?{" "}
        <Link
          to={nextPath ? `/login?next=${encodeURIComponent(nextPath)}` : "/login"}
          className="font-medium text-primary hover:underline"
        >
          Sign in
        </Link>
      </p>
    </AuthLayout>
  )
}

export default RegisterPage

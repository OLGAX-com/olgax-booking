import { useState, type FormEvent } from "react"
import { Link, useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import Input from "../../components/ui/Input"
import { isApiError } from "../../lib/apiClient"
import { registerUser } from "./authApi"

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

      navigate("/login", {
        replace: true,
        state: {
          registeredEmail: createdUser.email,
          registrationSuccess: true,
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
    <div className="flex min-h-screen items-center justify-center bg-surface-container-lowest px-4 py-12">
      <div className="w-full max-w-md">
        <div className="mb-6 flex flex-col items-center text-center">
          <div className="mb-3 flex size-12 items-center justify-center rounded-card bg-primary text-white shadow-card">
            <span className="material-symbols-outlined text-2xl" aria-hidden="true">
              calendar_month
            </span>
          </div>

          <h1 className="text-2xl font-bold tracking-tight text-on-surface">
            Create your Olgax Book account
          </h1>
          <p className="mt-1 text-sm text-on-surface-variant">
            Set up your global account before creating or joining a business workspace.
          </p>
        </div>

        <Card variant="elevated" padding="lg">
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
              name="fullName"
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

            <Input
              name="confirmPassword"
              type="password"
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

            <Button
              type="submit"
              variant="primary"
              size="lg"
              fullWidth
              loading={isSubmitting}
              className="mt-2"
            >
              Create account
            </Button>
          </form>

          <p className="mt-6 text-center text-sm text-on-surface-variant">
            Already have an account?{" "}
            <Link
              to="/login"
              className="font-medium text-primary hover:underline"
            >
              Sign in
            </Link>
          </p>
        </Card>
      </div>
    </div>
  )
}

export default RegisterPage

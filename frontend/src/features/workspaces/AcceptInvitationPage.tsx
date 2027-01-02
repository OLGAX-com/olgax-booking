import { useEffect, useState, type FormEvent } from "react"
import { Link, useLocation, useNavigate } from "react-router-dom"
import Alert from "../../components/ui/Alert"
import Button from "../../components/ui/Button"
import AuthLayout from "../auth/components/AuthLayout"
import PasswordInput from "../auth/components/PasswordInput"
import Badge from "../../components/ui/Badge"
import person from "../auth/assets/person.svg"
import Input from "../../components/ui/Input"
import { useAuth } from "../../contexts/authContextStore"
import { useWorkspace, type BusinessRole } from "../../contexts/workspaceContextStore"
import { apiClient, ApiError } from "../../lib/apiClient"
import { loginUser, logoutSession } from "../auth/authApi"

interface Preview {
  businessName: string
  email: string
  role: BusinessRole
  expiresAtUtc: string
}

function describe(error: unknown) {
  if (error instanceof ApiError) {
    if (error.code === "EMAIL_ALREADY_EXISTS") return "This account already exists. Sign in to join the workspace."
    return Object.values(error.validationErrors ?? {}).flat()[0] || error.detail || error.message
  }
  return "Could not connect. Please try again."
}

export default function AcceptInvitationPage() {
  const { hash, state } = useLocation()
  const token = new URLSearchParams(hash.slice(1)).get("token")
  return <Invitation key={hash} token={token} success={!token ? state?.joined : null} />
}

interface Joined {
  businessId: string
  businessName: string
  email: string
}

function Invitation({ token, success }: { token: string | null; success: Joined | null }) {
  const navigate = useNavigate()
  const { user, status, setSession, clearSession } = useAuth()
  const { reloadWorkspaces, clearWorkspaces } = useWorkspace()
  const [preview, setPreview] = useState<Preview | null>(null)
  const [failure, setFailure] = useState("")
  const [register, setRegister] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState("")
  const [retry, setRetry] = useState(0)
  const mismatch = user && preview && user.email.toLowerCase() !== preview.email.toLowerCase()

  useEffect(() => {
    if (!token) return
    const controller = new AbortController()
    apiClient.post<Preview>("/api/v1/invitations/preview", { token }, { signal: controller.signal })
      .then(info => { if (!controller.signal.aborted) setPreview(info) })
      .catch(err => { if (!controller.signal.aborted) setFailure(describe(err)) })
    return () => controller.abort()
  }, [token, retry])

  async function switchAccount() {
    setBusy(true)
    try {
      await logoutSession()
      clearWorkspaces()
      clearSession()
      setError("")
    } catch (err) {
      setError(describe(err))
    } finally {
      setBusy(false)
    }
  }

  async function accept(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!preview || busy || mismatch) return
    const data = new FormData(event.currentTarget)
    const password = String(data.get("password") ?? "")
    if (!user && register && data.get("confirmPassword") !== password) {
      setError("The passwords do not match.")
      return
    }
    setBusy(true)
    setError("")
    try {
      if (!user && !register) {
        const session = await loginUser({ email: preview.email, password })
        setSession(session.user, session.accessToken)
      }
      const result = await apiClient.post<{ businessId: string }>("/api/v1/invitations/accept",
        !user && register ? { token, fullName: data.get("fullName"), password } : { token })
      navigate("/invitations/accept", {
        replace: true,
        state: { joined: { businessId: result.businessId, businessName: preview.businessName, email: preview.email } },
      })
      reloadWorkspaces()
    } catch (err) {
      if (err instanceof ApiError && err.validationErrors?.token) setFailure(describe(err))
      else setError(describe(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <AuthLayout invitation>
      <div className="space-y-5 [overflow-wrap:anywhere]">
        {success ? (
          <>
            <h1 className="text-2xl font-semibold">Welcome to {success.businessName}</h1>
            <p>{user ? "Your membership is active." : "Account created and invitation accepted. Sign in to continue."}</p>
            <Link className="inline-block font-semibold text-primary" to={user ? `/b/${success.businessId}/dashboard` : "/login"}
              state={{ registeredEmail: success.email }} replace>
              {user ? "Open workspace" : "Sign in"}
            </Link>
          </>
        ) : !token || failure ? (
          <>
            <h1 className="sr-only">Invitation unavailable</h1>
            <Alert variant="error" title="Invitation unavailable"
              description={failure || "The invitation link is incomplete. Open the full link from your email."} />
            <p className="text-sm">If the link has expired, ask a workspace owner or admin for a new invitation.</p>
            {token && <Button variant="outline" onClick={() => {
              setFailure("")
              setRetry(value => value + 1)
            }}>Check again</Button>}
            <Link className="inline-block text-primary" to={user ? "/workspaces" : "/login"}>Back to Olgax Book</Link>
          </>
        ) : !preview || status === "loading" ? (
          <p role="status">Checking invitation…</p>
        ) : (
          <>
            <h1 className="break-words text-2xl font-semibold">You’ve been invited to {preview.businessName}</h1>
            <p className="break-words text-sm text-on-surface-variant">
              Invitation sent to <strong className="text-on-surface">{preview.email}</strong>
            </p>
            <p className="flex flex-wrap items-center gap-2 text-sm">
              Assigned role <Badge variant="info" className="capitalize">{preview.role}</Badge>
              <span className="text-xs text-on-surface-variant">Expires {new Date(preview.expiresAtUtc).toLocaleString()}</span>
            </p>
            {error && <Alert variant="error" title="Could not join" description={error} />}
            {mismatch ? (
              <>
                <Alert variant="warning" title="Different account" description={`You are signed in as ${user.email}. Switch to the invited account to continue.`} />
                <Button loading={busy} onClick={switchAccount}>Switch account</Button>
              </>
            ) : (
              <form onSubmit={accept} className="space-y-4">
                {!user && (
                  <>
                    {register && <Input leadingIcon={<img alt="" src={person} />} label="Full name" name="fullName" autoComplete="name" maxLength={200} required />}
                    <PasswordInput key={String(register)} name="password" required
                      autoComplete={register ? "new-password" : "current-password"}
                      label={register ? "Create password" : "Password"}
                      helperText={register ? "Use 8–128 characters with uppercase, lowercase and a number." : undefined} />
                    {register && <PasswordInput name="confirmPassword" autoComplete="new-password" label="Confirm password" required />}
                  </>
                )}
                <Button fullWidth type="submit" loading={busy}>
                  {user ? "Accept invitation" : register ? "Create account and join" : "Sign in and join"}
                </Button>
                {!user && <button type="button" disabled={busy} className="w-full text-sm font-medium text-primary hover:underline"
                  onClick={() => { setRegister(!register); setError("") }}>
                  {register ? "Already have an account? Sign in" : "New to Olgax Book? Create an account"}
                </button>}
              </form>
            )}
          </>
        )}
      </div>
    </AuthLayout>
  )
}

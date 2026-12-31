import PasswordInput from "./components/PasswordInput"
import InitialsAvatar from "../../components/ui/InitialsAvatar"
import { FadeIn } from "../../components/motion"
import person from "./assets/person.svg"
import mail from "./assets/mail.svg"
import { useEffect, useState, type FormEvent } from "react"
import { Link, useNavigate } from "react-router-dom"
import Button from "../../components/ui/Button"
import Card from "../../components/ui/Card"
import Input from "../../components/ui/Input"
import { useAuth } from "../../contexts/authContextStore"
import { useWorkspace } from "../../contexts/workspaceContextStore"
import { apiClient, ApiError } from "../../lib/apiClient"
import type { UserResponse } from "./authApi"

const endpoint = "/api/v1/users/me"

function message(error: unknown) {
  if (error instanceof ApiError) {
    if (error.status === 401) return "Session expired. Reload the page to sign in again."
    return Object.values(error.validationErrors ?? {}).flat()[0] || error.message
  }
  return "Unable to reach your account. Please try again."
}

export default function ProfilePage() {
  const { user, accessToken, setSession, clearSession } = useAuth()
  const { clearWorkspaces, activeBusinessId } = useWorkspace()
  const navigate = useNavigate()
  const [name, setName] = useState<string | null>(null)
  const [busy, setBusy] = useState<"name" | "password" | null>(null)
  const [error, setError] = useState("")
  const [saved, setSaved] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    apiClient.get<UserResponse>(endpoint, { signal: controller.signal })
      .then(profile => setName(profile.fullName))
      .catch(err => {
        if (!controller.signal.aborted) setError(message(err))
      })
    return () => controller.abort()
  }, [])

  async function saveName(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!name?.trim() || !accessToken || busy) return
    setBusy("name")
    setError("")
    setSaved(false)
    try {
      const profile = await apiClient.put<UserResponse>(endpoint, { fullName: name.trim() })
      setSession(profile, accessToken)
      setName(profile.fullName)
      setSaved(true)
    } catch (err) {
      setError(message(err))
    } finally {
      setBusy(null)
    }
  }

  async function changePassword(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    const data = new FormData(event.currentTarget)
    const newPassword = data.get("newPassword")
    setSaved(false)
    if (newPassword !== data.get("confirmPassword")) {
      setError("The new passwords do not match.")
      return
    }
    setBusy("password")
    setError("")
    try {
      await apiClient.post(endpoint + "/change-password", {
        currentPassword: data.get("currentPassword"), newPassword,
      })
      clearWorkspaces()
      clearSession()
      // Commit the login notice before ProtectedRoute can redirect without it.
      navigate("/login", {
        replace: true,
        flushSync: true,
        state: { passwordChanged: true, registeredEmail: user?.email },
      })
    } catch (err) {
      setError(message(err))
    } finally {
      setBusy(null)
    }
  }

  return (
    <main className="min-h-screen bg-background px-5 py-10 text-on-surface">
      <div className="mx-auto max-w-5xl space-y-6">
        <Link className="text-sm font-medium text-primary hover:underline"
          to={activeBusinessId ? `/b/${activeBusinessId}/dashboard` : "/workspaces"}>
          ← Back to workspace
        </Link>
        <header className="flex items-center gap-4">
          <InitialsAvatar name={user?.fullName || user?.email || ""} tile />
          <div className="min-w-0">
            <h1 className="text-3xl font-bold tracking-tight">Account profile</h1>
            <p className="mt-1 break-words text-sm text-on-surface-variant">{user?.fullName} · {user?.email}</p>
          </div>
        </header>
        {error && <p role="alert" className="rounded-control bg-error-soft p-3 text-sm text-error">{error}</p>}
        <FadeIn className="grid items-start gap-6 lg:grid-cols-2">
          <Card variant="elevated" padding="lg" className="min-w-0">
            <form onSubmit={saveName} className="space-y-4">
              <h2 className="text-lg font-semibold">Personal information</h2>
              <Input leadingIcon={<img alt="" src={mail} />} className="bg-slate-50!" label="Email" name="email" value={user?.email ?? ""} readOnly />
              <Input leadingIcon={<img alt="" src={person} />} label="Full name" name="fullName" autoComplete="name" required maxLength={200}
                value={name ?? ""} disabled={name === null || !!busy}
                onChange={e => { setName(e.target.value); setSaved(false) }} />
              <p className="text-sm text-on-surface-variant">Your name appears in every workspace you belong to.</p>
              <Button type="submit" loading={busy === "name"} disabled={!!busy || !name?.trim() || name.trim() === user?.fullName}>
                Save changes
              </Button>
              {saved && <p role="status" className="text-sm text-primary">Name updated.</p>}
            </form>
          </Card>
          <Card variant="elevated" padding="lg" className="min-w-0">
            <form onSubmit={changePassword} className="space-y-4">
              <h2 className="text-lg font-semibold">Change password</h2>
              <input type="hidden" name="username" autoComplete="username" value={user?.email ?? ""} />
              <PasswordInput label="Current password" name="currentPassword" autoComplete="current-password" required />
              <PasswordInput label="New password" name="newPassword" autoComplete="new-password"
                minLength={8} maxLength={128} required helperText="Use 8–128 characters with uppercase, lowercase and a number." />
              <PasswordInput label="Confirm new password" name="confirmPassword" autoComplete="new-password" required />
              <p className="text-sm text-on-surface-variant">You'll sign in again. Other devices will need to sign in when their access tokens expire.</p>
              <Button type="submit" loading={busy === "password"} disabled={!!busy}>Update password</Button>
            </form>
          </Card>
        </FadeIn>
      </div>
    </main>
  )
}

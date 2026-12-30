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
      <div className="mx-auto max-w-2xl space-y-6">
        <Link className="text-sm font-medium text-primary hover:underline"
          to={activeBusinessId ? `/b/${activeBusinessId}/dashboard` : "/workspaces"}>
          ← Back to workspace
        </Link>
        <h1 className="text-3xl font-semibold tracking-tight">Account profile</h1>
        <Card variant="outlined" padding="lg">
          <form onSubmit={saveName} className="space-y-4">
            <h2 className="text-lg font-semibold">Personal details</h2>
            <Input label="Email" name="email" value={user?.email ?? ""} readOnly />
            <Input label="Full name" name="fullName" autoComplete="name" required maxLength={200}
              value={name ?? ""} disabled={name === null || !!busy}
              onChange={e => { setName(e.target.value); setSaved(false) }} />
            <p className="text-sm text-on-surface-variant">Your name appears in every workspace you belong to.</p>
            <Button type="submit" loading={busy === "name"} disabled={!!busy || !name?.trim() || name.trim() === user?.fullName}>
              Save changes
            </Button>
            {saved && <p role="status" className="text-sm text-primary">Name updated.</p>}
          </form>
        </Card>
        {error && <p role="alert" className="rounded-control bg-red-50 p-3 text-sm text-red-800">{error}</p>}
        <Card variant="outlined" padding="lg">
          <form onSubmit={changePassword} className="space-y-4">
            <h2 className="text-lg font-semibold">Change password</h2>
            <input type="hidden" name="username" autoComplete="username" value={user?.email ?? ""} />
            <Input label="Current password" type="password" name="currentPassword" autoComplete="current-password" required />
            <Input label="New password" type="password" name="newPassword" autoComplete="new-password"
              minLength={8} maxLength={128} required helperText="Use 8–128 characters with uppercase, lowercase and a number." />
            <Input label="Confirm new password" type="password" name="confirmPassword" autoComplete="new-password" required />
            <p className="text-sm text-on-surface-variant">You'll sign in again. Other devices will need to sign in when their access tokens expire.</p>
            <Button type="submit" loading={busy === "password"} disabled={!!busy}>Update password</Button>
          </form>
        </Card>
      </div>
    </main>
  )
}

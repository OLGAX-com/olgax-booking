// Run with Node 22 against the local development API. Creates one local user.
import assert from "node:assert/strict"
import { randomUUID } from "node:crypto"

const credentials = {
  email: `smoke-${randomUUID()}@example.invalid`,
  password: `Test!7${randomUUID()}`,
}

async function check(path, status, body, headers = {}) {
  const response = await fetch(`http://127.0.0.1:5208/api/v1/auth/${path}`, {
    method: path === "me" ? "GET" : "POST",
    headers: { "Content-Type": "application/json", ...headers },
    body: JSON.stringify(body),
    redirect: "error",
  })
  assert.equal(response.status, status, `${path} returned ${response.status}, expected ${status}`)
  console.log(path, status)
  return response
}

function refreshCookie(response) {
  const cookie = response.headers.get("set-cookie")
  assert.match(cookie, /;\s*HttpOnly/i)
  return cookie.split(";")[0]
}

const registration = { ...credentials, fullName: "Local Auth Test" }
const user = await (await check("register", 201, registration)).json()
assert.equal(user.email, credentials.email)
await check("register", 409, registration)
await check("login", 401, { ...credentials, password: "Incorrect!42" })
await check("me", 401)
const login = await check("login", 200, credentials)
const session = await login.json()
assert.equal(session.user.id, user.id)
const me = await check("me", 200, undefined, { Authorization: `Bearer ${session.accessToken}` })
assert.equal((await me.json()).id, user.id)
const original = refreshCookie(login)
const refreshed = await check("refresh", 200, undefined, { Cookie: original })
const Cookie = refreshCookie(refreshed)
assert.ok(Cookie !== original, "Refresh cookie was not rotated")
await check("logout", 204, undefined, { Cookie })
await check("refresh", 401, undefined, { Cookie })

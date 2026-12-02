# Olgax Book — Module-wise Feature Inventory

**Project:** Olgax Book  
**Team:** Dark Devs (Group IT 14)  
**University:** University of Moratuwa  
**Module:** IN2901 — Software Development Project  
**Document:** Task 8 — Module-wise Feature Inventory  
**Version:** 1.0  
**Architecture:** Modular Monolith with Clean Architecture principles  
**API version:** `/api/v1/`  
**Status:** Approved by all five team members (Architectural decisions `D1`–`D10` approved by all five team members; physical schema sign-off still required before generating EF Core migrations per `database-design-decisions.md` §10)

---

## Document Control

| Item | Value |
|---|---|
| Intended audience | All five module owners, reviewers, supervisors, and maintainers |
| Applies to | MVP (v1.0) and Post-MVP feature scope across Backend (.NET 10, EF Core, PostgreSQL) and Frontend (React 19, TypeScript, Tailwind CSS v4) |
| Architectural baselines | `business-workspace-model.md`, `logical-erd.md`, `database-design-decisions.md`, `api-conventions-and-dto-standards.md`, `development-workflow.md` |
| Shared UI baseline | 30 reusable components under `frontend/src/components/` (`AppSidebar`, `AppHeader`, `WorkspaceSwitcher`, `PageContainer`, `PageHeader`, plus 25 UI primitives) |
| Module inventory totals | **8 Shared Foundation items (`SF-01`–`SF-08`)**, **36 MVP features**, **13 Post-MVP features** (**49 module features total**) |
| Decision approval status | Decisions `D1`–`D10` are **Approved by all five team members** |
| Migration gate status | Physical schema (`Q1`–`Q20`, 26 MVP tables) **approved through delegated Project Lead authority (2026-12-02)** in `physical-database-schema.md` §17; ready for `001_PlatformBaseline` |

### Module Owners & Scope Totals

| Module | Responsibility | Owner | MVP Features | Post-MVP Features | Total Module Features |
|---|---|---|---:|---:|---:|
| **M1** | Platform, Authentication & User Management | Mohamed H | 8 | 2 | 10 |
| **M2** | Booking Engine & Appointment Management | Aakil MPM | 9 | 3 | 12 |
| **M3** | Services, Staff & Resources | Gonamadawaththa PM | 7 | 2 | 9 |
| **M4** | Notifications, Payments & External Integrations | Munasingha LALK | 6 | 4 | 10 |
| **M5** | Dashboard, Analytics & Business Administration | Dissanayaka DMDS | 6 | 2 | 8 |
| **Total** | **5 Modules** | **5 Owners** | **36** | **13** | **49** |

*Plus **8 Shared Platform Foundation capabilities (`SF-01`–`SF-08`)**, all MVP prerequisites.*

---

## Scope Classification, Architectural Constraints & Screen Policy

### Scope Classification Rules

- **MVP:** Essential for a usable, testable first release across all five modules.
- **Post-MVP:** Valuable extensions deferred from the initial v1.0 release without blocking core booking, catalog, payment recording, notification, or dashboard workflows.
- **Out of scope:** Enterprise or extraneous capabilities deliberately excluded from the initial product roadmap.

### Binding Architectural Constraints

- `Business` is the workspace and tenant root (no separate `Workspace` entity in v1).
- A global `User` can belong to multiple businesses via `BusinessMembership`; multiple `Owner` memberships per business are supported.
- Staff profiles (`StaffMember`) do not require platform login accounts (`UserId` is nullable).
- Customer profiles (`BusinessCustomer`) are isolated per business; guest booking must be supported (`UserId` is nullable).
- One `Appointment` can contain multiple services through `AppointmentService`.
- `AppointmentService` snapshots must preserve booking-time service name, duration, and unit price even if the service catalogue changes later.
- Booking requests may optionally specify a preferred `StaffMemberId` or "Any available", but persisted `AppointmentService` lines always store a resolved concrete `StaffMemberId` (`NOT NULL` per approved `D5`/`Q4`).
- All protected business requests must verify business membership and permissions on the backend; client-supplied `BusinessId`, roles, prices, totals, or statuses are never trusted.
- Public booking endpoints must expose public-safe DTOs only and apply appropriate abuse protection / rate limiting.
- API routes follow `/api/v1/`, return DTOs directly (never EF Core entities), and use `ProblemDetails` / `ValidationProblemDetails` with `traceId`.
- Absolute timestamps persist and serialize in UTC (`TIMESTAMPTZ` / `DateTimeOffset`); recurring schedules and calendar queries respect `Business.TimeZone`; monetary values use PostgreSQL `numeric(12,2)` / C# `decimal` and ISO 4217 currency codes.
- Preserve the single-database Modular Monolith with Clean Architecture principles; do not introduce microservices.

### Screen Scope & Figma Alignment Policy

Because the 31-screen Phase-1 Figma prototype is maintained externally from this repository, no Figma screen IDs are invented and every feature's UI column uses an explicit alignment marker:

- **`[Verify in 31-screen Figma]`** — Core flow expected to map to existing Phase-1 Figma designs; confirm exact layout before frontend coding.
- **`[Needs Design / Addition]`** — Supporting screen, modal, or tab likely needing new or extended Figma coverage for MVP.
- **`[Deferred]`** — Post-MVP screen from the broader 62-screen inventory; do not design or build during Phase-1 MVP.

All MVP screens reuse the 30 shared components under `frontend/src/components/` (`AppSidebar`, `AppHeader`, `WorkspaceSwitcher`, `PageContainer`, `PageHeader`, `Button`, `Input`, `Textarea`, `Select`, `Checkbox`, `Badge`, `Card`, `Divider`, `DataTable`, `Modal`, `ConfirmationDialog`, `DropdownMenu`, `Toast`, `Alert`, `LoadingState`, `EmptyState`, `Pagination`, `Tabs`, `ServiceCard`, `StaffCard`, `TimeSlot`, `AppointmentCard`, `AppointmentStatus`, `BookingSummary`, `PaymentSummary`).

---

## 1. Shared Platform Foundation (`SF-01`–`SF-08`)

These cross-cutting capabilities support multiple modules during MVP implementation.

| ID | Foundation Capability | Priority | Accountable Owner | Consuming Modules | Scope & Architectural Constraints |
|---|---|---|---|---|---|
| `SF-01` | **EF Core Persistence, UTC & Decimal Configuration** | MVP | M1 (Mohamed H) + all owners for physical schema alignment | All (M1–M5) | Configure `OlgaxBookDbContext`, PostgreSQL `TIMESTAMPTZ` (UTC), `numeric(12,2)` for money, UUID keys, composite `(business_id, id)` keys/FKs, lowercase `snake_case` naming (`Q1`), string enum `CHECK` constraints (`Q2`/`Q9`/`Q17`–`Q20`), and central `CreatedAt`/`UpdatedAt` auditing per approved `physical-database-schema.md` (delegated Project Lead approval `2026-12-02`). |
| `SF-02` | **Authentication & Request Identity Pipeline** *(Governed by `D1` — Approved by all five team members)* | MVP | M1 (Mohamed H) | All (M1–M5) | ASP.NET Core auth middleware exposing `ICurrentUser` (`UserId`) strictly from the validated token/cookie principal — never from request bodies. |
| `SF-03` | **Business Membership & Permission Authorization Handler** *(Governed by `D2` & `D8` — Approved by all five team members)* | MVP | M1 (Mohamed H) | All (M1–M5) | Shared policy/endpoint filter validating route `{businessId}` against active `BusinessMembership` and the team's role permission matrix on every protected request; enforces cross-business `404`/`403` isolation policy. |
| `SF-04` | **Global Exception Handling & `ProblemDetails` Middleware** | MVP | M1 (Mohamed H) | All (M1–M5) | Standardized `ProblemDetails` and `ValidationProblemDetails` responses with `traceId`, `camelCase` field error keys, and zero stack-trace/SQL/secret leakage (`api-conventions-and-dto-standards.md` §9). |
| `SF-05` | **Shared Pagination, Sorting & Validation Primitives** | MVP | M3 (Gonamadawaththa PM) + M1 (Mohamed H) | All (M1–M5) | Shared `PagedResponse<T>` (`items`, `page`, `pageSize`, `totalCount`, `totalPages`), `pageSize` clamping (suggested default `20`, max `100`), whitelisted sorting helpers, and one shared validation approach. |
| `SF-06` | **In-Process Domain / Application Event Dispatcher** `[Proposal]` | MVP | M4 (Munasingha LALK) + M2 (Aakil MPM) | M1, M2, M4, M5 | Lightweight in-monolith event/dispatcher abstraction (no external broker or microservices) so M2 emits `AppointmentCreated`/`Rescheduled`/`Cancelled` and M1/M3/M4/M5 emit audit events without tight controller coupling. |
| `SF-07` | **OpenAPI / Swagger Contract & Rate Limiting** | MVP | M2 (Aakil MPM) + M1 (Mohamed H) | All (M1–M5) | Publish `/api/v1/` OpenAPI spec as frontend source of truth; configure CORS and apply ASP.NET Core built-in rate limiting to `/api/v1/auth/*` and `/api/v1/public/*`. |
| `SF-08` | **Frontend App Shell, Router, API Client & Formatters** | MVP | M2 (Aakil MPM — primary owner) + M1 (Mohamed H — auth/workspace shell) | All (M1–M5) | Configure client routing, auth/workspace context (`WorkspaceSwitcher`, `AppSidebar`, `AppHeader`), typed `fetch` API client parsing direct DTOs + `ProblemDetails`, and shared currency/timezone formatters in `frontend/src/lib/`. |

---

## 2. Module 1 — Platform, Authentication & User Management

**Owner:** Mohamed H · **Backend Namespace:** `Platform` · **Owned Entities:** `User`, `Business`, `BusinessMembership`  
**Totals:** **8 MVP features**, **2 Post-MVP features** (**10 total**)

### `M1-F01` — User Registration *(Governed by `D1` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F01` |
| **Feature name** | User Registration |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Public |
| **Description** | Allows a new user to create a global Olgax Book account with full name, email, and password (salted hash). Does not automatically bind the user to a business until they create one or accept an invitation. |
| **Entities** | Owned: `User` |
| **API** | `POST /api/v1/auth/register` (`201 Created` / `400` / `409`) |
| **UI** | Registration page (`Card`, `Input`, `Button`, `Alert`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `SF-01`, `SF-04`, `SF-07`, `SF-08`, `D1` |
| **Acceptance criteria** | 1. Rejects missing/invalid email or weak password with `ValidationProblemDetails`. 2. Rejects duplicate email cleanly (`409 Conflict`) without exposing internal details. 3. Stores password only as a strong cryptographic hash; response DTO excludes `PasswordHash`. 4. Rate-limited against registration abuse. |

### `M1-F02` — User Login, Session Refresh & Logout *(Governed by `D1` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F02` |
| **Feature name** | User Login, Session Refresh & Logout |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Public / Authenticated User |
| **Description** | Authenticates an active global `User`, issues access credentials per the approved auth mechanism, supports `/me` identity retrieval, and revokes/clears session on logout. |
| **Entities** | Owned: `User`, `RefreshToken` (`D1`, approved in `physical-database-schema.md`) |
| **API** | `POST /api/v1/auth/login`, `POST /api/v1/auth/logout`, `GET /api/v1/auth/me` *(optional `POST /api/v1/auth/refresh` `[Proposal]`)* |
| **UI** | Login page (`Card`, `Input`, `Button`, `Alert`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F01`, `SF-02`, `SF-04`, `SF-07`, `SF-08`, `D1` |
| **Acceptance criteria** | 1. Valid credentials for an `Active` user return authenticated session/tokens and user summary. 2. Invalid credentials return generic `401 Unauthorized` without indicating whether the email exists. 3. Suspended/disabled accounts are denied login with `403 Forbidden`. 4. Logout invalidates/clears credentials and blocks subsequent protected calls. |

### `M1-F03` — User Profile & Password Change

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F03` |
| **Feature name** | User Profile & Password Change |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Authenticated User (Owner / Admin / Staff) |
| **Description** | Enables signed-in users to view/update their global full name and change their password after verifying their current password. |
| **Entities** | Owned: `User` |
| **API** | `GET /api/v1/users/me`, `PUT /api/v1/users/me`, `POST /api/v1/users/me/change-password` |
| **UI** | Account profile settings page (`PageHeader`, `Card`, `Input`, `Button`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F02` |
| **Acceptance criteria** | 1. Updates only the authenticated principal's `User` record (ignores any user ID in body). 2. Password change requires current password verification and rejects mismatch with `400`. 3. Updated name immediately reflects in `AppHeader` and member listings. |

### `M1-F04` — Business Workspace Creation

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F04` |
| **Feature name** | Business Workspace Creation |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Authenticated User |
| **Description** | Creates a new `Business` workspace (`Name`, `Slug`, `TimeZone`, `Currency`; `BusinessType` omitted from MVP per `Q12`) and transactionally creates an `Active` `Owner` `BusinessMembership` for the creator. |
| **Entities** | Owned: `Business`, `BusinessMembership` |
| **API** | `POST /api/v1/businesses` (`201 Created` + `Location`) |
| **UI** | Onboarding / Create Business modal or page (`Card`, `Input`, `Select`, `Button`, `Alert`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F02`, `SF-01`, `SF-04`, `D10` |
| **Acceptance criteria** | 1. Validates valid IANA `TimeZone`, valid ISO 4217 `Currency` (`LKR` only enabled in MVP app config per `D6`), and globally unique lowercase immutable `Slug` (`a–z`, `0–9`, `-`; no leading/trailing/consecutive hyphens; rejects reserved system routes and duplicate slugs with `400`/`409` per `D10`). 2. Atomically inserts `Business` and `BusinessMembership(Role=Owner, Status=Active)` for the current user. 3. Never accepts `OwnerUserId` from the request body. 4. New business immediately appears in the user's workspace list. |

### `M1-F05` — Accessible Workspaces Listing & Workspace Switching

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F05` |
| **Feature name** | Accessible Workspaces Listing & Workspace Switching |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Lists all businesses where the authenticated user holds an `Active` `BusinessMembership` (with role) so the frontend can auto-enter a single workspace or let multi-business users switch workspaces via `WorkspaceSwitcher`. |
| **Entities** | Owned: `Business`, `BusinessMembership` |
| **API** | `GET /api/v1/businesses` (returns user's active memberships + business summary) |
| **UI** | Workspace selector page & sidebar/header `WorkspaceSwitcher` — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-02`, `SF-08` |
| **Acceptance criteria** | 1. Returns only businesses with an `active` membership for the current user (excludes `suspended`/`revoked` per `Q3`/`Q14`). 2. Switching workspace updates route/API `{businessId}` context and clears stale cached state from the previous business. 3. Single-workspace users bypass manual selection and land directly on their dashboard. |

### `M1-F06` — Business Core Profile Management

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F06` |
| **Feature name** | Business Core Profile Management |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Owner / Admin (read for Staff) |
| **Description** | Views and updates core `Business` workspace identity fields (`Name`, `TimeZone`, `Currency`; `BusinessType` and optional contact/address fields are omitted from MVP per approved `Q12`). Distinct from M5 operational `BusinessSetting`; `Slug` is immutable in MVP (`D10`) and excluded from update contracts. |
| **Entities** | Owned: `Business`, `BusinessMembership`; Emits audit event to M5 (`BusinessAuditLog`) |
| **API** | `GET /api/v1/businesses/{businessId}`, `PUT /api/v1/businesses/{businessId}` |
| **UI** | Business Profile tab inside Settings (`Tabs`, `Card`, `Input`, `Select`, `Button`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-06`, `D2`, `D6`, `D10` |
| **Acceptance criteria** | 1. Requires `Owner` (or permitted `Admin`) membership in `{businessId}`; `Staff` receives `403` on `PUT`. 2. Validates IANA `TimeZone`, ISO `Currency` (`LKR` in MVP config), and rejects/ignores attempts to mutate immutable `Slug`. 3. Emits an audit event when core workspace identity changes. |

### `M1-F07` — Business Members & Role Management

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F07` |
| **Feature name** | Business Members & Role Management |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Owner / Admin |
| **Description** | Lists workspace members with roles (`Owner`, `Admin`, `Staff`) and statuses (`active`, `suspended`, `revoked`; no `invited` membership status per approved `Q3`/`Q14` because `business_invitations` owns pending invitations), lets Owners transfer ownership or promote/demote roles (including adding additional Owners), and lets Owners/Admins manage ordinary `Admin`/`Staff` memberships (`D2`). |
| **Entities** | Owned: `BusinessMembership`, `User`; Emits audit event to M5 (`BusinessAuditLog`) |
| **API** | `GET /api/v1/businesses/{businessId}/members`, `PATCH /api/v1/businesses/{businessId}/members/{membershipId}`, `DELETE /api/v1/businesses/{businessId}/members/{membershipId}` |
| **UI** | Team / Workspace Members page (`DataTable`, `Badge`, `DropdownMenu`, `Modal`, `ConfirmationDialog`, `Pagination`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-05`, `SF-06`, `D2` |
| **Acceptance criteria** | 1. Supports multiple concurrent `Active` `Owner` memberships for one business. 2. Prevents demoting, suspending, or removing the **last active `Owner`** (`400`/`409`). 3. Non-Owner (`Admin`) cannot transfer ownership or modify/remove `Owner` roles (`403`). 4. Revoked memberships immediately lose access on their next request, including through existing active JWT sessions (`D2`), while retaining the single `(business_id, user_id)` row and clearing `revoked_at` upon reactivation (`Q3`, `Q14`). |

### `M1-F08` — Workspace Member & Staff Account Invitation

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F08` |
| **Feature name** | Workspace Member & Staff Account Invitation |
| **Priority** | MVP |
| **Owner** | Mohamed H (M1) *(Joint workflow with M3 for optional `StaffMember` linking)* |
| **User roles** | Owner / Admin (invite), Public / Authenticated User (accept) |
| **Description** | Invites a user by email to join a business with a role and optional `staffMemberId` link. Supports existing users accepting directly and new users registering via the invitation token. |
| **Entities** | Owned: `BusinessInvitation`, `BusinessMembership`, `User` (`Q14`, approved in `physical-database-schema.md`); Dependent: `StaffMember` (M3 via Application contract) |
| **API** | `POST /api/v1/businesses/{businessId}/members/invitations`, `POST /api/v1/invitations/accept` |
| **UI** | Invite Member modal (`Modal`, `Input`, `Select`) & Accept Invitation page (`Card`, `Button`, `Alert`) — `[Needs Design / Addition]` |
| **Dependencies** | `M1-F01`, `M1-F07`, `M3-F03` (optional staff linking), `M4-F01` (email delivery), `SF-06` |
| **Acceptance criteria** | 1. Invitation token is single-use, time-limited, and stored hashed (never logged or committed). 2. If `staffMemberId` is supplied, validates that the `StaffMember` belongs to `{businessId}` and is not already linked to another user. 3. Accepting creates/activates `BusinessMembership` and atomically links `StaffMember.UserId` if specified. 4. Duplicate active `(UserId, BusinessId)` membership is rejected (`409`). |

### `M1-F09` — Password Reset / Recovery Flow `[Proposal]`

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F09` |
| **Feature name** | Password Reset / Recovery Flow |
| **Priority** | Post-MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Public |
| **Description** | Sends a time-limited single-use password reset link via M4 email delivery and allows resetting a forgotten password. |
| **Entities** | Owned: `User` *(+ proposed password-reset token record `[Proposal]`)* |
| **API** | `POST /api/v1/auth/forgot-password`, `POST /api/v1/auth/reset-password` |
| **UI** | Forgot Password & Reset Password pages — `[Verify in 31-screen Figma]` / `[Deferred]` |
| **Dependencies** | `M1-F01`, `M4-F01` |
| **Acceptance criteria** | Post-MVP (must not leak whether an email exists; token expires and invalidates after single use). |

### `M1-F10` — Platform Administrator Oversight `[Proposal]`

| Field | Specification |
|---|---|
| **Feature ID** | `M1-F10` |
| **Feature name** | Platform Administrator Oversight |
| **Priority** | Post-MVP |
| **Owner** | Mohamed H (M1) |
| **User roles** | Platform Admin |
| **Description** | Separate platform-level console (isolated from `BusinessMembership`) to inspect platform health, list registered businesses, and suspend abusive tenants. |
| **Entities** | Owned: `Business`, `User` |
| **API** | `GET /api/v1/platform/businesses`, `PATCH /api/v1/platform/businesses/{businessId}/status` |
| **UI** | Platform Admin Businesses view — `[Deferred]` |
| **Dependencies** | `M1-F04`, separate platform-admin authorization decision |
| **Acceptance criteria** | Post-MVP (ordinary business `Owner` role must receive `403` on platform routes). |

**Module 1 Out of Scope (v1):** External OAuth/SSO (Google/Microsoft/SAML), MFA/TOTP, multi-business SaaS billing/subscriptions, custom user-defined RBAC role builders.

---

## 3. Module 2 — Booking Engine & Appointment Management

**Owner:** Aakil MPM · **Backend Namespace:** `Booking` · **Owned Entities:** `Appointment`, `AppointmentService`, `AppointmentResource`  
**Totals:** **9 MVP features**, **3 Post-MVP features** (**12 total**)

### `M2-F01` — Public Booking Service & Optional Staff Selection

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F01` |
| **Feature name** | Public Booking Service & Optional Staff Selection |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) *(consumes M3 public service/staff read contracts)* |
| **User roles** | Public |
| **Description** | Multi-step public booking UI where a guest or customer selects one or more active services for a business and optionally picks a preferred eligible staff member per service (or "Any available staff"). |
| **Entities** | Dependent (read-only via M3/M1): `Business`, `Service`, `StaffMember`, `StaffService` |
| **API** | Consumes `GET /api/v1/public/businesses/{businessId}/services` (M3) & `GET /api/v1/public/businesses/{businessId}/staff?serviceId=...` (M3) |
| **UI** | Public booking wizard Step 1–2 (`ServiceCard`, `StaffCard`, `BookingSummary`, `EmptyState`, `LoadingState`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `M3-F01`, `M3-F03`, `M3-F04`, `D10` |
| **Acceptance criteria** | 1. Allows selecting 1 or more active services from the target business only. 2. Only eligible active staff (`StaffService`) appear for each selected service, and selecting no staff ("Any available") is permitted per service. 3. Never exposes private staff fields (`Email`, `Phone`, `UserId`). 4. Displays prices in the business's configured currency. |

### `M2-F02` — Multi-Service Availability Calculation & Time-Slot Lookup *(Governed by `D3` & `D5` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F02` |
| **Feature name** | Availability Calculation & Time-Slot Lookup |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Public / Owner / Admin / Staff |
| **Description** | Computes bookable start time slots for a business-local `YYYY-MM-DD` date and an ordered list of selected services — each with an optional `staffMemberId` or `null` ("Any available") — using sequential service execution while respecting `Business.TimeZone`, operating hours/holidays (`M5-F05`), booking lead-time/advance-window/slot-interval settings (`M5-F04`), `StaffSchedule`, `StaffAvailabilityException`, and active `AppointmentService` reservations. |
| **Entities** | Owned (read): `Appointment`, `AppointmentService`; Dependent (read via M1/M3/M5): `Business`, `Service`, `StaffMember`, `StaffService`, `StaffSchedule`, `StaffAvailabilityException`, `BusinessSetting`, operating hours/holidays |
| **API** | `POST /api/v1/public/businesses/{businessId}/availability/query` & authenticated `POST /api/v1/businesses/{businessId}/availability/query` (`200 OK`, see Section 7 contract) |
| **UI** | Public & internal slot picker (`TimeSlot` grid, `LoadingState`, `EmptyState`, `Alert` + Date picker `[Needs Design / Addition]`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F01`, `M3-F05`, `M3-F06`, `M5-F04`, `M5-F05`, `D3`, `D5` |
| **Acceptance criteria** | 1. Accepts multiple ordered `{ serviceId, staffMemberId }` items (with `staffMemberId: null` for any available) and interprets `date` (`YYYY-MM-DD`) strictly in `Business.TimeZone`, returning UTC `startsAtUtc`/`endsAtUtc` + `businessTimeZoneId`. 2. Excludes past times, lead-time violations, outside operating hours, holidays, staff leave exceptions, and overlapping active `AppointmentService` windows. 3. Evaluates every sequential segment against its explicit staff member or eligible staff pool without allowing total duration to run past closing/shift end. 4. Returns `slots: []` cleanly (`200 OK`) when unavailable without exposing other customers' bookings. |

### `M2-F03` — Public Multi-Service Guest & Customer Booking Creation *(Governed by `D5`, `D6`, `D7` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F03` |
| **Feature name** | Public Multi-Service Guest & Customer Booking Creation |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Public |
| **Description** | Creates an `Appointment` with one or more `AppointmentService` snapshot lines for a guest (no login required) or authenticated user, resolving/creating `BusinessCustomer` via M3, re-validating sequential availability transactionally to prevent double booking, and returning a public-safe confirmation DTO. |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Dependent: `Business` (M1), `Service`/`StaffMember`/`StaffService`/`BusinessCustomer` (M3 via Application contract), `BusinessSetting` (M5) |
| **API** | `POST /api/v1/public/businesses/{businessId}/appointments` (`201 Created` / `400` / `409 Conflict` / `429`) |
| **UI** | Public guest details, `BookingSummary` review, and confirmation screen (`Input`, `Textarea`, `BookingSummary`, `Button` loading, `Alert`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F02`, `M3-F07` (lookup/create contract), `M5-F04`, `SF-06`, `SF-07`, `D5`, `D6`, `D7` |
| **Acceptance criteria** | 1. Rejects empty `services`, inactive services, or cross-business/ineligible `staffMemberId` with `400`/`404`. 2. Server calculates authoritative sequential windows, `EndsAtUtc`, per-line `ServiceNameSnapshot`, `DurationMinutesSnapshot`, `UnitPriceSnapshot`, and total in `Appointment.Currency` (`D6`, `Q6`); client-submitted prices/totals/status are ignored. 3. Acquires sorted `StaffMember` `SELECT ... FOR UPDATE` locks, revalidates sequential availability inside the transaction (`D5`), persists a concrete `StaffMemberId` (`NOT NULL` per approved `Q4`), sets `BookingSource = public_booking` server-side (`Q17`), and returns `409 Conflict` only when post-lock revalidation confirms the slot was taken concurrently. 4. Works without authentication: matches/creates `BusinessCustomer` (`UserId = null`) via normalized email without overwriting existing `FullName`/`Phone` (`D7`), and emits `AppointmentCreated`. |

### `M2-F04` — Internal Staff-Created Booking (Walk-In / Phone)

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F04` |
| **Feature name** | Internal Staff-Created Booking |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Allows authenticated business staff to create multi-service appointments on behalf of an existing `BusinessCustomer` or a new walk-in/phone customer (where email may be omitted), setting `BookingSource` appropriately. |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Dependent: `BusinessCustomer`, `Service`, `StaffMember`, `StaffService` (M3) |
| **API** | `POST /api/v1/businesses/{businessId}/appointments` (`201 Created` / `400` / `409`) |
| **UI** | New Appointment modal/page (`Select`, `Input`, `TimeSlot`, `BookingSummary`, `Button`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F02`, `M2-F03`, `M3-F07`, `SF-03`, `D7` |
| **Acceptance criteria** | 1. Enforces active business membership and booking creation permission (`403` if unauthorized). 2. Allows selecting an existing `BusinessCustomer` in `{businessId}` or creating one with name + optional email/phone (deduplicating normalized non-null email without overwriting `FullName`/`Phone` per `D7`). 3. Enforces the same transactional snapshot, sorted `StaffMember` `SELECT ... FOR UPDATE` locking, post-lock revalidation (`409 Conflict`), concrete `StaffMemberId` persistence (`NOT NULL` per approved `Q4`), and server-set `BookingSource = internal_staff` (`Q17`) as public booking (`D5`). 4. Allows specifying preferred staff or "Any available" in the request. |

### `M2-F05` — Appointment Listing, Filtering & Sorting

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F05` |
| **Feature name** | Appointment Listing, Filtering & Sorting |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Paginated appointment management view supporting filters by status, date range (`startDate`/`endDate`), assigned staff member, and customer search, plus whitelisted sorting (`startsAtUtc`, `createdAtUtc`). |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Dependent: `BusinessCustomer`, `StaffMember` (M3) |
| **API** | `GET /api/v1/businesses/{businessId}/appointments?page=1&pageSize=20&status=...&startDate=...&endDate=...&staffMemberId=...&sortBy=startsAtUtc&sortDirection=asc` |
| **UI** | Appointments page with card/table toggle (`PageHeader`, `DataTable`, `AppointmentCard`, `AppointmentStatus`, `Pagination`, `Select`, `Input`, `EmptyState`, `LoadingState`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F03`, `SF-03`, `SF-05`, `D4` |
| **Acceptance criteria** | 1. Returns standard `{ items, page, pageSize, totalCount, totalPages }` strictly scoped to `{businessId}`. 2. Rejects invalid date ranges (`startDate > endDate`) or non-whitelisted `sortBy` values with `400`. 3. Each item includes multi-service summary snapshots and optional staff names without leaking other businesses' data. 4. Deterministic secondary sort by `Id` prevents unstable pagination. |

### `M2-F06` — Appointment Detail View

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F06` |
| **Feature name** | Appointment Detail View |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Displays full appointment details: customer profile summary, UTC/business-local schedule, each `AppointmentService` snapshot (name, duration, unit price, assigned staff), notes, `Appointment.Status`, and linked aggregate payment summary from M4. |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Dependent: `BusinessCustomer`, `StaffMember` (M3), aggregate `Payment` summary (M4 read contract) |
| **API** | `GET /api/v1/businesses/{businessId}/appointments/{appointmentId}` (`200 OK` / `404`) |
| **UI** | Appointment detail page/drawer (`PageHeader`, `AppointmentStatus`, `BookingSummary`, `PaymentSummary`, `Card`, `Button`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F05`, `M4-F04` (read summary contract) |
| **Acceptance criteria** | 1. Returns `404 Not Found` if `{appointmentId}` does not exist or belongs to another business. 2. Displays booking-time service snapshots even if the catalog `Service` was subsequently edited or deactivated. 3. Displays `AppointmentStatus` separately from M4 `PaymentSummary` aggregate payment status. |

### `M2-F07` — Appointment Status Lifecycle Management *(Governed by `D2` & `D4` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F07` |
| **Feature name** | Appointment Status Lifecycle Management |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Transitions appointments across valid lifecycle states (`Pending`, `Confirmed`, `Completed`, `NoShow` — with `Cancelled` handled via `M2-F09`) and allows assigning/updating optional staff on pending/confirmed service lines. |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Emits events to M4/M5 |
| **API** | `POST /api/v1/businesses/{businessId}/appointments/{appointmentId}/confirm`, `.../complete`, `.../no-show` *(or single validated transition action `[Proposal]`)*; `PATCH /api/v1/businesses/{businessId}/appointments/{appointmentId}/staff` |
| **UI** | Status actions inside `AppointmentCard` / Appointment Detail (`Button`, `DropdownMenu`, `ConfirmationDialog`, `AppointmentStatus`, `Toast`) — `[Needs Design / Addition]` |
| **Dependencies** | `M2-F06`, `SF-03`, `SF-06`, `D2`, `D4` |
| **Acceptance criteria** | 1. Enforces Domain state-transition rules (e.g., cannot mark a `Cancelled` appointment `Completed`; rejects invalid transitions with `409`/`400`). 2. Staff reassignment verifies same-business staff eligibility (`StaffService`) and conflict checks. 3. Emits status-change/audit events without mutating historical price snapshots or payment records. |

### `M2-F08` — Appointment Rescheduling

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F08` |
| **Feature name** | Appointment Rescheduling |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Moves an active (`Pending`/`Confirmed`) appointment to a new `newStartsAtUtc`, recalculating `EndsAtUtc` and per-service windows on the server under concurrency validation, and emitting `AppointmentRescheduled`. |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Dependent: `StaffSchedule`, `StaffAvailabilityException` (M3), operating hours (`M5-F05`) |
| **API** | `POST /api/v1/businesses/{businessId}/appointments/{appointmentId}/reschedule` (`200 OK` / `400` / `409`) |
| **UI** | Reschedule modal/flow (`Modal`, `TimeSlot`, `Textarea` for reason, `Button`, `Alert`, `Toast`) — `[Needs Design / Addition]` |
| **Dependencies** | `M2-F02`, `M2-F06`, `SF-06`, `D5` |
| **Acceptance criteria** | 1. Rejects rescheduling of `Completed`, `Cancelled`, or `NoShow` appointments (`409`). 2. Ignores any client-supplied end time; recalculates sequential service intervals server-side. 3. Excludes the appointment's own current reservation during conflict checking, returns `409` if the target slot conflicts with another booking/leave, and emits `AppointmentRescheduled`. |

### `M2-F09` — Appointment Cancellation

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F09` |
| **Feature name** | Appointment Cancellation |
| **Priority** | MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Cancels an active appointment with an optional reason, immediately releasing reserved staff slots for future availability queries and emitting `AppointmentCancelled` for M4 notifications and M5 audit logs. |
| **Entities** | Owned: `Appointment`; Emits `AppointmentCancelled` to M4 & M5 |
| **API** | `POST /api/v1/businesses/{businessId}/appointments/{appointmentId}/cancel` (`200 OK` / `409`) |
| **UI** | Cancel dialog from `AppointmentCard` / Detail (`ConfirmationDialog`, `Textarea`, `Toast`) — `[Needs Design / Addition]` |
| **Dependencies** | `M2-F06`, `SF-06` |
| **Acceptance criteria** | 1. Rejects cancelling already `Completed` or `Cancelled` appointments (`409`). 2. Updates `Status` to `Cancelled` and frees the time window so `M2-F02` immediately offers the slot again. 3. Preserves the appointment and its `AppointmentService` snapshots (never physically deletes history) and does not alter `Payment` records automatically. 4. Emits `AppointmentCancelled` without invoking email/payment providers directly. |

### `M2-F10` — Resource-Aware Availability & Reservation

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F10` |
| **Feature name** | Resource-Aware Availability & Reservation |
| **Priority** | Post-MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Public / Owner / Admin / Staff |
| **Description** | Reserves `BusinessResource` items (`AppointmentResource`) during booking/rescheduling and validates resource capacity limits in `M2-F02`. |
| **Entities** | Owned: `AppointmentResource`; Dependent: `BusinessResource` (M3) |
| **API** | Extends `M2-F02`, `M2-F03`, `M2-F04`, `M2-F08` contracts |
| **UI** | Resource badge/selector in internal booking & detail views — `[Deferred]` |
| **Dependencies** | `M2-F02`, `M2-F03`, `M3-F09` |
| **Acceptance criteria** | Post-MVP (must enforce same-business resource ownership and concurrent capacity checks). |

### `M2-F11` — Public Self-Service Booking Lookup, Reschedule & Cancel `[Proposal]`

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F11` |
| **Feature name** | Public Self-Service Booking Management |
| **Priority** | Post-MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Public (via signed booking management token) |
| **Description** | Allows guest customers to view, reschedule, or cancel their booking via a signed link emailed in confirmation notifications, subject to business cancellation window rules (`M5-F04`). |
| **Entities** | Owned: `Appointment`, `AppointmentService`; Dependent: `BusinessSetting` (M5) |
| **API** | `GET/POST /api/v1/public/appointments/{manageToken}/...` |
| **UI** | Public Booking Manage page — `[Deferred]` |
| **Dependencies** | `M2-F08`, `M2-F09`, `M4-F01`, `M5-F04` |
| **Acceptance criteria** | Post-MVP. |

### `M2-F12` — Interactive Calendar (Day / Week) Schedule View

| Field | Specification |
|---|---|
| **Feature ID** | `M2-F12` |
| **Feature name** | Interactive Calendar Schedule View |
| **Priority** | Post-MVP |
| **Owner** | Aakil MPM (M2) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Visual day/week calendar timeline grouped by staff member on top of `M2-F05` appointment queries. |
| **Entities** | Owned: `Appointment`, `AppointmentService` |
| **API** | Uses `M2-F05` (`GET .../appointments?startDate=...&endDate=...`) |
| **UI** | Calendar grid screen (requires dedicated calendar component beyond Task 7) — `[Deferred]` |
| **Dependencies** | `M2-F05`, `M3-F05` |
| **Acceptance criteria** | Post-MVP. |

**Module 2 Out of Scope (v1):** Recurring/series bookings, parallel/overlapping multi-service scheduling, group class multi-attendee seats, waitlists, automated travel-time buffers.

---

## 4. Module 3 — Services, Staff & Resources

**Owner:** Gonamadawaththa PM · **Backend Namespace:** `ResourceManagement` · **Owned Entities:** `Service`, `StaffMember`, `StaffService`, `StaffSchedule`, `StaffAvailabilityException`, `BusinessResource`, `BusinessCustomer`  
**Totals:** **7 MVP features**, **2 Post-MVP features** (**9 total**)

### `M3-F01` — Service Catalogue CRUD & Activation

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F01` |
| **Feature name** | Service Catalogue CRUD & Activation |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin (manage), Staff (read), Public (read active via public endpoint) |
| **Description** | Creates, lists (paginated), edits, and activates/deactivates business services (`Name`, `Description`, `DurationMinutes`, `Price`, `IsActive`) using the business's configured currency, plus exposes the public-safe active service catalogue endpoint. |
| **Entities** | Owned: `Service`; Dependent: `Business` (M1 for `Currency`) |
| **API** | `GET/POST /api/v1/businesses/{businessId}/services`, `GET/PUT/DELETE /api/v1/businesses/{businessId}/services/{serviceId}`, `PATCH .../services/{serviceId}/status`, `GET /api/v1/public/businesses/{businessId}/services` |
| **UI** | Services catalogue (`PageHeader`, `ServiceCard`, `DataTable`, `Modal`, `ConfirmationDialog`, `Pagination`, `EmptyState`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-05`, `D6`, `D8` |
| **Acceptance criteria** | 1. Validates `DurationMinutes > 0`, `Price >= 0` (`decimal`), and non-empty `Name`. 2. Deactivating/deleting a service referenced by historical `AppointmentService` records performs soft deactivation (`IsActive = false`) and preserves historical snapshots. 3. Public endpoint returns only `IsActive = true` services for `{businessId}` without internal metadata. 4. Cross-business `serviceId` returns `404`. |

### `M3-F02` — Service Categorization & Filtering `[Proposal — ERD field/table pending physical schema sign-off]`

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F02` |
| **Feature name** | Service Categorization & Filtering |
| **Priority** | Post-MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin / Staff / Public |
| **Description** | Groups and filters catalog services by category (requires deciding between a nullable `Service.Category` string vs. a `ServiceCategory` entity). |
| **Entities** | Owned: `Service` *(+ proposed `ServiceCategory` `[Proposal]`)* |
| **API** | `GET/POST /api/v1/businesses/{businessId}/service-categories` or `?category=` filter |
| **UI** | Category filter pills/select on Services page & public booking (`Select`, `Tabs`, `ServiceCard`) — `[Needs Design / Addition]` / `[Deferred]` |
| **Dependencies** | `M3-F01`, ERD update decision |
| **Acceptance criteria** | Post-MVP. |

### `M3-F03` — Staff Profile Management (No Login Required)

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F03` |
| **Feature name** | Staff Profile Management |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin (manage), Staff (read), Public (read public-safe names/titles via public endpoint) |
| **Description** | Creates, lists, updates, and deactivates business-scoped `StaffMember` profiles (`FullName`, optional `JobTitle`, `Email`, `Phone`, `IsActive`) without requiring a global `User` account or login credentials. |
| **Entities** | Owned: `StaffMember`; Optional link: `User` (M1, nullable `UserId`) |
| **API** | `GET/POST /api/v1/businesses/{businessId}/staff`, `GET/PUT/DELETE /api/v1/businesses/{businessId}/staff/{staffMemberId}`, `GET /api/v1/public/businesses/{businessId}/staff` |
| **UI** | Staff directory & Add/Edit modal (`PageHeader`, `StaffCard`, `Modal`, `ConfirmationDialog`, `Pagination`, `EmptyState`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-05`, `D8` |
| **Acceptance criteria** | 1. Creates valid `StaffMember` records when `Email`, `Phone`, and `UserId` are all null. 2. Public staff endpoint returns only active staff (`id`, `fullName`, `jobTitle`) and never returns `email`, `phone`, or `userId`. 3. Deactivating a staff member prevents new bookings while preserving historical appointment references. 4. Supports triggering `M1-F08` "Invite to Workspace" from a staff profile when login access is desired. |

### `M3-F04` — Staff-to-Service Assignments

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F04` |
| **Feature name** | Staff-to-Service Assignments |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin |
| **Description** | Assigns which services each `StaffMember` is qualified to perform (`StaffService`), enforced during booking validation and availability lookups. |
| **Entities** | Owned: `StaffService`, `StaffMember`, `Service` |
| **API** | `GET/PUT /api/v1/businesses/{businessId}/staff/{staffMemberId}/services` |
| **UI** | Assigned Services tab/modal on Staff profile (`Tabs`, `Checkbox`, `Button`, `Badge`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M3-F01`, `M3-F03` |
| **Acceptance criteria** | 1. Rejects any `serviceId` not owned by `{businessId}` (`400`/`404`). 2. Replaces/updates `StaffService` pairs idempotently without duplicate rows. 3. Immediately reflected in `M2-F01` eligible staff lists and `M2-F02` availability queries. |

### `M3-F05` — Recurring Staff Weekly Schedules

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F05` |
| **Feature name** | Recurring Staff Weekly Schedules |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin (manage), Staff (view own) |
| **Description** | Configures weekly recurring shifts (`DayOfWeek`, local `StartTime`, `EndTime`, optional `EffectiveFrom`/`EffectiveTo`) for a staff member, interpreted in `Business.TimeZone`. |
| **Entities** | Owned: `StaffSchedule`, `StaffMember`; Dependent: `Business` (M1 for `TimeZone`) |
| **API** | `GET/PUT /api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules` |
| **UI** | Staff Working Hours tab (`Tabs`, `Card`, `Select`, `Input`, `Checkbox`, `Button`, `Alert`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M3-F03`, `SF-03` |
| **Acceptance criteria** | 1. Rejects intervals where `EndTime <= StartTime` or overlapping shifts on the same weekday (`400`). 2. Persists local clock times (`TIME`) without converting to UTC offsets, preserving correctness across DST changes. 3. Changes immediately affect `M2-F02` availability computation for future dates. |

### `M3-F06` — Staff Availability Exceptions & Time Off

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F06` |
| **Feature name** | Staff Availability Exceptions & Time Off |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin (manage), Staff (view/request own) |
| **Description** | Records dated overrides to a staff member's recurring schedule (`StartAt`, `EndAt` UTC, `ExceptionType` such as Leave/Blocked or Extra Availability, optional `Reason`). |
| **Entities** | Owned: `StaffAvailabilityException`, `StaffMember` |
| **API** | `GET/POST /api/v1/businesses/{businessId}/staff/{staffMemberId}/exceptions`, `DELETE /api/v1/businesses/{businessId}/staff/{staffMemberId}/exceptions/{exceptionId}` |
| **UI** | Staff Time Off / Exceptions tab (`Tabs`, `DataTable`, `Modal`, `Input`, `Select`, `Textarea`, `ConfirmationDialog`) — `[Needs Design / Addition]` |
| **Dependencies** | `M3-F05`, `SF-03` |
| **Acceptance criteria** | 1. Validates `EndAt > StartAt` and explicit UTC offset timestamps (`400`). 2. Leave/Blocked exceptions immediately suppress matching slots in `M2-F02`. 3. Deleting an exception restores underlying `StaffSchedule` availability. |

### `M3-F07` — Business Customer Directory & Profile Management

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F07` |
| **Feature name** | Business Customer Directory & Profile Management |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin / Staff *(assigned appointments only per `D2`)* |
| **Description** | Manages business-specific `BusinessCustomer` records (`FullName`, optional `Email` / `NormalizedEmail`, `Phone`, `Notes`, nullable `UserId`), supporting both guest and registered customers, plus exposes an internal Application-layer lookup/create service consumed by M2 during booking. |
| **Entities** | Owned: `BusinessCustomer`; Optional link: `User` (M1) |
| **API** | `GET/POST /api/v1/businesses/{businessId}/customers`, `GET/PUT /api/v1/businesses/{businessId}/customers/{customerId}` |
| **UI** | Customers directory & detail/edit modal (`PageHeader`, `DataTable`, `Pagination`, `Modal`, `Input`, `Textarea`, `EmptyState`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-05`, `D2`, `D7` |
| **Acceptance criteria** | 1. Strictly isolates customer profiles and notes per `{businessId}`; cross-business lookups return `404` (`D8`), and `Staff` callers may access only customer data required for their assigned appointments (`D2`, no general customer directory browsing). 2. Allows creating/updating guest profiles with `UserId = null` and optional `Email`/`Phone`. 3. Supports search by name/email/phone for authorized `Owner`/`Admin` callers with standard pagination. 4. Internal Application contract safely resolves or creates a `BusinessCustomer` for M2 bookings via trimmed lowercase `NormalizedEmail` partial unique index without overwriting `FullName`/`Phone` (`D7`). |

### `M3-F08` — Customer Appointment History View

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F08` |
| **Feature name** | Customer Appointment History View |
| **Priority** | MVP |
| **Owner** | Gonamadawaththa PM (M3) *(reads M2 appointment query contract)* |
| **User roles** | Owner / Admin / Staff *(assigned appointments only per `D2`)* |
| **Description** | Displays a paginated list of past and upcoming appointments for a selected `BusinessCustomer` inside the customer detail page. |
| **Entities** | Owned: `BusinessCustomer`; Dependent (read via M2): `Appointment`, `AppointmentService` |
| **API** | `GET /api/v1/businesses/{businessId}/customers/{customerId}/appointments` (or `GET .../appointments?customerId=...` via M2 contract) |
| **UI** | Customer Detail view (`PageHeader`, `Card`, `AppointmentCard`, `AppointmentStatus`, `Pagination`, `EmptyState`) — `[Needs Design / Addition]` |
| **Dependencies** | `M3-F07`, `M2-F05` |
| **Acceptance criteria** | 1. Returns only appointments matching both `{businessId}` and `{customerId}`. 2. Preserves booking-time service snapshots and displays appointment status clearly. 3. Shows `EmptyState` for customers with no bookings yet. |

### `M3-F09` — Business Resource & Capacity Management

| Field | Specification |
|---|---|
| **Feature ID** | `M3-F09` |
| **Feature name** | Business Resource & Capacity Management |
| **Priority** | Post-MVP |
| **Owner** | Gonamadawaththa PM (M3) |
| **User roles** | Owner / Admin |
| **Description** | Manages reservable rooms, chairs, machines, and equipment (`BusinessResource`: `Name`, `ResourceType`, `Capacity`, `IsActive`) to pair with `M2-F10`. |
| **Entities** | Owned: `BusinessResource` |
| **API** | `GET/POST /api/v1/businesses/{businessId}/resources`, `PUT/DELETE /api/v1/businesses/{businessId}/resources/{resourceId}` |
| **UI** | Resources page (`DataTable`, `Modal`, `Badge`) — `[Deferred]` |
| **Dependencies** | `M1-F04`, `SF-03` (pairs with `M2-F10`) |
| **Acceptance criteria** | Post-MVP (requires `Capacity >= 1` and business scoping). |

**Module 3 Out of Scope (v1):** Staff payroll/commissions, shift-swap approval workflows, retail product inventory, cross-business shared customer profiles.

---

## 5. Module 4 — Notifications, Payments & External Integrations

**Owner:** Munasingha LALK · **Backend Namespace:** `Integrations` · **Owned Entities:** `Payment`, `Refund`, `Notification`, `ExternalIntegration`, `WebhookEvent`

**Totals:** **6 MVP features**, **4 Post-MVP features** (**10 total**)

> **Critical MVP Scope Boundary:** In MVP, Module 4 delivers **transactional email notifications** (confirmations, reschedules, cancellations, scheduled reminders) and **manual/offline payment, deposit, balance, and refund recording** backed by the `Payment` and `Refund` (`D9`) entities and the two-tier payment status model (Section 8). **Live online payment gateway checkout (`ExternalIntegration`) and provider webhook verification (`WebhookEvent`) are classified as Post-MVP** to keep MVP safe, testable, and achievable without external merchant-account bottlenecks.

### `M4-F01` — Transactional Email Notifications (Booking Confirmation, Reschedule & Cancellation)

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F01` |
| **Feature name** | Transactional Email Notifications |
| **Priority** | MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | System (triggered by M2/M1 events), Business Customer / User (recipient) |
| **Description** | Subscribes to M2 (`AppointmentCreated`, `AppointmentRescheduled`, `AppointmentCancelled`) and M1 (`MemberInvited`) events, checks notification settings (`M5-F04`), creates `Notification` records, and dispatches transactional emails via configurable SMTP/email provider (e.g., Mailpit in local Docker Compose) formatting timestamps in `Business.TimeZone`. |
| **Entities** | Owned: `Notification`; Dependent (read via M1/M2/M3/M5): `Business`, `Appointment`, `BusinessCustomer`, `User`, `BusinessSetting` |
| **API** | Internal event handlers (`SF-06`); manual resend exposed via `M4-F03` |
| **UI** | Email template rendering (backend) + delivery log surfaced in `M4-F03` — `[Needs Design / Addition]` |
| **Dependencies** | `SF-06`, `M2-F03`, `M2-F08`, `M2-F09`, `M5-F04` |
| **Acceptance criteria** | 1. Creates a `Notification` row with `Channel=Email`, `Status` (`Pending` → `Sent` or `Failed`), and `SentAt` UTC on delivery. 2. Skips gracefully without failing the parent booking when a walk-in customer has no email address or notifications are disabled in `M5-F04`. 3. Never blocks or rolls back appointment creation if the email provider is transiently unavailable (records `Failed` status safely). 4. Never logs SMTP credentials or API keys. |

### `M4-F02` — Scheduled Appointment Reminder Notifications

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F02` |
| **Feature name** | Scheduled Appointment Reminder Notifications |
| **Priority** | MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | System (background worker), Business Customer (recipient) |
| **Description** | Schedules reminder `Notification` entries (e.g., 24 hours prior, configured via `M5-F04` `BusinessSetting`) when appointments are created/confirmed, cancels pending reminders if cancelled/rescheduled, and dispatches due reminders via an ASP.NET Core `BackgroundService` inside the monolith. |
| **Entities** | Owned: `Notification`; Dependent (read via M2/M5): `Appointment`, `BusinessSetting` |
| **API** | Internal background worker + `SF-06` event listeners |
| **UI** | Reminder timing toggle inside M5 Business Settings (`M5-F04`: `Checkbox`, `Select`) — `[Needs Design / Addition]` |
| **Dependencies** | `M4-F01`, `M5-F04` |
| **Acceptance criteria** | 1. Queues reminder with `ScheduledAt` in UTC based on `M5-F04` reminder lead time and sends only if the linked `Appointment` is still `Pending`/`Confirmed`. 2. Rescheduling updates/replaces pending reminder `ScheduledAt`; cancelling suppresses unsent reminders. 3. Idempotent polling ensures the same reminder is not sent twice. |

### `M4-F03` — Notification History & Delivery Log

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F03` |
| **Feature name** | Notification History & Delivery Log |
| **Priority** | MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Paginated log of sent, scheduled, and failed business notifications filterable by status, notification type, or `appointmentId`, with a safe manual resend action for failed notifications. |
| **Entities** | Owned: `Notification` |
| **API** | `GET /api/v1/businesses/{businessId}/notifications`, `POST /api/v1/businesses/{businessId}/notifications/{notificationId}/resend` |
| **UI** | Notifications log page (`PageHeader`, `DataTable`, `Badge`, `Button`, `Pagination`, `EmptyState`, `Alert`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M4-F01`, `SF-03`, `SF-05`, `D2` |
| **Acceptance criteria** | 1. Strictly scoped to `{businessId}` with standard pagination. 2. Displays delivery status (`Scheduled`, `Sent`, `Failed`) and timestamps without exposing raw provider error stack traces. 3. Resend is permitted only on `Failed` notifications (`409` otherwise). |

### `M4-F04` — Manual Payment Recording, Transaction List & Aggregate Summary *(Governed by `D2`, `D4` & `D6` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F04` |
| **Feature name** | Manual Payment Recording & Aggregate Summary |
| **Priority** | MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Owner / Admin *(per `D2`; `Staff` cannot record or refund payments; read-only summary surfaced in `M2-F06` for assigned appointments)* |
| **Description** | Records manual/offline `Payment` transactions (`cash`, `card_terminal`, `bank_transfer` required via `payment_method`, optional `notes` per approved `Q7`) with transaction-level status (`pending`, `succeeded`, `failed`, `cancelled`), lists business payment transactions (paginated), and exposes the derived appointment-level aggregate payment summary (`unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded` per `D4`, `Q16`, and Section 8) mapped cleanly for `PaymentSummary`. |
| **Entities** | Owned: `Payment`, `Refund` *(aggregate calculation)*; Dependent (read via M2/M1): `Appointment`, `Business` |
| **API** | `GET/POST /api/v1/businesses/{businessId}/payments`, `GET /api/v1/businesses/{businessId}/appointments/{appointmentId}/payment-summary` |
| **UI** | Payments list page + Record Payment modal (`PageHeader`, `DataTable`, `PaymentSummary`, `Modal`, `Input`, `Select`, `Pagination`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F03`, `M2-F06`, `SF-03`, `SF-05`, `D2`, `D4`, `D6` |
| **Acceptance criteria** | 1. Enforces `Owner`/`Admin` permission on recording/listing payments (`403` for `Staff` per `D2`). 2. Validates `AppointmentId` belongs to `{businessId}` (`404` otherwise), `Amount > 0` (`decimal` / `numeric(12,2)`), and `Currency` matches appointment/business currency (`LKR` enabled in MVP config per `D6`). 3. Keeps individual transaction status (`pending`/`succeeded`/`failed`/`cancelled`) separate from derived aggregate status, never counting `pending`/`failed`/`cancelled` transactions toward `paidAmount`. 4. Does not mutate `Appointment.Status` silently and requires no online gateway credentials. |

### `M4-F05` — Deposit & Balance Payment Tracking

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F05` |
| **Feature name** | Deposit & Balance Payment Tracking |
| **Priority** | MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Owner / Admin *(per `D2`)* |
| **Description** | Supports recording multiple `Payment` transactions (`Deposit`, `Balance`, or `Full`) against one appointment so the aggregate summary accurately computes `depositPaidAmount`, `paidAmount`, and `remainingBalance` (`D4`, `D6`). |
| **Entities** | Owned: `Payment`, `Refund`; Dependent: `Appointment` (M2) |
| **API** | Uses `POST /api/v1/businesses/{businessId}/payments` with `paymentType` (`full` / `deposit` / `balance`) |
| **UI** | Record Deposit / Balance action inside Appointment Detail (`PaymentSummary`, `Modal`, `Select`, `Input`) — `[Needs Design / Addition]` |
| **Dependencies** | `M4-F04`, `D2`, `D4`, `D9` |
| **Acceptance criteria** | 1. Multiple `succeeded` entries (`deposit` + `balance`) sum accurately into `grossPaidAmount` and transition aggregate status `unpaid → partiallyPaid → paid`. 2. Prevents payments exceeding `Appointment.TotalAmount` (`400`/`409`): per approved `Q15`, pending payments reserve against `Appointment.TotalAmount` (`net_settled + pending_reserved + new_amount <= total_amount`) under an `appointments` row lock, and `pending → succeeded` locks `appointments` then `payments` and revalidates. 3. Deposit is always presented as part of `TotalAmount`, never as an extra charge. |

### `M4-F06` — Manual Refund Recording *(Governed by `D2`, `D4` & `D9` — Approved by all five team members)*

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F06` |
| **Feature name** | Manual Refund Recording |
| **Priority** | MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Owner / Admin |
| **Description** | Allows an `Owner`/`Admin` to record a full or partial refund as a dedicated `Refund` record (`pending`, `succeeded`, `failed` per `D9`) against a `succeeded` `Payment`, updating captured/net paid totals only when `Status = succeeded` and emitting an audit event to M5. |
| **Entities** | Owned: `Refund`, `Payment`; Emits audit event to M5 (`BusinessAuditLog`) |
| **API** | `POST /api/v1/businesses/{businessId}/payments/{paymentId}/refund` (`200 OK` / `201 Created` / `400` / `409`) |
| **UI** | Refund confirmation modal inside Payments / Appointment Detail (`ConfirmationDialog`, `Input`, `Textarea`, `Toast`) — `[Needs Design / Addition]` |
| **Dependencies** | `M4-F04`, `SF-03`, `SF-06`, `D2`, `D4`, `D9` |
| **Acceptance criteria** | 1. Restricted to `Owner`/`Admin` (`403` for `Staff` per `D2`). 2. Locks parent `Payment` row inside a PostgreSQL transaction (`SELECT ... FOR UPDATE`), verifies `Amount > 0` (`decimal`), verifies `sum(succeeded refunds) + sum(pending refunds) + requested <= capturedPaymentAmount` (`400`/`409`), and rejects refunding non-`succeeded` payments (`D9`). 3. Supports multiple partial refunds per `succeeded` payment without overwriting refund history; `Refund.Reason` is nullable (`Q11`); only `succeeded` refunds reduce `netPaidAmount` and drive `partiallyRefunded` / `refunded` status (`D4`, `D9`, `Q16`); emits audit event via `SF-06`. |

### `M4-F07` — Online Payment Gateway Checkout Integration `[Proposal]`

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F07` |
| **Feature name** | Online Payment Gateway Checkout Integration |
| **Priority** | Post-MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Public / Owner / Admin |
| **Description** | Initiates online deposit/full payment sessions through an external provider (e.g., Stripe/PayHere sandbox) configured in `ExternalIntegration`, using idempotency keys and keeping transaction status `Pending` until provider verification. |
| **Entities** | Owned: `Payment`, `ExternalIntegration`; Dependent: `Appointment` (M2) |
| **API** | `POST /api/v1/public/businesses/{businessId}/appointments/{appointmentId}/payments/checkout` |
| **UI** | Checkout redirect/embedded payment step & `PaymentSummary` retry flow — `[Deferred]` |
| **Dependencies** | `M4-F04`, `M4-F08`, `M4-F09` |
| **Acceptance criteria** | Post-MVP (client redirect alone must never mark a payment `Succeeded`; requires `M4-F08` provider verification). |

### `M4-F08` — Inbound Webhook Verification & Idempotent Processing `[Proposal]`

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F08` |
| **Feature name** | Inbound Webhook Processing |
| **Priority** | Post-MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | External Provider (signed webhook) |
| **Description** | Receives, signature-verifies, persists (`WebhookEvent`), and idempotently processes payment/integration provider webhooks to update individual `Payment.PaymentStatus`. |
| **Entities** | Owned: `WebhookEvent`, `ExternalIntegration`, `Payment` |
| **API** | `POST /api/v1/webhooks/{provider}/{integrationId}` |
| **UI** | Webhook event status log (admin read-only) — `[Deferred]` |
| **Dependencies** | `M4-F09` |
| **Acceptance criteria** | Post-MVP (must verify HMAC signature, deduplicate replays by provider event ID, and enforce `BusinessId` context). |

### `M4-F09` — External Integration Configuration & Secret Protection

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F09` |
| **Feature name** | External Integration Configuration |
| **Priority** | Post-MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Owner / Admin |
| **Description** | Connects, tests, enables/disables, and monitors external providers (`ExternalIntegration`) with encrypted/data-protected secrets (never returned in plain text in GET responses). |
| **Entities** | Owned: `ExternalIntegration`, `WebhookEvent` |
| **API** | `GET/POST/PUT/DELETE /api/v1/businesses/{businessId}/integrations` |
| **UI** | Integrations settings page (`Card`, `Badge`, `Modal`, `Alert`) — `[Deferred]` |
| **Dependencies** | `M1-F04`, `SF-03` |
| **Acceptance criteria** | Post-MVP. |

### `M4-F10` — SMS / WhatsApp Channels & External Calendar Sync

| Field | Specification |
|---|---|
| **Feature ID** | `M4-F10` |
| **Feature name** | SMS / WhatsApp & Calendar Sync |
| **Priority** | Post-MVP |
| **Owner** | Munasingha LALK (M4) |
| **User roles** | Owner / Admin / Staff |
| **Description** | Adds optional SMS/WhatsApp notification channels and Google Calendar event export via `ExternalIntegration`. |
| **Entities** | Owned: `Notification`, `ExternalIntegration`, `WebhookEvent` |
| **API** | Extends `M4-F09` & `M4-F01` |
| **UI** | Integration cards — `[Deferred]` |
| **Dependencies** | `M4-F01`, `M4-F09` |
| **Acceptance criteria** | Post-MVP. |

**Module 4 Out of Scope (v1):** Multi-currency FX conversion, automated tax/VAT compliance filings, marketplace split payouts, accounting ERP sync.

---

## 6. Module 5 — Dashboard, Analytics & Business Administration

**Owner:** Dissanayaka DMDS · **Backend Namespace:** `BusinessManagement` · **Owned Entities:** `BusinessSetting`, `BusinessAuditLog`  
**Totals:** **6 MVP features**, **2 Post-MVP features** (**8 total**)

> **Data Honesty Constraint:** All analytics in Module 5 are derived strictly from existing operational entities (`Appointment`, `AppointmentService`, `Service`, `StaffMember`, `BusinessCustomer`, `Payment`). Cost, profit margin, marketing ROI, and customer lifetime-value forecasts are excluded because the schema does not store those inputs.

### `M5-F01` — Business Overview Dashboard

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F01` |
| **Feature name** | Business Overview Dashboard |
| **Priority** | MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin (Full), Staff *(own schedule & assigned appointments only per `D2`)* |
| **Description** | Displays live business-scoped operational summary: today's appointment count, status breakdown (`pending`, `confirmed`, `completed`, `cancelled`, `noShow`), today's upcoming appointment list (filtered to own schedule for `Staff`), total active services/staff/customers (Owner/Admin full view), and recorded settled payment total for the selected period (today/this week/this month in `Business.TimeZone`). |
| **Entities** | Dependent (read via Application queries): `Appointment`, `AppointmentService` (M2), `Service`, `StaffMember`, `BusinessCustomer` (M3), `Payment` (M4) |
| **API** | `GET /api/v1/businesses/{businessId}/dashboard/overview?date=YYYY-MM-DD` |
| **UI** | Dashboard page (`PageHeader`, `Card`, `AppointmentCard`, `AppointmentStatus`, `Badge`, `LoadingState`, `EmptyState`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F05`, `M2-F05`, `M3-F01`, `M3-F03`, `M3-F07`, `M4-F04`, `SF-03` |
| **Acceptance criteria** | 1. Computes "today" strictly using `Business.TimeZone`, not UTC midnight. 2. Scopes every count and upcoming item to `{businessId}` (`403` without membership). 3. Renders graceful `EmptyState` and zero counts for newly created businesses with no bookings/payments. 4. Does not return or leak other businesses' data. |

### `M5-F02` — Revenue & Recorded Payment Summary Analytics

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F02` |
| **Feature name** | Revenue & Payment Summary Analytics |
| **Priority** | MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin |
| **Description** | Summarizes recorded payment performance over a validated date range: gross collected (`Succeeded` payments), deposits collected, total refunded, net collected, and unpaid/pending booked value, grouped strictly by recorded currency. |
| **Entities** | Dependent (read via Application queries): `Payment` (M4), `Appointment` (M2), `Business` (M1) |
| **API** | `GET /api/v1/businesses/{businessId}/analytics/revenue?startDate=YYYY-MM-DD&endDate=YYYY-MM-DD` |
| **UI** | Analytics — Revenue tab (`Tabs`, `Card`, `DataTable`, `Badge`, `EmptyState`, `LoadingState`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M4-F04`, `M4-F05`, `M4-F06`, `SF-03`, `D2`, `D6` |
| **Acceptance criteria** | 1. Restricted to `Owner`/`Admin` (`403` for `Staff`). 2. Validates `startDate <= endDate` and reasonable max range (`400`). 3. Aggregates only `Succeeded` `Payment` amounts (`decimal`) and separates refunded totals — never adds `Pending`/`Failed` attempts into collected revenue and never mixes currencies. |

### `M5-F03` — Service & Staff Performance Summary

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F03` |
| **Feature name** | Service & Staff Performance Summary |
| **Priority** | MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin |
| **Description** | Tabular breakdown over a date range showing booking counts, completion/cancellation/no-show counts, and booked snapshot value per service (`AppointmentService`) and per assigned staff member (`StaffMemberId` is `NOT NULL` per approved `D5`/`Q4`). |
| **Entities** | Dependent (read via Application queries): `Appointment`, `AppointmentService` (M2), `Service`, `StaffMember` (M3) |
| **API** | `GET /api/v1/businesses/{businessId}/analytics/services?startDate=...&endDate=...`, `GET /api/v1/businesses/{businessId}/analytics/staff?startDate=...&endDate=...` |
| **UI** | Analytics — Services & Staff tabs (`Tabs`, `DataTable`, `Badge`, `EmptyState`, `LoadingState`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M2-F05`, `M2-F07`, `M3-F01`, `M3-F03`, `SF-03`, `D2` |
| **Acceptance criteria** | 1. Uses `AppointmentService` booking-time snapshots (`ServiceNameSnapshot`, `UnitPriceSnapshot`) so historical totals stay accurate after catalog edits. 2. Aggregates per-staff totals cleanly across all assigned `AppointmentService` lines (preserving historical references to deactivated `StaffMember` profiles per `D8`) without crashing or dropping revenue. 3. Restricted to `Owner`/`Admin` and strictly business-scoped. |

### `M5-F04` — Business Operational Settings Management

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F04` |
| **Feature name** | Business Operational Settings Management |
| **Priority** | MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin |
| **Description** | Manages typed operational `BusinessSetting` keys (`SettingKey`, `SettingValue`) governing booking policies (public booking enabled, minimum lead time, max advance window, slot interval, cancellation notice hours, deposit requirement flag) and notification/reminder preferences (email toggles, reminder lead hours), distinct from M1's core `Business` profile. |
| **Entities** | Owned: `BusinessSetting`, `BusinessAuditLog` |
| **API** | `GET/PUT /api/v1/businesses/{businessId}/settings` |
| **UI** | Booking & Notification Policies tabs in Business Settings (`Tabs`, `Card`, `Input`, `Select`, `Checkbox`, `Button`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-06`, `D2` |
| **Acceptance criteria** | 1. Enforces unique `(BusinessId, SettingKey)` and whitelisted known setting keys with server-side type/range validation (`400` on invalid keys/values). 2. Returns sensible defaults when a key is not yet persisted. 3. Emits a `BusinessAuditLog` event when settings change. 4. Exposed via an Application read service for M2 (`M2-F02`/`M2-F03`) and M4 (`M4-F01`/`M4-F02`). |

### `M5-F05` — Business Operating Hours & Holidays Administration *(Governed by `D3` & `Q10` — Approved)*

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F05` |
| **Feature name** | Business Operating Hours & Holidays Administration |
| **Priority** | MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin (manage), Staff / Public (read) |
| **Description** | Configures weekly business opening/closing periods (`BusinessOperatingHours`: multiple non-overlapping `StartTime < EndTime` ranges per weekday in `Business.TimeZone`; zero rows = closed day; overnight periods Post-MVP) and full-day business holidays (`BusinessHoliday`: `DateOnly`, preventing duplicate dates per business; partial-day holidays Post-MVP) consumed by M2's availability engine (`M2-F02`). |
| **Entities** | Owned: `BusinessOperatingHours`, `BusinessHoliday`, `BusinessAuditLog` |
| **API** | `GET/PUT /api/v1/businesses/{businessId}/business-hours`, `GET/POST/DELETE /api/v1/businesses/{businessId}/holidays` |
| **UI** | Business Hours & Holidays tab in Settings (`Tabs`, `Card`, `Checkbox`, `Input`, `Button`, `DataTable`, `Toast`) — `[Verify in 31-screen Figma]` |
| **Dependencies** | `M1-F04`, `M5-F04`, `SF-03`, `SF-06`, `D3` |
| **Acceptance criteria** | 1. Validates `StartTime < EndTime` and non-overlapping periods per `(BusinessId, DayOfWeek)` transactionally under a parent `businesses` row lock (`400` on overlap per approved `Q10`). 2. Prevents duplicate `BusinessHoliday` dates per business via `UNIQUE (business_id, date)` (`400`/`409`). 3. Stores recurring hours as local time rules in `Business.TimeZone` and full-day holidays as `DateOnly` (`YYYY-MM-DD`). 4. Immediately respected by `M2-F02` availability lookups. |

### `M5-F06` — Business Audit Log Viewer

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F06` |
| **Feature name** | Business Audit Log Viewer |
| **Priority** | MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin |
| **Description** | Records security- and administration-sensitive actions across modules (`BusinessAuditLog`) via a shared `IAuditLogService` / `SF-06` event listener and provides a read-only paginated, filterable audit viewer. |
| **Entities** | Owned: `BusinessAuditLog`; Dependent: `User` (M1 for actor display name) |
| **API** | `GET /api/v1/businesses/{businessId}/audit-logs?page=1&pageSize=20&entityType=...&startDate=...&endDate=...` |
| **UI** | Audit Logs tab/page (`PageHeader`, `DataTable`, `Badge`, `Select`, `Pagination`, `EmptyState`) — `[Needs Design / Addition]` |
| **Dependencies** | `M1-F04`, `SF-03`, `SF-05`, `SF-06`, `D2` |
| **Acceptance criteria** | 1. Strictly read-only (no edit/delete API endpoints) and restricted to `Owner`/`Admin` (`403` for `Staff`). 2. Captures member role changes, business profile/settings/hours updates, appointment cancellations, and manual refunds with `ActorUserId`, `Action`, `EntityType`, `EntityId`, and UTC `OccurredAt`. 3. Never stores passwords, tokens, or payment secrets inside `Metadata`. |

### `M5-F07` — Appointment Volume & Revenue Trend Charts

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F07` |
| **Feature name** | Appointment & Revenue Trends |
| **Priority** | Post-MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin |
| **Description** | Time-series daily/weekly/monthly appointment counts and recorded settled payment totals for visual trend charts. |
| **Entities** | Dependent (read): `Appointment` (M2), `Payment` (M4) |
| **API** | `GET /api/v1/businesses/{businessId}/analytics/trends?startDate=...&endDate=...&granularity=day` |
| **UI** | Analytics trend charts (requires charting library/component addition) — `[Deferred]` |
| **Dependencies** | `M5-F02`, `M5-F03` |
| **Acceptance criteria** | Post-MVP. |

### `M5-F08` — Operational CSV Report Export

| Field | Specification |
|---|---|
| **Feature ID** | `M5-F08` |
| **Feature name** | Operational CSV Report Export |
| **Priority** | Post-MVP |
| **Owner** | Dissanayaka DMDS (M5) |
| **User roles** | Owner / Admin |
| **Description** | Exports filtered appointment and recorded payment summaries as CSV files with business-scoped authorization and date-range caps. |
| **Entities** | Dependent (read): `Appointment`, `AppointmentService` (M2), `Payment` (M4) |
| **API** | `GET /api/v1/businesses/{businessId}/reports/appointments.csv`, `.../payments.csv` |
| **UI** | Reports export page — `[Deferred]` |
| **Dependencies** | `M5-F02`, `M5-F03` |
| **Acceptance criteria** | Post-MVP. |

**Module 5 Out of Scope (v1):** Predictive demand forecasting, cross-business SaaS BI data warehouses, custom drag-and-drop report builders, profit/expense accounting.

---

## 7. Multi-Service Availability Request / Response Contract (`M2-F02`)

Because an appointment can contain multiple services where each service line independently specifies either a preferred `StaffMemberId` or "Any available staff" (`null`), a flat query string (`?serviceIds=...&staffId=...`) cannot express per-service staff preferences or preserve ordered/repeated services cleanly.

### Endpoints (No New Database Entities Required)
- **Public (anonymous, rate-limited):** `POST /api/v1/public/businesses/{businessId}/availability/query` → `200 OK` (read-only query; no state mutation)
- **Authenticated (internal booking & reschedule):** `POST /api/v1/businesses/{businessId}/availability/query` → `200 OK`
- *(Optional compatibility note: a simple `GET .../availability?date=YYYY-MM-DD&serviceId=...&staffMemberId=...` convenience wrapper for single-service callers may coexist and delegate to the same Application handler if needed.)*

### Request DTO — `QueryAvailabilityRequest`

```json
{
  "date": "2026-11-20",
  "services": [
    {
      "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
      "staffMemberId": "7b8c9d0e-2222-4333-8444-234567890bcd"
    },
    {
      "serviceId": "3b7c8d9e-2222-4333-8444-234567890bcd",
      "staffMemberId": null
    }
  ],
  "excludeAppointmentId": null
}
```

- `date` (required, `YYYY-MM-DD`): Business-local calendar date interpreted strictly in `Business.TimeZone`.
- `services` (required, ordered non-empty array, bounded max length): Mirrors `CreateAppointmentRequest.Services` (`api-conventions-and-dto-standards.md` §7.7). `staffMemberId` is a UUID for a specific preferred staff member or `null` for **"Any available eligible staff"**.
- `excludeAppointmentId` (optional UUID, **authenticated endpoint only**): Allows `M2-F08` rescheduling to ignore the appointment's own current reservation; rejected/ignored on the public endpoint.

### Response DTO — `AvailabilityResponse`

```json
{
  "date": "2026-11-20",
  "businessTimeZoneId": "Asia/Colombo",
  "totalDurationMinutes": 90,
  "slots": [
    {
      "startsAtUtc": "2026-11-20T04:00:00Z",
      "endsAtUtc": "2026-11-20T05:30:00Z",
      "serviceSegments": [
        {
          "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
          "startsAtUtc": "2026-11-20T04:00:00Z",
          "endsAtUtc": "2026-11-20T04:45:00Z",
          "availableStaffMemberId": "7b8c9d0e-2222-4333-8444-234567890bcd"
        },
        {
          "serviceId": "3b7c8d9e-2222-4333-8444-234567890bcd",
          "startsAtUtc": "2026-11-20T04:45:00Z",
          "endsAtUtc": "2026-11-20T05:30:00Z",
          "availableStaffMemberId": "9d0e1f2a-4444-5555-8666-456789012def"
        }
      ]
    }
  ]
}
```

*(Public responses expose zero private staff PII and zero existing customer/booking details. Per approved `D5`/`Q4`, booking creation resolves and persists a concrete `StaffMemberId` (`NOT NULL`) on every `AppointmentService` row during transactional confirmation.)*

### Server-Side Sequential Calculation Rules (Using Existing Entities Only)

1. **Validate Business Window & Policies:** Load `Business.TimeZone`, `M5-F05` `BusinessOperatingHours` (zero or more non-overlapping periods on that weekday) and full-day `BusinessHoliday` records for `date`, and `M5-F04` booking settings (slot step interval, minimum lead time, max advance window). Return `slots: []` if the weekday has no operating-hour periods, is a holiday, or is outside the advance window.
2. **Validate Ordered Services & Staff Eligibility:** Verify every `serviceId` belongs to `{businessId}` and has `IsActive = true`. Verify every non-null `staffMemberId` belongs to `{businessId}`, has `IsActive = true`, and exists in `StaffService` for that `serviceId`.
3. **Construct Candidate Staff Pools per Segment:** For segment `i`: if `staffMemberId != null`, pool = `[staffMemberId]`; if `staffMemberId == null`, pool = all active `StaffMember` IDs linked to `serviceId` via `StaffService`. An empty eligible staff pool yields `slots: []` because every persisted `AppointmentService` line requires a concrete `StaffMemberId` (`NOT NULL` per `D5`/`Q4`).
4. **Compute Free Intervals in UTC:** Convert each valid `[StartTime, EndTime)` operating period on `date` in `Business.TimeZone` to UTC (handling DST transitions). For all candidate staff, intersect `StaffSchedule` (effective on `date`) with those business operating periods, subtract `StaffAvailabilityException` leave/blocked windows, and subtract active (`Pending`/`Confirmed`) `AppointmentService` reservations (excluding `excludeAppointmentId` on internal reschedules).
5. **Evaluate Sequential Candidate Start Times:** Step `T0` across each open period at the configured slot interval (with `T0 >= nowUtc + leadTime` and `T0 + sum(durations) <= periodEndUtc`). Compute contiguous segments `[T_i, T_{i+1}]` where `T_{i+1} = T_i + duration_i`. A slot `T0` is available iff every segment `i` has at least one candidate staff member free across `[T_i, T_{i+1}]` (the same staff member may cover consecutive segments if eligible for both).
6. **Transactional Re-Check on Booking (`M2-F03`/`M2-F04`/`M2-F08`):** Availability responses do not hold locks. Booking and reschedule commands begin a PostgreSQL transaction, lock relevant `StaffMember` rows using `SELECT ... FOR UPDATE` in deterministic sorted order (`D5`), re-check sequential availability after acquiring the locks, and return `409 Conflict` only when post-lock revalidation confirms any segment was taken concurrently.

---

## 8. Two-Tier Payment Status Model (`M4-F04`–`M4-F06`, Reconciled with `D4` & `D9`)

To prevent conflating individual `Payment` transaction attempts or `Refund` records with an appointment's overall financial state — and to keep both strictly independent of `Appointment.Status` — Module 4 separates **transaction-level statuses** from **appointment-level aggregate summary status**. All API JSON enum values serialize in **`camelCase`** (`D4`).

### Tier 1 — Individual `Payment` & Dedicated `Refund` Records

- **`Payment` (`PaymentType` JSON values):** `full` | `deposit` | `balance`
- **`Payment` (`PaymentTransactionStatus` JSON values per `D4`):**
  - `pending` — Initiated or awaiting settlement. **Contributes `0` to `paidAmount`**, while reserving against `Appointment.TotalAmount` (`net_settled + pending_reserved + new_amount <= total_amount` per approved `Q15`).
  - `succeeded` — Confirmed collected funds. **Contributes `Amount` to `grossPaidAmount`.**
  - `failed` — Attempt declined or failed. **Contributes `0` to `paidAmount`; never treated as paid.**
  - `cancelled` — Aborted/expired before settlement. **Contributes `0`.**
- **Dedicated `Refund` entity (`D9`, `RefundStatus`: `pending` | `succeeded` | `failed`):**
  - Supports multiple partial refunds per captured (`succeeded`) `Payment` while preserving full refund history.
  - Under parent `Payment` `SELECT ... FOR UPDATE`, enforces `Amount > 0` and `sum(succeeded refunds) + sum(pending refunds) + requested <= capturedPaymentAmount`.
  - Only **`succeeded`** refunds reduce `netPaidAmount` (`refundedAmount`); `pending` and `failed` refunds never reduce `netPaidAmount` (`D9`).

### Tier 2 — Aggregate Appointment Payment Summary (`D4` & `D9`)

Computed server-side by Module 4 from `Appointment.TotalAmount` (owned by M2) and all `Payment` + `Refund` rows for `(BusinessId, AppointmentId)` — never accepted as client input:

- `grossPaidAmount` = sum of `Payment.Amount` where `PaymentStatus == succeeded`.
- `depositPaidAmount` = sum of `Payment.Amount` where `PaymentType == deposit` and `PaymentStatus == succeeded` (deposit is **part of** `totalAmount`, never an added fee).
- `refundedAmount` = sum of `Refund.Amount` where `Refund.Status == succeeded` (`D9`).
- `netPaidAmount` = `max(0, grossPaidAmount - refundedAmount)`.
- `remainingBalance` = `max(0, round2(totalAmount - netPaidAmount))` when aggregate status is not `refunded` (omitted on fully `refunded` appointments so post-refund reconciliation is not misrepresented).

### Deterministic Aggregate Status (`AppointmentPaymentStatus` — `D4` `camelCase` & Approved `Q16`)

| Priority | API JSON Status (`D4`) | UI Component Prop (`PaymentSummary.tsx`) | Condition & Behavior (`physical-database-schema.md` §11.3) |
|---|---|---|---|
| 1 | **`paid`** | `"paid"` | `(totalAmount > 0 && netPaidAmount == totalAmount && refundedAmount == 0)` **or** `(totalAmount == 0 && !hasPendingTransaction && !hasFailedTransaction)` (approved zero-value appointment rule per `Q16`) — fully settled (`remainingBalance = 0`). |
| 2 | **`partiallyRefunded`** | `"partially-refunded"` *(FE union extension required per `D4`)* | `refundedAmount > 0 && netPaidAmount > 0` (`Q16`; includes the approved edge case where repayment after a partial refund restores `netPaidAmount == totalAmount`). |
| 3 | **`pending`** | `"pending"` | `netPaidAmount == 0 && hasPendingTransaction` (`Q16`; takes precedence over `refunded` when all prior settled funds were refunded and a new payment is `pending`). |
| 4 | **`refunded`** | `"refunded"` | `refundedAmount > 0 && netPaidAmount == 0 && !hasPendingTransaction` (all settled funds refunded and no pending payment in flight). Omit `remainingBalance`. |
| 5 | **`partiallyPaid`** | `"partially-paid"` | `0 < netPaidAmount < totalAmount && refundedAmount == 0`. If a subsequent payment fails after a `succeeded` deposit, aggregate status remains `partiallyPaid` (`D4`). |
| 6 | **`failed`** | `"failed"` | `netPaidAmount == 0 && !hasPendingTransaction && hasFailedTransaction` (attempts failed with zero settled funds per `D4`). |
| 7 | **`unpaid`** | `"unpaid"` | `netPaidAmount == 0 && !hasPendingTransaction && !hasFailedTransaction` (no attempts, or only `cancelled` attempts). |

**Frontend API-to-UI mapping (`D4`):** API JSON contracts emit `camelCase` (`noShow`, `partiallyPaid`, `partiallyRefunded`); Task 7 UI components (`AppointmentStatus.tsx`, `PaymentSummary.tsx`) accept kebab-case props (`"no-show"`, `"partially-paid"`, plus `"partially-refunded"` once extended per `D4`).

**Strict Decoupling from `Appointment.Status`:** `Appointment.Status` (`pending`, `confirmed`, `completed`, `cancelled`, `noShow` — M2) tracks service scheduling and attendance. `AppointmentPaymentStatus` (`unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded` — M4) tracks financial settlement. Neither silently overwrites the other unless an explicitly defined rule authorizes it.

---

## 9. Cross-Module Ownership Matrix

Every overlapping domain area has **one accountable owner** per entity/endpoint, with explicit Application-layer contracts for joint workflows.

| Boundary / Overlap Area | Accountable Owner | Owned Endpoints / Contracts | Joint Workflow & Collaborating Module(s) |
|---|---|---|---|
| **`BusinessCustomer` records & guest creation** | **M3 (Gonamadawaththa PM)** | `GET/POST/PUT /api/v1/businesses/{businessId}/customers`, internal `IBusinessCustomerService` | **Joint (M2 → M3):** M2 (`M2-F03`, `M2-F04`) calls M3's Application contract to resolve or create a guest/business customer during booking per `D7`. **M1** never duplicates customer tables; optional `UserId` linking validates against M1 `User`. |
| **Business core profile vs. operational settings & hours** | **M1 (Mohamed H)** for `Business` identity; **M5 (Dissanayaka DMDS)** for `BusinessSetting`, hours & audit logs | **M1:** `POST/GET/PUT /api/v1/businesses/{businessId}`; **M5:** `GET/PUT .../settings`, `.../business-hours`, `.../holidays`, `GET .../audit-logs` | **Joint (M5 ↔ M1/M2/M4):** Settings UI uses tabs (`Profile` → M1; `Booking/Notification Policies` & `Hours` → M5). M2 reads `M5-F04` & `M5-F05`; M4 reads `M5-F04`. |
| **Staff profiles vs. workspace account invitations** | **M3 (Gonamadawaththa PM)** for `StaffMember`; **M1 (Mohamed H)** for `User` & `BusinessMembership` | **M3:** `/api/v1/businesses/{businessId}/staff...`; **M1:** `/api/v1/businesses/{businessId}/members...` & `/api/v1/invitations/accept` | **Joint (M3 → M1 → M4):** Owner creates a login-free `StaffMember` in M3; optionally triggers `M1-F08` with `staffMemberId`. M4 emails the invitation; on acceptance, M1 activates `BusinessMembership` and invokes M3's contract to set `StaffMember.UserId` within `{businessId}`. |
| **Appointment lifecycle vs. payment lifecycle** | **M2 (Aakil MPM)** for `Appointment.Status`; **M4 (Munasingha LALK)** for `Payment`, `Refund` & aggregate summary | **M2:** `/api/v1/businesses/{businessId}/appointments...`; **M4:** `/api/v1/businesses/{businessId}/payments...` & `.../appointments/{id}/payment-summary` | **Decoupled by contract:** Appointment status (`pending`/`confirmed`/`completed`/`cancelled`/`noShow`), `Payment` transaction status (`pending`/`succeeded`/`failed`/`cancelled`), `Refund` status (`pending`/`succeeded`/`failed`), and aggregate `AppointmentPaymentStatus` (`unpaid`/`pending`/`failed`/`partiallyPaid`/`paid`/`partiallyRefunded`/`refunded`) stay strictly separate. |
| **Appointment events vs. notification delivery** | **M2 (Aakil MPM)** emits domain events; **M4 (Munasingha LALK)** owns delivery & `Notification` records | **M2:** booking/reschedule/cancel commands emit `AppointmentCreated`/`Rescheduled`/`Cancelled`; **M4:** `GET/POST .../notifications...` + reminder worker | **Event-driven (M2 → SF-06 → M4):** M2 never imports SMTP/provider clients or writes `Notification` rows directly. M4 handles event consumption, `M5-F04` policy checks, reminder scheduling, retries, and delivery logs. |
| **Public service catalogue vs. public booking flow** | **M3 (Gonamadawaththa PM)** for public catalog & staff reads; **M2 (Aakil MPM)** for public availability & appointment creation | **M3:** `GET /api/v1/public/businesses/{businessId}/services` & `/staff`; **M2:** `POST .../public/businesses/{businessId}/availability/query`, `POST .../public/businesses/{businessId}/appointments` | **Joint (M2 frontend consumes M3 + M2 public routes):** M3 guarantees public-safe DTOs (active services/staff only, zero PII); M2 owns the public booking wizard, multi-service availability engine, and transactional booking creation. |

---

## 10. Dependency Matrix & Parallelization Tracks

| Feature / Group | Hard Prerequisites (Must Exist First) | Can Be Developed in Parallel With |
|---|---|---|
| **Wave 0: `SF-01`–`SF-08`** (Physical schema sign-off, DB setup, Auth/Tenant middleware, `ProblemDetails`, Event dispatcher, FE App Shell/API client) | Physical schema sign-off before migrations (`database-design-decisions.md` §10); `D1`–`D10` approved | Backend foundation (`SF-01` conventions, `SF-04`–`SF-07`) and Frontend shell/client (`SF-08`) run in parallel |
| **M1 Core (`M1-F01`–`M1-F07`)** | `SF-01`–`SF-06`, `SF-08` | Early DTO/domain work in M3 (`M3-F01`, `M3-F03`) and M5 (`M5-F04`) against shared interfaces |
| **M3 Core (`M3-F01`, `M3-F03`–`M3-F07`)** | `SF-01`, `SF-03`, `SF-05`, `M1-F04` (`Business` currency/timezone) | M1 (`M1-F06`–`M1-F07`), M5 (`M5-F04`, `M5-F05`, `M5-F06`) |
| **M5 Settings, Hours & Audit (`M5-F04`, `M5-F05`, `M5-F06`)** | `SF-01`, `SF-03`, `SF-05`, `SF-06`, `M1-F04` | M3 (`M3-F01`, `M3-F03`–`M3-F07`), M1 (`M1-F06`–`M1-F07`) |
| **M2 Core (`M2-F01`–`M2-F09`)** | `M3-F01`, `M3-F03`–`M3-F07`, `M5-F04` (booking settings), `M5-F05` (operating hours & holidays), `SF-06`, `SF-07` (`M2-F06` also reads `M4-F04`) | M4 (`M4-F01` SMTP/templates, `M4-F03`), M1 (`M1-F08` prep) |
| **M4 MVP (`M4-F01`–`M4-F06`)** | `SF-06`, `M5-F04`, `M2-F03`, `M2-F06`, `M2-F08`, `M2-F09` (notification/reminder & appointment contracts) | M2 (`M2-F05`–`M2-F09` UI polish), M3 (`M3-F08`), M1 (`M1-F08`) |
| **M1 Invite (`M1-F08`) & M3 History (`M3-F08`)** | `M1-F08` needs `M1-F07`, `M3-F03`, `M4-F01`; `M3-F08` needs `M3-F07`, `M2-F05` | M4 (`M4-F05`–`M4-F06`), M5 (`M5-F01`–`M5-F03`) |
| **M5 Dashboard & Analytics (`M5-F01`–`M5-F03`)** | `M1-F05`, `M2-F05`, `M2-F07`, `M3-F01`, `M3-F03`, `M3-F07`, `M4-F04`–`M4-F06` | End-to-end integration tests & OpenAPI verification |

---

## 11. Architectural Decisions (`D1`–`D10`) — Finalised Summary

All ten architectural decisions (`D1`–`D10`) are finalised in [architecture-decision-clarification-register.md](architecture-decision-clarification-register.md), and all twenty physical-schema decisions (`Q1`–`Q20`, 26 MVP tables) are **approved through delegated Project Lead authority on 2026-12-02** in [physical-database-schema.md](physical-database-schema.md) (all five team members delegated decision-making authority to the Project Lead; individual signatures were not separately collected).

| # | Decision | Approval Status | Why It Matters | Finalised Technical Rule (`architecture-decision-clarification-register.md` & `physical-database-schema.md`) | Responsible Owner | Impacted Features |
|---|---|---|---|---|---|---|
| **D1** | **Authentication mechanism & token/cookie lifecycle** | **Finalised (`D1`)** | Defines login, refresh, logout, CSRF/XSS posture, and frontend auth transport. | ASP.NET Core Identity (7-table `IdentityDbContext`, `IdentitySchemaVersions.Version2`, `snake_case` `asp_net_*` per `Q8`/`Q13`); 15-minute JWT bearer access token in FE memory; 7-day refresh token stored hashed in PostgreSQL (`token_family_id`, `ON DELETE SET NULL`) and rotated in a `Secure`, `HttpOnly` cookie with logout revocation and reuse protection. | Mohamed H (M1) | `SF-02`, `M1-F01`–`M1-F03`, `M1-F09`, all protected APIs |
| **D2** | **Exact business roles & permission matrix** | **Finalised (`D2`)** | Prevents inconsistent `403` enforcement across modules. | Three MVP roles (`Owner`, `Admin`, `Staff`): `Owner` transfers/removes `Owner` (last-owner safeguard); `Admin` manages ordinary members & refunds (`M4-F06`); `Staff` accesses assigned appointments & linked customers only (cannot record/refund payments); revoked memberships immediately lose access including via active sessions. | Mohamed H (M1) + all 5 owners | `SF-03`, `M1-F06`–`M1-F08`, `M2-F04`–`M2-F09`, `M3-F01`, `M3-F03`–`M3-F09`, `M4-F03`–`M4-F06`, `M5-F01`–`M5-F06` |
| **D3** | **Business operating hours & holidays schema** | **Finalised (`D3`)** | Required by availability engine (`M2-F02`), evaluated strictly in `Business.TimeZone`. | **`BusinessOperatingHours`:** multiple non-overlapping `StartTime < EndTime` periods per `(BusinessId, DayOfWeek)` validated transactionally under parent `businesses` row lock (`Q10`); zero rows = closed day. **`BusinessHoliday`:** full-day closures (`DateOnly`) with `UNIQUE (business_id, date)` *(overnight/partial-day Post-MVP)*. | Dissanayaka DMDS (M5) + Aakil MPM (M2) | `SF-01`, `M2-F02`, `M2-F08`, `M5-F05` |
| **D4** | **Canonical appointment & two-tier payment status enums + JSON casing** | **Finalised (`D4`)** | Eliminates casing and status drift across API contracts and UI components. | Serialize JSON enums as **`camelCase`** (stored in PostgreSQL as lowercase `snake_case` `varchar` with `CHECK` constraints per `Q2`/`Q9`/`Q17`–`Q20`): `AppointmentStatus` (`pending`, `confirmed`, `completed`, `cancelled`, `noShow`), `PaymentTransactionStatus` (`pending`, `succeeded`, `failed`, `cancelled`), and aggregate `AppointmentPaymentStatus` (`unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded` per `Q16`), with explicit frontend kebab-case mapping. | Aakil MPM (M2) + Munasingha LALK (M4) | `M2-F05`–`M2-F09`, `M4-F04`–`M4-F06`, `M5-F01`–`M5-F03` |
| **D5** | **Multi-service availability contract, sequential scheduling & concurrency locking** | **Finalised (`D5`)** | Defines `POST .../availability/query`, concrete staff allocation, and PostgreSQL concurrency protection. | `POST .../availability/query`, sequential-only MVP scheduling, and PostgreSQL transaction locking relevant `StaffMember` rows via `SELECT ... FOR UPDATE` (`Id ASC`), post-lock revalidation, concrete `StaffMemberId` persistence (`NOT NULL` per `Q4`), approved canonical lock hierarchy (`physical-database-schema.md` §12), and `409 Conflict` only on unavailability. *(`btree_gist` & fixed service cap deferred.)* | Aakil MPM (M2) | `SF-01`, `M2-F02`, `M2-F03`, `M2-F04`, `M2-F08` |
| **D6** | **Money DTO shape & `Currency` placement** | **Finalised (`D6`)** | Standardizes API money payloads and historical currency integrity. | Canonical nested **`MoneyResponse` (`{ amount, currency }`)** across API responses; `decimal` / `numeric(12,2)`; ISO 4217 `Currency` snapshots on `Business`, `Appointment`, and `Payment` (`AppointmentService` inherits `Appointment.Currency`); **`LKR` only enabled MVP currency** in app config on a currency-aware DB schema. | Gonamadawaththa PM (M3) + Munasingha LALK (M4) + Aakil MPM (M2) | `SF-01`, `M2-F03`, `M2-F04`, `M3-F01`, `M4-F04`, `M4-F05`, `M5-F02` |
| **D7** | **Customer email optionality & guest deduplication** | **Finalised (`D7`)** | Balances walk-in guest support with public-booking email deduplication. | Email optional on `BusinessCustomer` and internal bookings (`M2-F04`/`M3-F07`), required on public booking (`M2-F03`); normalize via trim+lowercase (`NormalizedEmail`), enforce partial unique `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL`, and reuse matching customers without overwriting `FullName`/`Phone`. | Gonamadawaththa PM (M3) + Aakil MPM (M2) | `M2-F03`, `M2-F04`, `M3-F07` |
| **D8** | **Cross-business `404` vs. `403`, `PATCH` format & soft-delete policy** | **Finalised (`D8`)** | Prevents inconsistent HTTP semantics and accidental cascading loss of history. | Return `403` for missing active membership/permission and `404` for missing/cross-business child IDs; use explicit purpose-built `PATCH` DTOs; soft-deactivate `Business` (`is_active` per `Q5`), `Service`, `StaffMember`, and resources while preserving bookings/customers/payments/refunds/audit logs. | All 5 owners | `SF-03`, `SF-04`, all CRUD modules |
| **D9** | **Dedicated `Refund` entity & over-refund protection** | **Finalised (`D9`)** | Determines `Payment`/`Refund` schema and concurrent partial refund safety. | Use dedicated **`Refund`** entity (`Id`, `BusinessId`, `PaymentId`, `Amount`, nullable `Reason` per `Q11`, `Status`: `pending`/`succeeded`/`failed`, `CreatedAt`, `UpdatedAt`); `Amount > 0`; `pending + succeeded <= captured` under parent `Payment` `SELECT ... FOR UPDATE`; only `succeeded` refunds reduce captured/net paid totals; pending payments reserve against `Appointment.TotalAmount` (`Q15`). | Munasingha LALK (M4) | `SF-01`, `M4-F04`–`M4-F06`, `M5-F02` |
| **D10** | **Business `Slug` global uniqueness & public URL routing** | **Finalised (`D10`)** | Enables clean `/book/{slug}` URLs without routing collisions. | Globally unique, case-insensitive lowercase `Business.Slug` (`a–z`, `0–9`, `-`), reserved system route validation, DB unique index, and **immutable in MVP** (editable slugs/redirects deferred; exact `GET .../by-slug/{slug}` route contract confirmation pending). | Mohamed H (M1) + Aakil MPM (M2) | `M1-F04`, `M2-F01` |

---

## 12. Cross-Cutting Release Criteria, Pre-Migration Gate & Reconciliation Notes

### Cross-Cutting Feature Acceptance Criteria

Every MVP feature (`M1-F01`–`M1-F08`, `M2-F01`–`M2-F09`, `M3-F01`, `M3-F03`–`M3-F08`, `M4-F01`–`M4-F06`, `M5-F01`–`M5-F06`) must also satisfy these cross-cutting release criteria before merge to `develop`:

1. **Tenant Isolation Test:** Automated test verifies that an authenticated user belonging to Business A receives `403`/`404` when requesting or injecting resource IDs belonging to Business B.
2. **DTO & Contract Compliance:** Controller returns purpose-specific DTOs (zero EF Core entities), matches `/api/v1/` route/pagination conventions, and updates OpenAPI metadata.
3. **Validation & Error Contract:** Invalid inputs return `400 ValidationProblemDetails` with `traceId`; scheduling/state conflicts return `409 ProblemDetails`; no stack traces or secrets leak.
4. **Timezone & Money Integrity:** Timestamps persist/serialize as UTC ISO-8601 (`Z`), schedule calculations honor `Business.TimeZone`, and monetary calculations use `decimal` with the business currency.
5. **UI Quality:** Reuses Task 7 shared components, handles loading/empty/error states (`LoadingState`, `EmptyState`, `Alert`, `Toast`), and passes `npm run lint` and `npm run build`.

### Physical Schema Approval & Migration Readiness Status

- **Physical schema approved (`2026-12-02`):** `docs/architecture/physical-database-schema.md` (`Q1`–`Q20`, 26 MVP tables, and implementation-level technical recommendations) was **approved through delegated Project Lead authority** (all five team members delegated decision-making authority to the Project Lead; individual signatures were not separately collected).
- **Baseline migration readiness:** Zero physical-schema blockers remain for generating `001_PlatformBaseline` via the designated single migration owner (`physical-database-schema.md` §18).

### Documentation Reconciliation & Remaining UI Follow-Ups

1. **Architecture Documentation Sync (Aligned with `physical-database-schema.md`):** `business-workspace-model.md`, `logical-erd.md`, `database-design-decisions.md`, `api-conventions-and-dto-standards.md`, and `module-feature-inventory.md` are aligned with finalised `D1`–`D10` and approved `Q1`–`Q20` (`physical-database-schema.md`).
2. **UI Enum Extension & Mock Cleanup (Pending `SF-08` / M4 Implementation):** Extend `PaymentSummary.tsx` `PaymentStatus` union to add `"partially-refunded"`, implement the frontend `camelCase` ↔ kebab-case enum mapping utility in `frontend/src/lib/`, and replace `App.tsx`'s `"in_progress"` mock during `SF-08`/module UI implementation.
3. **Frontend Feature Folder Structure (Pending `SF-08`):** `frontend/src/features/` currently contains 8 empty directories (`appointments`, `auth`, `booking`, `dashboard`, `notifications`, `payments`, `services`, `staff`) and will need `customers`, `settings`, and `workspaces` added when frontend implementation begins.

---

## 13. Approval Record

| Role | Name | Task 8 Inventory & `D1`–`D10` Status | Notes |
|---|---|---|---|
| Module 1 owner | Mohamed H | Approved by all five team members | Physical schema (`Q1`–`Q20`) approved through delegated Project Lead authority (`2026-12-02`); individual signatures not separately collected |
| Module 2 owner | Aakil MPM | Approved by all five team members | Physical schema (`Q1`–`Q20`) approved through delegated Project Lead authority (`2026-12-02`); individual signatures not separately collected |
| Module 3 owner | Gonamadawaththa PM | Approved by all five team members | Physical schema (`Q1`–`Q20`) approved through delegated Project Lead authority (`2026-12-02`); individual signatures not separately collected |
| Module 4 owner | Munasingha LALK | Approved by all five team members | Physical schema (`Q1`–`Q20`) approved through delegated Project Lead authority (`2026-12-02`); individual signatures not separately collected |
| Module 5 owner | Dissanayaka DMDS | Approved by all five team members | Physical schema (`Q1`–`Q20`) approved through delegated Project Lead authority (`2026-12-02`); individual signatures not separately collected |

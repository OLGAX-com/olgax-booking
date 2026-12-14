# Olgax Book — First Vertical-Slice Implementation Plan (CP-1.4)

**Project:** Olgax Book  
**Team:** Dark Devs — Group IT 14 (University of Moratuwa, IN2901 Software Development Project)  
**Repository:** `https://github.com/OLGAX-com/olgax-booking`  
**Plane Workspace / Project:** Dark Devs (`olgax-booking-system`) / `OLGAXBOOK`  
**Verified Baseline:** `develop` @ `14cf581` (PR #11 & PR #12 merged)  
**Phase:** `CP-1.4 — First Vertical-Slice Planning` (Planning only — no code implemented in this phase)

---

## 1. Executive Summary & Planning Objective

Before any developer begins feature coding in `CP-1.5`, this plan establishes the **dependency-ordered, cross-module execution blueprint** for Olgax Book's **First End-to-End Vertical Slice**: a complete business onboarding, configuration, public multi-service guest booking, local confirmation notification, manual cash deposit recording, and dashboard visibility workflow.

This plan builds strictly on:
- **Completed CP-0 Shared Foundation (`develop` @ `14cf581`):** 4-layer Clean Architecture solution (`Domain`, `Application`, `Infrastructure`, `API`), 26-table PostgreSQL baseline (`20261202180231_001_PlatformBaseline`), UTC audit timestamps, `GlobalExceptionHandler` (`ProblemDetails`), `PaginationQuery`/`PagedResponse<T>`, `MoneyResponse`, `CorsSettings`, IP-partitioned `RateLimitingSettings`, `AddOpenApi`/`MapOpenApi`, and `HealthController`.
- **Completed CP-1.3 Onboarding Package (`docs/onboarding/`):** Architecture guide, 12-step workshop, and team understanding checklist.
- **Approved Architecture Decisions (`D1`–`D10`) & Physical Schema (`Q1`–`Q20`):** Recorded in `docs/architecture/`.
- **Live Plane State (`OLGAXBOOK`):** `76` work items (`3 Done`: `OLGAXBOOK-1, 2, 5`; `2 In Progress`: `OLGAXBOOK-6, 8`; `71 Backlog`), `176` dependency edges (`0` cycles), `5` modules (`M1`–`M5`).

> **Pre-CP-1.5 Planning Blocker Identified (Live Plane Audit):**  
> `HABEEBULLA MOHAMED` (`mohamedhabeebulla119@gmail.com`) is now a **Dark Devs workspace member (`member`)**, but is **still NOT a member of project `OLGAXBOOK`**. As a result, `21` M1/shared-foundation tasks (`OLGAXBOOK-1`–`5`, `10`, `12`, `15`–`28`) remain unassigned and `M1` module lead is `null`. Add Mohamed H to project `OLGAXBOOK`, assign his 21 tasks, and set `M1` lead **before** starting `CP-1.5` execution.

---

## 2. First Vertical-Slice Scope & User Journey

The first vertical slice proves every module (`M1`–`M5`) working together end to end on real PostgreSQL 17 and React 19 + TypeScript:

| Step | User Journey | Primary Module(s) | Exact Plane Issues Covered |
|---|---|---|---|
| **Step 1 — Business Owner Onboarding** | Owner registers, logs in (15-min in-memory JWT + 7-day `HttpOnly` refresh cookie), refreshes/verifies `/me`, creates a `Business` workspace + atomic `Active` `Owner` `BusinessMembership`, and enters the workspace context cleanly. | **M1** (`Platform`) + `SF-02`, `SF-03`, `SF-08` | `OLGAXBOOK-15`, `16`, `17`, `18`, `19`, `21`, `22`, `23` *(workspace access/selector)* |
| **Step 2 — Business Configuration** | Owner configures booking policies & business operating hours/holidays (**M5**), plus catalog services with durations/prices, login-free staff members, staff-to-service eligibility, recurring staff schedules, and availability exceptions (**M3**). `BusinessCustomer` deduplication service (`D7`) is prepared for M2. | **M5** (`BusinessManagement`) & **M3** (`ResourceManagement`) | **M5:** `OLGAXBOOK-65`, `66`, `67`, `68`<br>**M3:** `OLGAXBOOK-45`, `46`, `47`, `48`, `49`, `50`, `51`, `52` *(+ `53` optional for customer UI inspection)* |
| **Step 3 — Public Multi-Service Guest Booking** | Guest opens the public booking page, selects **two active services** (with optional preferred staff or "Any available"), queries sequential availability slots strictly in `Business.TimeZone`, selects a slot, enters customer details (email required for public booking per `D7`), and creates the appointment transactionally under sorted `StaffMember` `SELECT ... FOR UPDATE` locks (`D5`), post-lock revalidation, concrete `StaffMemberId` (`Q4`), price/duration snapshots (`Q6`), `BookingSource = public_booking` (`Q17`), and `409 Conflict` protection. | **M2** (`Booking`) consuming **M3** & **M5** | `OLGAXBOOK-29`, `30`, `31`, `32`, `33`, `34`, `35`, `36` |
| **Step 4 — Notifications & Cash Deposit Payment** | `AppointmentCreated` dispatches asynchronously/in-process via `SF-06` to **M4**, delivering a confirmation email to local **Mailpit** (without rolling back booking if SMTP fails). Owner records a **manual cash `Deposit`** (`PaymentMethod = cash`, `PaymentType = deposit`, `PaymentStatus = succeeded`) inside `OLGAXBOOK-59`/`61`/`62`; **M4** `IPaymentSummaryService` computes `AppointmentPaymentStatus = partiallyPaid` (`D4`, `Q15`, `Q16`, `D9` refund-aware aggregate), surfaced in **M2** Appointment List & Detail (`OLGAXBOOK-38`, `39`, `40`). | **M4** (`Integrations`) & **M2** (`Booking` read views) | `OLGAXBOOK-55`, `56` *(Phase 1 `AppointmentCreated`)*, `59`, `60`, `61`, `62`, `38`, `39`, `40` *(optional/fast-follow: `63`)* |
| **Step 5 — Business Dashboard Verification** | Owner opens the Business Overview Dashboard and verifies today's appointment count, status breakdown, upcoming appointment list in `Business.TimeZone`, catalog/staff/customer counts, and recorded settled cash deposit total. | **M5** (`BusinessManagement`) | `OLGAXBOOK-71`, `72` |

### Explicitly Out of Scope for Slice 1 (Deferred to Later MVP Waves)
- Staff invitations (`OLGAXBOOK-27`, `28`), member/role management (`25`, `26`), profile/password change (`20`), core business profile editing (`24`).
- Internal walk-in staff booking (`37`), appointment status transitions (`41`), rescheduling (`42`, `43`), cancellation (`44`).
- Customer history view (`54`), scheduled reminder background worker (`57`), notification history/resend UI (`58`), refund UI (`64` — though `OLGAXBOOK-63` Refund API/tests are a recommended fast-follow and `Refund` entity/math is unit-tested in `OLGAXBOOK-60`), audit log viewer (`69`, `70`), analytics trends/revenue/service/staff tabs (`73`–`76`).

---

## 3. Implementation Waves (Dependency-Driven Plan)

The first slice is structured into **6 waves (`Wave 0` through `Wave 5`)**, ensuring zero wasted work on blocked interfaces and maximum safe parallelism across all five developers.

### Wave Summary Flow

```mermaid
flowchart LR
    W0["Wave 0: Remaining Shared Foundation & Test Infra (All 5 Owners)"]
    W1["Wave 1: M1 Owner Auth & Workspace + M4 Mailpit Prep"]
    W2["Wave 2: M5 Hours & Settings + M3 Services, Staff, Schedules & Customers (Parallel)"]
    W3["Wave 3: M2 Sequential Multi-Service Availability & Concurrent Booking"]
    W4["Wave 4: M4 Confirmation Email, Cash Deposit Aggregate & M2 List/Detail"]
    W5["Wave 5: M5 Overview Dashboard & Full 10-Step E2E Demo"]

    W0 --> W1 --> W2 --> W3 --> W4 --> W5
```

---

### Wave 0 — Remaining Shared Foundation & Automated Test Harness

- **Purpose:** Complete the unbuilt cross-cutting `SF-*` security, sorting, eventing, frontend shell, and xUnit/PostgreSQL test prerequisites so all five module owners build on verified shared guardrails instead of ad-hoc workarounds. *(Note: `OLGAXBOOK-1`, `2`, `5` are already **Done** on `develop` @ `14cf581`.)*
- **Existing Plane Issue IDs:** `OLGAXBOOK-3`, `OLGAXBOOK-4`, `OLGAXBOOK-6` *(In Progress)*, `OLGAXBOOK-7`, `OLGAXBOOK-8` *(In Progress)*, `OLGAXBOOK-9`, `OLGAXBOOK-10`, `OLGAXBOOK-11`, `OLGAXBOOK-12`, `OLGAXBOOK-13` *(plus `OLGAXBOOK-14` CI pipeline running concurrently once `13` lands)*.
- **Responsible Modules & Developers:**
  - **Mohamed H (`M1`):** `OLGAXBOOK-3` (`SF-02` Auth Middleware & `ICurrentUser`), `OLGAXBOOK-4` (`SF-03` Membership/Permission Guard), `OLGAXBOOK-10` (`AuthContext`/`WorkspaceContext`/`AppShell`), `OLGAXBOOK-12` (`OlgaxBook.IntegrationTests` + `WebApplicationFactory<Program>`).
  - **Aakil (`M2`):** `OLGAXBOOK-8` remaining `/auth/*` & `/public/*` rate limits & OpenAPI DTO schemas, `OLGAXBOOK-9` (FE Router, `apiClient.ts`, `format.ts`, enum mappers), `OLGAXBOOK-13` (`PostgresTestFixture` + reset).
  - **Pavan (`M3`):** `OLGAXBOOK-6` remaining `sortBy` whitelist helper & chosen validation setup, `OLGAXBOOK-11` (`OlgaxBook.UnitTests`).
  - **Lakshika (`M4`):** `OLGAXBOOK-7` (`SF-06` In-Process `IEventPublisher` / `IEventHandler<T>` + core event contracts).
  - **Senu (`M5`):** `OLGAXBOOK-14` (CI workflow `.github/workflows/ci.yml` + verification docs once `11`–`13` are ready).
- **Prerequisites:** Completed `CP-0` (`OLGAXBOOK-1, 2, 5`) + Mohamed H added to Plane `OLGAXBOOK`.
- **Safe Parallel Tracks Inside Wave 0:**
  - Track A (Mohamed): `3` → `4` (once `3` merges).
  - Track B (Pavan): `11` (root, immediate) & `6` (finish sorting + validation).
  - Track C (Lakshika): `7` (root, immediate).
  - Track D (Aakil): `8` (finish `/auth/*` & `/public/*` named rate-limiters) → `9` (Vite + React Router + `apiClient.ts`).
  - Track E (Test Harness): Once `3` + `11` merge → `12` (Mohamed) → `13` (Aakil) → `14` (Senu).
- **Expected Deliverables:**
  - `OlgaxBook.UnitTests` & `OlgaxBook.IntegrationTests` registered in `backend/OlgaxBook.sln`.
  - JWT bearer authentication + `ICurrentUser`, `IBusinessAuthorizationService` with `D2` policies & immediate active-membership DB check (`revoked` blocked immediately).
  - Named rate-limit policies (`auth-policy`, `public-policy`) in `ApiSecurityExtensions.cs`.
  - Whitelisted `sortBy` helper + unified validation pattern in `OlgaxBook.Application/Common/`.
  - `IEventPublisher` / `IEventHandler<T>` + `AppointmentCreatedEvent` record.
  - Frontend `react-router-dom`, `apiClient.ts` (in-memory JWT, `credentials: "include"` refresh retry on `401`, RFC 9457 `ProblemDetails` parser), `format.ts` (`Business.TimeZone` + `MoneyResponse`), `camelCase` ↔ kebab-case enum helpers, `PaymentSummary.tsx` `"partially-refunded"` union update, `AuthContext`, `WorkspaceContext`, and `AppShell` reusing `AppSidebar`/`AppHeader`/`WorkspaceSwitcher`.
- **API Contracts & DB Entities Involved:** Reads `ApplicationUser` (`asp_net_users`), `Business`, `BusinessMembership` for `SF-02`/`SF-03`; no schema changes.
- **Testing & Acceptance Conditions:**
  - `dotnet test` discovers and runs unit tests without Postgres (`OLGAXBOOK-11`).
  - Integration harness boots `Program`, verifies `/api/health` (`200`), unauthenticated protected endpoint (`401 ProblemDetails`), non-member/insufficient role (`403`), cross-business ID (`404`), and PostgreSQL test isolation (`OLGAXBOOK-12`, `13`).
  - `npm run lint` and `npm run build` succeed cleanly (`OLGAXBOOK-9`, `10`).
- **Wave 0 Definition of Done:** All Wave 0 tasks (`3, 4, 6, 7, 8, 9, 10, 11, 12, 13`) merged to `develop`; `dotnet build`, `dotnet test`, `npm run lint`, and `npm run build` pass cleanly on `develop`.

---

### Wave 1 — M1 Business Owner Onboarding & Workspace Creation (+ M4 Mailpit Head-Start)

- **Purpose:** Deliver Step 1 of the vertical slice (owner registration, login/refresh/logout, `/me`, workspace creation with atomic active `Owner` membership, and workspace access) while allowing M4 (`OLGAXBOOK-55`) to start Mailpit/SMTP adapter setup in parallel as soon as `OLGAXBOOK-7` lands.
- **Existing Plane Issue IDs:** `OLGAXBOOK-15`, `16`, `17`, `18`, `19`, `21`, `22`, `23` (M1) + parallel head-start `OLGAXBOOK-55` (M4).
- **Responsible Modules & Developers:**
  - **Mohamed H (`M1`):** `15, 16, 17, 18, 19, 21, 22, 23`.
  - **Lakshika (`M4`, parallel):** `55` (`Notification` SMTP/Mailpit adapter + `compose.yaml` Mailpit service PR).
- **Prerequisites:**
  - Backend M1 (`15, 17, 21`): `OLGAXBOOK-2` (`Done`), `5` (`Done`), `3` (`SF-02`), `13` (for `18` integration tests).
  - Frontend M1 (`16, 19, 22, 23`): `OLGAXBOOK-9` (`apiClient` + router) and `10` (`AuthContext` + `AppShell`).
  - Parallel M4 (`55`): `OLGAXBOOK-2` (`Done`) and `7` (`SF-06`).
- **Expected Deliverables:**
  - Endpoints: `POST /api/v1/auth/register`, `POST /api/v1/auth/login`, `POST /api/v1/auth/refresh`, `POST /api/v1/auth/logout`, `GET /api/v1/auth/me`, `POST /api/v1/businesses`, `GET /api/v1/businesses` *(plus confirmation/delivery of `GET /api/v1/public/businesses/by-slug/{slug}` if slug URLs are used in Step 3)*.
  - Frontend pages: `RegisterPage.tsx`, `LoginPage.tsx`, `CreateBusinessModal.tsx` (or onboarding page), `WorkspaceSelectPage.tsx` + `WorkspaceSwitcher` wiring.
  - M4 parallel: Mailpit added to `compose.yaml` (`axllent/mailpit`, SMTP `1025`, Web UI `8025`) with non-secret `SmtpSettings`, `IEmailSender`, and `AppointmentCreated` confirmation HTML/text template formatting timestamps in `Business.TimeZone`.
- **Database Entities Involved:** `ApplicationUser`, `RefreshToken` (`token_family_id`, hashed token, `replaced_by_token_id`), `Business` (lowercase `slug`, IANA `TimeZone`, `LKR` currency validation per `D6`), `BusinessMembership` (`Role = Owner`, `Status = Active`), `Notification` (`M4`).
- **Testing & Acceptance Conditions:**
  - Duplicate email registration returns `409`; weak password/invalid input returns `400 ValidationProblemDetails`.
  - Refresh token rotates atomically; token reuse revokes the token family; logout revokes refresh cookie/record; suspended account returns `403`.
  - `POST /api/v1/businesses` atomically inserts `Business` + `BusinessMembership(Owner, Active)`, ignores body `OwnerUserId`, rejects reserved/duplicate slugs (`400`/`409`), enforces `LKR` in MVP app validation (`D6`).
- **Wave 1 Definition of Done:** Owner can register, log in, stay authenticated across page refresh, create a business workspace via UI & API, and land inside the workspace shell on `develop`.

---

### Wave 2 — Business Configuration (`M5` Settings/Hours & `M3` Services, Staff, Schedules, Customers)

- **Purpose:** Deliver Step 2 in parallel across **M5** and **M3** once `OLGAXBOOK-21` (Business Workspace Creation) and `OLGAXBOOK-4` (`SF-03`) are merged, plus finish `OLGAXBOOK-55` if still wrapping up.
- **Existing Plane Issue IDs:**
  - **M5 (Senu Dissanayaka):** `OLGAXBOOK-65`, `66`, `67`, `68`.
  - **M3 (Pavan Madhushanka):** `OLGAXBOOK-45`, `46`, `47`, `48`, `49`, `50`, `51`, `52` *(+ `53` optional customer directory UI if helpful for demo inspection)*.
- **Prerequisites:** `OLGAXBOOK-21` (`Business` exists), `OLGAXBOOK-4` (`SF-03`), `OLGAXBOOK-6` (`SF-05`), `OLGAXBOOK-7` (`SF-06` for M5 audit events), and `OLGAXBOOK-10` (`AppShell` for UI tasks).
  - *Schedule note:* In Plane's live graph, `49` and `50` are marked blocked by `48` (Staff UI). Pavan can build the **backend** endpoints and domain validation for `49`, `50`, and `51` immediately after `47` (Staff API) while finishing the UI tabs right after `48`.
- **Safe Parallel Tracks Inside Wave 2:**
  - **Track A — Senu (M5):** `65` (`BusinessSetting` API + `IBusinessSettingsReader`) → `67` (`BusinessOperatingHours` & `BusinessHoliday` API + availability read contract under `Q10` parent `businesses` row lock) + UI (`66`, `68`).
  - **Track B — Pavan (M3):** `45` (Service CRUD + Public catalog) + `47` (StaffMember CRUD + Public staff) + `52` (`BusinessCustomer` CRUD + `IBusinessCustomerService` per `D7`) → `49` (StaffService), `50` (StaffSchedule), `51` (StaffAvailabilityException) + UI (`46`, `48`, `49`/`50`/`51` tabs).
  - **Track C — Aakil (M2 early unit-test head-start):** Can prototype pure Domain/Application availability interval math (`30`, `31` interfaces) against agreed `IBusinessSettingsReader`, `IBusinessOperatingHoursReader`, and M3 read contracts without blocking Pavan/Senu.
- **API Contracts & Database Entities Involved:**
  - M5: `BusinessSetting`, `BusinessOperatingHours`, `BusinessHoliday`, `BusinessAuditLog` (if audit subscriber from `69` isn't in Slice 1, M5 still emits domain event safely).
  - M3: `Service`, `StaffMember` (`UserId` nullable), `StaffService`, `StaffSchedule`, `StaffAvailabilityException`, `BusinessCustomer` (`NormalizedEmail` partial unique index).
- **Testing & Acceptance Conditions:**
  - `Q10` overlap check rejects overlapping `BusinessOperatingHours` (`StartTime < EndTime`, `400`) under `businesses` row lock; duplicate `BusinessHoliday` returns `409`/`400`.
  - Soft-deactivation preserves `Service`/`StaffMember`; public endpoints exclude inactive items and omit staff `Email`/`Phone`/`UserId`.
  - `IBusinessCustomerService` normalizes email (`Trim().ToLowerInvariant()`), reuses existing `(BusinessId, NormalizedEmail)` without overwriting `FullName`/`Phone` (`D7`), and allows `null` email for internal walk-ins.
- **Wave 2 Definition of Done:** Owner can sign in and configure operating hours, booking policies, two+ services, staff members, staff-service links, and weekly staff schedules through the React UI and API; all public service/staff read endpoints work without authentication.

---

### Wave 3 — M2 Public Multi-Service Availability & Concurrent Guest Booking

- **Purpose:** Deliver Step 3 of the vertical slice: the public booking wizard where a guest selects **two services**, inspects sequential availability slots in `Business.TimeZone`, and confirms a concurrent-safe multi-service appointment.
- **Existing Plane Issue IDs:** `OLGAXBOOK-29`, `30`, `31`, `32`, `33`, `34`, `35`, `36`.
- **Responsible Module & Developer:** **Aakil (`M2`)**, consuming contracts from **Pavan (`M3`)**, **Senu (`M5`)**, and **Lakshika (`SF-06`)**.
- **Prerequisites:**
  - UI Step 1–2 (`29`): `OLGAXBOOK-9`, `45`, `47`, `49`.
  - Availability Engine (`30` → `31` → `32`): `OLGAXBOOK-65, 67` (M5), `OLGAXBOOK-50, 51` (M3), `OLGAXBOOK-11` (`UnitTests`), `OLGAXBOOK-4` & `8` (rate-limited public route).
  - Booking Command & Concurrency (`34` → `35` → `36`): `OLGAXBOOK-31`, `OLGAXBOOK-52` (`IBusinessCustomerService`), `OLGAXBOOK-7` (`SF-06`), `OLGAXBOOK-13` (Postgres test fixture), `OLGAXBOOK-33` (Slot UI).
- **Expected Deliverables:**
  - Availability resolver (`StaffFreeIntervalResolver`, `AvailabilityQueryHandler`), `POST /api/v1/public/businesses/{businessId}/availability/query`, authenticated `POST /api/v1/businesses/{businessId}/availability/query`.
  - `CreateAppointmentCommandHandler` + `POST /api/v1/public/businesses/{businessId}/appointments`.
  - Public booking wizard (`PublicBookingPage.tsx`, `SlotSelectionStep.tsx`, guest checkout + `BookingSummary` + `409 Conflict` reload alert + confirmation screen).
- **Database Entities & Concurrency Rules (`D5`, `Q4`, `Q6`, `Q17`):**
  - Writes `Appointment` (`BookingSource = public_booking`, server-computed `Currency` & `TotalAmount`) and ordered `AppointmentService` rows (`SequenceOrder`, `ServiceNameSnapshot`, `DurationMinutesSnapshot`, `UnitPriceSnapshot`, concrete `NOT NULL` `StaffMemberId`).
  - Transaction acquires `SELECT ... FOR UPDATE` on involved candidate `StaffMember` rows sorted deterministically (`Id ASC`), re-runs sequential availability validation post-lock, assigns concrete eligible staff if "Any available" was requested, persists, commits, and **only after commit** (or non-blocking out-of-transaction dispatch) triggers `AppointmentCreatedEvent`. Returns **`409 Conflict` `ProblemDetails`** when post-lock check finds overlap.
- **Testing & Acceptance Conditions:**
  - Unit tests verify timezone/DST boundaries, holidays, blocked/extra-availability exceptions (`Q18`: `extra_availability` still bounded by `BusinessOperatingHours` & `BusinessHoliday`), sequential 2-service segment chaining, explicit + "Any available" staff, and shift-end overflow rejection.
  - Real PostgreSQL parallel integration test (`OLGAXBOOK-35`) fires 2 concurrent public bookings for the exact same slot and proves **exactly one `201 Created` and one `409 Conflict`**.
- **Wave 3 Definition of Done:** A guest on `/book/...` can pick 2 services, view accurate local-time slots, book an appointment, see snapshots + concrete staff saved in PostgreSQL, and get cleanly rejected with `409` on a competing simultaneous booking.

---

### Wave 4 — M4 Notifications, Cash Deposit Payments & M2 Appointment Inspection

- **Purpose:** Deliver Step 4: send confirmation email to **Mailpit** via `SF-06` (`AppointmentCreated`), record a **cash deposit** payment (`partiallyPaid` aggregate), and view appointments + aggregate payment summary in **M2** Appointment List/Detail.
- **Existing Plane Issue IDs:**
  - **M4 (Lakshika):** `OLGAXBOOK-56` *(Phase 1: `AppointmentCreated` confirmation handler; full `42`/`44` Reschedule/Cancel hooks complete after Slice 1 unless split)*, `OLGAXBOOK-59`, `60`, `61`, `62` *(optional fast-follow: `63` Refund API/tests)*.
  - **M2 (Aakil):** `OLGAXBOOK-38`, `39`, `40`.
- **Prerequisites:**
  - `OLGAXBOOK-34` (`AppointmentCreated` + `Appointment` table data), `55` (Mailpit adapter), `65` (`IBusinessSettingsReader` email toggle).
  - `OLGAXBOOK-4`, `6`, `10`, `11` for Payments & Appointment List/Detail.
- **Safe Parallel Tracks Inside Wave 4:**
  - **Lakshika (M4 backend):** `56` (wire `AppointmentCreated` → Mailpit `Sent`/`Failed` `Notification` log) in parallel with `59` (Payment API) → `60` (`IPaymentSummaryService` + aggregate endpoint + unit tests).
  - **Aakil (M2 list):** `38` (`GET .../appointments`) → `39` (`AppointmentsPage.tsx`), and as soon as `60` lands → `40` (`AppointmentDetailPage.tsx` integrating `IPaymentSummaryService`).
  - **Lakshika (M4 UI & Deposit wiring):** `61` (`PaymentsPage.tsx` + `RecordPaymentModal.tsx`) → once `40` & `61` land → `62` (wire Record Deposit/Balance + overpayment reservation guard `Q15` into Appointment Detail).
- **Database & Financial Rules (`D4`, `D6`, `D9`, `Q7`, `Q15`, `Q16`):**
  - `Payment`: `PaymentType = Deposit | Full | Balance`, `PaymentMethod = Cash | CardTerminal | BankTransfer`, `PaymentTransactionStatus = Pending | Succeeded | Failed | Cancelled`, immutable `Currency` matching `Appointment.Currency`.
  - Under `appointments` `SELECT ... FOR UPDATE` lock (`Q15`), enforce `net_settled + pending_reserved + new_amount <= Appointment.TotalAmount`.
  - `IPaymentSummaryService` implements all **7 deterministic statuses (`D4`/`Q16`)** (`paid`, `partiallyRefunded`, `pending`, `refunded`, `partiallyPaid`, `failed`, `unpaid`), accounting for `Refund` rows (`D9` — only `succeeded` refunds reduce `netPaidAmount`; `pending` + `succeeded` cap over-refunds).
  - Notification dispatch never rolls back the committed appointment (`Notification.Status = Failed` logged if Mailpit/SMTP throws).
- **Testing & Acceptance Conditions:**
  - Unit tests cover all 7 `AppointmentPaymentStatus` combinations (zero-amount, pending, failed, cash deposit → `partiallyPaid`, full balance → `paid`, partial refund → `partiallyRefunded`, full refund → `refunded` omitting `remainingBalance`).
  - Integration test verifies booking confirmation appears in Mailpit (and simulated SMTP failure leaves `Appointment` committed with `Notification.Status = failed`), cash deposit transitions summary from `unpaid` → `partiallyPaid`, and over-payment exceeding `TotalAmount` is rejected (`400`/`409`).
- **Wave 4 Definition of Done:** Successful guest booking triggers an observable confirmation email in Mailpit; owner opens Appointment Detail, records a cash deposit, and sees `AppointmentPaymentStatus = partiallyPaid` (`remainingBalance` updated cleanly) without mutating `Appointment.Status`.

---

### Wave 5 — M5 Business Overview Dashboard & Full 10-Step E2E Demonstration

- **Purpose:** Deliver Step 5 (Business Overview Dashboard reflecting the newly booked appointment and cash deposit payment) and run the complete **10-step team end-to-end verification demonstration**.
- **Existing Plane Issue IDs:** `OLGAXBOOK-71`, `OLGAXBOOK-72` *(+ `OLGAXBOOK-14` CI verification pipeline verification if not yet merged in Wave 0)*.
- **Responsible Module & Developer:** **Senu Dissanayaka (`M5`)** with full team (**Mohamed, Pavan, Aakil, Lakshika**) participating in E2E sign-off.
- **Prerequisites:** `OLGAXBOOK-38`, `45`, `47`, `52`, `60`, `4`, `10`.
- **Expected Deliverables:**
  - `GET /api/v1/businesses/{businessId}/dashboard/overview?date=YYYY-MM-DD` computing "today" strictly in `Business.TimeZone` (never UTC midnight!), returning today's booking count, status breakdown, upcoming appointments, active service/staff/customer counts, and recorded settled payment total.
  - `DashboardPage.tsx` reusing `PageHeader`, `Card`, `AppointmentCard`, `AppointmentStatus`, `Badge`, `LoadingState`, `EmptyState`, and refreshing on `WorkspaceSwitcher` changes.
- **Testing & Acceptance Conditions:** Integration test proves `Business.TimeZone` day-boundary accuracy (e.g., `2026-12-05T00:30+05:30` = `2026-12-04T19:00Z`), cross-business `403`, and clean zero/empty response for fresh workspaces.
- **Wave 5 Definition of Done:** All **10 end-to-end verification criteria** pass live against Docker PostgreSQL 17, Mailpit, `OlgaxBook.API`, and the React frontend, and every PR is merged into `develop`.

---

## 4. Team Ownership, Contracts & Integration Governance

### Member Responsibilities
- **Mohamed H (M1):** Identity & JWT/Refresh auth (`D1`), `ICurrentUser` (`SF-02`), `IBusinessAuthorizationService` (`D2`/`D8`, `SF-03`), `AuthContext`/`WorkspaceContext`/`AppShell` (`SF-08-2`), `WebApplicationFactory` harness (`T-ENG-02`), Owner onboarding & workspace API/UI (`15`–`19`, `21`–`23`).
- **Aakil MPM (M2 — Booking & Lead Integration Coordinator):** OpenAPI/Rate Limiting (`SF-07`), Frontend Router/`apiClient`/`format.ts` (`SF-08-1`), `PostgresTestFixture` (`T-ENG-03`), Availability engine & concurrency locking (`D5`), Public booking flow (`29`–`36`), Appointment List/Detail (`38`–`40`), and final cross-module E2E verification lead.
- **Pavan Madhushanka (M3):** Pagination/sorting/validation (`SF-05`), `OlgaxBook.UnitTests` (`T-ENG-01`), Services/Staff/StaffServices/Schedules/Exceptions/Customers (`45`–`52`), `IBusinessCustomerService` (`D7`).
- **Lakshika / Munasinghe lalk (M4):** `SF-06` Event Dispatcher (`7`), Mailpit Compose integration & SMTP email adapter (`55`), `AppointmentCreated` confirmation handler (`56`), Manual payments & `IPaymentSummaryService` (`59`–`62`, `D4`/`D6`/`D9`/`Q15`/`Q16`).
- **Senu Dissanayaka (M5):** CI pipeline (`T-ENG-04`), `BusinessSetting` & `IBusinessSettingsReader` (`65`, `66`), `BusinessOperatingHours` & `BusinessHoliday` (`67`, `68`, `D3`/`Q10`), Dashboard Overview API & UI (`71`, `72`).

### Shared Code Ownership & Contract Freeze Rules
Before Wave 1 parallel coding begins:
1. **Contract Freeze Checkpoint (End of Wave 0):** All 5 developers review and lock Application interface signatures (`ICurrentUser`, `IBusinessAuthorizationService`, `IEventPublisher`, `IBusinessCustomerService`, `IBusinessSettingsReader`, `IBusinessOperatingHoursReader`, `IPaymentSummaryService`) in `OlgaxBook.Application`.
2. **Coordinated Shared Files (PR review required from Lead / affected owners):** `Program.cs`, `DependencyInjection.cs`, `OlgaxBookDbContext.cs`, `ApiSecurityExtensions.cs`, `GlobalExceptionHandler.cs`, `compose.yaml`, `tokens.css`, `frontend/src/components/*`.
3. **Integration Verification Owner:** **Aakil MPM** coordinates cross-module PR merge order and leads the 10-step E2E verification walkthrough in Wave 5, supported by **Senu Dissanayaka** (`T-ENG-04` CI check owner).

---

## 5. Risk & Coordination Analysis

| Risk Area | Specific Risk in Slice 1 | Practical Mitigation |
|---|---|---|
| **1. Cross-module dependencies** | Live graph blocks `OLGAXBOOK-56` on M2 Reschedule (`42`) & Cancel (`44`), and blocks `49`/`50` on Staff UI (`48`). | Implement `AppointmentCreated` handling first inside `56` without blocking on `42`/`44`; allow Pavan to build backend endpoints for `49`–`51` in parallel with `48` UI. |
| **2. Shared database model conflicts** | Developers editing entity configurations or generating redundant migrations on already-created tables (`Migration M-2`/`M-3` labels). | Enforce `docs/architecture/physical-database-schema.md`: **all 26 MVP tables already exist in `001_PlatformBaseline`**. Zero new migrations needed for Slice 1. |
| **3. API contract conflicts** | JSON wrapper drift, mismatched enum casing (`camelCase` API vs kebab-case UI props), or missing `by-slug` resolution. | Enforce OpenAPI `/openapi/v1.json` + typed `apiClient.ts`, `D4` mapper utilities in `src/lib/`, `D6` `MoneyResponse`, and freeze DTOs at end of Wave 0. Confirm `by-slug` endpoint (`D10`) or use `{businessId}` explicitly for Slice 1. |
| **4. Auth & authorization (`D1`, `D2`)** | Relying solely on JWT claims allows revoked memberships to stay active for up to 15 minutes; storing JWT in `localStorage` creates XSS risk. | `SF-03` (`OLGAXBOOK-4`) queries live active `BusinessMembership` status in PostgreSQL on every business-scoped request; `apiClient.ts` keeps access token strictly in memory with `HttpOnly` refresh cookie (`credentials: "include"`). |
| **5. Booking concurrency (`D5`, `Q4`)** | Race conditions when two guests book the last eligible staff member simultaneously, or deadlocks if locks are acquired inconsistently. | Acquire `SELECT ... FOR UPDATE` on candidate `StaffMember` rows strictly ordered by `Id ASC` inside an explicit transaction, revalidate sequential availability post-lock, persist concrete `StaffMemberId`, and prove `201` + `409` in parallel Postgres integration tests (`35`). |
| **6. Timezone & DST bugs (`D3`)** | Using server local time (`DateTime.Now`) or UTC midnight (`DateTimeOffset.UtcNow.Date`) corrupts operating-hour checks and Dashboard "today". | Convert `DateOnly` and `TimeOnly` strictly via `TimeZoneInfo.FindSystemTimeZoneById(business.TimeZone)` and cover timezone-boundary cases (`Asia/Colombo`) in unit/integration tests. |
| **7. Payment calculation drift (`D4`, `D6`, `D9`, `Q15`, `Q16`)** | `Failed`/`Pending` payments counted as paid; `Payment` exceeding `TotalAmount`; `OLGAXBOOK-60` description omits `partiallyRefunded`; `PaymentSummary.tsx` lacks `"partially-refunded"`. | Lock parent `appointments` row on payment creation (`Q15`), enforce all 7 `Q16` statuses in `IPaymentSummaryService`, extend `PaymentSummary.tsx` union in `SF-08-1`, and unit-test every transition. |
| **8. Notification reliability** | Failing SMTP/Mailpit throws during booking and accidentally rolls back a valid appointment. | Dispatch email via `SF-06` handler outside the critical DB commit or inside defensive `try/catch`, recording `Notification.Status = Failed` when SMTP errors occur (`56`). Keep Mailpit strictly local in `compose.yaml`. |
| **9. Frontend/backend integration** | `App.tsx` is currently a 4,319-line single-file mock showcase with `"in_progress"` mock status and no router/API client. | Replace `App.tsx` showcase cleanly with router + `AppShell` in `OLGAXBOOK-9`/`10`, reusing the 30 `components/*` primitives rather than rewriting UI components. |
| **10. Team coordination & Plane blocker** | **Mohamed H** is not yet added to Plane project `OLGAXBOOK` (blocking M1/SF assignment ownership), and `compose.yaml` lacks Mailpit. | Add Mohamed H to `OLGAXBOOK` and assign his 21 tasks + `M1` lead immediately before `CP-1.5`; coordinate Mailpit service addition to `compose.yaml` via single PR in Wave 1. |

---

## 6. Gate Checklists: CP-1.4 Exit & CP-1.5 Entry

### CP-1.4 Definition of Done (Planning Complete)
1. All 4 CP-1.4 planning deliverables (`first-vertical-slice-plan.md`, `first-vertical-slice-dependency-map.md`, `first-vertical-slice-api-contracts.md`, `first-vertical-slice-test-strategy.md`) created on dedicated branch, reviewed by all 5 module owners, and aligned with `D1`–`D10` and `Q1`–`Q20`.
2. Every Slice 1 issue ID, wave, owner, API DTO contract, and E2E test criterion verified against `develop` (`14cf581`) and live Plane `OLGAXBOOK`.
3. Open planning gaps (Mohamed H project membership, Mailpit addition to `compose.yaml`, `by-slug` endpoint confirmation, and live Plane dependency over-coupling notes on `56` and `49`/`50`) explicitly documented and acknowledged.

### CP-1.5 Definition of Ready (Before Writing Any Slice Code)
1. **Plane blocker cleared:** Mohamed H added to Plane project `OLGAXBOOK`, `M1` module lead assigned, and `21` M1/SF issues assigned to him.
2. **Environments verified:** All 5 developers have completed `CP-1.3` Workshop (`Postgres 17` running, `001_PlatformBaseline` applied, `dotnet build`, `GET /api/health`, `npm run dev` working).
3. **Branch hygiene:** CP-1.3 (`docs/onboarding/*`) and CP-1.4 (`docs/planning/*`) PRs merged cleanly into `develop` so every developer branches Wave 0 `feature/*` work from the exact same `develop` baseline.
4. **Wave 0 kick-off agreed:** Contract signatures in `OlgaxBook.Application` assigned and ready for Wave 0 PRs (`3, 4, 6, 7, 8, 9, 10, 11, 12, 13`).

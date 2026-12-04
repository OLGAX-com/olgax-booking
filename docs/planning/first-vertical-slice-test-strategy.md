# Olgax Book — First Vertical-Slice Test & Verification Strategy (CP-1.4)

**Project:** Olgax Book  
**Verified Baseline:** `develop` @ `14cf581`  
**Phase:** `CP-1.4 — First Vertical-Slice Planning`

---

## 1. Current Test Infrastructure Reality (Honest Baseline)

As of `develop` @ `14cf581`:
- **`0` test projects exist** in `backend/OlgaxBook.sln` (only `Domain`, `Application`, `Infrastructure`, and `API` under `backend/src/`).
- **No CI workflow** (`.github/workflows/`) exists yet.
- **No Mailpit container** is configured in `compose.yaml` yet (only `postgres:17-alpine`).
- **Frontend** has `npm run lint` and `npm run build` (`tsc -b && vite build`), with no frontend unit/E2E runner configured yet.

Therefore, **building the test foundation in Wave 0 (`OLGAXBOOK-11`, `12`, `13`, `14`)** is a hard prerequisite for verifying every Slice 1 wave cleanly:

| Planned Infrastructure Task | Owner | Purpose & Deliverable |
|---|---|---|
| `OLGAXBOOK-11` (`[T-ENG-01]`) | **Pavan** | xUnit project `backend/tests/OlgaxBook.UnitTests` referencing `Domain` & `Application` (runs without Docker/PostgreSQL). |
| `OLGAXBOOK-12` (`[T-ENG-02]`) | **Mohamed H** | xUnit project `backend/tests/OlgaxBook.IntegrationTests` using `WebApplicationFactory<Program>` + auth/business test helpers. |
| `OLGAXBOOK-13` (`[T-ENG-03]`) | **Aakil** | Isolated PostgreSQL 17 test fixture (`PostgresTestFixture`) applying `001_PlatformBaseline` automatically and resetting tables cleanly between tests (enforcing real PostgreSQL FKs, regex/enum `CHECK`s, partial indexes, and `SELECT ... FOR UPDATE`). |
| `OLGAXBOOK-14` (`[T-ENG-04]`) | **Senu** | Repeatable local verification commands + GitHub Actions CI running `dotnet build`, `dotnet test`, `npm run lint`, and `npm run build` on PRs to `develop`. |
| Local Notification Env (`OLGAXBOOK-55`) | **Lakshika** | Add `mailpit` (`axllent/mailpit`, SMTP port `1025`, Web UI `8025`) to `compose.yaml` so integration tests & live demos inspect real captured emails via HTTP API/UI without external SMTP credentials. |

---

## 2. Unit Test Strategy (`OlgaxBook.UnitTests` — Zero DB Required)

Unit tests verify pure Domain & Application logic fast in memory:

| Module | Test Focus | Key Scenarios & Edge Cases |
|---|---|---|
| **Shared (`SF-04`, `SF-05`)** | Pagination, sorting, money, exceptions | `PaginationQuery` page `< 1` / `pageSize > 100` clamping & validation; whitelisted `sortBy` rejection (`400`); `MoneyResponse` invalid currency (`!= 3` ASCII letters); `GlobalExceptionHandler` mappings (`400`, `401`, `403`, `404`, `409`, `500` generic message). |
| **M1 (`D1`, `D2`, `D10`)** | Slug validation & authorization matrix | Business slug regex + reserved routes (`admin`, `api`, `auth`, `login`, `register`, `settings`, `public`, `health`, `book`, `app`); `Owner` vs `Admin` vs `Staff` permission matrix rules (`Staff` denied `PUT /settings`, `POST /payments`). |
| **M3 (`D7`, `D8`)** | Customer deduplication & catalog rules | `BusinessCustomer` email trimming/lowercasing (`"  User@Example.com "` → `"user@example.com"`, whitespace → `null`); `Service` validation (`DurationMinutes > 0`, `Price >= 0`). |
| **M5 (`D3`)** | Operating hours & "today" timezone math | `StartTime < EndTime`, multiple split-shift overlap detection, `BusinessHoliday` duplicate date detection, `Business.TimeZone` date resolution around UTC midnight (e.g., `2026-12-05T00:30+05:30` = `2026-12-04T19:00Z`). |
| **M2 (`D3`, `D5`)** | Sequential multi-service slot calculation (`OLGAXBOOK-30`, `31`) | Subtracting `StaffAvailabilityException` (`blocked`) and existing active `AppointmentService` windows; constraining `extraAvailability` within `BusinessOperatingHours` & `BusinessHoliday` (`Q18`); **2-service sequential chain** (`S1` + `S2`) with mixed explicit staff and `staffMemberId: null` ("Any available"); rejecting overflow past closing/shift end; DST transitions; ignoring `Cancelled` slots. |
| **M4 (`D4`, `D9`, `Q15`, `Q16`)** | Two-tier aggregate & refund math (`OLGAXBOOK-60`) | All **7 `AppointmentPaymentStatus` transitions**: zero-value appointment (`paid` vs `pending`/`failed`), `Pending`/`Failed`/`Cancelled` contributing `0` to `paidAmount`, cash `Deposit` (`partiallyPaid`), remaining `Balance` (`paid`), partial `Refund` (`partiallyRefunded`, only `Succeeded` refunds reduce `netPaidAmount`), repayment restoring `netPaidAmount == totalAmount` remaining `partiallyRefunded`, full refund (`refunded`, `remainingBalance` omitted, unless new `pending` attempt exists → `pending`). |

---

## 3. Integration Test Strategy (`OlgaxBook.IntegrationTests` against Real PostgreSQL 17)

Every Slice 1 module must include real PostgreSQL 17 + HTTP pipeline tests (`WebApplicationFactory<Program>` + `PostgresTestFixture`) — **never substitute SQLite or EF InMemory for concurrency, partial unique indexes, or composite FK checks**:

1. **Auth, JWT, Refresh Rotation & Business Isolation (`OLGAXBOOK-12`, `18`, `SF-03`):**
   - `POST /api/v1/auth/register` rejects invalid payload (`400 ValidationProblemDetails` with `traceId`) and duplicate email (`409`).
   - `POST /api/v1/auth/login` rejects invalid password (`401`) and `IsActive = false` user (`403`); valid login returns JWT + `HttpOnly` refresh cookie.
   - `POST /api/v1/auth/refresh` rotates hashed `RefreshToken`; replaying an already-rotated token revokes the entire `token_family_id` (`401`).
   - Revoking a `BusinessMembership` immediately returns `403` on the very next request even while the old 15-min JWT is still unexpired (`D2`).
   - Cross-business ID probe (Business A owner accessing Business B resource) returns **`403`** at membership guard or **`404`** on cross-business child ID (`D8`).
2. **Workspace & Configuration Persistence (`M1` `21`, `M5` `65`/`67`, `M3` `45`/`47`/`49`/`50`/`51`/`52`):**
   - `POST /api/v1/businesses` atomically persists `Business` + `BusinessMembership(Owner, Active)`, ignores body `ownerUserId`, rejects reserved/duplicate slugs (`400`/`409`) and non-`LKR` currencies (`400`).
   - `PUT .../business-hours` (`Q10` lock) rejects overlapping intervals; `POST .../holidays` enforces `UNIQUE (business_id, date)` (`409`).
   - Public endpoints (`/public/.../services`, `/public/.../staff`) omit inactive items and exclude staff PII (`email`, `phone`, `userId`).
   - `IBusinessCustomerService` reuses existing `(business_id, normalized_email)` without overwriting `FullName`/`Phone` (`D7`), while permitting multiple `null`-email internal walk-in records.
3. **Multi-Service Booking, Snapshots & Concurrency Guard (`OLGAXBOOK-34`, `35`):**
   - Guest submits 2 ordered services via `POST /api/v1/public/businesses/{businessId}/appointments` (with client-tampered total ignored); verify DB stores server-calculated `TotalAmount`, `Currency`, `BookingSource = public_booking` (`Q17`), `SequenceOrder` (`1`, `2`), immutable `ServiceNameSnapshot`/`UnitPriceSnapshot`/`DurationMinutesSnapshot` (`Q6`), and concrete non-null `StaffMemberId` (`Q4`).
   - Edit catalog `Service.Price` afterwards → verify `GET .../appointments/{id}` still returns the original booking-time snapshots!
   - **True Parallel Concurrency Test (`OLGAXBOOK-35`):** Using a `TaskCompletionSource` / barrier, fire **2 simultaneous `POST .../public/businesses/{businessId}/appointments` requests** for the exact same staff & time window. Assert **exact outcome: one HTTP `201 Created` and one HTTP `409 Conflict` (`ProblemDetails` with `traceId`)**, with only 1 active appointment row persisted in PostgreSQL.
4. **Notification Dispatch (`OLGAXBOOK-56`):**
   - Booking confirmation delivers email to local Mailpit (or test SMTP sink) with times formatted in `Business.TimeZone` and persists `Notification(Status = sent, NotificationType = appointment_confirmation)`.
   - Force SMTP failure → verify **`Appointment` still commits cleanly (`201 Created`)** and `Notification` records `Status = failed` without rolling back the booking.
5. **Manual Payments, Overpayment Reservation & Refunds (`OLGAXBOOK-59`, `60`, `62`, optional `63`):**
   - Record cash deposit (`PaymentMethod = cash`, `PaymentType = deposit`, `PaymentStatus = succeeded`, `< TotalAmount`) → `GET .../payment-summary` returns `partiallyPaid` with exact `netPaidAmount` and `remainingBalance`, while `Appointment.Status` remains untouched.
   - Attempt payment/pending reservation exceeding `TotalAmount` (`Q15`) → rejected cleanly (`400`/`409`).
   - Verify `Staff` role receives `403 Forbidden` on `POST .../payments`.
6. **Dashboard Overview (`OLGAXBOOK-71`):**
   - Verify today's appointment count, status breakdown, upcoming list, active catalog/staff/customer totals, and net settled cash deposit total reflect the booked appointment in `Business.TimeZone`.

---

## 4. End-to-End Verification Script (10-Step Team Demo)

Before closing `CP-1.5` (Vertical Slice 1), all five developers verify the full flow together against live Docker Compose (`postgres:17-alpine` + `mailpit`), `OlgaxBook.API`, and React UI:

| Step | Action Performed | Module(s) Verified | Observable Pass Criteria |
|---|---|---|---|
| **1** | Owner submits registration form & logs in (`RegisterPage` / `LoginPage`). | `M1` (`15`–`19`) | User saved in `asp_net_users`; refresh token cookie issued; browser reload preserves session via `/auth/refresh` + `/auth/me`. |
| **2** | Owner creates a business workspace (`Name`, unique lowercase `Slug`, `Asia/Colombo`, `LKR`). | `M1` (`21`–`23`) | `201 Created`; `businesses` + `business_memberships (owner, active)` rows created; UI enters workspace shell. |
| **3** | Owner configures booking policies, weekly operating hours, 2 services (e.g., 30 min + 45 min), staff profile(s), staff-service links, and weekly staff schedule. | `M5` (`65`–`68`) + `M3` (`45`–`51`) | All configuration persists in PostgreSQL; public catalog & staff endpoints show only active public-safe data. |
| **4** | Unauthenticated guest opens the public booking wizard, selects **both services** (75 min total), picks date & slot shown in `Asia/Colombo`, enters customer details + email, and clicks Confirm Booking. | `M2` (`29`–`36`) + `M3` (`52`) | `POST .../public/.../appointments` returns `201 Created`; Confirmation screen shows booking summary & concrete staff. |
| **5** | Inspect PostgreSQL via pgAdmin (`appointments`, `appointment_services`, `business_customers`). | `M2` + `M3` | `1` `Appointment` (`public_booking`), `2` `AppointmentService` rows (`sequence_order` `1` & `2`, snapshots, non-null `staff_member_id`), `1` deduplicated `BusinessCustomer` (`user_id = NULL`). |
| **6** | Repeat booking attempt (or fire concurrent request) for the exact same time window & staff member. | `M2` (`32`, `35`, `36`) | Slot disappears from `/availability/query`; direct/concurrent `POST` returns **HTTP `409 Conflict` `ProblemDetails`** with `traceId`; UI displays friendly reload alert. |
| **7** | Verify competing request could **not** double-book in PostgreSQL (`appointment_services`). | `M2` (`35`) | Only 1 active reservation exists for that staff/time window in DB. |
| **8** | Open Mailpit Web UI (`http://localhost:8025`) and inspect `notifications` table. | `M4` (`55`, `56`) + `SF-06` | Booking confirmation email appears in Mailpit inbox with times formatted in `Asia/Colombo`; `notifications.status = 'sent'`. |
| **9** | Owner opens Business Overview Dashboard (`DashboardPage`). | `M5` (`71`, `72`) | Dashboard shows today's appointment count (`>= 1`), upcoming appointment card with `pending` badge, and catalog/staff/customer counts. |
| **10** | Owner opens Appointment Detail, records a **Cash Deposit** (`PaymentMethod = cash`, `PaymentType = deposit`, `PaymentStatus = succeeded`, `< TotalAmount`), then refreshes Appointment Detail and Dashboard. | `M4` (`59`–`62`) + `M2` (`40`) + `M5` (`71`) | `PaymentSummary` displays **`partially-paid`** (`partiallyPaid` in API), accurate `paidAmount` & `remainingBalance`, `Appointment.Status` remains independent, and Dashboard reflects settled cash total. |

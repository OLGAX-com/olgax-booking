# Olgax Book — First Vertical-Slice API & Database Integration Contracts (CP-1.4)

**Project:** Olgax Book  
**Shared Baseline:** `develop` @ `14cf581`  
**Status:** Proposed CP-1.4 implementation contracts (no endpoints beyond `/api/health` exist on `develop` today)

---

## 1. Binding Contract & Persistence Conventions

Every endpoint, DTO, and cross-module interface in Slice 1 **must** obey:
1. **Route Prefix & Scoping:** All feature routes begin with `/api/v1/`. Business endpoints use `/api/v1/businesses/{businessId}/...` where `{businessId}` is verified against the authenticated user's active `BusinessMembership` on every request (`D2`, `SF-03`) — never trusted from body or URL alone.
2. **Direct DTO Responses:** Return response DTOs directly (`200 OK`, `201 Created` + `Location`, `204 No Content`). Do **not** wrap in a custom `{ data, success }` envelope. Never serialize EF Core / Domain entities.
3. **JSON & Enum Casing (`Program.cs`, `D4`):** Property names and dictionary keys use `camelCase`. JSON enums serialize as `camelCase` strings (`allowIntegerValues: false`), while PostgreSQL persists lowercase `snake_case` `varchar` (`Q2`, `Q9`) via `EnumSnakeCaseConverter<TEnum>`.
4. **Errors (`GlobalExceptionHandler`):** Throw `AppValidationException` (`400` `ValidationProblemDetails`), `UnauthorizedAppException` (`401`), `ForbiddenException` (`403` missing membership or insufficient role), `NotFoundException` (`404` missing or cross-business child ID per `D8`), and `ConflictException` (`409`). Never leak stack traces or cross-tenant existence hints.
5. **Pagination (`OLGAXBOOK-6`):** List routes take `PaginationQuery` (`page`, `pageSize`, `sortBy`, `sortDirection`) and return `PagedResponse<T>` (`items`, `page`, `pageSize`, `totalCount`, `totalPages`).
6. **Money (`D6`):** Response monetary values use `MoneyResponse { amount: decimal, currency: string }`. MVP application configuration permits `LKR` only on the currency-aware `char(3)` / `numeric(12,2)` schema.
7. **Dates & Timezones (`D3`):** Absolute timestamps use UTC `DateTimeOffset` (`TIMESTAMPTZ`, ISO-8601 `Z`). Calendar dates (`DateOnly`) and recurring rules (`TimeOnly`) are evaluated strictly in `Business.TimeZone`.

---

## 2. Proposed First-Slice HTTP Contract Matrix

### Step 1 — Business Owner Onboarding (`M1` — Mohamed H)

| Operation & Route | Method | Request DTO | Response DTO | Authorization | Relevant Entities | Error Cases | Downstream Dependencies |
|---|---|---|---|---|---|---|---|
| Register account<br>`/api/v1/auth/register` (`OLGAXBOOK-15`) | `POST` | `RegisterRequest` (`fullName`, `email`, `password`) | `UserResponse` (`id`, `fullName`, `email`, `isActive`) — `201 Created` *(no `PasswordHash`)* | Public (`auth` rate limit) | `ApplicationUser` | `400` invalid fields/weak password; `409` duplicate email; `429` rate limit | Consumed by `RegisterPage.tsx` (`16`) |
| Login<br>`/api/v1/auth/login` (`17`) | `POST` | `LoginRequest` (`email`, `password`) | `AuthSessionResponse` (`accessToken`, `expiresAtUtc`, `user`) + `Set-Cookie` `HttpOnly` refresh cookie — `200 OK` | Public (`auth` rate limit) | `ApplicationUser`, `RefreshToken` | `400` invalid body; `401` generic bad credentials; `403` `IsActive = false`; `429` | Unlocks `21` & `AuthContext` (`19`) |
| Refresh access token<br>`/api/v1/auth/refresh` (`18`) | `POST` | *(Reads `HttpOnly` refresh cookie)* | `AuthSessionResponse` + rotated `Set-Cookie` refresh cookie — `200 OK` | Public w/ valid cookie (`auth` rate limit) | `RefreshToken`, `ApplicationUser` | `401` missing/expired/revoked cookie *(triggers `token_family_id` revocation on reuse per `D1`)* | Consumed transparently by `apiClient.ts` (`9`) |
| Logout<br>`/api/v1/auth/logout` (`18`) | `POST` | *(Reads `HttpOnly` refresh cookie)* | `204 No Content` (clears cookie + revokes row) | Authenticated or cookie bearer | `RefreshToken` | `401` if invalid/missing auth when required | Wired to `AppHeader` logout (`19`) |
| Current user profile<br>`/api/v1/auth/me` (`17`) | `GET` | — | `CurrentUserResponse` (`id`, `fullName`, `email`, `isActive`) — `200 OK` | Authenticated (`SF-02` JWT) | `ApplicationUser` | `401` missing/expired token | Used by `AuthContext` bootstrap (`10`) |
| Create business workspace<br>`/api/v1/businesses` (`21`) | `POST` | `CreateBusinessRequest` (`name`, `slug`, `timeZone`, `currency`) | `BusinessResponse` (`id`, `name`, `slug`, `timeZone`, `currency`, `isActive`, `role`) — `201 Created` + `Location` | Authenticated (`SF-02` JWT; ignores body `ownerUserId`) | `Business`, `BusinessMembership` *(Owner, Active)* | `400` bad IANA timezone/currency (`LKR`)/slug regex/reserved slug; `409` duplicate slug | Unblocks `M3` (`45`, `47`) & `M5` (`65`) |
| List accessible businesses<br>`/api/v1/businesses` (`23`) | `GET` | Optional query | `IReadOnlyList<BusinessSummaryResponse>` (active memberships only) — `200 OK` | Authenticated (`SF-02` JWT) | `Business`, `BusinessMembership` | `401` unauthenticated | Drives `WorkspaceSwitcher` (`10`, `23`) |
| **Resolve public business by slug** *(Proposed `D10`, confirmation pending)*<br>`/api/v1/public/businesses/by-slug/{slug}` | `GET` | — | `PublicBusinessProfileResponse` (`id`, `name`, `slug`, `timeZone`, `currency`) — `200 OK` | Public (`public` rate limit) | `Business` (`IsActive = true`) | `404` unknown/inactive slug; `429` | Allows `/book/:slug` FE routing (`29`) |

---

### Step 2 — Business Configuration (`M5` Senu & `M3` Pavan)

| Owning Module | Operation & Route | Method | Request DTO | Response DTO | Authorization | Relevant Entities | Error Cases | Downstream Consumers |
|---|---|---|---|---|---|---|---|---|
| **M5** | Get / Update operational settings<br>`/api/v1/businesses/{businessId}/settings` (`65`) | `GET`, `PUT` | `UpdateBusinessSettingsRequest` (whitelisted typed keys: `publicBookingEnabled`, `minBookingLeadMinutes`, `maxAdvanceBookingDays`, `slotIntervalMinutes`, `cancellationNoticeHours`, `requireDeposit`, `sendConfirmationEmails`) | `BusinessSettingsResponse` — `200 OK` | `SF-03`: `Owner` / `Admin` (`Staff` `403` on `PUT`) | `BusinessSetting` (`UNIQUE (business_id, setting_key)`) | `400` unknown key/invalid range; `403` | `M2` (`30`, `31`), `M4` (`56`) |
| **M5** | Get / Replace operating hours<br>`/api/v1/businesses/{businessId}/business-hours` (`67`) | `GET`, `PUT` | `UpdateOperatingHoursRequest` (weekly periods `{ dayOfWeek, startTime, endTime }`) | `BusinessOperatingHoursResponse` — `200 OK` | `SF-03`: `Owner` / `Admin` write; `Owner`/`Admin`/`Staff` read | `BusinessOperatingHours`, locks parent `Business` (`Q10`) | `400` `endTime <= startTime` or overlap; `403` | `M2` (`30`) via `IBusinessOperatingHoursReader` |
| **M5** | List / Create / Delete holidays<br>`/api/v1/businesses/{businessId}/holidays` & `/{holidayId}` (`67`) | `GET`, `POST`, `DELETE` | `CreateHolidayRequest` (`date: DateOnly`, optional `name`) | `BusinessHolidayResponse` (`201`/`200`) / `204` | `SF-03`: `Owner` / `Admin` write; members read | `BusinessHoliday` (`UNIQUE (business_id, date)`) | `400` bad date; `404` cross-business; `409` duplicate date | `M2` (`30`) |
| **M3** | Authenticated Service CRUD & Status<br>`/api/v1/businesses/{businessId}/services` (`45`) | `GET`, `POST`, `PUT`, `PATCH`, `DELETE` | `CreateServiceRequest` / `UpdateServiceRequest` (`name`, `description`, `durationMinutes`, `price`) / `UpdateStatusRequest` | `PagedResponse<ServiceResponse>` / `ServiceResponse` (`MoneyResponse`) | `SF-03`: `Owner`/`Admin` write; members read | `Service` *(soft-deactivates if referenced)* | `400` `duration <= 0` or `price < 0`; `403`; `404` | `M2` (`29`, `34`), `M5` (`71`) |
| **M3** | Public active services<br>`/api/v1/public/businesses/{businessId}/services` (`45`) | `GET` | Query (`page`, `pageSize` optional) | `IReadOnlyList<PublicServiceResponse>` or `PagedResponse<PublicServiceResponse>` (`id`, `name`, `description`, `durationMinutes`, `price: MoneyResponse`) | Public (`public` rate limit) | `Service` (`IsActive = true`), `Business` (`IsActive = true`) | `404` unknown/inactive business; `429` | `M2` UI (`29`) |
| **M3** | Authenticated Staff CRUD<br>`/api/v1/businesses/{businessId}/staff` (`47`) | `GET`, `POST`, `PUT`, `DELETE` | `CreateStaffMemberRequest` / `UpdateStaffMemberRequest` (`fullName`, `jobTitle?`, `email?`, `phone?`) | `PagedResponse<StaffMemberResponse>` / `StaffMemberResponse` | `SF-03`: `Owner`/`Admin` write; members read | `StaffMember` (`UserId` nullable) | `400` missing name; `403`; `404` | `M3` (`49`–`51`), `M5` (`71`) |
| **M3** | Public eligible staff<br>`/api/v1/public/businesses/{businessId}/staff?serviceId=` (`47`) | `GET` | Optional `serviceId` filter | `IReadOnlyList<PublicStaffMemberResponse>` (`id`, `fullName`, `jobTitle` — **zero `email`/`phone`/`userId`**) | Public (`public` rate limit) | `StaffMember`, `StaffService` | `404` unknown business; `429` | `M2` UI (`29`) |
| **M3** | Staff-to-service assignments<br>`/api/v1/businesses/{businessId}/staff/{staffMemberId}/services` (`49`) | `GET`, `PUT` | `UpdateStaffServicesRequest` (`serviceIds: Guid[]`) | `StaffServicesResponse` — `200 OK` | `SF-03`: `Owner`/`Admin` write; members read | `StaffService`, `StaffMember`, `Service` | `400`/`404` cross-business `serviceId` or `staffMemberId` | `M2` (`29`, `30`, `34`) |
| **M3** | Staff recurring schedules<br>`/api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules` (`50`) | `GET`, `PUT` | `UpdateStaffSchedulesRequest` (weekly shifts `{ dayOfWeek, startTime, endTime, effectiveFrom?, effectiveTo? }`) | `IReadOnlyList<StaffScheduleResponse>` — `200 OK` | `SF-03`: `Owner`/`Admin` write; members read | `StaffSchedule` | `400` `endTime <= startTime` or overlap; `403`; `404` | `M2` (`30`) |
| **M3** | Staff availability exceptions<br>`/api/v1/businesses/{businessId}/staff/{staffMemberId}/exceptions` (`51`) | `GET`, `POST`, `DELETE` | `CreateStaffExceptionRequest` (`exceptionType`: `blocked` \| `extraAvailability`, `startAt`, `endAt`, `reason?`) | `StaffAvailabilityExceptionResponse` — `201` / `200` / `204` | `SF-03`: `Owner`/`Admin` write; members read | `StaffAvailabilityException` (`Q18`) | `400` `endAt <= startAt` or bad type; `404` | `M2` (`30`) |
| **M3** | Customers CRUD<br>`/api/v1/businesses/{businessId}/customers` (`52`) | `GET`, `POST`, `PUT` | `CreateCustomerRequest` / `UpdateCustomerRequest` (`fullName`, `email?`, `phone?`, `notes?`) | `PagedResponse<BusinessCustomerResponse>` / `BusinessCustomerResponse` | `SF-03`: `Owner`/`Admin` full; `Staff` restricted (`D2`) | `BusinessCustomer` (`NormalizedEmail` partial unique index `D7`) | `403`; `404`; `409` duplicate email in business | Internal `IBusinessCustomerService` used by `M2` (`34`) |

---

### Step 3 — Public Multi-Service Availability & Booking (`M2` — Aakil)

| Operation & Route | Method | Request DTO | Response DTO | Authorization | Relevant Entities | Error Cases | Concurrency & Downstream Rules |
|---|---|---|---|---|---|---|---|
| Public availability query<br>`/api/v1/public/businesses/{businessId}/availability/query` (`32`) | `POST` | `QueryAvailabilityRequest` (`date: YYYY-MM-DD`, ordered `services: [{ serviceId, staffMemberId? }]`; rejects/ignores `excludeAppointmentId`) | `AvailabilityResponse` (`date`, `businessTimeZoneId`, `totalDurationMinutes`, `slots: [{ startsAtUtc, endsAtUtc, serviceSegments: [{ serviceId, startsAtUtc, endsAtUtc, availableStaffMemberId }] }]`) — `200 OK` | Public (`public` rate limit) | Reads `Business`, `Service`, `StaffMember`, `StaffService`, `StaffSchedule`, `StaffAvailabilityException`, `BusinessOperatingHours`, `BusinessHoliday`, `BusinessSetting`, `Appointment`, `AppointmentService` | `400` empty services / invalid service/staff; `404` cross-business/inactive business; `429` | Returns `slots: []` cleanly (`200 OK`) when unavailable; leaks zero existing bookings or staff PII (`M2-F02`). |
| Authenticated availability query<br>`/api/v1/businesses/{businessId}/availability/query` (`32`) | `POST` | `QueryAvailabilityRequest` (supports optional `excludeAppointmentId`) | `AvailabilityResponse` — `200 OK` | `SF-03` active membership | Same as above | `400`, `401`, `403`, `404` | Required by `OLGAXBOOK-32` AC alongside public query. |
| **Create public guest booking** (`34`, `35`, `36`)<br>`/api/v1/public/businesses/{businessId}/appointments` | `POST` | `CreatePublicAppointmentRequest` (`startsAtUtc`, ordered `services: [{ serviceId, staffMemberId? }]`, `customer: { fullName, email, phone? }`, `customerNotes?`) — *email required (`D7`); client prices/totals/status ignored* | `PublicAppointmentConfirmationResponse` (`appointmentId`, `startsAtUtc`, `endsAtUtc`, `businessTimeZoneId`, `status`, `totalAmount: MoneyResponse`, `services: [{ serviceId, serviceName, durationMinutes, unitPrice: MoneyResponse, staffMemberId, staffName, startsAtUtc, endsAtUtc }]`, `customer`) — `201 Created` | Public (`public` rate limit) | Writes `Appointment` (`BookingSource = public_booking`, `Status = pending`), `AppointmentService[]` (`StaffMemberId NOT NULL` per `Q4`, snapshots per `Q6`), `BusinessCustomer` (via `IBusinessCustomerService` `D7`) | `400` empty/inactive services, missing guest email, cross-business staff; **`409 Conflict`** on concurrent unavailability after `SELECT ... FOR UPDATE`; `429` | **Locks candidate `StaffMember` rows sorted `Id ASC` (`D5`)**, re-checks sequential intervals post-lock, resolves concrete `StaffMemberId`, commits, then emits `AppointmentCreatedEvent` (`SF-06`) to `M4`. |

---

### Step 4 — Notifications & Cash Deposit Payments (`M4` Lakshika & `M2` Aakil)

| Owning Module | Operation & Route | Method | Request DTO | Response DTO | Authorization | Relevant Entities | Error Cases | Downstream Rules |
|---|---|---|---|---|---|---|---|---|
| **M4** | Confirmation Email Handler (`55`, `56`) | *In-Process Event* (`SF-06`) | `AppointmentCreatedEvent` (`businessId`, `appointmentId`) | Persists `Notification` (`channel = email`, `notificationType = appointment_confirmation`, `status = sent \| failed`) | System event handler | `Notification`, `Appointment`, `Business`, `BusinessCustomer`, `BusinessSetting` | SMTP down → logs `Notification.Status = failed` cleanly (**never** rolls back booking!) | Sends via **Mailpit** (`compose.yaml` SMTP `1025`, UI `8025`); formats times in `Business.TimeZone`; skips gracefully if no email. |
| **M4** | List / Record Manual Payment<br>`/api/v1/businesses/{businessId}/payments` (`59`, `62`) | `GET`, `POST` | `RecordPaymentRequest` (`appointmentId`, `paymentType`: `full` \| `deposit` \| `balance`, `paymentMethod`: `cash` \| `cardTerminal` \| `bankTransfer`, `paymentStatus`: `pending` \| `succeeded` \| `failed`, `amount`, `notes?`, `paymentReference?`) | `PagedResponse<PaymentResponse>` (`200`) / `PaymentResponse` (`MoneyResponse`) (`201`) | `SF-03`: **`Owner` / `Admin` only** (`Staff` `403` per `D2`) | `Payment` *(locks parent `Appointment` `SELECT ... FOR UPDATE` per `Q15`)* | `400` non-positive amount / over-payment reservation (`net_settled + pending_reserved + amount > total_amount` per `Q15`); `403` Staff; `404` cross-business `appointmentId` | Never mutates `Appointment.Status`. Currency must match `Appointment.Currency` (`LKR`). |
| **M4** | Aggregate Appointment Payment Summary<br>`/api/v1/businesses/{businessId}/appointments/{appointmentId}/payment-summary` (`60`) | `GET` | — | `AppointmentPaymentSummaryResponse` (`appointmentId`, `totalAmount: MoneyResponse`, `grossPaidAmount`, `depositPaidAmount`, `refundedAmount`, `netPaidAmount`, `remainingBalance?`, `status: AppointmentPaymentStatus`, `payments[]`, `refunds[]`) — `200 OK` | `SF-03`: Active members permitted to view appointment | Reads `Appointment`, `Payment`, `Refund` (`D9`, `Q16`) | `403`; `404` cross-business | Implements all **7 `Q16` statuses** (`paid`, `partiallyRefunded`, `pending`, `refunded`, `partiallyPaid`, `failed`, `unpaid`); omits `remainingBalance` when `refunded`. |
| **M2** | List Appointments<br>`/api/v1/businesses/{businessId}/appointments` (`38`) | `GET` | `PaginationQuery` + `status?`, `startDate?`, `endDate?`, `staffMemberId?`, `search?`, `sortBy` (`startsAtUtc` \| `createdAtUtc`), `sortDirection` | `PagedResponse<AppointmentListItemResponse>` — `200 OK` | `SF-03`: `Owner`/`Admin` all; `Staff` assigned only (`D2`) | `Appointment`, `AppointmentService`, `BusinessCustomer`, `StaffMember` | `400` `startDate > endDate` or invalid `sortBy`; `403` | Deterministic `.ThenBy(x => x.Id)` tie-breaker (`OLGAXBOOK-38`). |
| **M2** | Appointment Detail (with Payment Summary)<br>`/api/v1/businesses/{businessId}/appointments/{appointmentId}` (`40`) | `GET` | — | `AppointmentDetailResponse` (`appointment`, `services[]` snapshots, `customer`, `paymentSummary` from M4 `IPaymentSummaryService`) — `200 OK` | `SF-03`: `Owner`/`Admin` all; `Staff` assigned only (`D2`) | `Appointment`, `AppointmentService`, `BusinessCustomer` + M4 read contract | `403`; `404` cross-business | Preserves snapshots after catalog edits; renders `Appointment.Status` separately from `PaymentSummary`. |
| **M4** *(Optional)* | Manual Refund<br>`/api/v1/businesses/{businessId}/payments/{paymentId}/refund` (`63`) | `POST` | `CreateRefundRequest` (`amount`, `status`, `reason?`) | `RefundResponse` (`MoneyResponse`) — `201 Created` | `SF-03`: `Owner` / `Admin` only (`Staff` `403` per `D2`) | `Refund`, locks parent `Payment` `SELECT ... FOR UPDATE` (`D9`) | `400`/`409` exceeding captured (`pending + succeeded + req > payment.amount`) or refunding non-`succeeded` payment | Only `succeeded` refunds reduce `netPaidAmount`. |

---

### Step 5 — Business Dashboard (`M5` — Senu Dissanayaka)

| Operation & Route | Method | Query / Request | Response DTO | Authorization | Relevant Entities | Error Cases | Cross-Module Notes |
|---|---|---|---|---|---|---|---|
| Business Overview Dashboard<br>`/api/v1/businesses/{businessId}/dashboard/overview` (`71`) | `GET` | Optional `date=YYYY-MM-DD` (defaults to "today" in **`Business.TimeZone`**, never UTC midnight) | `DashboardOverviewResponse` (`date`, `businessTimeZoneId`, `todayTotalAppointments`, `statusBreakdown`, `upcomingAppointments[]`, `activeServicesCount`, `activeStaffCount`, `totalCustomersCount`, `recordedSettledRevenue: MoneyResponse`) — `200 OK` | `SF-03`: `Owner`/`Admin` full workspace; `Staff` scoped to own schedule (`D2`) | Reads `Business`, `Appointment`, `AppointmentService`, `Service`, `StaffMember`, `BusinessCustomer`, `Payment`, `Refund` (`M1`–`M4`) | `400` invalid date; `401`; `403` non-member | Computes net settled revenue from `Succeeded` `Payment` minus `Succeeded` `Refund` (zero forecasts or profit calculations per `module-feature-inventory.md` §6). |

---

## 3. Shared Internal Application Contracts (`OlgaxBook.Application`)

Freeze these C# interfaces in Wave 0 before parallel module PRs diverge:
1. **`ICurrentUser` (`SF-02`, M1):** Exposes `Guid? UserId`, `bool IsAuthenticated` strictly from validated JWT claims.
2. **`IBusinessAuthorizationService` (`SF-03`, M1):** Validates live `BusinessMembership` (`Status == Active`) in PostgreSQL and enforces `D2` permission policies (`Owner`/`Admin`/`Staff`), distinguishing missing membership (`403`) vs. cross-business child entity (`404`).
3. **`IEventPublisher` & `IEventHandler<in TEvent>` (`SF-06`, M4):** Dispatches `AppointmentCreatedEvent(Guid BusinessId, Guid AppointmentId)` in-process after transaction commit.
4. **`IBusinessSettingsReader` (`M5-F04`, M5):** Returns typed booking/notification settings with defaults for M2 & M4.
5. **`IBusinessOperatingHoursReader` (`M5-F05`, M5):** Returns `BusinessOperatingHours` periods for a weekday and `BusinessHoliday` status for a `DateOnly` date.
6. **`IBusinessCustomerService` (`M3-F07`, M3):** `ResolveOrCreateCustomerAsync(Guid businessId, string fullName, string? email, string? phone, bool requireEmail, CancellationToken ct)` enforcing `D7` normalization and no-overwrite reuse.
7. **`IPaymentSummaryService` (`M4-F04`, M4):** Computes authoritative `AppointmentPaymentSummaryResponse` from `Appointment.TotalAmount`, `Payment[]`, and `Refund[]` (`D4`, `D9`, `Q16`) for M2 Appointment Detail and M5 Dashboard.

---

## 4. Wire-to-DB-to-UI Enum Mapping & Schema Adequacy Check

| Domain Enum | API JSON (`camelCase`, `D4`) | PostgreSQL (`snake_case` + `CHECK`, `Q2`/`Q9`) | Frontend UI Component Prop (`src/lib/`) |
|---|---|---|---|
| `AppointmentStatus` | `pending`, `confirmed`, `completed`, `cancelled`, `noShow` | `'pending'`, `'confirmed'`, `'completed'`, `'cancelled'`, `'no_show'` | `AppointmentStatus.tsx`: `"pending"`, `"confirmed"`, `"completed"`, `"cancelled"`, **`"no-show"`** *(remove `"in_progress"` showcase mock)* |
| `BookingSource` (`Q17`) | `publicBooking`, `internalStaff` | `'public_booking'`, `'internal_staff'` | Display label mapper (`Public Booking` / `Internal Staff`) |
| `PaymentType` | `full`, `deposit`, `balance` | `'full'`, `'deposit'`, `'balance'` | Display label mapper |
| `PaymentMethod` (`Q7`) | `cash`, `cardTerminal`, `bankTransfer` | `'cash'`, `'card_terminal'`, `'bank_transfer'` | `RecordPaymentModal.tsx` select options |
| `PaymentTransactionStatus` | `pending`, `succeeded`, `failed`, `cancelled` | `'pending'`, `'succeeded'`, `'failed'`, `'cancelled'` | Transaction history badges |
| `RefundStatus` (`D9`) | `pending`, `succeeded`, `failed` | `'pending'`, `'succeeded'`, `'failed'` | Refund status display |
| `AppointmentPaymentStatus` (`Q16`) | `unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded` | *(Computed aggregate, not a column)* | `PaymentSummary.tsx`: `"unpaid"`, `"pending"`, `"failed"`, **`"partially-paid"`**, `"paid"`, **`"partially-refunded"`** *(union extension required in `SF-08-1`)*, `"refunded"` |

### Physical Schema Adequacy Statement
Cross-checking every DTO and business rule in Slice 1 against `20261202180231_001_PlatformBaseline.cs` (`OlgaxBookDbContext`) confirms:
- **Zero schema changes or new migrations are required** for the entire First Vertical Slice. All 26 MVP tables, composite tenant FKs `(business_id, id)`, `numeric(12,2)` money columns, `TIMESTAMPTZ` UTC timestamps, `EnumSnakeCaseConverter` `CHECK` constraints, and partial unique indexes (`NormalizedEmail`, `UserId`, `Slug`) are already in place on `develop` (`14cf581`).
- Any schema change discovered later must stop for team architectural review per `physical-database-schema.md` §18 rather than altering columns silently.

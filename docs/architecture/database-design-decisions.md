# Database Design Decisions

**Project:** Olgax Book
**Document:** Database Design Decisions
**Version:** 1.0 (proposed for team review)
**Status:** Decisions recorded; implementation details pending review

## 1. Purpose

This document records the database and data-modelling decisions that all modules must follow. It helps prevent incompatible entity designs and cross-business data leaks.

## 2. Accepted architectural decisions

| ID | Decision | Rationale |
|---|---|---|
| DB-001 | `Business` is the workspace entity | Avoids duplicating the business/workspace concept |
| DB-002 | Users and businesses are many-to-many through `BusinessMembership` | Supports users who work with multiple businesses |
| DB-003 | A business can have multiple owners | Supports shared business ownership |
| DB-004 | One shared PostgreSQL database is used | Fits the initial self-hostable modular-monolith deployment |
| DB-005 | Business operational records are business-scoped | Establishes tenant isolation |
| DB-006 | Staff profiles can exist without user accounts | Supports adding staff before inviting them |
| DB-007 | Customer profiles are business-specific | Prevents automatic cross-business customer-data sharing |
| DB-008 | Guest customer profiles are supported | Avoids requiring every customer to register |
| DB-009 | An appointment can contain multiple services | Supports multi-service bookings |
| DB-010 | Appointment-service lines preserve booking-time snapshots | Historical bookings remain accurate after catalogue changes |

## 3. Database conventions

### 3.1 Primary keys

Use UUID primary keys for core entities unless the team identifies a strong reason otherwise.

### 3.2 Naming

Use consistent C# and database naming conventions:

- C# entity and property names: `PascalCase`.
- PostgreSQL identifiers: physical identifier casing (`snake_case` vs. EF Core default quoted `PascalCase`, **`Q1`**, plus renamed Identity tables vs. default `AspNet*`, **`Q8`**) remains **pending** physical schema sign-off. Do not let individual modules mix conventions.
- Foreign keys: `<ReferencedEntity>Id`, for example `BusinessId`.
- Junction entities: explicit names such as `BusinessMembership`, `StaffService`, and `AppointmentService`.

### 3.3 Timestamps, operating hours, and holidays

- Store actual instants in PostgreSQL `timestamp with time zone` (`TIMESTAMPTZ`).
- Use UTC instants in application logic and API contracts.
- Store a business IANA time-zone identifier in `Business.TimeZone`.
- **`BusinessOperatingHours` (`D3`):** Support multiple non-overlapping periods per `(BusinessId, DayOfWeek)` stored as business-local `TIME` (`TimeOnly`) values (`StartTime < EndTime` enforced via validation and database check constraint); a weekday with zero rows represents a closed day. Overnight periods crossing midnight are Post-MVP. Exact physical non-overlap enforcement mechanism (transactional locking vs. `btree_gist` exclusion constraint, **`Q10`**) remains **pending** physical schema sign-off.
- **`BusinessHoliday` (`D3`):** Support full-day closures only in MVP using calendar `DATE` (`DateOnly`); prevent duplicate holiday entries for the same business and date (D3 notes a unique constraint on `(BusinessId, Date)`, subject to physical schema sign-off). Partial-day holiday overrides are Post-MVP.
- **`StaffSchedule` (`D3` alignment):** Use local `TIME` (`TimeOnly`) values interpreted in `Business.TimeZone` plus optional `DATE` effective bounds.
- Agree on a consistent audit convention, such as `CreatedAt` and `UpdatedAt`, for mutable entities.

### 3.4 Money and currencies

- Use PostgreSQL `numeric(12,2)` and C# `decimal` for monetary amounts (`D6`). Do not use floating-point types for money.
- Store standard ISO 4217 three-letter currency codes (`Business.Currency`, `Appointment.Currency`, `Payment.Currency`). Snapshot `Currency` on `Appointment` and `Payment` (`AppointmentService` price snapshots inherit `Appointment.Currency`) (`D6`).
- **`LKR` is the only enabled MVP currency** in application validation/configuration, while the database schema remains **currency-aware** (`CHAR(3)`/`VARCHAR(3)` without an LKR-only database constraint) so additional ISO 4217 currencies can be enabled later without schema migrations (`D6`). Never silently convert currencies.

### 3.5 Nullability

Make fields nullable only when the business workflow genuinely permits missing values:

- `StaffMember.UserId` is nullable (login-free staff profiles supported).
- `BusinessCustomer.UserId` and `BusinessCustomer.Email` / `NormalizedEmail` are nullable (`D7`; guest email is required only on public self-service booking `M2-F03`).
- Optional provider references and payment timestamps are nullable until those events occur.
- Physical nullability of `AppointmentService.StaffMemberId` (`Q4`) and `Refund.Reason` (`Q11`), plus optional business profile / internal note fields (`Q12`), remain **pending** team confirmation.

### 3.6 Statuses

- **Approved API JSON wire format (`D4`, `D9`):** Serialized as **`camelCase` strings** (`AppointmentStatus`: `pending`, `confirmed`, `completed`, `cancelled`, `noShow`; `PaymentTransactionStatus`: `pending`, `succeeded`, `failed`, `cancelled`; `AppointmentPaymentStatus`: `unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded`; `RefundStatus`: `pending`, `succeeded`, `failed`).
- **Pending database storage choice (`Q2`, `Q9`):** Whether PostgreSQL stores enums as `varchar` strings (and if so, `PascalCase` vs. `camelCase`) vs. integer ordinals vs. PostgreSQL `ENUM` types remains **pending** physical schema sign-off. A separate lookup table is unnecessary unless administrators need dynamic runtime status management.

### 3.7 JSONB

Use JSONB only for genuinely flexible configuration or provider payloads, such as integration configuration, webhook payloads, audit metadata, and setting values. Do not put core relational data into JSONB merely to avoid defining tables.

### 3.8 Authentication tokens and business slugs

- **Refresh tokens (`D1`):** Persist 7-day refresh tokens **hashed in PostgreSQL** (linked to ASP.NET Core Identity `User`), supporting atomic rotation on use, logout revocation, and token-reuse detection/session revocation. *(Technical recommendation pending physical schema sign-off: target `IdentitySchemaVersions.Version2` so unused passkey tables are omitted in MVP; Identity context scope [`Q13`] and Identity table naming [`Q8`] remain pending.)*
- **Business slugs (`D10`):** Store `Business.Slug` in lowercase (`a–z`, `0–9`, `-`; no leading/trailing/consecutive hyphens), reject reserved system routes in application validation, and enforce **global uniqueness** via a PostgreSQL unique index. Slugs are **immutable in the MVP**.

## 4. Multi-business isolation

1. Treat `BusinessId` as a tenant boundary.
2. Resolve the authenticated user's active membership before executing business-scoped operations.
3. Enforce authorization in the backend, not only in the frontend.
4. Filter reads and scope writes by the authorized business.
5. Validate that related records belong to the same business.
6. Prefer composite constraints and foreign keys to prevent cross-business references.
7. Never rely on an incoming `BusinessId` alone as proof of access.

### Composite relationship example

For an appointment customer relationship:

- `BusinessCustomer` has a unique key on `(BusinessId, Id)`.
- `Appointment` references `(BusinessId, BusinessCustomerId)`.

This prevents an appointment for one business from referencing another business's customer.

Apply the same principle to appointment services, staff, resources, and payments where appropriate.

## 5. Membership and ownership rules

- Allow multiple active `Owner` memberships for one business while enforcing the **last-active-owner safeguard** (`D2`; `Owner` only may transfer ownership or remove/demote another `Owner`).
- Define role permissions centrally (`Owner`, `Admin`, `Staff` per `D2`).
- **Immediate revocation (`D2`):** Revoked memberships must immediately lose access, including through existing active JWT sessions (check current active membership status in storage/cache per request).
- Keep platform administrator authorization separate from business membership roles (`M1-F10`, Post-MVP).
- **Pending physical decisions (`Q3`, `Q14`):** Confirm whether revoked memberships retain historical rows via a partial unique index `(BusinessId, UserId) WHERE Status <> 'Revoked'` vs. reactivating a strict `UNIQUE (BusinessId, UserId)` row (`Q3`), and whether pending invitations live solely in `BusinessInvitation` rather than duplicating `BusinessMembership.Status = Invited` (`Q14`).

## 6. Staff and customer rules

### Staff

`StaffMember` is a business-owned profile. It may optionally reference a global `User` (nullable `UserId`).

A staff member who needs authenticated access must also have an appropriate active `BusinessMembership` for the same business. A staff profile without a user account does not need a membership.

### Customers

`BusinessCustomer` is a business-owned profile. `UserId` and `Email` are nullable (`D7`; guest email is required only on public self-service booking `M2-F03`).

- **Normalization & partial unique index (`D7`):** Trim and lowercase emails (`NormalizedEmail`), normalizing blank inputs to `null`. Enforce uniqueness via a PostgreSQL partial unique index on `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL`, allowing multiple `null`-email walk-in profiles per business.
- **Deduplication without overwrite (`D7`):** Reuse an existing matching `(BusinessId, NormalizedEmail)` profile on repeat bookings without automatically overwriting its existing `FullName` or `Phone`.
- Customer information, notes, and history are isolated per business; `Staff` access is restricted strictly to customers for their assigned appointments (`D2`).

## 7. Appointment, scheduling, and payment rules

- `Appointment` is the parent booking; `AppointmentService` represents each selected service line (`>= 1` line per appointment).
- Each `AppointmentService` stores booking-time `ServiceNameSnapshot`, `DurationMinutesSnapshot`, and `UnitPriceSnapshot` (inheriting `Appointment.Currency` per `D6`).
- **Sequential MVP scheduling (`D5`):** Multiple services within an appointment execute sequentially in request order (parallel/overlapping services, fixed numeric service caps, and `btree_gist` exclusion constraints on bookings are deferred).
- **Booking concurrency protocol (`D5`):** All booking-creation and rescheduling paths execute inside a PostgreSQL transaction, acquire **`SELECT ... FOR UPDATE` locks on relevant `StaffMember` rows in deterministic sorted order (`Id ASC`)**, re-check slot availability after acquiring locks, persist concrete `StaffMemberId` allocations (where applicable; physical `NOT NULL` vs. nullable `Q4` pending), and return **`409 Conflict`** if revalidation confirms the slot is unavailable.
- **Dedicated `Refund` entity & concurrency (`D9`):** Model refunds as a separate `Refund` entity (`Amount > 0`; `Status`: `pending`, `succeeded`, `failed`). Support multiple partial refunds against a captured `Payment`, preserve full history, count both `pending` and `succeeded` refunds against remaining refundable balance inside a transaction that locks the parent **`Payment` row via `SELECT ... FOR UPDATE`**, and update captured/net paid totals only when a refund reaches `succeeded`.
- *Technical recommendations pending physical schema sign-off:* Enforce a consistent lock hierarchy (`Businesses` → `Services` → `StaffMembers` → `Appointments` → `Payments`) covering `FOR SHARE` / `FOR UPDATE` coordination for concurrent service/eligibility/operating-hours/payment-transition writes, a bounded lock-retry strategy for concurrent reschedules, and pending-payment reservation policy (`Q15`).

## 8. Referential integrity and deletion

- Use foreign keys (`ON DELETE RESTRICT` recommended on operational/financial history) for relational integrity; adding composite tenant keys/FKs `(BusinessId, Id)` where feasible remains a technical recommendation pending physical schema sign-off (see §4 and `logical-erd.md`).
- **Soft deactivation (`D8`):** Use soft deactivation (`IsActive = false`) for `Business` *(or `Status` per pending `Q5`)*, `Service`, `StaffMember`, and future `BusinessResource`.
- **Historical retention (`D8`):** Preserve historical `Appointment`, `AppointmentService`, `BusinessCustomer`, `Payment`, `Refund`, and `BusinessAuditLog` records; never hard-delete customers or catalog items referenced by historical bookings or payments. Hard deletion is restricted strictly to non-historical ephemeral rows where explicitly appropriate.
- Add indexes for foreign keys, `NormalizedEmail` partial uniqueness (`D7`), `Business.Slug` global uniqueness (`D10`), and common query paths.

## 9. Security and secrets

- Never commit `.env`, database passwords, API keys, or provider credentials.
- Do not store payment credentials or integration secrets as plain text.
- Restrict access to customer notes and personal data.
- Audit sensitive administrative operations where appropriate.
- Consider PostgreSQL row-level security only as an additional defence after the application authorization design is understood; it does not replace backend authorization.

## 10. Migration policy

Do not create EF Core migrations until:

1. The logical ERD has been reviewed by all module owners.
2. Cross-module entity ownership and relationships are agreed.
3. Required fields, nullability, and deletion behavior are decided.
4. The physical schema and naming conventions are agreed.
5. The team has reviewed the migration plan.

Migrations should be created and reviewed through the agreed development branch and pull-request workflow. Avoid multiple team members independently creating conflicting initial migrations.

## 11. Open decisions for team review (`Q1`–`Q16` — Pending Physical Schema Sign-Off)

High-level architectural decisions `D1`–`D10` are finalised in `architecture-decision-clarification-register.md`. Before generating `001_PlatformBaseline`, all five module owners must explicitly review and approve the following physical-schema items:

- **Q1 — PostgreSQL identifier casing:** `snake_case` via `EFCore.NamingConventions` vs. EF Core default quoted `PascalCase`.
- **Q2 — Enum database storage format:** `varchar` strings (+ `CHECK` constraints) vs. integer ordinals vs. PostgreSQL `ENUM` types (API JSON remains `camelCase` per `D4`).
- **Q3 — `BusinessMembership` revocation & re-invitation key:** Partial unique index `(BusinessId, UserId) WHERE Status <> 'Revoked'` retaining history vs. strict `(BusinessId, UserId)` reactivation.
- **Q4 — `AppointmentService.StaffMemberId` DB nullability:** `NOT NULL` in MVP DB aligned with `D5` concrete staff allocation vs. nullable in DB with explicit unstaffed-service handling.
- **Q5 — `Business.Status` vs. `Business.IsActive`:** Status enum (`Active`/`Inactive`/`Suspended`) vs. boolean flag.
- **Q6 — `Appointment.TotalAmount` & `BookingReference`:** Persisting server-maintained `TotalAmount` vs. sum-derived queries, and whether to add an immutable `BookingReference` column (`UNIQUE (BusinessId, BookingReference)`).
- **Q7 — `Payment.PaymentMethod` & `Notes`:** Dedicated manual `PaymentMethod` + nullable `Notes` columns on `Payment` for `M4-F04`.
- **Q8 — Identity table naming:** Clean names (`users`, `roles`, etc.) vs. default `AspNet*` table names.
- **Q9 — PostgreSQL enum string casing (if Q2 uses `varchar`):** Default `PascalCase` strings vs. `camelCase` strings in DB columns.
- **Q10 — `BusinessOperatingHours` overlap enforcement:** Transactional `Business` row lock + application overlap check vs. `btree_gist` PostgreSQL exclusion constraint (`EXCLUDE USING gist`).
- **Q11 — `Refund.Reason` nullability:** `NOT NULL` vs. nullable (`D9` specifies `Reason` without mandating nullability).
- **Q12 — Optional profile & note columns:** Exact optional `Business` contact/address columns (`M1-F06`) and whether `Appointment.InternalNotes` is included in MVP.
- **Q13 — Identity DbContext scope:** 7-table `IdentityDbContext` (supporting future `M1-F10` `PlatformAdmin` cleanly) vs. 4-table `IdentityUserContext` *(targeting `IdentitySchemaVersions.Version2` to omit unused MVP passkey tables remains a technical recommendation pending physical schema sign-off)*.
- **Q14 — Invitation lifecycle source of truth:** Removing `Invited` from `BusinessMembership.Status` so `BusinessInvitation` is the sole invitation state vs. retaining both.
- **Q15 — Pending-payment reservation policy:** Whether `Pending` payments reserve against `Appointment.TotalAmount` at creation in addition to `Pending → Succeeded` overpayment validation.
- **Q16 — Payment aggregate edge case:** Whether `AppointmentPaymentStatus` resolves to `pending` or `refunded` when all prior settled funds are refunded while a new `Pending` payment is in flight (alongside confirming `totalAmount = 0` with zero payment attempts → `paid`).
- *(Technical recommendations for extended resource locking — `Businesses` `FOR SHARE`, `Services`/`StaffServices` lock ordering, `NormalizedEmail` unique DB index override on `Users`, and audit retention/archival windows — should also be confirmed during the physical schema review.)*

## 12. Approval record

| Reviewer | Module | Status | Date / notes |
|---|---|---|---|
| Mohamed H | Platform & Authentication | Pending | |
| Aakil MPM | Booking & Appointments | Pending | |
| Gonamadawaththa PM | Services & Resources | Pending | |
| Munasingha LALK | Integrations | Pending | |
| Dissanayaka DMDS | Business Administration | Pending | |

Update this table only after each reviewer has actually reviewed and approved the documents.

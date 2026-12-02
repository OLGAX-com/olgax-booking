# Database Design Decisions

**Project:** Olgax Book
**Document:** Database Design Decisions
**Version:** 1.1 (Aligned with approved `physical-database-schema.md`)
**Status:** Approved through delegated Project Lead authority (2026-12-02; see `physical-database-schema.md`)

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
- PostgreSQL identifiers: lowercase `snake_case` across all tables, columns, keys, constraints, and indexes (`Q1`), retaining standard ASP.NET Core Identity logical table names mapped to `snake_case` (`asp_net_*`, `Q8`). Do not let individual modules mix conventions.
- Foreign keys: `<ReferencedEntity>Id`, for example `BusinessId`.
- Junction entities: explicit names such as `BusinessMembership`, `StaffService`, and `AppointmentService`.

### 3.3 Timestamps, operating hours, and holidays

- Store actual instants in PostgreSQL `timestamp with time zone` (`TIMESTAMPTZ`).
- Use UTC instants in application logic and API contracts.
- Store a business IANA time-zone identifier in `Business.TimeZone`.
- **`BusinessOperatingHours` (`D3`, `Q10`):** Support multiple non-overlapping periods per `(BusinessId, DayOfWeek)` stored as business-local `TIME` (`TimeOnly`) values (`StartTime < EndTime` enforced via validation and database check constraint); a weekday with zero rows represents a closed day. Overnight periods crossing midnight are Post-MVP. Non-overlap is validated transactionally while locking the parent `businesses` row (`Q10`; coordinated with §7 and `physical-database-schema.md` §12).
- **`BusinessHoliday` (`D3`):** Support full-day closures only in MVP using calendar `DATE` (`DateOnly`); prevent duplicate holiday entries for the same business and date via `UNIQUE (business_id, date)` (approved in `physical-database-schema.md`). Partial-day holiday overrides are Post-MVP.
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
- `AppointmentService.StaffMemberId` is **`NOT NULL`** (`Q4`; concrete eligible staff member resolved before persisting per `D5`). `Refund.Reason` is nullable (`Q11`). Optional business contact/address columns, `businesses.business_type`, and `appointments.internal_notes` are omitted from MVP (`Q12`).

### 3.6 Statuses

- **Approved API JSON wire format (`D4`, `D9`, `Q17`–`Q20`):** Serialized as **`camelCase` strings** (`AppointmentStatus`: `pending`, `confirmed`, `completed`, `cancelled`, `noShow`; `PaymentTransactionStatus`: `pending`, `succeeded`, `failed`, `cancelled`; `AppointmentPaymentStatus`: `unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded`; `RefundStatus`: `pending`, `succeeded`, `failed`; plus `Q17`–`Q20` in `physical-database-schema.md` §10).
- **Approved database storage (`Q2`, `Q9`, `Q17`–`Q20`):** Persist all MVP enums as lowercase `snake_case` `varchar` strings guarded by PostgreSQL `CHECK` constraints (`physical-database-schema.md` §10). A separate lookup table is unnecessary unless administrators need dynamic runtime status management.

### 3.7 JSONB

Use JSONB only for genuinely flexible configuration or provider payloads, such as integration configuration, webhook payloads, audit metadata, and setting values. Do not put core relational data into JSONB merely to avoid defining tables.

### 3.8 Authentication tokens and business slugs

- **Refresh tokens (`D1`, `Q8`, `Q13`):** Persist 7-day refresh tokens **hashed in PostgreSQL** (linked to ASP.NET Core Identity `asp_net_users`), supporting atomic rotation on use (`replaced_by_token_id` with `ON DELETE SET NULL`), logout revocation, and `token_family_id` reuse detection/session revocation. Approved Identity configuration: 7-table `IdentityDbContext` targeting `IdentitySchemaVersions.Version2` (excluding passkey tables), `snake_case` `asp_net_*` tables, `asp_net_users.is_active BOOLEAN NOT NULL DEFAULT TRUE`, and unique partial `normalized_email` index (`physical-database-schema.md` §5.1).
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
- **Approved membership & invitation lifecycle (`Q3`, `Q14`):** Enforce one membership row per `(business_id, user_id)` via `UNIQUE (business_id, user_id)`. Retain revoked rows rather than deleting them or creating duplicate lifecycle rows, and clear `revoked_at = NULL` upon reactivation. Allowed membership statuses are `active`, `suspended`, and `revoked` (do not use `invited` as a membership status). `business_invitations` owns the pending invitation lifecycle; accepting an invitation creates or reactivates the membership row (`physical-database-schema.md` §5.2).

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
- **Booking concurrency protocol (`D5`, `Q4`):** All booking-creation, rescheduling, and staff-reassignment paths execute inside a PostgreSQL transaction, acquire **`SELECT ... FOR UPDATE` locks on relevant `staff_members` rows in deterministic sorted order (`id ASC`)**, re-check slot availability after acquiring locks, persist a concrete `staff_member_id` (`NOT NULL` per `Q4`), and return **`409 Conflict`** if revalidation confirms the slot is unavailable.
- **Dedicated `Refund` entity & concurrency (`D9`, `Q11`, `Q15`):** Model refunds as a separate `refunds` entity (`amount > 0`; `reason` nullable per `Q11`; `status`: `pending`, `succeeded`, `failed`). Support multiple partial refunds against a captured `Payment`, preserve full history, count both `pending` and `succeeded` refunds against remaining refundable balance inside a transaction that locks the parent **`payments` row via `SELECT ... FOR UPDATE`** (for both refund creation and transitions), and update captured/net paid totals only when a refund reaches `succeeded`. Pending payments reserve against `appointments.total_amount` under an `appointments` row lock (`Q15`; `pending → succeeded` locks `appointments` then `payments`).
- **Approved extended lock hierarchy (`physical-database-schema.md` §12):** Follow canonical lock acquisition order `businesses` → `services` → `staff_members` → `appointments` → `payments` across booking, rescheduling, staff reassignment, soft deactivation, operating-hours/schedule edits, payments, and refunds, with bounded retry on concurrent reschedules and `40P01` deadlock handling (does not claim universal deadlock freedom).

## 8. Referential integrity and deletion

- Use foreign keys (`ON DELETE RESTRICT` on operational, catalog, and financial history) and composite tenant keys/FKs `(business_id, id)` where specified in `physical-database-schema.md` §5 and §7 (`ON DELETE SET NULL` is used on `refresh_tokens.replaced_by_token_id` to support safe expired-token purging).
- **Soft deactivation (`D8`, `Q5`):** Use soft deactivation (`is_active = false`) for `businesses` (`Q5`), `services`, `staff_members`, `asp_net_users`, and future `business_resources`.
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

## 11. Resolved physical-schema decisions (`Q1`–`Q20`)

High-level architectural decisions `D1`–`D10` (in `architecture-decision-clarification-register.md`) and physical-schema decisions **`Q1`–`Q20`** plus implementation-level technical recommendations (in `physical-database-schema.md` §3 and §3.1) have been **approved through delegated Project Lead authority on 2026-12-02**:

- **Q1 & Q8:** Lowercase `snake_case` PostgreSQL identifiers; standard Identity table names mapped to `snake_case` (`asp_net_*`).
- **Q2, Q9 & Q17–Q20:** Lowercase `snake_case` `varchar` enum storage with PostgreSQL `CHECK` constraints (`camelCase` in API JSON); final MVP enum sets approved for `appointments.booking_source` (`Q17`), `staff_availability_exceptions.exception_type` (`Q18`), `notifications.status` (`Q19`), and `notifications.notification_type` (`Q20`).
- **Q3 & Q14:** One membership row per `(business_id, user_id)` (`UNIQUE`), retaining revoked rows and clearing `revoked_at` on reactivation; statuses `active`, `suspended`, `revoked` only (no `invited`); `business_invitations` owns pending invitations.
- **Q4:** `appointment_services.staff_member_id` is `NOT NULL` (concrete eligible staff resolved before persisting).
- **Q5:** `businesses.is_active BOOLEAN NOT NULL DEFAULT TRUE`.
- **Q6:** Persist `appointments.total_amount numeric(12,2) NOT NULL` + service line snapshots; omit `booking_reference` in MVP.
- **Q7:** Required manual `payments.payment_method` (`cash`, `card_terminal`, `bank_transfer`); nullable `notes`/`provider_reference`; `paid_at` enforced in Application logic.
- **Q10:** Transactional parent `businesses` row lock for non-overlapping `business_operating_hours`.
- **Q11:** `refunds.reason` is nullable (`text NULL`).
- **Q12:** Omit unapproved optional business contact/address columns, `businesses.business_type`, and `appointments.internal_notes` from MVP.
- **Q13:** 7-table `IdentityDbContext` targeting `IdentitySchemaVersions.Version2` (passkeys excluded) with `asp_net_users.is_active BOOLEAN NOT NULL DEFAULT TRUE`.
- **Q15 & Q16:** Pending payments reserve against `appointments.total_amount` (`appointments` → `payments` lock order on `pending → succeeded`); deterministic 7-status aggregate payment precedence including zero-value → `paid`, refunded + new `pending` → `pending`, and re-payment after partial refund → `partiallyRefunded`.

## 12. Approval record

| Field | Record |
|---|---|
| **Approval status** | **Approved through delegated Project Lead authority** |
| **Approver** | Project Lead |
| **Approval date** | `2026-12-02` |
| **Delegation basis** | All five team members (Mohamed H, Aakil MPM, Gonamadawaththa PM, Munasingha LALK, Dissanayaka DMDS) delegated decision-making authority to the Project Lead to approve architecture and database-design decisions. |
| **Authoritative physical schema** | `docs/architecture/physical-database-schema.md` (`Q1`–`Q20`, 26 MVP tables, ready for `001_PlatformBaseline`). |
| **Individual member signatures** | Not separately collected (not fabricated). |

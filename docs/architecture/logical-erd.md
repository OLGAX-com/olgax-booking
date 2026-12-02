# Olgax Book Logical ERD

**Project:** Olgax Book
**Document:** Logical Entity Relationship Diagram
**Version:** 1.1 (Aligned with approved `physical-database-schema.md`)
**Status:** Logical model aligned with physical schema approved through delegated Project Lead authority (2026-12-02)

## 1. Scope

This document describes the initial logical data model for the five Olgax Book modules. It identifies entities, ownership, and relationships without committing to final PostgreSQL column types, indexes, or EF Core configurations.

The model follows these confirmed decisions:

- `Business` represents a workspace.
- Users and businesses have a many-to-many relationship through `BusinessMembership`.
- A business may have multiple owners.
- Staff profiles may exist without login accounts.
- Customer profiles are business-specific and may be guest profiles.
- One appointment may contain multiple services.

## 2. Logical ERD

```mermaid
erDiagram
    User ||--o{ RefreshToken : holds
    User ||--o{ BusinessMembership : joins
    Business ||--o{ BusinessMembership : has
    Business ||--o{ BusinessInvitation : issues
    StaffMember o|--o{ BusinessInvitation : optionally_links

    Business ||--o{ Service : offers
    Business ||--o{ StaffMember : employs
    Business ||--o{ BusinessResource : owns
    Business ||--o{ BusinessCustomer : serves
    Business ||--o{ Appointment : receives
    Business ||--o{ BusinessOperatingHours : opens
    Business ||--o{ BusinessHoliday : closes

    User o|--o{ StaffMember : optionally_links
    User o|--o{ BusinessCustomer : optionally_links

    StaffMember ||--o{ StaffService : assigned
    Service ||--o{ StaffService : provided_by

    StaffMember ||--o{ StaffSchedule : has
    StaffMember ||--o{ StaffAvailabilityException : has

    BusinessCustomer ||--o{ Appointment : books
    Appointment ||--|{ AppointmentService : contains
    Service ||--o{ AppointmentService : selected
    StaffMember ||--o{ AppointmentService : performs

    Appointment ||--o{ AppointmentResource : reserves
    BusinessResource ||--o{ AppointmentResource : allocated

    Appointment ||--o{ Payment : has
    Payment ||--o{ Refund : refunds

    Business ||--o{ Notification : generates
    Business ||--o{ BusinessSetting : configures
    Business ||--o{ BusinessAuditLog : records
    Business ||--o{ ExternalIntegration : connects
    ExternalIntegration ||--o{ WebhookEvent : receives
```

**Cardinality & scope note:** The diagram expresses the intended logical relationships, including both MVP entities and deferred Post-MVP entities (`BusinessResource`, `AppointmentResource`, `ExternalIntegration`, `WebhookEvent` — clearly labeled below). Some minimum cardinalities (such as requiring at least one `AppointmentService` per appointment) are enforced in application logic; physical table and column definitions (including `appointment_services.staff_member_id NOT NULL` per approved `Q4`) are authoritatively specified in `physical-database-schema.md`.

## 3. Entity catalogue

### Module 1 — Platform, Authentication & User Management

#### User
Global account identity backed by ASP.NET Core Identity (`D1`). A user can have memberships in multiple businesses. *(Approved physical schema per `Q8`/`Q13` in `physical-database-schema.md`: 7-table `IdentityDbContext` targeting `IdentitySchemaVersions.Version2` with `snake_case` tables `asp_net_*`, excluding passkeys, and `asp_net_users.is_active BOOLEAN NOT NULL DEFAULT TRUE`.)*

Suggested fields: `Id`, `FullName`, `Email`, `PasswordHash` (ASP.NET Core Identity), `IsActive`, `CreatedAt`, `UpdatedAt`.

#### RefreshToken
Persisted refresh-token session entity linked to `User` (`D1`). Stores hashed refresh tokens (7-day lifetime, rotated atomically on use, revoked on logout, with reuse detection/session revocation).

Suggested fields: `Id`, `UserId`, `TokenFamilyId`, `TokenHash`, `ExpiresAt`, `RevokedAt` (nullable), `ReplacedByTokenId` (nullable, `ON DELETE SET NULL`), `CreatedAt` *(approved in `physical-database-schema.md`)*.

#### Business
Workspace and tenant root for operational data.

Suggested fields: `Id`, `Name`, `Slug` (**D10:** globally unique, case-insensitive lowercase, reserved route validation, immutable in MVP), `IsActive` (`BOOLEAN NOT NULL DEFAULT TRUE` per approved `Q5`), `TimeZone` (IANA identifier, `D3`), `Currency` (ISO 4217 code, `D6`; currency-aware schema with `LKR` only enabled MVP currency in app configuration), `CreatedAt`, `UpdatedAt`. *(Per approved `Q12`, `BusinessType` and unapproved optional contact/address fields are omitted from the MVP physical schema.)*

#### BusinessMembership
Associates a user with a business and defines business-level role (`Owner`, `Admin`, `Staff`) and status (`active`, `suspended`, `revoked`; no `invited` status per approved `Q3`/`Q14`).

Suggested fields: `Id`, `UserId`, `BusinessId`, `Role`, `Status`, `JoinedAt`, `RevokedAt` (nullable; cleared on reactivation), `CreatedAt`, `UpdatedAt`.

Rules (`D2`, `Q3`, `Q14`): Multiple users may hold the `Owner` role for one business (subject to the last-owner safeguard); revoked memberships lose access immediately across existing sessions while preserving historical records. Enforce one row per `(business_id, user_id)` via `UNIQUE (business_id, user_id)` (reactivating revoked rows and clearing `revoked_at` upon invitation acceptance); `BusinessInvitation` owns the pending invitation lifecycle.

#### BusinessInvitation *(MVP `M1-F08` — approved in `physical-database-schema.md`)*
Owns pending business membership invitations (`M1-F08`, `Q14`: single-use, time-limited, hashed token, optional `StaffMemberId` link within the same business).

Suggested fields: `Id`, `BusinessId`, `Email`, `NormalizedEmail`, `Role`, `StaffMemberId` (nullable), `InvitedByUserId`, `TokenHash`, `Status`, `ExpiresAt`, `AcceptedAt` (nullable), `CreatedAt`, `UpdatedAt`.

### Module 3 — Services, Staff & Resource Management

#### Service
A service offered by a business. Soft-deactivated (`IsActive = false`) per `D8` to preserve booking history.

Suggested fields: `Id`, `BusinessId`, `Name`, `Description`, `DurationMinutes`, `Price`, `IsActive`, `CreatedAt`, `UpdatedAt`.

#### StaffMember
Business-specific staff profile (`IsActive` soft deactivation per `D8`). `UserId` is nullable (login account optional).

Suggested fields: `Id`, `BusinessId`, `UserId` (nullable), `FullName`, `Email` (nullable), `Phone` (nullable), `JobTitle` (nullable), `IsActive`, `CreatedAt`, `UpdatedAt`.

#### StaffService
Join entity between `StaffMember` and `Service`, representing which staff members can perform which services. *(Includes `BusinessId` for composite tenant FKs per approved `physical-database-schema.md`.)*

Suggested fields: `BusinessId`, `StaffMemberId`, `ServiceId`, `CreatedAt`.

#### StaffSchedule
Recurring working schedule for a staff member (`TimeOnly` in `Business.TimeZone`). *(Includes `BusinessId` for composite tenant FKs per `physical-database-schema.md`.)*

Suggested fields: `Id`, `BusinessId`, `StaffMemberId`, `DayOfWeek`, `StartTime`, `EndTime`, `EffectiveFrom` (nullable), `EffectiveTo` (nullable), `CreatedAt`, `UpdatedAt`.

#### StaffAvailabilityException
A dated exception to the recurring schedule (`blocked` or `extra_availability` per approved `Q18`; `extra_availability` remains constrained by business operating hours and holidays). *(Includes `BusinessId` for composite tenant FKs per `physical-database-schema.md`.)*

Suggested fields: `Id`, `BusinessId`, `StaffMemberId`, `StartAt`, `EndAt`, `ExceptionType`, `Reason` (nullable), `CreatedAt`, `UpdatedAt`.

#### BusinessResource *(Post-MVP — `M3-F09`)*
A reservable business resource, such as a room, chair, machine, or equipment item. Excluded from initial MVP physical baseline.

Suggested fields: `Id`, `BusinessId`, `Name`, `ResourceType`, `Capacity`, `IsActive`.

#### BusinessCustomer
Business-specific customer profile (`D7`). `UserId` is nullable to support guest customers; `Email` is optional at the profile level (required only for public self-service booking `M2-F03`).

Suggested fields: `Id`, `BusinessId`, `UserId` (nullable), `FullName`, `Email` (nullable), `NormalizedEmail` (nullable, trimmed/lowercase), `Phone` (nullable), `Notes` (nullable), `CreatedAt`, `UpdatedAt`.

Database rule (`D7`): Enforce uniqueness on `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL` via a PostgreSQL partial unique index; multiple `null`-email walk-in profiles are permitted; repeat bookings matching a non-null normalized email reuse the customer without overwriting `FullName` or `Phone`.

### Module 2 — Booking Engine & Appointment Management

#### Appointment
The parent multi-service booking record (`D5`, `D6`, `D8`, `Q6`, `Q12`, `Q17`).

Suggested fields: `Id`, `BusinessId`, `BusinessCustomerId`, `StartAt`, `EndAt`, `Status`, `BookingSource` (`public_booking` / `internal_staff` per `Q17`), `Currency` (ISO 4217 snapshot, `D6`), `TotalAmount` (persisted booking-time snapshot per approved `Q6`), `CustomerNotes` (nullable), `CancellationReason` (nullable), `CancelledAt` (nullable), `CreatedAt`, `UpdatedAt` *(`BookingReference` [`Q6`] and `InternalNotes` [`Q12`] are omitted from the MVP physical schema)*.

#### AppointmentService
A line item representing one sequential service included in an appointment (`D5`, `D6`, `Q4`, `Q6`).

Suggested fields:

- `Id`
- `BusinessId`
- `AppointmentId`
- `ServiceId`
- `StaffMemberId` (`NOT NULL` — concrete eligible staff member resolved before persisting per approved `D5`/`Q4`)
- `SequenceOrder`
- `ServiceNameSnapshot`
- `DurationMinutesSnapshot`
- `UnitPriceSnapshot` *(inherits parent `Appointment.Currency` per `D6`)*
- `StartAt`
- `EndAt`

Snapshots preserve the service name, duration, and price as agreed at booking time, even if the catalogue is changed later.

#### AppointmentResource *(Post-MVP — `M2-F10`)*
Associates an appointment with a reservable resource for a specific interval. Excluded from initial MVP physical baseline.

Suggested fields: `Id`, `BusinessId`, `AppointmentId`, `BusinessResourceId`, `StartAt`, `EndAt`.

### Module 4 — Notifications, Payments & External Integrations

#### Payment
A payment transaction record associated with an appointment (`D4`, `D6`, `D9`, `Q7`, `Q15`).

Suggested fields: `Id`, `BusinessId`, `AppointmentId`, `Amount`, `Currency` (ISO 4217 snapshot, `D6`), `PaymentType`, `PaymentStatus`, `PaymentMethod` (required manual method per approved `Q7`), `Notes` (nullable, `Q7`), `PaymentProvider` (nullable), `ProviderReference` (nullable), `PaidAt` (nullable), `CreatedAt`, `UpdatedAt`.

#### Refund
Dedicated refund entity linked to a captured `Payment` (`D9`, `Q11`). Supports multiple partial refunds, preserves full refund history, validates `Amount > 0`, ensures `sum(succeeded refunds) + sum(pending refunds) + requested <= captured` under parent `Payment` `SELECT ... FOR UPDATE`, and affects captured/net paid totals only when `Status = succeeded`.

Suggested fields: `Id`, `BusinessId` (for composite tenant FK per `physical-database-schema.md`), `PaymentId`, `Amount`, `Reason` (nullable per approved `Q11`), `Status` (`pending`, `succeeded`, `failed`), `CreatedAt`, `UpdatedAt`.

#### Notification
Tracks a notification generated for a business workflow (`M4-F01`–`M4-F03`: MVP email confirmations, reschedules, cancellations, scheduled reminders, and invitations).

Suggested fields: `Id`, `BusinessId`, `AppointmentId` (nullable), `UserId` (nullable), `BusinessCustomerId` (nullable), `Channel`, `NotificationType`, `Status`, `Recipient`, `ScheduledAt` (nullable), `SentAt` (nullable), `CreatedAt`.

#### ExternalIntegration *(Post-MVP — `M4-F09`)*
Represents a business's connection to an external provider. Excluded from initial MVP physical baseline.

Suggested fields: `Id`, `BusinessId`, `Provider`, `IntegrationType`, `Configuration`, `Status`, `CreatedAt`.

Secrets must not be stored as plain-text configuration. Use an appropriate secret-protection strategy.

#### WebhookEvent *(Post-MVP — `M4-F08`)*
Stores inbound webhook events for processing and idempotency. Excluded from initial MVP physical baseline.

Suggested fields: `Id`, `ExternalIntegrationId`, `EventType`, `Payload`, `ProcessingStatus`, `ReceivedAt`, `ProcessedAt` (nullable).

### Module 5 — Dashboard, Analytics & Business Administration

#### BusinessOperatingHours
Recurring weekly business opening periods (`D3`, `M5-F05`). Supports multiple non-overlapping periods per weekday stored as local clock times in `Business.TimeZone` (`StartTime < EndTime`); a weekday with zero rows represents a closed day. Overnight periods crossing midnight are Post-MVP.

Suggested fields: `Id`, `BusinessId`, `DayOfWeek`, `StartTime`, `EndTime`, `CreatedAt`, `UpdatedAt` *(non-overlap validated transactionally under parent `businesses` row lock per approved `Q10`)*.

#### BusinessHoliday
Full-day business closure dates (`D3`, `M5-F05`). Partial-day holiday exceptions are Post-MVP. Duplicate holiday entries for the same business and date are prevented via `UNIQUE (business_id, date)` (approved in `physical-database-schema.md`).

Suggested fields: `Id`, `BusinessId`, `Date`, `Name` (nullable), `CreatedAt`, `UpdatedAt`.

#### BusinessSetting
Business-specific configurable operational settings (`M5-F04`).

Suggested fields: `Id`, `BusinessId`, `SettingKey`, `SettingValue`, `UpdatedAt`.

Constraint: unique `(BusinessId, SettingKey)`.

#### BusinessAuditLog
Records important business-level actions.

Suggested fields: `Id`, `BusinessId`, `ActorUserId` (nullable), `Action`, `EntityType`, `EntityId` (nullable), `Metadata`, `OccurredAt`.

Analytics should initially be provided through queries and application services. Dedicated aggregate/read-model tables can be introduced only when justified by performance or reporting requirements.

## 4. Cross-entity integrity rules

1. Every business-owned entity must have a `BusinessId`, or have its business ownership unambiguously enforced through a parent.
2. A `BusinessCustomer` referenced by an appointment must belong to the same business as that appointment.
3. A service referenced by an `AppointmentService` must belong to the same business as its parent appointment.
4. An assigned staff member must belong to the same business and be eligible to perform the selected service.
5. A resource reserved by an appointment must belong to the same business.
6. A payment must belong to the same business as its appointment.
7. `EndAt` must be later than `StartAt`.
8. An appointment must contain at least one appointment-service line.
9. Staff and resource booking conflicts must be checked safely under concurrent requests.
10. Historical appointment snapshots must not change when the service catalogue changes.

Where feasible, enforce same-business references using composite unique keys and composite foreign keys, for example:

`Appointment(BusinessId, BusinessCustomerId)` → `BusinessCustomer(BusinessId, Id)`.

## 5. Important modelling notes

### Appointment duration and scheduling

The parent appointment has an overall start and end. Each appointment-service line also has its own start and end. In MVP (`D5`), multi-service bookings execute **sequentially** in request order (parallel/overlapping services, travel-time, and automated buffers are out of scope for v1). Booking creation and rescheduling protect staff slots via PostgreSQL transactions with deterministic `SELECT ... FOR UPDATE` locks on `StaffMember` rows (sorted ascending) and re-checking conflicts after lock acquisition.

### Staff schedules and operating hours

Business operating hours (`BusinessOperatingHours`) and recurring staff shifts (`StaffSchedule`) use a weekday and local clock times (`TimeOnly`) interpreted in `Business.TimeZone` (`StartTime < EndTime`, multiple non-overlapping periods per weekday allowed per `D3`). Dated staff exceptions use actual UTC timestamps (`TIMESTAMPTZ`), and `BusinessHoliday` uses full-day calendar dates (`DateOnly`). Overnight schedules and partial-day holiday exceptions are deferred Post-MVP (`D3`).

### Customer identity

Email is optional on `BusinessCustomer` (`UserId` and `Email` may both be null for walk-in guests), while public self-service booking requires an email (`D7`). Do not make customer email or phone globally unique. Deduplicate email-bearing customers per business via trimmed lowercase `NormalizedEmail` and a partial unique index on `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL`, reusing matching profiles without overwriting existing `FullName` or `Phone` (`D7`).

### Status values

API JSON enum serialization is standardized to **`camelCase`** (`D4`: `AppointmentStatus` = `pending`, `confirmed`, `completed`, `cancelled`, `noShow`; `PaymentTransactionStatus` = `pending`, `succeeded`, `failed`, `cancelled`; `AppointmentPaymentStatus` = `unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded`; `RefundStatus` = `pending`, `succeeded`, `failed`). Per approved `Q2`, `Q9`, and `Q17`–`Q20` (`physical-database-schema.md` §10), PostgreSQL stores enum values as lowercase `snake_case` `varchar` strings guarded by `CHECK` constraints.

## 6. Module ownership

| Module | Primary owner | MVP Entities | Deferred Post-MVP Entities |
|---|---|---|---|
| Platform, Authentication & User Management (`M1`) | Mohamed H | `User`, `RefreshToken`, `Business`, `BusinessMembership`, `BusinessInvitation` | — |
| Booking Engine & Appointment Management (`M2`) | Aakil MPM | `Appointment`, `AppointmentService` | `AppointmentResource` (`M2-F10`) |
| Services, Staff & Resource Management (`M3`) | Gonamadawaththa PM | `Service`, `StaffMember`, `StaffService`, `StaffSchedule`, `StaffAvailabilityException`, `BusinessCustomer` | `BusinessResource` (`M3-F09`) |
| Notifications, Payments & External Integrations (`M4`) | Munasingha LALK | `Payment`, `Refund`, `Notification` | `ExternalIntegration` (`M4-F09`), `WebhookEvent` (`M4-F08`) |
| Dashboard, Analytics & Business Administration (`M5`) | Dissanayaka DMDS | `BusinessOperatingHours`, `BusinessHoliday`, `BusinessSetting`, `BusinessAuditLog`, analytics queries | — |

This is entity ownership, not permission for modules to bypass each other's business logic. Cross-module interactions should use agreed interfaces and contracts.

## 7. Out of scope for this logical ERD version

The following remain deferred from the MVP data model (either Post-MVP or intentionally unmodelled pending Post-MVP requirements):

- Password-reset token storage (`M1-F09`, Post-MVP) and platform administrator authorization design (`M1-F10`, Post-MVP).
- Overnight operating periods and partial-day business holiday overrides (`D3`, Post-MVP).
- Online payment gateway checkout sessions and webhook event reconciliation details (`M4-F07`–`M4-F09`, Post-MVP).
- Notification templates and delivery retry attempt tables beyond `Notification` (`M4-F01`–`M4-F03`).
- Recurring appointments, parallel multi-service scheduling, and appointment rescheduling history tables.
- Automated PostgreSQL `btree_gist` exclusion constraints (`D5`, deferred evaluation) and fixed numeric caps on services per booking.
- Audit retention windows and personal-data archival/deletion policy.
- Resource capacity and concurrent `BusinessResource` / `AppointmentResource` reservations (`M2-F10` / `M3-F09`, Post-MVP).

Add Post-MVP tables and columns only when their corresponding milestone and UI flows are approved, rather than guessing their structure prematurely.

## 8. Approval status

- **Physical schema approval:** The 26-table MVP physical schema (`physical-database-schema.md`, covering `Q1`–`Q20` and technical recommendations) was **approved through delegated Project Lead authority on 2026-12-02** (all five team members delegated decision-making authority to the Project Lead; individual signatures were not separately collected).
- **Authoritative physical reference:** See `docs/architecture/physical-database-schema.md` §17 for the delegated approval record and §18 for baseline migration guidance (`001_PlatformBaseline`).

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

Use consistent C# and database naming conventions. Recommended starting point:

- C# entity and property names: `PascalCase`.
- PostgreSQL identifiers: choose one convention and apply it consistently. EF Core's default naming can be retained initially or snake_case can be configured centrally.
- Foreign keys: `<ReferencedEntity>Id`, for example `BusinessId`.
- Junction entities: explicit names such as `BusinessMembership`, `StaffService`, and `AppointmentService`.

Do not let individual modules choose conflicting conventions.

### 3.3 Timestamps

- Store actual instants in PostgreSQL `timestamp with time zone` (`TIMESTAMPTZ`).
- Use UTC instants in application logic and API contracts.
- Store a business IANA time-zone identifier in `Business.TimeZone`.
- Use local `TIME` values for recurring weekly opening and staff schedules, interpreted in the business time zone.
- Agree on a consistent audit convention, such as `CreatedAt` and `UpdatedAt`, for mutable entities.

### 3.4 Money

Use PostgreSQL `numeric(12,2)` or another precision agreed for supported currencies. Do not use floating-point types for money. Store the currency code with monetary records; do not assume every business uses the same currency.

### 3.5 Nullability

Make fields nullable only when the business workflow genuinely permits missing values. In particular:

- `StaffMember.UserId` is nullable.
- `BusinessCustomer.UserId` is nullable.
- Optional provider references and payment timestamps are nullable until those events occur.

### 3.6 Statuses

Use a controlled set of status values in code. Persist as strings or integers consistently. A lookup table is only necessary if status values must be configured dynamically.

### 3.7 JSONB

Use JSONB only for genuinely flexible configuration or provider payloads, such as integration configuration, webhook payloads, and setting values. Do not put core relational data into JSONB merely to avoid defining tables.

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

- Enforce one membership per `(UserId, BusinessId)` in the active-membership model.
- Allow multiple `Owner` memberships for one business.
- Define role permissions centrally.
- Keep platform administrator authorization separate from business membership roles.
- Define whether membership removal is represented by status change, soft deletion, or historical membership records before implementation.

## 6. Staff and customer rules

### Staff

`StaffMember` is a business-owned profile. It may optionally reference a global `User`.

A staff member who needs authenticated access must also have an appropriate active `BusinessMembership` for the same business. A staff profile without a user account does not need a membership.

### Customers

`BusinessCustomer` is a business-owned profile. It may optionally reference a global `User`.

Guest customers are supported. Customer information, notes, and history are isolated by business. Any account-linking or duplicate-merging process must be designed to avoid exposing another business's records.

## 7. Appointment and scheduling rules

- `Appointment` is the parent booking.
- `AppointmentService` represents each selected service.
- Each appointment must have at least one service line.
- Each line stores booking-time service name, duration, and price snapshots.
- Staff assignment is per service line and may be nullable until assignment is complete.
- `AppointmentResource` represents resource allocations.
- The team must decide whether services run sequentially or can overlap.
- Prevent double-booking under concurrent requests; a read-then-insert availability check alone is insufficient.
- Define cancellation, rescheduling, deposit, refund, and no-show rules before implementing their full data model.

## 8. Referential integrity and deletion

- Use foreign keys for relational integrity.
- Decide deletion behavior per relationship; avoid broad cascade deletes that could erase financial or appointment history.
- Prefer deactivation/soft deletion for businesses, services, staff, and customer profiles when historical records must remain understandable.
- Preserve payment and appointment history according to the project's retention policy.
- Add indexes for foreign keys and common query paths after reviewing expected access patterns.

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

## 11. Open decisions for team review

The following remain deliberately open:

- Exact role/permission matrix.
- Membership invitation, revocation, and history model.
- Whether a business slug is globally unique.
- Supported currencies and monetary precision.
- Sequential versus parallel multi-service appointments.
- Whether staff assignment is required at booking time.
- Appointment buffers, overnight schedules, and daylight-saving behaviour.
- Resource capacity and concurrent reservation rules.
- Payment attempts, refunds, and reconciliation model.
- Notification delivery attempts, retries, and templates.
- Retention, soft-delete, and personal-data deletion policy.
- Exact index strategy and query performance requirements.

## 12. Approval record

| Reviewer | Module | Status | Date / notes |
|---|---|---|---|
| Mohamed H | Platform & Authentication | Pending | |
| Aakil MPM | Booking & Appointments | Pending | |
| Gonamadawaththa PM | Services & Resources | Pending | |
| Munasingha LALK | Integrations | Pending | |
| Dissanayaka DMDS | Business Administration | Pending | |

Update this table only after each reviewer has actually reviewed and approved the documents.

# Olgax Book Logical ERD

**Project:** Olgax Book
**Document:** Logical Entity Relationship Diagram
**Version:** 1.0 (proposed for team review)
**Status:** Logical model established; physical schema pending review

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
    User ||--o{ BusinessMembership : joins
    Business ||--o{ BusinessMembership : has

    Business ||--o{ Service : offers
    Business ||--o{ StaffMember : employs
    Business ||--o{ BusinessResource : owns
    Business ||--o{ BusinessCustomer : serves
    Business ||--o{ Appointment : receives

    User o|--o{ StaffMember : optionally_links
    User o|--o{ BusinessCustomer : optionally_links

    StaffMember ||--o{ StaffService : assigned
    Service ||--o{ StaffService : provided_by

    StaffMember ||--o{ StaffSchedule : has
    StaffMember ||--o{ StaffAvailabilityException : has

    BusinessCustomer ||--o{ Appointment : books
    Appointment ||--|{ AppointmentService : contains
    Service ||--o{ AppointmentService : selected
    StaffMember o|--o{ AppointmentService : performs

    Appointment ||--o{ AppointmentResource : reserves
    BusinessResource ||--o{ AppointmentResource : allocated

    Appointment ||--o{ Payment : has

    Business ||--o{ Notification : generates
    Business ||--o{ BusinessSetting : configures
    Business ||--o{ BusinessAuditLog : records
    Business ||--o{ ExternalIntegration : connects
    ExternalIntegration ||--o{ WebhookEvent : receives
```

**Cardinality note:** The diagram expresses the intended logical relationships. Some optionality and minimum cardinalities need to be enforced in application logic or refined in the physical schema. In particular, an appointment should have at least one `AppointmentService`.

## 3. Entity catalogue

### Module 1 — Platform, Authentication & User Management

#### User
Global account identity. A user can have memberships in multiple businesses.

Suggested fields: `Id`, `FullName`, `Email`, `PasswordHash` (if local password authentication is used), `Status`, `CreatedAt`, `UpdatedAt`.

#### Business
Workspace and tenant root for operational data.

Suggested fields: `Id`, `Name`, `Slug`, `BusinessType`, `Status`, `TimeZone`, `Currency`, `CreatedAt`, `UpdatedAt`.

#### BusinessMembership
Associates a user with a business and defines business-level role and membership status.

Suggested fields: `Id`, `UserId`, `BusinessId`, `Role`, `Status`, `JoinedAt`, `CreatedAt`.

Constraint: unique `(UserId, BusinessId)` for the active membership model. Multiple users may have the `Owner` role for the same business.

### Module 3 — Services, Staff & Resource Management

#### Service
A service offered by a business.

Suggested fields: `Id`, `BusinessId`, `Name`, `Description`, `DurationMinutes`, `Price`, `IsActive`, `CreatedAt`, `UpdatedAt`.

#### StaffMember
Business-specific staff profile. `UserId` is nullable.

Suggested fields: `Id`, `BusinessId`, `UserId` (nullable), `FullName`, `Email` (nullable), `Phone` (nullable), `JobTitle` (nullable), `IsActive`, `CreatedAt`, `UpdatedAt`.

#### StaffService
Join entity between `StaffMember` and `Service`, representing which staff members can perform which services.

Suggested fields: `StaffMemberId`, `ServiceId`. A composite primary key may be suitable. Business consistency must be enforced.

#### StaffSchedule
Recurring working schedule for a staff member.

Suggested fields: `Id`, `StaffMemberId`, `DayOfWeek`, `StartTime`, `EndTime`, `EffectiveFrom` (nullable), `EffectiveTo` (nullable).

#### StaffAvailabilityException
A dated exception to the recurring schedule, such as leave or additional availability.

Suggested fields: `Id`, `StaffMemberId`, `StartAt`, `EndAt`, `ExceptionType`, `Reason` (nullable).

#### BusinessResource
A reservable business resource, such as a room, chair, machine, or equipment item.

Suggested fields: `Id`, `BusinessId`, `Name`, `ResourceType`, `Capacity`, `IsActive`.

#### BusinessCustomer
Business-specific customer profile. `UserId` is nullable to support guest customers.

Suggested fields: `Id`, `BusinessId`, `UserId` (nullable), `FullName`, `Email` (nullable), `Phone` (nullable), `Notes` (nullable), `CreatedAt`, `UpdatedAt`.

### Module 2 — Booking Engine & Appointment Management

#### Appointment
The parent booking record.

Suggested fields: `Id`, `BusinessId`, `BusinessCustomerId`, `StartAt`, `EndAt`, `Status`, `BookingSource`, `CustomerNotes` (nullable), `CreatedAt`, `UpdatedAt`.

#### AppointmentService
A line item representing one service included in an appointment. This is required because an appointment may contain multiple services.

Suggested fields:

- `Id`
- `BusinessId`
- `AppointmentId`
- `ServiceId`
- `StaffMemberId` (nullable, if assignment is not yet made)
- `ServiceNameSnapshot`
- `DurationMinutesSnapshot`
- `UnitPriceSnapshot`
- `StartAt`
- `EndAt`

Snapshots preserve the service name, duration, and price as agreed at booking time, even if the catalogue is changed later. Assigning staff at the line-item level supports appointments where different services are performed by different staff members.

#### AppointmentResource
Associates an appointment with a reservable resource for a specific interval.

Suggested fields: `Id`, `BusinessId`, `AppointmentId`, `BusinessResourceId`, `StartAt`, `EndAt`.

### Module 4 — Notifications, Payments & External Integrations

#### Payment
A payment record associated with an appointment.

Suggested fields: `Id`, `BusinessId`, `AppointmentId`, `Amount`, `Currency`, `PaymentType`, `PaymentStatus`, `PaymentProvider` (nullable), `ProviderReference` (nullable), `PaidAt` (nullable), `CreatedAt`.

Deposit and balance payments can be represented by `PaymentType`. Refunds, payment attempts, and provider transaction history may warrant a separate transaction entity when the payment workflow is specified.

#### Notification
Tracks a notification generated for a business workflow.

Suggested fields: `Id`, `BusinessId`, `AppointmentId` (nullable), `UserId` (nullable), `BusinessCustomerId` (nullable), `Channel`, `NotificationType`, `Status`, `Recipient`, `ScheduledAt` (nullable), `SentAt` (nullable), `CreatedAt`.

#### ExternalIntegration
Represents a business's connection to an external provider.

Suggested fields: `Id`, `BusinessId`, `Provider`, `IntegrationType`, `Configuration`, `Status`, `CreatedAt`.

Secrets must not be stored as plain-text configuration. Use an appropriate secret-protection strategy.

#### WebhookEvent
Stores inbound webhook events for processing and idempotency.

Suggested fields: `Id`, `ExternalIntegrationId`, `EventType`, `Payload`, `ProcessingStatus`, `ReceivedAt`, `ProcessedAt` (nullable).

### Module 5 — Dashboard, Analytics & Business Administration

#### BusinessSetting
Business-specific configurable settings.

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

The parent appointment has an overall start and end. Each appointment-service line also has its own start and end. This supports sequential services and different staff assignments.

The team must decide whether the initial release supports parallel services, buffers, travel time, or only sequential service execution. Do not assume that summing service durations always gives the final appointment duration.

### Staff schedules

Recurring schedules use a weekday and local clock times interpreted in the business time zone. Dated exceptions use actual timestamps. The final schema should define how overnight shifts and daylight-saving transitions are handled.

### Customer identity

Do not make customer email or phone globally unique. If deduplication is needed, define a business-scoped matching strategy and handle guest-to-registered-account linking carefully.

### Status values

Status fields may initially be C# enums persisted as strings or integers. A separate lookup table is not required unless administrators need to manage status values dynamically.

## 6. Module ownership

| Module | Primary owner | Entities |
|---|---|---|
| Platform, Authentication & User Management | Mohamed H | User, Business, BusinessMembership |
| Booking Engine & Appointment Management | Aakil MPM | Appointment, AppointmentService, AppointmentResource |
| Services, Staff & Resource Management | Gonamadawaththa PM | Service, StaffMember, StaffService, StaffSchedule, StaffAvailabilityException, BusinessResource, BusinessCustomer |
| Notifications, Payments & External Integrations | Munasingha LALK | Payment, Notification, ExternalIntegration, WebhookEvent |
| Dashboard, Analytics & Business Administration | Dissanayaka DMDS | BusinessSetting, BusinessAuditLog, analytics read models |

This is entity ownership, not permission for modules to bypass each other's business logic. Cross-module interactions should use agreed interfaces and contracts.

## 7. Out of scope for this logical ERD version

The following are intentionally not fully modelled yet:

- Authentication refresh-token/session lifecycle.
- Invitation token lifecycle.
- Detailed payment transaction, refund, and reconciliation model.
- Notification templates, retry policy, and delivery attempts.
- Recurring appointments and appointment rescheduling history.
- Cancellation policies and deposits/refund rules.
- Audit retention and data deletion policy.
- Advanced resource capacity and complex scheduling constraints.

Add these when requirements and UI flows are reviewed, rather than guessing their structure prematurely.

## 8. Review checklist

- [ ] All five module owners have reviewed entity ownership.
- [ ] Booking owner has confirmed appointment and multi-service scheduling rules.
- [ ] Resource owner has confirmed staff, service, schedule, and resource relationships.
- [ ] Integrations owner has reviewed payment and notification scope.
- [ ] Platform owner has reviewed membership, roles, and invitation flow.
- [ ] Business administration owner has reviewed settings and audit requirements.
- [ ] Team has approved the physical schema plan before migrations are created.

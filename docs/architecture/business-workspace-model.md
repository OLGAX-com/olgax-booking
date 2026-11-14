# Business Workspace Model

**Project:** Olgax Book
**Document:** Business Workspace Model
**Version:** 1.0 (proposed for team review)
**Status:** Architecture decision approved; implementation contract pending team review

## 1. Purpose

This document defines how Olgax Book represents businesses, workspaces, users, and business membership. It is the shared reference for all five modules.

## 2. Approved decisions

| Decision | Agreed model |
|---|---|
| Workspace representation | A `Business` is a workspace |
| User-to-business relationship | Many-to-many through `BusinessMembership` |
| Business ownership | Multiple owners are supported |
| Database topology | One shared PostgreSQL database |
| Backend topology | One ASP.NET Core modular monolith |
| Tenant boundary | Business-owned operational records are scoped to a `BusinessId` |

There is no separate `Workspace` entity in version 1. The business itself is the workspace.

## 3. Core concepts

### 3.1 User

`User` represents a global identity in Olgax Book. A user account is not owned by one business. The same account may participate in several businesses.

Authentication credentials and global account status belong to this entity or to a future authentication-specific entity, depending on the final authentication implementation.

### 3.2 Business

`Business` represents one service-providing organization and its workspace. It owns its services, staff profiles, customer profiles, appointments, resources, settings, and other operational data.

Suggested initial attributes:

- `Id` — UUID primary key
- `Name`
- `Slug` — unique workspace identifier
- `BusinessType`
- `Status`
- `TimeZone`
- `Currency`
- `CreatedAt`
- `UpdatedAt`

Contact and address fields can be added according to the approved business profile requirements.

### 3.3 BusinessMembership

`BusinessMembership` joins one global user to one business and defines that user's business-level access.

Suggested initial attributes:

- `Id` — UUID primary key
- `UserId` — foreign key to `User`
- `BusinessId` — foreign key to `Business`
- `Role` — for example `Owner`, `Admin`, or `Staff`
- `Status` — for example `Invited`, `Active`, or `Suspended`
- `JoinedAt`
- `CreatedAt`

Enforce a unique constraint on `(UserId, BusinessId)` unless the team explicitly chooses to retain historical membership rows after revocation. If membership history is required, use a separate membership-history/audit design rather than allowing ambiguous active memberships.

Multiple active memberships with the `Owner` role are permitted for one business. Do not model ownership only through `Business.OwnerUserId`.

## 4. Workspace selection and access flow

1. A user authenticates and the backend identifies their global `UserId`.
2. The backend retrieves the businesses for which the user has an active membership.
3. If there is one accessible business, the frontend may navigate directly to that business workspace.
4. If there are multiple accessible businesses, the frontend presents a workspace selector.
5. When a user selects a business, the frontend sends the business context with subsequent business-scoped requests.
6. The backend validates the user's active membership and role for that business on every protected request.

The frontend's selected `BusinessId` is a context hint, not proof of authorization.

## 5. Business data isolation

Every business-owned record must be associated with its owning `BusinessId`, directly or through a parent relationship whose ownership is validated.

Examples include:

- `Service`
- `StaffMember`
- `BusinessResource`
- `BusinessCustomer`
- `Appointment`
- `Payment`
- `BusinessSetting`

The backend must enforce business scope in queries and commands. Never trust a `BusinessId` supplied by the client without checking the authenticated user's membership and permissions.

Where practical, use composite database constraints such as `(BusinessId, Id)` and composite foreign keys such as `(BusinessId, BusinessCustomerId)` to prevent cross-business references at the database level.

## 6. Staff profiles and user accounts

A `StaffMember` is a business-specific staff profile. Its `UserId` is nullable.

This allows a business owner to create a staff profile before the staff member registers for an Olgax Book account.

When staff login is needed:

1. Create or identify the global `User`.
2. Link the `StaffMember` to that `User`.
3. Create an active `BusinessMembership` with the appropriate role.
4. Verify that the staff profile and membership refer to the same business.

A person may have separate staff profiles in different businesses. Do not assume that a global user has one universal staff profile.

## 7. Customer profiles

`BusinessCustomer` is a business-specific customer record. Its `UserId` is nullable.

This supports both registered customers and guest bookings. The same global user may have separate customer profiles in different businesses. Customer notes and business-specific history must not be exposed to other businesses by default.

## 8. Roles and platform administration

Business roles are evaluated within a `BusinessMembership`. Initial examples are:

- `Owner`
- `Admin`
- `Staff`

The exact permission matrix must be defined separately and enforced by the backend.

Platform-level administration is distinct from business membership. A platform administrator should not gain access merely by having an ordinary business membership role. Use a separate platform-level role/authorization mechanism.

## 9. Security requirements

- Authenticate the user before processing protected requests.
- Resolve the user's active membership for the requested business.
- Check the required permission for the operation.
- Scope reads, updates, and deletes to the authorized business.
- Validate that related entities belong to the same business.
- Avoid exposing customer information across businesses.
- Record security-sensitive business actions in an audit log where appropriate.
- Treat invitation tokens, payment credentials, and integration secrets as secrets; never commit them to source control.

## 10. Workspace model diagram

```mermaid
erDiagram
    User ||--o{ BusinessMembership : joins
    Business ||--o{ BusinessMembership : has
    Business ||--o{ Service : owns
    Business ||--o{ StaffMember : owns
    Business ||--o{ BusinessCustomer : owns
    Business ||--o{ Appointment : owns

    User {
        uuid Id PK
        string Email
        string FullName
        string Status
    }

    Business {
        uuid Id PK
        string Name
        string Slug
        string BusinessType
        string Status
        string TimeZone
        string Currency
    }

    BusinessMembership {
        uuid Id PK
        uuid UserId FK
        uuid BusinessId FK
        string Role
        string Status
        datetime JoinedAt
    }
```

## 11. Decisions still requiring team confirmation

The following implementation details should be agreed before physical schema and migrations:

- Exact role names and permission matrix.
- Whether revoked memberships are retained as historical records.
- Whether business slugs are globally unique.
- Exact business profile fields and supported business types.
- Account invitation and staff onboarding workflow.
- Platform administrator implementation.
- Whether customer email/phone uniqueness is enforced per business, and how duplicate guest profiles are reconciled.

## 12. Change control

Changes to the workspace model affect all modules. Record proposed changes in a pull request, explain the impact on module ownership and data isolation, and obtain team agreement before changing entities or migrations.

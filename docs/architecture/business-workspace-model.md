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

Authentication and identity strategy (`D1`):

- Use **ASP.NET Core Identity** for global user management and password hashing.
- Use **JWT bearer access tokens** (**15-minute** lifetime) stored in frontend memory (never in `localStorage` or `sessionStorage`).
- Use **refresh tokens** (**7-day** lifetime), stored **hashed in PostgreSQL**, rotated atomically on every use (with reuse detection/session revocation), and revoked on logout.
- Deliver the refresh token in a **`Secure`, `HttpOnly` cookie** with appropriate `SameSite`, CORS, and CSRF protections.
- Multi-factor authentication (MFA/TOTP) and passkeys/WebAuthn are outside MVP scope. *(Technical recommendation pending physical schema review: target `IdentitySchemaVersions.Version2` so unused passkey tables are not generated in MVP; choice of 4-table `IdentityUserContext` vs. 7-table `IdentityDbContext` [`Q13`] and Identity table naming [`Q8`] remain pending.)*

### 3.2 Business

`Business` represents one service-providing organization and its workspace. It owns its services, staff profiles, customer profiles, appointments, resources, settings, and other operational data.

Suggested initial attributes:

- `Id` — UUID primary key
- `Name`
- `Slug` — unique lowercase workspace identifier (`D10`)
- `BusinessType`
- `Status` *(whether `Status` vs. boolean `IsActive` is used physically remains pending `Q5`)*
- `TimeZone` — IANA time zone identifier (`D3`)
- `Currency` — ISO 4217 currency code (`D6`; schema remains currency-aware while `LKR` is the only enabled MVP currency in application configuration)
- `CreatedAt`
- `UpdatedAt`

Slug rules (`D10`):

- Business slugs are **globally unique**, **case-insensitive**, and stored in **lowercase** (`a–z`, `0–9`, `-`; no leading, trailing, or consecutive hyphens).
- **Reserve system route names** (`admin`, `api`, `auth`, `login`, `register`, `settings`, `public`, `health`, `book`, `app`) from being claimed as business slugs.
- Global uniqueness is enforced at the PostgreSQL database level, and slugs are **immutable in the MVP** (editable slugs and old-slug redirects are deferred Post-MVP).

Exact optional contact and address fields (`ContactEmail`, `ContactPhone`, `AddressLine`) remain pending team confirmation (`Q12`).

### 3.3 BusinessMembership

`BusinessMembership` joins one global user to one business and defines that user's business-level access.

Suggested initial attributes:

- `Id` — UUID primary key
- `UserId` — foreign key to `User`
- `BusinessId` — foreign key to `Business`
- `Role` — `Owner`, `Admin`, or `Staff` (`D2`)
- `Status` — e.g. `Active`, `Suspended`, or revoked/invited state *(see pending decisions `Q3` and `Q14` below)*
- `JoinedAt`
- `CreatedAt`

Rules (`D2`, `business-workspace-model`):

- Multiple active memberships with the `Owner` role are permitted for one business, subject to the **last-active-owner safeguard** (at least one active `Owner` must remain for every active business). Do not model ownership only through `Business.OwnerUserId`.
- **Immediate revocation (`D2`):** Revoked memberships must immediately lose access, including through existing active JWT sessions (authorization checks must verify current active membership status in storage/cache rather than trusting unexpired JWT claims alone), while preserving historical business records.
- **Pending schema decisions (`Q3`, `Q14`):** Whether revoked memberships are retained in history via a partial unique index `WHERE Status <> 'Revoked'` vs. strict `UNIQUE (UserId, BusinessId)` reactivation (`Q3`), and whether pending workspace invitations live solely in a dedicated `BusinessInvitation` entity rather than duplicating `BusinessMembership.Status = Invited` (`Q14`), remain pending team confirmation before migrations.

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

Approved customer email and deduplication rules (`D7`):

- **Email optionality:** Email is optional on `BusinessCustomer` and for internal/staff-created bookings (`M2-F04`, `M3-F07`), whereas public self-service guest booking (`M2-F03`) requires an email address for booking confirmation and lookup.
- **Normalization:** Trim leading/trailing whitespace and convert to lowercase (`NormalizedEmail`) consistently across all write and lookup paths; normalize blank or whitespace-only optional email inputs to `null`.
- **Per-business uniqueness:** Enforce uniqueness on `(BusinessId, NormalizedEmail)` only when `NormalizedEmail IS NOT NULL` (PostgreSQL partial unique index), allowing multiple `null`-email walk-in/phone profiles within the same business.
- **Deduplication without overwrite:** When a booking supplies a non-null email, look up `(BusinessId, NormalizedEmail)` first and reuse any matching `BusinessCustomer` record rather than creating a duplicate; **do not automatically overwrite** the existing customer's `FullName` or `Phone` during repeat booking.

## 8. Roles and platform administration

Business roles are evaluated within a `BusinessMembership` using three finalised MVP roles (`D2`): **`Owner`**, **`Admin`**, and **`Staff`**.

| Permission | Owner | Admin | Staff |
|---|---|---|---|
| View dashboard | Full | Full | Own schedule |
| Manage business settings | Yes | Yes | No |
| Manage services | Yes | Yes | No |
| Manage staff | Yes | Yes | No |
| View all appointments | Yes | Yes | No |
| View assigned appointments | Yes | Yes | Yes |
| Manage appointments | Yes | Yes | Assigned only |
| Access customer information | Full | Full | Assigned appointments only |
| Record payments | Yes | Yes | No |
| Process refunds | Yes | Yes | No |
| Manage business members | Yes | Ordinary memberships only | No |
| Transfer ownership | Yes | No | No |
| Remove or demote an Owner | Yes (subject to last-owner safeguard) | No | No |

Additional approved rules (`D2`):

- **Ownership restrictions:** Only an `Owner` can transfer ownership or remove/demote an `Owner`, subject to the last-active-owner safeguard.
- **Admin scope:** `Admin` manages ordinary business operations (including refunds per `M4-F06`) and ordinary memberships (`Admin` and `Staff` invitations, role changes, revocations), but cannot transfer ownership or remove/demote an `Owner`.
- **Staff scope:** `Staff` accesses only their assigned appointments and customer information required for those appointments; `Staff` cannot browse unrelated business customer records or record/refund payments in MVP.
- **Backend enforcement & immediate revocation:** Verify active membership, role permissions, and revocation status in storage/cache on every business-scoped request.

Platform-level administration (`M1-F10`, Post-MVP) is distinct from business membership. A platform administrator should not gain access merely by having an ordinary business membership role. Use a separate platform-level role/authorization mechanism.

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

Finalised `D1`–`D10` high-level workspace, role (`D2`), customer email deduplication (`D7`), and global lowercase immutable slug (`D10`) rules are incorporated above. The following physical-schema and implementation details remain **pending** team sign-off before EF Core migrations:

- **Q3:** Whether revoked memberships retain historical rows via a partial unique index `WHERE Status <> 'Revoked'` vs. reactivating a strict `(UserId, BusinessId)` unique row.
- **Q5:** Physical representation of business activation state (`Status` enum vs. boolean `IsActive`).
- **Q12:** Exact optional business profile contact/address fields (`ContactEmail`, `ContactPhone`, `AddressLine`) and supported `BusinessType` values.
- **Q13:** Identity context scope (4-table `IdentityUserContext` vs. 7-table `IdentityDbContext` targeting `IdentitySchemaVersions.Version2`).
- **Q14:** Lifecycle separation between `BusinessMemberships.Status = Invited` vs. `BusinessInvitations` as sole invitation state.
- Physical invitation token hashing, expiry, and staff-onboarding details (`M1-F08` proposals pending schema review).
- Post-MVP platform administrator authorization implementation (`M1-F10`).

## 12. Change control

Changes to the workspace model affect all modules. Record proposed changes in a pull request, explain the impact on module ownership and data isolation, and obtain team agreement before changing entities or migrations.

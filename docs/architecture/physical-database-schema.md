# Olgax Book — Physical Database Schema Specification (PostgreSQL & EF Core 10)

**Project:** Olgax Book
**Team:** Dark Devs — Group IT 14
**Document:** Physical Database Schema Specification (MVP Baseline)
**Version:** 1.2 (Approved via Delegated Project-Lead Authority — Migration-Ready Baseline)
**Status:** Approved through delegated Project Lead authority (2026-12-02) for `Q1`–`Q20` and listed technical recommendations; zero remaining physical-schema blockers for `001_PlatformBaseline`

---

## 1. Purpose, Scope, and Approval Status

This document defines the physical PostgreSQL database schema for the **Olgax Book MVP** based on the finalized `D1`–`D10` architectural decisions, the approved `Q1`–`Q20` database-design baseline, and the approved implementation-level technical recommendations.

### Governance and Approval Status

- **Finalized architectural direction (`D1`–`D10`):** Approved at the architectural level and finalized under team delegation in `architecture-decision-clarification-register.md`.
- **Delegated physical-schema approval (`2026-12-02`):** All five team members delegated authority to the Project Lead to approve architecture and database-design decisions. The Project Lead has approved `Q1`–`Q20` (including the final four MVP enum decisions `Q17`–`Q20`) and the 11 technical recommendations in §3.1 on `2026-12-02` (recorded in §17). Individual member signatures were not separately collected and are not fabricated.
- **Migration readiness:** All physical-schema blockers are resolved; the specification is ready for initial EF Core baseline migration (`001_PlatformBaseline`) generation when implementation begins (§18).
- **Documentation-only scope:** No application source code, EF Core entities, DbContext classes, SQL migration scripts, or other architecture documents are modified by this specification.

---

## 2. Source-of-Truth Hierarchy

Where details overlap across repository documents, authority follows this strict order:

1. **`docs/architecture/architecture-decision-clarification-register.md`** — Authoritative for finalized technical rules `D1`–`D10`.
2. **`docs/architecture/module-feature-inventory.md`** — Authoritative for MVP vs. Post-MVP feature classification, module ownership, and functional acceptance criteria.
3. **`docs/architecture/database-design-decisions.md`**, **`docs/architecture/logical-erd.md`**, **`docs/architecture/business-workspace-model.md`**, and **`docs/architecture/api-conventions-and-dto-standards.md`** — Reconciled downstream architecture specifications (merged via PR #8 on `develop` commit `cbaea3b00e7a9f26fd1d93e152ab4a64cda09bc7`).
4. **This document (`docs/architecture/physical-database-schema.md`)** — Physical PostgreSQL & EF Core 10 specification applying `D1`–`D10`, approved `Q1`–`Q20`, and approved technical recommendations under delegated Project Lead authority (2026-12-02).

---

## 3. Approved Q1–Q20 Decision Summary (Delegated Project-Lead Approval — 2026-12-02)

All twenty decisions below (`Q1`–`Q20`) are **approved through delegated Project Lead authority on 2026-12-02** (all five team members delegated architecture and database-design approval authority to the Project Lead; individual signatures were not separately collected).

| # | Topic | Approved Physical Schema Decision |
|---|---|---|
| **Q1** | PostgreSQL identifier casing | Lowercase `snake_case` for all tables, columns, primary keys, foreign keys, unique constraints, CHECK constraints, and indexes (via central EF Core naming convention). |
| **Q2** | Enum database storage | Persist all MVP enums as `varchar` strings with database `CHECK` constraints (not integer ordinals and not PostgreSQL native `ENUM` types). |
| **Q3** | `business_memberships` uniqueness & revocation | Maintain one row per `(business_id, user_id)` via `UNIQUE (business_id, user_id)`. Retain revoked rows rather than creating duplicate lifecycle rows; reactivate on re-invitation acceptance and clear `revoked_at = NULL`. Approved statuses: `active`, `suspended`, `revoked` (no `invited`). |
| **Q4** | `appointment_services.staff_member_id` nullability | `NOT NULL`. Public/internal requests may request "Any available staff", but every persisted `appointment_services` row must store its resolved concrete `staff_member_id` (`D5`). Resolves the `M5-F03` unassigned-grouping contradiction in favor of concrete staff assignment (`module-feature-inventory.md` to be corrected separately). |
| **Q5** | `businesses` activation state | `businesses.is_active boolean NOT NULL DEFAULT true` for MVP active/inactive state. Do not introduce an unapproved suspension status on `businesses`. |
| **Q6** | `appointments.total_amount` & `booking_reference` | Persist `appointments.total_amount numeric(12,2) NOT NULL` as a booking-time snapshot alongside per-line snapshots (`service_name_snapshot`, `duration_minutes_snapshot`, `unit_price_snapshot`). Omit `booking_reference` in MVP because no approved source requires it. |
| **Q7** | Manual payment fields | Require `payment_method` when recording a manual payment (`NOT NULL` in MVP: `cash`, `card_terminal`, `bank_transfer` per `M4-F04`); keep `notes`, `payment_provider`, and `provider_reference` nullable. Enforce `payments.paid_at` consistency in Application payment-state transition logic (no DB `CHECK`). |
| **Q8** | Identity table naming | Retain standard ASP.NET Core Identity logical table names mapped to Q1 `snake_case` (`asp_net_users`, `asp_net_roles`, `asp_net_user_roles`, `asp_net_user_claims`, `asp_net_user_logins`, `asp_net_user_tokens`, `asp_net_role_claims`). |
| **Q9** | Database enum string casing | Store enum strings in PostgreSQL as lowercase `snake_case`, while API JSON wire contracts remain `camelCase` per `D4`/`D9`. Explicit mapping documented in §10. |
| **Q10** | Operating-hours overlap enforcement | Validate non-overlapping periods per `(business_id, day_of_week)` transactionally while locking the parent `businesses` row (`SELECT ... FOR UPDATE`), coordinated with booking and staff-schedule locking (§12). Does not claim universal deadlock freedom. |
| **Q11** | `refunds.reason` nullability | `refunds.reason` is nullable (`text NULL`). |
| **Q12** | Optional profile & internal note columns | Omit unapproved optional business contact/address columns, omit `businesses.business_type` until approved values and a real MVP requirement are established, and omit `appointments.internal_notes` from MVP. |
| **Q13** | Identity DbContext scope | Use `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` with its 7 standard Identity tables (`IdentitySchemaVersions.Version2` approved to exclude passkey tables; `asp_net_users.is_active BOOLEAN NOT NULL DEFAULT TRUE` for global account status). Global Identity roles remain strictly distinct from business-scoped `Owner`/`Admin`/`Staff` membership roles. |
| **Q14** | Invitation lifecycle source of truth | `business_invitations` owns pending invitation state. Accepting an invitation creates or reactivates the `(business_id, user_id)` row in `business_memberships` (clearing `revoked_at`). Do not duplicate `invited` state in `business_memberships`. |
| **Q15** | Pending-payment reservation policy | Pending payments reserve against `appointments.total_amount`: `net_settled + pending_reserved + new_payment_amount <= appointments.total_amount` under an `appointments` row lock; `pending → succeeded` locks `appointments` then `payments`, excludes the transitioning payment from `pending_reserved`, and revalidates (§11–§12). |
| **Q16** | Aggregate payment status precedence | Approved deterministic 7-status precedence (§11): zero-value appointment with no `pending`/`failed` attempts → `paid`; refunded-all + new `pending` → `pending` (not `refunded`); partial refund followed by replacement payment restoring `net_settled = total_amount` → remains `partially_refunded` (`partiallyRefunded`). |
| **Q17** | `appointments.booking_source` | Approved values: `public_booking`, `internal_staff` (API JSON: `publicBooking`, `internalStaff`). Determined server-side only (never trusted from client); no separate `walk_in`, `phone`, or `web` values in MVP. |
| **Q18** | `staff_availability_exceptions.exception_type` | Approved values: `blocked`, `extra_availability` (API JSON: `blocked`, `extraAvailability`). `extra_availability` adds staff availability outside recurring `staff_schedules` but remains strictly constrained by `business_operating_hours` and `business_holidays` (must not extend opening hours or override holidays). |
| **Q19** | `notifications.status` | Approved values: `pending`, `scheduled`, `sent`, `failed`, `cancelled` (API JSON identical). Lifecycle: `pending` → `sent` \| `failed`; `scheduled` → `sent` \| `failed` \| `cancelled`. Only `failed` is eligible for manual resend, which retains the existing record and resets `failed` → `pending` without adding a notification-attempt table; `cancelled` is terminal and cannot be resent. |
| **Q20** | `notifications.notification_type` | Approved values: `appointment_confirmation`, `appointment_rescheduled`, `appointment_cancelled`, `appointment_reminder`, `member_invitation` (API JSON `camelCase`). No password-reset or other Post-MVP notification workflows in MVP. |

### 3.1 Approved Implementation-Level Technical Recommendations (2026-12-02)

The following eleven implementation-level schema recommendations are **approved via delegated Project Lead authority on 2026-12-02**:

1. `IdentitySchemaVersions.Version2`; exclude passkey tables (`asp_net_user_passkeys`) from MVP.
2. Unique global Identity `normalized_email` partial index (`uq_asp_net_users_normalized_email`).
3. Unique `(business_id, date)` business holiday constraint (`uq_business_holidays_business_id_date`).
4. Partial unique pending invitation index on `(business_id, normalized_email) WHERE status = 'pending'` (`uq_business_invitations_pending_email`); explicitly **no** partial unique index on `(business_id, staff_member_id)` for pending invitations.
5. Partial unique business-customer user association index on `(business_id, user_id) WHERE user_id IS NOT NULL` (`uq_business_customers_business_id_user_id`).
6. `refresh_tokens.token_family_id` for session-family reuse revocation.
7. Composite tenant foreign keys `(business_id, <ref_id>)` → `<parent>(business_id, id)` where specified in §5 and §7.
8. Extended concurrency and locking protocol in §12.
9. Revenue analytics partial indexes on succeeded payments (`ix_payments_business_paid_at`) and succeeded refunds (`ix_refunds_business_succeeded_created`).
10. Refresh-token replacement self-FK (`fk_refresh_tokens_replaced_by_token_id`) using `ON DELETE SET NULL`.
11. Safe terminal status/timestamp `CHECK` constraints for accepted invitations (`ck_business_invitations_accepted_at`) and cancelled appointments (`ck_appointments_cancelled_at`).

---

## 4. MVP Table Inventory (26 Tables Total)

Cross-verification against `logical-erd.md` §6 and `module-feature-inventory.md` confirms **19 custom MVP tables** plus **7 standard ASP.NET Core Identity tables** (**26 tables total**).

| Module | Owner | MVP Tables | Count |
|---|---|---|---|
| **ASP.NET Core Identity (Global Auth — Q8, Q13)** | Mohamed H (`M1`) | `asp_net_users`, `asp_net_roles`, `asp_net_user_roles`, `asp_net_user_claims`, `asp_net_user_logins`, `asp_net_user_tokens`, `asp_net_role_claims` | 7 |
| **M1 — Platform, Auth & Workspaces** | Mohamed H (`M1`) | `refresh_tokens`, `businesses`, `business_memberships`, `business_invitations` | 4 |
| **M2 — Booking Engine & Appointments** | Aakil MPM (`M2`) | `appointments`, `appointment_services` | 2 |
| **M3 — Services, Staff & Customers** | Gonamadawaththa PM (`M3`) | `services`, `staff_members`, `staff_services`, `staff_schedules`, `staff_availability_exceptions`, `business_customers` | 6 |
| **M4 — Notifications & Payments** | Munasingha LALK (`M4`) | `payments`, `refunds`, `notifications` | 3 |
| **M5 — Settings, Hours & Administration** | Dissanayaka DMDS (`M5`) | `business_operating_hours`, `business_holidays`, `business_settings`, `business_audit_logs` | 4 |
| **Total MVP Tables** | All 5 owners | 19 custom + 7 Identity | **26** |

---

## 5. Detailed MVP Table Definitions

### Conventions Applied Across All Tables

- **Primary keys:** `uuid` (application-generated UUIDs; exact generation strategy `Guid.CreateVersion7()` vs. `Guid.NewGuid()` remains an open engineering choice per `api-conventions-and-dto-standards.md` §19).
- **Timestamps:** `timestamptz` (UTC instants only; never local server time).
- **Business-local dates and clock times:** `date` (`DateOnly`) and `time` (`TimeOnly`), always interpreted in `businesses.time_zone`.
- **Money:** `numeric(12,2)` (never `real` or `double precision`).
- **Delete behavior:** `ON DELETE RESTRICT` on all operational, catalog, and financial relationships to prevent accidental cascading loss of historical records (`D8`).
- **Tenant composite keys:** Tables targeted by business-scoped child foreign keys expose `UNIQUE (business_id, id)` so composite tenant foreign keys `(business_id, <ref_id>)` enforce tenant isolation at the database level.

---

### 5.1 Standard ASP.NET Core Identity Tables (7 Tables — M1, Q8, Q13)

*EF Core 10 & Identity schema configuration notes (`D1`, `Q8`, `Q13`):*
- *`IdentitySchemaVersions.Version2` (approved recommendation #1):* Represents the classic 7-table ASP.NET Core Identity schema and **excludes** the .NET 10 `Version3` passkey entity (`asp_net_user_passkeys`). In ASP.NET Core 10, `IdentityUserContext.OnModelCreatingVersion2` automatically defaults `maxKeyLength` to **`128`** when `options.Stores.MaxLengthForKeys` is `0`, producing `varchar(128)` key columns on `asp_net_user_logins` and `asp_net_user_tokens`. Setting `options.Stores.MaxLengthForKeys = 128` explicitly is optional and not mandatory to obtain the `Version2` default.
- *Design-time & runtime consistency:* All Identity options affecting the EF Core model (`SchemaVersion`, `MaxLengthForKeys`) must be configured identically at both design time (e.g., `IDesignTimeDbContextFactory` / migration host) and runtime so generated migrations match runtime metadata.
- *Naming convention verification (`Q1`):* `IdentityDbContext.OnModelCreating` hardcodes explicit table and index names (e.g., `"AspNetUsers"`, `"EmailIndex"`, `"UserNameIndex"`, `"RoleNameIndex"`). When applying `EFCore.NamingConventions` (`UseSnakeCaseNamingConvention()`), inspect generated migrations and explicitly configure snake_case table/index names after `base.OnModelCreating(builder)` where needed.

#### 1. `asp_net_users`
Global user accounts extending `IdentityUser<Guid>` (`D1`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_asp_net_users`) |
| `full_name` | `varchar(200)` | `NOT NULL` | — | Custom domain property (`logical-erd.md` §3) |
| `is_active` | `boolean` | `NOT NULL` | `true` | Global account active/inactive flag (approved; no unsupported global status enum values) |
| `user_name` | `varchar(256)` | `NULL` | — | Standard Identity username |
| `normalized_user_name` | `varchar(256)` | `NULL` | — | Standard Identity normalized username |
| `email` | `varchar(256)` | `NULL` | — | Standard Identity display email (required by app validation) |
| `normalized_email` | `varchar(256)` | `NULL` | — | Standard Identity uppercase/normalized email |
| `email_confirmed` | `boolean` | `NOT NULL` | `false` | Standard Identity flag |
| `password_hash` | `text` | `NULL` | — | ASP.NET Core Identity salted hash |
| `security_stamp` | `text` | `NULL` | — | Rotated on security-critical account changes |
| `concurrency_stamp` | `text` | `NULL` | — | Optimistic concurrency token |
| `phone_number` | `text` | `NULL` | — | Standard Identity optional phone |
| `phone_number_confirmed` | `boolean` | `NOT NULL` | `false` | Standard Identity flag |
| `two_factor_enabled` | `boolean` | `NOT NULL` | `false` | Standard Identity flag (MFA out of MVP scope per `D1`) |
| `lockout_end` | `timestamptz` | `NULL` | — | Standard Identity lockout timestamp (UTC) |
| `lockout_enabled` | `boolean` | `NOT NULL` | `true` | Standard Identity flag |
| `access_failed_count` | `integer` | `NOT NULL` | `0` | Standard Identity failed-login counter |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Custom audit timestamp (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Custom audit timestamp (UTC) |

- **Primary Key:** `pk_asp_net_users (id)`
- **Foreign Keys:** None
- **Unique Constraints / Unique Indexes:**
  - `uq_asp_net_users_normalized_user_name`: `UNIQUE (normalized_user_name)` (standard Identity index; `WHERE normalized_user_name IS NOT NULL`)
  - `uq_asp_net_users_normalized_email`: `UNIQUE (normalized_email) WHERE normalized_email IS NOT NULL` *(approved recommendation #2: overrides Identity's default non-unique email index to prevent duplicate-account races)*
- **CHECK Constraints:** `ck_asp_net_users_access_failed_count`: `access_failed_count >= 0`
- **Indexes:** Covered by unique indexes above.

#### 2. `asp_net_roles`
Global Identity roles (`IdentityRole<Guid>`). Distinct from business-scoped roles (`Owner`, `Admin`, `Staff`). Reserved for future platform-level roles such as Post-MVP `M1-F10` (`PlatformAdmin`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_asp_net_roles`) |
| `name` | `varchar(256)` | `NULL` | — | Global role name |
| `normalized_name` | `varchar(256)` | `NULL` | — | Normalized role name |
| `concurrency_stamp` | `text` | `NULL` | — | Optimistic concurrency token |

- **Primary Key:** `pk_asp_net_roles (id)`
- **Unique Index:** `uq_asp_net_roles_normalized_name` on `(normalized_name) WHERE normalized_name IS NOT NULL`

#### 3. `asp_net_user_roles`
Standard Identity join table between `asp_net_users` and `asp_net_roles`.

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `user_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_users(id)` |
| `role_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_roles(id)` |

- **Primary Key:** `pk_asp_net_user_roles (user_id, role_id)`
- **Foreign Keys:** `fk_asp_net_user_roles_user_id` → `asp_net_users(id) ON DELETE CASCADE` (standard Identity), `fk_asp_net_user_roles_role_id` → `asp_net_roles(id) ON DELETE CASCADE` (standard Identity)
- **Indexes:** `ix_asp_net_user_roles_role_id (role_id)`

#### 4. `asp_net_user_claims`
Standard Identity user claims table.

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `integer` | `NOT NULL` | `GENERATED BY DEFAULT AS IDENTITY` | Primary key (`pk_asp_net_user_claims`) |
| `user_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_users(id)` |
| `claim_type` | `text` | `NULL` | — | Claim type |
| `claim_value` | `text` | `NULL` | — | Claim value |

- **Primary Key:** `pk_asp_net_user_claims (id)`
- **Foreign Key:** `fk_asp_net_user_claims_user_id` → `asp_net_users(id) ON DELETE CASCADE`
- **Indexes:** `ix_asp_net_user_claims_user_id (user_id)`

#### 5. `asp_net_user_logins`
Standard Identity external-login link table (unused in MVP; retained by `IdentityDbContext` per `Q13`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `login_provider` | `varchar(128)` | `NOT NULL` | — | Composite PK part 1 |
| `provider_key` | `varchar(128)` | `NOT NULL` | — | Composite PK part 2 |
| `provider_display_name` | `text` | `NULL` | — | Display label |
| `user_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_users(id)` |

- **Primary Key:** `pk_asp_net_user_logins (login_provider, provider_key)`
- **Foreign Key:** `fk_asp_net_user_logins_user_id` → `asp_net_users(id) ON DELETE CASCADE`
- **Indexes:** `ix_asp_net_user_logins_user_id (user_id)`

#### 6. `asp_net_user_tokens`
Standard Identity user tokens table (retained by `IdentityDbContext` per `Q13`; distinct from Olgax Book's hashed `refresh_tokens` table).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `user_id` | `uuid` | `NOT NULL` | — | Composite PK part 1; FK → `asp_net_users(id)` |
| `login_provider` | `varchar(128)` | `NOT NULL` | — | Composite PK part 2 |
| `name` | `varchar(128)` | `NOT NULL` | — | Composite PK part 3 |
| `value` | `text` | `NULL` | — | Token value |

- **Primary Key:** `pk_asp_net_user_tokens (user_id, login_provider, name)`
- **Foreign Key:** `fk_asp_net_user_tokens_user_id` → `asp_net_users(id) ON DELETE CASCADE`

#### 7. `asp_net_role_claims`
Standard Identity role claims table.

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `integer` | `NOT NULL` | `GENERATED BY DEFAULT AS IDENTITY` | Primary key (`pk_asp_net_role_claims`) |
| `role_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_roles(id)` |
| `claim_type` | `text` | `NULL` | — | Claim type |
| `claim_value` | `text` | `NULL` | — | Claim value |

- **Primary Key:** `pk_asp_net_role_claims (id)`
- **Foreign Key:** `fk_asp_net_role_claims_role_id` → `asp_net_roles(id) ON DELETE CASCADE`
- **Indexes:** `ix_asp_net_role_claims_role_id (role_id)`

---

### 5.2 Module 1 — Platform, Authentication & User Management (4 Custom Tables)

#### 8. `refresh_tokens`
Persists 7-day hashed refresh-token sessions for atomic rotation, logout revocation, and reuse detection (`D1`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_refresh_tokens`) |
| `user_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_users(id)` |
| `token_family_id` | `uuid` | `NOT NULL` | — | Session rotation family ID *(approved recommendation #6 for reuse revocation)* |
| `token_hash` | `varchar(128)` | `NOT NULL` | — | Cryptographic hash (e.g. SHA-256 hex) of raw refresh token; raw token never stored |
| `expires_at` | `timestamptz` | `NOT NULL` | — | Expiry instant (UTC; 7-day lifetime per `D1`) |
| `revoked_at` | `timestamptz` | `NULL` | — | Revocation instant (UTC) on rotation, logout, or reuse detection |
| `replaced_by_token_id` | `uuid` | `NULL` | — | Self-FK → `refresh_tokens(id)` linking rotated successor |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Issuance instant (UTC) |

- **Primary Key:** `pk_refresh_tokens (id)`
- **Foreign Keys:**
  - `fk_refresh_tokens_user_id`: `(user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
  - `fk_refresh_tokens_replaced_by_token_id`: `(replaced_by_token_id)` → `refresh_tokens(id) ON DELETE SET NULL` *(nullable single-column self-FK: allows safe purging of expired replacement tokens per §13 by clearing the predecessor's direct successor link while preserving `token_family_id` and `revoked_at` reuse-detection semantics)*
- **Unique Constraints:** `uq_refresh_tokens_token_hash (token_hash)`
- **CHECK Constraints:**
  - `ck_refresh_tokens_expires_after_created`: `expires_at > created_at`
  - `ck_refresh_tokens_no_self_replace`: `replaced_by_token_id IS NULL OR replaced_by_token_id <> id`
- **Indexes:**
  - `ix_refresh_tokens_user_id_expires_at (user_id, expires_at)`
  - `ix_refresh_tokens_token_family_id (token_family_id)`

#### 9. `businesses`
Tenant root representing a workspace (`business-workspace-model.md`, `D3`, `D6`, `D8`, `D10`, `Q5`, `Q12`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_businesses`) |
| `name` | `varchar(200)` | `NOT NULL` | — | Business display name |
| `slug` | `varchar(100)` | `NOT NULL` | — | Globally unique lowercase immutable MVP slug (`D10`) |
| `is_active` | `boolean` | `NOT NULL` | `true` | Soft deactivation flag (`D8`, `Q5`) |
| `time_zone` | `varchar(100)` | `NOT NULL` | — | IANA time zone ID (e.g. `Asia/Colombo`, `D3`) |
| `currency` | `char(3)` | `NOT NULL` | — | ISO 4217 3-letter code (`D6`; schema currency-aware, `LKR` only enabled in MVP app config) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_businesses (id)`
- **Foreign Keys:** None
- **Unique Constraints:** `uq_businesses_slug (slug)` (`D10` global database-level uniqueness)
- **CHECK Constraints:**
  - `ck_businesses_slug_format`: `slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'` (enforces lowercase ASCII `a–z`, `0–9`, `-` with no leading, trailing, or consecutive hyphens per `D10`; reserved route names validated in application layer)
  - `ck_businesses_currency_format`: `currency ~ '^[A-Z]{3}$'` (ISO 4217 uppercase 3-letter format; does **not** restrict to `'LKR'` at DB level per `D6`)
- **Indexes:** Covered by `pk_businesses` and `uq_businesses_slug`.
- **Notes (`Q12`):** Unapproved optional contact/address fields (`contact_email`, `contact_phone`, `address_line`) and `business_type` are omitted from MVP until approved values and a concrete MVP requirement are established.

#### 10. `business_memberships`
Links a global user to a business with a business-scoped role and live active/revoked status (`D2`, `Q3`, `Q14`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_memberships`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `user_id` | `uuid` | `NOT NULL` | — | FK → `asp_net_users(id)` |
| `role` | `varchar(20)` | `NOT NULL` | — | Business role (`owner`, `admin`, `staff` per `D2`) |
| `status` | `varchar(20)` | `NOT NULL` | `'active'` | Membership state (`active`, `suspended`, `revoked`; no `invited` per `Q14`) |
| `joined_at` | `timestamptz` | `NOT NULL` | `now()` | Timestamp when membership became active (UTC) |
| `revoked_at` | `timestamptz` | `NULL` | — | Timestamp when membership was revoked (UTC, `D2`; must be cleared to `NULL` if reactivated per `Q3`/`Q14`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_business_memberships (id)`
- **Foreign Keys:**
  - `fk_business_memberships_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_business_memberships_user_id`: `(user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_business_memberships_business_id_user_id (business_id, user_id)` (`Q3` — one record per user/business, reactivated if re-invited)
- **CHECK Constraints:**
  - `ck_business_memberships_role`: `role IN ('owner', 'admin', 'staff')` (`D2`)
  - `ck_business_memberships_status`: `status IN ('active', 'suspended', 'revoked')` *(approved per `D2`, `Q3`, `Q14`; `invited` is intentionally excluded because `business_invitations` owns pending invitations)*
- **Indexes:**
  - `ix_business_memberships_user_id_status (user_id, status)` (fast workspace listing `M1-F05` & live auth checks `D2`)
  - `ix_business_memberships_business_id_role_status (business_id, role, status)` (fast last-active-owner safeguard checks `D2`)

#### 11. `business_invitations`
Owns pending workspace/staff invitation lifecycle (`M1-F08` MVP, `Q14`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_invitations`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `email` | `varchar(256)` | `NOT NULL` | — | Invited display email |
| `normalized_email` | `varchar(256)` | `NOT NULL` | — | Trimmed lowercase email for lookup and duplicate prevention |
| `role` | `varchar(20)` | `NOT NULL` | — | Target membership role (`owner`, `admin`, `staff`) |
| `staff_member_id` | `uuid` | `NULL` | — | Optional same-business `staff_members` link (`M1-F08` AC #2–#3) |
| `invited_by_user_id` | `uuid` | `NOT NULL` | — | Acting user who issued the invitation (`M1-F08`) |
| `token_hash` | `varchar(128)` | `NOT NULL` | — | Hash of single-use invitation token (`M1-F08` AC #1) |
| `status` | `varchar(20)` | `NOT NULL` | `'pending'` | Lifecycle state (`pending`, `accepted`, `revoked`, `expired`) |
| `expires_at` | `timestamptz` | `NOT NULL` | — | Expiry instant (UTC) |
| `accepted_at` | `timestamptz` | `NULL` | — | Acceptance instant (UTC) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_business_invitations (id)`
- **Foreign Keys:**
  - `fk_business_invitations_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_business_invitations_staff_member`: `(business_id, staff_member_id)` → `staff_members(business_id, id) ON DELETE RESTRICT` *(nullable composite FK; PostgreSQL `MATCH SIMPLE` skips check when `staff_member_id IS NULL` and enforces same-business match when non-null)*
  - `fk_business_invitations_invited_by_user_id`: `(invited_by_user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
- **Unique Constraints / Partial Unique Indexes:**
  - `uq_business_invitations_token_hash (token_hash)`
  - `uq_business_invitations_pending_email`: `UNIQUE (business_id, normalized_email) WHERE status = 'pending'` *(approved recommendation #4: prevents duplicate active pending invitations to the same email in one business)*
- **CHECK Constraints:**
  - `ck_business_invitations_role`: `role IN ('owner', 'admin', 'staff')`
  - `ck_business_invitations_status`: `status IN ('pending', 'accepted', 'revoked', 'expired')`
  - `ck_business_invitations_expires_after_created`: `expires_at > created_at`
  - `ck_business_invitations_email_consistency`: `btrim(email) <> '' AND normalized_email = btrim(normalized_email) AND normalized_email <> ''` *(canonical lowercase normalization via .NET `Trim().ToLowerInvariant()` is enforced in the Application layer; see `business_customers` note on SQL vs. .NET Unicode case-folding)*
  - `ck_business_invitations_accepted_at`: `(status = 'accepted' AND accepted_at IS NOT NULL) OR (status <> 'accepted' AND accepted_at IS NULL)` *(approved recommendation #11: safe DB CHECK because `accepted` is a terminal one-way invitation state)*
- **Indexes:**
  - `ix_business_invitations_business_id_status (business_id, status)`
  - `ix_business_invitations_staff_member (business_id, staff_member_id) WHERE staff_member_id IS NOT NULL` *(intentionally non-unique: no partial unique index is added on `(business_id, staff_member_id)` for pending invitations so legitimate invitation workflows are not restricted; email pending uniqueness is preserved via `uq_business_invitations_pending_email`)*

---

### 5.3 Module 3 — Services, Staff & Customers (6 Custom Tables)

*(Ordered before Module 2 in DDL/dependency order because `appointments` and `appointment_services` reference `business_customers`, `services`, and `staff_members`.)*

#### 12. `services`
Service catalogue offered by a business (`M3-F01`, `D6`, `D8`). Inherits `businesses.currency`.

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_services`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `name` | `varchar(200)` | `NOT NULL` | — | Service display name |
| `description` | `text` | `NULL` | — | Optional service description |
| `duration_minutes` | `integer` | `NOT NULL` | — | Service duration in whole minutes (`> 0`) |
| `price` | `numeric(12,2)` | `NOT NULL` | — | Current catalog unit price (`>= 0`; inherits `businesses.currency`, `D6`) |
| `is_active` | `boolean` | `NOT NULL` | `true` | Soft deactivation flag (`D8`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_services (id)`
- **Foreign Keys:** `fk_services_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_services_business_id_id (business_id, id)` *(composite FK target)*
- **CHECK Constraints:**
  - `ck_services_duration_positive`: `duration_minutes > 0` (`M3-F01` AC #1)
  - `ck_services_price_non_negative`: `price >= 0` (`M3-F01` AC #1)
- **Indexes:** `ix_services_business_id_is_active (business_id, is_active)`

#### 13. `staff_members`
Business-specific staff profiles supporting login-free operation (`M3-F03`, `D5`, `D8`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_staff_members`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `user_id` | `uuid` | `NULL` | — | Optional FK → `asp_net_users(id)` when staff has login access |
| `full_name` | `varchar(200)` | `NOT NULL` | — | Public-safe staff display name |
| `email` | `varchar(256)` | `NULL` | — | Optional internal staff email (never returned on public routes) |
| `phone` | `varchar(50)` | `NULL` | — | Optional internal staff phone (never returned on public routes) |
| `job_title` | `varchar(150)` | `NULL` | — | Optional public-safe title |
| `is_active` | `boolean` | `NOT NULL` | `true` | Soft deactivation flag (`D8`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_staff_members (id)`
- **Foreign Keys:**
  - `fk_staff_members_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_staff_members_user_id`: `(user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
- **Unique Constraints / Partial Unique Indexes:**
  - `uq_staff_members_business_id_id (business_id, id)` *(composite FK target)*
  - `uq_staff_members_business_id_user_id`: `UNIQUE (business_id, user_id) WHERE user_id IS NOT NULL` *(enforces `M1-F08` AC #2: a user links to at most one staff profile per business)*
- **CHECK Constraints:** None beyond `NOT NULL`.
- **Indexes:**
  - `ix_staff_members_business_id_is_active (business_id, is_active)`
  - `ix_staff_members_user_id (user_id) WHERE user_id IS NOT NULL`

#### 14. `staff_services`
Staff-to-service eligibility join table (`M3-F04`). Includes `business_id` for composite tenant FKs (technical recommendation per `logical-erd.md` §3).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `business_id` | `uuid` | `NOT NULL` | — | Tenant scope for composite FKs |
| `staff_member_id` | `uuid` | `NOT NULL` | — | Composite PK part 1 |
| `service_id` | `uuid` | `NOT NULL` | — | Composite PK part 2 |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Assignment timestamp (UTC) |

- **Primary Key:** `pk_staff_services (business_id, staff_member_id, service_id)`
- **Foreign Keys:**
  - `fk_staff_services_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_staff_services_staff_member`: `(business_id, staff_member_id)` → `staff_members(business_id, id) ON DELETE RESTRICT`
  - `fk_staff_services_service`: `(business_id, service_id)` → `services(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** Covered by PK.
- **CHECK Constraints:** None.
- **Indexes:** `ix_staff_services_business_id_service_id (business_id, service_id)` (fast lookup of eligible staff per service for `M2-F01`/`M2-F02`).

#### 15. `staff_schedules`
Recurring weekly staff shifts in business-local time (`M3-F05`, `D3`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_staff_schedules`) |
| `business_id` | `uuid` | `NOT NULL` | — | Tenant scope for composite FK |
| `staff_member_id` | `uuid` | `NOT NULL` | — | Composite FK → `staff_members(business_id, id)` |
| `day_of_week` | `integer` | `NOT NULL` | — | `0` = Sunday … `6` = Saturday (aligns with .NET `System.DayOfWeek`) |
| `start_time` | `time` | `NOT NULL` | — | Shift start in `businesses.time_zone` (`TimeOnly`) |
| `end_time` | `time` | `NOT NULL` | — | Shift end in `businesses.time_zone` (`TimeOnly`, `> start_time`) |
| `effective_from` | `date` | `NULL` | — | Optional inclusive start date (`DateOnly`) |
| `effective_to` | `date` | `NULL` | — | Optional inclusive end date (`DateOnly`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_staff_schedules (id)`
- **Foreign Keys:**
  - `fk_staff_schedules_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_staff_schedules_staff_member`: `(business_id, staff_member_id)` → `staff_members(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** None (multiple non-overlapping shifts per weekday permitted; overlap validated transactionally under `staff_members` row lock — normal B-tree index cannot enforce interval non-overlap).
- **CHECK Constraints:**
  - `ck_staff_schedules_day_of_week`: `day_of_week BETWEEN 0 AND 6`
  - `ck_staff_schedules_time_order`: `start_time < end_time` (`M3-F05` AC #1; overnight shifts deferred)
  - `ck_staff_schedules_effective_dates`: `effective_from IS NULL OR effective_to IS NULL OR effective_from <= effective_to`
- **Indexes:** `ix_staff_schedules_business_staff_day (business_id, staff_member_id, day_of_week)`

#### 16. `staff_availability_exceptions`
Dated overrides (leave/blocked time or extra availability) to a staff member's recurring schedule (`M3-F06`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_staff_availability_exceptions`) |
| `business_id` | `uuid` | `NOT NULL` | — | Tenant scope for composite FK |
| `staff_member_id` | `uuid` | `NOT NULL` | — | Composite FK → `staff_members(business_id, id)` |
| `start_at` | `timestamptz` | `NOT NULL` | — | Exception start instant (UTC) |
| `end_at` | `timestamptz` | `NOT NULL` | — | Exception end instant (UTC; `> start_at`) |
| `exception_type` | `varchar(30)` | `NOT NULL` | — | `blocked` (unavailable interval) or `extra_availability` (additional availability outside recurring `staff_schedules`, constrained by business operating hours and holidays; `Q18`) |
| `reason` | `text` | `NULL` | — | Optional reason/note |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_staff_availability_exceptions (id)`
- **Foreign Keys:**
  - `fk_staff_availability_exceptions_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_staff_availability_exceptions_staff_member`: `(business_id, staff_member_id)` → `staff_members(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** None.
- **CHECK Constraints:**
  - `ck_staff_availability_exceptions_time_order`: `end_at > start_at` (`M3-F06` AC #1)
  - `ck_staff_availability_exceptions_type`: `exception_type IN ('blocked', 'extra_availability')` (`Q18`)
- **Indexes:** `ix_staff_availability_exceptions_staff_window (business_id, staff_member_id, start_at, end_at)`

#### 17. `business_customers`
Business-specific customer profiles supporting walk-in/phone guests (`email = NULL`) and email-deduplicated repeat customers (`M3-F07`, `D7`, `D8`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_customers`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `user_id` | `uuid` | `NULL` | — | Optional FK → `asp_net_users(id)` for registered customers |
| `full_name` | `varchar(200)` | `NOT NULL` | — | Customer display name |
| `email` | `varchar(256)` | `NULL` | — | Optional display email (`D7`; required only on public `M2-F03`) |
| `normalized_email` | `varchar(256)` | `NULL` | — | Trimmed lowercase email (`NULL` if blank/whitespace, `D7`) |
| `phone` | `varchar(50)` | `NULL` | — | Optional phone number |
| `notes` | `text` | `NULL` | — | Optional business-private customer notes |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_business_customers (id)`
- **Foreign Keys:**
  - `fk_business_customers_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_business_customers_user_id`: `(user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
- **Unique Constraints / Partial Unique Indexes:**
  - `uq_business_customers_business_id_id (business_id, id)` *(composite FK target)*
  - `uq_business_customers_business_id_normalized_email`: `UNIQUE (business_id, normalized_email) WHERE normalized_email IS NOT NULL` (`D7`)
  - `uq_business_customers_business_id_user_id`: `UNIQUE (business_id, user_id) WHERE user_id IS NOT NULL` *(approved recommendation #5: at most one customer profile per registered user within a single business)*
- **CHECK Constraints:**
  - `ck_business_customers_email_consistency`: `(email IS NULL AND normalized_email IS NULL) OR (email IS NOT NULL AND normalized_email IS NOT NULL AND btrim(email) <> '' AND normalized_email = btrim(normalized_email) AND normalized_email <> '')` *(enforces null-pairing and trimmed non-empty invariants at the DB layer; canonical lowercase normalization uses a single shared .NET `Trim().ToLowerInvariant()` helper in the Application layer across all write and lookup paths — SQL `lower(btrim(...))` is intentionally not relied upon to replicate .NET Unicode case-folding for non-ASCII characters)*
- **Indexes:**
  - `ix_business_customers_business_id_full_name (business_id, full_name)`

---

### 5.4 Module 2 — Booking Engine & Appointment Management (2 Custom Tables)

#### 18. `appointments`
Parent multi-service appointment record (`M2-F03`–`M2-F09`, `D4`, `D5`, `D6`, `D8`, `Q6`, `Q12`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_appointments`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `business_customer_id` | `uuid` | `NOT NULL` | — | Composite FK → `business_customers(business_id, id)` |
| `start_at` | `timestamptz` | `NOT NULL` | — | Overall appointment start instant (UTC) |
| `end_at` | `timestamptz` | `NOT NULL` | — | Overall appointment end instant (UTC; `> start_at`) |
| `status` | `varchar(20)` | `NOT NULL` | `'pending'` | `AppointmentStatus` (`pending`, `confirmed`, `completed`, `cancelled`, `no_show`, `D4`/`Q9`) |
| `booking_source` | `varchar(30)` | `NOT NULL` | — | Server-determined booking origin: `public_booking` or `internal_staff` (`Q17`; never trusted from client) |
| `currency` | `char(3)` | `NOT NULL` | — | ISO 4217 snapshot from `businesses.currency` (`D6`) |
| `total_amount` | `numeric(12,2)` | `NOT NULL` | — | Server-calculated booking-time total snapshot (`Q6`; sum of line snapshots) |
| `customer_notes` | `text` | `NULL` | — | Optional customer booking note |
| `cancellation_reason` | `text` | `NULL` | — | Optional cancellation reason (`M2-F09`) |
| `cancelled_at` | `timestamptz` | `NULL` | — | Cancellation timestamp (UTC, `M2-F09`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_appointments (id)`
- **Foreign Keys:**
  - `fk_appointments_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_appointments_business_customer`: `(business_id, business_customer_id)` → `business_customers(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_appointments_business_id_id (business_id, id)` *(composite FK target)*
- **CHECK Constraints:**
  - `ck_appointments_time_order`: `end_at > start_at` (`logical-erd.md` §4 rule 7)
  - `ck_appointments_status`: `status IN ('pending', 'confirmed', 'completed', 'cancelled', 'no_show')` (`D4`, `Q2`, `Q9`)
  - `ck_appointments_booking_source`: `booking_source IN ('public_booking', 'internal_staff')` (`Q17`)
  - `ck_appointments_currency_format`: `currency ~ '^[A-Z]{3}$'` (`D6`)
  - `ck_appointments_total_non_negative`: `total_amount >= 0` (`Q6`)
  - `ck_appointments_cancelled_at`: `(status = 'cancelled' AND cancelled_at IS NOT NULL) OR (status <> 'cancelled' AND cancelled_at IS NULL)` *(approved recommendation #11: safe DB CHECK because `cancelled` is terminal in MVP per `M2-F09` AC #1; `cancellation_reason` remains optional)*
- **Indexes:**
  - `ix_appointments_business_start (business_id, start_at, id)` (`M2-F05` date-range list + deterministic secondary sort)
  - `ix_appointments_business_status_start (business_id, status, start_at)` (`M2-F05`, `M5-F01` dashboard overview)
  - `ix_appointments_business_customer (business_id, business_customer_id, start_at)` (`M3-F08` customer history)
- **Notes (`Q6`, `Q12`):** `booking_reference` and `internal_notes` are intentionally omitted because no approved source mandates them (§16).

#### 19. `appointment_services`
Sequential service line items with immutable booking-time snapshots and resolved concrete staff assignments (`D5`, `D6`, `Q4`, `Q6`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_appointment_services`) |
| `business_id` | `uuid` | `NOT NULL` | — | Tenant scope for composite FKs |
| `appointment_id` | `uuid` | `NOT NULL` | — | Composite FK → `appointments(business_id, id)` |
| `service_id` | `uuid` | `NOT NULL` | — | Composite FK → `services(business_id, id)` |
| `staff_member_id` | `uuid` | `NOT NULL` | — | Resolved concrete staff member (`D5`, `Q4`) |
| `sequence_order` | `integer` | `NOT NULL` | — | 1-based sequential order within appointment (`D5`) |
| `service_name_snapshot` | `varchar(200)` | `NOT NULL` | — | Booking-time service name snapshot (`Q6`) |
| `duration_minutes_snapshot` | `integer` | `NOT NULL` | — | Booking-time duration snapshot in minutes (`Q6`) |
| `unit_price_snapshot` | `numeric(12,2)` | `NOT NULL` | — | Booking-time unit price snapshot; inherits `appointments.currency` (`D6`, `Q6`) |
| `start_at` | `timestamptz` | `NOT NULL` | — | Segment start instant (UTC) |
| `end_at` | `timestamptz` | `NOT NULL` | — | Segment end instant (UTC; `> start_at`) |

- **Primary Key:** `pk_appointment_services (id)`
- **Foreign Keys:**
  - `fk_appointment_services_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_appointment_services_appointment`: `(business_id, appointment_id)` → `appointments(business_id, id) ON DELETE RESTRICT`
  - `fk_appointment_services_service`: `(business_id, service_id)` → `services(business_id, id) ON DELETE RESTRICT`
  - `fk_appointment_services_staff_member`: `(business_id, staff_member_id)` → `staff_members(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_appointment_services_appointment_sequence (appointment_id, sequence_order)`
- **CHECK Constraints:**
  - `ck_appointment_services_time_order`: `end_at > start_at`
  - `ck_appointment_services_sequence_positive`: `sequence_order > 0`
  - `ck_appointment_services_duration_positive`: `duration_minutes_snapshot > 0`
  - `ck_appointment_services_price_non_negative`: `unit_price_snapshot >= 0`
- **Indexes:**
  - `ix_appointment_services_business_appointment (business_id, appointment_id, sequence_order)`
  - `ix_appointment_services_staff_window (business_id, staff_member_id, start_at, end_at)` (critical for `M2-F02`/`D5` staff conflict queries)
  - `ix_appointment_services_business_service (business_id, service_id)` (supports `M5-F03` service analytics)

---

### 5.5 Module 4 — Notifications & Payments (3 Custom Tables)

#### 20. `payments`
Individual payment transactions associated with an appointment (`M4-F04`, `M4-F05`, `D4`, `D6`, `D9`, `Q7`, `Q15`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_payments`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `appointment_id` | `uuid` | `NOT NULL` | — | Composite FK → `appointments(business_id, id)` |
| `amount` | `numeric(12,2)` | `NOT NULL` | — | Transaction amount (`> 0`, `D6`, `M4-F04`) |
| `currency` | `char(3)` | `NOT NULL` | — | ISO 4217 snapshot matching `appointments.currency` (`D6`) |
| `payment_type` | `varchar(20)` | `NOT NULL` | — | `full`, `deposit`, or `balance` (`M4-F05`) |
| `payment_status` | `varchar(20)` | `NOT NULL` | — | `PaymentTransactionStatus` (`pending`, `succeeded`, `failed`, `cancelled`, `D4`/`Q9`) |
| `payment_method` | `varchar(30)` | `NOT NULL` | — | Required manual payment method (`cash`, `card_terminal`, `bank_transfer`, `Q7`) |
| `notes` | `text` | `NULL` | — | Optional manual recording note (`Q7`) |
| `payment_provider` | `varchar(64)` | `NULL` | — | Optional external provider name (Post-MVP online gateways) |
| `provider_reference` | `varchar(255)` | `NULL` | — | Optional receipt/external transaction reference (`Q7`) |
| `paid_at` | `timestamptz` | `NULL` | — | Settlement instant (UTC) when `payment_status = 'succeeded'` |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_payments (id)`
- **Foreign Keys:**
  - `fk_payments_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_payments_appointment`: `(business_id, appointment_id)` → `appointments(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_payments_business_id_id (business_id, id)` *(composite FK target for `refunds`)*
- **CHECK Constraints:**
  - `ck_payments_amount_positive`: `amount > 0`
  - `ck_payments_currency_format`: `currency ~ '^[A-Z]{3}$'`
  - `ck_payments_type`: `payment_type IN ('full', 'deposit', 'balance')`
  - `ck_payments_status`: `payment_status IN ('pending', 'succeeded', 'failed', 'cancelled')`
  - `ck_payments_method`: `payment_method IN ('cash', 'card_terminal', 'bank_transfer')` *(supported by `M4-F04`)*
  - *Status/timestamp rule (`paid_at`):* Enforced through Application payment-state transition logic (approved). Do not add a database `CHECK` constraint on `paid_at` that could block valid lifecycle transitions.
- **Indexes:**
  - `ix_payments_business_appointment (business_id, appointment_id, payment_status)` (fast aggregate summary & `Q15` reservation sums)
  - `ix_payments_business_created (business_id, created_at, id)` (`M4-F04` paginated payment list)
  - `ix_payments_business_paid_at (business_id, paid_at) WHERE payment_status = 'succeeded'` *(approved recommendation #9: partial index supporting `M5-F01` Dashboard Overview and `M5-F02` Revenue Analytics date-range settled-payment aggregations)*

#### 21. `refunds`
Dedicated refund ledger supporting multiple partial refunds per captured payment (`M4-F06`, `D9`, `Q11`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_refunds`) |
| `business_id` | `uuid` | `NOT NULL` | — | Tenant scope for composite FK (`D9` implementation note) |
| `payment_id` | `uuid` | `NOT NULL` | — | Composite FK → `payments(business_id, id)` |
| `amount` | `numeric(12,2)` | `NOT NULL` | — | Refund amount (`> 0`, `D9`; inherits `payments.currency`) |
| `reason` | `text` | `NULL` | — | Optional refund reason (`Q11`) |
| `status` | `varchar(20)` | `NOT NULL` | — | `RefundStatus` (`pending`, `succeeded`, `failed`, `D9`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_refunds (id)`
- **Foreign Keys:**
  - `fk_refunds_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_refunds_payment`: `(business_id, payment_id)` → `payments(business_id, id) ON DELETE RESTRICT`
- **Unique Constraints:** None.
- **CHECK Constraints:**
  - `ck_refunds_amount_positive`: `amount > 0` (`D9`)
  - `ck_refunds_status`: `status IN ('pending', 'succeeded', 'failed')` (`D9`)
- **Indexes:**
  - `ix_refunds_business_payment_status (business_id, payment_id, status)` (critical for `D9` over-refund checks & aggregate summary)
  - `ix_refunds_business_succeeded_created (business_id, created_at) WHERE status = 'succeeded'` *(approved recommendation #9: partial index supporting `M5-F02` Revenue Analytics date-range succeeded-refund deductions)*

#### 22. `notifications`
Tracks transactional and scheduled reminder email notifications (`M4-F01`–`M4-F03`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_notifications`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `appointment_id` | `uuid` | `NULL` | — | Optional composite FK → `appointments(business_id, id)` |
| `user_id` | `uuid` | `NULL` | — | Optional FK → `asp_net_users(id)` |
| `business_customer_id` | `uuid` | `NULL` | — | Optional composite FK → `business_customers(business_id, id)` |
| `channel` | `varchar(20)` | `NOT NULL` | `'email'` | Delivery channel (`email` in MVP, `M4-F01`) |
| `notification_type` | `varchar(50)` | `NOT NULL` | — | `appointment_confirmation`, `appointment_rescheduled`, `appointment_cancelled`, `appointment_reminder`, `member_invitation` (`Q20`) |
| `status` | `varchar(20)` | `NOT NULL` | — | `pending`, `scheduled`, `sent`, `failed`, `cancelled` (`Q19`; manual resend resets existing `failed` row to `pending`) |
| `recipient` | `varchar(256)` | `NOT NULL` | — | Target email address |
| `scheduled_at` | `timestamptz` | `NULL` | — | Due dispatch instant (UTC) for scheduled reminders (`M4-F02`) |
| `sent_at` | `timestamptz` | `NULL` | — | Delivery completion instant (UTC) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |

- **Primary Key:** `pk_notifications (id)`
- **Foreign Keys:**
  - `fk_notifications_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_notifications_appointment`: `(business_id, appointment_id)` → `appointments(business_id, id) ON DELETE RESTRICT` *(nullable composite FK; PostgreSQL `MATCH SIMPLE`)*
  - `fk_notifications_user_id`: `(user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
  - `fk_notifications_business_customer`: `(business_id, business_customer_id)` → `business_customers(business_id, id) ON DELETE RESTRICT` *(nullable composite FK; PostgreSQL `MATCH SIMPLE`)*
- **Unique Constraints:** None.
- **CHECK Constraints:**
  - `ck_notifications_channel`: `channel IN ('email')` *(supported by `M4-F01` AC #1 `Channel=Email`; expand when SMS/WhatsApp added Post-MVP)*
  - `ck_notifications_status`: `status IN ('pending', 'scheduled', 'sent', 'failed', 'cancelled')` (`Q19`)
  - `ck_notifications_type`: `notification_type IN ('appointment_confirmation', 'appointment_rescheduled', 'appointment_cancelled', 'appointment_reminder', 'member_invitation')` (`Q20`)
- **Indexes:**
  - `ix_notifications_status_scheduled_at (status, scheduled_at) WHERE status = 'scheduled'` (fast background reminder polling for `M4-F02`)
  - `ix_notifications_business_created (business_id, created_at, id)` (`M4-F03` log pagination)
  - `ix_notifications_business_appointment (business_id, appointment_id) WHERE appointment_id IS NOT NULL`

---

### 5.6 Module 5 — Business Settings, Hours & Administration (4 Custom Tables)

#### 23. `business_operating_hours`
Recurring weekly opening periods in business-local clock time (`D3`, `M5-F05`, `Q10`). Zero rows for a weekday represents a closed day.

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_operating_hours`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `day_of_week` | `integer` | `NOT NULL` | — | `0` = Sunday … `6` = Saturday |
| `start_time` | `time` | `NOT NULL` | — | Period open time in `businesses.time_zone` (`TimeOnly`) |
| `end_time` | `time` | `NOT NULL` | — | Period close time in `businesses.time_zone` (`TimeOnly`, `> start_time`) |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_business_operating_hours (id)`
- **Foreign Keys:** `fk_business_operating_hours_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
- **Unique Constraints:** None (multiple non-overlapping split-shift ranges per `(business_id, day_of_week)` permitted per `D3`; non-overlap enforced transactionally under `businesses` row lock per `Q10`, because a normal B-tree index cannot enforce interval non-overlap).
- **CHECK Constraints:**
  - `ck_business_operating_hours_day_of_week`: `day_of_week BETWEEN 0 AND 6`
  - `ck_business_operating_hours_time_order`: `start_time < end_time` (`D3`; overnight periods Post-MVP)
- **Indexes:** `ix_business_operating_hours_business_day (business_id, day_of_week, start_time)`

#### 24. `business_holidays`
Full-day business closure dates (`D3`, `M5-F05`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_holidays`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `date` | `date` | `NOT NULL` | — | Full-day holiday calendar date (`DateOnly`) |
| `name` | `varchar(200)` | `NULL` | — | Optional holiday label/description |
| `created_at` | `timestamptz` | `NOT NULL` | `now()` | Creation instant (UTC) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_business_holidays (id)`
- **Foreign Keys:** `fk_business_holidays_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_business_holidays_business_id_date (business_id, date)` *(approved recommendation #3: enforces `D3` duplicate holiday prevention)*
- **CHECK Constraints:** None.
- **Indexes:** Covered by `uq_business_holidays_business_id_date`.

#### 25. `business_settings`
Key-value operational booking and notification policy settings per business (`M5-F04`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_settings`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `setting_key` | `varchar(100)` | `NOT NULL` | — | Whitelisted operational setting key (`M5-F04`) |
| `setting_value` | `jsonb` | `NOT NULL` | — | Typed JSONB setting value (`database-design-decisions.md` §3.7) |
| `updated_at` | `timestamptz` | `NOT NULL` | `now()` | Last update instant (UTC) |

- **Primary Key:** `pk_business_settings (id)`
- **Foreign Keys:** `fk_business_settings_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
- **Unique Constraints:** `uq_business_settings_business_id_setting_key (business_id, setting_key)` (`M5-F04` AC #1)
- **CHECK Constraints:** `ck_business_settings_key_non_empty`: `btrim(setting_key) <> ''`
- **Indexes:** Covered by `uq_business_settings_business_id_setting_key`.

#### 26. `business_audit_logs`
Append-only operational and security audit trail (`M5-F06`, `D8`).

| Column | PostgreSQL Type | Nullability | Default | Notes / Purpose |
|---|---|---|---|---|
| `id` | `uuid` | `NOT NULL` | — | Primary key (`pk_business_audit_logs`) |
| `business_id` | `uuid` | `NOT NULL` | — | FK → `businesses(id)` |
| `actor_user_id` | `uuid` | `NULL` | — | Optional FK → `asp_net_users(id)` (`NULL` for system/public events) |
| `action` | `varchar(100)` | `NOT NULL` | — | Audited action identifier |
| `entity_type` | `varchar(100)` | `NOT NULL` | — | Target entity type name |
| `entity_id` | `uuid` | `NULL` | — | Optional target entity UUID |
| `metadata` | `jsonb` | `NULL` | — | Structured event metadata (never store passwords, tokens, or payment secrets) |
| `occurred_at` | `timestamptz` | `NOT NULL` | `now()` | Event timestamp (UTC) |

- **Primary Key:** `pk_business_audit_logs (id)`
- **Foreign Keys:**
  - `fk_business_audit_logs_business_id`: `(business_id)` → `businesses(id) ON DELETE RESTRICT`
  - `fk_business_audit_logs_actor_user_id`: `(actor_user_id)` → `asp_net_users(id) ON DELETE RESTRICT`
- **Unique Constraints:** None.
- **CHECK Constraints:** None.
- **Indexes:**
  - `ix_business_audit_logs_business_occurred (business_id, occurred_at DESC, id)` (`M5-F06` paginated viewer)
  - `ix_business_audit_logs_business_entity (business_id, entity_type, entity_id, occurred_at DESC)`

---

## 6. Entity Relationships and Cardinalities

The physical foreign-key graph is strictly acyclic (DAG), preventing circular dependencies:

- **Global Identity (`asp_net_users` / `asp_net_roles`):**
  - `asp_net_users (1) ── (0..N) refresh_tokens` (and optional self-link `replaced_by_token_id`)
  - `asp_net_users (1) ── (0..N) business_memberships` (`UNIQUE (business_id, user_id)`)
  - `asp_net_users (1) ── (0..N) staff_members` (optional `user_id`; at most one per business)
  - `asp_net_users (1) ── (0..N) business_customers` (optional `user_id`; at most one per business)
  - `asp_net_users (1) ── (0..N) business_invitations` (`invited_by_user_id`), `notifications`, `business_audit_logs`
  - Standard Identity 7-table relationships: `asp_net_users` ↔ `asp_net_user_roles` ↔ `asp_net_roles`, plus `asp_net_user_claims`, `asp_net_user_logins`, `asp_net_user_tokens`, `asp_net_role_claims`.
- **Workspace & Configuration (`businesses`):**
  - `businesses (1) ── (1..N) business_memberships` (minimum one active `owner` enforced in application logic)
  - `businesses (1) ── (0..N) business_invitations`
  - `businesses (1) ── (0..N) business_operating_hours`, `business_holidays`, `business_settings`, `business_audit_logs`
- **Catalog, Staff & Customers:**
  - `businesses (1) ── (0..N) services`, `staff_members`, `business_customers`
  - `staff_members (1) ── (0..N) staff_services ── (1) services` (scoped by `business_id`)
  - `staff_members (1) ── (0..N) staff_schedules`, `staff_availability_exceptions`
  - `staff_members (0..1) ── (0..N) business_invitations` (optional same-business link)
- **Booking & Financial:**
  - `businesses (1) ── (0..N) appointments`; `business_customers (1) ── (0..N) appointments`
  - `appointments (1) ── (1..N) appointment_services` (minimum 1 line enforced in application logic)
  - `services (1) ── (0..N) appointment_services`; `staff_members (1) ── (0..N) appointment_services` (`NOT NULL` per `Q4`)
  - `appointments (1) ── (0..N) payments`; `payments (1) ── (0..N) refunds`
  - `businesses (1) ── (0..N) notifications` (optionally linked to `appointments`, `business_customers`, `asp_net_users`)

---

## 7. Tenant-Isolation Strategy and Composite Tenant Foreign Keys

1. **Application-layer scoping (`D2`, `D8`):** Every business-scoped query filters explicitly by the route-authorized `business_id`. Missing active membership or insufficient role returns `403 Forbidden`; missing or cross-business child IDs return `404 Not Found`.
2. **Database-layer composite tenant foreign keys (approved recommendation #7):**
   - Parent tables (`services`, `staff_members`, `business_customers`, `appointments`, `payments`) carry `UNIQUE (business_id, id)`.
   - Child tables carry `business_id NOT NULL` and reference `(business_id, <parent_id>)` → `<parent_table>(business_id, id)`.
   - This makes cross-tenant references structurally impossible in PostgreSQL (e.g., an appointment in Business A cannot reference a customer, service, or staff member from Business B, and a refund in Business A cannot reference a payment from Business B).
3. **Nullable composite FK behavior in PostgreSQL and EF Core 10:**
   - Three relationships use a nullable child column alongside a required `business_id`: `business_invitations(business_id, staff_member_id)`, `notifications(business_id, appointment_id)`, and `notifications(business_id, business_customer_id)`.
   - PostgreSQL defaults to `MATCH SIMPLE`: when the nullable child column is `NULL`, the FK check is skipped; when non-null, PostgreSQL verifies that `(business_id, <child_id>)` exists in the parent table.
   - **Critical EF Core / PostgreSQL rule:** Always configure `ON DELETE RESTRICT` (never `ON DELETE SET NULL`) on composite tenant FKs, because `SET NULL` on a composite FK would attempt to set `business_id = NULL` and fail `NOT NULL` constraints. In EF Core 10, map these relationships explicitly with `.HasPrincipalKey(p => new { p.BusinessId, p.Id }).HasForeignKey(c => new { c.BusinessId, c.StaffMemberId }).IsRequired(false).OnDelete(DeleteBehavior.Restrict)`.
   - **EF Core 10 Alternate Key immutability:** Calling `.HasPrincipalKey(p => new { p.BusinessId, p.Id })` creates an EF Core Alternate Key (AK). EF Core treats alternate-key properties as immutable after insert (`PropertySaveBehavior.Throw` if modified on a tracked entity). Because tenant ownership (`BusinessId`) must never change across businesses, this behavior reinforces multi-tenant safety at the ORM layer, but developers must avoid mutating `BusinessId` on tracked entities.

---

## 8. Money and Currency Handling (`D6`, `Q6`)

- **Exact numeric storage:** All monetary amounts use PostgreSQL `numeric(12,2)` mapped to C# `decimal`. Floating-point types (`real`, `double precision`, `float`, `double`) are strictly prohibited.
- **Currency-aware schema with LKR-only MVP app config:** `businesses.currency`, `appointments.currency`, and `payments.currency` use `char(3)` constrained only to ISO 4217 uppercase 3-letter format (`^[A-Z]{3}$`). Application validation restricts enabled MVP currencies to `LKR` only so additional currencies can be enabled later without schema migrations.
- **Historical snapshots:** `appointments.currency`, `appointments.total_amount`, `appointment_services.unit_price_snapshot` (inheriting `appointments.currency`), and `payments.currency` capture booking/payment-time values so later catalog edits or business currency changes never alter financial history.
- **No silent currency conversion:** Application logic rejects any payment whose currency does not match `appointments.currency`.

---

## 9. UTC Timestamps and Business-Local Dates/Times (`D3`)

- **UTC instants (`timestamptz`):** All absolute moments (`start_at`, `end_at`, `created_at`, `updated_at`, `expires_at`, `revoked_at`, `joined_at`, `paid_at`, `scheduled_at`, `sent_at`, `cancelled_at`, `occurred_at`) are stored in PostgreSQL `timestamptz` and handled in UTC (`DateTimeOffset` / UTC `DateTime`). Never use local server clock time as the source of truth.
- **Business-local schedule rules (`time` / `date`):** `business_operating_hours.start_time`/`end_time`, `staff_schedules.start_time`/`end_time`, `staff_schedules.effective_from`/`effective_to`, and `business_holidays.date` store wall-clock `time` (`TimeOnly`) and calendar `date` (`DateOnly`) values interpreted strictly in `businesses.time_zone` (IANA identifier) during availability and booking calculations, preserving correctness across DST transitions.

---

## 10. Enum Mapping: C# Enum → Database Value (`Q2`, `Q9`) → API JSON Value (`D4`, `D9`)

Database columns store lowercase `snake_case` strings guarded by `CHECK` constraints (`Q2`, `Q9`); ASP.NET Core JSON serialization emits `camelCase` strings via `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` (`D4`, `D9`).

| Domain / Table.Column | Governance | C# Enum Member (Illustrative) | PostgreSQL Value (`snake_case`) | API JSON Wire Value (`camelCase`) |
|---|---|---|---|---|
| `business_memberships.role` / `business_invitations.role` | Finalized (`D2`) | `Owner`, `Admin`, `Staff` | `owner`, `admin`, `staff` | `owner`, `admin`, `staff` |
| `business_memberships.status` | Approved (`D2`, `Q3`, `Q14`) | `Active`, `Suspended`, `Revoked` | `active`, `suspended`, `revoked` | `active`, `suspended`, `revoked` |
| `business_invitations.status` | Approved (`M1-F08`, `Q14`) | `Pending`, `Accepted`, `Revoked`, `Expired` | `pending`, `accepted`, `revoked`, `expired` | `pending`, `accepted`, `revoked`, `expired` |
| `appointments.status` | Finalized (`D4`) | `Pending`, `Confirmed`, `Completed`, `Cancelled`, `NoShow` | `pending`, `confirmed`, `completed`, `cancelled`, `no_show` | `pending`, `confirmed`, `completed`, `cancelled`, `noShow` |
| `appointments.booking_source` | Approved (`Q17`) | `PublicBooking`, `InternalStaff` | `public_booking`, `internal_staff` | `publicBooking`, `internalStaff` |
| `staff_availability_exceptions.exception_type` | Approved (`Q18`) | `Blocked`, `ExtraAvailability` | `blocked`, `extra_availability` | `blocked`, `extraAvailability` |
| `payments.payment_type` | Approved (`M4-F05`) | `Full`, `Deposit`, `Balance` | `full`, `deposit`, `balance` | `full`, `deposit`, `balance` |
| `payments.payment_status` | Finalized (`D4`) | `Pending`, `Succeeded`, `Failed`, `Cancelled` | `pending`, `succeeded`, `failed`, `cancelled` | `pending`, `succeeded`, `failed`, `cancelled` |
| `payments.payment_method` | Approved (`M4-F04`, `Q7`) | `Cash`, `CardTerminal`, `BankTransfer` | `cash`, `card_terminal`, `bank_transfer` | `cash`, `cardTerminal`, `bankTransfer` |
| `refunds.status` | Finalized (`D9`) | `Pending`, `Succeeded`, `Failed` | `pending`, `succeeded`, `failed` | `pending`, `succeeded`, `failed` |
| *Derived* `AppointmentPaymentStatus` *(not stored in DB)* | Finalized (`D4`) + Approved `Q16` | `Unpaid`, `Pending`, `Failed`, `PartiallyPaid`, `Paid`, `PartiallyRefunded`, `Refunded` | *(Derived in Application layer)* | `unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded` |
| `notifications.channel` | Approved (`M4-F01` AC #1) | `Email` | `email` | `email` |
| `notifications.status` | Approved (`Q19`) | `Pending`, `Scheduled`, `Sent`, `Failed`, `Cancelled` | `pending`, `scheduled`, `sent`, `failed`, `cancelled` | `pending`, `scheduled`, `sent`, `failed`, `cancelled` |
| `notifications.notification_type` | Approved (`Q20`) | `AppointmentConfirmation`, `AppointmentRescheduled`, `AppointmentCancelled`, `AppointmentReminder`, `MemberInvitation` | `appointment_confirmation`, `appointment_rescheduled`, `appointment_cancelled`, `appointment_reminder`, `member_invitation` | `appointmentConfirmation`, `appointmentRescheduled`, `appointmentCancelled`, `appointmentReminder`, `memberInvitation` |

*Note: Exact C# enum type names remain an implementation detail outside database schema approval; EF Core `ValueConverter` maps each C# enum to its lowercase `snake_case` database string.*

---

## 11. Payment, Refund, and Aggregate Payment-Status Rules (`D4`, `D9`, `Q15`, `Q16`)

### 11.1 Payment Reservation & Overpayment Prevention (`Q15`)

For a given `(business_id, appointment_id)`:

- `gross_succeeded = SUM(payments.amount WHERE payment_status = 'succeeded')`
- `refunded_succeeded = SUM(refunds.amount WHERE refunds.status = 'succeeded')` *(joined via `payments.appointment_id`)*
- `net_settled = gross_succeeded - refunded_succeeded`
- `pending_reserved = SUM(payments.amount WHERE payment_status = 'pending')`

Rules:
1. **New payment creation:** Acquire `SELECT ... FOR UPDATE` on `appointments` (`id = appointment_id`), compute `net_settled` and `pending_reserved`, and enforce:
   $$\text{net\_settled} + \text{pending\_reserved} + \text{new\_payment\_amount} \le \text{appointments.total\_amount}$$
   Reject with `400`/`409` if exceeded.
2. **Pending refunds** do **not** reduce `net_settled` (they cannot free payable capacity until `refunds.status = 'succeeded'`).
3. **Failed and cancelled payments** (`payment_status IN ('failed', 'cancelled')`) contribute `0` to both `net_settled` and `pending_reserved`, immediately releasing any prior pending reservation.
4. **Transition `pending → succeeded`:** Begin a transaction, lock `appointments` first (`SELECT ... FOR UPDATE`), then lock the target `payments` row (`SELECT ... FOR UPDATE`). Exclude the transitioning payment from `pending_reserved`, include all other `pending` payments, and revalidate:
   $$\text{net\_settled} + \text{other\_pending\_reserved} + \text{transitioning\_payment\_amount} \le \text{appointments.total\_amount}$$
   before updating `payment_status = 'succeeded'` and `paid_at`.

### 11.2 Over-Refund Prevention (`D9`)

For a target `payments` row (`payment_status = 'succeeded'`):
1. Lock the parent `payments` row (`SELECT ... FOR UPDATE`).
2. Verify `payments.payment_status = 'succeeded'` and `requested_refund_amount > 0`.
3. Enforce:
   $$\text{SUM}(\text{refunds.amount WHERE status} = \text{'succeeded'}) + \text{SUM}(\text{refunds.amount WHERE status} = \text{'pending'}) + \text{requested\_refund\_amount} \le \text{payments.amount}$$
4. `failed` refunds do not reserve refundable balance and do not reduce `net_settled`.

### 11.3 Deterministic Aggregate Payment Status Precedence (`D4`, `Q16`)

Computed server-side from `appointments.total_amount`, `payments`, and `refunds` (never stored as a mutable client field). Let:
- `has_succeeded_refunds = (refunded_succeeded > 0)`
- `has_pending_payment = EXISTS(payments WHERE payment_status = 'pending')`
- `has_failed_payment = EXISTS(payments WHERE payment_status = 'failed')`

| Priority | Aggregate Status (`API JSON`) | Condition |
|---|---|---|
| 1 | **`paid`** | `(total_amount > 0 AND net_settled = total_amount AND NOT has_succeeded_refunds)` **OR** `(total_amount = 0 AND NOT has_pending_payment AND NOT has_failed_payment)` *(zero-value edge case approved as `paid` under `Q16`)* |
| 2 | **`partiallyRefunded`** | `has_succeeded_refunds AND net_settled > 0` |
| 3 | **`pending`** | `net_settled = 0 AND has_pending_payment` *(explicitly handles the `Q16` edge case where all prior captured funds were refunded and a new payment is now `pending` → returns `pending`, not `refunded`)* |
| 4 | **`refunded`** | `has_succeeded_refunds AND net_settled = 0 AND NOT has_pending_payment` *(all settled funds refunded and no new payment in flight)* |
| 5 | **`partiallyPaid`** | `net_settled > 0 AND net_settled < total_amount AND NOT has_succeeded_refunds` *(if a later attempt fails after a succeeded deposit, status remains `partiallyPaid` per `D4`)* |
| 6 | **`failed`** | `net_settled = 0 AND NOT has_pending_payment AND has_failed_payment` |
| 7 | **`unpaid`** | `net_settled = 0 AND NOT has_pending_payment AND NOT has_failed_payment` *(no attempts, or only `cancelled` attempts)* |

#### Worked Edge Case — Re-Payment After Partial Refund (`Q16` — Approved)

- Original `appointments.total_amount`: **`5,000.00`**
- Successful payment #1: **`5,000.00`** (`net_settled = 5,000.00` → `paid`)
- Successful refund #1: **`2,000.00`** (`net_settled = 3,000.00`, `has_succeeded_refunds = true` → `partiallyRefunded`)
- New successful payment #2 (allowed by `Q15` since `3,000 + 0 + 2,000 <= 5,000`): **`2,000.00`** (`net_settled = 5,000.00`, `has_succeeded_refunds = true`)
- **Approved result under Q16 precedence:** Priority 1 (`paid`) is false because `NOT has_succeeded_refunds` fails; Priority 2 (`partiallyRefunded`) matches (`has_succeeded_refunds = true` and `net_settled > 0`), so the aggregate status remains **`partiallyRefunded`** (conceptual `partially_refunded`) even though `net_settled = 5,000.00` (`remainingBalance = 0`).

---

## 12. Concurrency and Locking Protocol (`D5`, `D9`, `Q10`, `Q15`)

### Authority Boundary

- **Finalized (`D5`, `D9`):** Transactional `SELECT ... FOR UPDATE` on relevant `staff_members` rows in deterministic ascending `id` order + post-lock revalidation + `409 Conflict` across all booking and rescheduling paths (`D5`); transactional `SELECT ... FOR UPDATE` on parent `payments` row for refund creation (`D9`).
- **Approved via delegated Project-Lead authority (`Q10`, `Q15`, §3.1 #8):** Transactional `businesses` row lock for operating-hours overlap validation (`Q10`); `appointments` row lock for payment creation and `appointments` → `payments` lock ordering for `pending → succeeded` transitions (`Q15`); and the extended canonical lock hierarchy (`businesses` → `services` → `staff_members` → `appointments` → `payments`), `FOR SHARE` read-coordination locks, soft-deactivation locks, staff-reassignment locks, refund-transition locks, and bounded reschedule retry below.

### Recommended Canonical Lock Acquisition Order

When an operation acquires locks on multiple resource types within one PostgreSQL transaction, acquire them in this order (and ascending `id` order within each table). Operations only lock the levels they actually need — do not acquire unnecessary higher or lower locks:

1. `businesses`
2. `services`
3. `staff_members`
4. `appointments`
5. `payments`

| Operation | Locks Acquired (In Order) | Unneeded Levels & Post-Lock Validation / Behavior |
|---|---|---|
| **Booking creation (`M2-F03`, `M2-F04`)** | 1. `businesses` (`FOR SHARE`, rec.)<br>2. `services` (`FOR SHARE`, `id ASC`, rec.)<br>3. Candidate `staff_members` (`FOR UPDATE`, `id ASC`, **D5**) | No existing `appointments` or `payments` lock needed. `businesses FOR SHARE` coordinates with operating-hours/holiday updates, business deactivation, and booking-policy `business_settings` reads (`M5-F04`); `services FOR SHARE` coordinates with service deactivation and `staff_services` eligibility. Re-check business active, operating hours, holidays, service active, `staff_services` eligibility, staff schedules/exceptions, and active (`pending`/`confirmed`) `appointment_services` conflicts. Persist concrete `staff_member_id` (`Q4`). Return `409 Conflict` if unavailable. |
| **Appointment rescheduling (`M2-F08`)** | 1. `businesses` (`FOR SHARE`, rec.)<br>2. `services` (`FOR SHARE`, `id ASC`, rec.)<br>3. Union of existing + candidate `staff_members` (`FOR UPDATE`, `id ASC`, **D5**)<br>4. Target `appointments` (`FOR UPDATE`, rec.) | No `payments` lock needed. Read existing assignments before locking; after acquiring locks, verify `appointment_services` staff assignments did not change concurrently (if changed, abort & retry up to a small bounded limit, rec.). Revalidate excluding `appointment_id`; return `409 Conflict` on conflict. |
| **Staff reassignment (`M2-F07`, `PATCH .../appointments/{id}/staff`)** | 1. `services` (`FOR SHARE`, `id ASC`, rec.)<br>2. Union of existing + target `staff_members` (`FOR UPDATE`, `id ASC`, **D5**)<br>3. Target `appointments` (`FOR UPDATE`, rec.) | No `businesses` or `payments` lock needed (unless operating hours are re-evaluated). Validates active `services` and `staff_services` eligibility, revalidates appointment status (`pending`/`confirmed`), target staff active status, schedules/exceptions, and overlapping active `appointment_services` before persisting. Rejects with `409 Conflict` if reassignment would create a double booking. |
| **Business deactivation (`M1-F06`, `D8`)** | 1. `businesses` (`FOR UPDATE`, rec.) | No lower locks needed. `FOR UPDATE` serializes cleanly against `FOR SHARE` in-flight bookings and reschedules before setting `is_active = false`. |
| **Service deactivation (`M3-F01`, `D8`)** | 1. `services` (`FOR UPDATE`, rec.) | No `businesses` or lower locks needed. `FOR UPDATE` serializes against `FOR SHARE` bookings, reschedules, and staff reassignments before setting `is_active = false`. |
| **Staff deactivation (`M3-F03`, `D8`)** | 1. `staff_members` (`FOR UPDATE`, rec.) | No higher or lower locks needed. `FOR UPDATE` serializes against `FOR UPDATE` bookings, reschedules, and staff reassignments before setting `is_active = false`. |
| **Operating-hours / holiday update (`M5-F05`, `Q10`)** | 1. `businesses` (`FOR UPDATE`, **Q10**) | No lower locks needed. Validate `start_time < end_time` and zero overlapping intervals per `(business_id, day_of_week)`; `FOR UPDATE` serializes against `FOR SHARE` bookings/reschedules. |
| **Staff schedule / exception / `staff_services` edit (`M3-F04`–`M3-F06`)** | 1. `services` (`FOR SHARE`, `id ASC`, when editing `staff_services`, rec.)<br>2. Target `staff_members` (`FOR UPDATE`, rec.) | No `businesses`, `appointments`, or `payments` locks needed. Serializes eligibility and schedule writes against concurrent bookings/reassignments targeting the same staff member. |
| **Manual payment creation (`M4-F04`, `M4-F05`, `Q15`)** | 1. `appointments` (`FOR UPDATE`, **Q15**) | No higher or `payments` locks needed. Recompute `net_settled + pending_reserved + new_amount <= total_amount`; insert `payments` row. |
| **Payment `pending → succeeded` transition (`Q15`)** | 1. `appointments` (`FOR UPDATE`, **Q15**)<br>2. Target `payments` (`FOR UPDATE`, **Q15**) | No higher locks needed. Exclude transitioning payment from `pending_reserved`, revalidate `net_settled + other_pending + amount <= total_amount`, then mark `succeeded`. |
| **Refund creation (`M4-F06`, `D9`)** | 1. Target `payments` (`FOR UPDATE`, **D9**) | Single-level lock (no `appointments` lock needed; avoids reverse-order cycle with `appointments → payments`). Verify `payment_status = 'succeeded'` and `succeeded_refunds + pending_refunds + amount <= payments.amount`; insert `refunds` row. |
| **Refund transition (`pending → succeeded` / `pending → failed`, `D9`)** | 1. Target parent `payments` (`FOR UPDATE`, **D9**) | Consistent with refund creation (no `appointments` lock needed). Recompute refundable totals (`succeeded + pending`) under the parent `payments` lock before transitioning; only `succeeded` refunds reduce `net_settled`. |

*Deadlock disclaimer:* Following a single lock hierarchy significantly reduces deadlock probability across the operations listed above, but does **not** guarantee universal deadlock freedom across arbitrary concurrent queries, index updates, or future transactions. Application services should treat PostgreSQL `40P01` (`deadlock_detected`) as a transient error with safe bounded retry where idempotent.

---

## 13. Soft Deactivation and Retention Rules (`D8`, `Q3`, `Q5`)

- **Soft deactivation (`is_active = false`):** `businesses` (`Q5`), `services`, `staff_members`, and `asp_net_users` (global account deactivation). Deactivated catalog/staff records cannot be selected for new bookings, while existing appointments retain their foreign keys and booking-time snapshots.
- **Membership retention (`D2`, `Q3`):** Revoked `business_memberships` rows are retained (`status = 'revoked'`, `revoked_at` set) rather than hard-deleted, losing access immediately via live per-request authorization checks. Reactivating a revoked membership upon re-invitation acceptance (`Q3`, `Q14`) must clear `revoked_at = NULL`.
- **Historical record preservation (`D8`):** Never hard-delete `appointments`, `appointment_services`, `business_customers`, `payments`, `refunds`, or `business_audit_logs`. All corresponding foreign keys use `ON DELETE RESTRICT`.
- **Safe hard deletion:** Permitted strictly for non-historical operational rows where explicitly defined by approved features (e.g., deleting a future `business_holidays` date in `M5-F05`, deleting a `staff_availability_exceptions` override in `M3-F06`, replacing `staff_services` pairs in `M3-F04`, or purging expired `refresh_tokens` — supported cleanly by `ON DELETE SET NULL` on `fk_refresh_tokens_replaced_by_token_id` while preserving `token_family_id` revocation semantics).

---

## 14. Identity Schema and Relationship to Business Memberships (`D1`, `D2`, `Q8`, `Q13`)

- **Global vs. tenant boundary:** `asp_net_users` holds global authentication identities. A single user may hold memberships in zero, one, or many businesses via `business_memberships`.
- **Strict role separation (`Q13`):**
  - `asp_net_roles` / `asp_net_user_roles` are reserved strictly for **global platform-level roles** (e.g., future Post-MVP `PlatformAdmin` in `M1-F10`).
  - Business-scoped roles (`owner`, `admin`, `staff`) live **exclusively** in `business_memberships.role` and must never be stored in `asp_net_roles`.
- **Optional staff/customer links:** `staff_members.user_id` and `business_customers.user_id` are nullable FKs to `asp_net_users(id)`, allowing login-free staff and walk-in/guest customers while supporting optional linking to a global account.
- **Passkeys excluded in MVP (`Version2` — approved recommendation #1):** Configuring `IdentitySchemaVersions.Version2` (applied consistently at design time and runtime) retains the 7-table schema, excludes .NET 10's `Version3` passkey table, and defaults login/token key lengths to `128` via `IdentityUserContext.OnModelCreatingVersion2` (explicitly setting `MaxLengthForKeys = 128` is optional, not mandatory).

---

## 15. Post-MVP / Deferred Table Inventory (Excluded from MVP Migrations)

The following entities appear in `logical-erd.md` or `module-feature-inventory.md` as **Post-MVP** and must **not** be included in `001_PlatformBaseline`:

| Deferred Entity / Table | Module & Feature | Reason Deferred |
|---|---|---|
| `business_resources` | `M3` (`M3-F09`) | Reservable rooms/chairs/equipment deferred Post-MVP. |
| `appointment_resources` | `M2` (`M2-F10`) | Resource-aware booking reservations deferred Post-MVP. |
| `external_integrations` | `M4` (`M4-F09`) | Online payment gateway / calendar provider credentials deferred Post-MVP. |
| `webhook_events` | `M4` (`M4-F08`) | Inbound provider webhook verification & idempotency deferred Post-MVP. |
| `service_categories` *(or `services.category`)* | `M3` (`M3-F02`) | Service categorization deferred Post-MVP. |
| Password-reset token storage | `M1` (`M1-F09`) | Password recovery flow deferred Post-MVP. |
| Platform-admin oversight structures | `M1` (`M1-F10`) | Platform admin UI/policies deferred Post-MVP (supported later by `asp_net_roles`). |
| Notification templates & retry tables | `M4` (`logical-erd.md` §7) | Beyond MVP `notifications` log. |
| Recurring appointments / reschedule history / `btree_gist` booking exclusions | `M2` (`D5`, `logical-erd.md` §7) | Deferred Post-MVP. |

---

## 16. Resolved Enum Rules, Follow-Up Documentation Notes, and Validation Boundary

### 16.1 Resolved MVP Enum Rules (`Q17`–`Q20` — Zero Remaining Schema Blockers)

All four previously unresolved enum fields are now finalized via delegated Project Lead authority (`2026-12-02`) with matching PostgreSQL `CHECK` constraints and `camelCase` API mappings (§5, §10):

1. **`appointments.booking_source` (`Q17`):** `public_booking` (public self-service endpoint) and `internal_staff` (authenticated business-side booking, including walk-in and phone). No separate `walk_in`, `phone`, or `web` values. Must be determined server-side, never trusted from client input.
2. **`staff_availability_exceptions.exception_type` (`Q18`):** `blocked` (unavailable interval) and `extra_availability` (additional staff availability outside recurring `staff_schedules`). `extra_availability` remains strictly constrained by `business_operating_hours` and `business_holidays` — it must not extend business opening hours or override holidays.
3. **`notifications.status` (`Q19`):** `pending`, `scheduled`, `sent`, `failed`, `cancelled`. Transitions: `pending` → `sent` \| `failed`; `scheduled` → `sent` \| `failed` \| `cancelled`. Only `failed` is eligible for manual resend (`M4-F03`), which retains the existing `notifications` row, resets `failed` → `pending`, and preserves relevant error/audit information where supported without introducing a separate notification-attempt table. `cancelled` is terminal and cannot be resent.
4. **`notifications.notification_type` (`Q20`):** `appointment_confirmation`, `appointment_rescheduled`, `appointment_cancelled`, `appointment_reminder`, `member_invitation`. Password-reset (`M1-F09`) and other Post-MVP workflows remain excluded from MVP.

### 16.2 Required Follow-Up Documentation Correction (Outside This Task)

- **`module-feature-inventory.md` (`M5-F03` AC #2):** `M5-F03` currently references an `"Unassigned"` grouping bucket for `StaffMemberId == null`. Under approved `D5` and `Q4`, `appointment_services.staff_member_id` is `NOT NULL` (concrete staff assignment is mandatory). `module-feature-inventory.md` requires a subsequent documentation correction to align `M5-F03` with `Q4` (not modified during this task).

### 16.3 Provenance of Approved Supporting Columns

- `business_invitations.invited_by_user_id`: Audit column identifying the acting `Owner`/`Admin` who issued the invitation (`M1-F08`).
- `business_memberships.revoked_at`: Audit column recording exact UTC revocation time (`D2`); must be cleared to `NULL` when a revoked membership is reactivated (`Q3`, `Q14`).
- `appointments.cancellation_reason` & `appointments.cancelled_at`: Derived from `M2-F09` ("Cancels an active appointment with an optional reason").
- `appointment_services.sequence_order`: Derived from `D5` ("Multiple services scheduled sequentially in request order") to preserve deterministic line ordering independent of UUID sort order.

### 16.4 Database vs. Application Validation Boundary

- **Database-enforced:** Primary keys, composite tenant foreign keys (§3.1 #7), `NOT NULL`, `UNIQUE` / partial unique indexes (`slug`, `normalized_email`, `(business_id, date)`, pending invitation email, customer `user_id`, global Identity `normalized_email`), `CHECK` constraints (`> 0`, `>= 0`, `start_time < end_time`, `end_at > start_at`, all approved MVP enum string sets including `Q17`–`Q20`, slug/currency regex, terminal status-timestamp checks on `appointments.cancelled_at` and `business_invitations.accepted_at`, and non-blank/trimmed email-pairing invariants).
- **Application-enforced:** Server-side `booking_source` assignment (`Q17`), `extra_availability` bounded by `business_operating_hours` and `business_holidays` (`Q18`), `notifications.status` lifecycle transitions and manual resend `failed → pending` (`Q19`), canonical `.Trim().ToLowerInvariant()` email normalization across write/lookup paths, `payments.paid_at` transition consistency (no DB `CHECK`), clearing `business_memberships.revoked_at` on reactivation, reserved system slug names (`D10`), LKR-only MVP currency (`D6`), last-active-owner safeguard (`D2`), minimum 1 `appointment_services` row per appointment (`logical-erd.md` §4), `staff_services` eligibility & non-overlapping `business_operating_hours`/`staff_schedules` (`Q10`), `Q15` payment reservation & `D9` over-refund totals, and `M5-F04` whitelisted `setting_key` schemas.

---

## 17. Delegated Physical Schema Approval Record

| Field | Record |
|---|---|
| **Approval Status** | **Approved through delegated Project Lead authority** |
| **Approver** | Project Lead |
| **Approval Date** | `2026-12-02` |
| **Delegation Basis** | All five Olgax Book team members (Mohamed H — M1, Aakil MPM — M2, Gonamadawaththa PM — M3, Munasingha LALK — M4, Dissanayaka DMDS — M5) delegated decision-making authority to the Project Lead to approve architecture and database-design decisions. |
| **Approved Scope** | `Q1`–`Q20` database-design baseline (§3, including final MVP enum decisions `Q17`–`Q20`) and the eleven implementation-level technical recommendations explicitly listed in §3.1. |
| **Individual Member Signatures** | Not separately collected (no individual signatures are claimed or fabricated). |
| **Remaining Pre-Migration Blockers** | **None.** All physical-schema decisions and enum constraints are finalized for `001_PlatformBaseline`. |

---

## 18. Migration Ownership and Order Recommendations (Recommendations Only — No Migrations Created)

1. **Single baseline migration owner:** With `Q1`–`Q20` and §3.1 approved and zero remaining physical-schema blockers, designate **one developer** (recommended: Module 1 owner Mohamed H, reviewed by all four other module owners) to generate the single initial baseline migration `001_PlatformBaseline` on a dedicated feature branch targeting `develop`, preventing conflicting parallel initial migrations.
2. **Recommended DDL creation order inside `001_PlatformBaseline` (strict FK DAG order):**
   1. ASP.NET Core Identity tables (`asp_net_users`, `asp_net_roles`, `asp_net_user_roles`, `asp_net_user_claims`, `asp_net_user_logins`, `asp_net_user_tokens`, `asp_net_role_claims`)
   2. `businesses`
   3. `refresh_tokens`, `business_memberships`, `services`, `staff_members`, `business_customers`, `business_operating_hours`, `business_holidays`, `business_settings`, `business_audit_logs`
   4. `business_invitations`, `staff_services`, `staff_schedules`, `staff_availability_exceptions`, `appointments`
   5. `appointment_services`, `payments`, `notifications`
   6. `refunds`
3. **Post-baseline schema changes:** Any subsequent column, index, or constraint change requires a PR reviewed by affected module owners and an update to this specification and `logical-erd.md`.


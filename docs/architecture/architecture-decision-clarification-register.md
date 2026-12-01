# Olgax Book — Architecture Decision Clarification Register

**Project:** Olgax Book  
**Team:** Dark Devs — Group IT 14  
**Document status:** Finalised — project lead technical recommendations under team delegation (physical database schema approval remains a separate pending gate)  
**Purpose:** Convert approved high-level architectural decisions D1–D10 into finalised, implementation-ready technical rules for downstream architecture documentation and MVP engineering.

## Governance and approval policy

- All five team members reviewed this clarification register and the related architecture documents.
- The team approved the overall architectural direction for D1–D10 and delegated finalisation of the detailed technical options to the project lead, who will explain the finalised choices to the team.
- The detailed technical selections recorded below represent the project lead's finalised recommendations under the team's delegation; this document does not claim that every team member independently selected every low-level technical option.
- Downstream architecture documents (`business-workspace-model.md`, `logical-erd.md`, `database-design-decisions.md`, `api-conventions-and-dto-standards.md`, and `module-feature-inventory.md`) must be updated to reflect these finalised decisions.
- **Separate migration gate:** Finalising this register does **not** constitute physical database schema approval. Do not create or apply EF Core migrations until the physical database schema is explicitly reviewed and approved by all five team members.

**Team members**

1. Mohamed H — Module 1 (Platform, Authentication & User Management)
2. Aakil MPM — Module 2 (Booking Engine & Appointment Management)
3. Gonamadawaththa PM — Module 3 (Services, Staff & Resources)
4. Munasingha LALK — Module 4 (Notifications, Payments & External Integrations)
5. Dissanayaka DMDS — Module 5 (Dashboard, Analytics & Business Administration)

---

## D1 — Authentication and token strategy

**Owner:** Mohamed H  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

- Use **ASP.NET Core Identity** for user management and password hashing.
- Use **JWT bearer access tokens** for API authentication with a **15-minute** lifetime.
- Use **refresh tokens** with a **7-day** lifetime, stored **hashed in PostgreSQL**.
- **Rotate** refresh tokens on every use and revoke refresh-token sessions on logout.
- Store the **access token in frontend memory** (never in `localStorage` or `sessionStorage`).
- Store the **refresh token in a `Secure`, `HttpOnly` cookie**, with appropriate `SameSite`, CORS, and CSRF protections for the deployed frontend/API topology.

### Rationale

Combines a standard ASP.NET Core Identity foundation with stateless short-lived API access tokens and server-controlled, revocable refresh sessions while mitigating token exfiltration via XSS.

### Implementation implications

- `logical-erd.md` and the physical schema plan must include a persisted hashed refresh-token/session table linked to `User`.
- Backend auth middleware (`SF-02`) must derive `ICurrentUser` strictly from the validated JWT principal and never from request bodies.
- Frontend API client (`SF-08`) must keep access tokens in memory and transparently call the cookie-backed refresh endpoint on `401` expiry.
- Token rotation must invalidate the previous refresh token atomically and support reuse detection/session revocation.

---

## D2 — Roles and permission matrix

**Owners:** Mohamed H and Dissanayaka DMDS  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

Use three MVP business roles: **Owner**, **Admin**, and **Staff**.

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

Additional rules:

- **Ownership restrictions:** Only an `Owner` can transfer business ownership or remove/demote an `Owner`. At least one active `Owner` must remain for every active business (last-owner safeguard).
- **Admin scope:** `Admin` manages ordinary business operations, refunds, and ordinary memberships (`Admin` and `Staff` invitations, role changes, and revocations), but cannot transfer ownership or remove/demote an `Owner`.
- **Staff scope:** `Staff` accesses only permitted/assigned appointments and the customer data required for those appointments; `Staff` cannot browse unrelated business customer records or record/refund payments in MVP.
- **Per-request enforcement:** Verify active business membership and role permissions on the backend for every business-scoped request.
- **Immediate revocation:** Revoked memberships must immediately lose access, including through existing active sessions (authorization checks must verify current active membership status in storage/cache rather than trusting unexpired JWT claims alone), while preserving historical business records.

**Reconciliation (resolved):** `Process refunds` is granted to both **Owner** and **Admin**, aligning D2 with the approved feature specification `M4-F06` in `module-feature-inventory.md` and resolving the earlier draft conflict.

### Rationale

A small, explicit three-role permission model with strict ownership boundaries and per-request membership verification is straightforward to implement, audit, and test across all five modules while matching approved MVP features.

### Implementation implications

- `SF-03` must implement named backend authorization policies (including `business.manage`, `members.manage`, `catalog.manage`, `appointments.manage`, `payments.record`, `payments.refund`, `analytics.view`) backed by live active-membership checks.
- Member management endpoints (`M1-F07`–`M1-F08`) must enforce the last-active-owner safeguard and reject `Admin` attempts to modify `Owner` memberships or transfer ownership (`403 Forbidden`).
- Appointment and customer read endpoints (`M2-F05`, `M3-F07`) must filter or restrict results for `Staff` callers to their assigned appointments and associated customer records only.

---

## D3 — Business operating hours and holidays

**Owners:** Dissanayaka DMDS and Aakil MPM  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

**`BusinessOperatingHours`**

- Support **multiple time ranges per weekday** (supporting split shifts such as morning and afternoon periods).
- Store `StartTime` and `EndTime` as business-local time values.
- Require **`StartTime < EndTime`** (opening time strictly earlier than closing time) for every period.
- Prevent **overlapping time ranges** for the same business and weekday.
- Allow a weekday to have zero operating-hour records, representing a closed day.

**`BusinessHoliday`**

- Support **full-day closures only** in the MVP.
- Store the holiday date and optional description/name.
- Prevent duplicate holiday entries for the same business and date.

Example schedule:

| Weekday | StartTime | EndTime |
|---|---|---|
| Monday | 09:00 | 12:00 |
| Monday | 14:00 | 18:00 |
| Tuesday | 09:00 | 18:00 |

- Evaluate all availability and booking schedules using `Business.TimeZone`.
- **Deferred (Post-MVP):** Overnight operating periods (crossing midnight) and partial-day holiday exceptions.

### Rationale

Supports real-world split-shift business schedules cleanly without the complexity of cross-midnight interval splitting or custom holiday time overrides in the MVP.

### Implementation implications

- Add `BusinessOperatingHours` and `BusinessHoliday` to `logical-erd.md` (Module 5) and `database-design-decisions.md` using `TimeOnly` / `DateOnly` mappings.
- Enforce `StartTime < EndTime` at both validation and database check-constraint level, and validate non-overlapping ranges per `(BusinessId, DayOfWeek)` on every write.
- Enforce a unique constraint on `(BusinessId, Date)` for `BusinessHoliday`.
- Add Module 5 routes (`/business-hours`, `/holidays`) to `api-conventions-and-dto-standards.md` §16.

---

## D4 — Appointment and payment status standards

**Owners:** Aakil MPM and Munasingha LALK  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

All API status enums are serialized as **`camelCase` strings** in JSON contracts.

**Appointment status (`AppointmentStatus`)**

- `pending`
- `confirmed`
- `completed`
- `cancelled`
- `noShow`

**Individual payment transaction status (`PaymentTransactionStatus`)**

- `pending`
- `succeeded`
- `failed`
- `cancelled`

**Aggregate appointment payment status (`AppointmentPaymentStatus`)**

- `unpaid`
- `pending`
- `failed`
- `partiallyPaid`
- `paid`
- `partiallyRefunded`
- `refunded`

Aggregate derivation rules:

- Keep appointment lifecycle status, individual payment transaction status, and aggregate appointment payment status separate.
- `failed` means payment attempts have failed and **no successful payment** has been recorded.
- If a successful payment (such as a deposit) already exists and a later payment attempt fails, the aggregate status remains **`partiallyPaid`** (it never reverts to `failed`).
- Refunds affect aggregate payment status **only after a refund reaches `succeeded`** (see D9).

**Frontend API-to-UI mapping**

Because the backend API standardizes on `camelCase` enum strings while existing Task 7 UI components use kebab-case union props, frontend feature mappers (or component prop adapters) must map explicitly as follows:

| Domain | API JSON value (`camelCase`) | Existing UI component prop value | UI component / note |
|---|---|---|---|
| Appointment | `pending`, `confirmed`, `completed`, `cancelled` | `pending`, `confirmed`, `completed`, `cancelled` | `AppointmentStatus.tsx` (1:1) |
| Appointment | `noShow` | `no-show` | `AppointmentStatus.tsx` |
| Aggregate payment | `unpaid`, `pending`, `paid`, `failed`, `refunded` | `unpaid`, `pending`, `paid`, `failed`, `refunded` | `PaymentSummary.tsx` (1:1) |
| Aggregate payment | `partiallyPaid` | `partially-paid` | `PaymentSummary.tsx` |
| Aggregate payment | `partiallyRefunded` | `partially-refunded` *(extension required)* | Extend `PaymentSummary.tsx` `PaymentStatus` union to add `"partially-refunded"` during M4 UI integration |

**Reconciliation (resolved):** Including `failed` and `partiallyRefunded` in `AppointmentPaymentStatus`, standardizing JSON wire values to `camelCase`, and documenting the explicit frontend mapping resolves the earlier mismatch between this register, `module-feature-inventory.md` (`D4`), `api-conventions-and-dto-standards.md`, and `PaymentSummary.tsx` / `AppointmentStatus.tsx`.

### Rationale

Prevents conflation of appointment lifecycle states with payment transactions, supports deposits, balances, failed attempts, and partial refunds accurately, and establishes a single deterministic wire format with an explicit UI boundary mapping.

### Implementation implications

- Configure ASP.NET Core JSON enum serialization with `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)`.
- Update `api-conventions-and-dto-standards.md` (§6.3, §7.9, §11.3) to replace PascalCase status examples (`"Confirmed"`) with canonical `camelCase` values and include all three status enums.
- Implement a shared frontend status-mapping utility in `frontend/src/lib/` (or feature mappers) and add `"partially-refunded"` support to `PaymentSummary.tsx` when M4 payment screens are implemented.

---

## D5 — Availability query and double-booking prevention

**Owner:** Aakil MPM  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

**Public availability route:**

`POST /api/v1/public/businesses/{businessId}/availability/query`

(With an authenticated internal equivalent `POST /api/v1/businesses/{businessId}/availability/query` sharing the same request/response contract.)

Request capabilities:

- Multiple services scheduled **sequentially** in request order.
- Business-local requested date.
- Optional preferred `staffMemberId` per service, or `null` for **any available eligible staff**.

**Transactional booking and concurrency protocol:**

1. Validate business status, active services, and staff-service eligibility.
2. Validate business operating hours, holidays, staff schedules, and schedule exceptions.
3. Calculate sequential service time windows.
4. Begin a PostgreSQL transaction.
5. Lock all relevant `StaffMember` rows using **`SELECT ... FOR UPDATE` in deterministic, sorted order** (ascending `StaffMember.Id`) to prevent deadlocks across multi-staff bookings.
6. **Recalculate availability and check appointment time-slot conflicts inside the transaction after acquiring the locks.**
7. Assign and persist a **concrete `StaffMemberId`** on every `AppointmentService` row (including when the caller selected any available staff).
8. Persist the `Appointment` and its `AppointmentService` snapshots.
9. Commit the transaction.

Additional rules:

- **Universal protocol requirement:** All appointment-creation paths (public guest booking, authenticated customer booking, internal staff-created booking) and all rescheduling paths that allocate time slots **must** execute this exact same transaction and deterministic staff-row locking protocol. This concurrency strategy is valid only when every booking path follows it.
- Return **`409 Conflict`** when the requested slot is no longer available after lock acquisition.
- **Deferred (Post-MVP):** PostgreSQL `btree_gist` exclusion constraints (may be evaluated later as an additional database-level safeguard, not required for MVP) and any fixed numeric cap on services per booking (a reasonable request validation bound may be agreed during validation design if needed).

### Rationale

Locking stable `StaffMember` rows in deterministic sorted order avoids deadlocks and eliminates phantom-row race conditions when inserting new appointments, keeping MVP concurrency safe and simple without requiring exclusion-constraint extensions upfront.

### Implementation implications

- Update `api-conventions-and-dto-standards.md` §5.5 and §16 to replace the single-`staffId` `GET .../availability` example with `POST .../availability/query` (`QueryAvailabilityRequest` / `AvailabilityResponse`).
- Centralize appointment slot allocation and `SELECT ... FOR UPDATE` staff-row locking in a single Module 2 application service used by `M2-F03`, `M2-F04`, and `M2-F08`.
- Include concurrent-booking integration tests verifying that two simultaneous requests for the same staff slot result in one `201 Created` and one `409 Conflict`.

---

## D6 — Money DTO and currency handling

**Owners:** Aakil MPM, Gonamadawaththa PM, and Munasingha LALK  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

Standardize on the canonical nested **`MoneyResponse`** DTO across all API responses:

```json
{
  "amount": 2500.00,
  "currency": "LKR"
}
```

Example usage:

```json
{
  "totalAmount": {
    "amount": 5000.00,
    "currency": "LKR"
  }
}
```

Rules:

- Use C# `decimal` and PostgreSQL `numeric(12,2)` for monetary amounts.
- Store standard **ISO 4217 three-letter currency codes** in the database (`Business.Currency`, `Appointment.Currency`, `Payment.Currency`).
- `Business.Currency` supplies the default currency for the business and its services.
- **Snapshot currency** on historical `Appointment` and `Payment` records; `AppointmentService` price snapshots inherit the parent `Appointment.Currency`.
- **`LKR` is the only enabled MVP currency** in application validation/configuration, while the database schema and data model remain **currency-aware** (not hardcoded or restricted to `LKR` in the schema) so additional ISO 4217 currencies can be enabled later without schema changes.
- Never silently convert between currencies.

**Reconciliation (resolved):** Adopting canonical nested `MoneyResponse` (`{ amount, currency }`) aligns with `api-conventions-and-dto-standards.md` §6.1 and §15.1 and **supersedes** the flat `*Amount` + `currency` DTO examples in `api-conventions-and-dto-standards.md` §7 and `module-feature-inventory.md` §11 (`D6`). Those downstream sections must be updated to use `MoneyResponse`.

### Rationale

A single canonical money representation prevents cross-module DTO drift, pairs every monetary value unambiguously with its currency, and preserves historical financial accuracy even if a business changes its default currency in the future.

### Implementation implications

- Define a shared `MoneyResponse(decimal Amount, string Currency)` record in the shared API/Application contract layer.
- Update `api-conventions-and-dto-standards.md` §7 DTO examples (`ServiceResponse`, `AppointmentResponse`, `AppointmentServiceResponse`, payment/refund DTOs) to use `MoneyResponse`.
- Add `Currency` snapshot columns to `Appointment` and `Payment` in `logical-erd.md` and `database-design-decisions.md`, keeping `CHAR(3)` / `VARCHAR(3)` ISO 4217 storage without an LKR-only DB constraint.

---

## D7 — Guest email and customer deduplication

**Owners:** Aakil MPM and Gonamadawaththa PM  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

- **Guest/customer email is optional** at the `BusinessCustomer` schema level and for internal/staff-created bookings (`M2-F04`, `M3-F07`), while public self-service guest booking (`M2-F03`) requires an email address for booking confirmation and lookup.
- **Normalization rule:** Trim leading/trailing whitespace and convert to lowercase (`NormalizedEmail`) consistently across all write and lookup paths. Blank or whitespace-only optional email inputs must be normalized to `null`.
- **Database uniqueness:** Enforce uniqueness on `(BusinessId, NormalizedEmail)` **only when `NormalizedEmail IS NOT NULL`** using a PostgreSQL partial unique index:
  - `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL`
- **Null emails:** Multiple `BusinessCustomer` records with `null` email addresses are permitted within the same business (supporting walk-in and phone bookings).
- **Customer reuse / deduplication rule:** When a booking supplies a non-null email, look up `(BusinessId, NormalizedEmail)` first. If a matching `BusinessCustomer` exists, reuse that record rather than creating a duplicate; **do not automatically overwrite** the existing customer's `FullName` or `Phone` during repeat booking.

### Rationale

Prevents duplicate customer profiles for repeat email-bearing guests while cleanly supporting walk-in and staff-managed customers who have no email address.

### Implementation implications

- Store `NormalizedEmail` (nullable) alongside display `Email` (nullable) on `BusinessCustomer`, or enforce a canonical normalized column with a PostgreSQL partial unique index in `database-design-decisions.md`.
- Apply a shared email-normalization helper in both Module 2 (booking creation) and Module 3 (customer CRUD) so write and lookup paths never diverge.
- Update `api-conventions-and-dto-standards.md` §7.7 to distinguish required `email` on public booking requests from optional `email` on internal booking and customer endpoints.

---

## D8 — Cross-business access, PATCH and soft deletion

**Owner:** All five module owners  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

**Authorization and cross-business isolation**

- Verify active business membership and role permissions before every business-scoped operation.
- Return **`403 Forbidden`** when an authenticated user lacks active membership or required permissions for a known business.
- Return **`404 Not Found`** when a requested child resource does not exist within the authorised business scope (including when the ID belongs to another business). Never leak cross-tenant existence or records.

**PATCH semantics**

- Use **explicit, purpose-built PATCH request DTOs** (not JSON Merge Patch or EF Core entities).
- **Omitted fields** remain unchanged; **nullable fields** can be explicitly cleared when supplied as `null` (using an explicit optional/patch wrapper or clear-field semantics where needed).
- Validate the resulting state before persisting.

**Soft deactivation and history preservation**

- Use **soft deactivation** (`IsActive = false`) for `Business`, `Service`, `StaffMember`, and business resources where deactivation is supported.
- Preserve historical `Appointment`, `AppointmentService`, `BusinessCustomer`, `Payment`, `Refund`, and `BusinessAuditLog` records; never hard-delete customers or catalog items referenced by historical appointments or payments.
- Reserve hard deletion strictly for non-historical, safe-to-remove records (such as unaccepted/expired drafts or non-audited ephemeral rows where explicitly appropriate).

### Rationale

Guarantees strict multi-tenant isolation without leaking foreign resource IDs, keeps partial updates type-safe and predictable, and protects referential and financial audit history from destructive deletes.

### Implementation implications

- Enforce `BusinessId` scoping on every repository/DbContext query for child entities (never fetch by `Id` alone).
- Standardize PATCH DTO handling in `api-conventions-and-dto-standards.md` §9.4–§9.5 and document `403` vs. `404` rules in §13.1.
- Document entity-level soft-deactivation vs. retention rules in `database-design-decisions.md` §8.

---

## D9 — Refund storage and refund history

**Owner:** Munasingha LALK  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Before refund implementation

### Final decision

Use a **dedicated `Refund` entity** rather than storing refund totals only as columns on `Payment` or overloading `Payment` rows.

Structure:

```text
Refund
- Id
- PaymentId
- Amount
- Reason
- Status
- CreatedAt
- UpdatedAt
```

**Refund statuses (`RefundStatus`)**

- `pending`
- `succeeded`
- `failed`

Rules:

- Support **multiple partial refunds** against a single `succeeded` payment and preserve full refund history (never overwrite or delete refund rows).
- Refund amounts must be strictly positive (`Amount > 0`).
- **Captured total & aggregate status:** Only **`succeeded`** refunds reduce captured/net paid totals (`refundedAmount`, `netPaidAmount`) and affect aggregate `AppointmentPaymentStatus` (`partiallyRefunded` / `refunded`).
- **Over-refund validation:** Both **`pending`** and **`succeeded`** refunds count against the remaining refundable balance:
  - `sum(succeeded refunds) + sum(pending refunds) + requestedRefundAmount <= capturedPaymentAmount`
- **`failed` refunds** do not reduce captured totals and do not reserve refundable balance.
- **Transactional concurrency protection:** Before checking refund totals and inserting a new `Refund` row, begin a PostgreSQL transaction and **lock the parent `Payment` row (`SELECT ... FOR UPDATE`)** to prevent concurrent over-refunding.

**Reconciliation (resolved):** Adopting a dedicated `Refund` entity **supersedes** the earlier Option A (`RefundedAmount`/`RefundedAt` columns on `Payment`) and Option B (`PaymentType = Refund` ledger rows) alternatives documented in `module-feature-inventory.md` §11 (`D9`). Both `logical-erd.md` and `module-feature-inventory.md` must be updated accordingly.

### Rationale

Provides a clean, auditable, multi-partial refund ledger with explicit lifecycle states (`pending`, `succeeded`, `failed`), safe concurrent over-refund prevention via parent `Payment` row locking, and direct extensibility for Post-MVP payment gateway webhooks.

### Implementation implications

- Add `Refund` to `logical-erd.md` (Module 4) and remove "refund model" from `logical-erd.md` §7 out-of-scope.
- Enforce `Amount > 0` check constraint and foreign key `(BusinessId, PaymentId)` (or tenant-scoped FK to `Payment`) in `database-design-decisions.md`.
- Implement transactional `Payment` row locking (`SELECT ... FOR UPDATE`) in Module 4's refund service (`M4-F06`) and emit a `BusinessAuditLog` event via `SF-06` on refund creation/completion.

---

## D10 — Business slug uniqueness and validation

**Owner:** Mohamed H  
**Status:** Finalised (project lead recommendation under team delegation)  
**Priority:** Critical

### Final decision

- Business slugs are **globally unique**, **case-insensitive**, and stored in **lowercase**.
- Allowed characters: lowercase ASCII letters (`a–z`), digits (`0–9`), and hyphens (`-`); disallow leading, trailing, and consecutive hyphens.
- **Reserve system route names** (such as `admin`, `api`, `auth`, `login`, `register`, `settings`, `public`, `health`, `book`, `app`) from being claimed as business slugs.
- Enforce global uniqueness at the **PostgreSQL database level** (unique index on lowercase `Business.Slug`).
- Keep business slugs **immutable in the MVP**.
- **Deferred (Post-MVP):** Editable slugs with an old-slug redirect or reservation strategy.

Example: `aakil-physics-academy`

### Rationale

Enables clean, human-readable public booking URLs (`/book/{slug}`) while preventing routing collisions and broken public links during the MVP.

### Implementation implications

- Add a global unique index on `Business.Slug` in `logical-erd.md` and `database-design-decisions.md`.
- Add public slug-resolution route (`GET /api/v1/public/businesses/by-slug/{slug}`) and reserved-slug validation rules to `api-conventions-and-dto-standards.md` (§4.3, §5.5, §16).
- Reject slug edits on `PATCH /api/v1/businesses/{businessId}` in MVP (omit `slug` from update DTOs).

---

## Summary of required downstream architecture document updates

When updating the core architecture documents, each document must reflect the following finalised decisions:

| Downstream document | Required updates from D1–D10 |
|---|---|
| `business-workspace-model.md` | Align auth summary (**D1**); record the finalised Owner/Admin/Staff permission matrix, ownership restrictions, and immediate revocation rule (**D2**); document optional customer email and `(BusinessId, NormalizedEmail)` deduplication (**D7**); record global lowercase immutable MVP `Business.Slug` (**D10**). |
| `logical-erd.md` | Add persisted hashed refresh-token/session entity (**D1**); add `BusinessOperatingHours` and `BusinessHoliday` (**D3**); align canonical status notes (**D4**); add `Currency` snapshot columns on `Appointment` and `Payment` (**D6**); add `NormalizedEmail` note on `BusinessCustomer` (**D7**); add dedicated `Refund` entity and remove refunds from §7 out-of-scope (**D9**); note global unique `Business.Slug` (**D10**); also add MVP `BusinessInvitation` (`M1-F08`). |
| `database-design-decisions.md` | Document hashed refresh-token storage (**D1**); `TimeOnly`/`DateOnly`, `StartTime < EndTime`, non-overlapping periods, and unique holiday date constraints (**D3**); transactional `SELECT ... FOR UPDATE` staff-row locking in sorted order (**D5**); `numeric(12,2)` and currency-aware ISO 4217 `CHAR(3)`/`VARCHAR(3)` columns with LKR-only MVP app config (**D6**); partial unique index `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL` (**D7**); soft-deactivation vs. history preservation rules (**D8**); `Refund` table constraints and parent `Payment` row locking (**D9**); global unique index on `Business.Slug` (**D10**). |
| `api-conventions-and-dto-standards.md` | Document Identity + JWT (15m) + HttpOnly rotated refresh cookie (7d) auth flow (**D1**); named role/permission policies including Owner/Admin refunds (**D2**); Module 5 `/business-hours` & `/holidays` routes (**D3**); canonical `camelCase` enums, aggregate `failed`/`partiallyRefunded` rules, and UI mapping (**D4**); `POST .../availability/query` & `409 Conflict` (**D5**); canonical nested `MoneyResponse` replacing §7 flat money fields (**D6**); public required vs. internal optional email validation (**D7**); `403`/`404` and explicit PATCH DTO rules (**D8**); refund endpoints & `RefundStatus` (**D9**); public slug lookup route & reserved words (**D10**); complete §16 route ownership table. |
| `module-feature-inventory.md` | Sync §11 reconciled decisions for **D2** (Owner/Admin refund alignment confirmed), **D4** (`camelCase` + `failed` + `partiallyRefunded`), **D6** (nested `MoneyResponse` superseding flat fields), and **D9** (dedicated `Refund` entity superseding Option A/B). |

---

## Approval and decision history

### Review and delegation record

- **Review completed:** All five team members (Mohamed H, Aakil MPM, Gonamadawaththa PM, Munasingha LALK, and Dissanayaka DMDS) reviewed this clarification register and the related architecture documents.
- **Delegation of technical finalisation:** The team approved the overall architectural direction for D1–D10 and delegated finalisation of the detailed technical options to the project lead, who will walk the team through these finalised recommendations.
- **Scope of this record:** This section records the team's review and delegation accurately without asserting that every member independently chose every low-level technical option, and without inventing meeting dates or individual signatures.

| Member | Module ownership | Register & architecture docs reviewed | Role in finalisation |
|---|---|---|---|
| Mohamed H | M1 — Platform, Auth & Users | Reviewed | Approved overall direction; delegated detailed technical finalisation to project lead |
| Aakil MPM | M2 — Booking Engine & Appointments | Reviewed | Approved overall direction; delegated detailed technical finalisation to project lead |
| Gonamadawaththa PM | M3 — Services, Staff & Resources | Reviewed | Approved overall direction; delegated detailed technical finalisation to project lead |
| Munasingha LALK | M4 — Notifications, Payments & Integrations | Reviewed | Approved overall direction; delegated detailed technical finalisation to project lead |
| Dissanayaka DMDS | M5 — Dashboard, Analytics & Admin | Reviewed | Approved overall direction; delegated detailed technical finalisation to project lead |

### Decision reconciliation history

| Decision | Earlier ambiguity / conflict | Finalised resolution |
|---|---|---|
| **D2** | Earlier draft restricted `Process refunds` to `Owner` only, conflicting with `M4-F06` (`Owner / Admin`). | Granted `Process refunds` to **Owner and Admin**; reserved ownership transfer and Owner removal/demotion to `Owner` only. |
| **D4** | Earlier draft omitted `failed` from aggregate payment status; docs mixed PascalCase (`"Confirmed"`) and UI kebab-case (`"no-show"`, `"partially-paid"`). | Standardized API JSON enums to **`camelCase`**, included both `failed` and `partiallyRefunded`, defined `failed` vs. `partiallyPaid` rules, and documented the explicit frontend mapping to `AppointmentStatus.tsx` / `PaymentSummary.tsx`. |
| **D5** | Earlier draft introduced an unapproved five-service maximum per booking. | Removed the arbitrary five-service cap and marked any fixed numeric service limit (along with `btree_gist` exclusion constraints) as **Deferred**. |
| **D6** | `api-conventions-and-dto-standards.md` §6.1/§15.1 used nested `MoneyResponse` while §7 and `module-feature-inventory.md` §11 used flat `*Amount` + `currency`. | Standardized on canonical nested **`MoneyResponse` (`{ amount, currency }`)** with currency-aware ISO 4217 storage and `LKR` as the only enabled MVP currency. |
| **D9** | `module-feature-inventory.md` §11 listed Option A (columns on `Payment`) vs. Option B (`PaymentType = Refund` rows). | Adopted a **dedicated `Refund` entity** (`pending`, `succeeded`, `failed`) with parent `Payment` row locking (`SELECT ... FOR UPDATE`) and pending+succeeded over-refund validation. |

### Separate pending gate — Physical database schema approval

- **Physical database schema approval status:** **Pending** (not yet approved by all five team members).
- **EF Core migration status:** **Blocked** until the physical database schema plan is explicitly reviewed and approved by all five members per `database-design-decisions.md` §10.

---

## Next steps

1. Explain the finalised D1–D10 technical decisions to all five team members.
2. Update `business-workspace-model.md`.
3. Update `logical-erd.md`.
4. Update `database-design-decisions.md`.
5. Update `api-conventions-and-dto-standards.md`.
6. Sync reconciled D2, D4, D6, and D9 notes in `module-feature-inventory.md`.
7. Prepare and obtain **explicit five-member approval of the physical database schema** (separate gate).
8. Prepare the shared foundation and engineering test infrastructure.
9. Create and review `001_PlatformBaseline`.
10. Begin the five-member vertical slice.

**Important:** Finalisation of this register does not approve the physical database schema or authorise EF Core migrations. Those remain blocked behind their own explicit five-member review gate.

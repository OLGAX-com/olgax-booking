# Olgax Book — Architecture Decision Clarification Register

**Project:** Olgax Book  
**Team:** Dark Devs — Group IT 14  
**Document status:** Proposed — awaiting five-member approval  
**Purpose:** Convert approved high-level architectural decisions D1–D10 into specific implementation rules.

## Approval policy

- The recommendations below are the proposed engineering baseline.
- All five team members must review the decisions.
- Any disagreement or unresolved detail must be recorded explicitly.
- Do not create or apply database migrations until the physical schema is reviewed and approved.
- Once approved, update the relevant architecture documents and use them as the implementation reference.

**Team members**

1. Mohamed H
2. Aakil MPM
3. Gonamadawaththa PM
4. Munasingha LALK
5. Dissanayaka DMDS

---

## D1 — Authentication and token strategy

**Lead:** Mohamed H  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

- Use ASP.NET Core Identity for user management and password hashing.
- Use JWT bearer access tokens for API authentication.
- Access-token lifetime: 15 minutes.
- Use refresh tokens with a proposed 7-day lifetime.
- Store hashed refresh tokens in PostgreSQL.
- Rotate refresh tokens when they are used.
- Revoke refresh-token sessions on logout.
- Keep access tokens in frontend memory.
- Store refresh tokens in Secure, HttpOnly cookies.
- Configure appropriate SameSite, CORS and CSRF protections for the deployed frontend/API arrangement.

### Reason

Provides a standard ASP.NET Core identity foundation with API authentication and server-controlled session revocation.

### Approval checklist

- [ ] ASP.NET Core Identity + JWT accepted.
- [ ] Token lifetimes accepted.
- [ ] Refresh-token rotation accepted.
- [ ] Hashed refresh-token storage accepted.
- [ ] Cookie and CSRF approach accepted.

---

## D2 — Roles and permission matrix

**Leads:** Mohamed H and Dissanayaka DMDS  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

Use three MVP business roles:

- Owner
- Admin
- Staff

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
| Process refunds | Yes | No | No |
| Manage business members | Yes | Ordinary memberships only | No |
| Transfer ownership | Yes | No | No |

- Enforce authorization on the backend, not only in the frontend.
- Verify active business membership on every business-scoped operation.
- `Admin` can manage ordinary business memberships (`Admin` and `Staff` invitations, role changes, and revocations) but cannot transfer business ownership or remove/demote the `Owner`.
- `Staff` can access only the customer information required for their assigned appointments and cannot browse unrelated business customer records.
- Preserve historical records when membership is revoked.
- Revoked memberships must immediately lose access, including through existing active sessions (authorization checks must verify current membership status on each request rather than relying solely on unexpired token claims).

> **Conflict note for team review:** This proposal restricts `Process refunds` to `Owner` only, whereas `module-feature-inventory.md` (`M4-F06`) currently allows `Owner / Admin`. Confirm the intended role rule during review before updating downstream documents.

### Reason

A small, explicit permission model is easier to implement, test and maintain for the MVP.

### Approval checklist

- [ ] Three-role model accepted.
- [ ] Admin permissions accepted.
- [ ] Staff can access only assigned appointments.
- [ ] Staff cannot record payments in MVP.
- [ ] Ownership transfer is Owner-only.
- [ ] Revoked membership retains historical records but loses access.

---

## D3 — Business operating hours and holidays

**Leads:** Dissanayaka DMDS and Aakil MPM  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

`BusinessOperatingHours`:

- Retain support for multiple opening periods per weekday (including split shifts).
- Store opening and closing times as business-local time values.
- Require opening time to be strictly earlier than closing time (`OpenTime < CloseTime`) for every period.
- Allow a weekday to have no operating-hour records, representing a closed day.
- Prevent overlapping opening periods for the same business and weekday.

`BusinessHoliday`:

- Support full-day closures in the MVP.
- Store the holiday date and optional description.
- Prevent duplicate holiday entries for the same business and date.

Example:

| Weekday | Opening | Closing |
|---|---|---|
| Monday | 09:00 | 12:00 |
| Monday | 14:00 | 18:00 |
| Tuesday | 09:00 | 18:00 |

- Use the business timezone when evaluating availability.
- Explicitly defer overnight operating periods (crossing midnight) and partial-day holiday exceptions to Post-MVP.

### Reason

Supports common business schedules without introducing a complicated calendar engine.

### Approval checklist

- [ ] Multiple periods per weekday accepted.
- [ ] `OpenTime < CloseTime` and non-overlapping same-business/weekday rules accepted.
- [ ] Full-day holidays only in MVP accepted.
- [ ] Business timezone rules accepted.
- [ ] Overnight operating periods and partial-day holiday exceptions explicitly deferred.

---

## D4 — Appointment and payment status standards

**Leads:** Aakil MPM and Munasingha LALK  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

Use consistent camelCase enum strings in JSON API contracts.

**Appointment status**

- `pending`
- `confirmed`
- `completed`
- `cancelled`
- `noShow`

**Payment transaction status**

- `pending`
- `succeeded`
- `failed`
- `cancelled`

**Aggregate appointment payment status**

- `unpaid`
- `pending`
- `partiallyPaid`
- `paid`
- `failed`
- `partiallyRefunded`
- `refunded`

Aggregate `failed` semantics:

- `failed` means payment attempts have failed and no successful payment has been recorded.
- If a successful deposit exists but a later payment fails, the aggregate status remains `partiallyPaid`.

Keep appointment status, individual payment transaction status and aggregate payment status separate.

Represent refunds independently through refund records (see D9).

> **Conflict note for team review:** The approved `module-feature-inventory.md` and existing `PaymentSummary.tsx` include `failed` in the aggregate appointment payment status set (whereas an earlier draft of this register omitted it, and `PaymentSummary.tsx` currently uses kebab-case values). The team must explicitly confirm this reconciliation during review before updating downstream documents and UI mappings.

### Reason

Prevents confusion between the booking lifecycle and individual payment transactions. Supports deposits, balances and partial refunds.

### Approval checklist

- [ ] Appointment status values accepted.
- [ ] Payment transaction status values accepted.
- [ ] Aggregate payment status values accepted.
- [ ] `partiallyRefunded` and `refunded` semantics accepted.
- [ ] Appointment status transition permissions documented.

---

## D5 — Availability query and double-booking prevention

**Lead:** Aakil MPM  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

Public availability route:

`POST /api/v1/public/businesses/{businessId}/availability/query`

The request supports:

- Multiple service IDs.
- Business-local requested date.
- Optional preferred staff member for each service.
- Any available staff when no preference is supplied.

Booking implementation:

1. Validate services and business status.
2. Validate business hours and holidays.
3. Validate staff-service eligibility.
4. Calculate sequential service time slots.
5. Begin a PostgreSQL transaction.
6. Lock all relevant `StaffMember` rows using `SELECT ... FOR UPDATE` in a deterministic, sorted order (for example, ascending `StaffMember.Id`) to prevent deadlocks when multiple staff members are involved.
7. Recheck staff availability and appointment time-slot conflicts inside the transaction **after** acquiring the locks.
8. Assign concrete staff members to the appointment services.
9. Persist the appointment and its service snapshots.
10. Commit the transaction.

**Protocol requirement:** All appointment-creation paths (public guest booking, authenticated customer booking, and internal staff-created booking) — as well as rescheduling paths that allocate time slots — must use this exact same database transaction and staff-row locking protocol. This concurrency strategy is valid **only** when every booking path follows the protocol; any path that writes appointments without acquiring the same locks in deterministic sorted order can still introduce double-booking race conditions.

For the MVP, locking the stable `StaffMember` rows is a simpler safe starting point than attempting to lock nonexistent appointment rows. It may serialize bookings for the same staff member, which is acceptable initially.

A PostgreSQL exclusion constraint may be evaluated as an additional database-level safeguard after the final time-range schema is designed.

- Store the actual assigned `StaffMemberId`, including when the customer selected any available staff.
- Defer setting a fixed numeric maximum on services per booking (no existing approved project requirement specifies a five-service limit; a bounded request cap may be agreed during validation design if needed).
- Return `409 Conflict` when a booking conflicts with a slot that is no longer available.

### Reason

Prevents two concurrent requests from booking the same staff member's time slot, provided every booking-creation and rescheduling path follows the same transaction and deterministic locking protocol.

### Approval checklist

- [ ] POST availability route accepted.
- [ ] Sequential multi-service scheduling accepted.
- [ ] Unified transaction and deterministic sorted staff-row locking protocol across all booking paths accepted.
- [ ] Concrete staff assignment accepted.
- [ ] Deferral of a fixed per-booking service limit accepted.
- [ ] `409 Conflict` response accepted.

---

## D6 — Money DTO and currency handling

**Leads:** Aakil MPM, Gonamadawaththa PM and Munasingha LALK  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

Use a nested `MoneyResponse` contract:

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

- Use C# `decimal` and PostgreSQL `numeric` for monetary values.
- Store standard ISO 4217 three-letter currency codes in the database (`Business.Currency`, `Appointment.Currency`, `Payment.Currency`).
- `Business.Currency` defines the default business currency.
- Snapshot currency on `Appointment` and `Payment`.
- Appointment service price snapshots inherit the appointment currency.
- Do not silently convert currencies.
- `LKR` may be the only enabled currency in MVP application configuration/validation, but the database schema and data model must remain currency-agnostic (not inherently LKR-only) so additional ISO 4217 currencies can be enabled later without schema changes.

> **Conflict note for team review:** This proposal recommends a nested `MoneyResponse` (`{ amount, currency }`, matching `api-conventions-and-dto-standards.md` §6.1 and §15.1), whereas `module-feature-inventory.md` §11 (`D6`) and `api-conventions-and-dto-standards.md` §7 currently recommend/show flat `*Amount` + `currency` fields. Confirm one canonical DTO shape during review before updating downstream documents.

### Reason

A consistent money structure avoids different modules inventing different amount/currency representations and preserves historical payment meaning.

### Approval checklist

- [ ] Nested Money DTO accepted (resolving conflict with flat `*Amount` + `currency` in §7).
- [ ] Appointment currency snapshot accepted.
- [ ] Payment currency snapshot accepted.
- [ ] AppointmentService currency inheritance accepted.
- [ ] ISO 4217 currency storage with `LKR` as the only enabled MVP currency accepted.

---

## D7 — Guest email and customer deduplication

**Leads:** Aakil MPM and Gonamadawaththa PM  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

- Public guest booking requires an email address.
- Internal appointment creation allows an optional email.
- Business customer email is optional.
- Normalize email addresses consistently across all write and lookup paths: trim leading/trailing whitespace and normalize case (lowercase) before matching or uniqueness checks. Treat blank/whitespace-only optional inputs as `null`.
- Enforce a business-scoped unique database constraint/index on the normalized email for non-null values (e.g., a PostgreSQL partial unique index on `(BusinessId, NormalizedEmail) WHERE NormalizedEmail IS NOT NULL`).
- Preserve support for multiple customer records with `null` email addresses within the same business.
- Reuse an existing customer when a matching business and normalized email pair exists.
- Do not automatically overwrite existing customer details during repeat booking.

### Reason

Avoids duplicate customer records while supporting walk-in and internal bookings without email addresses.

### Approval checklist

- [ ] Public email requirement accepted.
- [ ] Internal email optionality accepted.
- [ ] Business-scoped case-insensitive uniqueness accepted.
- [ ] Existing customer details are not overwritten automatically.

---

## D8 — Cross-business access, PATCH and soft deletion

**Lead:** All five members  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

**Authorization and resource visibility**

- Verify membership and permissions before business-scoped operations.
- Return `403 Forbidden` when the authenticated user lacks access to a known business.
- Return `404 Not Found` when a resource does not exist within the authorized business scope.
- Do not reveal another business's records.

**PATCH**

- Use explicit request DTOs.
- Update only intended fields.
- Distinguish omitted fields from explicitly supplied null values where necessary.
- Validate before saving.
- Do not expose EF Core entities as API request models.

**Soft deletion**

- Use soft deactivation for services and staff profiles.
- Preserve historical appointments, customer records and payment records.
- Avoid hard deletion of customers with historical appointments.
- Use explicit status/deactivation operations for business resources.
- Reserve permanent deletion for records that are safe to remove and not required for audit/history.

### Reason

Maintains business isolation and prevents historical booking and payment records from being damaged by deletion.

### Approval checklist

- [ ] 403/404 behavior accepted.
- [ ] Explicit PATCH DTO strategy accepted.
- [ ] Service and staff deactivation accepted.
- [ ] Customer history preservation accepted.
- [ ] Entity-specific deletion rules documented.

---

## D9 — Refund storage and refund history

**Lead:** Munasingha LALK  
**Status:** Proposed — awaiting approval  
**Priority:** Before refund implementation

### Recommended decision

Use a separate `Refund` entity rather than storing only refund totals on `Payment`.

Proposed structure:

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

**Refund status values**

- `pending`
- `succeeded`
- `failed`

Rules:

- Support multiple partial refunds against a single `succeeded` payment.
- Preserve full refund history (do not overwrite or delete historical refund records).
- Refund amounts must be positive.
- Only `succeeded` refunds contribute to refunded totals (`refundedAmount`, `netPaidAmount`) and aggregate appointment payment status calculation.
- Over-refund validation must include both `succeeded` and `pending` refunds to prevent concurrent over-refunding: `sum(succeeded refunds) + sum(pending refunds) + requestedRefundAmount <= succeededPaymentAmount`.
- `failed` refunds do not contribute to refunded totals and do not reserve refundable balance.
- Recalculate aggregate appointment payment status from `succeeded` payment and `succeeded` refund records.

> **Conflict note for team review:** `module-feature-inventory.md` §11 (`D9`) previously documented Option A (`RefundedAmount`/`RefundedAt` columns on `Payment`) vs. Option B (`PaymentType = Refund` ledger rows), whereas this proposal introduces a dedicated `Refund` entity. Confirm this entity-level change during review before updating `logical-erd.md` and `module-feature-inventory.md`.

### Reason

Provides an auditable refund history and supports future payment-provider integrations.

### Approval checklist

- [ ] Separate Refund entity accepted.
- [ ] Multiple partial refunds accepted.
- [ ] Refund reason requirement accepted.
- [ ] Over-refund prevention accepted.
- [ ] Refund status and aggregate status rules accepted.

---

## D10 — Business slug uniqueness and validation

**Lead:** Mohamed H  
**Status:** Proposed — awaiting approval  
**Priority:** Critical

### Recommended decision

- Slugs are globally unique and case-insensitive.
- Store slugs in lowercase.
- Allow lowercase letters, digits and hyphens.
- Disallow leading, trailing and consecutive hyphens.
- Reserve system paths such as `admin`, `api`, `login`, `register` and `settings`.
- Enforce uniqueness in PostgreSQL.
- Keep business slugs immutable in the MVP.
- A future slug-change feature must include a safe old-slug redirect or reservation strategy.

Example:

`aakil-physics-academy`

### Reason

An immutable MVP slug is simpler and avoids broken public booking links while the platform is being developed.

### Approval checklist

- [ ] Slug validation rules accepted.
- [ ] Reserved words accepted.
- [ ] Global uniqueness accepted.
- [ ] Immutable MVP slug accepted.

---

## Final team approval

**Approval status:** Pending

| Member | Reviewed | Approved |
|---|---|---|
| Mohamed H | [ ] | [ ] |
| Aakil MPM | [ ] | [ ] |
| Gonamadawaththa PM | [ ] | [ ] |
| Munasingha LALK | [ ] | [ ] |
| Dissanayaka DMDS | [ ] | [ ] |

### Outstanding disagreements or changes

Record any change to the recommended options here:

| Decision | Proposed change | Reason | Resolution |
|---|---|---|---|
| | | | |

### Approval declaration

The five team members have reviewed the implementation details in this register and agreed on the decisions recorded here.

**Approval date:** Pending  
**Approved document version:** Pending

---

## Next steps after approval

1. Update `business-workspace-model.md`.
2. Update `logical-erd.md`.
3. Update `database-design-decisions.md`.
4. Update `api-conventions-and-dto-standards.md`.
5. Cross-check the approved feature inventory.
6. Obtain explicit physical database schema approval from all five members.
7. Prepare the shared foundation and engineering test infrastructure.
8. Create and review `001_PlatformBaseline`.
9. Begin the five-member vertical slice.

**Important:** Approval of this register does not automatically mean the physical database schema or EF Core migration is approved. Those require their own review.
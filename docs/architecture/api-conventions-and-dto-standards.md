# Olgax Book — API Conventions and DTO Standards

**Project:** Olgax Book
**Team:** Dark Devs (Group IT 14)
**University:** University of Moratuwa
**Module:** IN2901 — Software Development Project
**Document:** Task 6 — API Architecture Conventions
**Status:** Draft for team review and approval
**Architecture:** Modular Monolith with Clean Architecture principles
**API version:** `v1`

---

## Document control

| Item | Value |
|---|---|
| Intended audience | All five developers, reviewers, and future maintainers |
| Applies to | Backend HTTP API and frontend/backend integration |
| Backend | ASP.NET Core Web API, .NET 10, C# |
| Persistence | Entity Framework Core, PostgreSQL |
| Frontend | React 19, TypeScript, Tailwind CSS v4 |
| Deployment | Docker Compose |
| Canonical API prefix | `/api/v1/` |
| Decision status | Approved decisions are binding; recommendations and open decisions are identified separately |

This document defines shared HTTP API and data-transfer conventions. It is an implementation reference, not an instruction to begin API coding. The team should review the open decisions in Section 19 before treating this document as fully approved.

## 1. Purpose and scope

The purpose of this document is to establish a consistent API contract for Olgax Book across its five development modules. It gives backend and frontend developers a common understanding of route design, HTTP semantics, request and response DTOs, validation, error handling, pagination, authorization, business isolation, date/time handling, and monetary values.

Olgax Book is an open-source, self-hostable appointment booking and management platform for service-based businesses. A **Business** represents an independent workspace. A single user may belong to multiple businesses, and a business may have multiple owners. Staff profiles do not require login accounts. Customers are business-specific and may optionally be linked to a global user account. Guest booking is supported. An appointment may contain multiple services through the `AppointmentService` relationship.

### In scope

- HTTP API conventions for all five modules.
- Versioned route and resource naming.
- Request and response DTO standards.
- Success and error response shapes.
- Validation, pagination, filtering, and sorting.
- Authentication, authorization, and tenant/business isolation.
- Date/time and money representation.
- Module ownership and integration expectations.
- OpenAPI documentation and implementation review guidance.

### Out of scope

- Detailed database schema or migration definitions.
- Full endpoint inventory, beyond representative contract examples.
- Implementation of controllers, handlers, repositories, DTO classes, or frontend API clients.
- Selection of a specific authentication provider or token strategy where not yet agreed.
- Payment-provider, email/SMS-provider, and calendar-provider implementation details.
- A microservices architecture. The approved architecture is a shared-database modular monolith.

## 2. Approved architectural decisions

The following decisions have already been approved and must not be contradicted by individual module implementations.

| Area | Approved decision | Practical implication |
|---|---|---|
| API versioning | URL versioning | Every API route begins with `/api/v1/`. |
| Business context | `BusinessId` appears in business-scoped routes | Example: `/api/v1/businesses/{businessId}/services`. |
| Business authorization | Backend verifies membership and permissions | A route value supplied by the client is context, not authorization proof. |
| Success responses | Return the resource/result directly | Do not add a global `ApiResponse<T>` envelope. |
| Error responses | ASP.NET Core `ProblemDetails` | Validation uses `ValidationProblemDetails`; include a trace ID. |
| Pagination | `page` and `pageSize` query parameters | Paginated collections contain `items`, `page`, `pageSize`, `totalCount`, and `totalPages`. |
| DTOs | Separate request and response DTOs | Never expose EF Core or domain entities from endpoints. |
| Date/time | UTC for absolute instants; business timezone for schedules | Preserve the business timezone when interpreting local working hours and recurring availability. |
| Money | Decimal amount plus ISO currency code | Never use floating-point types for monetary calculations. |
| Data architecture | One shared PostgreSQL database; modular monolith | Modules are separated by responsibility, not deployed as independent services. |
| Business workspace | A Business is an independent workspace | Business-owned operational records must be scoped to a business. |
| Membership | Users can belong to multiple businesses; businesses can have multiple owners | Authorization must evaluate the current user's membership in the requested business. |
| Staff | Staff login accounts are optional | A staff profile must not require a corresponding user account. |
| Customers | Business-specific customer records; optional global User link | Do not assume every customer has an authenticated account. |
| Guest booking | Supported | Public booking contracts must support customer details without requiring a login. |
| Appointment services | One appointment can contain multiple services | Appointment response contracts should represent the service lines, not a single service field only. |

These are binding architecture decisions. Any proposed change must be discussed and approved by the team, then reflected in this document and related architecture artifacts.

## 3. API design principles

All modules should apply the following principles.

1. **Consistency:** Use the same route structure, status-code meanings, DTO naming, error format, and pagination shape across modules.
2. **Resource-oriented design:** Model routes around resources such as services, appointments, staff, customers, and notifications.
3. **HTTP semantics:** Use methods and status codes according to their intended meaning. Do not use `POST` for every operation.
4. **Thin controllers:** Controllers handle HTTP concerns—binding, authentication context, calling an application use case, and translating the result to an HTTP response. They should not contain scheduling, pricing, membership, or other business rules.
5. **Clean Architecture boundaries:** Domain rules belong in the Domain layer; use-case orchestration and authorization/business workflows belong in the Application layer; persistence and external integrations belong in Infrastructure; HTTP concerns belong in the API/Presentation layer.
6. **Explicit contracts:** Every endpoint accepts purpose-specific request DTOs and returns response DTOs. Do not serialize persistence entities.
7. **Server-side trust:** Treat all client input as untrusted, including IDs, prices, totals, roles, ownership, appointment status, and availability selections.
8. **Business isolation:** A user must not access another business's records merely by changing a route ID or query parameter.
9. **Useful documentation:** Describe endpoint purpose, authorization, parameters, request schema, response schema, status codes, and error cases in OpenAPI.
10. **Maintainability:** Prefer straightforward patterns that all team members can understand and test. Avoid unnecessary abstraction and global wrappers.

## 4. URL structure, versioning, and naming conventions

### 4.1 Base route and versioning

All routes use URL versioning with the approved prefix:

```text
/api/v1/
```

Example:

```text
GET /api/v1/businesses/{businessId}/services
```

Do not create unversioned routes such as `/api/services` or introduce a second versioning mechanism through headers or query parameters. When a future breaking API contract is required, the team can introduce `/api/v2/` while maintaining an agreed compatibility period for v1.

### 4.2 Business-scoped route structure

Use this general structure for authenticated business operations:

```text
/api/v1/businesses/{businessId}/{resource}
```

Examples:

```text
/api/v1/businesses/{businessId}/services
/api/v1/businesses/{businessId}/appointments
/api/v1/businesses/{businessId}/staff
/api/v1/businesses/{businessId}/customers
/api/v1/businesses/{businessId}/notifications
```

Nested routes may be used when the parent-child relationship is meaningful and the parent is needed to identify the operation:

```text
/api/v1/businesses/{businessId}/appointments/{appointmentId}/reschedule
```

The backend must still verify that the referenced appointment belongs to the specified business. A valid appointment ID from another business must not be accepted under the current business route.

### 4.3 Public routes

Public booking routes do not require an authenticated business membership, but they must still identify the business and enforce public-booking rules. Examples:

```text
GET  /api/v1/public/businesses/by-slug/{slug}                  (proposed D10 slug resolution — confirmation pending)
GET  /api/v1/public/businesses/{businessId}/services
GET  /api/v1/public/businesses/{businessId}/staff
POST /api/v1/public/businesses/{businessId}/availability/query
POST /api/v1/public/businesses/{businessId}/appointments
```

- **Business slug rules (`D10`):** Business slugs are globally unique, case-insensitive, stored in lowercase (`a–z`, `0–9`, `-`; no leading, trailing, or consecutive hyphens), validated against reserved system route names (`admin`, `api`, `auth`, `login`, `register`, `settings`, `public`, `health`, `book`, `app`), and immutable in the MVP. *(Note: `GET /api/v1/public/businesses/by-slug/{slug}` is a proposed API contract from D10 implementation notes requiring endpoint confirmation, whereas `/api/v1/public/businesses/{businessId}/...` routes are defined in the feature inventory.)*
- Public endpoints must expose only information intended for public use. They must not return internal staff data, private customer details, internal notes, payment secrets, or administrative configuration.

### 4.4 Naming conventions

- Use lowercase plural nouns for collection resources: `services`, `appointments`, `staff`, `customers`.
- Use kebab-case for multiword route segments where needed: `business-hours`, `payment-methods`.
- Use `{camelCase}` route parameter names: `{businessId}`, `{appointmentId}`.
- Use query parameters in camelCase: `pageSize`, `startDate`, `sortBy`.
- Use nouns for resource routes. Use a clearly named action subresource for domain actions that are not ordinary CRUD updates, such as `/reschedule` or `/cancel`.
- Avoid verbs in ordinary collection paths, such as `/getServices` or `/createAppointment`.
- Use stable identifiers (normally UUIDs) in route parameters if that is the identifier strategy selected by the database/domain design. Do not assume sequential IDs are public identifiers.

## 5. HTTP methods and status codes

### 5.1 Method conventions

| Method | Intended use | Expected behaviour |
|---|---|---|
| `GET` | Retrieve a resource or collection | Safe; must not change server state. |
| `POST` | Create a resource or execute a domain operation | Usually not idempotent unless an explicit idempotency mechanism is agreed. |
| `PUT` | Replace/update the writable representation of a resource | Treat as a complete update of the fields defined by that request contract. |
| `PATCH` | Partially update a resource | Update only the fields explicitly supplied, using a documented patch format/contract. |
| `DELETE` | Delete or deactivate a resource | Define whether deletion is physical or logical; do not silently vary between modules. |

For actions such as rescheduling or cancelling an appointment, use a dedicated action route with `POST` when the operation represents a domain command and not a simple field replacement.

### 5.2 Status-code conventions

| Status | Use in Olgax Book |
|---|---|
| `200 OK` | Successful retrieval, update, or action returning a result. |
| `201 Created` | Resource created successfully. Include a `Location` header where a canonical resource URL is available. |
| `202 Accepted` | Work accepted for asynchronous processing, such as an integration operation that is not yet complete. Use only where the workflow is genuinely asynchronous. |
| `204 No Content` | Successful operation with no response body, commonly a delete where no representation is needed. |
| `400 Bad Request` | Malformed request or invalid request structure not represented as field validation. |
| `401 Unauthorized` | Authentication is missing, invalid, or expired. |
| `403 Forbidden` | The caller is authenticated but lacks permission for the requested operation. |
| `404 Not Found` | The resource does not exist or is not visible within the caller's authorized business scope. |
| `409 Conflict` | Request conflicts with current state, such as an unavailable appointment slot or a duplicate/conflicting operation. |
| `422 Unprocessable Content` | Optional convention for semantically invalid content if the team explicitly adopts it. Prefer consistent use of validation responses and do not mix arbitrarily with `400`. |
| `429 Too Many Requests` | Rate limit exceeded, especially relevant to public booking and verification endpoints. |
| `500 Internal Server Error` | Unexpected server failure. Return a safe ProblemDetails response without internal details. |
| `503 Service Unavailable` | A required service is temporarily unavailable and the API cannot complete the operation. |

Use the most specific appropriate status code. Do not return `200 OK` for failed operations, and do not expose internal exception details in status messages.

### 5.3 Representative service endpoints

The following examples illustrate the agreed route and method style. They are contract examples, not implemented endpoints.

| Operation | Method and route | Typical success |
|---|---|---|
| List services | `GET /api/v1/businesses/{businessId}/services` | `200 OK` |
| Create service | `POST /api/v1/businesses/{businessId}/services` | `201 Created` |
| Get service | `GET /api/v1/businesses/{businessId}/services/{serviceId}` | `200 OK` |
| Update service | `PUT /api/v1/businesses/{businessId}/services/{serviceId}` | `200 OK` |
| Partially update service | `PATCH /api/v1/businesses/{businessId}/services/{serviceId}` | `200 OK` |
| Delete service | `DELETE /api/v1/businesses/{businessId}/services/{serviceId}` | `204 No Content` |

A `PATCH` contract must use **explicit, purpose-built PATCH request DTOs** per `D8` (not JSON Merge Patch or EF Core entities): omitted fields remain unchanged, nullable fields can be explicitly cleared when supplied as `null` (using clear-field/optional wrapper semantics where needed), and the resulting state is validated before persisting.

### 5.4 Representative appointment endpoints

| Operation | Method and route | Typical success |
|---|---|---|
| List appointments | `GET /api/v1/businesses/{businessId}/appointments` | `200 OK` |
| Create appointment | `POST /api/v1/businesses/{businessId}/appointments` | `201 Created` |
| Retrieve appointment | `GET /api/v1/businesses/{businessId}/appointments/{appointmentId}` | `200 OK` |
| Reschedule appointment | `POST /api/v1/businesses/{businessId}/appointments/{appointmentId}/reschedule` | `200 OK` |
| Cancel appointment | `POST /api/v1/businesses/{businessId}/appointments/{appointmentId}/cancel` | `200 OK` or `204 No Content`, according to the agreed response contract |

The Application/Domain logic must verify slot availability, staff/service compatibility, business working hours, resource constraints, and appointment state. A controller must not implement these rules itself.

### 5.5 Representative public booking endpoints

| Operation | Method and route | Typical success |
|---|---|---|
| Resolve business by slug *(proposed — D10 implication)* | `GET /api/v1/public/businesses/by-slug/{slug}` | `200 OK` |
| List public services | `GET /api/v1/public/businesses/{businessId}/services` | `200 OK` |
| List public eligible staff | `GET /api/v1/public/businesses/{businessId}/staff` | `200 OK` |
| Query public multi-service availability (`D5`) | `POST /api/v1/public/businesses/{businessId}/availability/query` | `200 OK` |
| Create a guest or customer booking (`D5`, `D7`) | `POST /api/v1/public/businesses/{businessId}/appointments` | `201 Created` |

Public availability query example (`D5` sequential multi-service request):

```http
POST /api/v1/public/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/availability/query
Content-Type: application/json
```

```json
{
  "date": "2026-11-20",
  "services": [
    {
      "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
      "staffMemberId": "7b8c9d0e-2222-4333-8444-234567890bcd"
    },
    {
      "serviceId": "3b7c8d9e-2222-4333-8444-234567890bcd",
      "staffMemberId": null
    }
  ]
}
```

The server calculates sequential availability from authoritative business operating hours (`BusinessOperatingHours`), holidays (`BusinessHoliday`), staff schedules, service durations, and existing active appointments (`Business.TimeZone`). Availability query responses do not hold locks. During booking creation (`POST .../appointments`) and rescheduling (`D5`), the backend executes inside a PostgreSQL transaction, locks relevant `StaffMember` rows using `SELECT ... FOR UPDATE` in sorted ascending order, revalidates availability after acquiring the locks, persists a concrete `StaffMemberId` per line (physical DB nullability remains pending `Q4`), and returns **`409 Conflict`** only when post-lock revalidation confirms the slot is unavailable.

## 6. JSON and C# naming conventions

### 6.1 JSON

Use camelCase property names in JSON:

```json
{
  "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
  "displayName": "Initial Consultation",
  "durationMinutes": 45,
  "price": {
    "amount": 3500.00,
    "currency": "LKR"
  }
}
```

ASP.NET Core's configured JSON serializer should consistently emit camelCase. Do not manually rename individual properties without a documented reason.

### 6.2 C#

Use standard .NET naming conventions:

- Types, records, classes, enums, and public methods: `PascalCase`.
- Public properties: `PascalCase`.
- Local variables and method parameters: `camelCase`.
- Private fields: follow the team's selected .NET convention consistently (for example, `_camelCase`).
- Async methods: suffix with `Async`.
- Interfaces: prefix with `I`.
- Constants: `PascalCase` is preferred for consistency with .NET conventions.

Example C# DTO property `DurationMinutes` is serialized as JSON `durationMinutes` under the standard camelCase policy.

### 6.3 Boolean and enum values (`D4`, `D9`)

Use clear boolean names such as `isActive`, `isAvailable`, or `requiresDeposit`. Per finalised **`D4`** and **`D9`**, all API JSON enum values must serialize as **`camelCase` strings** (configure `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)` globally; never expose numeric enum ordinals in JSON). Keep API JSON wire values explicitly decoupled from PostgreSQL database storage choices (`Q2`, `Q9` remain pending physical schema approval):

- **Appointment status (`D4`):** `pending`, `confirmed`, `completed`, `cancelled`, `noShow`
- **Individual payment transaction status (`D4`):** `pending`, `succeeded`, `failed`, `cancelled`
- **Aggregate appointment payment status (`D4`):** `unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded` *(note: `failed` applies when attempts failed with zero succeeded funds; a failed attempt after a succeeded deposit stays `partiallyPaid`; refunded + new `pending` payment edge-case precedence remains pending `Q16`)*
- **Refund status (`D9`):** `pending`, `succeeded`, `failed`

**Frontend API-to-UI mapping (`D4`):** Frontend mappers translate `noShow` ↔ `"no-show"`, `partiallyPaid` ↔ `"partially-paid"`, and `partiallyRefunded` ↔ `"partially-refunded"` for Task 7 UI components (`AppointmentStatus.tsx`, `PaymentSummary.tsx`).

## 7. Shared DTO standards

### 7.1 Why DTOs are required

A Data Transfer Object (DTO) defines the data that crosses the API boundary. DTOs protect the internal Domain and persistence models from becoming accidental public contracts.

Do not return EF Core entities or Domain entities directly from controllers. Database entities may contain navigation properties, internal flags, audit fields, ownership fields, or relationships that should not be exposed. Direct entity serialization also couples frontend contracts to database refactoring.

### 7.2 DTO naming

Use explicit names that describe both the resource and the operation:

| Purpose | Naming pattern | Example |
|---|---|---|
| Create request | `Create{Resource}Request` | `CreateServiceRequest` |
| Update request | `Update{Resource}Request` | `UpdateServiceRequest` |
| Response | `{Resource}Response` | `ServiceResponse` |
| List item | `{Resource}ListItemResponse` when materially smaller | `AppointmentListItemResponse` |
| Action request | `{Action}{Resource}Request` | `RescheduleAppointmentRequest` |
| Nested response | `{Resource}{RelatedResource}Response` | `AppointmentServiceResponse` |

Avoid vague names such as `ServiceDto`, `DataModel`, `CommonRequest`, or reusing one DTO for create, update, and response.

### 7.3 DTO placement within Clean Architecture

Recommended responsibility boundaries:

```text
Presentation / API
  Controllers
  HTTP binding and status-code mapping
  API-specific request/response DTOs (or API contract project)

Application
  Use cases / commands / queries
  Application input/output models where needed
  Validation and authorization policies
  Mapping between API contracts and application models

Domain
  Entities, value objects, domain services, invariants
  No dependency on HTTP request/response DTOs

Infrastructure
  EF Core mappings, repositories, PostgreSQL access
  External provider implementations
```

The team should choose one consistent physical project layout. A practical approach is to keep HTTP-specific request and response contracts in the API/Contracts area, while Application use cases expose application models that do not depend on ASP.NET Core. If the team places DTO definitions in the Application project, they must still remain transport-neutral and must not reference HTTP framework types. Do not create circular dependencies.

### 7.4 Request DTO example — CreateServiceRequest

```csharp
public sealed record CreateServiceRequest(
    string Name,
    string? Description,
    int DurationMinutes,
    decimal PriceAmount,
    bool IsActive
);
```

Example JSON:

```json
{
  "name": "Initial Consultation",
  "description": "A 45-minute introductory consultation.",
  "durationMinutes": 45,
  "priceAmount": 3500.00,
  "isActive": true
}
```

The server obtains `BusinessId` from the route, derives currency from `Business.Currency` (`LKR` is the only enabled MVP currency in application configuration per `D6`), and derives the acting user from the authenticated principal. Do not accept a client-provided `BusinessId`, `OwnerUserId`, or creator identity in this request body.

### 7.5 Request DTO example — UpdateServiceRequest

```csharp
public sealed record UpdateServiceRequest(
    string Name,
    string? Description,
    int DurationMinutes,
    decimal PriceAmount,
    bool IsActive
);
```

Example JSON:

```json
{
  "name": "Extended Consultation",
  "description": "A 60-minute consultation.",
  "durationMinutes": 60,
  "priceAmount": 4500.00,
  "isActive": true
}
```

A `PUT` request represents the complete writable set defined by this DTO. Partial updates use dedicated explicit PATCH DTOs per `D8`.

### 7.6 Response DTO example — ServiceResponse (`D6` MoneyResponse)

```csharp
public sealed record ServiceResponse(
    Guid Id,
    string Name,
    string? Description,
    int DurationMinutes,
    MoneyResponse Price,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc
);
```

Example JSON:

```json
{
  "id": "2a6b7c8d-1111-4222-8333-123456789abc",
  "name": "Initial Consultation",
  "description": "A 45-minute introductory consultation.",
  "durationMinutes": 45,
  "price": {
    "amount": 3500.00,
    "currency": "LKR"
  },
  "isActive": true,
  "createdAtUtc": "2026-11-14T08:30:00Z",
  "updatedAtUtc": "2026-11-14T08:30:00Z"
}
```

The response includes only fields the relevant caller is allowed to see. For a public service response, define a separate public response contract if internal or administrative fields must be omitted.

### 7.7 Request DTO example — CreateAppointmentRequest (`D7` guest email rules)

```csharp
public sealed record CreateAppointmentRequest(
    IReadOnlyCollection<CreateAppointmentServiceRequest> Services,
    DateTimeOffset StartsAtUtc,
    CustomerBookingDetailsRequest Customer,
    string? CustomerNote
);

public sealed record CreateAppointmentServiceRequest(
    Guid ServiceId,
    Guid? StaffMemberId
);

// On public self-service booking (M2-F03), Email is required;
// on internal staff-created bookings (M2-F04) and customer CRUD (M3-F07), Email is optional (string? Email).
public sealed record CustomerBookingDetailsRequest(
    string FullName,
    string? Email,
    string? PhoneNumber
);
```

Example JSON:

```json
{
  "services": [
    {
      "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
      "staffMemberId": "7b8c9d0e-2222-4333-8444-234567890bcd"
    },
    {
      "serviceId": "3b7c8d9e-2222-4333-8444-234567890bcd",
      "staffMemberId": null
    }
  ],
  "startsAtUtc": "2026-11-20T04:00:00Z",
  "customer": {
    "fullName": "Nimal Perera",
    "email": "nimal@example.com",
    "phoneNumber": "+94771234567"
  },
  "customerNote": "Please call if there are changes."
}
```

This is an illustrative contract. Per **`D7`**, public self-service booking (`M2-F03`) validates `customer.email` as required, whereas internal staff-created bookings (`M2-F04`) permit `email: null`. Emails are trimmed and lowercased (`NormalizedEmail`) across all write/lookup paths; when a non-null normalized email matches an existing `BusinessCustomer` in the business, the server reuses that profile **without overwriting** existing `FullName` or `Phone`. Per **`D5`**, the server checks availability transactionally under sorted `StaffMember` `SELECT ... FOR UPDATE` locks, calculates authoritative snapshots and duration, and persists the booking.

### 7.8 Response DTO example — AppointmentServiceResponse (`D6` MoneyResponse)

```csharp
public sealed record AppointmentServiceResponse(
    Guid ServiceId,
    string ServiceName,
    int DurationMinutes,
    MoneyResponse UnitPrice,
    Guid StaffMemberId
);
```

*(Note: Per `D5`, concrete staff allocation is persisted at booking; whether the DB column permits `null` for edge cases remains pending `Q4`.)* The appointment's service lines preserve the booking-time service name, duration, and price snapshot (inheriting `Appointment.Currency` per `D6`), even if the catalogue changes later.

### 7.9 Response DTO example — AppointmentResponse (`D4` camelCase + `D6` MoneyResponse)

```csharp
public sealed record AppointmentResponse(
    Guid Id,
    Guid BusinessId,
    string Status,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string BusinessTimeZoneId,
    string CustomerName,
    string? CustomerEmail,
    string? CustomerPhoneNumber,
    IReadOnlyCollection<AppointmentServiceResponse> Services,
    MoneyResponse TotalAmount,
    DateTimeOffset CreatedAtUtc
);
```

Example JSON:

```json
{
  "id": "8c9d0e1f-3333-4444-8555-345678901cde",
  "businessId": "6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20",
  "status": "confirmed",
  "startsAtUtc": "2026-11-20T04:00:00Z",
  "endsAtUtc": "2026-11-20T05:30:00Z",
  "businessTimeZoneId": "Asia/Colombo",
  "customerName": "Nimal Perera",
  "customerEmail": "nimal@example.com",
  "customerPhoneNumber": "+94771234567",
  "services": [
    {
      "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
      "serviceName": "Initial Consultation",
      "durationMinutes": 45,
      "unitPrice": {
        "amount": 3500.00,
        "currency": "LKR"
      },
      "staffMemberId": "7c8d9e0f-3333-4444-8555-345678901def"
    },
    {
      "serviceId": "3b7c8d9e-2222-4333-8444-234567890bcd",
      "serviceName": "Follow-up Session",
      "durationMinutes": 45,
      "unitPrice": {
        "amount": 2500.00,
        "currency": "LKR"
      },
      "staffMemberId": "9d0e1f2a-4444-5555-8666-456789012ghi"
    }
  ],
  "totalAmount": {
    "amount": 6000.00,
    "currency": "LKR"
  },
  "createdAtUtc": "2026-11-14T08:45:00Z"
}
```

A response may be tailored to the caller's permissions. For example, public booking confirmation should not expose internal administrative fields. Use a separate public response DTO rather than returning an administrative response and relying on the frontend to hide fields.

### 7.10 Input safety and over-posting prevention

- Accept only fields required for the operation.
- Never bind request JSON directly to an EF Core entity or Domain entity.
- Do not allow clients to set `BusinessId`, `OwnerUserId`, `CreatedByUserId`, membership roles, payment verification state, appointment status, calculated totals, or audit timestamps unless a specific authorized use case explicitly permits the action.
- Derive the acting user from the authenticated principal.
- Derive business context from the route, then verify membership and permission server-side.
- Resolve service prices, durations, staff eligibility, and availability from trusted server-side data.
- Use separate DTOs for public, customer, staff, and administrator views when their data visibility differs.
- Validate IDs against the current business scope before using them.
- Avoid returning sensitive data such as password hashes, token values, provider secrets, or internal notes to unauthorized callers.

## 8. Standard success response conventions

The approved convention is to return the resource or result directly. Do not wrap every response in a global `ApiResponse<T>` object.

Successful `GET` example:

```http
HTTP/1.1 200 OK
Content-Type: application/json
```

```json
{
  "id": "2a6b7c8d-1111-4222-8333-123456789abc",
  "name": "Initial Consultation",
  "durationMinutes": 45,
  "price": {
    "amount": 3500.00,
    "currency": "LKR"
  },
  "isActive": true
}
```

Successful creation example:

```http
HTTP/1.1 201 Created
Location: /api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/services/2a6b7c8d-1111-4222-8333-123456789abc
Content-Type: application/json
```

The response body is the created `ServiceResponse`, not an additional wrapper.

Successful deletion may return:

```http
HTTP/1.1 204 No Content
```

with no response body.

Do not add inconsistent module-specific wrappers such as `{ "success": true, "data": ... }` or `{ "status": "ok", "result": ... }`. A resource may naturally contain a property named `data`, but that is not a global envelope.

## 9. Error response conventions using ProblemDetails

### 9.1 Standard format

Use ASP.NET Core `ProblemDetails` for API errors. Use `ValidationProblemDetails` for request validation failures. Include a `traceId` extension so a reported error can be correlated with server logs.

Example:

```json
{
  "type": "https://httpstatuses.com/404",
  "title": "Not Found",
  "status": 404,
  "detail": "The requested service could not be found.",
  "instance": "/api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/services/2a6b7c8d-1111-4222-8333-123456789abc",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

The exact `type` URI strategy can be standardized by the team. It must be stable and meaningful if used. Do not include stack traces, SQL statements, connection strings, secrets, raw exception messages, or internal infrastructure details.

### 9.2 Validation error example

HTTP status: `400 Bad Request` (recommended consistent ASP.NET Core validation convention).

```json
{
  "type": "https://httpstatuses.com/400",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "Please correct the highlighted fields and try again.",
  "instance": "/api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/services",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00",
  "errors": {
    "name": [
      "The service name is required."
    ],
    "durationMinutes": [
      "Duration must be greater than zero."
    ],
    "priceAmount": [
      "Price cannot be negative."
    ]
  }
}
```

### 9.3 Unauthorized example

HTTP status: `401 Unauthorized`.

```json
{
  "type": "https://httpstatuses.com/401",
  "title": "Unauthorized",
  "status": 401,
  "detail": "Authentication is required to access this resource.",
  "instance": "/api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/appointments",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

### 9.4 Forbidden example

HTTP status: `403 Forbidden`.

```json
{
  "type": "https://httpstatuses.com/403",
  "title": "Forbidden",
  "status": 403,
  "detail": "You do not have permission to manage services for this business.",
  "instance": "/api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/services",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

### 9.5 Not found example

HTTP status: `404 Not Found`.

```json
{
  "type": "https://httpstatuses.com/404",
  "title": "Not Found",
  "status": 404,
  "detail": "The requested appointment was not found.",
  "instance": "/api/v1/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/appointments/8c9d0e1f-3333-4444-8555-345678901cde",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

Per **`D8`**, return **`403 Forbidden`** when an authenticated user lacks active business membership or required permission for a known business, and return **`404 Not Found`** when a requested child resource does not exist within the authorized business scope (including when the ID belongs to another business) so cross-tenant resource existence is never leaked.

### 9.6 Appointment scheduling conflict example

HTTP status: `409 Conflict`.

```json
{
  "type": "https://httpstatuses.com/409",
  "title": "Appointment conflict",
  "status": 409,
  "detail": "The selected time slot is no longer available. Please choose another time.",
  "instance": "/api/v1/public/businesses/6e1f7c3a-1d2b-4a51-8c4f-91c12d8a7f20/appointments",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00"
}
```

A conflict response should provide a safe, actionable message. It may include a documented extension such as `code: "APPOINTMENT_SLOT_UNAVAILABLE"` if the team adopts stable machine-readable error codes. Do not expose other customers' appointment details.

## 10. Validation conventions

Validation should occur at more than one level, with each level responsible for the checks it can reliably perform.

### 10.1 API/request validation

Validate request shape and simple constraints, including:

- Required fields and string lengths.
- Email and phone input formats where applicable.
- Positive service duration.
- Non-negative monetary amount.
- Valid currency code format.
- Valid date/time representation.
- Non-empty service selection for appointment creation.
- Maximum collection sizes where appropriate.
- Valid pagination bounds.

Use the project's selected validation approach consistently (for example, data annotations or a validation library). The specific library is an implementation choice and is not approved by this document.

### 10.2 Application and Domain validation

The Application/Domain layers must validate business rules that cannot be trusted to the client or a simple DTO validator:

- The service belongs to the route's business and is active/bookable.
- The selected staff member belongs to the business and can perform the selected services.
- The appointment is within valid business operating hours.
- Staff leave, existing appointments, and required resources do not conflict.
- The appointment can transition from its current state to the requested state.
- The business membership has the required permission.
- The customer record is associated with the correct business.
- The server-calculated amount and duration match authoritative business data.

### 10.3 Validation response consistency

- Return `ValidationProblemDetails` for request validation failures.
- Use field/property names that correspond to JSON camelCase names where practical.
- Return all safely discoverable field errors in one response.
- Do not return a successful response when validation fails.
- Keep error messages understandable to frontend developers and users.
- Do not use validation errors to disclose sensitive records or another business's data.

## 11. Pagination, filtering, and sorting standards

### 11.1 Pagination query parameters

Paginated collection endpoints use:

- `page`: 1-based page number; default `1`.
- `pageSize`: number of items per page; choose a documented default and maximum.

Recommended initial defaults are `page=1`, `pageSize=20`, and a maximum `pageSize=100`. These numeric defaults are recommendations for team agreement, not an already approved product requirement. The server must validate or clamp invalid values consistently; do not allow unbounded collection retrieval for large datasets.

### 11.2 Standard paginated response

All paginated collection responses use an `items` array and the following metadata:

```json
{
  "items": [
    {
      "id": "2a6b7c8d-1111-4222-8333-123456789abc",
      "name": "Initial Consultation",
      "durationMinutes": 45,
      "price": {
        "amount": 3500.00,
        "currency": "LKR"
      },
      "isActive": true
    },
    {
      "id": "3b7c8d9e-2222-4333-8444-234567890bcd",
      "name": "Follow-up Session",
      "durationMinutes": 45,
      "price": {
        "amount": 2500.00,
        "currency": "LKR"
      },
      "isActive": true
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 2,
  "totalPages": 1
}
```

This is the standard pagination shape. Do not replace `items` with `data`, and do not omit the metadata fields from one module without an agreed exception.

### 11.3 Filtering

Use descriptive query parameters, for example:

```text
GET /api/v1/businesses/{businessId}/appointments
    ?page=1
    &pageSize=20
    &status=confirmed
    &startDate=2026-11-01
    &endDate=2026-11-30
    &staffMemberId={staffMemberId}
```

Rules:

- Document each supported filter and its accepted values.
- Validate date ranges (`startDate` must not be after `endDate`).
- Apply business scope before returning results.
- Do not accept arbitrary SQL fragments or unvalidated property names.
- Define whether filters are combined with AND or OR; AND is the recommended default for independent filters.

### 11.4 Sorting

Use a consistent pattern such as `sortBy` and `sortDirection`:

```text
?sortBy=startsAtUtc&sortDirection=asc
```

Only allow an explicit server-side whitelist of sortable fields. The server should apply a deterministic secondary sort (for example, by ID) to avoid records shifting unpredictably between pages when primary sort values are equal. The team must agree the allowed fields per endpoint.

## 12. Authentication and authorization conventions

Authentication establishes who the caller is. Authorization determines what that authenticated caller may do.

- **Authentication strategy (`D1`):** Use ASP.NET Core Identity for user management and password hashing, **15-minute JWT bearer access tokens** held in frontend memory (never in `localStorage` or `sessionStorage`), and **7-day refresh tokens** stored hashed in PostgreSQL and delivered in a `Secure`, `HttpOnly` cookie with atomic rotation on use (plus reuse revocation) and revocation on logout.
- **Role & permission model (`D2`):** Enforce named policies (`Owner`, `Admin`, `Staff`) via `SF-03`: only `Owner` may transfer ownership or remove/demote an `Owner` (last-owner safeguard); `Admin` manages ordinary memberships (`Admin`/`Staff`) and refunds (`M4-F06`); `Staff` accesses only assigned appointments and linked customer data required for those appointments (cannot browse unrelated customers or record/refund payments); revoked memberships immediately lose access including through active sessions.
- Protected business-management endpoints require a valid authenticated identity.
- The backend obtains the user identifier (`ICurrentUser`) strictly from the validated authentication principal, not from a request-body field.
- Authorization is evaluated for every protected operation, not only when the user selects a business in the frontend.
- Use explicit permission/policy checks for actions such as viewing appointments, managing services, managing staff, recording/refunding payments, managing members, and administering a business.
- Apply least privilege: grant only the permissions required for the operation.
- Public booking endpoints are explicitly anonymous only where intended; they still require input validation, rate limiting, abuse protection, and business-level public-booking checks.
- Never treat a hidden button, disabled frontend control, or client-side route guard as security enforcement.
- Do not log passwords, access tokens, refresh tokens, payment credentials, or sensitive customer details.

## 13. Business membership and multi-business isolation

### 13.1 Required authorization flow

For a request such as:

```http
GET /api/v1/businesses/{businessId}/appointments
Authorization: Bearer <access-token>
```

the backend performs the following checks (`D2`, `D8`):

1. Authenticate the request and validate the JWT access token.
2. Read the authenticated user's `UserId` from the server-validated principal.
3. Parse and validate the `businessId` route value.
4. Load and verify a live **active** `BusinessMembership` connecting that user to that business (checked against storage/cache so revoked memberships lose access immediately, not relying on unexpired JWT claims alone). If absent/inactive, return **`403 Forbidden`** (`D8`).
5. Evaluate whether that membership role grants the required permission policy (`403 Forbidden` if denied, `D2`).
6. Scope all business-owned data access to the same `businessId` (and filter to assigned appointments/customers for `Staff` callers per `D2`).
7. If an appointment, service, staff member, customer, payment, or refund ID is supplied, verify that record belongs to the authorized business (`404 Not Found` if missing or owned by another business, `D8`).
8. Execute the use case and return only fields visible to the caller.

Illustrative pseudocode:

```csharp
var userId = currentUser.UserId;
var membership = await membershipRepository
    .GetActiveMembershipAsync(userId, businessId, cancellationToken);

if (membership is null)
{
    return Forbid(); // 403 Forbidden per D8
}

if (!authorizationService.CanAccessAppointments(membership))
{
    return Forbid(); // 403 Forbidden per D2
}

var appointment = await appointmentRepository
    .GetByIdAsync(businessId, appointmentId, cancellationToken); // 404 Not Found if cross-tenant or absent per D8
```

This is explanatory pseudocode, not a required implementation or an instruction to use a particular repository design.

### 13.2 BusinessId is context, not proof

A frontend-supplied `BusinessId` identifies the workspace the user intends to operate in. It does not prove that the user owns or belongs to that business. The backend must independently verify membership and permission.

Do not trust:

- `BusinessId` sent only in a request body.
- A role name supplied by the frontend.
- A user ID supplied by the frontend as the acting user.
- A business ID stored in local storage or frontend state.
- The fact that the user could previously access a different business.

### 13.3 Data isolation rules

- Every business-specific operational query must be scoped by `BusinessId`.
- Create operations must assign the business from the authorized route/context, not from arbitrary request-body input.
- Update and delete operations must include the business scope in resource lookup.
- Related IDs must be checked for same-business ownership before linking them.
- Background jobs and integration callbacks must retain and validate business context.
- Database constraints and indexes should support business-scoped integrity where appropriate.
- Tests must attempt cross-business reads, updates, deletes, and relationship injection.

A shared PostgreSQL database does not remove the need for strict logical isolation. The modular monolith must enforce business boundaries in every relevant use case.

### 13.4 Ownership and membership model implications

The architecture supports multiple users per business and multiple owners per business. Do not model a business as having exactly one owner unless the team formally changes the approved domain model. Staff profiles may exist without login accounts, and customer records are business-specific with optional links to global user accounts. Endpoint authorization and DTO design must respect these distinctions.

## 14. Date, time, and timezone conventions

### 14.1 Absolute instants

Represent absolute timestamps using ISO 8601/RFC 3339 strings with an explicit UTC offset, preferably the `Z` suffix for UTC:

```json
{
  "startsAtUtc": "2026-11-20T04:00:00Z",
  "createdAtUtc": "2026-11-14T08:30:00Z"
}
```

Use `DateTimeOffset` in C# for API-level absolute instants where practical. Normalize and persist instants in UTC. Do not send ambiguous timestamps without an offset.

### 14.2 Business schedules and local time

Working hours, opening hours, staff shifts, leave windows, and recurring availability are business-local concepts. Store/associate the business's IANA timezone identifier and interpret local schedule rules using that timezone.

Example:

- Business timezone: `Asia/Colombo`
- Local appointment start: `2026-11-20 09:30` in `Asia/Colombo`
- UTC equivalent: `2026-11-20T04:00:00Z`

Sri Lanka is UTC+05:30, so 09:30 local corresponds to 04:00 UTC. The API should return the UTC instant and, where useful to the caller, the business timezone identifier. The frontend can format the instant for display in the business timezone or the user's chosen display timezone.

### 14.3 Date-only values

Use `YYYY-MM-DD` for calendar dates that are not instants, such as an availability query date or a business holiday date:

```text
?date=2026-11-20
```

Do not convert a date-only value into UTC midnight without a domain reason. A date-only business schedule must be interpreted in the business timezone.

### 14.4 Recurring availability and daylight-saving considerations

Persist recurring schedule rules as local-time rules plus a timezone identifier, rather than storing a fixed UTC offset. This avoids incorrect future schedules in regions that observe daylight saving changes. Even though `Asia/Colombo` currently uses UTC+05:30, the platform supports businesses in other timezones.

### 14.5 Rescheduling

A reschedule request should identify the intended new instant unambiguously:

```json
{
  "newStartsAtUtc": "2026-11-21T05:00:00Z",
  "reason": "Customer requested a later time."
}
```

The server recalculates the end time and checks availability using authoritative service durations and business scheduling rules. Do not accept a client-calculated end time as authoritative.

## 15. Money and currency conventions

### 15.1 Representation

Use decimal monetary values and an ISO 4217 currency code. Do not use `float`, `double`, or JavaScript binary floating-point arithmetic as the authoritative representation for monetary calculations.

C# example:

```csharp
public sealed record MoneyResponse(
    decimal Amount,
    string Currency
);
```

JSON example:

```json
{
  "amount": 3500.00,
  "currency": "LKR"
}
```

Standardize on the canonical nested **`MoneyResponse` (`{ amount, currency }`)** across **all API response DTOs** per **`D6`** (superseding earlier flat `*Amount` + `currency` response examples). Keep database columns currency-aware (`CHAR(3)`/`VARCHAR(3)` ISO 4217 snapshots on `Business`, `Appointment`, and `Payment`), while restricting enabled MVP currency validation/configuration to **`LKR` only** (`D6`).

### 15.2 Server-side calculation

- The server retrieves current service prices from trusted business data.
- The server calculates appointment totals and any applicable fees/discounts.
- The client must not be trusted to submit the final payable amount.
- Payment callbacks must be verified with the provider before changing payment state.
- Use an agreed decimal precision (`decimal` / `numeric(12,2)`) and rounding policy.
- Validate currency codes against supported ISO 4217 codes (`LKR` only in MVP application config per `D6`).
- Do not add or compare monetary values with different currencies without an explicit conversion rule.

### 15.3 LKR example (`D6` MoneyResponse)

For two appointment services:

- Initial Consultation: LKR 3,500.00
- Follow-up Session: LKR 2,500.00
- Server-calculated total: LKR 6,000.00

```json
{
  "services": [
    {
      "serviceId": "2a6b7c8d-1111-4222-8333-123456789abc",
      "unitPrice": {
        "amount": 3500.00,
        "currency": "LKR"
      }
    },
    {
      "serviceId": "3b7c8d9e-2222-4333-8444-234567890bcd",
      "unitPrice": {
        "amount": 2500.00,
        "currency": "LKR"
      }
    }
  ],
  "totalAmount": {
    "amount": 6000.00,
    "currency": "LKR"
  }
}
```

The values returned by the API are authoritative server-calculated values. Frontend display formatting is not a substitute for backend monetary validation.

## 16. Module-wise API endpoint ownership

The module owner is responsible for the initial endpoint design and implementation within that module, including request/response contracts, validation, authorization integration, OpenAPI descriptions, and tests. Shared conventions in this document apply to all modules.

| Module | Owner | Main API responsibility | Approved MVP Route Families |
|---|---|---|---|
| Module 1 — Platform, Authentication & User Management | Mohamed H | Authentication-related workflows, user profile, business workspace, invitations, and membership management | `/api/v1/auth/...`, `/api/v1/users/...`, `/api/v1/businesses/...`, `/api/v1/businesses/{businessId}/members/...`, `/api/v1/invitations/accept` |
| Module 2 — Booking Engine & Appointment Management | Aakil MPM | Multi-service availability, booking creation, appointment details, status transitions, rescheduling, and cancellation | `/api/v1/businesses/{businessId}/appointments/...`, `/api/v1/businesses/{businessId}/availability/query`, `/api/v1/public/businesses/{businessId}/availability/query`, `/api/v1/public/businesses/{businessId}/appointments` *(plus proposed `GET /api/v1/public/businesses/by-slug/{slug}` confirmation pending)* |
| Module 3 — Services, Staff & Resource Management | Gonamadawaththa PM | Service catalogue, staff profiles (login optional), skills, staff schedules/exceptions, and business customer records | `/api/v1/businesses/{businessId}/services/...`, `/staff/...`, `/customers/...`, `/api/v1/public/businesses/{businessId}/services`, `/api/v1/public/businesses/{businessId}/staff` *(Post-MVP: `/resources/...`)* |
| Module 4 — Notifications, Payments & External Integrations | Munasingha LALK | Email notification logs/resends, manual payment/deposit recording, aggregate summaries, and dedicated `Refund` recording (`D9`) | `/api/v1/businesses/{businessId}/notifications/...`, `/payments/...`, `/payments/{paymentId}/refund`, `/appointments/{appointmentId}/payment-summary` *(Post-MVP: `/integrations/...`, `/webhooks/...`)* |
| Module 5 — Dashboard, Analytics & Business Administration | Dissanayaka DMDS | Business overview, revenue/service/staff analytics, operational settings, weekly operating hours & holidays (`D3`), and audit logs | `/api/v1/businesses/{businessId}/dashboard/...`, `/analytics/...`, `/settings`, `/business-hours`, `/holidays`, `/audit-logs` *(Post-MVP: `/reports/...`)* |

### 16.1 Cross-module coordination

- Module owners must agree on shared identifiers, status values, error codes, and DTO fields before consuming another module's contract.
- A module must not query another module's private tables directly from its controller. Use agreed Application-level interfaces/use cases or shared domain contracts according to the team's modular-monolith boundaries.
- Appointment creation depends on service, staff, resource, customer, and scheduling information. The Booking module must coordinate with the relevant module owners on the application-level contract.
- Notification and payment operations should be triggered through explicit application workflows/events rather than hidden side effects inside controllers.
- Dashboard queries must respect the same business authorization and isolation rules as operational endpoints.
- Changes to a shared contract require communication with affected module owners and updates to OpenAPI documentation and frontend integration notes.

## 17. OpenAPI documentation and frontend integration

### 17.1 OpenAPI requirements

The API should publish an OpenAPI document for the versioned API. Each endpoint should document:

- Summary and purpose.
- HTTP method and complete route.
- Authentication requirement.
- Required business permission, where applicable.
- Route and query parameters.
- Request DTO schema and example.
- Success response schema and status code.
- Possible ProblemDetails/ValidationProblemDetails responses.
- Pagination, filtering, and sorting behaviour.
- Date/time timezone expectations.
- Whether the endpoint is public or business-authenticated.

Use the OpenAPI document as the shared source of truth for frontend integration. Do not let frontend assumptions become undocumented backend contracts.

### 17.2 Frontend integration conventions

- Keep API base URL configuration environment-specific; do not hardcode deployment hostnames throughout components.
- Keep API calls in a shared API-client/service layer rather than scattering raw `fetch` calls across UI components.
- Define TypeScript request and response types that match the published API contract.
- Do not duplicate server-side business rules in the frontend as a security mechanism. Frontend validation is for usability; backend validation remains authoritative.
- Handle `401`, `403`, `404`, `409`, and `ValidationProblemDetails` distinctly.
- Display field validation errors next to the corresponding form fields where possible.
- Display a clear rescheduling/availability conflict message and allow the user to refresh available slots.
- Treat timestamps as instants and format them using the correct business timezone for business schedules.
- Treat money as decimal values plus currency code; use appropriate locale-aware formatting for display.
- Handle pagination metadata rather than assuming the first page contains all records.
- Avoid relying on undocumented response fields.

### 17.3 Example frontend error handling expectation

A frontend API client should be able to read the standard ProblemDetails fields (`title`, `status`, `detail`, `traceId`) and the `errors` dictionary when present. It should not parse internal exception messages or depend on a module-specific custom error wrapper.

## 18. Implementation checklist for all developers

Use this checklist during implementation and code review. It does not authorize starting implementation as part of this documentation task.

### API contract

- [ ] Every endpoint uses `/api/v1/`.
- [ ] Business-scoped routes include `{businessId}`.
- [ ] Route names use consistent resource-oriented naming.
- [ ] HTTP methods and status codes match the operation.
- [ ] Public and authenticated endpoints are clearly distinguished.

### Clean Architecture and DTOs

- [ ] Controllers remain thin and delegate to Application use cases.
- [ ] Domain rules are in Domain/Application, not controllers or React components.
- [ ] Request and response DTOs are separate and purpose-specific.
- [ ] No EF Core or Domain entity is returned directly.
- [ ] DTOs expose only fields required by the caller.
- [ ] No circular project dependencies are introduced.

### Security and isolation

- [ ] Authenticated user identity comes from the validated principal.
- [ ] Business membership and required permission are checked server-side.
- [ ] Every business-owned query is scoped by `BusinessId`.
- [ ] Related IDs are verified to belong to the same business.
- [ ] Client-supplied prices, totals, roles, ownership, and statuses are not trusted.
- [ ] Public endpoints expose only public information and have suitable abuse protection.
- [ ] Sensitive values are not logged or returned.

### Validation and errors

- [ ] Request shape and field constraints are validated.
- [ ] Domain/business invariants are checked server-side.
- [ ] Errors use ProblemDetails/ValidationProblemDetails consistently.
- [ ] Error responses include a trace ID.
- [ ] No stack traces, SQL details, secrets, or raw internal exceptions are exposed.
- [ ] Conflict cases use an appropriate `409` response where applicable.

### Data conventions

- [ ] JSON uses camelCase; C# uses standard PascalCase type/property naming.
- [ ] Timestamps represent UTC instants with explicit offsets.
- [ ] Business schedules use the business timezone identifier.
- [ ] Money uses `decimal` and an ISO currency code.
- [ ] Collection endpoints use the agreed pagination shape.
- [ ] Filters and sortable fields are documented and validated.

### Testing and documentation

- [ ] OpenAPI descriptions and examples are maintained.
- [ ] Positive and negative authorization cases are tested.
- [ ] Cross-business access attempts are tested.
- [ ] Validation, not-found, conflict, and unexpected-error cases are tested.
- [ ] Pagination/filter/sort behaviour is tested.
- [ ] Frontend TypeScript contracts match the API contract.
- [ ] Contract changes are communicated to affected module owners.

## 19. Remaining decisions requiring team agreement

The following items are intentionally not presented as approved decisions. The team should agree on them before or during implementation and record the result in this document or a linked architecture decision record.

| Topic | Decision required | Suggested starting point |
|---|---|---|
| Public slug route confirmation | Exact route path (`GET /api/v1/public/businesses/by-slug/{slug}` proposed from D10) and response DTO shape | Confirm `/api/v1/public/businesses/by-slug/{slug}` under M1/M2 public contract |
| Payment aggregate edge case (`Q16`) | Precedence when all settled funds are refunded while a new `Pending` payment is in flight; confirm `totalAmount = 0` no-attempts → `paid` | Return `pending` when `netPaid == 0 && hasPendingPayment` (`refunded` only when `!hasPendingPayment`) |
| Membership lifecycle (`Q3`, `Q14`) | Whether `BusinessMemberships.Status = Invited` is removed in favor of `BusinessInvitations` as sole invitation state | Use `BusinessInvitations` as single source of truth |
| Identifier format | UUID generation strategy (`Guid.CreateVersion7()` vs `NewGuid()`) | Use consistent UUIDs aligned with approved physical schema |
| DTO physical placement | API Contracts project vs. transport-neutral Application models | Keep HTTP-specific contracts at the API boundary and prevent Domain dependencies on HTTP |
| Validation library | Data annotations vs. custom/library validators | Choose one shared approach and keep business rules in Application/Domain |
| Pagination defaults | Default and maximum `pageSize`; out-of-range page behaviour | Start with `page=1`, `pageSize=20`, max `100`, then confirm with the team |
| Sorting | Allowed fields and default ordering per collection | Whitelist sort fields and apply deterministic secondary sort by `Id` |
| Filtering | Common date/status filter names and inclusive/exclusive date boundaries | Standardize query parameter names and document semantics |
| Error type URIs | Stable `type` URI strategy and machine-readable error codes | Define stable error codes for important domain conflicts (e.g. `409 Conflict`) |
| Appointment status lifecycle | Exact transition matrix and permitted roles (`Staff` on assigned bookings only per `D2`) | Maintain one shared state-transition model in Domain/Application |
| Appointment cancellation | Optional reason, cancellation window enforcement rules, and response body | Align with `BusinessSetting` policy keys (`M5-F04`) |
| Refund reason requirement (`Q11`) & payment reservation (`Q15`) | Whether `Reason` is required in refund requests and whether `Pending` payments reserve against `TotalAmount` | Confirm `Q11` and `Q15` during physical schema & contract review |
| Idempotency | Whether booking/payment creation uses client idempotency keys | Consider idempotency keys where duplicate submission retries are likely |
| Rate limiting | Numeric thresholds for auth, public booking, and availability endpoints | Define per-IP/route limits and `429` `ProblemDetails` responses |
| API compatibility | Deprecation and support policy for future API versions | Document a version lifecycle before v2 is needed |
| OpenAPI publication | Development-only vs. staging exposure | Keep production exposure aligned with security requirements |
| Audit logging | Exact audited event payload schema (`Metadata`) and retention | Capture `D2`/`D9`/`M5-F06` security events without storing secrets |

Until these are agreed, developers should not independently introduce conflicting conventions in their modules. Raise the question with the relevant module owners and record the decision.

## 20. Approval and change history

### 20.1 Approval

This document is prepared as Task 6 architecture documentation for review by Dark Devs (Group IT 14). The decisions in Section 2 are recorded as previously approved project decisions. The remaining recommendations and open decisions require team review.

| Role | Name | Review status | Date |
|---|---|---|---|
| Module 1 owner | Mohamed H | Pending team review | — |
| Module 2 owner | Aakil MPM | Pending team review | — |
| Module 3 owner | Gonamadawaththa PM | Pending team review | — |
| Module 4 owner | Munasingha LALK | Pending team review | — |
| Module 5 owner | Dissanayaka DMDS | Pending team review | — |
| Project team | Dark Devs (Group IT 14) | Pending approval | — |

### 20.2 Change history

| Version | Date | Author | Description |
|---|---|---|---|
| 0.1 | 2026-11-14 | Dark Devs (Group IT 14) | Initial Task 6 API conventions and DTO standards draft based on approved architecture decisions. |

### 20.3 Change control

Any change to an approved decision must be discussed by the team before implementation. Update this document, record the reason and impact, notify affected module owners, and update related OpenAPI contracts, frontend types, tests, and architecture records. A module owner must not unilaterally change a shared API convention.

---

**End of document — Task 6: API Conventions and DTO Standards**

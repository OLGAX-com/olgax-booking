# Olgax Book — Backend & Database Complete Technical Guide and Supervisor Preparation

**Project:** Olgax Book — Open-Source, Self-Hostable Appointment Booking Management System  
**Team:** Dark Devs — Group IT 14 (University of Moratuwa, IN2901 Software Development Project)  
**Repository:** `olgax-booking`  
**Audience:** All five Dark Devs developers (second-year undergraduate IT level) preparing for feature implementation and supervisor viva defense.  
**Scope:** Educational & code-understanding guide verified line-by-line against every source file in `backend/`, `compose.yaml`, `.env.example`, and `docs/architecture/`.

---

## Status Legend (Read This First!)

During a supervisor viva, **never claim a planned feature is already coded just because its database table exists**. Throughout this guide, every capability is labeled with one of five exact statuses:

| Status Tag | Meaning in Our Actual Repository |
|---|---|
| **`[Implemented]`** | Working code exists in `backend/src/` today (part of the **CP-0 Shared Foundation**). |
| **`[Partially implemented]`** | Core foundation exists, but specific acceptance criteria remain pending (e.g., global rate limiting exists, while `/auth/*` and `/public/*` policies are pending). |
| **`[Database structure only]`** | C# Domain entity, EF Core configuration, `DbSet`, and `001_PlatformBaseline` table/constraints exist, **but no API controllers, application services, or business logic exist yet**. |
| **`[Planned]`** | Specified in `docs/architecture/` and tracked in Plane (`OLGAXBOOK`), to be built in upcoming feature waves. |
| **`[Not implemented]`** | Not yet present in the codebase at all (e.g., JWT authentication middleware, xUnit test projects, Mailpit container). |

> **Shared Foundation vs. Future Feature Work:** Everything currently in `backend/src/` was built as **CP-0 Shared Foundation** (solution setup, 26-table database model + baseline migration, shared DTO contracts, global error handling, CORS, global rate limiting, OpenAPI JSON, and `/api/health`). All business endpoints (`/api/v1/*`) across Modules 1–5 belong to **future feature implementation**.

---

## PART A — Overall Backend Architecture

### 1. How Our Backend Works (Simple Explanation)

Think of Olgax Book's backend as a **smart restaurant kitchen** that serves the React frontend (the dining room) and stores permanent records in PostgreSQL (the pantry/ledger):

- **ASP.NET Core Web API (`[Implemented]`):** Microsoft's web framework for building HTTP APIs in C#. Instead of returning HTML pages, it receives JSON requests (like "book a haircut") and returns JSON responses (like appointment details or standardized `ProblemDetails` errors).
- **Why `.NET 10` (`net10.0`):** `.NET 10` is the current long-term platform version our solution targets across all four `.csproj` files. It provides built-in OpenAPI document generation (`Microsoft.AspNetCore.OpenApi`), native `IExceptionHandler` middleware, built-in rate limiting (`System.Threading.RateLimiting`), strong C# type safety (`<Nullable>enable</Nullable>`), high performance, and first-class integration with EF Core 10 and PostgreSQL (`Npgsql`).
- **Clean Architecture (`[Implemented structure]`):** An architectural style that splits the backend into **four separate C# projects** with strict rules about which project can talk to which. Business concepts stay pure and independent of databases and web frameworks.
- **Modular Monolith (`[Implemented structure]`):**
  - **Monolith** means the backend compiles and runs as **one deployable application** (`OlgaxBook.API`) connected to **one PostgreSQL database** (`olgax_book`).
  - **Modular** means inside that single application, code is cleanly separated into **five business modules** (`Platform`, `Booking`, `ResourceManagement`, `Integrations`, `BusinessManagement`), each owned by one teammate.
- **Why Modular Monolith Instead of Microservices?**
  - Microservices require separate servers, separate databases, network calls between services, message brokers, distributed transactions (hard to prevent double-booking!), and complex DevOps.
  - For a 5-person undergraduate team building a **self-hostable** booking system, a Modular Monolith gives clean parallel team ownership, real ACID PostgreSQL transactions across booking + customer + schedule tables, simple Docker Compose deployment, and zero network latency between modules—while still keeping module boundaries clean enough to extract later if ever needed.

### 2. The Four Backend Projects & Dependency Rules

| Project (`backend/src/`) | Layer Role | Project References | External NuGet Packages |
|---|---|---|---|
| **`OlgaxBook.Domain`** | Core business entities, base classes, and enums. | **None** | **None** (100% pure C#) |
| **`OlgaxBook.Application`** | Shared contracts (`MoneyResponse`, `PagedResponse<T>`, `PaginationQuery`), application exceptions (`AppException` family), and `[Planned]` use cases / service interfaces. | `OlgaxBook.Domain` | **None** yet |
| **`OlgaxBook.Infrastructure`** | Database persistence (`OlgaxBookDbContext`), ASP.NET Core Identity (`ApplicationUser`), EF Core configurations, baseline migration, design-time factory, and `[Planned]` email/external adapters. | `OlgaxBook.Application`, `OlgaxBook.Domain` | `Microsoft.EntityFrameworkCore` (`10.0.15`), `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.3`), `EFCore.NamingConventions` (`10.0.1`), `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (`10.0.15`), `Microsoft.EntityFrameworkCore.Design` (`10.0.15`) |
| **`OlgaxBook.API`** | Startup (`Program.cs`), HTTP middleware (`GlobalExceptionHandler`, CORS, Rate Limiting), OpenAPI, configuration classes, and controllers (`HealthController`). | `OlgaxBook.Application`, `OlgaxBook.Infrastructure` | `Microsoft.AspNetCore.OpenApi` (`10.0.11`), `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (`10.0.15`), `Microsoft.EntityFrameworkCore.Design` (`10.0.15`) |

#### Why Must `Domain` NEVER Depend on `Infrastructure`?
If `OlgaxBook.Domain` referenced EF Core or PostgreSQL:
1. Core business concepts (`Appointment`, `Service`, `Payment`) would become glued to database packages, making pure unit testing slower and harder.
2. Changing a database provider or Identity table detail could break core business rules.
3. That is why **`ApplicationUser`** (which inherits from `Microsoft.AspNetCore.Identity.IdentityUser<Guid>`) is intentionally placed in **`OlgaxBook.Infrastructure/Persistence/Identity/ApplicationUser.cs`**, while Domain entities like `BusinessMembership` or `StaffMember` reference users simply by **`Guid UserId`** without importing ASP.NET Core Identity!

### 3. Dependency Injection (DI) in Our Implementation

**Dependency Injection** means classes do not create their own dependencies with `new OlgaxBookDbContext(...)`. Instead, `Program.cs` registers services in ASP.NET Core's built-in DI container at startup, and ASP.NET Core automatically passes them into constructors:

1. `Program.cs` calls `builder.Services.AddInfrastructure(connectionString)` (defined in `OlgaxBook.Infrastructure/Extensions/DependencyInjection.cs`).
2. `AddInfrastructure` registers:
   - `OlgaxBookDbContext` with Npgsql + snake_case naming (Scoped per HTTP request).
   - `IdentityCore<ApplicationUser>` with `IdentitySchemaVersions.Version2`, `IdentityRole<Guid>`, and EF Core stores.
3. `Program.cs` also registers `AddControllers()`, `AddProblemDetails()`, `AddExceptionHandler<GlobalExceptionHandler>()`, `AddApiCors(...)`, `AddApiRateLimiting(...)`, and `AddOpenApi()`.
4. When a request hits `HealthController`, ASP.NET Core automatically constructs `HealthController(OlgaxBookDbContext dbContext, ILogger<HealthController> logger)` and disposes `dbContext` cleanly when the request finishes.

### 4. Compile-Time Dependencies vs. Runtime Request Flow (Do NOT Confuse These!)

Supervisors love testing whether students understand the difference between **which project references which at compile time** versus **the path an HTTP request travels at runtime**:

#### Diagram 1 — Compile-Time Project Dependencies (Arrow = "references / depends on")
```mermaid
flowchart TB
    API["OlgaxBook.API (Startup, HTTP, Middleware, Controllers)"]
    INFRA["OlgaxBook.Infrastructure (EF Core, Identity, Npgsql, Migrations)"]
    APP["OlgaxBook.Application (Contracts, Exceptions, Planned Use Cases)"]
    DOM["OlgaxBook.Domain (Pure Entities & Enums — Zero Dependencies)"]

    API --> APP
    API --> INFRA
    INFRA --> APP
    INFRA --> DOM
    APP --> DOM
```
- Notice: **`Domain` sits at the center with ZERO outgoing arrows.** `API` references `Infrastructure` **only** to wire Dependency Injection in `Program.cs` (composition root) — ordinary feature controllers should call `Application` interfaces, not `Infrastructure` directly.

#### Diagram 2 — Runtime Request Flow (Arrow = "data / call moves at runtime")
```mermaid
flowchart LR
    FE["React + TypeScript Frontend"]
    API["OlgaxBook.API (Middleware + Controllers)"]
    APP["OlgaxBook.Application (Planned Use Cases + DTOs)"]
    DOM["OlgaxBook.Domain (Entities & Business Rules)"]
    INFRA["OlgaxBook.Infrastructure (OlgaxBookDbContext + EF Core)"]
    PG[("PostgreSQL 17 (Docker Container)")]

    FE -->|"1. HTTP JSON Request"| API
    API -->|"2. Calls Use Case (Planned; HealthController probes DbContext directly)"| APP
    APP -->|"3. Uses Domain Entities/Rules"| DOM
    APP -->|"4. Calls Persistence Interface"| INFRA
    INFRA -->|"5. Npgsql SQL Queries"| PG
    PG -->|"6. Rows / Constraint Checks"| INFRA
    INFRA -->|"7. Mapped Entities"| APP
    APP -->|"8. Response DTO (or AppException)"| API
    API -->|"9. HTTP JSON / ProblemDetails"| FE
```

---

## PART B — Complete Backend File Inventory (`85` Verified Files)

Excluding build output (`bin/`, `obj/`), the `backend/` folder contains **85 tracked source/config files**: `1` solution file, `4` `.csproj` files, `3` JSON config files, and `77` `.cs` files. Every single file is documented below.

### 1. Solution Root (`1` file)
| File | Responsibility | Status |
|---|---|---|
| `backend/OlgaxBook.sln` | Visual Studio / `dotnet` solution file grouping the 4 `src` projects (`API`, `Application`, `Domain`, `Infrastructure`) under solution folder `src`. Contains `0` test projects so far. | `[Implemented]` |

### 2. `OlgaxBook.API` — Presentation & HTTP Layer (`10` files)
| File | Responsibility | Status |
|---|---|---|
| `backend/src/OlgaxBook.API/OlgaxBook.API.csproj` | Web SDK project (`net10.0`), `UserSecretsId` (`30230a47-9152-4012-a4e4-42380a89a6f6`), references `Application` + `Infrastructure`, packages `OpenApi`, `Identity.EntityFrameworkCore`, `EF.Design`. | `[Implemented]` |
| `backend/src/OlgaxBook.API/Program.cs` | Composition root: registers controllers, camelCase JSON + string enum converter (`allowIntegerValues: false`), RFC 9457 `ProblemDetails` with `traceId`, `GlobalExceptionHandler`, CORS, global rate limiting, `AddInfrastructure(DefaultConnection)`, `AddOpenApi()`, and builds the middleware pipeline (`UseExceptionHandler` → `UseStatusCodePages` → `UseHttpsRedirection` → `UseCors` → `UseRateLimiter` → `UseAuthorization` → `MapOpenApi` in Dev → `MapControllers`). | `[Implemented]` *(JWT auth `[Not implemented]`)* |
| `backend/src/OlgaxBook.API/Configuration/CorsSettings.cs` | Strongly-typed `Cors` config (`PolicyName = "FrontendCors"`) with `GetValidatedOrigins()` that rejects whitespace, wildcards (`*`), paths/queries, and non-`http`/`https` origins. | `[Implemented]` |
| `backend/src/OlgaxBook.API/Configuration/RateLimitingSettings.cs` | Strongly-typed `RateLimiting` config (`Enabled`, `PermitLimit`, `WindowSeconds`, `QueueLimit`) with startup `Validate()` checks. | `[Implemented]` |
| `backend/src/OlgaxBook.API/Extensions/ApiSecurityExtensions.cs` | Extension methods `AddApiCors` (fail-closed if `AllowedOrigins` is empty; allows `GET/POST/PUT/PATCH/DELETE`, `Authorization/Content-Type/Accept`, exposes `Location`/`Retry-After`, enables `AllowCredentials()`) and `AddApiRateLimiting` (IP-partitioned global `FixedWindowRateLimiter` returning `429 ProblemDetails` + `Retry-After` + `traceId`). | `[Partially implemented]` *(route-specific `/auth/*` & `/public/*` policies `[Planned]`)* |
| `backend/src/OlgaxBook.API/Middleware/GlobalExceptionHandler.cs` | Implements `IExceptionHandler`: translates `AppValidationException` (`400`), `UnauthorizedAppException` (`401`), `ForbiddenException` (`403`), `NotFoundException` (`404`), `ConflictException` (`409`), and unhandled exceptions (`500` generic safe message) into `ProblemDetails`/`ValidationProblemDetails` with `traceId`, optional `code`, structured logging, and CORS headers preserved on error responses. | `[Implemented]` |
| `backend/src/OlgaxBook.API/Controllers/Platform/HealthController.cs` | Only controller currently implemented (`GET /api/health`). Calls `_dbContext.Database.CanConnectAsync` and returns `200 OK` (`Healthy`/`Connected`) or `503 Service Unavailable` (`Unhealthy`/`Unavailable`). | `[Implemented]` |
| `backend/src/OlgaxBook.API/appsettings.json` | Base config: logging levels, `AllowedHosts: "*"`, fail-closed empty `Cors:AllowedOrigins: []`, global `RateLimiting` (`300` req / `60s`). Intentionally holds NO database password. | `[Implemented]` |
| `backend/src/OlgaxBook.API/appsettings.Development.json` | Dev overrides: allows Vite origins `http://localhost:5173` and `http://localhost:4173`, raises dev rate limit to `600` req / `60s`. | `[Implemented]` |
| `backend/src/OlgaxBook.API/Properties/launchSettings.json` | Local launch profiles: `http` (`http://localhost:5208`) and `https` (`https://localhost:7113;http://localhost:5208`), both setting `ASPNETCORE_ENVIRONMENT=Development`. | `[Implemented]` |

### 3. `OlgaxBook.Application` — Shared Contracts & Exceptions (`10` files)
| File | Responsibility | Status |
|---|---|---|
| `backend/src/OlgaxBook.Application/OlgaxBook.Application.csproj` | Class library (`net10.0`) referencing `OlgaxBook.Domain` only. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Contracts/MoneyResponse.cs` | Immutable record `{ decimal Amount, string Currency }` enforcing a 3-letter uppercase ASCII ISO 4217 code (`D6`). | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Contracts/PaginationQuery.cs` | Shared pagination input (`DefaultPage=1`, `DefaultPageSize=20`, `MaxPageSize=100`), `NormalizedPage`/`NormalizedPageSize`, overflow-safe `Skip`/`Take`, and `Validate()` throwing `AppValidationException`. | `[Implemented]` *(whitelisted `sortBy` helper `[Planned]`)* |
| `backend/src/OlgaxBook.Application/Common/Contracts/PagedResponse.cs` | Standard paginated output `{ Items, Page, PageSize, TotalCount, TotalPages }` with `Create()` and `Empty()` factories. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Exceptions/AppException.cs` | Abstract base class for client-safe application exceptions with optional machine-readable `ErrorCode`. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Exceptions/AppValidationException.cs` | Validation failure exception carrying field-keyed `IReadOnlyDictionary<string, string[]> Errors` + `ForField()` helper → maps to HTTP `400 ValidationProblemDetails`. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Exceptions/UnauthorizedAppException.cs` | Authentication required/invalid exception → maps to HTTP `401`. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Exceptions/ForbiddenException.cs` | Authenticated caller lacks workspace membership or role permission → maps to HTTP `403`. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Exceptions/NotFoundException.cs` | Resource missing or outside business scope (`ForResource()` helper) → maps to HTTP `404`. | `[Implemented]` |
| `backend/src/OlgaxBook.Application/Common/Exceptions/ConflictException.cs` | State or concurrency conflict (e.g., duplicate slug/email or double-booked slot) → maps to HTTP `409`. | `[Implemented]` |

### 4. `OlgaxBook.Domain` — Entities, Base Types & Enums (`35` files)
| File | Responsibility | Status |
|---|---|---|
| `backend/src/OlgaxBook.Domain/OlgaxBook.Domain.csproj` | Pure `net10.0` class library with zero external dependencies. | `[Implemented]` |
| `backend/src/OlgaxBook.Domain/Common/BaseEntity.cs` | Abstract base class providing `Guid Id` primary key for entities without both `CreatedAt`/`UpdatedAt`. | `[Implemented]` |
| `backend/src/OlgaxBook.Domain/Common/AuditableEntity.cs` | Extends `BaseEntity` with `DateTimeOffset CreatedAt` and `UpdatedAt` (UTC). | `[Implemented]` |
| **M1 — Platform (`7` files):** `Business.cs`, `BusinessMembership.cs`, `BusinessInvitation.cs`, `RefreshToken.cs`, `BusinessRole.cs`, `BusinessMembershipStatus.cs`, `BusinessInvitationStatus.cs` | Workspace tenant root, user-to-business membership/roles, pending invitation tokens, hashed refresh token families, and their 3 enums. | `[Database structure only]` |
| **M2 — Booking (`4` files):** `Appointment.cs`, `AppointmentService.cs`, `AppointmentStatus.cs`, `BookingSource.cs` | Appointment header, ordered multi-service snapshot lines with concrete `StaffMemberId`, lifecycle status enum, and booking source enum. | `[Database structure only]` |
| **M3 — ResourceManagement (`7` files):** `Service.cs`, `StaffMember.cs`, `StaffService.cs`, `StaffSchedule.cs`, `StaffAvailabilityException.cs`, `BusinessCustomer.cs`, `StaffAvailabilityExceptionType.cs` | Service catalog, login-free staff profiles, staff-service M:N join entity (composite PK, no `BaseEntity`), weekly staff schedules, blocked/extra-availability exceptions, business-isolated customers, and exception type enum. | `[Database structure only]` |
| **M4 — Integrations (`11` files):** `Payment.cs`, `Refund.cs`, `Notification.cs`, `AppointmentPaymentStatus.cs`, `PaymentType.cs`, `PaymentTransactionStatus.cs`, `PaymentMethod.cs`, `RefundStatus.cs`, `NotificationChannel.cs`, `NotificationStatus.cs`, `NotificationType.cs` | Manual/gateway payment records, dedicated partial-refund history records, email notification logs, 7 persisted enums, plus 1 derived non-persisted enum (`AppointmentPaymentStatus`). | `[Database structure only]` |
| **M5 — BusinessManagement (`4` files):** `BusinessOperatingHours.cs`, `BusinessHoliday.cs`, `BusinessSetting.cs`, `BusinessAuditLog.cs` | Split-shift weekly opening hours, full-day holiday closures, JSONB key-value settings, and immutable business audit log entries. | `[Database structure only]` |

### 5. `OlgaxBook.Infrastructure` — EF Core, Identity & Migrations (`29` files)
| File | Responsibility | Status |
|---|---|---|
| `backend/src/OlgaxBook.Infrastructure/OlgaxBook.Infrastructure.csproj` | References `Application` + `Domain`; installs EF Core 10, Npgsql, EFCore.NamingConventions, Identity EF Core, and EF Design tools. | `[Implemented]` |
| `backend/src/OlgaxBook.Infrastructure/Extensions/DependencyInjection.cs` | `AddInfrastructure(connectionString)` wiring `OlgaxBookDbContext` (`UseNpgsql` + `UseSnakeCaseNamingConvention`) and `IdentityCore<ApplicationUser>` (`IdentitySchemaVersions.Version2`). | `[Implemented]` |
| `backend/src/OlgaxBook.Infrastructure/Persistence/Identity/ApplicationUser.cs` | Extends `IdentityUser<Guid>` with `FullName`, `IsActive`, `CreatedAt`, `UpdatedAt`. | `[Implemented]` |
| `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContext.cs` | Inherits `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`, exposes `19` custom `DbSet`s, overrides `SaveChanges`/`SaveChangesAsync` to stamp UTC audit timestamps (`ApplyUtcAuditTimestamps`), configures all `7` `asp_net_*` Identity tables, applies `EnumConfigurations`, and scans assembly for `IEntityTypeConfiguration<T>`. | `[Implemented]` |
| `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContextFactory.cs` | `IDesignTimeDbContextFactory<OlgaxBookDbContext>` enabling `dotnet ef` CLI commands via env vars with a non-secret offline placeholder fallback. | `[Implemented]` |
| `backend/src/OlgaxBook.Infrastructure/Persistence/Configurations/EnumSnakeCaseConverter.cs` | Generic `ValueConverter<TEnum, string>` translating C# `PascalCase` enums (`PublicBooking`) ↔ PostgreSQL lowercase `snake_case` (`public_booking`). | `[Implemented]` |
| `backend/src/OlgaxBook.Infrastructure/Persistence/Configurations/EnumConfigurations.cs` | Centralizes enum string conversions, column lengths, defaults, and `13` PostgreSQL `CHECK` constraints across `7` entities. | `[Implemented]` |
| **19 Entity Configuration Files** (`AppointmentConfiguration.cs`, `AppointmentServiceConfiguration.cs`, `BusinessAuditLogConfiguration.cs`, `BusinessConfiguration.cs`, `BusinessCustomerConfiguration.cs`, `BusinessHolidayConfiguration.cs`, `BusinessInvitationConfiguration.cs`, `BusinessMembershipConfiguration.cs`, `BusinessOperatingHoursConfiguration.cs`, `BusinessSettingConfiguration.cs`, `NotificationConfiguration.cs`, `PaymentConfiguration.cs`, `RefreshTokenConfiguration.cs`, `RefundConfiguration.cs`, `ServiceConfiguration.cs`, `StaffAvailabilityExceptionConfiguration.cs`, `StaffMemberConfiguration.cs`, `StaffScheduleConfiguration.cs`, `StaffServiceConfiguration.cs`) | Dedicated `IEntityTypeConfiguration<T>` per custom entity defining table names, PKs, the 5 composite alternate keys, all 38 custom FKs (including 13 composite tenant FKs), `CHECK` constraints, precision (`numeric(12,2)`), `jsonb`/`char(3)` types, defaults (`now()`), and indexes/partial unique indexes. | `[Implemented]` |
| `.../Migrations/20261202180231_001_PlatformBaseline.cs` | Initial EF Core migration (`1,187` lines): `Up()` creates all `26` tables, `26` PKs, `5` alternate keys, `44` FKs, `43` `CHECK` constraints, and `54` indexes; `Down()` drops all `26` tables cleanly in reverse dependency order. | `[Implemented]` |
| `.../Migrations/20261202180231_001_PlatformBaseline.Designer.cs` | Auto-generated metadata (`2,117` lines) tying migration ID `"20261202180231_001_PlatformBaseline"` to `OlgaxBookDbContext` and its model state at generation time. | `[Implemented]` |
| `.../Migrations/OlgaxBookDbContextModelSnapshot.cs` | Auto-generated current model snapshot (`2,114` lines) used by `dotnet ef migrations add` to compute diffs for future migrations. | `[Implemented]` |

---

## PART C — Module-Wise Backend Understanding

### Module 1 — Platform, Authentication & User Management (Owner: Mohamed H)

- **Existing Code (`[Database structure only]` + Identity wiring):**
  - `ApplicationUser` (`Infrastructure/Persistence/Identity/ApplicationUser.cs`) extends `IdentityUser<Guid>` rather than creating a custom password table from scratch. Why? ASP.NET Core Identity gives battle-tested password hashing (PBKDF2), normalized email/username indexing, lockout counters (`access_failed_count >= 0`), and security stamps out of the box. We extend it with `FullName`, `IsActive` (global account suspension), `CreatedAt`, and `UpdatedAt`.
  - **Why `Guid` (`UUID`) IDs instead of auto-increment `int`?** GUIDs prevent attackers from guessing how many users/businesses exist or enumerating `/businesses/1`, `/businesses/2`, `/appointments/3`, and allow IDs to be generated safely in application code before inserting into PostgreSQL.
  - **`IdentityRole<Guid>`:** Kept strictly for optional future **platform-level** roles (`M1-F10` Post-MVP) — **never** confused with business-scoped roles!
  - **`Business`:** Represents one independent tenant workspace (`Name`, unique lowercase `Slug`, `IsActive`, IANA `TimeZone`, 3-letter `Currency`). There is no separate `Workspace` table in v1.
  - **`BusinessMembership`:** Joins global `ApplicationUser` (`UserId`) ↔ `Business` (`BusinessId`) in a **many-to-many** relationship (`UNIQUE (business_id, user_id)`). One user can be an `Owner` of Salon A and `Staff` at Clinic B, and one business can have multiple `Owner` memberships! Stores `Role` (`owner`, `admin`, `staff`), `Status` (`active`, `suspended`, `revoked`), `JoinedAt`, and nullable `RevokedAt`.
  - **`BusinessInvitation`:** Tracks pending email invitations separately from `BusinessMembership` (`Q14`), storing hashed single-use `TokenHash` (never plain tokens!), `Role`, optional same-business `StaffMemberId`, `InvitedByUserId`, `Status` (`pending`, `accepted`, `revoked`, `expired`), `ExpiresAt`, and `AcceptedAt`.
  - **`RefreshToken`:** Supports our planned `D1` authentication model (`TokenHash` unique, `TokenFamilyId` for replay/theft detection across a login session chain, `ExpiresAt`, `RevokedAt`, self-FK `ReplacedByTokenId` with `ON DELETE SET NULL`).
- **Authentication vs. Authorization (Classic Viva Question!):**
  - **Authentication ("Who are you?"):** Verifying identity (email + password → issuing a JWT / checking a valid token to populate `ICurrentUser.UserId`). Fails with **`401 Unauthorized`**.
  - **Authorization ("What are you allowed to do here?"):** Checking whether that authenticated user holds an **`Active` `BusinessMembership`** in `{businessId}` with the required role (`Owner`/`Admin`/`Staff`). Fails with **`403 Forbidden`** (or `404` for cross-business child IDs per `D8`).
- **What Is Still `[Not implemented]` / `[Planned]`:** Register/Login/Refresh/Logout/`/me` endpoints, JWT bearer validation (`UseAuthentication()`), `ICurrentUser` (`SF-02`), `IBusinessAuthorizationService` (`SF-03`), Business Creation/Listing/Profile/Member/Invitation endpoints. **JWT authentication and refresh-token rotation are NOT implemented in code yet** — only their database tables and Identity store wiring exist.

### Module 2 — Booking Engine & Appointments (Owner: Project Leader / Aakil MPM)

- **Existing Code (`[Database structure only]`):**
  - **`Appointment`:** Header record for a customer's booking (`BusinessId`, `BusinessCustomerId`, `StartAt`, `EndAt`, `Status`, `BookingSource`, `Currency`, `TotalAmount`, `CustomerNotes`, `CancellationReason`, `CancelledAt`).
  - **`AppointmentService`:** Separate child line-item table! Why separate from `Appointment`? Because **one appointment can contain multiple services** (e.g., *Haircut* 30 min + *Hair Color* 60 min sequentially). Each line stores `SequenceOrder` (`> 0`), `ServiceId`, **required (`NOT NULL`) `StaffMemberId`**, per-line `StartAt`/`EndAt`, and **booking-time snapshots** (`ServiceNameSnapshot`, `DurationMinutesSnapshot`, `UnitPriceSnapshot`).
  - **Why snapshots?** If a salon raises the Haircut price from LKR 1,500 to LKR 2,000 next month or renames/deactivates the service, historical appointments keep the exact name, duration, and price agreed when booked!
  - **Why is `AppointmentService.StaffMemberId` required (`NOT NULL` per `Q4`)?** A guest can request *"Any available staff"* in the API request, but when booking succeeds, the server resolves and saves the **concrete staff member** assigned to perform that service line so availability locking and staff performance reports stay unambiguous.
  - **`AppointmentStatus`:** `Pending`, `Confirmed`, `Completed`, `Cancelled`, `NoShow` (stored as lowercase `snake_case`, default `Pending`). Enforced with DB check `ck_appointments_cancelled_at` (if `cancelled`, `cancelled_at` MUST be non-null; otherwise MUST be null!).
  - **`BookingSource` (`Q17`):** `PublicBooking` (`public_booking`) vs. `InternalStaff` (`internal_staff`), always set server-side.
  - **`AppointmentPaymentStatus`:** Located in `Domain/Modules/Integrations/Enums/AppointmentPaymentStatus.cs` (derived aggregate enum — **NOT persisted** as a DB column!).
- **Database Entity vs. Booking Engine:** Having `appointments` and `appointment_services` tables only stores booking data — it does **not** calculate free time slots or stop double bookings by itself.
- **Planned Booking Engine (`[Planned]` — `D5`):**
  1. **Availability lookup (`POST .../availability/query`):** Intersects `BusinessOperatingHours` (excluding `BusinessHoliday`) and `StaffSchedule` in `Business.TimeZone`, subtracts `StaffAvailabilityException` (`blocked`) and active `AppointmentService` overlaps, and checks sequential multi-service chains.
  2. **Concurrency & Double-Booking Prevention:** Inside a PostgreSQL transaction, the booking handler locks candidate `StaffMember` rows using **`SELECT ... FOR UPDATE` ordered by `Id ASC`** (preventing deadlocks), re-runs availability validation after acquiring locks, persists `Appointment` + `AppointmentService` rows, and returns **`409 Conflict` `ProblemDetails`** if another booking took the slot milliseconds earlier.

### Module 3 — Services, Staff & Resource Management (Owner: Gonamadawaththa PM / Pavan)

- **Existing Code (`[Database structure only]`):**
  - **`Service`:** A bookable offering belonging to one business (e.g., *Salon A: Haircut, 30 min, LKR 1,500.00*, `IsActive = true`). Scoped by `BusinessId` with `duration_minutes > 0` and `price >= 0`.
  - **`StaffMember`:** A practitioner profile at a specific business (e.g., *Dr. Perera* at *Clinic B* or *Nimal* at *Salon A*). `UserId` is **nullable** so owners can add staff profiles and schedule them immediately even before the staff member creates an Olgax Book login account! Partial unique index `uq_staff_members_business_id_user_id` ensures one global user cannot link to two staff profiles in the same business.
  - **`StaffService`:** Junction table representing which staff members can perform which services (e.g., *Maya* can do *Haircut* and *Coloring*, while *Kasun* does *Beard Trim*). Uses a **3-column composite primary key `(BusinessId, StaffMemberId, ServiceId)`** so the same staff-service pair cannot be duplicated and both FKs enforce same-business ownership!
  - **`StaffSchedule`:** Weekly recurring shifts (`DayOfWeek` `0–6`, `TimeOnly StartTime < EndTime`, optional `DateOnly EffectiveFrom <= EffectiveTo`) stored as business-local clock times (interpreted in `Business.TimeZone`).
  - **`StaffAvailabilityException` + `StaffAvailabilityExceptionType`:** Date-specific UTC overrides (`StartAt < EndAt`) with type `Blocked` (`blocked`, e.g., vacation/sick leave) or `ExtraAvailability` (`extra_availability`, e.g., extra Saturday shift — constrained by business operating hours/holidays per `Q18`).
  - **`BusinessCustomer`:** Business-specific client profile (`FullName`, optional `UserId`, optional `Email` + `NormalizedEmail`, `Phone`, `Notes`). Supports both **guest bookings** (`UserId = null`) and **registered accounts**, isolated per business so Salon A never sees Clinic B's customer notes. Partial unique index on `(BusinessId, NormalizedEmail) WHERE normalized_email IS NOT NULL` deduplicates emails while allowing multiple `null`-email walk-in customers (`D7`).
- **Pending (`[Not implemented]`):** All M3 CRUD endpoints, public catalog/staff endpoints, `IBusinessCustomerService` deduplication logic, and Post-MVP `BusinessResource` entity.

### Module 4 — Payments, Refunds & Notifications (Owner: Munasingha LALK / Lakshika)

- **Existing Code (`[Database structure only]`):**
  - **`Payment`:** Separate from `Appointment` because one appointment can have **multiple payment transactions** (e.g., a LKR 1,000 cash `Deposit`, a failed card retry, and a LKR 2,000 `Balance` payment). Columns: `Amount > 0` (`numeric(12,2)`), `Currency` (`char(3)`), `PaymentType` (`full`, `deposit`, `balance`), `PaymentTransactionStatus` (`pending`, `succeeded`, `failed`, `cancelled`), `PaymentMethod` (`cash`, `card_terminal`, `bank_transfer`), nullable `Notes`, `PaymentProvider`, `ProviderReference`, `PaidAt`.
  - **`Refund`:** Dedicated child entity (`PaymentId`, `Amount > 0`, nullable `Reason`, `RefundStatus`: `pending`, `succeeded`, `failed`) so one captured payment can have **multiple partial refunds** with a full audit trail instead of overwriting a single boolean `IsRefunded` column (`D9`).
  - **Transaction Status vs. Aggregate Status:**
    - `Payment.PaymentStatus` (`PaymentTransactionStatus`) describes **one attempt** (persisted in `payments`).
    - `AppointmentPaymentStatus` (`Unpaid`, `Pending`, `Failed`, `PartiallyPaid`, `Paid`, `PartiallyRefunded`, `Refunded`) describes **the whole appointment's financial standing** — **computed on the fly** by summing `Succeeded` payments minus `Succeeded` refunds against `Appointment.TotalAmount` (`Q16`), so it never falls out of sync!
  - **`Notification`:** Persists communication records (`BusinessId`, optional `AppointmentId`/`UserId`/`BusinessCustomerId`, `Channel`: `email`, `NotificationType`: `appointment_confirmation` / `appointment_rescheduled` / `appointment_cancelled` / `appointment_reminder` / `member_invitation`, `Status`: `pending` / `scheduled` / `sent` / `failed` / `cancelled`, `Recipient`, `ScheduledAt`, `SentAt`, `CreatedAt`).
- **Pending (`[Not implemented]`):** Manual payment/refund recording APIs, `IPaymentSummaryService`, `Q15`/`D9` `SELECT ... FOR UPDATE` reservation/over-refund locks, `SF-06` in-process event dispatcher, SMTP/Mailpit adapter, background reminder worker, and Post-MVP online payment gateways/webhooks.

### Module 5 — Dashboard, Analytics & Business Management (Owner: Dissanayaka DMDS / Senu)

- **Existing Code (`[Database structure only]`):**
  - **`BusinessOperatingHours`:** Weekly open periods (`DayOfWeek` `0–6`, `TimeOnly StartTime < EndTime`). Multiple rows per weekday support **split shifts** (e.g., Clinic open `08:30–12:30` and `14:00–18:00` on Monday; zero rows = closed Sunday).
  - **`BusinessHoliday`:** Full-day business closures (`DateOnly Date`, optional `Name`, `UNIQUE (business_id, date)` preventing duplicate holiday entries).
  - **`BusinessSetting`:** Typed key-value operational configuration (`UNIQUE (business_id, setting_key)` with `btrim(setting_key) <> ''` and **`SettingValue` stored as PostgreSQL `jsonb`**). Why `jsonb`? Different settings have different shapes (boolean `true`, integer `30`, object `{ "reminderHours": 24 }`); `jsonb` validates valid JSON at the DB level and allows structured storage without adding 20 nullable columns to `businesses`.
  - **`BusinessAuditLog`:** Immutable security/admin trail (`BusinessId`, optional `ActorUserId`, `Action`, `EntityType`, optional `EntityId`, optional `jsonb` `Metadata`, `OccurredAt`) recording sensitive events like role changes, settings edits, cancellations, and refunds.
- **Pending (`[Not implemented]`):** Dashboard overview API (`M5-F01`), revenue/service/staff analytics queries (`M5-F02`/`M5-F03`), settings & operating-hours APIs (`M5-F04`/`M5-F05`), `Q10` parent-business lock overlap checks, and audit log subscriber/viewer (`M5-F06`). **Zero dashboard or analytics APIs exist yet.**

---

## PART D — PostgreSQL and Database Understanding

### 1. Database Concepts from Scratch

- **PostgreSQL (`postgres:17-alpine`):** An open-source, enterprise-grade relational database management system (RDBMS). We chose PostgreSQL over SQLite/MySQL because it enforces strict ACID transactions, row-level locking (`SELECT ... FOR UPDATE`), native regex `CHECK` constraints (`slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'`), partial unique indexes (`WHERE normalized_email IS NOT NULL`), native `UUID`, `TIMESTAMPTZ`, `NUMERIC(12,2)`, and binary `JSONB`.
- **Hierarchy of terms:**
  - **Database (`olgax_book`):** The entire container of data for Olgax Book inside PostgreSQL.
  - **Schema (`public`):** A namespace/folder inside the database holding tables (all 26 tables live in `public`).
  - **Table (e.g., `appointments`):** A structured grid representing one type of record.
  - **Row (Record):** One concrete item (e.g., *Sarah's 10:00 AM Haircut*).
  - **Column (Field):** One attribute (e.g., `start_at`, `total_amount`, `status`).
- **Entity vs. ORM vs. EF Core vs. Npgsql:**
  - **C# Entity (e.g., `Service.cs`):** A plain C# class representing one database row in code.
  - **ORM (Object-Relational Mapper):** Software that translates between C# objects (`Service`) and SQL tables (`services`) so you write strongly-typed C# LINQ queries instead of hand-assembling error-prone SQL strings.
  - **Entity Framework Core 10 (`Microsoft.EntityFrameworkCore`):** Microsoft's ORM for .NET.
  - **Npgsql (`Npgsql.EntityFrameworkCore.PostgreSQL`):** The PostgreSQL database provider plugin that teaches EF Core how to speak PostgreSQL's SQL dialect, data types (`uuid`, `jsonb`, `timestamptz`), and network protocol.
  - **How C# entities become PostgreSQL tables:** `Domain Entity` (`Service.cs`) + `IEntityTypeConfiguration<T>` (`ServiceConfiguration.cs`) + `OlgaxBookDbContext` (`DbSet<Service>`) + `.UseSnakeCaseNamingConvention()` → `dotnet ef migrations add` writes C# table definitions in `001_PlatformBaseline.cs` → `dotnet ef database update` executes SQL `CREATE TABLE` statements on PostgreSQL!

---

### 2. All 26 Application Tables (19 Custom + 7 ASP.NET Core Identity)

#### A. The 19 Custom Domain Tables (Grouped by Module)

##### Module 1 — Platform (`4` Custom Tables)

1. **`businesses`** (`BusinessConfiguration.cs`)
   - **Purpose:** Tenant root representing each independent service business/workspace.
   - **Key Columns & Types:** `id` (`uuid`), `name` (`varchar(200)`), `slug` (`varchar(100)`), `is_active` (`boolean`, default `true`), `time_zone` (`varchar(100)` IANA ID), `currency` (`char(3)` fixed ISO 4217), `created_at` / `updated_at` (`timestamptz`, default `now()`).
   - **PK / Unique / CHECK / Indexes:** PK `pk_businesses (id)`; Unique index `uq_businesses_slug (slug)`; CHECKs `ck_businesses_slug_format` (`slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'`) and `ck_businesses_currency_format` (`currency ~ '^[A-Z]{3}$'`).
2. **`business_memberships`** (`BusinessMembershipConfiguration.cs`)
   - **Purpose:** Connects global `asp_net_users` to `businesses` with business-scoped role and status.
   - **Key Columns & Types:** `id` (`uuid`), `business_id` (`uuid`), `user_id` (`uuid`), `role` (`varchar(20)` enum), `status` (`varchar(20)` enum, default `'active'`), `joined_at` / `created_at` / `updated_at` (`timestamptz`, default `now()`), `revoked_at` (`timestamptz` nullable).
   - **PK / FKs / Constraints / Indexes:** PK `pk_business_memberships`; FKs `fk_business_memberships_business_id` (`RESTRICT`), `fk_business_memberships_user_id` → `asp_net_users` (`RESTRICT`); Unique `uq_business_memberships_business_id_user_id (business_id, user_id)`; CHECKs `ck_business_memberships_role` (`owner`/`admin`/`staff`) & `ck_business_memberships_status` (`active`/`suspended`/`revoked`); Indexes on `(user_id, status)` and `(business_id, role, status)`.
3. **`business_invitations`** (`BusinessInvitationConfiguration.cs`)
   - **Purpose:** Stores time-limited, hashed single-use invitations to join a business (optionally linked to a `staff_members` profile).
   - **Key Columns & Types:** `id`, `business_id`, `email` / `normalized_email` (`varchar(256)`), `role` (`varchar(20)`), `staff_member_id` (`uuid` nullable), `invited_by_user_id` (`uuid`), `token_hash` (`varchar(128)`), `status` (`varchar(20)`, default `'pending'`), `expires_at` (`timestamptz`), `accepted_at` (`timestamptz` nullable), `created_at`/`updated_at` (`now()`).
   - **FKs / Constraints / Indexes:** FKs to `businesses`, `asp_net_users` (`invited_by_user_id`), and composite tenant FK `(business_id, staff_member_id)` → `staff_members(business_id, id)` (`RESTRICT`). Unique `uq_business_invitations_token_hash`; Partial unique `uq_business_invitations_pending_email (business_id, normalized_email) WHERE status = 'pending'`; CHECKs `expires_at > created_at`, email non-blank trim check, `accepted_at` status invariant, role/status whitelists.
4. **`refresh_tokens`** (`RefreshTokenConfiguration.cs`)
   - **Purpose:** Persists hashed 7-day refresh tokens grouped by `token_family_id` for rotation and theft detection (`D1`).
   - **Key Columns & Types:** `id`, `user_id`, `token_family_id` (`uuid`), `token_hash` (`varchar(128)`), `expires_at` (`timestamptz`), `revoked_at` (`timestamptz` nullable), `replaced_by_token_id` (`uuid` nullable), `created_at` (`timestamptz`, default `now()`).
   - **FKs / Constraints / Indexes:** FK `fk_refresh_tokens_user_id` (`RESTRICT`); self-FK `fk_refresh_tokens_replaced_by_token_id` (`ON DELETE SET NULL`); Unique `uq_refresh_tokens_token_hash`; CHECKs `expires_at > created_at` & `replaced_by_token_id IS NULL OR replaced_by_token_id <> id`; Indexes on `(user_id, expires_at)` and `(token_family_id)`.

##### Module 2 — Booking (`2` Custom Tables)

5. **`appointments`** (`AppointmentConfiguration.cs`)
   - **Purpose:** Top-level appointment header owned by one business and one business customer.
   - **Key Columns & Types:** `id`, `business_id`, `business_customer_id`, `start_at` / `end_at` (`timestamptz`), `status` (`varchar(20)`, default `'pending'`), `booking_source` (`varchar(30)`), `currency` (`char(3)`), `total_amount` (`numeric(12,2)`), `customer_notes` / `cancellation_reason` (`text` nullable), `cancelled_at` (`timestamptz` nullable), `created_at`/`updated_at` (`now()`).
   - **PK / Alternate Key / FKs / CHECKs / Indexes:** PK `pk_appointments`; **Alternate Key `uq_appointments_business_id_id (business_id, id)`**; FKs to `businesses` and composite `(business_id, business_customer_id)` → `business_customers(business_id, id)` (`RESTRICT`); CHECKs `end_at > start_at`, currency regex, `total_amount >= 0`, `cancelled_at` invariant, status & booking_source whitelists; Indexes on `(business_id, start_at, id)`, `(business_id, status, start_at)`, `(business_id, business_customer_id, start_at)`.
6. **`appointment_services`** (`AppointmentServiceConfiguration.cs`)
   - **Purpose:** Sequential service line items inside an appointment with booking-time snapshots and concrete staff assignments.
   - **Key Columns & Types:** `id`, `business_id`, `appointment_id`, `service_id`, `staff_member_id` (`NOT NULL`), `sequence_order` (`integer`), `service_name_snapshot` (`varchar(200)`), `duration_minutes_snapshot` (`integer`), `unit_price_snapshot` (`numeric(12,2)`), `start_at`/`end_at` (`timestamptz`).
   - **FKs / Constraints / Indexes:** FK to `businesses` + **3 composite tenant FKs** to `appointments`, `services`, and `staff_members` (all `RESTRICT`); Unique `uq_appointment_services_appointment_sequence (appointment_id, sequence_order)`; CHECKs `end_at > start_at`, `sequence_order > 0`, `duration_minutes_snapshot > 0`, `unit_price_snapshot >= 0`; Index `ix_appointment_services_staff_window (business_id, staff_member_id, start_at, end_at)` powering availability overlap checks.

##### Module 3 — ResourceManagement (`6` Custom Tables)

7. **`services`** (`ServiceConfiguration.cs`)
   - **Purpose:** Catalog of bookable services offered by a business.
   - **Key Columns & Types:** `id`, `business_id`, `name` (`varchar(200)`), `description` (`text` nullable), `duration_minutes` (`integer`), `price` (`numeric(12,2)`), `is_active` (`boolean`, default `true`), `created_at`/`updated_at` (`now()`).
   - **PK / Alternate Key / Constraints / Indexes:** PK `pk_services`; **Alternate Key `uq_services_business_id_id (business_id, id)`**; FK to `businesses` (`RESTRICT`); CHECKs `duration_minutes > 0`, `price >= 0`; Index `(business_id, is_active)`.
8. **`staff_members`** (`StaffMemberConfiguration.cs`)
   - **Purpose:** Business staff profiles that can exist without platform logins (`user_id` nullable).
   - **Key Columns & Types:** `id`, `business_id`, `user_id` (`uuid` nullable), `full_name` (`varchar(200)`), `email` (`varchar(256)` nullable), `phone` (`varchar(50)` nullable), `job_title` (`varchar(150)` nullable), `is_active` (`boolean`, default `true`), `created_at`/`updated_at` (`now()`).
   - **PK / Alternate Key / FKs / Indexes:** PK `pk_staff_members`; **Alternate Key `uq_staff_members_business_id_id (business_id, id)`**; FKs to `businesses` & `asp_net_users` (`RESTRICT`); Partial unique `uq_staff_members_business_id_user_id (business_id, user_id) WHERE user_id IS NOT NULL`; Indexes on `(business_id, is_active)` and partial `(user_id) WHERE user_id IS NOT NULL`.
9. **`staff_services`** (`StaffServiceConfiguration.cs`)
   - **Purpose:** Many-to-many eligibility mapping between staff and services within the same business.
   - **Key Columns & Types:** `business_id`, `staff_member_id`, `service_id` (`uuid`), `created_at` (`timestamptz`, default `now()`).
   - **PK / FKs / Indexes:** **Composite PK `pk_staff_services (business_id, staff_member_id, service_id)`**; FK to `businesses` + composite FKs to `staff_members` & `services` (`RESTRICT`); Index `(business_id, service_id)` for fast "find all staff who offer Service X" queries.
10. **`staff_schedules`** (`StaffScheduleConfiguration.cs`)
    - **Purpose:** Recurring weekly shift hours per staff member in `Business.TimeZone`, with optional effective date window.
    - **Key Columns & Types:** `id`, `business_id`, `staff_member_id`, `day_of_week` (`integer` `0–6`), `start_time`/`end_time` (`time`), `effective_from`/`effective_to` (`date` nullable), `created_at`/`updated_at` (`now()`).
    - **FKs / CHECKs / Indexes:** FK to `businesses` + composite FK to `staff_members` (`RESTRICT`); CHECKs `day_of_week BETWEEN 0 AND 6`, `start_time < end_time`, `effective_from IS NULL OR effective_to IS NULL OR effective_from <= effective_to`; Index `(business_id, staff_member_id, day_of_week)`.
11. **`staff_availability_exceptions`** (`StaffAvailabilityExceptionConfiguration.cs`)
    - **Purpose:** Date-specific time off (`blocked`) or extra hours (`extra_availability`) for one staff member.
    - **Key Columns & Types:** `id`, `business_id`, `staff_member_id`, `start_at`/`end_at` (`timestamptz`), `exception_type` (`varchar(30)`), `reason` (`text` nullable), `created_at`/`updated_at` (`now()`).
    - **FKs / CHECKs / Indexes:** FK to `businesses` + composite FK to `staff_members` (`RESTRICT`); CHECKs `end_at > start_at` & `exception_type IN ('blocked', 'extra_availability')`; Index `(business_id, staff_member_id, start_at, end_at)`.
12. **`business_customers`** (`BusinessCustomerConfiguration.cs`)
    - **Purpose:** Per-business customer records supporting guest bookings (`user_id` nullable) and walk-ins (`email` nullable).
    - **Key Columns & Types:** `id`, `business_id`, `user_id` (`uuid` nullable), `full_name` (`varchar(200)`), `email`/`normalized_email` (`varchar(256)` nullable), `phone` (`varchar(50)` nullable), `notes` (`text` nullable), `created_at`/`updated_at` (`now()`).
    - **PK / Alternate Key / FKs / Constraints / Indexes:** PK `pk_business_customers`; **Alternate Key `uq_business_customers_business_id_id (business_id, id)`**; FKs to `businesses` & `asp_net_users` (`RESTRICT`); CHECK `ck_business_customers_email_consistency`; Partial unique indexes `uq_business_customers_business_id_normalized_email WHERE normalized_email IS NOT NULL` & `uq_business_customers_business_id_user_id WHERE user_id IS NOT NULL`; Index `(business_id, full_name)`.

##### Module 4 — Integrations (`3` Custom Tables)

13. **`payments`** (`PaymentConfiguration.cs`)
    - **Purpose:** Individual manual/gateway payment attempts tied to an appointment (`full`, `deposit`, `balance`).
    - **Key Columns & Types:** `id`, `business_id`, `appointment_id`, `amount` (`numeric(12,2)`), `currency` (`char(3)`), `payment_type` (`varchar(20)`), `payment_status` (`varchar(20)`), `payment_method` (`varchar(30)`), `notes` (`text` nullable), `payment_provider` (`varchar(64)` nullable), `provider_reference` (`varchar(255)` nullable), `paid_at` (`timestamptz` nullable), `created_at`/`updated_at` (`now()`).
    - **PK / Alternate Key / FKs / CHECKs / Indexes:** PK `pk_payments`; **Alternate Key `uq_payments_business_id_id (business_id, id)`**; FK to `businesses` + composite FK to `appointments` (`RESTRICT`); CHECKs `amount > 0`, currency regex, and 3 enum whitelists; Partial revenue index `ix_payments_business_paid_at (business_id, paid_at) WHERE payment_status = 'succeeded'`.
14. **`refunds`** (`RefundConfiguration.cs`)
    - **Purpose:** Individual partial/full refund records linked to one captured payment (`D9`).
    - **Key Columns & Types:** `id`, `business_id`, `payment_id`, `amount` (`numeric(12,2)`), `reason` (`text` nullable), `status` (`varchar(20)`), `created_at`/`updated_at` (`now()`).
    - **FKs / CHECKs / Indexes:** FK to `businesses` + composite FK `(business_id, payment_id)` → `payments(business_id, id)` (`RESTRICT`); CHECKs `amount > 0` & `status IN ('pending', 'succeeded', 'failed')`; Partial analytics index `ix_refunds_business_succeeded_created (business_id, created_at) WHERE status = 'succeeded'`.
15. **`notifications`** (`NotificationConfiguration.cs`)
    - **Purpose:** Tracks outbound emails (confirmations, reschedules, cancellations, reminders, member invitations) and delivery status (`Q19`, `Q20`).
    - **Key Columns & Types:** `id`, `business_id`, nullable `appointment_id`/`user_id`/`business_customer_id`, `channel` (`varchar(20)`, default `'email'`), `notification_type` (`varchar(50)`), `status` (`varchar(20)`), `recipient` (`varchar(256)`), `scheduled_at`/`sent_at` (`timestamptz` nullable), `created_at` (`now()`).
    - **FKs / CHECKs / Indexes:** FKs to `businesses`, `asp_net_users`, and composite optional FKs to `appointments` & `business_customers` (`RESTRICT`); 3 enum CHECKs; Partial index `ix_notifications_status_scheduled_at WHERE status = 'scheduled'` (for reminder polling) and `ix_notifications_business_appointment WHERE appointment_id IS NOT NULL`.

##### Module 5 — BusinessManagement (`4` Custom Tables)

16. **`business_operating_hours`** (`BusinessOperatingHoursConfiguration.cs`)
    - **Purpose:** Weekly open/close periods per business (`D3`; multiple rows per weekday = split shifts; zero rows = closed).
    - **Key Columns & Types:** `id`, `business_id`, `day_of_week` (`integer` `0–6`), `start_time`/`end_time` (`time`), `created_at`/`updated_at` (`now()`).
    - **FKs / CHECKs / Indexes:** FK to `businesses` (`RESTRICT`); CHECKs `day_of_week BETWEEN 0 AND 6` & `start_time < end_time`; Index `(business_id, day_of_week, start_time)`.
17. **`business_holidays`** (`BusinessHolidayConfiguration.cs`)
    - **Purpose:** Full-day business closures (`D3`).
    - **Key Columns & Types:** `id`, `business_id`, `date` (`date`), `name` (`varchar(200)` nullable), `created_at`/`updated_at` (`now()`).
    - **FKs / Constraints:** FK to `businesses` (`RESTRICT`); Unique index `uq_business_holidays_business_id_date (business_id, date)`.
18. **`business_settings`** (`BusinessSettingConfiguration.cs`)
    - **Purpose:** Key-value operational policy settings (`M5-F04`) per business.
    - **Key Columns & Types:** `id`, `business_id`, `setting_key` (`varchar(100)`), `setting_value` (`jsonb`), `updated_at` (`timestamptz`, default `now()`).
    - **FKs / Constraints:** FK to `businesses` (`RESTRICT`); CHECK `btrim(setting_key) <> ''`; Unique `uq_business_settings_business_id_setting_key (business_id, setting_key)`.
19. **`business_audit_logs`** (`BusinessAuditLogConfiguration.cs`)
    - **Purpose:** Append-only administrative & security audit trail (`M5-F06`).
    - **Key Columns & Types:** `id`, `business_id`, `actor_user_id` (`uuid` nullable), `action` (`varchar(100)`), `entity_type` (`varchar(100)`), `entity_id` (`uuid` nullable), `metadata` (`jsonb` nullable), `occurred_at` (`timestamptz`, default `now()`).
    - **FKs / Indexes:** FKs to `businesses` & `asp_net_users` (`RESTRICT`); Descending time indexes `ix_business_audit_logs_business_occurred (business_id ASC, occurred_at DESC, id ASC)` and `ix_business_audit_logs_business_entity (business_id, entity_type, entity_id, occurred_at DESC)`.

#### B. The 7 Standard ASP.NET Core Identity Tables (`OlgaxBookDbContext.cs` — `IdentitySchemaVersions.Version2`)
Configured in `snake_case` (`Q8`, `Q13`), excluding passkey tables:

| # | Table Name | Purpose | PK & FKs (Delete Behavior) | Key Indexes / Constraints |
|---|---|---|---|---|
| 20 | **`asp_net_users`** | Global user accounts (`ApplicationUser`: `full_name`, `is_active`, `created_at`, `updated_at`, `email`, `password_hash`, `security_stamp`, `lockout_end`, `access_failed_count`). | PK `pk_asp_net_users (id uuid)` | CHECK `access_failed_count >= 0`; Partial unique indexes on `normalized_user_name` & `normalized_email` (`WHERE ... IS NOT NULL`). |
| 21 | **`asp_net_roles`** | Global platform-level roles (reserved for Post-MVP `M1-F10`, separate from business roles). | PK `pk_asp_net_roles (id uuid)` | Partial unique index on `normalized_name`. |
| 22 | **`asp_net_user_roles`** | M:N join linking global users to global platform roles. | Composite PK `(user_id, role_id)`; FKs to `asp_net_users` & `asp_net_roles` (**`CASCADE`**). | Index on `role_id`. |
| 23 | **`asp_net_user_claims`** | Extra global key-value claims attached to a user. | PK `id` (`integer` identity); FK to `asp_net_users` (**`CASCADE`**). | Index on `user_id`. |
| 24 | **`asp_net_user_logins`** | External login provider mappings (standard Identity schema). | Composite PK `(login_provider, provider_key)`; FK to `asp_net_users` (**`CASCADE`**). | Index on `user_id`. |
| 25 | **`asp_net_user_tokens`** | Identity-managed authentication tokens (separate from our `refresh_tokens`). | Composite PK `(user_id, login_provider, name)`; FK to `asp_net_users` (**`CASCADE`**). | — |
| 26 | **`asp_net_role_claims`** | Claims attached to global roles. | PK `id` (`integer` identity); FK to `asp_net_roles` (**`CASCADE`**). | Index on `role_id`. |

*(Plus EF Core's internal `__ef_migrations_history` table created automatically when migrations are applied.)*

---

### 3. Entity Relationship Diagrams (Mermaid)

#### Diagram 3 — Overall Multi-Tenant Architecture ERD (Simplified)
```mermaid
erDiagram
    asp_net_users ||--o{ refresh_tokens : holds
    asp_net_users ||--o{ business_memberships : joins
    businesses ||--o{ business_memberships : has
    businesses ||--o{ business_invitations : sends
    businesses ||--o{ services : offers
    businesses ||--o{ staff_members : employs
    businesses ||--o{ business_customers : serves
    businesses ||--o{ appointments : receives
    businesses ||--o{ business_operating_hours : opens
    businesses ||--o{ business_holidays : closes
    businesses ||--o{ business_settings : configures
    businesses ||--o{ business_audit_logs : audits

    business_customers ||--o{ appointments : books
    appointments ||--|{ appointment_services : contains
    services ||--o{ appointment_services : booked_as
    staff_members ||--o{ appointment_services : performs
    appointments ||--o{ payments : settled_by
    payments ||--o{ refunds : refunded_by
    appointments o|--o{ notifications : triggers
```

#### Diagram 4 — Module 1 (Platform & Identity) & Module 5 (Business Management)
```mermaid
erDiagram
    asp_net_users ||--o{ asp_net_user_roles : has
    asp_net_roles ||--o{ asp_net_user_roles : granted_to
    asp_net_users ||--o{ asp_net_user_claims : has
    asp_net_users ||--o{ asp_net_user_logins : has
    asp_net_users ||--o{ asp_net_user_tokens : has
    asp_net_roles ||--o{ asp_net_role_claims : has

    asp_net_users ||--o{ refresh_tokens : owns
    refresh_tokens o|--o| refresh_tokens : replaced_by
    asp_net_users ||--o{ business_memberships : member_of
    businesses ||--o{ business_memberships : contains
    businesses ||--o{ business_invitations : issues
    asp_net_users ||--o{ business_invitations : invited_by

    businesses ||--o{ business_operating_hours : weekly_hours
    businesses ||--o{ business_holidays : holiday_dates
    businesses ||--o{ business_settings : jsonb_settings
    businesses ||--o{ business_audit_logs : audit_events
    asp_net_users o|--o{ business_audit_logs : actor
```

#### Diagram 5 — Module 3 (Services, Staff & Customers), Module 2 (Booking) & Module 4 (Payments & Notifications)
```mermaid
erDiagram
    businesses ||--o{ services : owns
    businesses ||--o{ staff_members : owns
    businesses ||--o{ business_customers : owns
    asp_net_users o|--o{ staff_members : optional_login
    asp_net_users o|--o{ business_customers : optional_account

    staff_members ||--o{ staff_services : eligible_for
    services ||--o{ staff_services : provided_by
    staff_members ||--o{ staff_schedules : weekly_shifts
    staff_members ||--o{ staff_availability_exceptions : overrides

    business_customers ||--o{ appointments : books
    appointments ||--|{ appointment_services : line_items
    services ||--o{ appointment_services : snapshot_source
    staff_members ||--o{ appointment_services : assigned_staff

    appointments ||--o{ payments : payment_attempts
    payments ||--o{ refunds : partial_or_full_refunds
    businesses ||--o{ notifications : sends
    appointments o|--o{ notifications : about_booking
    business_customers o|--o{ notifications : to_customer
```

---

### 4. Database Relationships, Keys & Constraints Explained with Real Examples

| Concept | Plain-English Definition | Actual Example in Olgax Book |
|---|---|---|
| **One-to-One (optional)** | At most one row in A links to one row in B. | `refresh_tokens.replaced_by_token_id` → `refresh_tokens.id` (one old token replaced by one new token), and per-business `staff_members (business_id, user_id)` unique partial index. |
| **One-to-Many (1:N)** | One parent row links to zero or many child rows. | One `businesses` row → many `services`; one `appointments` row → many `appointment_services`; one `payments` row → many `refunds`. |
| **Many-to-Many (M:N)** | Rows in A link to many in B and vice versa via a join table. | `asp_net_users` ↔ `businesses` via `business_memberships`; `staff_members` ↔ `services` via `staff_services`. |
| **Primary Key (PK)** | Column(s) uniquely identifying every row (`NOT NULL` + unique). | `pk_appointments (id)` on `appointments`. |
| **Foreign Key (FK)** | Column(s) referencing a PK/Unique key in another table so invalid IDs are rejected by PostgreSQL. | `fk_services_business_id` (`services.business_id` → `businesses.id`). |
| **Composite Primary Key** | A PK made of 2+ columns together. | **`pk_staff_services (business_id, staff_member_id, service_id)`**: prevents assigning the same staff member to the same service twice without needing a throwaway surrogate UUID `id`. |
| **Composite Alternate Key** | A non-PK `UNIQUE` constraint on multiple columns used as the target of composite FKs. | Our **5 tenant alternate keys** `(business_id, id)` on `services`, `staff_members`, `business_customers`, `appointments`, and `payments`. |
| **Unique Constraint / Index** | Guarantees no two rows share the same value(s). | `uq_businesses_slug (slug)`, `uq_business_holidays_business_id_date (business_id, date)`, `uq_appointment_services_appointment_sequence (appointment_id, sequence_order)`. |
| **Partial Unique Index** | Uniqueness enforced *only* on rows matching a `WHERE` filter. | `uq_business_customers_business_id_normalized_email WHERE normalized_email IS NOT NULL` (allows many `NULL`-email walk-ins, blocks duplicate real emails!) and `uq_business_invitations_pending_email WHERE status = 'pending'` (allows re-inviting someone whose old invite expired!). |
| **`CHECK` Constraint** | Boolean rule checked by PostgreSQL on every `INSERT`/`UPDATE`. | `ck_appointments_time_order` (`end_at > start_at`), `ck_businesses_slug_format` (regex), `ck_payments_amount_positive` (`amount > 0`), plus all 13 enum whitelists (`43` total CHECKs!). |
| **Index** | Sorted B-Tree lookup structure that speeds up `WHERE`/`ORDER BY` queries. | `ix_appointment_services_staff_window (business_id, staff_member_id, start_at, end_at)` makes availability overlap lookups fast. |
| **`NOT NULL` & Defaults** | Prevents missing required fields and supplies fallback values. | `is_active` defaults to `true`; `created_at`/`updated_at` default to `now()`; `appointments.status` defaults to `'pending'`. |
| **`ON DELETE RESTRICT`** | Blocks deleting a parent row if child rows still reference it (protects history!). | Used on **all 37 custom business FKs** — you cannot accidentally delete a `Service` or `Business` and wipe out historical `appointments` or `payments`! Soft-deactivate (`is_active = false`) instead. |
| **`ON DELETE CASCADE`** | Deleting a parent automatically deletes child rows. | Used **only** on the `6` standard ASP.NET Core Identity internal tables (`asp_net_user_claims`, `asp_net_user_roles`, etc.). |
| **`ON DELETE SET NULL`** | Deleting a referenced row sets the FK column to `NULL`. | Used on `fk_refresh_tokens_replaced_by_token_id` so cleaning up a newer token doesn't break the older token row. |

#### Why the 5 Composite Alternate Keys Are a Superpower for Multi-Tenancy
Suppose `Business A` owns `Appointment 1`, and a buggy controller accidentally passes `Customer 99` (who belongs to `Business B`).
- With a normal single-column FK (`business_customer_id → business_customers.id`), PostgreSQL would **allow** that cross-tenant corruption!
- Because `business_customers` declares **Composite Alternate Key `uq_business_customers_business_id_id (business_id, id)`** and `appointments` declares **Composite FK `(business_id, business_customer_id) → business_customers(business_id, id)`**, PostgreSQL **physically rejects** the `INSERT` with a foreign-key violation! The same protection guards `services`, `staff_members`, `appointments`, and `payments` across all `13` composite tenant FKs.

---

### 5. PostgreSQL Data Types Used in Olgax Book

| PostgreSQL Type | C# Type | Actual Columns | Why Chosen |
|---|---|---|---|
| **`uuid`** | `Guid` | All PKs/FKs (`id`, `business_id`, `token_family_id`) | Non-guessable, safe against ID enumeration, globally unique without DB round-trip. |
| **`varchar(n)` / `text`** | `string` | `businesses.name` (`varchar(200)`), `slug` (`varchar(100)`), `notes` (`text`) | Bounded length for indexed/UI strings; unbounded `text` for freeform notes/reasons. |
| **`numeric(12,2)`** | `decimal` | `services.price`, `appointments.total_amount`, `appointment_services.unit_price_snapshot`, `payments.amount`, `refunds.amount` | Exact base-10 decimal math up to `9,999,999,999.99`. **Never use `float`/`double`** because binary floating-point produces rounding bugs like `0.1 + 0.2 = 0.30000000000000004`! |
| **`char(3)`** | `string` | `businesses.currency`, `appointments.currency`, `payments.currency` | Fixed 3-character ISO 4217 code (`'LKR'`, `'USD'`), paired with regex `CHECK (currency ~ '^[A-Z]{3}$')`. |
| **`jsonb`** | `string` | `business_settings.setting_value`, `business_audit_logs.metadata` | Binary-parsed JSON for genuinely variable schemas (settings values & audit metadata). We do **not** make every column `jsonb` because relational columns give strict types, FKs, `CHECK` constraints, and fast indexes. |
| **`date`** | `DateOnly` | `business_holidays.date`, `staff_schedules.effective_from` / `effective_to` | Pure calendar date (`2026-12-25`) with no timezone shift risk. |
| **`time`** | `TimeOnly` | `business_operating_hours.start_time`/`end_time`, `staff_schedules.start_time`/`end_time` | Local wall-clock opening/shift hours (`09:00:00`–`17:00:00`) interpreted in `businesses.time_zone` so daylight saving / timezone changes don't shift opening hours. |
| **`timestamptz`** | `DateTimeOffset` | `appointments.start_at`/`end_at`, `created_at`, `updated_at`, `paid_at`, `expires_at` | Stores exact absolute instants in **UTC**, avoiding ambiguity across servers and time zones. |
| **`integer`** | `int` / `DayOfWeek` | `duration_minutes`, `sequence_order`, `day_of_week` (`0–6`), `access_failed_count` | Exact whole numbers for durations, ordering, and weekday indices (`0`=Sunday..`6`=Saturday). |
| **`boolean`** | `bool` | `businesses.is_active`, `services.is_active`, `staff_members.is_active`, `asp_net_users.is_active` | Clear true/false soft-deactivation flags. |

---

### 6. Enum Mapping Deep Dive

- **Why C# enums instead of plain `string` properties?** Enums give compile-time typo safety (`AppointmentStatus.NoShow` cannot be misspelled as `"no_shwo"`), autocomplete, and exhaustive `switch` checks.
- **Why convert enums to lowercase `snake_case` strings in PostgreSQL (instead of integers `0, 1, 2`)?**
  - If stored as integers, anyone reading `status = 4` in pgAdmin cannot tell what `4` means, and reordering enum values in C# silently corrupts existing database rows!
  - Instead, `EnumSnakeCaseConverter<TEnum>` (`Infrastructure/Persistence/Configurations/EnumSnakeCaseConverter.cs`) converts `AppointmentStatus.NoShow` → `"no_show"` on write and `"no_show"` → `AppointmentStatus.NoShow` on read.
- **Three layers working together (Real Example: `Appointment.BookingSource`):**
  1. **C# Domain Enum:** `BookingSource.PublicBooking` (`Domain/Modules/Booking/Enums/BookingSource.cs`).
  2. **API JSON Wire Value (`Program.cs`):** `JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)` serializes it as `"publicBooking"`.
  3. **PostgreSQL Stored Value + `CHECK` (`EnumConfigurations.cs`):** `EnumSnakeCaseConverter<BookingSource>` stores `'public_booking'`, and `ck_appointments_booking_source` enforces `booking_source IN ('public_booking', 'internal_staff')` so even raw SQL cannot insert garbage!
- **Defaults configured in `EnumConfigurations.cs`:** `BusinessMembership.Status` → `Active` (`'active'`), `BusinessInvitation.Status` → `Pending` (`'pending'`), `Appointment.Status` → `Pending` (`'pending'`), `Notification.Channel` → `Email` (`'email'`).
- **Why `AppointmentPaymentStatus` is NOT in `EnumConfigurations.cs`:** Look at its XML comment in `AppointmentPaymentStatus.cs`: *"Derived appointment-level aggregate payment status (D4, Q16). Not persisted in the database."* It is computed from `payments` and `refunds` rows at read time so it can never disagree with the underlying ledger.

---

## PART E — Entity Framework Core, Migrations and Design-Time Factory

### 1. How All EF Core Pieces Fit Together

1. **`OlgaxBookDbContext`** (`Infrastructure/Persistence/OlgaxBookDbContext.cs`): Inherits from `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`. It is the central bridge between C# and PostgreSQL:
   - Exposes `19` custom **`DbSet<TEntity>`** properties (e.g., `public DbSet<Appointment> Appointments => Set<Appointment>();`). A `DbSet<T>` is **not** a database table itself—it is an EF Core query/change-tracking gateway representing a table so you can run LINQ (`_dbContext.Appointments.Where(...)`) and stage inserts/updates (`Add`, `Remove`, `SaveChangesAsync`).
   - Overrides `SaveChanges` and `SaveChangesAsync` to call **`ApplyUtcAuditTimestamps()`**, automatically stamping `DateTimeOffset.UtcNow` onto `CreatedAt`/`UpdatedAt` (and blocking accidental overwrites of `CreatedAt` on updates).
   - Inside `OnModelCreating(ModelBuilder modelBuilder)`:
     1. Calls `base.OnModelCreating(modelBuilder)` (loads ASP.NET Core Identity defaults).
     2. Renames and configures all 7 Identity tables (`asp_net_users`, `asp_net_roles`, etc.) in `snake_case`.
     3. Calls `EnumConfigurations.ConfigureEnums(modelBuilder)` to register `EnumSnakeCaseConverter<TEnum>` and `13` enum `CHECK` constraints.
     4. Calls **`modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly);`**, which uses reflection to automatically discover and run all `19` `IEntityTypeConfiguration<T>` classes in `OlgaxBook.Infrastructure`!
- **Why separate `IEntityTypeConfiguration<T>` classes instead of putting everything inside `OlgaxBookDbContext`?** With 26 tables, putting all column lengths, composite keys, FKs, CHECKs, and indexes into `OnModelCreating` would create a 1,800-line monster file causing constant Git merge conflicts across all five teammates. One configuration class per entity keeps every module clean, readable, and isolated.

### 2. The Complete Migration Lifecycle

- **What is a migration?** Version-controlled C# code describing how to evolve a database schema safely from one version to the next (like Git commits for your database structure).
- **Why we generated `20261202180231_001_PlatformBaseline`:** After the physical database schema (`Q1`–`Q20`, `26` tables) was approved via delegated Project Lead authority on `2026-12-02`, we generated one clean baseline migration (`001_PlatformBaseline`) so every teammate builds on the exact same 26 tables instead of five conflicting initial migrations.
- **The three generated files in `Infrastructure/Persistence/Migrations/`:**
  1. **`20261202180231_001_PlatformBaseline.cs` (`1,187` lines):** Contains `Up(MigrationBuilder)` (creates all `26` tables in strict FK order—`asp_net_roles`, `asp_net_users`, `businesses` first, down to `appointment_services`, `notifications`, `payments`, `refunds`—plus `26` PKs, `5` alternate keys, `44` FKs, `43` CHECK constraints, and `54` indexes) and `Down(MigrationBuilder)` (drops all `26` tables in reverse FK order for rollback).
  2. **`20261202180231_001_PlatformBaseline.Designer.cs` (`2,117` lines):** Auto-generated attribute metadata (`[DbContext]`, `[Migration("20261202180231_001_PlatformBaseline")]`) and the exact model snapshot at the moment that migration was generated (needed by EF Core if you ever roll back to an older migration).
  3. **`OlgaxBookDbContextModelSnapshot.cs` (`2,114` lines):** Represents the **current** cumulative model across all migrations. When you later change an entity and run `dotnet ef migrations add`, EF Core compares your new `OlgaxBookDbContext` model against `OlgaxBookDbContextModelSnapshot.cs` and generates **only the diff** (e.g., `AddColumn`).
- **What `__EFMigrationsHistory` does:** When `dotnet ef database update` runs against PostgreSQL, EF Core creates a small tracking table called `__ef_migrations_history` with columns `migration_id` and `product_version`. Before running a migration, EF checks this table so each migration runs **once and only once**. *(Note: This guide inspects migration source files only and does not claim whether your local database currently has `001_PlatformBaseline` applied—verify locally with pgAdmin or `dotnet ef migrations list`.)*
- **Four different migration actions (Never confuse them!):**
  1. **Generating a migration (`dotnet ef migrations add <Name>`):** Writes C# migration files in your repo. Does **not** touch PostgreSQL!
  2. **Applying a migration (`dotnet ef database update`):** Connects to PostgreSQL, checks `__ef_migrations_history`, executes pending `Up()` SQL inside transactions, and records each migration ID.
  3. **Generating SQL (`dotnet ef migrations script --idempotent`):** Outputs a `.sql` review/deployment script without modifying any database.
  4. **Manually executing SQL (e.g., `ALTER TABLE` in pgAdmin):** Bypasses EF Core completely, causing schema drift between your database and `OlgaxBookDbContextModelSnapshot.cs`. **Forbidden** for team schema changes!
- **When an entity changes later (Team Review Workflow):**
  1. Discuss impact across affected modules and update `docs/architecture/physical-database-schema.md`.
  2. Update the Domain entity + `IEntityTypeConfiguration<T>`.
  3. **One developer** generates a single descriptive migration (`dotnet ef migrations add ...`), inspects the generated `Up()`/`Down()` C# carefully, and submits it in a PR to `develop`.
  4. Once merged, teammates simply pull `develop` and run `dotnet ef database update` — **never** regenerate the same migration independently!

### 3. Understanding `OlgaxBookDbContextFactory` (Design-Time Factory)

Look at `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContextFactory.cs`:
- **Why does EF Core need it?** When you run `dotnet ef migrations add`, EF Core CLI needs an instance of `OlgaxBookDbContext` at **design time** (without starting the full web server). Because `Program.cs` throws an exception if `ConnectionStrings:DefaultConnection` is missing, EF Core looks for a class implementing `IDesignTimeDbContextFactory<OlgaxBookDbContext>`.
- **How ours works:**
  1. Checks environment variable `ConnectionStrings__DefaultConnection`.
  2. Falls back to `OLGAX_DESIGNTIME_CONNECTION`.
  3. Falls back to `OfflineDesignTimePlaceholderConnectionString` (`"Host=localhost;Port=5432;Database=olgax_book_designtime;Username=postgres"` — **no password, no secret**).
  4. Builds a minimal `ServiceCollection`, calls `services.AddInfrastructure(connectionString)`, and returns `OlgaxBookDbContext`.
- **Critical safety rule:** The offline placeholder exists **only** so `dotnet ef migrations add` can inspect the C# model offline without needing a live database or real credentials. When running `dotnet ef database update`, always pass `--startup-project backend/src/OlgaxBook.API` with `ConnectionStrings:DefaultConnection` set in User Secrets (or set `ConnectionStrings__DefaultConnection`) so EF Core updates your real local `olgax_book` database—never the placeholder name!

---

## PART F — Docker Setup & Team Database Workflow

### 1. Actual `compose.yaml` Breakdown

In the repository root, `compose.yaml` defines **one service (`postgres`)**:
- **Docker Image:** `postgres:17-alpine` (lightweight Alpine Linux blueprint containing PostgreSQL 17).
- **Container Name:** `olgax-book-postgres` (`restart: unless-stopped`).
- **Ports:** `"5432:5432"` — maps Host port `5432` (your laptop) → Container port `5432` (inside Docker).
- **Environment Variables:**
  - `POSTGRES_DB: ${POSTGRES_DB:-olgax_book}` (defaults to `olgax_book`)
  - `POSTGRES_USER: ${POSTGRES_USER:-olgax}` (defaults to `olgax`)
  - `POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD in .env}` (required from your gitignored local `.env` file, copied from `.env.example`)
- **Persistent Volume:** `olgax_book_postgres_data:/var/lib/postgresql/data` — stores PostgreSQL's actual disk files outside the container filesystem.
- **Health Check:** Runs `pg_isready -U ${POSTGRES_USER:-olgax} -d ${POSTGRES_DB:-olgax_book}` every `5s` (`timeout: 5s`, `retries: 5`).

| Term | Simple Analogy | In Olgax Book |
|---|---|---|
| **Docker Image** | Read-only recipe / ISO installer | `postgres:17-alpine` |
| **Docker Container** | Running isolated virtual box created from the image | `olgax-book-postgres` |
| **Docker Volume** | External hard drive plugged into the container | `olgax_book_postgres_data` |
| **PostgreSQL Server** | Database engine process running inside the container | PostgreSQL 17 listening on port `5432` |
| **Database** | One logical database hosted by that server | `olgax_book` (holding schema `public` & 26 tables) |

- **Stopping vs. Deleting Volume:** `docker compose stop` or `docker compose down` stops/removes the container while **keeping `olgax_book_postgres_data` intact**, so your tables and test rows are still there next time you run `docker compose up -d`. Never run `docker compose down -v` casually because `-v` deletes the volume and wipes your local database!

### 2. Team Local Database Workflow (Independent Databases per Developer)

Each of the five teammates runs their **own independent local PostgreSQL container and volume** on their own laptop. We do **not** share one developer's Docker volume—instead, **Git migration files (`Migrations/*.cs`)** guarantee all five laptops create the exact same 26 tables!

```bash
# 1. Clone repo & switch to develop (run once; later just pull develop)
git clone https://github.com/OLGAX-com/olgax-booking.git
cd olgax-booking
git switch develop
git pull origin develop

# 2. Configure local Docker env file (replace placeholder password; NEVER commit .env)
cp .env.example .env

# 3. Start PostgreSQL 17 container and verify "(healthy)"
docker compose up -d
docker compose ps

# 4. Store your local API connection string in .NET User Secrets (outside Git)
dotnet user-secrets --project backend/src/OlgaxBook.API \
  set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=olgax_book;Username=olgax;Password=<your_local_password>"

# 5. Apply existing EF Core migrations to your local database
dotnet ef database update \
  --project backend/src/OlgaxBook.Infrastructure \
  --startup-project backend/src/OlgaxBook.API

# 6. Run the API and verify /api/health (in a second terminal)
dotnet run --project backend/src/OlgaxBook.API --launch-profile http
curl -i http://localhost:5208/api/health
```
Then connect **pgAdmin 4** to `localhost:5432`, database `olgax_book`, username `olgax` (using your `.env` password) to inspect the `26` tables + `__ef_migrations_history` in read-only mode.

---

## PART G — Complete Request Execution Flow & Multi-Tenancy

### 1. How a Future Haircut Booking Request Will Travel Through Our Backend

> **Honest Status Warning:** Today, only `GET /api/health` (`HealthController.cs`) is implemented. The haircut booking flow below is our **intended `[Planned]` architecture** (Wave 3 — `OLGAXBOOK-34`, `35`, `36`), showing exactly which parts are `[Implemented]` vs. `[Planned]`.

```mermaid
sequenceDiagram
    participant React as React Frontend (Planned SF-08 & M2 UI)
    participant Pipe as ASP.NET Pipeline (Program.cs — Implemented)
    participant Ctrl as PublicAppointmentsController (Planned M2)
    participant App as CreateAppointmentHandler (Planned M2 + M3)
    participant EF as OlgaxBookDbContext + EF Core (Implemented)
    participant PG as PostgreSQL 17 (Implemented 26-Table Schema)

    React->>Pipe: 1. POST /api/v1/public/businesses/{businessId}/appointments (JSON DTO)
    Pipe->>Pipe: 2. ExceptionHandler -> CORS -> RateLimiter (Implemented; /public/* policy Planned)
    Pipe->>Ctrl: 3. Route to thin controller & deserialize camelCase DTO
    Ctrl->>App: 4. Delegate command (ignoring any client prices/totals/status)
    App->>EF: 5. Begin Transaction + SELECT ... FOR UPDATE on StaffMember (Id ASC) (Planned D5)
    EF->>PG: 6. Lock staff rows, re-check availability, resolve BusinessCustomer (D7)
    alt Slot taken concurrently
        App-->>Pipe: Throw ConflictException (Implemented exception class)
        Pipe-->>React: 409 Conflict ProblemDetails + traceId (Implemented GlobalExceptionHandler)
    else Slot available
        App->>EF: 7. Add Appointment + AppointmentService snapshots (ApplyUtcAuditTimestamps — Implemented)
        EF->>PG: 8. INSERT rows (PostgreSQL enforces composite FKs & 43 CHECK constraints — Implemented)
        PG-->>EF: 9. Commit succeeded
        App-->>Ctrl: 10. Return PublicAppointmentConfirmationResponse DTO
        Ctrl-->>React: 11. 201 Created JSON + emit AppointmentCreated event (Planned SF-06 -> M4)
    end
```

### 2. Multi-Tenancy and Data Isolation (Two-Business Example)

**Multi-tenancy** means one running Olgax Book server and one PostgreSQL database safely serve multiple independent organizations — for example, **Business A ("Colombo Cuts")** and **Business B ("Kandy Dental Clinic")** — with zero data leakage between them.

- **Workspace model:** Each business is a row in `businesses`. One global user (*Nimal* in `asp_net_users`) can have two rows in `business_memberships`: `Owner` at *Colombo Cuts* and `Staff` at *Kandy Dental Clinic*.
- **Defense in Depth (Two Independent Layers of Protection):**
  1. **Database-Level Isolation (`[Implemented]` in `001_PlatformBaseline`):**
     - Every business-owned table carries `business_id NOT NULL`.
     - Five parent tables (`services`, `staff_members`, `business_customers`, `appointments`, `payments`) expose composite alternate keys `(business_id, id)`.
     - All `13` cross-entity FKs include `business_id` (e.g., `(business_id, business_customer_id)` on `appointments`). Even if application code had a bug, PostgreSQL **refuses** to link a *Kandy Dental* customer to a *Colombo Cuts* appointment!
  2. **Application & API-Level Authorization (`[Planned]` — `SF-03`, `OLGAXBOOK-4`):**
     - Every protected route `/api/v1/businesses/{businessId}/...` reads `ICurrentUser.UserId` from the validated JWT (`SF-02`) and queries PostgreSQL for an **`Active` `BusinessMembership`** matching `(businessId, userId)` and the required role (`D2`).
     - If *Colombo Cuts*'s owner swaps `{businessId}` in the URL to *Kandy Dental*'s ID → **`403 Forbidden`**. If they pass their own `{businessId}` in the URL but paste a *Kandy Dental* `appointmentId` → query filters `.Where(a => a.BusinessId == businessId && a.Id == appointmentId)` → **`404 Not Found`** (`D8`).
- **Why frontend filtering alone is NEVER enough:** Any user can open browser DevTools, Postman, or `curl` and send any `{businessId}` or `appointmentId` directly to the API. React UI filtering is only for user convenience; **real security must always live in the backend and database**.

---

## PART H — Learn the Code: Important File Walkthroughs (`22` Priority Files)

Rather than reading hundreds of boilerplate lines, study the **purpose, key mechanism, failure mode, and likely viva question** for every core file below.

### 1. `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContext.cs`
- **Purpose:** The EF Core database gateway inheriting `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`, exposing `19` custom `DbSet<T>` properties, stamping UTC timestamps, and wiring all `26` tables.
- **Key Blocks:**
  - `SaveChanges` / `SaveChangesAsync` overrides calling `ApplyUtcAuditTimestamps()`.
  - `ApplyCreatedTimestamp` prevents `CreatedAt` from being overwritten on `EntityState.Modified` (`createdAtProperty.IsModified = false`).
  - `OnModelCreating`: calls `base.OnModelCreating(modelBuilder)`, configures all 7 `asp_net_*` tables, invokes `EnumConfigurations.ConfigureEnums(modelBuilder)`, and finishes with `modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly)`.
- **Why written this way:** Centralizes UTC audit rules and auto-discovers all `IEntityTypeConfiguration<T>` files without hardcoding 19 manual `ApplyConfiguration(...)` lines.
- **What breaks if removed:** Removing `base.OnModelCreating` breaks ASP.NET Core Identity keys (`pk_asp_net_user_roles`, etc.); removing `ApplyConfigurationsFromAssembly` makes EF Core fall back to default column names/types and drops all `43` CHECKs and composite tenant FKs!
- **Practical example:** Saving a new `Service` automatically fills `CreatedAt` and `UpdatedAt` with `DateTimeOffset.UtcNow`.
- **Viva question:** *"How does `OlgaxBookDbContext` discover `AppointmentConfiguration` without referencing it by name?"* → Via `ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly)`.

### 2. `backend/src/OlgaxBook.Infrastructure/Persistence/Identity/ApplicationUser.cs`
- **Purpose:** Extends `IdentityUser<Guid>` with Olgax Book's global user fields (`FullName`, `IsActive = true`, `CreatedAt`, `UpdatedAt`).
- **Why written this way:** Lives in `Infrastructure` (not `Domain`) so `OlgaxBook.Domain` stays completely free of ASP.NET Core Identity package references.
- **What breaks if removed:** Identity has no place to store `full_name` or global `is_active` account suspension.
- **Practical example:** Suspending an abusive account sets `IsActive = false` so login (`M1-F02`) rejects them with `403`.
- **Viva question:** *"Why isn't `ApplicationUser` inside `OlgaxBook.Domain`?"* → Because inheriting `IdentityUser<Guid>` would force `Domain` to depend on `Microsoft.AspNetCore.Identity`.

### 3. `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContextFactory.cs`
- **Purpose:** Implements `IDesignTimeDbContextFactory<OlgaxBookDbContext>` for EF Core CLI tooling (`dotnet ef`).
- **Key Blocks:** Reads `ConnectionStrings__DefaultConnection` → `OLGAX_DESIGNTIME_CONNECTION` → `OfflineDesignTimePlaceholderConnectionString`, builds a DI `ServiceCollection`, and calls `services.AddInfrastructure(connectionString)`. Notice the comment explaining why `serviceProvider` is **not** wrapped in `using` (disposing it early would kill services needed by the returned `DbContext`).
- **What breaks if removed:** Running `dotnet ef migrations add` without a live connection string in `Program.cs` crashes with `Database connection string 'DefaultConnection' is missing`.
- **Viva question:** *"Does `OlgaxBookDbContextFactory` connect to the placeholder database `olgax_book_designtime` during `migrations add`?"* → No; `migrations add` only inspects C# model metadata offline.

### 4. `backend/src/OlgaxBook.Infrastructure/Extensions/DependencyInjection.cs`
- **Purpose:** Single extension method `AddInfrastructure(this IServiceCollection services, string connectionString)` called from `Program.cs` and `OlgaxBookDbContextFactory`.
- **Key Blocks:** `AddDbContext<OlgaxBookDbContext>(options => options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention())` and `AddIdentityCore<ApplicationUser>(options => options.Stores.SchemaVersion = IdentitySchemaVersions.Version2).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<OlgaxBookDbContext>()`.
- **What breaks if removed:** Removing `.UseSnakeCaseNamingConvention()` makes EF Core look for PascalCase `"StartAt"` columns instead of `"start_at"`, breaking every query; removing `Version2` adds unwanted passkey tables in .NET 10!
- **Viva question:** *"Why did you set `IdentitySchemaVersions.Version2`?"* → To stick to the 7 standard Identity tables and exclude WebAuthn passkey tables (`asp_net_user_passkeys`), which are out of MVP scope (`Q13`).

### 5. `backend/src/OlgaxBook.Infrastructure/Persistence/Configurations/EnumSnakeCaseConverter.cs`
- **Purpose:** Generic `ValueConverter<TEnum, string>` converting C# `PascalCase` enums (`ExtraAvailability`) ↔ PostgreSQL lowercase `snake_case` (`extra_availability`).
- **Key Blocks:** `ToSnakeCase` inserts `_` before uppercase letters after index 0 and lowercases; `FromSnakeCase` splits on `_`, rebuilds `PascalCase`, validates `Enum.TryParse` + `Enum.IsDefined`, and throws `InvalidOperationException` on unknown values.
- **What breaks if removed:** EF Core defaults to storing enums as opaque integers (`0, 1, 2`), breaking all `13` string `CHECK` constraints (`Q2`, `Q9`).
- **Viva question:** *"What happens if corrupted raw SQL puts `'unknown_value'` in `appointments.status`?"* → First, PostgreSQL's `ck_appointments_status` `CHECK` blocks the insert; second, `FromSnakeCase` throws `InvalidOperationException` instead of silently parsing garbage.

### 6. `backend/src/OlgaxBook.Infrastructure/Persistence/Configurations/EnumConfigurations.cs`
- **Purpose:** Centralized static class configuring every persisted enum property's converter, `HasMaxLength`, default value, and PostgreSQL `CHECK` constraint across `7` entities (`13` enum columns total).
- **What breaks if removed:** Invalid enum strings could slip past PostgreSQL, and enum columns would revert to integers.
- **Viva question:** *"Why isn't `AppointmentPaymentStatus` listed in `EnumConfigurations.cs`?"* → Because it is a derived aggregate status computed from `payments` and `refunds`, not a persisted column.

### 7. `backend/src/OlgaxBook.Domain/Common/BaseEntity.cs` & 8. `AuditableEntity.cs`
- **Purpose:** `BaseEntity` gives every standard entity `public Guid Id { get; set; }`; `AuditableEntity : BaseEntity` adds `DateTimeOffset CreatedAt` and `UpdatedAt`.
- **Why two base classes?** Immutable or append-only tables (`RefreshToken`, `Notification`, `BusinessAuditLog`, `AppointmentService`) don't have an `UpdatedAt` column, and `BusinessSetting` only has `UpdatedAt`, while `StaffService` doesn't even inherit `BaseEntity` because it uses a 3-column composite PK!
- **What breaks if removed:** Every entity would repeat `Guid Id` and `ApplyUtcAuditTimestamps()` could not stamp `case AuditableEntity:` generically.
- **Viva question:** *"Why doesn't `StaffService` inherit from `BaseEntity`?"* → Because its primary key is the composite key `(BusinessId, StaffMemberId, ServiceId)`, not a surrogate `Id`.

### 9. `backend/src/OlgaxBook.Domain/Modules/Platform/Entities/Business.cs`
- **Purpose:** Workspace tenant root (`Name`, `Slug`, `IsActive = true`, `TimeZone`, `Currency`) with `11` child collection navigation properties.
- **Why written this way:** `Business` *is* the workspace (no separate `Workspace` entity). `TimeZone` stores an IANA zone (`Asia/Colombo`) and `Currency` stores ISO 4217 (`LKR`).
- **What breaks if `TimeZone` is removed:** Recurring opening hours, staff shifts, and Dashboard "today" cannot be converted accurately to UTC instants.
- **Viva question:** *"Why store `Currency` on `Business`, `Appointment`, AND `Payment`?"* → `Business.Currency` is the current workspace default, while `Appointment.Currency` and `Payment.Currency` snapshot the currency active at booking/payment time so future currency changes never corrupt historical records (`D6`).

### 10. `backend/src/OlgaxBook.Domain/Modules/Platform/Entities/BusinessMembership.cs`
- **Purpose:** Connects a global `UserId` to a `BusinessId` with `BusinessRole` (`Owner`/`Admin`/`Staff`), `BusinessMembershipStatus` (`Active`/`Suspended`/`Revoked`), `JoinedAt`, and nullable `RevokedAt`.
- **Why written this way:** Supports multiple owners per business and one user belonging to multiple businesses, while retaining revoked rows instead of deleting history (`Q3`).
- **What breaks if `Business` only had `OwnerUserId`:** A salon with two co-owners could never share ownership cleanly.
- **Viva question:** *"Why isn't `Invited` a status in `BusinessMembershipStatus`?"* → Pending invitations live in `BusinessInvitation`; `BusinessMembership` only represents accepted/active/suspended/revoked members (`Q3`, `Q14`).

### 11. `backend/src/OlgaxBook.Domain/Modules/Booking/Entities/Appointment.cs` & 12. `AppointmentService.cs`
- **Purpose:** `Appointment` holds booking header metadata (`BusinessCustomerId`, `StartAt`, `EndAt`, `Status`, `BookingSource`, `Currency`, `TotalAmount`, `CancelledAt`), while `AppointmentService` holds each sequential service line (`SequenceOrder`, `ServiceId`, required `StaffMemberId`, `ServiceNameSnapshot`, `DurationMinutesSnapshot`, `UnitPriceSnapshot`, per-line `StartAt`/`EndAt`).
- **What breaks if merged into one table:** Customers could only book one service at a time, and two different staff couldn't perform consecutive services in one booking.
- **What breaks if snapshot fields are removed:** Updating a service's price or name later would rewrite past invoices and revenue analytics!
- **Viva question:** *"If a customer clicks 'Any available staff', why is `AppointmentService.StaffMemberId` non-nullable?"* → Because "Any available" is only a request preference; once confirmed, the backend assigns and saves a concrete staff member (`Q4`).

### 13. `backend/src/OlgaxBook.Domain/Modules/ResourceManagement/Entities/StaffService.cs`
- **Purpose:** Explicit M:N join entity between `StaffMember` and `Service` within a `Business` (`BusinessId`, `StaffMemberId`, `ServiceId`, `CreatedAt`).
- **Why written this way:** Carrying `BusinessId` lets `StaffServiceConfiguration` use composite FKs `(BusinessId, StaffMemberId)` and `(BusinessId, ServiceId)` so a staff member from Business A can never be linked to a service from Business B!
- **What breaks if removed:** Availability logic cannot tell which staff are qualified to perform which services.
- **Viva question:** *"Why does `StaffService` have a 3-column composite PK?"* → `(BusinessId, StaffMemberId, ServiceId)` uniquely identifies the pairing, guarantees no duplicate assignments, and enforces tenant isolation.

### 14. `backend/src/OlgaxBook.Domain/Modules/Integrations/Entities/Payment.cs` & 15. `Refund.cs`
- **Purpose:** `Payment` records each payment attempt (`Amount`, `Currency`, `PaymentType`, `PaymentStatus`, `PaymentMethod`, optional gateway fields, `PaidAt`) with `ICollection<Refund> Refunds`; `Refund` records individual partial/full refunds (`PaymentId`, `Amount`, `Reason`, `Status`).
- **What breaks if `Refund` were just a `RefundedAmount` column on `Payment`:** You would lose history of multiple partial refunds, individual reasons, pending vs. failed refund attempts, and refund timestamps (`D9`).
- **Viva question:** *"If a payment fails (`PaymentStatus = Failed`), does it count toward `PaidAmount`?"* → No! Only `Succeeded` payments count toward gross paid, and only `Succeeded` refunds subtract from it.

### 16–20. Five Representative `IEntityTypeConfiguration<T>` Classes (One per Module)

| Module | File | Key Mapping Highlights & What Breaks If Removed |
|---|---|---|
| **M1** | `Configurations/BusinessConfiguration.cs` | Maps `"businesses"`, regex CHECKs `ck_businesses_slug_format` & `ck_businesses_currency_format`, `char(3)` fixed currency, unique `uq_businesses_slug`. *Without it:* Duplicate/invalid slugs like `"My Salon!"` could enter DB. |
| **M2** | `Configurations/AppointmentConfiguration.cs` | Maps `"appointments"`, **Alternate Key `uq_appointments_business_id_id`**, composite FK `fk_appointments_business_customer`, `HasPrecision(12,2)`, `ck_appointments_time_order` (`end_at > start_at`), `ck_appointments_cancelled_at`, and 3 query indexes. *Without it:* Cross-business customer bookings and inverted start/end times would be allowed by DB. |
| **M3** | `Configurations/BusinessCustomerConfiguration.cs` | Maps `"business_customers"`, **Alternate Key `uq_business_customers_business_id_id`**, email-trim consistency CHECK, and **two partial unique indexes** (`WHERE normalized_email IS NOT NULL` and `WHERE user_id IS NOT NULL`). *Without the filter:* Only ONE walk-in customer with `null` email could exist per business! |
| **M4** | `Configurations/PaymentConfiguration.cs` | Maps `"payments"`, **Alternate Key `uq_payments_business_id_id`**, composite FK to `appointments`, `amount > 0`, `HasPrecision(12,2)`, and partial revenue index `ix_payments_business_paid_at WHERE payment_status = 'succeeded'`. *Without it:* Zero/negative payments could be saved and `refunds` couldn't attach via composite tenant FK. |
| **M5** | `Configurations/BusinessSettingConfiguration.cs` | Maps `"business_settings"`, `HasColumnType("jsonb")` on `SettingValue`, `btrim(setting_key) <> ''` CHECK, and `UNIQUE (business_id, setting_key)`. *Without it:* Duplicate keys for the same business or invalid JSON text could corrupt policy reads. |

### 21. `.../Migrations/20261202180231_001_PlatformBaseline.cs` & 22. `OlgaxBookDbContextModelSnapshot.cs`
- **Purpose:** `001_PlatformBaseline.cs` (`1,187` lines) is the executable DDL script (`Up()` creates all `26` tables, `44` FKs, `43` CHECKs, `54` indexes, `5` alternate keys; `Down()` drops all `26` tables in reverse order). `OlgaxBookDbContextModelSnapshot.cs` (`2,114` lines) records the full model state after `001_PlatformBaseline` so EF Core can calculate incremental diffs for future migrations.
- **What breaks if `ModelSnapshot` is deleted or hand-edited:** Next time anyone runs `dotnet ef migrations add`, EF Core thinks the database is empty and tries to recreate all 26 tables from scratch!
- **Viva question:** *"Why did `001_PlatformBaseline` create `businesses` before `appointments` and `payments` before `refunds`?"* → Because foreign keys require parent tables to exist before child tables can reference them (and `Down()` drops them in reverse order!).

---

## PART I — Supervisor Viva Preparation (`65` Questions & Answers)

### Architectural Decision Summary Cards (What / Why / Alternatives / Trade-offs)

| Decision | What We Chose | Why We Chose It | Alternatives Considered | Why Not Alternatives | Main Trade-off |
|---|---|---|---|---|---|
| **App Topology** | Modular Monolith (`1` API + `1` PostgreSQL DB) | Simple local Docker setup, ACID transactions across booking/staff/customer, clean 5-module ownership | Microservices; Unstructured single-project API | Microservices add distributed transaction & DevOps overhead; flat monolith becomes spaghetti code | Must enforce discipline via code review so modules don't bypass Application contracts |
| **Layering** | 4-Layer Clean Architecture (`Domain`, `Application`, `Infrastructure`, `API`) | Keeps `Domain` pure/testable, isolates EF Core & HTTP, clear dependency rules | 2-tier (Controllers → DbContext directly) | 2-tier mixes HTTP, SQL, and business rules, making unit testing hard | Slightly more boilerplate classes (`DTO`s + `IEntityTypeConfiguration`) |
| **Database** | PostgreSQL 17 (`Npgsql`) | Row locks (`SELECT ... FOR UPDATE`), regex CHECKs, partial unique indexes, `JSONB`, `TIMESTAMPTZ`, `NUMERIC` | SQLite; MySQL; MongoDB | SQLite lacks real concurrency locks; MongoDB lacks relational FKs/composite tenant checks | Requires Docker or local Postgres install |
| **ORM** | EF Core 10 + Fluent `IEntityTypeConfiguration<T>` | Strongly-typed LINQ, automated migrations, model snapshot, Identity integration | Raw ADO.NET/SQL; Dapper only | Raw SQL increases boilerplate & SQL-typo bugs for 26 tables | Must watch generated SQL / N+1 queries (we can still use raw SQL `FOR UPDATE` where needed) |
| **Primary Keys** | `UUID` (`Guid`) | Prevents ID enumeration (`/appointments/1, 2, 3`), client/app-safe generation | `int` / `bigint` auto-increment | Predictable sequential IDs leak business counts and encourage probing | Slightly larger index size (`16` bytes vs `4`–`8` bytes) |
| **Enum Storage** | Lowercase `snake_case` `varchar` + `CHECK` constraints (`Q2`/`Q9`) | Human-readable in pgAdmin, safe against C# enum reordering, portable migrations | Integer ordinals (`0,1,2`); native PostgreSQL `ENUM` | Integers are unreadable & fragile; PG native `ENUM` alters are rigid in migrations | Slightly more storage than `int` (negligible at our scale) |
| **Auth Strategy (`D1`, Planned)** | ASP.NET Core Identity + 15m in-memory JWT + 7d hashed `HttpOnly` refresh cookie | Mitigates XSS (`localStorage` avoided) while allowing immediate server-side revocation (`refresh_tokens`) | JWT in `localStorage`; session cookies only | `localStorage` leaks tokens to XSS; pure stateless JWT cannot revoke cleanly | Requires CORS `AllowCredentials()` and refresh endpoint handling |

---

### 65 Supervisor Viva Questions & Model Verbal Answers

#### Topic 1 — Overall Architecture (`Q1`–`Q6`)

1. **Q: What is Olgax Book in one sentence?**  
   **A:** Olgax Book is an open-source, self-hostable multi-business appointment booking platform built with ASP.NET Core (.NET 10), EF Core 10, PostgreSQL 17, Docker Compose, and React + TypeScript.
2. **Q: Why did your team select `.NET 10` and ASP.NET Core Web API?**  
   **A:** It gives strong C# static typing, high performance, native `ProblemDetails` (`IExceptionHandler`), built-in OpenAPI (`Microsoft.AspNetCore.OpenApi`) and rate limiting, ASP.NET Core Identity, and mature PostgreSQL support via EF Core 10 and Npgsql.
3. **Q: What is currently implemented on `develop`, and what is still pending?**  
   **A:** Our **CP-0 Shared Foundation** is implemented: the 4-project solution, all 19 domain entities, 7 Identity tables, `OlgaxBookDbContext` with UTC audit timestamps, all EF configurations, `001_PlatformBaseline`, `GlobalExceptionHandler`, CORS, global rate limiting, `/openapi/v1.json`, and `GET /api/health`. All `/api/v1/*` business endpoints, JWT auth (`SF-02`), membership guard (`SF-03`), and xUnit test projects are planned and pending.
4. **Q: What is the difference between an entity and a DTO?**  
   **A:** An **entity** (`Appointment`) maps to a PostgreSQL table and contains internal fields/navigation properties. A **DTO** (like `MoneyResponse` or planned `PublicAppointmentConfirmationResponse`) is a purpose-built HTTP payload shape. We never expose EF entities directly from controllers to avoid leaking internal fields (like `PasswordHash`) or letting clients over-post fields like `TotalAmount` or `Status`.
5. **Q: Why does `OlgaxBook.API` return DTOs directly instead of wrapping every response in `{ success, data, message }`?**  
   **A:** HTTP status codes (`200`, `201`, `204`) already communicate success, and RFC 9457 `ProblemDetails` standardizes errors (`400`, `401`, `403`, `404`, `409`, `500`) with a `traceId`. Direct DTOs keep OpenAPI schemas and frontend parsing clean without redundant wrapper boilerplate.
6. **Q: *Follow-up:* Why does `HealthController` inject `OlgaxBookDbContext` directly if you follow Clean Architecture?**  
   **A:** `HealthController` (`GET /api/health`) is strictly an infrastructure readiness probe checking `_dbContext.Database.CanConnectAsync()`. All upcoming business feature controllers will call `OlgaxBook.Application` use cases rather than touching `OlgaxBookDbContext` directly.

#### Topic 2 — Clean Architecture (`Q7`–`Q11`)

7. **Q: Why did you use Clean Architecture?**  
   **A:** To separate pure business concepts (`Domain`) and workflows (`Application`) from database plumbing (`Infrastructure`) and HTTP delivery (`API`). That keeps business logic testable without a database and stops database or HTTP changes from rippling across the whole codebase.
8. **Q: What is the difference between compile-time dependency direction and runtime request flow?**  
   **A:** At **compile time**, outer layers depend inward (`API → Application & Infrastructure`, `Infrastructure → Application & Domain`, `Application → Domain`, `Domain → nothing`). At **runtime**, an HTTP request flows from `API` → `Application` → `Domain` / `Infrastructure` → PostgreSQL and returns back up to `API`.
9. **Q: Why does `OlgaxBook.API` reference `OlgaxBook.Infrastructure`?**  
   **A:** Only as the **composition root** in `Program.cs` so `builder.Services.AddInfrastructure(connectionString)` can register `OlgaxBookDbContext` and Identity in the DI container at startup.
10. **Q: Why is `ApplicationUser` in `Infrastructure` instead of `Domain`?**  
    **A:** Because `ApplicationUser` inherits from `Microsoft.AspNetCore.Identity.IdentityUser<Guid>`. Placing it in `Domain` would force `OlgaxBook.Domain` to depend on ASP.NET Core Identity packages, violating Clean Architecture. Domain entities instead reference users via `Guid UserId`.
11. **Q: *Follow-up:* What happens if a teammate adds `Npgsql` or `Microsoft.AspNetCore.Mvc` to `OlgaxBook.Domain.csproj`?**  
    **A:** It breaks Clean Architecture isolation and should be rejected in PR review—`OlgaxBook.Domain.csproj` intentionally has zero package or project references.

#### Topic 3 — Modular Monolith (`Q12`–`Q16`)

12. **Q: Why did you choose a Modular Monolith instead of microservices?**  
    **A:** Microservices require distributed transactions, message brokers, and 5 separate deployments—overkill for a 5-student team building a self-hostable app. A Modular Monolith gives clean module separation (`M1`–`M5`) with real ACID PostgreSQL transactions and one simple Docker Compose stack.
13. **Q: How are the five modules divided among your team?**  
    **A:** M1 Platform & Auth (Mohamed H), M2 Booking Engine (Project Leader / Aakil), M3 Services, Staff & Customers (Pavan), M4 Payments, Refunds & Notifications (Lakshika), M5 Dashboard, Settings, Hours & Audit (Senu).
14. **Q: How will Module 2 (Booking) trigger Module 4 (Confirmation Email) without tight coupling?**  
    **A:** Via a planned in-process event dispatcher (`SF-06`, `IEventPublisher` / `IEventHandler<T>`). M2 emits `AppointmentCreated` after committing, and M4 subscribes to send the email—M2 never imports SMTP libraries or writes to `notifications` directly.
15. **Q: Why do all five modules share one PostgreSQL database?**  
    **A:** Because booking requires strong relational integrity across `businesses`, `services`, `staff_members`, `business_customers`, `appointments`, and `payments` inside single ACID transactions, enforced by real foreign keys.
16. **Q: *Follow-up:* Isn't a shared database risky for team merge conflicts?**  
    **A:** We prevent conflicts by separating each entity into its own `IEntityTypeConfiguration<T>` file, agreeing on the 26-table baseline (`001_PlatformBaseline`) upfront, and requiring PR coordination before any new migration.

#### Topic 4 — C# & Domain Entities (`Q17`–`Q21`)

17. **Q: Why do you have both `BaseEntity` and `AuditableEntity`?**  
    **A:** `BaseEntity` provides `Guid Id`, while `AuditableEntity` adds `CreatedAt` and `UpdatedAt`. Mutable tables inherit `AuditableEntity`, whereas append-only tables (`BusinessAuditLog`, `Notification`, `RefreshToken`, `AppointmentService`) inherit `BaseEntity` so they don't carry unused `UpdatedAt` columns.
18. **Q: Why doesn't `StaffService` inherit `BaseEntity`?**  
    **A:** Because `StaffService` is a pure M:N join table whose natural key is the composite `(BusinessId, StaffMemberId, ServiceId)`—adding an extra `Guid Id` would be redundant.
19. **Q: Why do all `.csproj` files enable `<Nullable>enable</Nullable>`?**  
    **A:** C# nullable reference types force developers to declare explicitly which fields can be `null` (like `StaffMember.UserId` or `BusinessCustomer.Email`) vs. required (`FullName`), catching `NullReferenceException` bugs at compile time.
20. **Q: Why are `MoneyResponse`, `PagedResponse<T>`, and `PaginationQuery` defined as C# `record` types?**  
    **A:** Records provide concise syntax, immutability, and value-based equality—ideal for API contracts and unit test assertions.
21. **Q: *Follow-up:* Why does `MoneyResponse` validate the currency string inside its constructor?**  
    **A:** To make invalid currency codes impossible to construct in code: it trims, uppercases, and verifies exactly 3 ASCII letters (ISO 4217), throwing `ArgumentException` otherwise.

#### Topic 5 — Entity Framework Core (`Q22`–`Q27`)

22. **Q: Why did you choose Entity Framework Core instead of writing raw SQL?**  
    **A:** EF Core provides compile-time LINQ safety, automatic mapping across 26 tables, Identity integration, and repeatable versioned migrations. For special concurrency needs like `SELECT ... FOR UPDATE`, EF Core still allows raw SQL inside transactions.
23. **Q: What is the difference between a database table and a `DbSet<T>`?**  
    **A:** A **table** lives on disk in PostgreSQL and stores rows. A **`DbSet<T>`** is a C# property on `OlgaxBookDbContext` that acts as EF Core's query and change-tracking interface to that table.
24. **Q: Why do you use `IEntityTypeConfiguration<T>` classes instead of Data Annotations (`[MaxLength]`, `[Table]`) on Domain entities?**  
    **A:** Fluent `IEntityTypeConfiguration<T>` keeps database-specific concerns (`jsonb`, composite alternate keys, regex `CHECK` constraints, partial unique indexes) inside `OlgaxBook.Infrastructure`, keeping `OlgaxBook.Domain` clean and persistence-ignorant.
25. **Q: What does `modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly)` do?**  
    **A:** At model-build time, it scans `OlgaxBook.Infrastructure` for every class implementing `IEntityTypeConfiguration<T>` and executes its `Configure` method automatically—discovering all `19` entity configs cleanly.
26. **Q: How does `OlgaxBookDbContext` automatically populate `CreatedAt` and `UpdatedAt`?**  
    **A:** We override `SaveChanges` and `SaveChangesAsync` to call `ApplyUtcAuditTimestamps()`, which inspects `ChangeTracker.Entries()` for `Added`/`Modified` entities, sets UTC `DateTimeOffset.UtcNow`, and marks `CreatedAt.IsModified = false` on updates.
27. **Q: *Follow-up:* Why did you install `EFCore.NamingConventions` and call `.UseSnakeCaseNamingConvention()`?**  
    **A:** C# uses `PascalCase` (`DurationMinutes`), whereas PostgreSQL convention (`Q1`) uses lowercase `snake_case` (`duration_minutes`). Calling `.UseSnakeCaseNamingConvention()` maps every column/table consistently without awkward quoted `"PascalCase"` SQL identifiers.

#### Topic 6 — PostgreSQL & Data Types (`Q28`–`Q34`)

28. **Q: Why did you select PostgreSQL instead of MySQL or SQLite?**  
    **A:** PostgreSQL natively supports `SELECT ... FOR UPDATE` row locking, partial unique indexes (`WHERE normalized_email IS NOT NULL`), regex `CHECK` constraints, `JSONB`, `UUID`, and `TIMESTAMPTZ`—all of which our schema actively uses.
29. **Q: Why do you use `Npgsql`?**  
    **A:** `Npgsql.EntityFrameworkCore.PostgreSQL` is the official open-source .NET provider that translates EF Core LINQ expressions and migrations into PostgreSQL SQL and maps .NET types (`DateOnly`, `TimeOnly`, `DateTimeOffset`, `Guid`) to native Postgres types.
30. **Q: Why use `NUMERIC(12,2)` for prices and payments instead of `double` or `float`?**  
    **A:** Floating-point types use binary approximations that cause rounding errors (`0.1 + 0.2 != 0.3`). `NUMERIC(12,2)` (mapped to C# `decimal`) stores exact base-10 currency values up to two decimal places with zero rounding drift.
31. **Q: Why use `CHAR(3)` for currency instead of `VARCHAR`?**  
    **A:** ISO 4217 currency codes (`LKR`, `USD`, `EUR`) are always exactly 3 uppercase letters, enforced by `char(3)` plus `CHECK (currency ~ '^[A-Z]{3}$')`.
32. **Q: Why use `JSONB` for `business_settings.setting_value` and `business_audit_logs.metadata`—and why not use `JSONB` everywhere?**  
    **A:** Settings and audit metadata legitimately vary in structure per key/action, and `JSONB` validates JSON syntax in binary form. Core business data (`appointments`, `payments`) uses normal typed columns so PostgreSQL can enforce foreign keys, `CHECK`s, and fast B-Tree indexes.
33. **Q: Why store appointment times in `TIMESTAMPTZ` (UTC) while storing operating hours in `TIME` (local)?**  
    **A:** An appointment occurs at one exact global instant (UTC `TIMESTAMPTZ`), whereas "open Monday 09:00–17:00" is a recurring local wall-clock rule (`TIME`) that must stay 09:00 in `Business.TimeZone` even across DST changes.
34. **Q: *Follow-up:* Why store enums as lowercase `snake_case` `VARCHAR` + `CHECK` constraints instead of PostgreSQL native `ENUM` or `INT`?**  
    **A:** `INT` is unreadable and breaks if enum order changes; native PG `ENUM` requires special `ALTER TYPE` DDL; `VARCHAR` + `CHECK` is readable in pgAdmin, validated by PostgreSQL, and easy to evolve cleanly in EF Core migrations (`Q2`, `Q9`).

#### Topic 7 — Database Relationships & Constraints (`Q35`–`Q40`)

35. **Q: Why use `UUID` instead of auto-increment `INTEGER` primary keys?**  
    **A:** UUIDs prevent URL enumeration attacks (`/appointments/101`, `/102`), hide business volume, and let application code generate keys safely before DB insert. *(Identity's internal claim tables `asp_net_user_claims` / `asp_net_role_claims` retain Identity's default `int` PK.)*
36. **Q: Why is `staff_services` a composite-key table (`business_id, staff_member_id, service_id`)?**  
    **A:** Because a staff-service assignment is uniquely defined by that exact trio—the composite PK prevents duplicates natively and allows composite FKs to both `staff_members` and `services`.
37. **Q: Why do you have 5 composite alternate keys `(business_id, id)`?**  
    **A:** On `services`, `staff_members`, `business_customers`, `appointments`, and `payments`, those alternate keys allow child tables to use composite FKs `(business_id, child_ref_id)`, making cross-business links physically impossible inside PostgreSQL!
38. **Q: Why do all custom foreign keys use `ON DELETE RESTRICT` instead of `CASCADE`?**  
    **A:** `CASCADE` could accidentally destroy historical bookings, invoices, and payment records if someone deleted a service or customer. `RESTRICT` protects financial/booking history and enforces soft-deactivation (`is_active = false`).
39. **Q: Why does `business_customers` use a *partial* unique index on `(business_id, normalized_email)`?**  
    **A:** Walk-in/phone customers may have `email = NULL`. A normal unique constraint might restrict multiple `NULL`s or fail normalization rules; `.HasFilter("normalized_email IS NOT NULL")` allows unlimited `NULL`-email walk-ins while forbidding duplicate real emails in the same business (`D7`).
40. **Q: *Follow-up:* What does `ck_appointments_cancelled_at` enforce?**  
    **A:** `(status = 'cancelled' AND cancelled_at IS NOT NULL) OR (status <> 'cancelled' AND cancelled_at IS NULL)` — guaranteeing a cancelled appointment always records when it was cancelled, and a non-cancelled appointment never has a stale `cancelled_at` timestamp.

#### Topic 8 — Identity, Authentication & Authorization (`Q41`–`Q45`)

41. **Q: What is the difference between authentication and authorization?**  
    **A:** Authentication proves *who you are* (`401 Unauthorized` if missing/invalid). Authorization checks *whether you have permission* for that specific business and action (`403 Forbidden` if denied).
42. **Q: Why did you configure `IdentitySchemaVersions.Version2` in `DependencyInjection.cs`?**  
    **A:** .NET 10 Identity introduced WebAuthn passkey tables (`Version3`); explicitly pinning `Version2` keeps our schema to the 7 standard `asp_net_*` tables (`Q13`) since passkeys are outside MVP scope.
43. **Q: Why are business roles (`Owner`/`Admin`/`Staff`) stored in `business_memberships` instead of `asp_net_user_roles`?**  
    **A:** `asp_net_user_roles` is **global** across the whole platform. A user can be `Owner` of Business A and `Staff` of Business B, so roles must be scoped per `(business_id, user_id)` inside `business_memberships`.
44. **Q: Is JWT login implemented yet? How will it work once built (`D1`)?**  
    **A:** Not implemented yet—only `ApplicationUser`, the 7 Identity tables, and `refresh_tokens` exist today. Under approved `D1`, login will return a 15-minute JWT kept in frontend memory (never `localStorage`) plus a 7-day hashed refresh token rotated in a `Secure`, `HttpOnly` cookie, with `token_family_id` reuse detection.
45. **Q: *Follow-up:* If a business owner revokes a staff member's access, how do you stop their still-unexpired 15-minute JWT from working?**  
    **A:** Under approved `D2`, our planned `SF-03` authorization guard checks the live `business_memberships.status` row in PostgreSQL on every business-scoped request—not just JWT claims—so revoked users lose access immediately.

#### Topic 9 — Docker & Local Workflow (`Q46`–`Q50`)

46. **Q: Why do you run PostgreSQL inside Docker instead of installing it directly on each student's laptop?**  
    **A:** Docker guarantees every teammate runs the exact same `postgres:17-alpine` version and port/database config across Windows, macOS, and Linux, avoiding "works on my machine" database issues.
47. **Q: What is the difference between a Docker image, container, and volume?**  
    **A:** An **image** (`postgres:17-alpine`) is the read-only template; a **container** (`olgax-book-postgres`) is the running instance; a **volume** (`olgax_book_postgres_data`) is persistent storage surviving container restarts/rebuilds.
48. **Q: What happens to your data when you run `docker compose down` vs. `docker compose down -v`?**  
    **A:** `docker compose down` stops and removes the container while preserving the volume and all database data. `docker compose down -v` deletes the volume and wipes all local tables and rows.
49. **Q: Why is `POSTGRES_PASSWORD` missing from `compose.yaml` and `ConnectionStrings:DefaultConnection` missing from `appsettings.json`?**  
    **A:** To prevent committing secrets to GitHub! Developers copy `.env.example` → `.env` (gitignored) for Docker and use `dotnet user-secrets` (`UserSecretsId` in `OlgaxBook.API.csproj`) for the API connection string.
50. **Q: *Follow-up:* Do all five team members share one Docker PostgreSQL database?**  
    **A:** No—each teammate runs their own isolated local PostgreSQL container on their laptop so test data never collides, while shared Git EF Core migrations keep all five schemas identical.

#### Topic 10 — Migrations (`Q51`–`Q55`)

51. **Q: Why do you need EF Core migrations instead of creating tables manually in pgAdmin?**  
    **A:** Migrations version-control every schema change in Git, execute identically on every developer laptop and CI server, support rollbacks (`Down()`), and stay synchronized with `OlgaxBookDbContextModelSnapshot.cs`.
52. **Q: What happens if a migration fails halfway through `dotnet ef database update`?**  
    **A:** PostgreSQL supports transactional DDL! EF Core runs each migration inside a database transaction, so if a statement fails, PostgreSQL rolls back the entire failed migration cleanly and does not add it to `__ef_migrations_history`.
53. **Q: What is the purpose of `OlgaxBookDbContextModelSnapshot.cs`?**  
    **A:** It stores EF Core's snapshot of the current schema after all existing migrations. When you run `dotnet ef migrations add`, EF diffs your updated C# entities against this snapshot to generate only the incremental change.
54. **Q: Why do you need `OlgaxBookDbContextFactory`?**  
    **A:** So EF Core CLI commands (`dotnet ef migrations add`) can instantiate `OlgaxBookDbContext` at design time without booting `Program.cs` or requiring live database passwords (falling back to a non-secret offline placeholder string).
55. **Q: *Follow-up:* Should every teammate run `dotnet ef migrations add` after pulling an entity change?**  
    **A:** No! Only the single author making the schema change runs `migrations add` and commits the migration files. All other teammates only run `dotnet ef database update` after pulling `develop`.

#### Topic 11 — Multi-Tenancy & Security (`Q56`–`Q60`)

56. **Q: How do you prevent Business A from accessing Business B's data?**  
    **A:** Defense in depth: (1) At the **database level (`[Implemented]`)**, every tenant table has `business_id` and `13` composite tenant FKs referencing `(business_id, id)` alternate keys. (2) At the **API level (`[Planned]` `SF-03`)**, every route verifies the caller's active `BusinessMembership` for `{businessId}` and filters every query by `BusinessId`.
57. **Q: Why is filtering by `businessId` in React not enough for tenant isolation?**  
    **A:** A user can bypass React completely using `curl`, Postman, or DevTools and send another business's UUID directly to the API. Tenant isolation must always be enforced server-side and in PostgreSQL.
58. **Q: When should the API return `403 Forbidden` vs. `404 Not Found` for cross-business access (`D8`)?**  
    **A:** If an authenticated user is not an active member (or lacks role permission) for `{businessId}` in the route → **`403 Forbidden`**. If they *are* a member of Business A but pass a child `serviceId`/`appointmentId` belonging to Business B → **`404 Not Found`** (never confirming Business B's ID exists!).
59. **Q: How does `GlobalExceptionHandler` protect security on unexpected `500` errors?**  
    **A:** It logs the full exception internally with a `traceId`, but returns only a generic safe message (`"An unexpected error occurred while processing your request."`) in `ProblemDetails`—never leaking stack traces, SQL, or secrets—while still attaching `FrontendCors` headers so browsers can read the error cleanly.
60. **Q: *Follow-up:* How does `CorsSettings` prevent misconfigured production deployments?**  
    **A:** `appsettings.json` defaults `Cors:AllowedOrigins` to `[]` (fail-closed—no cross-origin requests allowed), and `GetValidatedOrigins()` throws at startup if anyone configures a wildcard `*`, path, query, or invalid scheme.

#### Topic 12 — Booking, Payments & Notifications (`Q61`–`Q65`)

61. **Q: Why is `AppointmentService` a separate table from `Appointment`?**  
    **A:** So one appointment can contain multiple sequential services (each with its own `SequenceOrder`, `StaffMemberId`, `StartAt`/`EndAt`), and each line preserves booking-time snapshots (`ServiceNameSnapshot`, `DurationMinutesSnapshot`, `UnitPriceSnapshot`) immune to future catalog edits.
62. **Q: What happens if two guests click "Book" for the same staff member and time slot at the exact same millisecond?**  
    **A:** Under our approved `D5` design (`[Planned]` in Wave 3), the booking transaction locks candidate `staff_members` rows via **`SELECT ... FOR UPDATE` ordered by `Id ASC`**. The first transaction commits (`201 Created`); the second waits for the lock, revalidates availability post-lock, sees the new overlapping `appointment_services` row, and returns **`409 Conflict` `ProblemDetails`**.
63. **Q: Why didn't you put `PaymentAmount` and `PaymentStatus` directly as columns on `appointments`?**  
    **A:** One appointment can have multiple transactions (a cash deposit, a failed retry, and a final balance) plus multiple partial refunds. Separating `payments` and `refunds` preserves a complete financial ledger and keeps `Appointment.Status` strictly decoupled from financial state.
64. **Q: How does `AppointmentPaymentStatus` differ from `PaymentTransactionStatus`?**  
    **A:** `PaymentTransactionStatus` (`pending`, `succeeded`, `failed`, `cancelled`) is stored on each individual `payments` row. `AppointmentPaymentStatus` (`unpaid`, `pending`, `failed`, `partiallyPaid`, `paid`, `partiallyRefunded`, `refunded`) is a **derived** appointment-level summary computed by summing `succeeded` payments minus `succeeded` refunds against `appointments.total_amount` (`Q16`).
65. **Q: *Follow-up:* If the SMTP server (Mailpit) goes down right after a customer books, should the booking fail?**  
    **A:** No! Under our approved architecture (`M4-F01`), the booking commits first, and notification dispatch catches SMTP errors and logs `notifications.status = 'failed'` (allowing later manual resend via `M4-F03`) without rolling back the customer's valid appointment.

---

## PART J — Observed Gaps, Glossary & Recommended Beginner Learning Order

### 1. Implementation Gaps & Documentation Discrepancies Observed (Read-Only Notes — Not Modified)

While inspecting all `85` backend files against `docs/architecture/`, these concrete points are important to know for supervisor honesty and upcoming CP-1.5 work:

1. **Database structure exists, but business APIs are pending:** All `19` custom entities + `7` Identity tables exist in `001_PlatformBaseline`, yet **only `GET /api/health` exists as an endpoint**. Zero `/api/v1/*` controllers, JWT auth (`UseAuthentication()`), `ICurrentUser`, `SF-03` authorization, or `SF-06` event dispatcher exist yet.
2. **Subtle UTC Timestamp Audit Gap (`OlgaxBookDbContext.ApplyUtcAuditTimestamps`):** `ApplyUtcAuditTimestamps()` automatically stamps `CreatedAt`/`UpdatedAt` for `AuditableEntity`, `ApplicationUser`, `BusinessSetting`, `RefreshToken`, `Notification`, and `StaffService`, **but does NOT auto-stamp `BusinessAuditLog.OccurredAt` or `BusinessMembership.JoinedAt`**. If future code creates those entities without setting `DateTimeOffset.UtcNow` explicitly, C#'s `default(DateTimeOffset)` (`0001-01-01`) could be sent instead of PostgreSQL's `DEFAULT now()`. *(Keep this in mind during M1/M5 coding!)*
3. **No Global `ConfigureConventions` Decimal Rule:** `OlgaxBookDbContext` configures `.HasPrecision(12, 2)` individually in each of the 5 entity configs with money columns (`Service`, `Appointment`, `AppointmentService`, `Payment`, `Refund`). Any future entity adding a `decimal` column must explicitly configure `.HasPrecision(12, 2)` (or add `ConfigureConventions`).
4. **Minor `.csproj` Package Duplication:** Both `OlgaxBook.API.csproj` and `OlgaxBook.Infrastructure.csproj` directly reference `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (`10.0.15`) and `Microsoft.EntityFrameworkCore.Design` (`10.0.15`). Harmless, though `Infrastructure` already flows transitively to `API`.
5. **No Test Projects or Mailpit Container Yet:** `backend/OlgaxBook.sln` has `0` test projects (`OlgaxBook.UnitTests`/`IntegrationTests` planned in Wave 0), and `compose.yaml` currently defines only `postgres` (Mailpit planned in `OLGAXBOOK-55`).
6. **OpenAPI JSON Only (No Swagger UI):** `Program.cs` calls .NET 10 `MapOpenApi()`, serving raw JSON at `/openapi/v1.json` in Development — no Swagger UI / Scalar UI package is installed.
7. **Minor Docs-vs-Code Lag:** `docs/architecture/physical-database-schema.md` §18 still has the heading `(Recommendations Only — No Migrations Created)` even though `20261202180231_001_PlatformBaseline.cs` is now generated and merged; `api-conventions-and-dto-standards.md` header still says `Draft for team review`.

---

### 2. Beginner Technical Glossary

| Term | Plain-English Meaning |
|---|---|
| **ACID Transaction** | A group of database operations that either **all succeed together** or **all roll back together** (e.g., creating `Business` + initial `Owner` `BusinessMembership`). |
| **Alternate Key** | A non-PK `UNIQUE` key on one or more columns (e.g., `(business_id, id)`) that foreign keys in other tables can reference. |
| **Clean Architecture** | Splitting code into `Domain`, `Application`, `Infrastructure`, and `API` so core rules have zero dependency on databases or HTTP. |
| **Composition Root** | The single startup file (`Program.cs`) where all concrete classes and interfaces are wired into Dependency Injection. |
| **DTO (Data Transfer Object)** | A dedicated C# class/record defining the exact JSON shape sent to or returned from an HTTP endpoint (never an EF entity). |
| **EF Core (Entity Framework Core)** | Microsoft's ORM translating C# classes/LINQ queries into SQL and managing schema migrations. |
| **Fluent API (`IEntityTypeConfiguration<T>`)** | C# configuration methods (`HasKey`, `HasIndex`, `HasCheckConstraint`) mapping entities to PostgreSQL tables cleanly outside `Domain`. |
| **Migration & Model Snapshot** | Versioned C# DDL scripts (`Up`/`Down`) + cumulative snapshot (`OlgaxBookDbContextModelSnapshot.cs`) keeping team databases synchronized. |
| **Modular Monolith** | One deployable backend + one database internally divided into clean domain modules (`M1`–`M5`). |
| **Multi-Tenancy** | Serving multiple independent businesses (`Business` workspaces) safely inside one shared application and database. |
| **Npgsql** | The PostgreSQL driver/provider for .NET and EF Core. |
| **Partial Unique Index** | A PostgreSQL unique index enforced only on rows matching a `WHERE` filter (e.g., `WHERE normalized_email IS NOT NULL`). |
| **ProblemDetails (RFC 9457)** | Standard JSON error response format (`type`, `title`, `status`, `detail`, `instance`, `traceId`) returned by `GlobalExceptionHandler`. |
| **`SELECT ... FOR UPDATE`** | PostgreSQL row-level lock inside a transaction forcing competing booking/payment transactions to queue in order instead of double-booking. |
| **User Secrets** | Local .NET developer storage (`dotnet user-secrets`) keeping passwords/connection strings completely outside Git. |

---

### 3. Recommended Learning Order for Second-Year Undergraduate Developers

Follow this exact sequence alongside `docs/learning/backend-database-learning-checklist.md`:
1. **Day 1 — Big Picture (30 min):** Read **Part A** (Clean Architecture, Modular Monolith, Compile-Time Dependencies vs. Runtime Request Flow) and skim **Part B** (File Inventory).
2. **Day 2 — Your Module & C# Entities (45 min):** Read **Part C** (focus closely on your own module `M1`–`M5`, plus M1 & M2 since everyone connects to them) and open those actual `.cs` files in `OlgaxBook.Domain`.
3. **Day 3 — PostgreSQL, Data Types & Relationships (60 min):** Read **Part D** (26 tables, ERDs, 5 composite alternate keys, `RESTRICT` vs `CASCADE`, `NUMERIC(12,2)`, `TIMESTAMPTZ`, `EnumSnakeCaseConverter`).
4. **Day 4 — EF Core, Migrations & Docker Lab (60 min):** Read **Part E** & **Part F**, walk through **Part H** (`OlgaxBookDbContext`, `DependencyInjection`, `OlgaxBookDbContextFactory`, `001_PlatformBaseline`, and your module's `IEntityTypeConfiguration`), then run Docker + pgAdmin locally to inspect the real tables.
5. **Day 5 — Request Flow, Multi-Tenancy & Viva Drill (60 min):** Read **Part G** and practice answering **Part I (`65` Viva Q&As)** out loud with a teammate without looking at notes!

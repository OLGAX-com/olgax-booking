# Olgax Book — Team Architecture Onboarding Guide

**Project:** Olgax Book  
**Team:** Dark Devs — Group IT 14 (University of Moratuwa, IN2901 Software Development Project)  
**Repository:** `https://github.com/OLGAX-com/olgax-booking`  
**Verified Shared Baseline:** `develop` @ `14cf581` (PR #11 and PR #12 merged)  
**Phase:** `CP-1.3 — Team Architecture Onboarding`

---

## How to Read This Guide

This guide is written for all five developers on Team Dark Devs, including members who are new to **ASP.NET Core**, **Entity Framework Core (EF Core)**, **PostgreSQL**, **Docker**, or **React + TypeScript**.

Because our shared foundation (`CP-0`) is merged on `develop` while feature modules (`M1`–`M5`) are about to be built, every section explicitly marks what is already built versus what is planned:

- **[Implemented]**: Exists in `develop` at commit `14cf581` and can be inspected or run today.
- **[Planned / Pending]**: Specified in `docs/architecture/` and tracked in Plane (`OLGAXBOOK`), but not yet implemented in code.

> **Authoritative Reference Documents:**  
> Detailed rules live in `docs/architecture/` — especially `architecture-decision-clarification-register.md` (`D1`–`D10`), `module-feature-inventory.md` (`SF-01`–`SF-08`, `M1`–`M5`), `business-workspace-model.md`, `database-design-decisions.md`, `logical-erd.md`, `physical-database-schema.md` (`Q1`–`Q20`), and `api-conventions-and-dto-standards.md`.

---

## Module A — Project Overview

### What Olgax Book Does
**Olgax Book** is an open-source, self-hostable appointment booking management platform for service-based businesses (such as salons, clinics, studios, or consultancy practices).

### Problems It Solves
1. **Multi-tenant workspace isolation:** One installation hosts many independent businesses (`Business`), ensuring one business can never see or alter another business's services, staff, customers, appointments, or payments.
2. **Double-booking prevention:** When multiple customers or staff members try to book overlapping slots at the same time, the backend locks relevant `StaffMember` rows inside a PostgreSQL transaction (`SELECT ... FOR UPDATE`) and re-validates availability before saving.
3. **Sequential multi-service appointments:** A single `Appointment` can contain multiple ordered `AppointmentService` lines (for example, *Haircut* followed by *Beard Trim*), each optionally requesting a specific staff member or "Any available staff", while always persisting a concrete resolved `StaffMemberId` (`NOT NULL`).
4. **Historical price & service snapshots:** `AppointmentService` stores `ServiceNameSnapshot`, `DurationMinutesSnapshot`, and `UnitPriceSnapshot` (and `Appointment` stores `Currency` and `TotalAmount`) so later price edits or service deactivations never corrupt historical bookings or revenue reports.
5. **Login-free staff & guest customers:** Businesses can add `StaffMember` profiles (`UserId` nullable) before staff ever register user accounts, and public customers can book as guests (`BusinessCustomer.UserId` nullable).
6. **Decoupled scheduling vs. financial tracking:** Scheduling status (`AppointmentStatus`) is strictly separated from payment transaction status (`PaymentTransactionStatus`), refunds (`RefundStatus`), and aggregate appointment payment summary (`AppointmentPaymentStatus`).

### Main Users & Business Workflows

| Actor / Role | Scope | Main Workflows |
|---|---|---|
| **Public / Guest Customer** | Unauthenticated public booking routes | Browse active services and public-safe staff, query multi-service availability slots, and create guest appointments (`BookingSource = public_booking`). |
| **Global `User`** (`ApplicationUser`) | Global platform account | Register, log in, update profile/password, list accessible workspaces, create a new `Business` (becoming an `Owner`), or accept an invitation. |
| **Business `Owner`** | Scoped via `BusinessMembership` | Full workspace administration: business profile, settings, hours/holidays, services, staff, customers, all appointments, manual payments, refunds, analytics, audit logs, member management, and ownership transfer (subject to the last-active-owner safeguard). Multiple active Owners per business are supported. |
| **Business `Admin`** | Scoped via `BusinessMembership` | Operational management across settings, services, staff, customers, all appointments, manual payments, refunds, analytics, audit logs, and ordinary (`Admin`/`Staff`) memberships. Cannot transfer ownership or remove/demote an `Owner`. |
| **Business `Staff`** | Scoped via `BusinessMembership` | View own schedule/dashboard, manage only assigned appointments, and access customer information limited to assigned appointments. Cannot manage services/staff/settings or record/refund payments in MVP. |

### Technology Stack (Verified in Repository)

| Area | Technology | Verified Version / Config |
|---|---|---|
| **Backend API** | ASP.NET Core Web API | `.NET 10` (`net10.0`) |
| **ORM & Naming** | Entity Framework Core + Npgsql + EFCore.NamingConventions | EF Core `10.0.15`, `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.3`, `EFCore.NamingConventions` `10.0.1` |
| **Identity** | ASP.NET Core Identity (`IdentityDbContext`) | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.15` (`IdentitySchemaVersions.Version2`) |
| **Database** | PostgreSQL (Docker) | `postgres:17-alpine` (`compose.yaml`) |
| **Frontend** | React + TypeScript + Vite + Tailwind CSS | React `19.3.1`, TypeScript `~6.0.3`, Vite `8.3.6`, Tailwind CSS `4.3.5` (`@tailwindcss/vite`) |

### Why We Chose a Modular Monolith
In a **Modular Monolith**:
- The backend runs as **one deployable ASP.NET Core application** (`OlgaxBook.API`) connected to **one shared PostgreSQL database** (`olgax_book`).
- Features are separated into **five clear domain modules (`M1`–`M5`)** with strict ownership boundaries and Application-layer interfaces instead of microservices.
- **Why for Olgax Book:** A five-person undergraduate team gets clean parallel ownership without the operational complexity of distributed transactions, separate deployments, message brokers, or cross-service network failures—while still fitting our self-hostable Docker goal.

### Why We Use Clean Architecture
Clean Architecture organizes the backend into concentric layers where **inner layers define business rules and contracts, and outer layers (Database, HTTP, Email) depend inward on them**:
- **Testability:** Core rules (like availability overlap math or refund limits) live in pure C# classes without needing HTTP or PostgreSQL to unit test.
- **Maintainability:** Swapping an email adapter or changing a DTO does not break Domain entities.
- **Guardrails:** Controllers stay thin—they cannot bypass Application validation or invent SQL inline.

### How the Five Modules Interact

```mermaid
flowchart TB
    FE["Frontend (React 19 + TypeScript)"]
    API["ASP.NET Core API (/api/v1/* planned, /api/health implemented)"]

    subgraph Monolith["OlgaxBook Modular Monolith"]
        M1["M1: Platform (Users, Auth, Business, Memberships, Invitations)"]
        M2["M2: Booking (Availability Engine, Appointments, Snapshots)"]
        M3["M3: ResourceManagement (Services, Staff, Schedules, Customers)"]
        M4["M4: Integrations (Payments, Refunds, Notifications)"]
        M5["M5: BusinessManagement (Hours, Holidays, Settings, Audit, Analytics)"]
        Events["Planned SF-06 In-Process Event Dispatcher"]
    end

    DB[("Shared PostgreSQL 17 Database (26 Baseline Tables)")]

    FE --> API
    API --> M1
    API --> M2
    API --> M3
    API --> M4
    API --> M5

    M2 -->|"Reads Services, Staff, Schedules, Resolves Customer"| M3
    M2 -->|"Reads Operating Hours, Holidays, Booking Settings"| M5
    M2 -->|"Reads Aggregate Payment Summary"| M4
    M1 <-->|"Optional StaffMember UserId Linking"| M3
    M5 -->|"Reads Operational Data for Dashboard and Analytics"| M2
    M5 -->|"Reads Settled Payments and Refunds for Revenue"| M4
    M5 -->|"Reads Catalog Metrics"| M3

    M1 -->|"Planned Events"| Events
    M2 -->|"Planned Events (Created, Rescheduled, Cancelled)"| Events
    M4 -->|"Planned Events (Refund, Payment)"| Events
    M5 -->|"Planned Events (Settings, Hours)"| Events
    Events -->|"Triggers Emails"| M4
    Events -->|"Records Audit Logs"| M5

    M1 --> DB
    M2 --> DB
    M3 --> DB
    M4 --> DB
    M5 --> DB
```

---

## Module B — Repository and Git Workflow

### Repository Folder Structure

```text
olgax-booking/
├── .env.example                       # Safe template for Docker Postgres env vars (NO real secrets)
├── .gitignore                         # Ignores .env, bin/, obj/, node_modules/, dist/, .vscode/
├── compose.yaml                       # PostgreSQL 17 Docker Compose service definition
├── README.md                          # High-level project overview
├── docs/
│   ├── development-workflow.md        # Branching and PR workflow rules
│   ├── architecture/                  # Approved architecture, ERD, schema, API, and module specs
│   └── onboarding/                    # CP-1.3 team onboarding guides (this folder)
├── backend/
│   ├── OlgaxBook.sln                  # Visual Studio / dotnet solution (4 src projects, 0 test projects yet)
│   └── src/
│       ├── OlgaxBook.Domain/          # Core entities & enums grouped by Modules/* + Common/*
│       ├── OlgaxBook.Application/     # Shared Contracts & Exceptions (feature use cases pending)
│       ├── OlgaxBook.Infrastructure/  # OlgaxBookDbContext, EF configs, Identity user, 001_PlatformBaseline
│       └── OlgaxBook.API/             # Program.cs, CORS/RateLimiting configs, GlobalExceptionHandler, HealthController
└── frontend/
    ├── index.html                     # Loads Inter font & Material Symbols Outlined
    ├── package.json                   # React 19, Vite 8, Tailwind CSS v4, TypeScript, ESLint
    ├── vite.config.ts                 # Vite + React + Tailwind v4 plugin config
    └── src/
        ├── main.tsx                   # React root mount
        ├── App.tsx                    # Currently a 4,319-line interactive UI showcase with sample data
        ├── index.css                  # Imports Tailwind CSS and design tokens
        ├── styles/tokens.css          # Theme colors, spacing, shadows, typography tokens
        └── components/
            ├── layout/                # 5 shell/layout components
            └── ui/                    # 25 reusable UI primitives and domain cards
```

### Branching Strategy (`docs/development-workflow.md`)

| Branch Pattern | Purpose | Who Commits Directly? |
|---|---|---|
| `main` | Stable release branch | Nobody commits directly; updated only from tested `develop` milestones. |
| `develop` | Shared integration branch for all five modules | Nobody commits directly; updated only via reviewed Pull Requests. |
| `feature/*` | Individual feature work (e.g., `feature/m2-availability-engine`) | Feature owner (one focused feature/task per branch). |
| `bugfix/*` | Bug fixes | Developer fixing the issue. |
| `refactor/*` | Non-functional code improvements | Developer performing cleanup. |

### Pull Request, Code Review & Merge Process
1. Create a short-lived `feature/*`, `bugfix/*`, or `refactor/*` branch **from the latest `develop`**.
2. Keep the PR focused on one issue or module slice. Do not bundle unrelated edits across other modules.
3. Verify the solution builds (`dotnet build backend/OlgaxBook.sln`) and frontend checks pass (`npm run lint` and `npm run build` in `frontend/`).
4. Open a Pull Request on GitHub targeting **`develop`** (never `main` unless explicitly doing a release merge).
5. Request review from teammates (especially owners of any modules whose contracts or shared files you touch).
6. Resolve all review comments and ensure zero merge conflicts before merging.

### Essential Git Commands (With Explanations)

#### 1. Pull the latest `develop` changes before starting work
```bash
git switch develop
git pull origin develop
```
- `git switch develop`: Moves your working copy onto the `develop` branch.
- `git pull origin develop`: Downloads and integrates the newest merged commits from GitHub's `develop` into your local `develop`.

#### 2. Create a new feature branch
```bash
git switch -c feature/m3-services-crud
```
- `git switch -c <branch-name>`: Creates a new local branch from your current commit (which should be the updated `develop`) and switches to it immediately.

#### 3. Bring latest `develop` updates into an in-progress feature branch
```bash
git fetch origin
git merge origin/develop
```
- `git fetch origin`: Updates your knowledge of remote branches without altering your local files.
- `git merge origin/develop`: Integrates teammates' recently merged PRs from `develop` into your feature branch so you catch integration issues early.

#### 4. Avoid committing secrets or unrelated changes
Before `git add`, **always** run:
```bash
git status
git diff
```
- Check `git status` for unexpected files (like temporary scripts or edited shared configs).
- Never stage `.env`, connection strings with passwords, API keys, `bin/`, `obj/`, or `node_modules/`. Look at `.gitignore`: `.env`, `.env.*` (except `!.env.example`), `bin/`, `obj/`, `node_modules/`, `dist/`, `.vscode/`, `.idea/`, and `.DS_Store` are ignored automatically—keep it that way and store local .NET connection strings in `dotnet user-secrets` rather than `appsettings.Development.json`.

#### 5. Resolve basic merge conflicts safely
If `git merge origin/develop` reports a conflict:
1. Run `git status` to see which files are marked `both modified`.
2. Open the conflicted file. You will see markers:
   ```text
   <<<<<<< HEAD
   Your branch's version of the lines
   =======
   Incoming develop version of the lines
   >>>>>>> origin/develop
   ```
3. Discuss with the other author if unsure which behavior belongs, edit the file to keep the valid combined code, and **remove all `<<<<<<<`, `=======`, and `>>>>>>>` marker lines**.
4. Re-run `dotnet build backend/OlgaxBook.sln` (and/or `npm run build`) to confirm it compiles cleanly.
5. Finish the merge:
   ```bash
   git add <resolved-file>
   git commit
   ```
   *(If you get stuck and want to cancel the merge and start clean, run `git merge --abort`.)*

---

## Module C — Docker and PostgreSQL

### Understanding the Four Pieces (Container vs. Server vs. Database vs. pgAdmin)

Beginners often mix these four terms up. Here is how they fit together:

```mermaid
flowchart LR
    Dev["Developer Machine (Host OS)"]
    pgAdmin["pgAdmin 4 (GUI Tool on Host)"]
    Docker["Docker Container: olgax-book-postgres (Isolated Linux Box)"]
    PG["PostgreSQL 17 Server (Engine listening on port 5432)"]
    DB[("Database: olgax_book (26 Tables inside schema public)")]
    Vol[("Docker Volume: olgax_book_postgres_data (Persistent Disk)")]

    Dev --> pgAdmin
    pgAdmin -->|"Connects to localhost:5432"| Docker
    Docker -->|"Forwards port 5432:5432"| PG
    PG -->|"Manages"| DB
    DB -->|"Saved on"| Vol
```

1. **Docker & Container (`olgax-book-postgres`):** Docker runs lightweight, isolated software environments called **containers**. Instead of every teammate manually installing and configuring PostgreSQL differently on Windows, macOS, or Linux, `compose.yaml` launches one identical `olgax-book-postgres` container.
2. **PostgreSQL Server (`postgres:17-alpine`):** The database engine software running *inside* that container, listening for network connections on port `5432`.
3. **Database (`olgax_book`):** A logical database hosted *by* the PostgreSQL server. It stores our 26 application tables and EF Core's `__ef_migrations_history` table.
4. **pgAdmin:** A separate desktop/web GUI client you use to visually connect to PostgreSQL (`localhost:5432`), browse tables, and run read-only `SELECT` queries. pgAdmin is **not** the database itself.

### Actual `compose.yaml` Configuration
In the repository root, `compose.yaml` defines:
- **Service name:** `postgres`
- **Image:** `postgres:17-alpine`
- **Container name:** `olgax-book-postgres`
- **Database name:** `${POSTGRES_DB:-olgax_book}` (defaults to `olgax_book`)
- **Username:** `${POSTGRES_USER:-olgax}` (defaults to `olgax`)
- **Password:** `${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD in .env}` (required—Docker Compose refuses to start unless you set your own local password in `.env`, keeping secrets out of Git)
- **Port mapping:** `"5432:5432"` (host port `5432` → container port `5432`)
- **Named volume:** `olgax_book_postgres_data:/var/lib/postgresql/data`
- **Healthcheck:** `pg_isready -U ${POSTGRES_USER:-olgax} -d ${POSTGRES_DB:-olgax_book}` every `5s`

> **Security rule:** Copy `.env.example` to `.env` locally and replace `replace_with_a_local_password` with a password of your choice. Never commit `.env` and never paste real passwords into PRs or docs.

### Verified Docker Compose Commands (Run from Repo Root)

```bash
# Start PostgreSQL in the background
docker compose up -d

# Check container status and health (look for "(healthy)")
docker compose ps

# View PostgreSQL server logs (Ctrl+C to exit follow mode)
docker compose logs -f postgres

# Stop the container without deleting the container or data
docker compose stop

# Stop and remove the container, while KEEPING your database volume intact
docker compose down
```

> **Caution (`docker compose down -v`):** Adding `-v` deletes the `olgax_book_postgres_data` volume and **wipes your entire local database**. Only use `-v` when you intentionally want a completely blank local database.

### Connecting pgAdmin & Inspecting Tables
1. Open **pgAdmin 4** → **Register → Server**.
2. **General tab → Name:** `Olgax Book Local`
3. **Connection tab:**
   - **Host name/address:** `localhost`
   - **Port:** `5432`
   - **Maintenance database:** `olgax_book`
   - **Username:** `olgax`
   - **Password:** *(enter the local `POSTGRES_PASSWORD` from your `.env` file)*
4. Once connected, expand: **`Olgax Book Local` → `Databases` → `olgax_book` → `Schemas` → `public` → `Tables`**.
5. After applying EF Core migrations (covered in Module E / Workshop Exercise 6), you will see all 26 tables (`businesses`, `appointments`, `asp_net_users`, etc.) plus `__ef_migrations_history`.

### Persistence & Independent Local Databases
- Because `olgax_book_postgres_data` is a named Docker volume stored on **your** computer, stopping or recreating the container does **not** erase your tables or test rows.
- Every developer runs their **own independent local PostgreSQL instance** in Docker. Test data you insert locally never affects teammates, so you can safely experiment, test booking conflicts, or reset your local DB without breaking anyone else.

---

## Module D — Backend Architecture

### Solution Structure (`backend/OlgaxBook.sln`)
The backend solution currently contains **4 `src` projects** (and **0 test projects** so far—test projects `OlgaxBook.UnitTests` and `OlgaxBook.IntegrationTests` are planned under `OLGAXBOOK-11` and `OLGAXBOOK-12`):

```mermaid
flowchart LR
    API["OlgaxBook.API (Presentation / HTTP)"]
    INFRA["OlgaxBook.Infrastructure (EF Core, Identity, Postgres)"]
    APP["OlgaxBook.Application (Use Cases, DTOs, Exceptions)"]
    DOM["OlgaxBook.Domain (Entities, Enums, Domain Rules)"]

    API --> APP
    API --> INFRA
    INFRA --> APP
    INFRA --> DOM
    APP --> DOM
```

### Layer-by-Layer Breakdown

#### 1. `OlgaxBook.Domain`
- **Dependencies:** None (pure .NET 10 class library; zero NuGet packages).
- **Responsibility:** Holds core domain entities, enums, base entity types, and core domain invariants independent of HTTP or databases.
- **Belongs here:** Entity classes, enums, value objects, domain state-transition methods.
- **Must NOT belong here:** EF Core (`DbContext`, `[Table]` attributes if avoidable, Npgsql), ASP.NET Core Identity types (`ApplicationUser` is intentionally kept in `Infrastructure`!), HTTP status codes, controllers, or DTOs.
- **Implemented files:**
  - `Common/BaseEntity.cs` (`Guid Id`) and `Common/AuditableEntity.cs` (`DateTimeOffset CreatedAt`, `UpdatedAt`).
  - `Modules/Platform/`: `Business`, `BusinessMembership`, `BusinessInvitation`, `RefreshToken`, plus enums `BusinessRole`, `BusinessMembershipStatus`, `BusinessInvitationStatus`.
  - `Modules/Booking/`: `Appointment`, `AppointmentService`, plus enums `AppointmentStatus`, `BookingSource`.
  - `Modules/ResourceManagement/`: `Service`, `StaffMember`, `StaffService`, `StaffSchedule`, `StaffAvailabilityException`, `BusinessCustomer`, plus enum `StaffAvailabilityExceptionType`.
  - `Modules/Integrations/`: `Payment`, `Refund`, `Notification`, plus 8 enums (`AppointmentPaymentStatus`, `NotificationChannel`, `NotificationStatus`, `NotificationType`, `PaymentMethod`, `PaymentTransactionStatus`, `PaymentType`, `RefundStatus`).
  - `Modules/BusinessManagement/`: `BusinessOperatingHours`, `BusinessHoliday`, `BusinessSetting`, `BusinessAuditLog`.
- **[Planned / Pending]:** Rich domain methods/state-machine transitions (e.g., `Appointment` status transitions) and domain event records.

#### 2. `OlgaxBook.Application`
- **Dependencies:** `OlgaxBook.Domain` only.
- **Responsibility:** Application use cases (commands/queries), request/response DTO contracts, validation rules, authorization abstractions, and cross-module interfaces.
- **Belongs here:** DTOs (`MoneyResponse`, `PagedResponse<T>`, module DTOs), application exceptions (`AppException` hierarchy), service/handler interfaces (`ICurrentUser`, `IBusinessCustomerService`, `IPaymentSummaryService`, `IAuditLogService`), validators, and use-case handlers.
- **Must NOT belong here:** `Microsoft.AspNetCore.*` HTTP pipeline dependencies, `Npgsql` SQL, EF Core `IEntityTypeConfiguration` files, or third-party SMTP/HTTP clients.
- **Implemented files:**
  - `Common/Contracts/MoneyResponse.cs`: immutable record validating a 3-letter ASCII ISO 4217 uppercase `Currency` alongside `decimal Amount`.
  - `Common/Contracts/PaginationQuery.cs`: `Page` (default `1`), `PageSize` (default `20`, clamped `1..100`), `Skip`/`Take`, and `Validate()` throwing `AppValidationException`.
  - `Common/Contracts/PagedResponse.cs`: `{ items, page, pageSize, totalCount, totalPages }`.
  - `Common/Exceptions/`: `AppException` base class plus `AppValidationException`, `UnauthorizedAppException`, `ForbiddenException`, `NotFoundException`, and `ConflictException`.
- **[Planned / Pending]:** Feature commands/queries and DTOs for `M1`–`M5`, `ICurrentUser` (`SF-02`), membership/permission checks (`SF-03`), whitelisted `sortBy` helper (`OLGAXBOOK-6`), chosen validation package/helpers (`SF-05`), and in-process event dispatcher (`SF-06`).

#### 3. `OlgaxBook.Infrastructure`
- **Dependencies:** `OlgaxBook.Application`, `OlgaxBook.Domain`.
- **Responsibility:** Implements database persistence, Identity storage, migrations, and external adapters (such as SMTP email delivery later).
- **Belongs here:** `OlgaxBookDbContext`, `ApplicationUser`, EF Core `IEntityTypeConfiguration<T>` mappings, migrations, repositories/query services, background workers, and email adapters.
- **Must NOT belong here:** HTTP controllers, `ProblemDetails` formatting, or business validation that belongs in Domain/Application.
- **Implemented files:**
  - `Extensions/DependencyInjection.cs`: `AddInfrastructure(connectionString)` registers `OlgaxBookDbContext` with `.UseNpgsql(connectionString).UseSnakeCaseNamingConvention()` and configures `AddIdentityCore<ApplicationUser>(options => options.Stores.SchemaVersion = IdentitySchemaVersions.Version2).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<OlgaxBookDbContext>()`.
  - `Persistence/Identity/ApplicationUser.cs`: Extends `IdentityUser<Guid>` with `FullName`, `IsActive`, `CreatedAt`, `UpdatedAt`.
  - `Persistence/OlgaxBookDbContext.cs` & `Persistence/OlgaxBookDbContextFactory.cs`: DbSets, central UTC timestamp auditing, configuration assembly scanning, and EF CLI design-time factory.
  - `Persistence/Configurations/`: 19 entity configurations, `EnumConfigurations.cs`, and `EnumSnakeCaseConverter<TEnum>`.
  - `Persistence/Migrations/20261202180231_001_PlatformBaseline.cs` (+ `.Designer.cs` & `OlgaxBookDbContextModelSnapshot.cs`).
- **[Planned / Pending]:** Token/JWT generation service (`M1`), SMTP/Mailpit email adapter & background reminder worker (`M4`), and transactional/locking persistence helpers (`D5`, `D9`, `Q10`, `Q15`).

#### 4. `OlgaxBook.API`
- **Dependencies:** `OlgaxBook.Application`, `OlgaxBook.Infrastructure`.
- **Responsibility:** HTTP entry point, JSON serialization settings, middleware pipeline, OpenAPI generation, CORS, rate limiting, exception-to-`ProblemDetails` mapping, and thin controllers.
- **Belongs here:** `Program.cs`, `Controllers/*`, `Middleware/*`, `Configuration/*`, `Extensions/*`, `appsettings*.json`.
- **Must NOT belong here:** Business scheduling math, pricing calculations, direct `DbContext` queries in ordinary business endpoints (keep controllers thin!).
- **Implemented files:**
  - `Program.cs`: Registers `AddControllers` + camelCase JSON + string enums, `AddProblemDetails`, `AddExceptionHandler<GlobalExceptionHandler>()`, `AddApiCors`, `AddApiRateLimiting`, `AddInfrastructure`, and `AddOpenApi()`.
  - `Configuration/CorsSettings.cs` & `Configuration/RateLimitingSettings.cs`.
  - `Extensions/ApiSecurityExtensions.cs`: `AddApiCors` (`FrontendCors`) and `AddApiRateLimiting` (IP-partitioned `FixedWindowRateLimiter`).
  - `Middleware/GlobalExceptionHandler.cs`: Translates `AppException` subclasses and unhandled errors into RFC 9457 `ProblemDetails` / `ValidationProblemDetails` with `traceId` and CORS headers.
  - `Controllers/Platform/HealthController.cs`: `[Route("api/health")]` checking `_dbContext.Database.CanConnectAsync(cancellationToken)`.
  - `Properties/launchSettings.json`: `http` profile (`http://localhost:5208`) and `https` profile (`https://localhost:7113;http://localhost:5208`).
- **[Planned / Pending]:** JWT bearer authentication (`UseAuthentication()`), business membership authorization filters/policies (`SF-03`), endpoint-specific `/auth/*` & `/public/*` rate-limit policies (`OLGAXBOOK-8`), and all `/api/v1/*` controllers across `M1`–`M5`.

### Request Trace Through the Architecture

#### A. Implemented Today: `GET /api/health`
Note that `HealthController` injects `OlgaxBookDbContext` directly solely as a minimal infrastructure database-connectivity probe—ordinary feature controllers will call Application services instead.

```mermaid
sequenceDiagram
    participant Client
    participant Pipe as ASP.NET Pipeline (Program.cs)
    participant HC as HealthController
    participant DB as OlgaxBookDbContext -> PostgreSQL

    Client->>Pipe: GET /api/health
    Pipe->>Pipe: ExceptionHandler -> StatusCodePages -> HttpsRedirection -> CORS ("FrontendCors") -> RateLimiter -> Authorization
    Pipe->>HC: HealthController.Get(cancellationToken)
    HC->>DB: _dbContext.Database.CanConnectAsync(cancellationToken)
    alt Database reachable
        DB-->>HC: true
        HC-->>Client: 200 OK {"status":"Healthy","database":"Connected"}
    else Database down or exception
        DB-->>HC: false / exception (logged)
        HC-->>Client: 503 Service Unavailable {"status":"Unhealthy","database":"Unavailable"}
    end
```

#### B. Target Flow for Upcoming `/api/v1/*` Features (Planned)
When you implement module endpoints, every request will follow this Clean Architecture path:

```mermaid
sequenceDiagram
    participant Client
    participant Auth as Auth & Membership Guard (SF-02, SF-03 - Planned)
    participant Ctrl as Thin v1 Controller (API)
    participant UseCase as Application Service / Handler
    participant DomInfra as Domain Rules + OlgaxBookDbContext (PostgreSQL)

    Client->>Auth: POST /api/v1/businesses/{businessId}/services (+ Request DTO)
    Auth->>Auth: Validate JWT -> ICurrentUser -> Verify Active BusinessMembership & Role
    Auth->>Ctrl: Authorized Request
    Ctrl->>UseCase: Execute command with Request DTO & BusinessId
    UseCase->>UseCase: Validate input (throws AppValidationException on invalid fields)
    UseCase->>DomInfra: Apply Domain rules & persist via DbContext
    DomInfra-->>UseCase: Saved state
    UseCase-->>Ctrl: Purpose-built Response DTO
    Ctrl-->>Client: 201 Created + Location + Response DTO (or ProblemDetails via GlobalExceptionHandler)
```

---

## Module E — Entity Framework Core and Database

### How the Approved Physical Schema Maps to EF Core
`docs/architecture/physical-database-schema.md` (`Q1`–`Q20`, approved via delegated Project Lead authority on `2026-12-02`) defines **26 MVP PostgreSQL tables** (`19` custom domain tables + `7` ASP.NET Core Identity tables). All 26 tables are already mapped in `OlgaxBook.Infrastructure` and generated into `20261202180231_001_PlatformBaseline.cs`:

| Group | PostgreSQL Tables | EF Core Class / DbSet |
|---|---|---|
| **Identity (`Q8`, `Q13`)** | `asp_net_users`, `asp_net_roles`, `asp_net_user_roles`, `asp_net_user_claims`, `asp_net_user_logins`, `asp_net_user_tokens`, `asp_net_role_claims` | `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` |
| **M1 — Platform** | `businesses`, `business_memberships`, `business_invitations`, `refresh_tokens` | `Businesses`, `BusinessMemberships`, `BusinessInvitations`, `RefreshTokens` |
| **M2 — Booking** | `appointments`, `appointment_services` | `Appointments`, `AppointmentServices` |
| **M3 — ResourceManagement** | `services`, `staff_members`, `staff_services`, `staff_schedules`, `staff_availability_exceptions`, `business_customers` | `Services`, `StaffMembers`, `StaffServices`, `StaffSchedules`, `StaffAvailabilityExceptions`, `BusinessCustomers` |
| **M4 — Integrations** | `payments`, `refunds`, `notifications` | `Payments`, `Refunds`, `Notifications` |
| **M5 — BusinessManagement** | `business_operating_hours`, `business_holidays`, `business_settings`, `business_audit_logs` | `BusinessOperatingHours`, `BusinessHolidays`, `BusinessSettings`, `BusinessAuditLogs` |

*(Note: `BusinessResource` and `AppointmentResource` are Post-MVP and intentionally excluded from the 26-table MVP baseline.)*

### `OlgaxBookDbContext` Conventions
In `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContext.cs`:
1. **Snake_case naming (`Q1`):** Configured in `DependencyInjection.cs` via `.UseSnakeCaseNamingConvention()`, turning C# `AppointmentServices` / `StartAt` into PostgreSQL `appointment_services` / `start_at`.
2. **Central UTC Audit Timestamps:** Overrides `SaveChanges` and `SaveChangesAsync` to call `ApplyUtcAuditTimestamps()`, automatically setting `CreatedAt` and `UpdatedAt` in UTC (`DateTimeOffset.UtcNow`) for `AuditableEntity`, `ApplicationUser`, `BusinessSetting` (`UpdatedAt`), `RefreshToken`, `Notification`, and `StaffService` (`CreatedAt`), while protecting `CreatedAt` from accidental modification on updates.
3. **Configuration discovery:** `OnModelCreating` configures all 7 Identity tables in `snake_case`, applies `EnumConfigurations.ConfigureEnums(modelBuilder)`, and scans the Infrastructure assembly via `modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly)`.

### Real Examples from Project Configurations

- **Enum storage & `CHECK` constraints (`EnumConfigurations.cs` + `EnumSnakeCaseConverter.cs`):**  
  PostgreSQL stores enums as lowercase `snake_case` `varchar` strings (`'public_booking'`, `'no_show'`, `'partially_refunded'`) rather than integer ordinals (`Q2`, `Q9`). For example, `AppointmentStatus.NoShow` converts to `'no_show'` in PostgreSQL and is guarded by `ck_appointments_status` (`status IN ('pending', 'confirmed', 'completed', 'cancelled', 'no_show')`).
- **Workspace uniqueness & regex constraints (`BusinessConfiguration.cs`):**  
  Enforces unique index `uq_businesses_slug` on `slug`, regex `ck_businesses_slug_format` (`slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'`), `currency` as `char(3)` with `ck_businesses_currency_format`, and `is_active` default `true`.
- **Composite tenant foreign keys & money precision (`AppointmentConfiguration.cs`):**  
  Defines alternate key `uq_appointments_business_id_id` on `(BusinessId, Id)` and joins `BusinessCustomer` using composite FK `(BusinessId, BusinessCustomerId)` → `(BusinessId, Id)` (`fk_appointments_business_customer`). That guarantees at the **database level** that an appointment in Business A can never link to a customer in Business B! It also configures `TotalAmount` with `HasPrecision(12, 2)`, `ck_appointments_time_order` (`end_at > start_at`), and `ck_appointments_cancelled_at`.
- **Partial unique indexes (`BusinessCustomerConfiguration.cs`):**  
  Uses `uq_business_customers_business_id_normalized_email` with `.HasFilter("normalized_email IS NOT NULL")` so multiple walk-in customers with `null` email can coexist in one business, while non-null normalized emails stay unique per business (`D7`).

### Initial Migration & Applying Migrations

- **Baseline migration:** `backend/src/OlgaxBook.Infrastructure/Persistence/Migrations/20261202180231_001_PlatformBaseline.cs`.
- **Design-time factory:** `OlgaxBookDbContextFactory` reads `ConnectionStrings__DefaultConnection` or `OLGAX_DESIGNTIME_CONNECTION` (or falls back to an offline placeholder string so `dotnet ef migrations add` works without needing a live DB connection).
- **Apply existing migrations to your local Docker PostgreSQL database:**
  ```bash
  dotnet ef database update \
    --project backend/src/OlgaxBook.Infrastructure \
    --startup-project backend/src/OlgaxBook.API
  ```
  *(Make sure your local `ConnectionStrings:DefaultConnection` is configured in `dotnet user-secrets` for `OlgaxBook.API` first—see Workshop Exercise 6.)*

### Why You Must Never Edit Tables Manually in pgAdmin
If you add or rename a column directly in pgAdmin:
1. Your local database drifts out of sync with `OlgaxBookDbContext` and `OlgaxBookDbContextModelSnapshot.cs`.
2. Teammates will not get your change when they run `dotnet ef database update`, causing runtime Npgsql crashes.
3. Future EF Core migrations will generate broken diffs.

### Process for Future Schema Changes
All 26 MVP tables are already present in `001_PlatformBaseline`. If an unexpected MVP or Post-MVP schema adjustment is ever needed:
1. Discuss and get review agreement with affected module owners first.
2. Update `docs/architecture/physical-database-schema.md` (and `logical-erd.md` if entities/relationships change).
3. Update Domain entity + Infrastructure `IEntityTypeConfiguration<T>`.
4. Generate an incremental migration via `dotnet ef migrations add <DescriptiveName> --project backend/src/OlgaxBook.Infrastructure --startup-project backend/src/OlgaxBook.API`, verify the generated `Up`/`Down` code, and submit it in a PR to `develop`.

---

## Module F — API Conventions

### Implemented vs. Pending API Capabilities (Current `develop` Baseline)

| Capability | Status | Exact Details in `develop` (`14cf581`) |
|---|---|---|
| **Health endpoint (`GET /api/health`)** | **[Implemented]** | `HealthController.cs` checks PostgreSQL via `CanConnectAsync` and returns `200` (`Healthy`) or `503` (`Unhealthy`). |
| **JSON camelCase & string enums** | **[Implemented]** | `Program.cs` sets `JsonNamingPolicy.CamelCase` for properties/dictionary keys and `JsonStringEnumConverter(CamelCase, allowIntegerValues: false)`. |
| **ProblemDetails & exception handling** | **[Implemented]** | `GlobalExceptionHandler.cs` + `AddProblemDetails()` return RFC 9457 JSON with `type`, `title`, `status`, `detail`, `instance`, `traceId`, and optional `code`. |
| **Pagination & Money contracts** | **[Implemented]** | `PaginationQuery`, `PagedResponse<T>`, and `MoneyResponse` exist in `OlgaxBook.Application/Common/Contracts/`. |
| **CORS (`FrontendCors`)** | **[Implemented]** | `ApiSecurityExtensions.AddApiCors`: fail-closed empty list in `appsettings.json`, `http://localhost:5173` & `http://localhost:4173` in `appsettings.Development.json`, `AllowCredentials()`, no wildcards. |
| **Global Rate Limiting** | **[Implemented]** | IP-partitioned `FixedWindowRateLimiter` (`300/60s` base, `600/60s` Development) returning `429` `ProblemDetails` + `Retry-After`. |
| **OpenAPI JSON document** | **[Implemented]** | `AddOpenApi()` + `MapOpenApi()` in Development serves `/openapi/v1.json`. *(No Swagger/Scalar UI package is installed yet.)* |
| **Endpoint-specific rate limiting** | **[Planned / Pending]** | Stricter policies for `/api/v1/auth/*` and `/api/v1/public/*` (`OLGAXBOOK-8` is `In Progress`). |
| **JWT Auth & `ICurrentUser` (`SF-02`)** | **[Planned / Pending]** | `UseAuthorization()` is in `Program.cs`, **but JWT bearer authentication (`UseAuthentication`), login/register/refresh endpoints, and `ICurrentUser` are NOT implemented yet** (`OLGAXBOOK-3`). |
| **Business Membership Guard (`SF-03`)** | **[Planned / Pending]** | Role/membership checks (`Owner`/`Admin`/`Staff` + immediate revocation check) are **NOT implemented yet** (`OLGAXBOOK-4`). |
| **`sortBy` whitelist helper & validation pkg** | **[Planned / Pending]** | `OLGAXBOOK-6` is `In Progress`; shared sorting helper and validation library choice are pending. |
| **`/api/v1/*` Feature Controllers** | **[Planned / Pending]** | Zero `/api/v1/*` controllers exist yet (`M1`–`M5`). |

### Conventions Every Developer Must Follow

1. **Route conventions (`/api/v1/`):**
   - Business-scoped endpoints: `/api/v1/businesses/{businessId}/{resource}` (e.g., `/api/v1/businesses/{businessId}/appointments`).
   - Public booking endpoints: `/api/v1/public/businesses/{businessId}/...` (and proposed `by-slug/{slug}`).
   - Always treat route `{businessId}` as context to verify against active membership (`SF-03`), never as proof of permission. *(Note: existing `api/health` is an unversioned infrastructure probe.)*
2. **DTOs—never expose EF entities:**
   - Every endpoint takes purpose-built request DTOs (`CreateServiceRequest`, `UpdateServicePatchRequest`) and returns response DTOs directly—**do not wrap responses in a custom `{ data, success }` envelope**.
3. **Exception handling & `ProblemDetails`:**
   Throw the shared `AppException` subclasses from Application/Domain services; `GlobalExceptionHandler` maps them automatically and preserves CORS headers on error responses:

   | Exception Class | HTTP Status | Response Type |
   |---|---|---|
   | `AppValidationException` | `400 Bad Request` | `ValidationProblemDetails` (with `errors` dictionary) |
   | `UnauthorizedAppException` | `401 Unauthorized` | `ProblemDetails` |
   | `ForbiddenException` | `403 Forbidden` | `ProblemDetails` |
   | `NotFoundException` | `404 Not Found` | `ProblemDetails` |
   | `ConflictException` | `409 Conflict` | `ProblemDetails` |
   | Any unhandled `Exception` | `500 Internal Server Error` | Safe generic `ProblemDetails` (`"An unexpected error occurred..."` — zero stack trace leaked) |

4. **Pagination (`PaginationQuery` & `PagedResponse<T>`):**
   Use `PaginationQuery` (`page` default `1`, `pageSize` default `20`, max `100`) and return `PagedResponse<T>` (`items`, `page`, `pageSize`, `totalCount`, `totalPages`).
5. **Money (`MoneyResponse`):**
   Return `{ "amount": 1500.00, "currency": "LKR" }` using `MoneyResponse` (`decimal`, 3-letter uppercase ISO 4217 code). Never use `double`/`float`. Only `LKR` is enabled in MVP application config (`D6`), while DB columns stay currency-aware.
6. **UTC Date/Time handling (`D3`):**
   Store and return absolute timestamps in UTC (`DateTimeOffset`, serialized as ISO-8601 `Z`), while converting recurring operating hours (`BusinessOperatingHours`, `StaffSchedule`) and holiday dates (`BusinessHoliday`) against `Business.TimeZone` (IANA ID such as `Asia/Colombo`).

---

## Module G — Frontend Architecture

### What Exists Today (`develop` @ `14cf581`)
The `frontend/` project is a **React 19 + TypeScript + Vite 8 + Tailwind CSS v4** design-system and component showcase:
- **Entry point:** `frontend/index.html` (loads Google `Inter` font & `Material Symbols Outlined`) → `frontend/src/main.tsx` → `frontend/src/App.tsx`.
- **Styling conventions:** `frontend/src/index.css` imports Tailwind CSS (`@import "tailwindcss";`) and `frontend/src/styles/tokens.css`, which defines Tailwind v4 `@theme` design tokens (`--color-primary: #005c55`, `--color-background: #faf8ff`, `--color-error: #ba1a1a`, `--radius-card`, `--app-sidebar-width`, etc.).
- **30 reusable components in `frontend/src/components/`:**
  - `layout/` (5): `AppHeader.tsx`, `AppSidebar.tsx`, `PageContainer.tsx`, `PageHeader.tsx`, `WorkspaceSwitcher.tsx`.
  - `ui/` (25): `Alert.tsx`, `AppointmentCard.tsx`, `AppointmentStatus.tsx`, `Badge.tsx`, `BookingSummary.tsx`, `Button.tsx`, `Card.tsx`, `Checkbox.tsx`, `ConfirmationDialog.tsx`, `DataTable.tsx`, `Divider.tsx`, `DropdownMenu.tsx`, `EmptyState.tsx`, `Input.tsx`, `LoadingState.tsx`, `Modal.tsx`, `Pagination.tsx`, `PaymentSummary.tsx`, `Select.tsx`, `ServiceCard.tsx`, `StaffCard.tsx`, `Tabs.tsx`, `Textarea.tsx`, `TimeSlot.tsx`, `Toast.tsx`.

### What Is NOT Implemented Yet (Avoid Assuming It Exists!)
- **No Routing:** `react-router-dom` (or similar) is not in `frontend/package.json`. `App.tsx` is currently a 4,319-line single-file UI showcase using hardcoded sample arrays (`sampleAppointments`, etc.).
- **No API Client / Auth State:** There is no `fetch` wrapper (`apiClient`), no JWT memory store, no refresh-cookie retry logic, and no workspace state provider yet.
- **Planned Directories Missing:** Although `frontend/README.md` previews folders like `src/features/`, `src/hooks/`, `src/lib/`, `src/services/`, and `src/types/`, **those directories do not exist yet** in `frontend/src/`. They will be created during `SF-08` (`OLGAXBOOK-9` and `OLGAXBOOK-10`).

### How Frontend Developers Will Integrate with Backend DTOs (`SF-08`)
1. **Use OpenAPI (`/openapi/v1.json`)** as the contract reference and create TypeScript interfaces matching direct backend DTOs (remember: **no `{ data }` wrapper envelope**).
2. **Parse RFC 9457 `ProblemDetails`:** On non-2xx responses, read `title`, `detail`, `traceId`, and (on `400`) `errors` (`Record<string, string[]>`), displaying them with `Alert`, `Toast`, or inline `Input` errors.
3. **Authentication transport (`D1`):** Keep the 15-minute JWT access token in **React memory only** (never `localStorage`/`sessionStorage`), and send `credentials: "include"` on auth refresh/logout calls so the `HttpOnly` refresh cookie works with `AllowCredentials()` CORS.
4. **Enum casing translation (`D4`):** Backend JSON serializes enums in **`camelCase`** (`"noShow"`, `"partiallyPaid"`, `"partiallyRefunded"`), whereas existing UI components like `AppointmentStatus.tsx` and `PaymentSummary.tsx` use **kebab-case** (`"no-show"`, `"partially-paid"`). Map explicitly in `frontend/src/lib/`!
   - *Pending UI cleanup:* Extend `PaymentSummary.tsx`'s `PaymentStatus` union with `"partially-refunded"` (`module-feature-inventory.md` §12), and remove `"in_progress"` mock values from `App.tsx`.

---

## Module H — Team Module Boundaries

### Five Module Ownership Matrix

| Module | Owner | Backend Namespace | Owned Tables (from `001_PlatformBaseline`) | Plane Issue Scope |
|---|---|---|---|---|
| **M1 — Platform, Authentication & User Management** | **Mohamed H** | `Platform` | 7 Identity `asp_net_*` tables + `refresh_tokens`, `businesses`, `business_memberships`, `business_invitations` | `OLGAXBOOK-1`–`5`, `15`–`28` *(21 tasks; currently unassigned in Plane pending workspace invite)* |
| **M2 — Booking Engine & Appointments** | **Aakil MPM** | `Booking` | `appointments`, `appointment_services` | `OLGAXBOOK-8`–`10`, `12`–`13`, `29`–`44` *(19 tasks assigned)* |
| **M3 — Services, Staff & Resources** | **Pavan Madhushanka** | `ResourceManagement` | `services`, `staff_members`, `staff_services`, `staff_schedules`, `staff_availability_exceptions`, `business_customers` | `OLGAXBOOK-6`, `11`, `45`–`54` *(12 tasks assigned)* |
| **M4 — Notifications, Payments & Integrations** | **Lakshika** (`Munasinghe lalk`) | `Integrations` | `payments`, `refunds`, `notifications` | `OLGAXBOOK-7`, `55`–`64` *(11 tasks assigned)* |
| **M5 — Dashboard, Analytics & Business Admin** | **Senu Dissanayaka** | `BusinessManagement` | `business_operating_hours`, `business_holidays`, `business_settings`, `business_audit_logs` | `OLGAXBOOK-14`, `65`–`76` *(13 tasks assigned)* |

### Rules for Cross-Module Communication & Avoiding Duplication
1. **One owner per entity/table:** Never write directly to another module's DbSet/table when an Application contract exists. For example:
   - **M2 (`Booking`)** does NOT implement customer deduplication or SMTP emails—it calls M3's `IBusinessCustomerService` (`D7`) and emits domain events via `SF-06` (`AppointmentCreated` / `Rescheduled` / `Cancelled`) for **M4** to send emails and **M5** to log audit entries.
   - **M1** never creates its own customer table; **M3** never duplicates authentication or `Business` workspace fields.
2. **Always reuse shared components:**
   - **Backend:** Use `BaseEntity`/`AuditableEntity`, `PaginationQuery`/`PagedResponse<T>`, `MoneyResponse`, `AppException` subclasses, and (once built) `ICurrentUser`, `SF-03` authorization policies, `SF-05` sorting/validation helpers, and `SF-06` event dispatcher.
   - **Frontend:** Reuse the 30 components in `frontend/src/components/layout/` and `frontend/src/components/ui/` and tokens in `tokens.css` before creating new UI elements.

### Files Requiring Team Coordination Before Editing
Do **not** unilaterally modify these shared files in your feature branch without discussing with the relevant owners in Slack/Discord/PR first:
- `backend/src/OlgaxBook.API/Program.cs` & `Extensions/ApiSecurityExtensions.cs` & `Middleware/GlobalExceptionHandler.cs`
- `backend/src/OlgaxBook.Infrastructure/Extensions/DependencyInjection.cs`
- `backend/src/OlgaxBook.Infrastructure/Persistence/OlgaxBookDbContext.cs` & `Configurations/EnumConfigurations.cs`
- `backend/src/OlgaxBook.Application/Common/*`
- Any EF Core migration files under `Migrations/`
- `compose.yaml`, `.env.example`, `backend/OlgaxBook.sln`
- `frontend/package.json`, `frontend/src/styles/tokens.css`, `frontend/src/components/*`
- `docs/architecture/*`

### How Database & API Changes Affect Other Modules
- **Changing a table or enum (`Q2`/`Q9`):** Immediately affects any module reading it (`M2` availability depends on `M3` schedules & `M5` hours/holidays; `M5` revenue analytics depends on `M4` `payments`/`refunds` indexes; `M2` detail view reads `M4` summary).
- **Changing an API DTO or route:** Can break frontend integration (`SF-08`) or cross-module callers. Always update the DTO specification, verify `/openapi/v1.json`, and coordinate with the consumer module owner in your PR.

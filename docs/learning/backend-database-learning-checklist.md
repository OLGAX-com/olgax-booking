# Olgax Book — Backend & Database Practical Learning Checklist

**Project:** Olgax Book (Team Dark Devs — Group IT 14, University of Moratuwa IN2901)  
**Companion Guide:** `docs/learning/backend-database-technical-guide.md`  
**Goal:** Every team member can explain our backend, EF Core setup, PostgreSQL database, Docker workflow, and architectural decisions confidently to our supervisor **without relying on AI**.

Tick each checkbox only when you can **explain it in your own words** or **demonstrate it live in the repository**.

---

## Level 1 — Understand the Architecture

- [ ] Explain what ASP.NET Core Web API is and why Olgax Book targets `.NET 10` (`net10.0`).
- [ ] Explain the difference between a **Modular Monolith** and microservices, and give 2 reasons we chose a Modular Monolith.
- [ ] Draw or explain our **4 Clean Architecture projects** (`OlgaxBook.Domain`, `OlgaxBook.Application`, `OlgaxBook.Infrastructure`, `OlgaxBook.API`) and state what belongs in each.
- [ ] Explain **compile-time dependency direction** (`API → Application & Infrastructure`, `Infrastructure → Application & Domain`, `Application → Domain`, `Domain → none`) separately from **runtime request flow**.
- [ ] Explain why `OlgaxBook.Domain` has zero NuGet packages and why `ApplicationUser` lives in `OlgaxBook.Infrastructure` instead of `OlgaxBook.Domain`.
- [ ] Explain how Dependency Injection works in `Program.cs` and `DependencyInjection.AddInfrastructure(...)`.
- [ ] Accurately state what is **`[Implemented]`** (CP-0 foundation: 26-table schema, `001_PlatformBaseline`, `GlobalExceptionHandler`, CORS, global rate limiting, `/openapi/v1.json`, `GET /api/health`) vs. **`[Not implemented]` / `[Planned]`** (JWT auth, membership guard, `/api/v1/*` endpoints, xUnit tests, Mailpit).

---

## Level 2 — Understand C# Entities

- [ ] Open `BaseEntity.cs` and `AuditableEntity.cs` and explain why we have two base classes—and why `StaffService.cs` inherits neither.
- [ ] Explain why all primary keys use `Guid` (`UUID`) instead of auto-increment `int` (and note the exception on ASP.NET Core Identity claim tables).
- [ ] Explain all **Module 1 (`Platform`)** entities: `ApplicationUser`, `Business`, `BusinessMembership`, `BusinessInvitation`, `RefreshToken`, and their 3 enums.
- [ ] Explain all **Module 2 (`Booking`)** entities: why `Appointment` and `AppointmentService` are separate, why snapshot columns exist, and why `StaffMemberId` is `NOT NULL` (`Q4`).
- [ ] Explain all **Module 3 (`ResourceManagement`)** entities: `Service`, `StaffMember` (why `UserId` is nullable), `StaffService` (composite PK), `StaffSchedule`, `StaffAvailabilityException`, and `BusinessCustomer` (why `UserId` and `Email` are nullable).
- [ ] Explain all **Module 4 (`Integrations`)** entities: `Payment`, `Refund`, `Notification`, and why `AppointmentPaymentStatus` is a derived enum (not a database column).
- [ ] Explain all **Module 5 (`BusinessManagement`)** entities: `BusinessOperatingHours` (split shifts), `BusinessHoliday`, `BusinessSetting` (`jsonb`), and `BusinessAuditLog`.
- [ ] Explain the difference between a **C# Entity** and a **DTO** (`MoneyResponse`, `PagedResponse<T>`, `PaginationQuery`).

---

## Level 3 — Understand PostgreSQL

- [ ] Explain the difference between a **PostgreSQL server**, **database (`olgax_book`)**, **schema (`public`)**, **table**, **row**, and **column**.
- [ ] Give 3 reasons we selected **PostgreSQL 17** over SQLite or NoSQL (ACID locks `SELECT ... FOR UPDATE`, partial unique indexes, regex `CHECK` constraints, `JSONB`, `TIMESTAMPTZ`).
- [ ] Distinguish the **19 custom domain tables** from the **7 standard ASP.NET Core Identity tables** (`asp_net_*`, `IdentitySchemaVersions.Version2`).
- [ ] Explain why we use `NUMERIC(12,2)` for money instead of `float`/`double`, and why currency uses `CHAR(3)`.
- [ ] Explain why appointment instants use `TIMESTAMPTZ` (UTC) while recurring operating hours/staff shifts use local `TIME` + `Business.TimeZone` (IANA).
- [ ] Explain why `JSONB` is used selectively (`business_settings.setting_value`, `business_audit_logs.metadata`) instead of making every column `JSONB`.
- [ ] Name our **5 composite alternate keys** (`(business_id, id)` on `services`, `staff_members`, `business_customers`, `appointments`, `payments`) and explain how the `13` composite tenant foreign keys prevent cross-business data corruption.
- [ ] Explain the difference between `ON DELETE RESTRICT` (all 37 custom FKs), `ON DELETE CASCADE` (6 Identity FKs), and `ON DELETE SET NULL` (`refresh_tokens.replaced_by_token_id`).
- [ ] Explain how **partial unique indexes** work using `uq_business_customers_business_id_normalized_email` (`WHERE normalized_email IS NOT NULL`) or `uq_business_invitations_pending_email` (`WHERE status = 'pending'`).

---

## Level 4 — Understand EF Core

- [ ] Explain what an **ORM**, **EF Core 10**, and **Npgsql** each do.
- [ ] Explain the difference between a PostgreSQL table and a `DbSet<T>` property on `OlgaxBookDbContext`.
- [ ] Explain how `OlgaxBookDbContext.ApplyUtcAuditTimestamps()` automatically stamps UTC `CreatedAt`/`UpdatedAt` during `SaveChanges`/`SaveChangesAsync` (and note the subtle `OccurredAt`/`JoinedAt` caveat).
- [ ] Explain why we place mappings in `19` separate `IEntityTypeConfiguration<T>` classes and what `modelBuilder.ApplyConfigurationsFromAssembly(typeof(OlgaxBookDbContext).Assembly)` does.
- [ ] Trace how `EnumSnakeCaseConverter<TEnum>` and `EnumConfigurations.cs` map C# `PascalCase` enums → PostgreSQL lowercase `snake_case` `varchar` + `CHECK` constraints (and contrast with `Program.cs` `camelCase` JSON serialization).
- [ ] Explain what `.UseSnakeCaseNamingConvention()` in `DependencyInjection.cs` does.
- [ ] Explain why `OlgaxBookDbContextFactory` exists and why its offline fallback connection string contains no password and must never be used to update your real dev DB.

---

## Level 5 — Understand Docker

- [ ] Explain the difference between a **Docker image (`postgres:17-alpine`)**, **container (`olgax-book-postgres`)**, **volume (`olgax_book_postgres_data`)**, **PostgreSQL server**, and **pgAdmin**.
- [ ] Inspect `compose.yaml` and explain host port `5432` vs. container port `5432`, environment variable defaults (`olgax_book`, `olgax`), required `POSTGRES_PASSWORD` from `.env`, and the `pg_isready` health check.
- [ ] Start PostgreSQL (`docker compose up -d`), check `(healthy)` status (`docker compose ps`), and inspect logs (`docker compose logs postgres`).
- [ ] Explain why `docker compose down` keeps your data while `docker compose down -v` wipes your database volume.
- [ ] Connect **pgAdmin 4** to `localhost:5432` (`olgax_book`) and inspect tables in **read-only mode** without manually editing columns.
- [ ] Explain why every teammate runs an **independent local PostgreSQL container** rather than sharing one laptop's Docker volume.

---

## Level 6 — Understand Migrations

- [ ] Explain what a migration is and why we created a single baseline migration (`20261202180231_001_PlatformBaseline.cs`).
- [ ] Explain the distinct roles of:
  - `20261202180231_001_PlatformBaseline.cs` (`Up()` / `Down()`)
  - `20261202180231_001_PlatformBaseline.Designer.cs`
  - `OlgaxBookDbContextModelSnapshot.cs`
  - PostgreSQL's `__ef_migrations_history` table
- [ ] Explain the difference between `dotnet ef migrations add`, `dotnet ef database update`, `dotnet ef migrations script`, and manually running SQL in pgAdmin.
- [ ] Configure `ConnectionStrings:DefaultConnection` safely in `dotnet user-secrets` and run `dotnet ef database update --project backend/src/OlgaxBook.Infrastructure --startup-project backend/src/OlgaxBook.API`.
- [ ] Explain what happens if a migration fails partway through in PostgreSQL (transactional DDL rollback).
- [ ] Explain the team workflow for a future schema change (review → update docs & entity/config → **one** developer generates the migration → PR to `develop` → everyone else runs `dotnet ef database update`).

---

## Level 7 — Explain the Complete System

- [ ] Trace `GET /api/health` (`[Implemented]`) from `Program.cs` middleware through `HealthController` and `OlgaxBookDbContext` to PostgreSQL and back (`200` vs `503`).
- [ ] Trace a **future haircut booking request** (`[Planned]` Wave 3) end-to-end across React → API Pipeline → Thin Controller → Application Handler → Domain → Infrastructure/EF Core → PostgreSQL → `201 Created` (or `409 Conflict` `ProblemDetails`) → Mailpit confirmation event (`SF-06`), clearly separating implemented vs. planned steps.
- [ ] Explain **multi-tenancy** using a two-business example (*Colombo Cuts* vs. *Kandy Dental Clinic*), separating DB-level isolation (`business_id` + composite FKs) from planned API authorization (`SF-03` `403`/`404`).
- [ ] Explain how `D5` concurrency locking (`SELECT ... FOR UPDATE` on sorted `StaffMember` rows) prevents double booking when two guests submit at the exact same millisecond.
- [ ] Explain how `Payment` transaction statuses, `Refund` records, and derived `AppointmentPaymentStatus` stay decoupled from `Appointment.Status`.
- [ ] Explain how `GlobalExceptionHandler` turns `AppException` subclasses into RFC 9457 `ProblemDetails`/`ValidationProblemDetails` with `traceId` without leaking stack traces.

---

## Level 8 — Prepare for Supervisor Questions

- [ ] Review all **7 Architectural Decision Summary Cards** (What / Why / Alternatives / Why Not / Trade-offs) in Part I of `backend-database-technical-guide.md`.
- [ ] Practice answering **at least 25 core questions** from Part I out loud in under 45 seconds each (including Clean Architecture, Modular Monolith, PostgreSQL, UUIDs, `StaffService`, `AppointmentService`, composite FKs, `NUMERIC(12,2)`, `JSONB`, migrations, double-booking, multi-tenancy, Auth vs. Authz, Entity vs. DTO, Table vs. `DbSet`).
- [ ] Practice answering **all 10 module-specific questions** covering your own module (`M1`–`M5`) plus how your module interacts with the other 4 modules.
- [ ] Practice answering the **tough follow-up questions** honestly—especially distinguishing `[Database structure only]` from `[Implemented]` and `[Planned]`!
- [ ] Conduct one **15-minute mock viva** with a teammate acting as the supervisor.

---

## Team Progress Tracker

| Team Member | Module | L1 | L2 | L3 | L4 | L5 | L6 | L7 | L8 (Viva Ready) |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| **Mohamed H** | M1 — Platform & Auth | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |
| **Aakil MPM (Project Leader)** | M2 — Booking Engine | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |
| **Gonamadawaththa PM (Pavan)** | M3 — Services, Staff & Customers | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |
| **Munasingha LALK (Lakshika)** | M4 — Payments & Notifications | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |
| **Dissanayaka DMDS (Senu)** | M5 — Dashboard & Business Admin | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] | [ ] |

# Olgax Book — Team Understanding & Readiness Checklist

**Project:** Olgax Book (Team Dark Devs — Group IT 14)  
**Verified Baseline:** `develop` @ `14cf581`  
**Phase:** `CP-1.3 — Team Architecture Onboarding`

Before entering `CP-1.4` (First Vertical-Slice Planning) and `CP-1.5` (Implementation), every team member should complete the hands-on workshop (`team-environment-workshop.md`) and demonstrate the nine competencies below.

---

## 1. Individual Competency Checklist (All 5 Members)

Each developer must be able to perform or explain all nine items accurately against the real codebase:

- [ ] **1. Explain the overall architecture:** Explain what Olgax Book is, why we use a **Modular Monolith** with **one shared PostgreSQL database**, how `Business` acts as the multi-tenant workspace root, and how modules communicate through Application contracts and planned `SF-06` in-process events.
- [ ] **2. Explain the purpose of each backend layer:** Explain what belongs (and must NOT belong) in `OlgaxBook.Domain`, `OlgaxBook.Application`, `OlgaxBook.Infrastructure`, and `OlgaxBook.API`, and state the dependency direction across `OlgaxBook.sln`.
- [ ] **3. Start and inspect PostgreSQL:** Start `olgax-book-postgres` with `docker compose up -d`, distinguish Docker container vs. PostgreSQL server vs. `olgax_book` database vs. pgAdmin, check health (`docker compose ps`), and inspect tables in pgAdmin (`public` schema + `__ef_migrations_history`).
- [ ] **4. Explain the EF Core migration workflow:** Explain how `OlgaxBookDbContext`, `IEntityTypeConfiguration<T>` files, `EnumSnakeCaseConverter<TEnum>`, and `20261202180231_001_PlatformBaseline` map the 26 MVP tables; run `dotnet ef database update`; and explain why manual schema edits in pgAdmin are forbidden.
- [ ] **5. Run the API and frontend where supported:** Configure `ConnectionStrings:DefaultConnection` in `dotnet user-secrets`, build `backend/OlgaxBook.sln`, run `OlgaxBook.API`, verify `GET /api/health` (`200 OK`) and `/openapi/v1.json`, and run `npm run dev`, `npm run lint`, and `npm run build` in `frontend/`.
- [ ] **6. Explain API response and error conventions:** Explain `/api/v1/` routing, direct DTO responses (no `{ data }` wrapper), `camelCase` JSON + string enums, `GlobalExceptionHandler` `ProblemDetails`/`ValidationProblemDetails` with `traceId`, `PaginationQuery`/`PagedResponse<T>`, `MoneyResponse`, UTC timestamps, and clearly distinguish what is implemented vs. pending (e.g., JWT auth `SF-02` and membership guard `SF-03` are pending).
- [ ] **7. Identify module boundaries:** Name all five module owners (`M1`–`M5`), list their own module's owned entities/tables and Plane issues, and explain how their module avoids duplicating shared functionality (like customer deduplication, audit logging, or UI primitives).
- [ ] **8. Explain Git branching and PR workflow:** Pull the latest `develop`, create a focused `feature/*` branch, verify `git status`/`git diff`, keep `.env` and `bin/`/`obj/`/`node_modules/` uncommitted, resolve basic merge conflicts safely, and open a PR targeting `develop`.
- [ ] **9. Identify when coordination is required:** Recognize shared files (`Program.cs`, `OlgaxBookDbContext.cs`, `DependencyInjection.cs`, `EnumConfigurations.cs`, `GlobalExceptionHandler.cs`, `compose.yaml`, `tokens.css`, `frontend/src/components/*`, migrations, `docs/architecture/*`) and cross-module DTO/schema changes that require teammate agreement before editing.

---

## 2. Team Readiness Sign-Off Matrix

| Developer | Module Ownership | Environment Verified (`Ex 1–12`) | Architecture Q&A Passed | Ready for `CP-1.4` |
|---|---|---:|---:|---:|
| **Mohamed H** | `M1` — Platform, Auth & Users (`OLGAXBOOK-1`–`5`, `15`–`28`) | [ ] | [ ] | [ ] |
| **Aakil MPM** | `M2` — Booking Engine (`OLGAXBOOK-8`–`10`, `12`–`13`, `29`–`44`) | [ ] | [ ] | [ ] |
| **Pavan Madhushanka** | `M3` — Services, Staff & Customers (`OLGAXBOOK-6`, `11`, `45`–`54`) | [ ] | [ ] | [ ] |
| **Lakshika** (`Munasinghe lalk`) | `M4` — Notifications & Payments (`OLGAXBOOK-7`, `55`–`64`) | [ ] | [ ] | [ ] |
| **Senu Dissanayaka** | `M5` — Dashboard, Settings & Admin (`OLGAXBOOK-14`, `65`–`76`) | [ ] | [ ] | [ ] |

---

## 3. Onboarding Session Verification Questions (With Facilitator Key)

Use these short questions during the live onboarding review to confirm shared understanding across all five teammates.

### Core Architecture & Tooling Questions

1. **Architecture:** *"Why are we storing data for all businesses in one PostgreSQL database inside one ASP.NET Core API instead of giving each business a separate database or splitting into 5 microservices?"*
   - **Expected answer:** A Modular Monolith keeps deployment, debugging, local Docker setup, and cross-module transactions simple for a 5-person team while enforcing tenant isolation through `BusinessId` scoping, composite foreign keys (`(business_id, id)`), and Application authorization checks.
2. **Backend Layers:** *"If a controller needs to filter appointments or check an exception, why shouldn't we write `DbContext` queries and pricing math inside the Controller? Which layer owns what?"*
   - **Expected answer:** Controllers (`API`) handle only HTTP routing, binding, and translating responses; business workflows, validation, and DTO mapping belong in `Application`; core entities/invariants live in `Domain`; EF Core/`DbContext`/SQL/email adapters live in `Infrastructure`. (`HealthController` only queries `CanConnectAsync` as a platform health probe.)
3. **Docker vs. PostgreSQL vs. pgAdmin:** *"If I stop `olgax-book-postgres` with `docker compose down`, is my data lost? What is the difference between `olgax-book-postgres`, `olgax_book`, and pgAdmin?"*
   - **Expected answer:** `docker compose down` removes the container but preserves data because it lives in the named Docker volume `olgax_book_postgres_data` (unlike `docker compose down -v`, which deletes the volume). `olgax-book-postgres` is the Docker container running the PostgreSQL 17 server, `olgax_book` is the database inside it, and pgAdmin is only a GUI client connecting to `localhost:5432`.
4. **EF Core & Migrations:** *"Suppose you notice a missing column in pgAdmin. Should you add it using pgAdmin's table designer? What is the right workflow instead?"*
   - **Expected answer:** No—manual pgAdmin edits break team sync and `OlgaxBookDbContextModelSnapshot.cs`. Agree on the schema change with affected owners, update architecture docs + Domain entity + `IEntityTypeConfiguration<T>`, generate an EF Core migration, review it in a PR, and apply it with `dotnet ef database update`.
5. **Run & Inspect Environment:** *"Where should your local `DefaultConnection` string live, and what two URLs can you check once `OlgaxBook.API` is running?"*
   - **Expected answer:** In `dotnet user-secrets` (`OlgaxBook.API` has `UserSecretsId` configured) rather than committed config files; check `http://localhost:5208/api/health` (`200 OK` when DB is up) and `http://localhost:5208/openapi/v1.json` (raw OpenAPI JSON; Swagger UI is not installed).
6. **API Conventions & Honest Baseline Check:** *"If a Service endpoint fails validation or a booking slot conflicts concurrently, what response format does the frontend receive—and is JWT login already active in `Program.cs`?"*
   - **Expected answer:** `GlobalExceptionHandler` returns `400 ValidationProblemDetails` for `AppValidationException` or `409 ProblemDetails` for `ConflictException` (with `traceId`), while `MoneyResponse` uses `{ amount, currency }`. **No**—JWT auth (`SF-02`) and membership authorization (`SF-03`) are still pending; only `UseAuthorization()` placeholder middleware is wired in `Program.cs`.
7. **Frontend Reality Check:** *"If you start writing your module's React page today, is React Router or a `fetch` API client already set up under `frontend/src/`?"*
   - **Expected answer:** Not yet. `frontend/src/` currently holds `main.tsx`, `App.tsx` (component showcase with mock arrays), `styles/tokens.css`, and 30 reusable components in `components/layout/` and `components/ui/`. Routing, `apiClient`, `src/features/`, and enum casing helpers (`camelCase` API → kebab-case UI props) come in `SF-08`.
8. **Git & Secrets:** *"Which branch do all `feature/*` PRs target, and which file holds your local PostgreSQL password so it never gets committed?"*
   - **Expected answer:** PRs always target `develop` (never `main` directly). Your local PostgreSQL password lives in `.env` (gitignored) and your API connection string lives in `dotnet user-secrets`.
9. **Coordination Triggers:** *"Name three files or changes where you must coordinate with teammates before editing or opening a PR."*
   - **Expected answer (any 3+):** `Program.cs`, `OlgaxBookDbContext.cs`, `EnumConfigurations.cs`, `DependencyInjection.cs`, `GlobalExceptionHandler.cs`, `ApiSecurityExtensions.cs`, EF Core migrations, `compose.yaml`, `tokens.css` / `frontend/src/components/*`, or any public/cross-module DTO contract.

### Quick Module-Specific Checks (1 Question Per Owner)

- **M1 (Mohamed H):** Why does `BusinessMembership` enforce `UNIQUE (business_id, user_id)` with statuses `active`/`suspended`/`revoked` while `business_invitations` tracks pending invitations separately (`Q3`, `Q14`), and why can't `Admin` remove an `Owner` (`D2`)?
- **M2 (Aakil MPM):** Why must `AppointmentService` store `ServiceNameSnapshot`, `DurationMinutesSnapshot`, `UnitPriceSnapshot`, and a non-null resolved `StaffMemberId` (`Q4`), and how does `D5` prevent double booking under concurrency?
- **M3 (Pavan Madhushanka):** Why is `StaffMember.UserId` nullable, and how does `BusinessCustomer` deduplicate public bookings by email without blocking walk-in customers who have no email (`D7`)?
- **M4 (Lakshika):** How does the two-tier payment model separate `PaymentTransactionStatus` (`pending`/`succeeded`/`failed`/`cancelled`) and `RefundStatus` (`D9`) from aggregate `AppointmentPaymentStatus` (`Q16`), and why doesn't `M2` send emails directly (`SF-06`)?
- **M5 (Senu Dissanayaka):** How do `BusinessOperatingHours` (locked via parent `businesses` row per `Q10`) and `BusinessHoliday` work with `Business.TimeZone` (`D3`), and why does `M5-F01` compute "today" in `Business.TimeZone` instead of UTC midnight?

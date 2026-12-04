# Olgax Book — Team Environment & Hands-On Onboarding Workshop

**Project:** Olgax Book (Team Dark Devs — Group IT 14)  
**Verified Shared Baseline:** `develop` @ `14cf581`  
**Estimated Duration:** 60–90 minutes (live guided team session or self-paced setup)

This workshop walks every developer through setting up and verifying their local development environment from scratch using the exact repository configuration.

---

## Before You Start: Prerequisites

Do **not** assume every machine is preconfigured. Verify or install these tools before Exercise 1:

| Tool | Required Version / Check | Quick Verification Command |
|---|---|---|
| **Git** | 2.30+ recommended (`git switch` support) | `git --version` |
| **Docker & Docker Compose v2** | Docker Desktop (Windows/macOS) or Docker Engine + Compose plugin (Linux) | `docker --version && docker compose version` |
| **pgAdmin 4** | Desktop app (or container/GUI client) | Launch pgAdmin 4 |
| **.NET SDK** | **.NET 10 SDK** (`net10.0` target framework) | `dotnet --version` |
| **EF Core CLI (`dotnet-ef`)** | 10.x global tool | `dotnet ef --version` *(install if missing: `dotnet tool install --global dotnet-ef`)* |
| **Node.js & npm** | **Node.js 20+** and npm | `node --version && npm --version` |
| **Code Editor / IDE** | VS Code (with C# Dev Kit), JetBrains Rider, or Visual Studio 2022/2026 | — |

> **Port Check:** Make sure no unrelated local PostgreSQL service is already bound to port `5432`, no app is using backend ports `5208`/`7113`, and no dev server is using Vite port `5173`.

---

## Exercise 1 — Clone the Repository

### Objective
Download a local copy of the Olgax Book repository from GitHub onto your computer. *(Skip cloning if you already cloned the repo and go to Exercise 2.)*

### Exact Command
```bash
git clone https://github.com/OLGAX-com/olgax-booking.git
cd olgax-booking
```

### Expected Result
- Git prints `Cloning into 'olgax-booking'...` and finishes without errors.
- Your terminal prompt is now inside the `olgax-booking/` directory containing `README.md`, `compose.yaml`, `backend/`, `frontend/`, and `docs/`.

### Common Errors & Safe Troubleshooting
- **Authentication failure / `Repository not found`:** Ensure your GitHub account has collaborator access to `OLGAX-com/olgax-booking` and sign in via Git Credential Manager / `gh auth login` / SSH key.
- **`destination path 'olgax-booking' already exists`:** You already have the folder; `cd olgax-booking` instead of cloning again.

---

## Exercise 2 — Switch to `develop` and Synchronize It

### Objective
Ensure your local repository points to the shared `develop` integration branch at the current verified baseline (`14cf581` or newer).

### Exact Command
```bash
git switch develop
git pull origin develop
git log -n 3 --oneline
```

### Expected Result
- Output confirms `Switched to branch 'develop'` (or `Already on 'develop'`).
- `git pull origin develop` shows `Already up to date.` (or fast-forwards to the latest commit).
- `git log -n 3 --oneline` shows `14cf581 Merge pull request #12 from OLGAX-com/feature/shared-api-application-foundation` at the top (for the CP-1.3 baseline).

### Common Errors & Safe Troubleshooting
- **`error: Your local changes to the following files would be overwritten by checkout`:** Run `git status` to see uncommitted edits. Do not discard teammates' work—either inspect and discard accidental edits carefully or ask the team lead before resetting.
- **`git: 'switch' is not a git command`:** Your Git version is older than 2.23; update Git, or use `git checkout develop`.

---

## Exercise 3 — Start PostgreSQL Using Docker Compose

### Objective
Configure your local environment file (`.env`) from `.env.example` and launch the PostgreSQL 17 database container defined in `compose.yaml`.

### Exact Command
First, create `.env` if you do not have one yet (choose your own local password—never commit `.env`!):
```bash
# macOS / Linux / Git Bash
cp .env.example .env
```
Open `.env` in your editor and replace `replace_with_a_local_password` with a local password you will remember:
```dotenv
POSTGRES_DB=olgax_book
POSTGRES_USER=olgax
POSTGRES_PASSWORD=<your_local_password_here>
```
Then start the database container from the repo root:
```bash
docker compose up -d
```

### Expected Result
- Docker pulls `postgres:17-alpine` (first run only), creates volume `olgax_book_postgres_data`, and starts container `olgax-book-postgres`.
- Terminal prints `Container olgax-book-postgres  Started` (or `Healthy`).

### Common Errors & Safe Troubleshooting
- **`environment variable POSTGRES_PASSWORD is required: Set POSTGRES_PASSWORD in .env`:** You skipped creating `.env` or left `POSTGRES_PASSWORD=` blank. Create `.env` in the repo root right next to `compose.yaml`.
- **`Cannot connect to the Docker daemon`:** Start **Docker Desktop** (Windows/macOS) or the `docker` service (Linux) and wait until Docker reports it is running.
- **`Bind for 0.0.0.0:5432 failed: port is already allocated`:** Another PostgreSQL instance is already using port `5432` on your machine. Stop the local OS PostgreSQL service (`brew services stop postgresql` on macOS, Services app on Windows, or `sudo systemctl stop postgresql` on Linux) rather than changing `compose.yaml`.

---

## Exercise 4 — Verify Database Container Health

### Objective
Confirm that the `olgax-book-postgres` container is running, healthy, and accepting connections.

### Exact Command
```bash
docker compose ps
docker compose logs --tail=30 postgres
```

### Expected Result
- `docker compose ps` shows service `postgres` (`olgax-book-postgres`) with state **`Up ... (healthy)`** and port **`0.0.0.0:5432->5432/tcp`**.
- `docker compose logs` shows `database system is ready to accept connections` without repeating fatal startup errors.

### Common Errors & Safe Troubleshooting
- **Status shows `starting`:** Wait 5–10 seconds and re-run `docker compose ps` (the healthcheck runs every `5s`).
- **Status shows `unhealthy` or `Restarting`:** Inspect `docker compose logs postgres`. Often a mismatched password or corrupted volume on a failed initial start causes this; if you have no important local data yet, reset cleanly with `docker compose down -v` and `docker compose up -d`.

---

## Exercise 5 — Connect Using pgAdmin

### Objective
Connect pgAdmin 4 to your containerized PostgreSQL server so you can browse schemas and data visually.

### Exact Steps (GUI)
1. Open **pgAdmin 4**.
2. Right-click **Servers** → **Register → Server...**
3. Under **General**, set **Name** to `Olgax Book Local`.
4. Under **Connection**, enter:
   - **Host name/address:** `localhost`
   - **Port:** `5432`
   - **Maintenance database:** `olgax_book`
   - **Username:** `olgax`
   - **Password:** *(the local password you put in `.env`)*
5. Click **Save**.

### Expected Result
- `Olgax Book Local` connects and expands in the left Object Explorer showing **Databases → `olgax_book`**.

### Common Errors & Safe Troubleshooting
- **`password authentication failed for user "olgax"`:** Check the exact `POSTGRES_PASSWORD` value in your `.env` file. Note that PostgreSQL only reads `POSTGRES_PASSWORD` the **very first time** the volume `olgax_book_postgres_data` is initialized—changing `.env` later will not change an existing volume's password unless you run `docker compose down -v && docker compose up -d` (warning: destroys local data).
- **`Connection refused (localhost:5432)`:** Run `docker compose ps` to confirm `olgax-book-postgres` is running and healthy.

---

## Exercise 6 — Apply Baseline Migration & Inspect Existing Database Tables

### Objective
Configure your local API database connection string safely using .NET User Secrets, apply the baseline EF Core migration (`20261202180231_001_PlatformBaseline`), and verify all **26 MVP tables** in pgAdmin.

*(Why User Secrets? Neither `appsettings.json` nor `appsettings.Development.json` commits a connection string with passwords—`OlgaxBook.API.csproj` defines a `UserSecretsId` specifically so each developer keeps their local connection string outside Git.)*

### Exact Commands
1. Store your local connection string in .NET User Secrets (replace `<your_local_password_here>` with your `.env` password):
   ```bash
   dotnet user-secrets --project backend/src/OlgaxBook.API \
     set "ConnectionStrings:DefaultConnection" \
     "Host=localhost;Port=5432;Database=olgax_book;Username=olgax;Password=<your_local_password_here>"
   ```
2. Apply all EF Core migrations to your local `olgax_book` database:
   ```bash
   dotnet ef database update \
     --project backend/src/OlgaxBook.Infrastructure \
     --startup-project backend/src/OlgaxBook.API
   ```
3. Inspect tables in **pgAdmin**: expand **`Olgax Book Local` → `Databases` → `olgax_book` → `Schemas` → `public` → `Tables`** (refresh if already open). Optionally also inspect from terminal:
   ```bash
   docker exec -it olgax-book-postgres psql -U olgax -d olgax_book -c "\dt"
   ```

### Expected Result
- `dotnet ef database update` prints `Applying migration '20261202180231_001_PlatformBaseline'.` and finishes with `Done.` (or `No migrations were applied. The database is already up to date.` if already applied).
- pgAdmin / `\dt` lists **27 tables** in schema `public`: the **26 application & Identity tables** (`asp_net_*`, `businesses`, `appointments`, `services`, `payments`, etc.) plus EF Core's **`__ef_migrations_history`** tracking table.

### Common Errors & Safe Troubleshooting
- **`Could not execute because the specified command or file was not found` (`dotnet ef`):** Install the EF Core CLI tool: `dotnet tool install --global dotnet-ef` and reopen your terminal so PATH refreshes.
- **`Database connection string 'DefaultConnection' is missing.`:** Re-run step 1 above targeting `--project backend/src/OlgaxBook.API`. Ensure you ran it from the repo root.
- **Remember:** Look at tables in pgAdmin in **read-only inspection mode**—do **not** manually add columns or rename tables in pgAdmin!

---

## Exercise 7 — Build the Backend Solution

### Objective
Restore NuGet dependencies and compile all four backend projects (`Domain`, `Application`, `Infrastructure`, `API`).

### Exact Command
```bash
dotnet restore backend/OlgaxBook.sln
dotnet build backend/OlgaxBook.sln --no-restore
```

### Expected Result
- Output ends with **`Build succeeded.`** with **`0 Warning(s)`** and **`0 Error(s)`**.

### Common Errors & Safe Troubleshooting
- **Target framework error (`NETSDK1045: The current .NET SDK does not support targeting .NET 10.0`):** Install the **.NET 10 SDK** and confirm `dotnet --version` prints `10.x.x`.
- **NuGet network failure during `dotnet restore`:** Check your internet/proxy connection and re-run `dotnet restore backend/OlgaxBook.sln`.

---

## Exercise 8 — Run the API

### Objective
Start the `OlgaxBook.API` web server locally using the `http` launch profile (`launchSettings.json`).

### Exact Command
```bash
dotnet run --project backend/src/OlgaxBook.API --launch-profile http
```
*(Keep this terminal window running while performing Exercises 9 and 10; press `Ctrl+C` later when finished.)*

### Expected Result
- Console logs show:
  - `Using launch settings from backend/src/OlgaxBook.API/Properties/launchSettings.json...`
  - `Now listening on: http://localhost:5208`
  - `Application started. Press Ctrl+C to shut down.`

### Common Errors & Safe Troubleshooting
- **`InvalidOperationException: Database connection string 'DefaultConnection' is missing.`:** Set `ConnectionStrings:DefaultConnection` via `dotnet user-secrets` as shown in Exercise 6.
- **`Failed to bind to address http://127.0.0.1:5208: address already in use`:** Another terminal already has `OlgaxBook.API` running; stop that terminal instead of changing `launchSettings.json`.
- **Untrusted HTTPS dev cert warning:** Using `--launch-profile http` avoids dev-cert setup for this workshop; if you later use `--launch-profile https` (`https://localhost:7113`), run `dotnet dev-certs https --trust` on Windows/macOS.

---

## Exercise 9 — Verify the Health Endpoint

### Objective
Send an HTTP `GET` request to `HealthController` (`/api/health`) and verify it successfully connects to PostgreSQL.

### Exact Command (Run in a Second Terminal While API Is Running)
```bash
curl -i http://localhost:5208/api/health
```
*(Or open `http://localhost:5208/api/health` in your browser.)*

### Expected Result
- Status line: **`HTTP/1.1 200 OK`**
- Body:
  ```json
  {"status":"Healthy","database":"Connected"}
  ```
- *(Optional verification test: if you temporarily run `docker compose stop`, `/api/health` returns `503 Service Unavailable` with `{"status":"Unhealthy","database":"Unavailable"}`; run `docker compose start` afterward to restore connectivity.)*

### Common Errors & Safe Troubleshooting
- **`curl: (7) Failed to connect to localhost port 5208`:** Check the Exercise 8 terminal—`OlgaxBook.API` is not running or exited due to missing User Secrets.
- **`503 Service Unavailable` (`Unhealthy`):** Run `docker compose ps` to ensure PostgreSQL is running and verify the password in `dotnet user-secrets` matches `.env`.

---

## Exercise 10 — Open the OpenAPI Documentation

### Objective
Inspect the live OpenAPI v1 specification generated by `AddOpenApi()` / `MapOpenApi()` in Development mode.

### Exact Command / Browser URL
Open **`http://localhost:5208/openapi/v1.json`** in your browser, or fetch it in terminal:
```bash
curl -s http://localhost:5208/openapi/v1.json | head -n 40
```

### Expected Result
- Returns `200 OK` JSON containing `"openapi": "3.x.x"`, `"info": { "title": "OlgaxBook.API | v1", ... }`, and the `/api/health` path.
- **Important note:** Olgax Book currently maps **raw OpenAPI JSON** via `MapOpenApi()` (`/openapi/v1.json`); there is **no Swagger UI or Scalar web UI** installed at `/swagger` yet.

### Common Errors & Safe Troubleshooting
- **`404 Not Found` at `/swagger`:** Expected! Use `/openapi/v1.json`, not `/swagger`.
- **`404 Not Found` at `/openapi/v1.json`:** Confirm `ASPNETCORE_ENVIRONMENT=Development` (the `http` launch profile sets this automatically; running the built DLL directly without `Development` disables `app.MapOpenApi()`).

---

## Exercise 11 — Run the Frontend

### Objective
Install frontend dependencies and start the Vite development server to verify the React 19 + Tailwind CSS v4 component library showcase runs cleanly.

### Exact Commands (From Repo Root)
```bash
cd frontend
npm install
npm run dev
```
Open the URL printed in your terminal (normally **`http://localhost:5173`**) in your browser.  
Once inspected, press `Ctrl+C` and also run the quality checks:
```bash
npm run lint
npm run build
```

### Expected Result
- `npm run dev` starts Vite on `http://localhost:5173` and renders the Olgax Book UI showcase (`AppHeader`, `AppSidebar`, `WorkspaceSwitcher`, cards, tables, modals, badges, and buttons from `frontend/src/App.tsx`).
- `npm run lint` and `npm run build` exit with code `0` (`tsc -b && vite build`).
- **Reminder:** Today's frontend shows reusable UI components with sample mock data inside `App.tsx`; routing and live API integration (`SF-08`) are not built yet.

### Common Errors & Safe Troubleshooting
- **`vite: command not found` or module errors:** Make sure you ran `npm install` inside `frontend/` (not at the repo root!).
- **Port `5173` in use:** Check if another Vite server is running; note `appsettings.Development.json` whitelists `http://localhost:5173` and `http://localhost:4173` for CORS when API integration starts.
- **`frontend/dist/` appeared or changed:** `frontend/dist/` is listed in `.gitignore`; never commit build artifacts.

---

## Exercise 12 — Create a Temporary Feature Branch and Inspect Git Status (No Commit/Push)

### Objective
Practice creating an isolated `feature/*` branch, verifying `git status`, and cleaning up safely without committing or pushing anything.

### Exact Commands (Return to Repo Root First)
```bash
# If you are still in frontend/, go back to repo root:
cd ..

# 1. Create a temporary feature branch from develop
git switch -c feature/onboarding-sandbox-test

# 2. Verify active branch and working-tree status
git branch --show-current
git status

# 3. Clean up by switching back to develop and deleting the temporary branch
git switch develop
git branch -d feature/onboarding-sandbox-test
```

### Expected Result
- `git branch --show-current` prints `feature/onboarding-sandbox-test`.
- `git status` reports `On branch feature/onboarding-sandbox-test` and `nothing to commit, working tree clean` (confirming `.env` and `node_modules/` are properly ignored by `.gitignore`!).
- After cleanup, `git branch --show-current` is `develop` and `feature/onboarding-sandbox-test` is deleted.

### Common Errors & Safe Troubleshooting
- **`.env` shows up in `git status`:** Do **not** `git add` it! Check that the file is named exactly `.env` (covered by `.gitignore`) and not `.env.local.txt` or similar.
- **`git branch -d` says you cannot delete the branch you are currently on:** Run `git switch develop` first, then run `git branch -d feature/onboarding-sandbox-test`.

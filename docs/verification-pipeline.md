# Olgax Book — Local & CI Verification Pipeline Guide

This guide explains how every developer on **Team Dark Devs** verifies backend and frontend changes locally before opening a Pull Request to `develop`, and how GitHub Actions validates every PR automatically.

---

## 1. Quick One-Command Local Verification (macOS / Linux / Git Bash)

From the repository root:

```bash
./scripts/verify.sh
```

What this runs (matching CI):
1. Starts the isolated PostgreSQL 17 test container (`postgres-test` on port `5433`, separate from your local dev DB on `5432`).
2. Builds `backend/OlgaxBook.sln`.
3. Runs all unit tests (`OlgaxBook.UnitTests`) and PostgreSQL integration tests (`OlgaxBook.IntegrationTests`).
4. Runs `npm --prefix frontend run lint` (`eslint .`) and `npm --prefix frontend run build` (`tsc -b && vite build`).

If you only changed pure Domain/Application/Frontend logic and do not have Docker running:

```bash
./scripts/verify.sh --unit-only
```

If NuGet packages are already restored locally and you are offline:

```bash
./scripts/verify.sh --no-restore
```

---

## 2. Step-by-Step Verification Commands (All Platforms / PowerShell)

Run these commands directly from the repository root:

### Backend Build & Unit Tests (No Database Required)

```bash
dotnet build backend/OlgaxBook.sln
dotnet test backend/tests/OlgaxBook.UnitTests/OlgaxBook.UnitTests.csproj --no-build --verbosity normal
```

### Full Backend Suite (Unit + PostgreSQL 17 Integration Tests)

```bash
docker compose up -d --wait postgres-test
dotnet build backend/OlgaxBook.sln
dotnet test backend/OlgaxBook.sln --no-build --verbosity normal
```

- `PostgresTestFixture` automatically connects to `olgax_book_test` on port `5433` (via `backend/tests/OlgaxBook.IntegrationTests/appsettings.Testing.json`), applies EF Core migrations on startup, and truncates tables cleanly between tests.
- Your local development database (`olgax_book` on port `5432`) is **never** modified or wiped by tests.

### Frontend Lint & Production Build

```bash
npm --prefix frontend run lint
npm --prefix frontend run build
```

---

## 3. GitHub Actions CI Workflow (`.github/workflows/ci.yml`)

Every Pull Request targeting `develop` or `main` (and every push to `develop`) automatically runs two parallel checks on `ubuntu-latest`:

| Check Name | What It Runs | Environment |
|---|---|---|
| **Backend Build & Test** | `dotnet restore`, `dotnet build --configuration Release`, `dotnet test --configuration Release` | .NET 10 SDK + `postgres:17-alpine` service (`5433`, `OLGAXBOOK_TEST_CONNECTION_STRING`) |
| **Frontend Lint & Build** | `npm ci`, `npm run lint`, `npm run build` | Node.js 20 |

Both checks must report green (`Passed`) before merging a PR into `develop`.

---

## 4. Recommended GitHub Branch Protection Settings (`develop`)

In GitHub **Settings → Branches → Branch protection rules (`develop`)**:
- Enable **Require a pull request before merging** (at least 1 approving review).
- Enable **Require status checks to pass before merging**.
- Add required status checks:
  - `Backend Build & Test`
  - `Frontend Lint & Build`

---

## 5. Common Troubleshooting

- **Docker connection refused on port `5433`:** Start Docker Desktop and run `docker compose up -d --wait postgres-test`.
- **API startup fails locally with `Jwt:SigningKey is missing`:** That only affects `dotnet run` in `Development`. Set a local user-secret once (`dotnet user-secrets set "Jwt:SigningKey" "<32+-char-local-secret>" --project backend/src/OlgaxBook.API/OlgaxBook.API.csproj`). Integration tests use `"Testing"` mode and do not need `user-secrets`.
- **NuGet `NU1900` offline warnings on build:** Harmless when offline; real errors (`error NU...` or `error CS...`) will fail the build cleanly.

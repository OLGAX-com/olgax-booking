#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
cd "$REPO_ROOT"

UNIT_ONLY=false
NO_RESTORE=false

for arg in "$@"; do
  case "$arg" in
    --unit-only)
      UNIT_ONLY=true
      ;;
    --no-restore)
      NO_RESTORE=true
      ;;
    *)
      echo "Unknown option: $arg" >&2
      echo "Usage: ./scripts/verify.sh [--unit-only] [--no-restore]" >&2
      exit 1
      ;;
  esac
done

BUILD_FLAGS=()
if [[ "$NO_RESTORE" == true ]]; then
  BUILD_FLAGS+=(--no-restore)
fi

if [[ "$UNIT_ONLY" == true ]]; then
  echo "[1/4] Skipping postgres-test container (--unit-only mode)"
else
  echo "[1/4] Starting isolated PostgreSQL test container (postgres-test)..."
  docker compose up -d --wait postgres-test
fi

echo "[2/4] Building backend solution..."
if [[ ${#BUILD_FLAGS[@]} -gt 0 ]]; then
  dotnet build backend/OlgaxBook.sln "${BUILD_FLAGS[@]}"
else
  dotnet build backend/OlgaxBook.sln
fi

echo "[3/4] Running backend tests..."
if [[ "$UNIT_ONLY" == true ]]; then
  dotnet test backend/tests/OlgaxBook.UnitTests/OlgaxBook.UnitTests.csproj --no-build --verbosity normal
else
  dotnet test backend/OlgaxBook.sln --no-build --verbosity normal
fi

echo "[4/4] Running frontend lint and production build..."
npm --prefix frontend run lint
npm --prefix frontend run build

echo "All verification checks passed."

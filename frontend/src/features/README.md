# Frontend Feature Architecture (`src/features/`)

This directory organizes domain-specific frontend modules for **Olgax Book** without duplicating shared infrastructure.

## Directory Convention

```text
frontend/src/
├── components/
│   ├── layout/
│   └── ui/
├── features/
│   ├── auth/
│   ├── workspaces/
│   ├── booking/
│   ├── services/
│   ├── payments/
│   ├── customers/
│   ├── dashboard/
│   └── settings/
├── lib/
│   ├── apiClient.ts
│   └── format.ts
├── pages/
├── routes/
├── styles/
└── types/
```

## Layer Responsibilities

- `components/`: Shared, reusable layout shells (`layout/`) and design-system UI primitives (`ui/`). Do not duplicate or re-create these inside feature folders.
- `features/`: Module-specific feature folders containing feature pages, module UI components, custom hooks, feature-level API wrappers, and feature-specific TypeScript types.
  - `auth/` — Platform authentication and session views (M1)
  - `workspaces/` — Business/workspace creation, switching, and membership management (M1)
  - `booking/` — Public booking workflow and appointment management (M2)
  - `services/` — Services, staff, schedules, and resource management (M3)
  - `payments/` — Notifications and manual payment recording (M4)
  - `customers/` — Customer directory and profiles (M2/M5)
  - `dashboard/` — Business overview and analytics (M5)
  - `settings/` — Business profile, timezone, and operating hours configuration (M5)
- `lib/`: Shared non-UI utilities, including the typed Fetch API client (`apiClient.ts`) and shared date/time/money formatters (`format.ts`).
- `pages/`: Top-level route pages (such as `NotFoundPage.tsx`) and temporary development/routing placeholders.
- `routes/`: Central React Router configuration (`router.tsx`).
- `types/`: Shared application and backend API contract types (`api.ts`).

## Guidelines

1. **Keep feature code scoped:** Feature-specific components, hooks, types, and API functions belong inside their respective `features/<feature>/` directory.
2. **Reuse shared layers:** Always import shared UI components from `components/`, transport helpers from `lib/apiClient.ts`, display formatters from `lib/format.ts`, and shared DTO contracts from `types/api.ts`.
3. **Use relative imports:** No `@/` path alias is configured in `tsconfig.app.json` or `vite.config.ts`. Follow existing relative import paths (for example, `../../lib/apiClient` or `../../lib/format`).
4. **Create directories on demand:** Do not add empty directories, dummy `index.ts` barrel files, or `.gitkeep` placeholders. Create a feature folder only when implementing actual code for that feature.

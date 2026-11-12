# Olgax Book — Frontend

The frontend application for **Olgax Book**, an open-source, self-hostable appointment and booking management platform for service-based businesses.

## Tech Stack

- React 19
- TypeScript
- Vite
- Tailwind CSS v4

## Prerequisites

- Node.js 20 or later
- npm

## Getting Started

### 1. Install dependencies

```bash
npm install
```

### 2. Start the development server

```bash
npm run dev
```

The application will be available at the local URL displayed in your terminal.

### 3. Run lint checks

```bash
npm run lint
```

### 4. Build for production

```bash
npm run build
```

## Project Structure

```text
src/
├── app/
├── components/
│   ├── ui/
│   └── shared/
├── features/
│   ├── auth/
│   ├── booking/
│   ├── appointments/
│   ├── services/
│   ├── staff/
│   ├── notifications/
│   ├── payments/
│   └── dashboard/
├── hooks/
├── lib/
├── services/
├── types/
├── App.tsx
├── index.css
└── main.tsx
```

## Development Guidelines

- Use TypeScript for application code.
- Build reusable components where appropriate.
- Keep feature-specific code inside its respective feature directory.
- Follow the team's Git branching and pull request workflow.
- Do not commit environment variables, secrets, dependencies, or build output.

---

**Olgax Book — Team Dark Devs**
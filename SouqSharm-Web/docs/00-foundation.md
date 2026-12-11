# Souq Sharm web: foundation (P0)

The frontend workspace for the Staff and Merchant dashboards. Everything lives under `SouqSharm-Web/`; the mobile folder and the backend are not touched.

## Layout

```
SouqSharm-Web/
  apps/
    onboarding/   Next.js App Router. Owns ALL onboarding, including sign-in (the form arrives in P1).
    admin/        React + Vite + TypeScript + React Router. Staff dashboard, served under /admin/.
    vendor/       React + Vite + TypeScript + React Router. Merchant dashboard, served under /vendor/.
  packages/
    config/       tsconfig, ESLint rules (import boundaries, RTL, no raw colours/inline styles/fetch), public-env reader.
    ui/           Tokens, Tailwind theme, base components, DataState, AppShell, i18n shell, brand asset paths.
    api-client/   Transport only (same-origin fetch, CSRF header, single-flight refresh, typed errors).
    auth/         Session store, PermissionGate, AreaGate.
  docs/           This folder.
```

An app is thin: `src/routes/` only maps a path to a feature; each feature keeps its screens, queries, forms and components together under `src/features/<name>/`. Apps never import other apps. Packages never import apps. A package is imported through its public entry point, never through its `src` folder. ESLint enforces all three (`packages/config/eslint/rules.test.ts` plants a bad import and checks it is refused).

## Commands

Node 22.22 or newer, pnpm 12 (`packageManager` in `package.json`). Versions are pinned once, in the catalog in `pnpm-workspace.yaml`.

| Command                                                   | What it does                                                                                                                                                |
| --------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `pnpm install`                                            | Install. Install scripts of dependencies are blocked (`onlyBuiltDependencies` is empty).                                                                    |
| `pnpm typecheck`                                          | `tsc --noEmit` in every package and app.                                                                                                                    |
| `pnpm lint`                                               | ESLint over the whole workspace.                                                                                                                            |
| `pnpm format` / `pnpm format:write`                       | Prettier check / fix.                                                                                                                                       |
| `pnpm test`                                               | Vitest in every package and app.                                                                                                                            |
| `VITE_API_BASE=/api NEXT_PUBLIC_API_BASE=/api pnpm build` | Production builds. Without those values the build stops (no localhost fallback).                                                                            |
| `pnpm --filter @souqsharm/ui preview`                     | Development-only gallery of every UI state (`/?state=denied&lang=ar`).                                                                                      |
| `node packages/ui/scripts/screenshots.mjs <dir>`          | Photographs the gallery at 360/768/1280 in ar/en (ru at 360 and 1280) and checks overflow, direction, skip link and drawer. Needs Playwright with Chromium. |
| `pnpm tokens:gen`                                         | Regenerates `packages/ui/src/tokens/tokens.css` from `tokens.ts`. A test fails if they differ.                                                              |

## State, in one table (from the KMG frontend guidance)

| Kind                | Lives in                                              |
| ------------------- | ----------------------------------------------------- |
| Server data         | TanStack Query (added with the first data screen, P1) |
| Filters, sort, page | URL search params                                     |
| Form drafts         | React Hook Form + Zod                                 |
| Open/selected UI    | `useState` in the component                           |
| Language, session   | Context (`UiProvider`, `SessionProvider`)             |

## What P0 does not have

No sign-in form, no data screens, no generated API client (there is no OpenAPI snapshot yet), no reverse proxy, no CI file, no real brand artwork or fonts. See `01-design-tokens.md` and `02-auth-transport-contract.md`.

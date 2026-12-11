# @souqsharm/ui

Owns: design tokens (`src/tokens`), the Tailwind theme, base components, `DataState`, `AppShell`, i18n, brand asset paths. Change a colour in `tokens.ts` and run `pnpm tokens:gen`: both dashboards follow.
Must not import: apps, `api-client` or `auth`. The development gallery is in `preview/` and is not exported.
Shared components and the reference colours are listed in `docs/05-shared-ui.md`; `components.json` configures the shadcn CLI for this package. Gallery: `/?view=components&lang=ar`.

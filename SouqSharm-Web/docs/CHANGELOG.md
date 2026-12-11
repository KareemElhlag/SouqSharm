# Changelog (SouqSharm-Web)

## SignalR notifications client (2026-12-12)

- Live notifications in Admin and Vendor over `/hubs/notifications` through the new shared `packages/notifications` (`@microsoft/signalr` 11.0.0): cookie authentication only (no token in JavaScript, no accessTokenFactory), CSRF header on negotiate, bounded reconnect with backoff and a session re-check before each attempt (expired cookie refreshes, revoked session stops), REST resync of list + unread count on every (re)connect, live unread badge, list insertion without refresh, and a dismissible arrival banner. Logout/account switch stops the connection cleanly.
- Hub row in `docs/06-endpoint-coverage.md` covered; endpoint coverage stays 117 of 170 (hub is outside the controller count). Design and security notes in `docs/10-signalr-notifications.md`.
- Not included: Redis backplane live test, customer/public realtime, Bookables (deferred), native Arabic/Russian review.

## Onboarding/Auth stage (2026-12-11)

- Registration for customer (email + phone) and merchant (email or phone) accounts, email confirmation with resend cooldown, forgot/reset password with the backend's generic anti-enumeration message, and a My account page for every account type: customer profile edit, change password, signed-in devices with end-session, and sign out everywhere. Customers now land on `/account` after sign-in; Admin/Vendor navigation links there too.
- 11 Identity endpoints covered; web coverage is now 117 of 170 (`docs/06-endpoint-coverage.md`, `docs/09-onboarding-auth.md`). JWKS/OpenID discovery stay classified as non-UI machine documents. No token reaches the frontend: HttpOnly cookies + CSRF only, passwords/OTP codes only in form state and cleared after submit.
- Not included: customer/public screens, Bookables (deferred), web SignalR client (next stage), terms page, captcha widget, native Arabic/Russian review.

## Vendor dashboard: full Vendor stage (2026-12-11)

- Vendor screens for all 34 Vendor endpoints plus the shared notification inbox: dashboard summary (with not-linked state), my store (profile submission, location, media with review state/rejection reasons, read-only settings), products CRUD with variants/extras/media/stock/movements, stock by SKU + CSV import, offers, read-only orders and reviews, my files (upload/list/delete), notifications. Approval states and rejection reasons visible everywhere the API returns them; destructive actions confirmed; ar/en/ru texts.
- Transport sends `FormData` bodies as multipart (file upload, stock CSV) with CSRF and no JSON content type. Product category picker uses the public category tree (one auxiliary endpoint); web coverage is now 106 of 170 (`docs/06-endpoint-coverage.md`, `docs/08-vendor-dashboard.md`).
- Bookables/bookings stay deferred (shown as Deferred, no screens). Backend gaps documented in `docs/08-vendor-dashboard.md` (store settings team-only, merchant orders/reviews read-only, offers carry ids only, pending profile texts not readable).
- Not included: customer/public screens, extra onboarding flows, web SignalR client, native Arabic/Russian review.

## Admin dashboard: full Admin stage (2026-12-11)

- Stage 0 coverage map (`docs/06-endpoint-coverage.md`): all 170 controller endpoints classified (Admin 63, Vendor 34, customer/public 18, auth/onboarding 17, shared notifications 4, internal/health 5, Bookables deferred 29), each mapped to a screen and status.
- Admin screens for every `/api/admin` endpoint plus the notification inbox: dashboard summary, store detail and all store actions, review queue, store categories, products/offers review, product categories, orders, users, staff and permissions, reviews moderation, platform settings, audit log, notifications. Permission-gated navigation, confirmation + required-reason dialogs, ar/en/ru texts.
- Bookables/bookings stay deferred (counts show as Deferred, no screens). Backend gaps documented in `docs/07-admin-dashboard.md` (pending profile-edit texts not readable, offers carry ids only, inventory sources not listable).
- Not included: vendor screens, customer/public screens, extra onboarding flows, web SignalR client, native Arabic/Russian review.

## Shared UI foundation (2026-12-11)

- Tokens: the brand blue and orange stay; yellow highlight, deep and mid navy, and the offer, fresh, career and sky roles (swatch, solid, tint, text) are added from the storefront reference with contrast tests. Shadow, layer, spacing, heading-size and breakpoint tokens are added.
- `packages/ui`: Card, Table, Pagination, Breadcrumb, Tabs, Select, DropdownMenu, Tooltip, Dialog, Label, Field, Textarea, Checkbox, Separator and EmptyState; Button variants `highlight` and `offer`; Badge tones `offer`, `fresh`, `career`, `sky`, `highlight`.
- `components.json` for the shadcn CLI and MCP. New exact pins for five Radix packages. A components gallery in the preview page.
- Not included: storefront components, any screen change, native Arabic and Russian review.

## P1 Sign-in and staff stores list (2026-12-11)

- Sign-in form in the Next.js onboarding app (`clientType: "web"`, cookies set by the API), redirect by account type, and a message for customer accounts.
- `signIn` in the session store and `homeFor` in the auth package.
- Stores list in the admin dashboard (`GET /api/admin/stores`, permission `stores.manage`): filters by status, name and store number kept in the address, paging, and every data state through `DataState`.
- ar, en and ru texts for both screens (Arabic and Russian not native reviewed).
- `dev/` holds a mock API, a one-origin dev server and a Playwright check of the sign-in flow; they are not the backend and not a deployment proxy.
- Not included: registration, password reset, store detail or actions, merchant screens, category names, generated API client, a run against the real API over HTTPS.

## P0 Foundation (2026-12-11)

- pnpm workspace (no Turborepo) with `packages/{config,ui,api-client,auth}` and `apps/{onboarding,admin,vendor}`.
- Design tokens from the new brand guide, Tailwind theme, base components, `DataState`, `AppShell`, i18n shell (ar RTL, en and ru LTR).
- Transport with CSRF, single-flight refresh and typed errors; session store and access gates.
- Import-boundary, RTL and no-raw-style ESLint rules, each with a planted-violation test.
- Not included: sign-in form, data screens, generated API client, proxy, real artwork and fonts.

# Sign-in and the staff stores list (P1)

## What a person can do

Open the web origin, sign in with email or phone and a password, and land on the dashboard for the account type: staff go to `/admin/`, merchants to `/vendor/`. A staff member with the `stores.manage` permission sees the Stores page and can filter by status, name and store number, and page through the result. A customer account gets a message that customers use the mobile app.

## How sign-in works

1. `apps/onboarding` shows `SignInForm` at `/`. Both fields are checked for presence before any request.
2. `signIn` posts `identifier`, `password` and `clientType: "web"` to `/api/identity/auth/login`. The API answers with HttpOnly cookies; the page never sees or stores a token.
3. The session store then reads `/api/identity/me` (and `/api/admin/me` for staff). If that read fails the form shows "Sign in did not work" instead of staying silent.
4. `homeFor(accountType)` gives the destination. The page navigates with a full load because the dashboards are separate apps on the same origin.
5. A visit to `/` while already signed in forwards at once.

Failure messages: wrong credentials (401), locked account (403), too many attempts (429), anything else. The password field is cleared after every failure.

## How the stores list works

`StoresScreen` is wrapped in `AreaGate` for staff with `stores.manage`; the API checks the permission again on each request. Filters live in the address (`?status=Active&search=Blue&number=SS-100001&page=2`), so a refresh, a shared link and the browser Back button keep the same view. Values that are not valid are dropped. The search is cut at 100 characters. The query keeps the previous rows while the next ones load, does not retry 401, 403 or validation failures, and retries twice otherwise. Every state (loading, empty, no results, denied, offline, error with a trace code, refreshing) comes from `DataState`.

## Running the browser check

The check runs the built apps behind one local origin, with a mock API that imitates the cookie names, the CSRF rule and the response shapes read from the backend code. It is not the backend.

```
VITE_API_BASE=/api NEXT_PUBLIC_API_BASE=/api pnpm build
(cd apps/onboarding && NEXT_PUBLIC_API_BASE=/api pnpm exec next start --port 3000) &
node dev/mock-api.mjs &
node dev/one-origin.mjs &
node dev/e2e-one-origin.mjs out-dir
```

Test accounts of the mock: `staff@test`, `nostores@test`, `merchant@test`, `customer@test` (password in the mock file), plus `locked@test` and `slow@test` for the 403 and 429 messages.

## Not verified yet

A real API (all shapes come from backend code), real HTTPS, Russian screens in a browser, native review of Arabic and Russian, axe, 200 percent text size. The category of a store is not shown because the list returns only an id.

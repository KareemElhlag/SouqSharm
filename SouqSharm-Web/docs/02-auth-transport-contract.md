# Auth and transport contract

**Source: backend code read at `feature/user-hold` (not an OpenAPI snapshot).** The API was not reachable on :5080 and no export exists in the repository, so nothing below is `OPENAPI`-verified and none of it has been run against a live API (`E2E`). P1 does both. Response shapes assume the API's default camelCase JSON.

## Sign-in cookies (web clients)

`POST /api/identity/auth/login` with `clientType: "web"` puts the tokens only in cookies; the body has no token.

| Cookie           | Use                              | Flags                                                      |
| ---------------- | -------------------------------- | ---------------------------------------------------------- |
| `__Host-ss_at`   | access token                     | HttpOnly, Secure, SameSite=Strict, Path=/                  |
| `__Secure-ss_rt` | refresh token                    | HttpOnly, Secure, SameSite=Strict, Path=/api/identity/auth |
| `__Host-ss_csrf` | CSRF token, readable by the page | Secure, SameSite=Strict, Path=/                            |

A POST/PUT/PATCH/DELETE that is cookie-authenticated must send `X-CSRF-Token` equal to the `__Host-ss_csrf` cookie, otherwise the API refuses it. Because of the `__Host-` prefix the cookies have no Domain, so **the API and all three apps must be served from one origin** (reverse proxy by path: `/` onboarding, `/admin`, `/vendor`, `/api`). The frontend never reads or stores a token and never puts one in a URL. CORS stays empty (same origin).

## What the transport does (`packages/api-client`)

- Same-origin `fetch` (`credentials: 'same-origin'`), JSON in and out, `Accept-Language` from the active UI language (the API translates its error messages by that header).
- `X-CSRF-Token` on every non-GET request, read from the CSRF cookie. `Idempotency-Key` when the caller passes one (checkout and booking creation need it).
- On `401` outside `/identity/auth/*`: one `POST /api/identity/auth/refresh` (body `{}`; the refresh token is read from the cookie), shared by all requests that failed together, then one retry. If the refresh fails or the retry is still `401`, `onSessionLost` is called and the error is `unauthorized`. A `409` from refresh (another tab renewed the cookies) still gets the one retry.
- Errors become `ApiError` with `kind` `offline | timeout | forbidden | unauthorized | validation | request`, plus `status`, `code`, `traceId` (from the body or the `X-Trace-Id` header) and `fieldErrors`. The body shape (`status, code, title, message, traceId, timestamp, errors[{field, code, message}]`) was read from `ErrorResponse`.
- No automatic retry of anything else. Whether a failed read is retried is the data layer's decision; a write is never retried silently.
- Responses are validated with a Zod schema at the call site when one is given.

## Session (`packages/auth`)

`GET /api/identity/me` gives the account (`id, accountType, displayName, isVerified, preferredLanguage`); for `accountType: "staff"`, `GET /api/admin/me` gives `permissions` (for example `stores.manage`). A `401` means signed out; any other failure is a failed read, shown apart from "signed out" and from "denied". `PermissionGate` and `AreaGate` decide only what to show: the API checks every request again. There is no fake store id for staff; a merchant's store comes from the backend.

## Public configuration (`packages/config`)

`VITE_API_BASE` (Vite apps) and `NEXT_PUBLIC_API_BASE` (Next) hold a same-origin path such as `/api`. They are compiled into the browser bundle, so nothing secret goes there. A production build stops if the value is missing, points at localhost, or points at Swagger. Development falls back to `/api`.

## Sign-in and the stores list (P1)

- `POST /api/identity/auth/login`, anonymous and strictly rate limited: body `identifier`, `password`, `clientType: "web"`. The API sets the three cookies; the body carries no token. Answers: `401` wrong credentials, `403` locked, suspended or closed, `429` too many attempts. `signIn` in the session store posts it (the identifier is trimmed), then reads the account; if the account cannot be read afterwards it throws, so the form never goes quiet.
- After sign-in the page goes to `/admin/` for `staff` and `/vendor/` for `merchant` (`homeFor`). A customer (`individual`) account gets a message, because customers use the mobile app. The destination is a fixed path per account type, never taken from the address.
- `GET /api/admin/stores` (permission `stores.manage`): query `status` (Draft, Active, Suspended, Closed), `search` (up to 100), `number`, `page`, `pageSize` (up to 100; the screen asks for 20). Answer `items, page, pageSize, totalCount, totalPages, hasPrevious, hasNext`; each item `id, number, categoryId, status, name (language map or null), ownerUserId, hasPendingEdit, pendingMedia, createdAtUtc`. Source: backend code (`StoreListItem`, `PagedList`), not OpenAPI. UNVERIFIED against a live API.

## Not decided yet

The single-origin proxy product for deployment (`dev/one-origin.mjs` is a dev stand-in, not a recommendation), the production CORS answer (none needed on one origin), the OpenAPI snapshot with the generated client, and whether tables use Latin or Arabic-Indic digits (Latin for now).

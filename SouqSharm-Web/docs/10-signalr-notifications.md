# SignalR notifications client (stage: SignalR web client)

Admin and Vendor now receive notifications live over the existing `/hubs/notifications` hub,
through the shared `packages/notifications` package (`@microsoft/signalr` 11.0.0). The REST inbox
from the Admin/Vendor stages stays the source of truth; realtime only makes it arrive without a
refresh. Endpoint coverage stays 117 of 170 — the hub is outside the 170 controller endpoints and
its row in `06-endpoint-coverage.md` moves from "later" to covered.

## Authentication: cookies, never a token in JavaScript

Web login puts the access token only in the HttpOnly `__Host-ss_at` cookie (Path=/, SameSite=Strict).
The dashboards, the API and the hub share one origin through the Caddy gateway, so the browser sends
that cookie on the SignalR negotiate request and on the WebSocket upgrade. The API's JWT setup reads
it for the hub path exactly like for REST (`JwtAuthenticationSetup.ReadToken`: Bearer header, then the
hub-only `access_token` query fallback, then the access cookie).

The `access_token` query fallback exists for mobile clients, which hold a token and cannot set a
WebSocket header. The web frontend never sees a token, so the client deliberately sets **no**
`accessTokenFactory`: nothing token-shaped enters a URL, storage, or a log. The readable CSRF cookie
is echoed as `X-CSRF-Token` on negotiate, the same double-submit as REST writes.

## Connection lifecycle

- One connection per signed-in account, started by the dashboard layout only for its account type
  (staff in Admin, merchant in Vendor) and keyed by account id. Logout disables it (clean stop);
  an account switch stops the old connection before the new one starts.
- On every (re)connect the client invalidates the `['notifications']` react-query keys, so the
  inbox list and unread count refetch from REST and anything pushed while disconnected appears.
- A live `notificationReceived` push `{id,type,title,body,data,createdAtUtc,readAtUtc}` (zod-validated,
  deduplicated by id) bumps the cached unread count immediately, invalidates the same queries so the
  list inserts the item, and shows a dismissible banner with the server title/body as text.
- Marking one/all read already invalidates `['notifications']`, so the badge stays in sync.
- Drops reconnect with bounded backoff (1s, 2s, 5s, 10s, 30s, 30s, then offline until the next
  sign-in/remount — no infinite loop). Before each reconnect the client re-checks the session
  through the transport (`GET /api/identity/me`, which refreshes the cookies once on 401): an
  expired access cookie renews and reconnects, while a revoked session (the server also disconnects
  the hub on revocation) answers 401 and the client stops instead of looping on a dead session.

## Not included

Redis backplane live test (single-instance proof only; the backplane remains configuration-gated
as built on the backend), customer/public realtime surface, Bookables (deferred), native
Arabic/Russian review of the two new banner strings.

# Admin dashboard (stage: full Admin)

The staff dashboard now covers every existing `/api/admin` endpoint plus the shared
notification inbox. The endpoint-by-endpoint map is `06-endpoint-coverage.md`; this page is
the screen inventory and the rules the screens share.

## Screens

| Route                        | Permission                                  | What it does                                                                                                                                                                                                                                                                                                                                       |
| ---------------------------- | ------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/`                          | staff                                       | Dashboard summary by permission (sections without permission are null and hidden), products-by-store table. Bookable/booking counts show as **Deferred** with no screen link.                                                                                                                                                                      |
| `/stores`                    | `stores.manage`                             | Store list (existing) + create a Draft store.                                                                                                                                                                                                                                                                                                      |
| `/stores/review`             | `stores.manage`                             | Review queue: waiting profile edits and photos, oldest first.                                                                                                                                                                                                                                                                                      |
| `/stores/:id`                | `stores.manage` (+ `stock.manage` for sync) | Status actions (activate/suspend/restore/close, with-owner variants), owner link/transfer/unlink via unlinked-merchant search, profile-edit approve/reject with translations, staff profile for ownerless stores, media approve/reject, capabilities, 360 media, category, currency, direct contact, location, address visibility, inventory sync. |
| `/store-categories`          | `stores.manage`                             | Create/update store categories (names ar/en/ru, direct contact, default capabilities).                                                                                                                                                                                                                                                             |
| `/products`, `/products/:id` | `catalog.manage`                            | Product list (state/search; Pending uses the pending endpoint), detail with variants/extras/media, approve with translations + version, reject with reason + version.                                                                                                                                                                              |
| `/offers`                    | `catalog.manage`                            | Offers list (Pending uses the pending endpoint), approve/reject with version.                                                                                                                                                                                                                                                                      |
| `/product-categories`        | `catalog.manage`                            | Category tree, create (with parent), rename, activate/deactivate.                                                                                                                                                                                                                                                                                  |
| `/orders`, `/orders/:id`     | `orders.manage`                             | Order list (status/number), detail with lines and history, forward status moves only; cancel needs a reason and returns stock; OnHold is explained, not selectable.                                                                                                                                                                                |
| `/users`, `/users/:id`       | `users.manage`                              | Customer/merchant accounts, detail (contact confirmation, suspension, owned store, saved addresses), suspend/restore/close.                                                                                                                                                                                                                        |
| `/staff`                     | `staff.manage`                              | Create staff (password sent once, never stored in the UI), replace permissions, terminate (suspend + revoke sessions), reactivate.                                                                                                                                                                                                                 |
| `/reviews`                   | `moderation`                                | Moderation list (target/removed/search), remove with a required reason.                                                                                                                                                                                                                                                                            |
| `/settings`                  | `settings.manage`                           | WhatsApp number, order message templates, enabled languages, each with source and reset-to-server-config. Booking templates are read-only (bookings deferred).                                                                                                                                                                                     |
| `/audit`                     | `audit.read`                                | Audit trail with action-prefix and entity-type filters; details are shown masked as the API returns them.                                                                                                                                                                                                                                          |
| `/notifications`             | any staff                                   | Inbox, unread count (also a nav badge), mark one/all read. REST only; the SignalR client is a later stage.                                                                                                                                                                                                                                         |

## Shared rules

- Navigation and screens are permission-gated (`AreaGate` + `hasPermission`); hiding is UX
  only, the API re-checks every request. A denied screen says which permission is missing.
- Every list/detail goes through `DataState` (loading/empty/no-results/denied/offline/error)
  and filters live in the address, like the stores list.
- Destructive or consequential actions sit behind a confirmation dialog; actions whose
  endpoint requires a reason refuse to submit without one. Server errors (with field
  errors) show inline; success is announced inline and queries are invalidated.
- No token is stored in the frontend: HttpOnly cookies + CSRF through the existing
  transport, unchanged.
- All new strings exist in ar/en/ru (key-parity test). Arabic and Russian are not
  native-reviewed, same as the earlier screens.
- Unknown enum values render as the server sent them instead of breaking a list.

## Backend gaps (documented, not worked around)

1. **Pending store profile edit texts are not readable.** `StoreDetailsResponse` returns
   `pendingRevisionId` only; the name/description are the approved profile. Approving
   requires sending full translations, so the screen starts from the approved texts and
   warns the staff member to check the submitted texts with the merchant first. Fix on the
   backend: include the pending revision's source-language texts (and source language) in
   the store details or review-queue item.
2. **Offers carry ids only.** `OfferListItem` has no product/store name and there is no
   `GET /api/admin/offers/{id}`; the screen links to the product by id.
3. **Inventory sources are not listable.** Inventory sync takes a free-text `source`; no
   endpoint lists registered sources, so the screen asks for the exact configured name.
4. **Booking settings are read-only here** because bookings are deferred; the contract
   still returns them.

## Deferred / not in this stage

Bookables and bookings (29 endpoints, deferred by KaRim to the team stage), vendor
screens, customer/public screens, extra onboarding flows (registration, password,
verification, sessions), and the web SignalR client. See `06-endpoint-coverage.md`.

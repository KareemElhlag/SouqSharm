# Vendor dashboard (stage: full Vendor)

The merchant dashboard now covers every existing Vendor endpoint (34) plus the shared
notification inbox. The endpoint-by-endpoint map is `06-endpoint-coverage.md`; this page is
the screen inventory and the rules the screens share.

## Screens

| Route                    | What it does                                                                                                                                                                                                                                                                                                                                                                 |
| ------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `/`                      | Merchant dashboard summary: linked store (number, status, pending profile edit/photos), products by approval state with out-of-stock and pending offers, requested orders, reviews (new/total). Before a store is linked, an explicit not-linked state. Bookable/booking counts show as **Deferred** with no screen link.                                                    |
| `/store`                 | My store: status and pending-revision banner, read-only settings (capabilities, currency, 360 flag, address published, direct contact — see gaps), profile edit submission (one source language, waits for the team, approved profile stays visible), location (applies immediately), store media add/replace/remove with review state and rejection reason, status history. |
| `/products`              | My products by approval state (Pending/Approved/Rejected/Archived, archived badge), paged, plus create (public category picker, source language, texts/features, price in store currency, barcode/SKU, initial stock). A new product is Pending.                                                                                                                             |
| `/products/:id`          | Product detail: approval state + rejection reason, edit, archive/unarchive (confirmed), variants CRUD, extras CRUD (availability toggle), media add/remove (upload then claim), stock set/add for the base product or a variant, stock movement log (paged).                                                                                                                 |
| `/stock`                 | Stock by SKU (set/add, optional reference) and CSV import (`sku,quantity`, multipart), with the applied-lines/products-changed result.                                                                                                                                                                                                                                       |
| `/offers`                | My offers with approval state, rejection reason and cancelled state; create (product picker from my products, percent 1–99 or fixed, period), edit terms (back to Pending), cancel (confirmed).                                                                                                                                                                              |
| `/orders`, `/orders/:id` | My purchase requests by status and one request's lines/totals/history. **Read-only**: the team moves orders; there is no merchant status endpoint, and the screens say so.                                                                                                                                                                                                   |
| `/reviews`               | Reviews on my store and its listings, newest first, with removed state and removal reason. **Read-only**: no reply endpoint exists.                                                                                                                                                                                                                                          |
| `/files`                 | My uploads: upload an image for a purpose (`store-media`/`product-media`), list with signed previews, delete (confirmed; refused while attached).                                                                                                                                                                                                                            |
| `/notifications`         | Shared inbox, same behaviour as Admin: unread count (also a nav badge), mark one/all read. REST only; the SignalR client is a later stage.                                                                                                                                                                                                                                   |

## Shared rules

- Merchant account only (`AreaGate accountType="merchant"`); ownership is the API's job —
  the store always comes from the account link, never from the address, and another
  store's product/order answers 404. Hiding navigation is UX only.
- Approval states are always visible (Pending/Approved/Rejected/Archived/Cancelled) and
  rejection reasons render wherever the API returns them (product, offer, store media);
  nothing is invented client-side. Content edits warn that they send the item back to
  Pending; stock edits state that they need no approval.
- Every list/detail goes through `DataState` (loading/empty/no-results/denied/offline/error)
  and filters live in the address, like the Admin screens.
- Destructive actions (archive, cancel offer, delete media/file/variant/extra) sit behind a
  confirmation dialog. Server errors (with field errors) show inline; success is announced
  inline and queries are invalidated.
- No token is stored in the frontend: HttpOnly cookies + CSRF through the existing
  transport, unchanged. The transport now also sends `FormData` bodies as multipart
  (file upload, stock CSV import) without a JSON content type, CSRF still attached.
- All new strings exist in ar/en/ru (key-parity test). Arabic and Russian are not
  native-reviewed, same as the earlier screens.
- Unknown enum values render as the server sent them instead of breaking a list.
- The vendor shared layer (`features/shared`) mirrors the Admin one; extracting a common
  dashboard package for both apps is a later refactor, not done here to keep Admin untouched.

## Backend gaps (documented, not worked around)

1. **Store settings are team-only.** Capabilities, currency, direct contact, address
   visibility and the 360 flag have Admin endpoints only; the owner sees them read-only
   with an explicit note. The owner can change only profile (approval), location
   (immediate) and media (approval).
2. **Merchant orders and reviews are read-only by contract.** No merchant endpoint moves
   an order or replies to a review; the screens state this instead of inventing actions.
3. **Offers carry ids only.** `OfferListItem` has no product name; names resolve from the
   merchant's products (first page) and fall back to the id with a link to the product.
4. **Pending profile-edit texts are not readable** (same gap as Admin): the merchant sees
   that an edit is waiting and the approved profile, not the submitted texts.
5. **Category picker uses the public tree.** Creating/editing a product needs a
   `categoryId`; the only merchant-reachable list is the public active tree
   (`GET /api/product-categories`), counted as one auxiliary covered endpoint.

## Deferred / not in this stage

Bookables and bookings (29 endpoints, deferred by KaRim to the team stage — dashboard
shows them as Deferred with no link), customer/public screens, extra onboarding flows
(registration, password, verification, sessions), and the web SignalR client.
See `06-endpoint-coverage.md`.

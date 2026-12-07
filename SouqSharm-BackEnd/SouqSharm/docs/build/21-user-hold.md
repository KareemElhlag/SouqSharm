# 21 — Requests on hold while an account is suspended

Decision (Karim, 2026-12-07): suspending a user pauses their open purchase and booking requests until they come back.

## Behaviour

| Event | What happens to the requests |
| --- | --- |
| `POST /api/admin/users/{id}/suspend` (customer) | The customer's purchase requests in Requested, Contacted or Paid, and booking requests in Requested, Contacted or Confirmed, go **OnHold** with the same reason, actor and time in their status log. Shipped, Delivered, Completed and Cancelled are left alone. |
| `POST /api/admin/stores/{id}/suspend-with-owner` (also used by the users screen for a merchant with a live store) | The store's open requests go OnHold the same way. |
| `POST /api/admin/users/{id}/restore` | Every request the customer had OnHold goes back to the status before the hold (read from the status log). |
| `POST /api/admin/stores/{id}/restore-with-owner` | The store's requests OnHold go back the same way. |
| `POST /api/admin/users/{id}/close` | Refused with 409 `ID.User.HasOpenRequests` (counts of orders and bookings) while anything is open, OnHold included. |

- The stock stays reserved while a purchase request is OnHold.
- The 48-hour expiry skips OnHold. A request released back to Requested counts its 48 hours from the release (`RequestedSinceUtc`, the last time it entered Requested in the status log).
- OnHold is not a step the team can set; a request OnHold cannot move forward, but the team can still cancel it (and the stock goes back).
- The customer gets in-app notices: `COM.Order.Held` / `COM.Order.Resumed` and `BKB.Booking.Held` / `BKB.Booking.Resumed`.
- The team lists filter with `status=OnHold` (`/api/admin/order-requests`, `/api/admin/bookings`, and the merchant lists).

## Module boundaries and transactions

- Contract `IOpenRequestHolds` in `Identity.Contracts` (count open, hold, release for a customer or a store). Commerce (`OrderHolds`) and Bookables (`BookingHolds`) implement it; Identity and Stores call it without seeing those domains.
- The implementations only call `SaveChanges`. `CommerceDbContext` and `BookablesDbContext` join the ambient transaction (S2), so:
  - customer suspend/restore: the Identity transaction holds the account change and the holds (one commit);
  - suspend-with-owner / restore-with-owner: the Stores transaction holds the store change and the holds; the owner's account (Identity) stays in its own transaction with compensation, as before.
- No schema change: OnHold is stored as text in the existing status columns; the previous status is the `from` of the hold entry in the status log.

## Held for two reasons (follow-up, 2026-12-07)

A request can be on hold because its buyer is suspended **and** its store is suspended. It is held once (a request
already OnHold is never held again, so the hold entry and its `from` stay the first one) and released only when both
are back:

| Event | Released | Stays OnHold |
| --- | --- | --- |
| `users/{id}/restore` | the customer's held requests whose store is not suspended | requests to a store that is suspended now |
| `stores/{id}/restore-with-owner` | the store's held requests whose buyer is not suspended | requests from a customer who is suspended now |

- The check goes through `IHoldBlocker` in `Identity.Contracts`: Identity answers for customers (`CustomerHoldBlocker`,
  account `Suspended`), Stores for stores (`StoreHoldBlocker`, store `Suspended`). `OrderHolds` / `BookingHolds` ask the
  blocker of the *other* party (`HoldTarget.OtherParty()`) in `ReleaseAsync`. Commerce and Bookables still reference
  only `Identity.Contracts`.
- The blockers read through the request's own scoped contexts, so inside restore-with-owner the store already set
  back to Active (not committed yet) counts as not suspended.
- "Suspended" means the status now, whatever suspended it: a store suspended with plain `suspend` (which holds nothing)
  also keeps its buyers' held requests on hold (see "محتاج قرار" in the report).
- Still no schema change.

## suspend-with-owner / restore-with-owner compensation

The owner's account changes in Identity's own transaction; the store and the holds in the Stores transaction. If the
Stores transaction does not commit after the account changed, the account change is undone:

- The undo is idempotent: it reads the account first and reactivates only while it is still `Suspended` (restore:
  re-suspends only while `Active`). A second undo, or an account someone else already changed back, is a no-op.
- A failed undo (error result or exception) is **not thrown**: `IStoresCompensationLog` writes an error log line
  "{operation} ROLLBACK FAILED" with the store, the owner, the cause and the failure, and the caller gets the original
  error (409 / the exception). A successful undo is a warning line.
- Retrying the same command is safe in every state left behind:
  - undo succeeded: store and account as before, holds rolled back with the store transaction → a normal re-run;
  - undo failed: store unchanged, account already suspended → the account step is skipped, the store is suspended and
    its requests held;
  - requests already OnHold (for example, held before the failure outside the transaction) are not held again, so the
    previous status in the log is not lost.
- The holds are not undone separately: they are in the Stores transaction and roll back with it.

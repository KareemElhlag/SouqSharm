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

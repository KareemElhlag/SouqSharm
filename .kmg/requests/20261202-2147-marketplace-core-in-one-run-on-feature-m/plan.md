<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: Marketplace core (Users, Listings, Offers, Reviews, Commerce)

## Goal and scope
One branch, one commit per part, Domain + Application first, EF mapping last in its own commit:
1. Users: Merchant account type + registration, one merchant <-> one store link done by the team after sign-up,
   user suspension with reason and actor (sessions end), suspend-all / restore-all (account + store).
2. Listings: product categories, products (barcode, description, features, color/size variants with stock per variant,
   extras with an extra price, computed total stock), one stock command for manual/file/integration with a
   StockMovement log, editing an approved product returns it to Pending and hides it (stock changes do not: Q3).
3. Offers: one offer per product at a time (Q15) with its own approval, effective price, offers section as a query.
4. Reviews: on stores and products, one per customer per target, editable, removed by the team with a reason (Q10).
   Optional 360 media (MediaKind.Panorama360) on store/product media, no viewer.
5. Commerce: physical cart, checkout -> one order per store grouped by CheckoutId (Q5) + WhatsApp link with the
   numbers; statuses Requested, Contacted, Paid, Shipped, Delivered, Cancelled; stock taken at Requested and returned on
   Cancelled (Q2); price in store currency + estimate in the customer's currency, payment in store currency.
6. EF mapping for the new and changed aggregates (separate commit).

## Non-goals
No controllers/endpoints, no coupons, no 360 viewer, no file upload implementation, no exchange-rate provider,
no outbox/integration events, no migrations generated here (needs the Docker tools run), no removal of the legacy
Identity Store (needs a decision, see report).

## Domain and invariants
Store: 1 owner, owner is a Merchant account, a merchant owns at most one store. User suspension needs a reason and
records actor/time. Product visible only when Approved, not archived, store Active with Products capability.
Variant (color,size) unique; stock never negative; every stock change writes a StockMovement. Offer: percent 1-99,
fixed < price, effective price > 0, rounded to the currency. Review: rating 1-5, one per customer per target.
Order: forward-only statuses, cancel before Shipped, status log, snapshot lines never change.

## Contracts
Cross-module ports in <Module>.Contracts projects (Identity.Contracts, Stores.Contracts, Listings.Contracts):
merchant accounts and suspension, store directory, listing catalog and stock reservations. Exchange rates port in
SharedServices.Contracts.

## Persistence and migration
New schemas stores, listings, reviews, commerce (one DbContext each); identity gets merchants table and suspension
columns. Migrations are generated later with the Docker tools after feature/initial-migrations is merged.

## Security and isolation
Actor ids from the caller on every suspension, approval, removal and order status change. Merchant store always from
the link, never from input. Customers only see their own cart and orders.

## Errors and messages
New catalogs Listings (LST), Reviews (REV), Commerce (COM); Stores and Identity catalogs extended; en/ar/ru.

## Test plan
Unit tests per aggregate rule and per handler with in-memory fakes (written, run later on request).

## Time and dependencies
IClock everywhere; times passed into the domain.

## Documentation plan
`SouqSharm-BackEnd/SouqSharm/docs/build/16-marketplace-core.md` (new), `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
Not wired into endpoints yet; revert = drop the branch.

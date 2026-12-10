# 22 — SouqSharm v1 close-out (local, feature/user-hold)

Request `.kmg/requests/20261210-1759-close-out-souq-sharm-v1-locally-from-fea` (create-feature, MAJOR). Plan approved by
Karim on 2026-12-10 with three choices: customer address read-only for staff; existing store addresses hidden after the
upgrade; integration tables in the `platform` schema. Nothing pushed, merged or deployed.

No design-review PDF was found in the repository or the project: the code is the only source used.

## 1. Addresses

| Address | Who writes it | Who sees it | Rules |
| --- | --- | --- | --- |
| Store (`StoreLocation.Address`) | staff `PUT /api/admin/stores/{id}/location`, owner `PUT /api/merchant/store/location` | staff and owner (`location`, `addressPublished` in the store details); public pages only while published | optional; hidden by default; approval does not publish; a new or removed address hides it again; `PUT /api/admin/stores/{id}/address-visibility` publishes or hides (409 `STR.Location.AddressMissing` without an address). The map pin stays public. |
| Customer (`IndividualAddress`) | no API in v1 (decision A) | staff only: `addresses` in `GET /api/admin/users/{id}` | never required; never in merchant, order, booking or WhatsApp output. A customer write path is a separate contract decision. |

`DirectContact` (phone + address for police/hospital categories) is unchanged: it is a public contact by design.
No address book, shipping calculation or in-app payment; the team WhatsApp handoff is unchanged.

## 2. Stores and orders

- Ownerless store: create (`POST /api/admin/stores`, existing) and edit the profile with `PUT /api/admin/stores/{id}/profile`
  (every offered language; applied as an approved revision; 409 `STR.Profile.StoreHasOwner` once the store has an owner).
- Linking: find the store with `GET /api/admin/stores?number=SS-…` (exact; 400 for a malformed number) or from the list,
  find the merchant with `GET /api/admin/merchants?unlinked=true`, then the existing `POST|PUT /api/admin/stores/{id}/owner`.
  One owner per store and one store per merchant stay enforced (domain + unique index); a conflict answers 409 with the
  existing codes and changes nothing; the store id and history stay.
- After a transfer commits, the previous owner gets `STR.Store.OwnerRemoved` (outbox in the same transaction).
- Order and booking transitions stay staff-only (`orders.manage`); merchant routes are read-only and store-scoped;
  customer booking cancel unchanged. Restoring a merchant account does not reopen its store (D4); explicit store restore
  and the dual-hold rules (D61–D68) are unchanged.

## 3. Staff

- `POST /api/admin/staff/{id}/terminate` `{reason}` and `POST /api/admin/staff/{id}/reactivate` (staff.manage). Terminate
  = account suspension (status Suspended, reason/actor/time kept), every session revoked, permission cache cleared, sign-in
  refused; history and audit stay. Reactivation leaves the old sessions revoked: a fresh sign-in is needed. Your own
  account answers 409 `ID.Staff.CannotTerminateSelf` (the caller holds staff.manage, so one holder always remains).
- First system admin: `StaffSeeder` (idempotent: does nothing once any staff exists; password from the environment,
  at least 12 characters, never logged). Run after the migrations and before admin traffic:
  `SouqSharm.Api --seed` (exit 0, or 1 when the schema is missing), `souq-tools seed`, `scripts/docker-seed-check.ps1`.
  The startup hosted service runs the same code. Email verification unchanged; no phone OTP, push or 2FA.

## 4. Admin reads, paging, integrations, counts

| Route | Permission | Filters |
| --- | --- | --- |
| `GET /api/admin/products` | catalog.manage | state (Pending, Approved, Rejected, Archived), storeId, categoryId, search |
| `GET /api/admin/offers` | catalog.manage | state (Pending, Approved, Rejected, Cancelled), storeId, productId |
| `GET /api/admin/bookables` | catalog.manage | kind, state, storeId, search |
| `GET /api/admin/reviews` | moderation | storeId, target, removed, search (comment) |
| `GET /api/admin/audit` | audit.read (new) | action (prefix), entityType, entityId, actorUserId, from, to |
| `GET /api/admin/dashboard/products-by-store` | catalog.manage | page |
| `GET /api/admin/stores` | stores.manage | adds `number` (exact) |

`/pending` approval queues stay. Shared helpers (`SharedKernel`): `SearchText` (trim, 100 chars, LIKE escaping),
`ListFilters` (unknown filter value → 400 `VAL.Invalid` on the field), `StableOrder` (sort key, then id), `PageRequest`
(default 20, max 100). Applied to these lists and the store list only. Audit rows return id, time, actor, action, entity and
details masked again (secrets `***`, contacts partly hidden); IP, user agent and trace id are not returned.

Integration foundation (no live integration, no route): `IIntegrationInbox` (records each source + message id once,
payload stored only as SHA-256), `IIntegrationOutbox`, `IntegrationOutboxDispatcher` (sends only to targets with a
registered `IOutboundIntegrationSender`; none), the host worker runs only when a sender exists. Tables
`platform.integration_inbox` and `platform.integration_outbox`.

## 5. Migrations

| Context | Migration | Content |
| --- | --- | --- |
| StoresDbContext | `AddStoreAddressPublished` (to generate) | `stores.address_published boolean not null default false` |
| PlatformSettingsDbContext | `InitialCreate` (to generate; the context had none) | `settings`, `integration_inbox` (unique source + message_id), `integration_outbox` |

dotnet-ef is not available to the agent; generate them with
`scripts/docker-migrations-add.ps1 -Name AddStoreAddressPublished` and review the files before committing (protected path).

## 6. Dependencies

2026-12-10 advisories stopped the restore (warnings are errors): GHSA-47j5-f64q-w7xc (Microsoft.Extensions.Identity.Core
11.0.0) and GHSA-jhxf-6qff-p2jg (transitive Microsoft.Bcl.Cryptography 10.0.2). With Karim's approval: Identity.Core and
the ASP.NET Core packages 11.0.1, Microsoft.Bcl.Cryptography pinned at 10.0.16 (central transitive pinning). EF Core stays
11.0.0 (not flagged). The same advisory also covers the .NET 11.0.0 runtime: install the 11.0.1 runtime/SDK on the machines.

## 7. Verification (once, on the final commit; Docker + PowerShell on Karim's machine)

```powershell
cd C:\Users\hp\source\repos\SouqSharm
git switch feature/user-hold
powershell -ExecutionPolicy Bypass -File scripts/docker-migrations-add.ps1 -Name AddStoreAddressPublished   # then review + commit
powershell -ExecutionPolicy Bypass -File scripts/verify-local.ps1          # migrations (fresh install, x2) + full tests + format/vulnerable
powershell -ExecutionPolicy Bypass -File scripts/docker-upgrade-check.ps1  # previous release -> latest, platform tables, column default
powershell -ExecutionPolicy Bypass -File scripts/docker-seed-check.ps1     # seed twice, exactly one staff account
```

`verify-local` runs the whole test suite (`souq-tools test`) on real PostgreSQL (Testcontainers), so no separate full run.

## 8. OpenAPI operations in scope → checks

| Operation | Automated check | Manual check |
| --- | --- | --- |
| `PUT /api/admin/stores/{id}/address-visibility` | `V1CloseoutTests.StoreAddress_IsHiddenUntilPublished_…`; domain `StoreAddressAndOwnerlessProfileTests` | — |
| `GET /api/stores/{id}` (address hidden/shown) | `V1StoreUseCaseTests.PublicStore_ShowsThePin_…` | public page of an Active store before/after publish |
| `PUT /api/admin/stores/{id}/profile` | `V1CloseoutTests.OwnerlessStore_…`; `V1StoreUseCaseTests.StaffProfile_OnAStoreWithAnOwner_Answers409` | — |
| `GET /api/admin/stores?number=` | `V1CloseoutTests.OwnerlessStore_…` | — |
| `POST/PUT /api/admin/stores/{id}/owner` | `StoreOwnerLinkTests`, `V1StoreUseCaseTests.Transfer_…` (both notices, conflict changes nothing) | link a real verified merchant by number |
| `POST /api/admin/staff/{id}/terminate`, `/reactivate` | `V1CloseoutTests.TerminatedStaff_…`, `Terminate_Yourself_…` | — |
| `GET /api/admin/products`, `/offers`, `/bookables` | `V1CloseoutTests.AdminLists_…`, `NewAdminRoutes_RequireTheirPermission` | lists with real data per state |
| `GET /api/admin/reviews` | same | filter by a store with reviews |
| `GET /api/admin/audit` | `Terminate_Yourself_…`, `AuditPages_AreStable_…`; `AuditAndIntegrationTests.SafeDetails_…` | — |
| `GET /api/admin/dashboard/products-by-store` | `AdminLists_…` (200, page bound) | counts against a store with products in each state |
| `GET /api/admin/users/{id}` (addresses) | covered by existing user tests (field added) | a customer with saved addresses (none can be created via API in v1) |
| Checkout, bookings, stock, 48 h expiry, dual holds, rollback | existing Commerce/Bookables/Stores unit tests, `AmbientTransactionTests`, `ConcurrencyTests` | — |
| Seed | `StaffAccessTests.BootstrapAdmin_…` (second run creates nobody), `docker-seed-check.ps1` | — |
| Upgrade | `docker-upgrade-check.ps1` | — |

## 9. Not verified here

Tests, migrations, upgrade and seed have not run: no Docker/PowerShell/dotnet for the agent. Build: Visual Studio
Rebuild All 57/0, 0 warnings, on the final code. A customer address cannot be created through the API in v1, so its staff
view is checked only with an empty list.

<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: S1 — staff accounts and permissions

## Goal and scope
The internal team signs in like everyone else and is authorized per permission on `/api/admin` (plan section d).
Adds account type Staff (`StaffMember : User`, TPT table `identity.staff_members` with a `permissions text[]` column),
a fixed permission list (users.manage, staff.manage, catalog.manage, stores.manage, moderation, stock.manage,
orders.manage, settings.manage), `[RequirePermission]` for any module, a startup bootstrap of the first admin from
configuration (no secret in the repo), and admin endpoints to list/create staff and change their permissions.

## Non-goals
No staff MFA (risk list), no roles/groups (permissions are assigned directly), no staff self-registration, no UI.
Merchant account type and suspension come in S3.

## Domain and invariants
- `StaffMember.Create(email, phone, hash, name, language, permissions, now)`: email confirmed (created by the team);
  unknown permission → `ID.Staff.UnknownPermission`; duplicates removed. Pinned by Identity.Domain unit tests.
- `SetPermissions`: same validation; changes the security stamp? No — permissions are read live (below), sessions stay.
- AccountType gets `Staff = 3`; JWT `account_type` = "staff".

## Contracts
- `GET /api/admin/me` (any staff) → id, name, email, permissions.
- `GET /api/admin/staff` [staff.manage] → list.
- `POST /api/admin/staff` [staff.manage] {email, phone, password, name, permissions[]} → 201 {id}.
- `PUT /api/admin/staff/{id}/permissions` [staff.manage] {permissions[]} → 204; 404 `ID.Staff.NotFound`.
- Policy `account:staff`; `[RequirePermission("x")]` = policy `perm:x` = staff claim + live permission check.

## Persistence and migration
Table `identity.staff_members` (id FK users, name, permissions text[]). No migration file in this slice: C1 generates
the initial migrations from the final model (Karim's run); tests use EnsureCreated.

## Security and isolation
Permission is checked on every request against the database through a 30 s cache that is cleared when the
permissions of that user change (same idea as CachedSessionValidator). A non-staff token is refused by the claim before
any lookup. Bootstrap password only from configuration/secrets; bootstrap runs only when no staff exists.
Password policy same as registration.

## Errors and messages
`ID.Staff.UnknownPermission` (400, {permission}), `ID.Staff.NotFound` (404); catalog en/ar/ru, version bump.

## Test plan
Unit: create/set permissions validation. Integration (API): bootstrap admin signs in and reads /api/admin/me; staff
without permission → 403 on /api/admin/staff; individual → 403 on /api/admin/me; granting the permission → 200 on
next call; unknown permission → 400; anonymous → 401. Architecture: every controller under api/admin requires the
staff policy or a permission.

## Time and dependencies
Times from IClock. Cache: IMemoryCache.

## Documentation plan
`SouqSharm-BackEnd/SouqSharm/docs/build/14-staff-access.md` (new), `SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md` (Identity:Staff:Bootstrap),
`SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
Without bootstrap configuration nothing changes for existing users. Revert = remove the commit (no data yet).

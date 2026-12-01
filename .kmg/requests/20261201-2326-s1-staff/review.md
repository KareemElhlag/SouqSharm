<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Review: S1 — staff accounts and permissions

## Plan conformance
As planned: StaffMember (TPT, permissions text[]), StaffPermissions list, [RequirePermission] + per-permission policies with
a live, cached check, AuthPolicies.Staff, /api/admin/me and /api/admin/staff (list, create, set permissions), bootstrap of
the first admin, two catalog errors, architecture rule for api/admin. Table name list in IdentityPersistenceTests updated
(new table). No migration file (C1 generates from the final model).

## Architecture and layering
Permission constants in SharedKernel (every module needs them); the attribute in Api.Shared (any module's controllers);
the live check in Identity (owner of staff data) behind IStaffPermissionReader. Domain has no infrastructure. Handlers in
Application, controllers thin.

## Correctness and invariants
Unknown permission refused and list unchanged (unit). Duplicates dropped, sorted. Bootstrap only when no staff exists
(integration: second run creates nobody). Permission change visible on the same token (cache cleared on change; other
instances within 30 s — accepted, same as sessions). Suspended staff: reader returns no permissions (Status filter).

## Security and isolation
Non-staff tokens fail on the claim before any lookup (customer 403, anonymous 401 tested). Staff with permission X cannot
call Y (403 tested). Password policy applied to staff creation; password never logged (ToString override). Bootstrap
password only from configuration; startup fails on invalid bootstrap values; skipped (logged) when schema not ready.
Remaining: no MFA for staff (recorded in docs as remaining).

## Contracts and errors
ID.Staff.UnknownPermission 400 (field permissions), ID.Staff.NotFound 404, catalog 1.4.0 en/ar/ru. Taken email/phone →
existing 409 codes via the unique index.

## Time, performance and reliability
One indexed lookup per staff per 30 s. No new time calls.

## Tests
+9: StaffMemberTests (4), StaffAccessTests (4), ControllerSecurityTests.EveryAdminAction_RequiresStaff; existing H1 rule
now recognises [RequirePermission]. VS: Rebuild 21/21 0 warnings, 401/401 passed.

## Findings and decisions
- Defect (fixed): first test run failed Schema_HasOneTablePerType (staff_members missing from the expected list).
- kmg no-blocking-async flagged `SharedKernel.Results.Result<T>` in a test (false positive on ".Result"); rewritten with a using. Re-run 401/401.
- Decision: permissions as a text[] column on staff_members instead of a separate table (one aggregate, no join).
- Decision: AccountType Merchant comes in S3 (store reshape), not here.

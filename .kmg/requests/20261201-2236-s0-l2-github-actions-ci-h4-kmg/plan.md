<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Plan: S0 — CI (L2) and identity table cleanup (H4)

## Goal and scope
Close the two review items that must land before any new feature (approved plan, slice S0):
L2 — a GitHub Actions workflow that restores, builds (warnings as errors, same as local), runs every test project
(Testcontainers PostgreSQL on the hosted runner's Docker), checks `dotnet format --verify-no-changes`, lists vulnerable
packages and fails on any, and checks that no EF model has pending changes once migrations exist.
H4 — a daily background job in Identity that deletes expired one-time codes, expired/revoked sessions (their refresh
tokens go with them by cascade) and expired refresh tokens of live sessions, all older than a retention window, and
releases abandoned registrations (never verified, never logged in, older than `UnverifiedAccountTtlDays`).

## Non-goals
C1 (generating the initial migrations) — waits for Karim's run of `scripts/verify-local.ps1`; the CI step for pending
model changes is written now and starts working when migrations are merged. Audit rows are NOT deleted (audit is
evidence; retention policy later). No new tables, no schema change.

## Domain and invariants
- Codes: delete when `ExpiresAtUtc < now - RetentionDays`. Rate limits only look at the last hour, so nothing they need is deleted.
- Sessions: delete when `ExpiresAtUtc < cutoff` or `RevokedAtUtc < cutoff`; refresh tokens cascade (FK on delete cascade).
- Refresh tokens of live sessions: delete when `ExpiresAtUtc < cutoff`. An expired token can never be redeemed, so
  reuse detection (used token coming back) loses nothing.
- Abandoned registrations: same rule as `User.IsAbandonedRegistration` (not verified, never logged in, created before
  now - ttl); removed through the DbContext so the existing soft delete + audit apply (same as AccountRegistrar). At most
  `BatchSize` per run.
Each rule has a test with rows just before and just after the cutoff.

## Contracts
None public. `IdentityCleanup : BackgroundService` (internal), `RunOnceAsync(now, ct)` returns counts.
Settings section `Identity:Cleanup`: `RetentionDays` (30), `AbandonedBatchSize` (500), `Enabled` (true).

## Persistence and migration
None: deletes only, existing indexes (`one_time_codes` by created, `user_sessions (user_id, revoked, expires)`,
`refresh_tokens (session_id)`). ExecuteDelete for codes/sessions/tokens.

## Security and isolation
No endpoint. Runs as the system (no current user). Logs counts only, never emails/phones.

## Errors and messages
None added. A failed run is logged (Error) and retried the next day, like NotificationCleanup.

## Test plan
Identity.Infrastructure.Tests (real PostgreSQL): `IdentityCleanupTests` — old expired code deleted, fresh one kept;
revoked/expired old session deleted with its refresh tokens; live session kept; old expired token of a live session
deleted, valid one kept; abandoned registration soft-deleted and its email free again, verified or recent account kept;
second run deletes nothing. CI itself is verified by the first push (run link in the report).

## Time and dependencies
`now` comes from `IClock` in the background loop; tests pass a fixed time. Interval 24 h, first run after 2 minutes.

## Documentation plan
`SouqSharm-BackEnd/SouqSharm/docs/build/13-maintenance-jobs.md` (new), `SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md` (Identity:Cleanup), review status in
`SouqSharm-BackEnd/SouqSharm/docs/reviews/2026-11-30-full-review.md` (L2, H4), build log entry in `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
`Identity:Cleanup:Enabled=false` stops the job without a deploy. Reverting the commit removes it; nothing to undo in data
beyond rows that were already past retention.

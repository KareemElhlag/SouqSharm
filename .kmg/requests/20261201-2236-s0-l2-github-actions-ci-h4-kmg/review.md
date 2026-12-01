<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
# Review: S0 — CI (L2) and identity table cleanup (H4)

## Plan conformance
Matches the plan: IdentityCleanup (codes, sessions + cascade tokens, expired tokens of live sessions, abandoned
registrations), Identity:Cleanup settings (Enabled/RetentionDays/AbandonedBatchSize), CI workflow with build, tests,
format, vulnerable check, pending model changes. One file outside the declared scope (IdentityInfrastructureExtensions.cs,
the registration point) recorded as a scope expansion. No schema change, no audit deletion.

## Architecture and layering
Job lives in Identity.Infrastructure (owns AccountsDbContext), registered through a public extension
`AddIdentityCleanup` called by IdentityModule (same split as AddIdentityTokens). Same shape as NotificationCleanup
(scoped DbContext per run, LoggerMessage, daily loop). No module reads another module's tables.

## Correctness and invariants
- Each rule tested with rows on both sides of the cutoff (IdentityCleanupTests.RunOnce_DeletesOnlyRowsPastRetention...).
- Revoked session's refresh token removed by FK cascade (asserted).
- Expired tokens only: a used-but-valid token is never deleted, so reuse detection keeps working.
- Abandoned rule mirrors User.IsAbandonedRegistration; soft delete + audit through the change tracker; second run removes
  nothing (RunOnce_Twice_SecondRunRemovesNothing).
- Race: a user verifying their email while the job loads them → the soft delete hits the row version (xmin) and throws a
  concurrency conflict; the job logs an error and retries tomorrow; the account is NOT deleted. Accepted (rare, safe side).
- Several API instances: deletes are idempotent; the abandoned step can conflict the same way (safe). Accepted for v1.

## Security and isolation
No endpoint. Logs counts only, no emails or phones. No secrets added; appsettings holds only non-secret numbers. CI has
`permissions: contents: read` and no secrets.

## Contracts and errors
No public contract or error code changed.

## Time, performance and reliability
`now` from IClock in the loop; tests pass a fixed time. Deletes are set-based (ExecuteDelete) on indexed columns of
small tables; abandoned release bounded by AbandonedBatchSize. Cancellation flows through every call; failures logged
and retried next day; Enabled=false switch.

## Tests
+2 tests (IdentityCleanupTests, real PostgreSQL). Full run in Visual Studio: 392/392 passed, 0 skipped; Rebuild 21/21,
0 warnings. Not verified here: dotnet format and vulnerable-package check (no CLI), and the workflow itself (first push).

## Findings and decisions
- Defect (fixed): `dotnet ef ... -c Release` — `-c` is --context in dotnet ef; changed to `--configuration Release`
  (request reopened to R5, re-verified).
- Finding (first CI run 46764717419): restore, build and tests passed on ubuntu; `dotnet format --verify-no-changes`
  failed (exit 2 = files need formatting). Logs need a sign-in, so ci.yml now writes each file as an annotation and
  runs the vulnerable and pending-model steps even when format fails. Format fix follows from the annotations.
- Defect (fixed, pre-existing): CI run 2 (46765842117) listed whitespace problems in 7 older files (6 integration tests:
  one anonymous-object member per line; OutboxDispatcher: case blocks one indent deeper). Fixed exactly those lines;
  Rebuild 21/21, 392/392 again. Vulnerable-packages step passed in run 2 (no annotation).
- Gap (deferred to C1 run): format + vulnerable scan run by scripts/verify-local.ps1 and by CI on first push.
- Decision: audit_entries keep forever until a retention policy is decided (not in H4 scope).
- Decision: soft-deleted abandoned users stay as rows (unique email/phone index filters is_deleted, so they free the
  address immediately).

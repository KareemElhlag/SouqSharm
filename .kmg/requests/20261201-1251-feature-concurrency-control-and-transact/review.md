<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- FEATURE REVIEW. Review the diff against the approved plan. Fill every section; write "none found" only after checking. -->
# Review: Feature: concurrency control and transactions as a shared platform capability, then apply it to the existing code (row versioning via xmin convention, single exception->Result mapping, ExecuteInTransactionAsync isolation+retry, FOR UPDATE helper, atomic update helper, advisory lock helper, guide; fix C2, M3, M4; review read-then-write handlers; architecture test; parallel Testcontainers tests >=20 concurrent; migrations; docs). Plan first, wait for approval.

## Plan conformance
Implemented as approved, with these recorded deviations (each keeps the approved intent):
- **Row lock API:** the plan said `ForUpdate()` query extension + command interceptor. Built instead as `IUnitOfWork.LockForUpdateAsync(entity, timeout)`: `SELECT 1 … FOR UPDATE` on the root table, then `Entry.ReloadAsync`. Reason: Karim's condition "re-read the user after taking the lock" — a query would return the tracked instance unchanged (identity resolution), so the reload must be part of the helper. The SQL is built once per entity type from the EF model (quoted identifiers, key always a parameter).
- **Advisory lock API:** the plan said a separate `IAdvisoryLock`. Built as `IUnitOfWork.AcquireAdvisoryLockAsync(key, timeout)` so the lock always runs on the same connection and transaction as the module's writes (a separate service could use another connection and lock nothing useful).
- **Atomic update:** `ModuleDbContext.AtomicUpdateAsync` (infrastructure only): its setter type is EF's, so it cannot be in the framework-free contract. Repositories expose intent methods over it.
- **Catalog:** `GEN.Busy` needed a 503 type; added `ErrorType.Unavailable` (the catalog test maps each type to one status).
- **Retries:** transient errors, 40001 and 40P01 are retried by the EF execution strategy (bounded by `Persistence:MaxRetries`, max delay 1 s); row-version conflicts by the transaction loop (`TransactionOptions.MaxRetries`). Lock timeouts and unique violations are never retried.
- **OTP guess test:** the plan said "failed attempts recorded = 20". The domain kills a code at `MaxAttempts` (5), so the exact invariant is: exactly 5 counted, all 20 answered 400, and the right code is refused afterwards. Before the fix, parallel guesses lost counts.
- Added (not in the plan, found while implementing): `ConfirmEmailHandler` had the M3 two-save bug (fixed the same way); `RefreshTokensHandler.EndAsync` and `MarkAll`-style paths reviewed (table in plan.md).

## Architecture and layering
- Contracts in `SouqSharm.SharedKernel` (no EF/Npgsql): `AggregateRoot.Version`, `TransactionOptions`, `IUnitOfWork` additions, `LockTimeoutException`, `IUniqueConstraintErrors`, error codes. Implementation in `SharedKernel.Infrastructure/Persistence` (`ModuleDbContext`, `ModelBuilderExtensions.ApplyRowVersions`, `PersistenceSettings`, `UniqueConstraintErrors`). Api.Shared only maps the provider-free exceptions.
- Modules contain no EF exception handling: the four module `catch` blocks (FailedLogins, OtpService, RefreshTokensHandler, AccountRegistrar) are gone; Identity registers its unique-constraint errors in `AddIdentityInfrastructure`.
- Architecture tests: `RowVersionTests` (every aggregate in every module model has Version → xmin; no aggregate class unmapped). Existing dependency rules unchanged and green.

## Correctness and invariants
- Lost update: `LostUpdate_IsPrevented_WithoutRetry`, `Retry_AppliesEveryUpdate`, `Retry_IsBounded` (20 parallel each).
- Serializable read-then-insert keeps "one per slot": `Serializable_ReadThenInsert_KeepsTheRule`.
- Post-commit side effects run exactly once per commit: `PostCommitActions_RunOncePerCommit_EvenAfterRetries`.
- Locks: waits then applies all (`RowLock_Waits_ThenEveryoneApplies`), times out as GEN.Busy (`RowLock_TimesOut_AsBusy`, `AdvisoryLock_TimesOut_AsBusy`), same key serializes / different keys overlap, guard outside a transaction.
- C2: `ParallelFailures_UnderTheRowLock_LockTheAccountExactlyOnce` (infra) and `ParallelWrongPasswords_LockTheAccountExactlyOnce`, `CorrectPassword_RacingALockout_NeverUndoesIt` (API, exactly one `identity.login.locked_out` row). PBKDF2 runs before the lock; the user is re-read under it.
- M3: `ParallelResets_WithOneCode_OneWins`, `ResetThatFails_AfterTheCodeCheck_DoesNotBurnTheCode` (a database trigger forces the password update to fail after the code was accepted; code still usable, then the reset succeeds).
- M4: `ParallelCodeRequests_IssueOneCode`. OTP guesses: `ParallelWrongGuesses_AreAllCounted_AndKillTheCode`.
- TPT: `ParallelEdits_OfAChildTableColumnOnly_StillConflict` (works because auditable columns touch the users row; documented).
- Idempotent ends/marks: `ParallelEnds_OfOneSession_AllSucceed_AuditedOnce`, `ParallelMarkRead_OfOneNotification_AllSucceed`.
- Retried operations re-read what they change (reload on attempt > 1 in login, change, reset, confirm, refresh end) because the change tracker is cleared between attempts.

## Security and isolation
- Lockout and OTP budgets cannot be bypassed by parallel requests (tests above).
- **Known risk (ADR-0011):** many wrong passwords for a victim's account can make the victim's login wait or get GEN.Busy (503) for a moment; accepted because the rate limiter caps the attacker. Lock timeouts are 2 s.
- Lock SQL: identifiers from the EF model, quoted; values always parameters (EF1002/EF1003 analyzers enforced by the build). Lock timeout set with `set_config(..., true)` (transaction-local, parameterized).
- Advisory keys contain the destination (email) as a query parameter only; never logged (EF sensitive data logging is off).

## Contracts and errors
- New: `GEN.Duplicate` (409), `GEN.Busy` (503, type Unavailable, `Retry-After: 1`), catalog 1.3.0 → 1.4.0, en/ar/ru. Existing codes unchanged; registration still answers `ID.User.EmailTaken/PhoneTaken` through the shared mapping. No endpoint or DTO change.

## Time, performance and reliability
- IClock only for business time; backoff uses `Task.Delay` (waiting, not reading time). Retries bounded (default 3) with jitter.
- Locks are held only for short transactions; slow work (hashing, notifications, audit rows) runs before the lock or after the commit.
- The rollback after a failed commit no longer throws over the real error (found by the serializable test, fixed in `TryRollbackAsync`).
- OutboxDispatcher uses `RetryOnConflict = false` (sending is a side effect); delivery stays at-least-once as documented in ADR-0010.

## Tests
- Run: Visual Studio Rebuild 21/21 (0 warnings), Test Explorer 390 passed, 0 failed, 0 skipped, Docker up. New: ConcurrencyTests (12), ConcurrencyApiTests (8), UserConcurrencyTests (3, rewritten to parallel), RowVersionTests (2).
- Not covered: deadlock (40P01) retry specifically (same path as 40001); transient connection errors (EF strategy, unchanged).

## Findings and decisions
1. Defect, fixed: rollback after a failed commit masked the original error (`TryRollbackAsync`).
2. Defect, fixed: EF raw-SQL analyzers rejected built SQL; lock SQL now cached per entity type with quoted identifiers, timeout parameterized.
3. Defect found in existing code, fixed: parallel OTP guesses were not all counted (OtpService catch returned Invalid without counting).
4. Defect found in existing code, fixed: ConfirmEmail had the same two-save problem as M3.
5. Test defect, fixed: hidden identifiers collide across test accounts; audits are counted by account id.
6. Decision (Karim): 503 for lock timeouts; risk recorded in ADR-0011.
7. Decision (Karim): C1 migrations only after this merge; design-time factories added for NotificationCenter and Audit.

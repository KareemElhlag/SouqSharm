<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- CREATE-FEATURE PLAN. Fill every section with real content (no placeholders). R4 refuses an incomplete plan. -->
# Plan: Feature: concurrency control and transactions as a shared platform capability, then apply it to the existing code (row versioning via xmin convention, single exception->Result mapping, ExecuteInTransactionAsync isolation+retry, FOR UPDATE helper, atomic update helper, advisory lock helper, guide; fix C2, M3, M4; review read-then-write handlers; architecture test; parallel Testcontainers tests >=20 concurrent; migrations; docs). Plan first, wait for approval.

## Goal and scope
One consistent, shared way to handle concurrent writes in every module (PostgreSQL 18, EF Core 11). Contracts live framework-free in `SouqSharm.SharedKernel` (Abstractions/Domain/Results), the EF/Npgsql implementation lives in `SouqSharm.SharedKernel.Infrastructure/Persistence`. Modules get the default (optimistic row versioning) automatically and opt in to the other tools. Then fix C2, M3, M4 and every read-then-write path found in the review below. Branch `feature/concurrency-platform` (Gitflow, from develop).

### Shared pieces to build
| # | Piece | Contract (SharedKernel) | Implementation (SharedKernel.Infrastructure) |
|---|---|---|---|
| 1 | Row version | `AggregateRoot<TId>.Version` (`uint`, private set, no EF attribute) | Model convention in `ModuleDbContext`: every root entity type deriving `AggregateRoot<>` gets `Version` → column `xmin`, type `xid`, `IsRowVersion()`. Child types in TPT/TPH hierarchies inherit it from the root table. Replaces the hand-written `RowVersion` shadow property in `UserConfiguration.cs`. |
| 2 | One exception → Result mapping | `ConcurrencyConflictException`, `UniqueConstraintException`, new `LockTimeoutException` (all already provider-free) + `IUniqueConstraintErrors` (constraint name → `Error`, registered by each module) | `ModuleDbContext.SaveChangesAsync` translates EF/Npgsql exceptions (already does for 2 of them; adds 55P03 lock_not_available → `LockTimeoutException`). `ExecuteInTransactionAsync` turns them into a failed `Result` when `TResult` is `Result`/`Result<T>`; anything that still escapes is mapped once by `GlobalExceptionHandler` (409/409/503). No module catches these exceptions any more. |
| 3 | Transactions | `ExecuteInTransactionAsync(operation, TransactionOptions? options, ct)` with `TransactionOptions { Isolation = ReadCommitted, MaxRetries = 3, RetryOnConflict = true, ConflictError = null }`. Old `(operation, isolation, ct)` overload kept, forwards. | Retries (bounded, jittered backoff 20–200 ms, same loop) on: `ConcurrencyConflictException`, serialization failure 40001, deadlock 40P01, and Npgsql transient errors. Never retries lock timeouts or unique violations. Each attempt clears the change tracker and the post-commit queue, so the operation must re-read what it changes (documented, and every handler below does). Post-commit actions run once, after the final commit only, never retried. Retry count comes from `Persistence:MaxRetries` (default 3) when not set per call. |
| 4 | Row lock (pessimistic) | `IRepository` gets nothing generic; repositories expose `GetForUpdateAsync(id, ct)` where needed | `QueryableExtensions.ForUpdate(this IQueryable<T>, TimeSpan? lockTimeout = 2 s)`: tags the query; a `DbCommandInterceptor` appends `FOR UPDATE` and runs `SET LOCAL lock_timeout`. Throws `InvalidOperationException` when no transaction is open (a lock outside a transaction is released at once). |
| 5 | Atomic update | `IUnitOfWork` unchanged; repositories expose intent methods (e.g. `IncrementAsync`) | `ModuleDbContext.AtomicUpdateAsync<T>(where, setters, ct)` over `ExecuteUpdateAsync` (`column = column + 1`), returns affected rows. Documented limits: bypasses change tracker, interceptors (audit, ModifiedAt), domain events; bumps `xmin` so tracked copies conflict. |
| 6 | Advisory lock | `IAdvisoryLock.AcquireAsync(string key, TimeSpan? timeout, ct)` in SharedKernel.Abstractions | `pg_advisory_xact_lock(hashtextextended(key, 0))` after `SET LOCAL lock_timeout`; transaction-scoped (released on commit/rollback), must run inside `ExecuteInTransactionAsync`. Keys namespaced `<module>:<purpose>:<value>`. |
| 7 | Guide | — | `docs/build/12-concurrency-and-transactions.md`: decision table (which tool when) + one example each. |

## Non-goals
- No distributed locks across databases or Redis; no saga/2PC between modules (cross-module consistency stays outbox + events).
- No change to the session cache scale-out (H5) or to the outbox `FOR UPDATE SKIP LOCKED` claim query (it is the queue pattern and stays as is; the guide documents it).
- No new endpoints and no API shape changes (only new error codes on existing endpoints).
- `RefreshToken` and other child entities keep their own targeted tokens; versioning is per aggregate root.

## Domain and invariants
Aggregates that get `Version` automatically (all `AggregateRoot<>` types found): `User` (TPT root `identity.users`, children `individuals`, `stores`), `UserSession`, `OneTimeCode` (Identity); `Notification`, `OutboxMessage` (NotificationCenter). `OneTimeCodeConfiguration.cs:25-26` (FailedAttempts/ConsumedAtUtc tokens) is replaced by Version; `SessionConfiguration.cs:46` (RefreshToken.UsedAtUtc, child entity) stays.

### Read-then-write review (every write path in src, checked by reading the code)
| # | Path (file) | What it reads then writes | Race today | Tool chosen |
|---|---|---|---|---|
| 1 | `LoginHandler` wrong password → `Auth/Common/FailedLogins.cs` (**C2**) | user counters → `RecordFailedLogin` | Reload-and-retry loop up to 5; under 20 parallel guesses saves that lose 5 times are not counted (409) and the module catches the exception itself | **Row lock** (approved by Karim): the PBKDF2 check runs first, **never while holding the lock**; then a short transaction takes `FOR UPDATE` on the user row and **re-reads the user after the lock is granted** (`LockAsync(entity)` = lock statement + `Entry.ReloadAsync`, because a tracked entity is not refreshed by a normal query); if the fresh row is already locked out, stop; else `RecordFailedLogin` → save. Why not atomic update: the lockout rule (5 failures → 15 min, `UserLockedOut` event, audit row) lives in `User.RecordFailedLogin`; an SQL `+1` would duplicate it and skip the event and audit interceptor. Why not optimistic: retries are unbounded under attack and lose counts when exhausted. The lock only serializes failures of one account, which is exactly the intent. `FailedLogins.cs` loop is removed. |
| 2 | `LoginHandler` success path | user (lockout state) → `RecordSuccessfulLogin` resets counters + `SessionIssuer` | A request that read the user before a parallel lockout can reset the lockout (bypass) | **Version** on User + `ExecuteInTransactionAsync` with retry: the reset save conflicts, the retry re-reads the user, sees the lockout, refuses |
| 3 | `SessionIssuer.StartAsync` (`MaxActiveSessions`) | counts active sessions → inserts one, revokes oldest | Parallel logins can exceed the limit | Covered by #2: the success path always updates the user row, so parallel logins of one account conflict and the retry recounts |
| 4 | `ChangePasswordHandler` (`Passwords/PasswordHandlers.cs:104`) | user → new hash + revoke other sessions | Wrong password uses #1; success races with another change | Wrong path: same as #1. Success: Version + transaction with retry |
| 5 | `ResetPasswordHandler` (`PasswordHandlers.cs:41`, **M3**) | code verify saves (code consumed), then a second save resets the password | If the second save fails the code is burned and the password unchanged | **One transaction**: verify + reset + session revoke in `ExecuteInTransactionAsync` (single commit). Wrong guesses must still count after a rollback → `OtpService.VerifyAsync` records a wrong guess with its own save before the transaction (see #7); a success only marks the code consumed in the shared change set. Parallel resets with one code: Version on `OneTimeCode` → one winner, others `OTP.Invalid` (`ConflictError`). |
| 6 | `ConfirmEmailHandler` (`Verification/VerificationCommands.cs:43`) | same two-save pattern as M3 | Same as M3 | Same fix as #5 |
| 7 | `OtpService.VerifyAsync` (`Verification/OtpService.cs`) | daily failed-guess budget + latest code → count a guess | **New finding:** a conflicting parallel guess returns Invalid without being counted (`OtpService.cs:107`), so 20 parallel guesses spend 1 attempt of the budget | **Advisory lock** `identity:otp-verify:{userId}:{purpose}` in a transaction: serializes guesses per account, so the per-code limit and the daily budget are exact. Module `catch` removed. |
| 8 | `OtpService.SendAsync` (**M4**) | cooldown, hourly and daily counts → insert code, invalidate older | Parallel sends pass all checks | **Advisory lock** `identity:otp-send:{purpose}:{destination}` in a transaction; the email/SMS is queued as a post-commit action (not retried, never sent on rollback) |
| 9 | `RefreshTokensHandler` | token + session → rotate | Handled with a module `catch` → `RefreshTokenAlreadyUsed` | Transaction with `RetryOnConflict = false`, `ConflictError = SessionErrors.RefreshTokenAlreadyUsed` (same answer, no module catch). Reuse/grace logic unchanged. |
| 10 | `EndSessionHandler`, `EndAllSessionsHandler` (`Auth/Logout/LogoutCommands.cs`) | session(s) → revoke | Parallel revoke of the same session → 409 | Version on `UserSession` + transaction with retry; revoke is idempotent so the retry succeeds |
| 11 | `AccountRegistrar.CreateAsync` (`Registration/Common/AccountRegistrar.cs`) | email/phone free → insert (+ release abandoned) | Already in a transaction; unique indexes decide; module `catch` of `UniqueConstraintException` | Keep unique indexes as the source of truth; move the constraint→error mapping to `IUniqueConstraintErrors` registered by `IdentityModule`; remove the module `catch` |
| 12 | Store number (`store_number_seq`) | — | none | No change: a database sequence is already atomic |
| 13 | `MarkNotificationReadHandler` (`Inbox/Inbox.cs:52`) | notification → `MarkRead` | Parallel marks → 409 | Version + transaction with retry (idempotent) |
| 14 | `MarkAllNotificationsReadHandler` | bulk | none | No change: `ExecuteUpdateAsync` is one atomic statement |
| 15 | `OutboxDispatcher` (`Sending/OutboxDispatcher.cs:72`) | claim batch | none (FOR UPDATE SKIP LOCKED) | No change; documented as the queue pattern |
| 16 | `NotificationCleanup` | bulk delete | none | No change (`ExecuteDeleteAsync`) |
| 17 | `NotificationService`, `OutboxMessageQueue`, `SendEmailVerificationHandler` | insert only / delegates to #8 | none | No change (#8 covers the send) |
| 18 | `GetMeHandler`, `ListMySessionsHandler`, `ListMyNotificationsHandler`, `CountMyUnreadNotificationsHandler` | read only | — | — |

Atomic update helper: built and tested generically; no current path needs it after the choices above (the only counters are guarded by a row lock or an advisory lock for the reasons given). The guide names it for future counters (stock, views).

Invariants and the test that pins each are in the test plan.

## Contracts
- SharedKernel: `AggregateRoot<TId>.Version`; `TransactionOptions` (record); `IUnitOfWork.ExecuteInTransactionAsync(Func<CancellationToken, Task<TResult>>, TransactionOptions?, CancellationToken)` (old overload kept); `IAdvisoryLock`; `IUniqueConstraintErrors`; `LockTimeoutException`; error codes `General.Duplicate`, `General.Busy`.
- SharedKernel.Infrastructure: version convention, `ForUpdate()` + `ForUpdateInterceptor`, `AtomicUpdateAsync`, `PostgresAdvisoryLock`, retry loop, `Persistence:MaxRetries` option; `AuditTrailInterceptor` ignores `Version` instead of `RowVersion`.
- Api.Shared: `GlobalExceptionHandler` maps `UniqueConstraintException` → `GEN.Duplicate` (409) and `LockTimeoutException` → `GEN.Busy` (503 + `Retry-After: 1`).
- No endpoint, route or DTO changes. Behavior changes visible to clients: parallel duplicate operations get 409/503 with catalog codes instead of 500; OTP verify/send under parallel load is exact.

## Persistence and migration
- **Version column: no schema change.** `xmin` is a PostgreSQL system column present on every table; EF/Npgsql maps it without creating a column (the current `UserConfiguration` mapping already works with `EnsureCreated` in tests). The migration snapshot only records the property.
- **New tables: none.** Advisory locks and row locks need no table.
- Initial migrations do not exist yet (C1). This feature adds design-time factories for `NotificationCenterDbContext` and `AuditDbContext` (like `AccountsDbContextFactory.cs`) so the three `dotnet ef migrations add` commands work; they must run on Karim's machine (the agent VM has no dotnet). The plan does not hand-write migrations.
- Rollback: code-only revert; nothing to undo in the database.

## Security and isolation
- C2: lockout cannot be bypassed by parallel guesses (#1, #2). OTP guess budget cannot be bypassed by parallel guesses (#7, new finding). OTP send limits cannot be bypassed (#8).
- Advisory lock keys contain only ids/purpose/normalized destination and are hashed by PostgreSQL; never logged in clear (destination is masked by `SensitiveData`).
- Lock timeouts are short (row 2 s, advisory 2 s) so an attacker holding a lock cannot block other accounts; locks are per account/destination only.
- **Known risk (recorded in ADR-0011, accepted by Karim):** an attacker sending many wrong passwords for a victim's account can make the victim's own login wait and occasionally get `GEN.Busy` (503) for a moment. Accepted for now because the per-IP/user rate limit caps the attacker's rate; revisit if abuse is seen.
- Retries are bounded (default 3) and jittered: no retry storm under attack.
- No secrets or personal data in new error messages.

## Errors and messages
- New in `src/SharedKernel/SouqSharm.SharedKernel/Errors/SharedKernel.errors.json` (version 1.3.0 → 1.4.0) and `SharedKernelErrorCodes.cs`:
  - `GEN.Duplicate` 409 — en "This item already exists.", ar "هذا العنصر موجود بالفعل.", ru "Такая запись уже существует."
  - `GEN.Busy` 503 — en "This item is busy right now. Please try again in a moment.", ar "العنصر مشغول حالياً. حاول مرة أخرى بعد لحظات.", ru "Объект сейчас занят. Повторите попытку через несколько секунд."
- Existing `GEN.Conflict` 409 stays the result of exhausted retries.
- Module-specific mappings: Identity registers `ux_users_email` → `ID.User.EmailTaken` (field email), `ux_users_phone` → `ID.User.PhoneTaken` (field phone), using the existing `IdentityConstraints` names.
- Retry: conflicts/40001/40P01/transient up to MaxRetries; lock timeout and unique violation never retried.

## Test plan
All concurrency tests run against PostgreSQL 18 in Testcontainers, start **≥ 20 operations at once** behind a shared start gate (`TaskCompletionSource`) so they really overlap, each on its own DI scope/DbContext. Sequential tests are not counted.

| Test (project) | Parallel | Proves |
|---|---|---|
| `LostUpdate_IsPrevented_WithoutRetry` (SharedKernel.Infrastructure.Tests, test aggregate `Counter`) | 20 | `RetryOnConflict=false`: exactly 1 success, 19 `GEN.Conflict`, final value = 1 (no lost update, no silent overwrite) |
| `Retry_AppliesEveryUpdate` | 20 | `MaxRetries=30`: all 20 succeed, final value = 20, retries observed > 0 |
| `Retry_IsBounded` | 20 | `MaxRetries=1`: successes + `GEN.Conflict` = 20, final value = successes |
| `Serializable_ReadThenWrite_Retries40001` | 20 | serializable sum-and-insert: no invariant break, failures only `GEN.Conflict` |
| `PostCommitActions_RunOnce_AfterRetries` | 20 | each successful operation's action runs exactly once; none on failure |
| `RowLock_Waits_ThenEveryoneApplies` | 20 | one holder keeps `FOR UPDATE` 300 ms; 20 waiters with 5 s timeout all succeed in order, final = 20 |
| `RowLock_TimesOut_AsBusy` | 20 | holder keeps the lock 3 s; 20 waiters with 200 ms timeout all get `GEN.Busy` in < 1.5 s |
| `RowLock_OutsideTransaction_Throws` | — | guard (single, not counted) |
| `AtomicIncrement_Counts20` | 20 | `AtomicUpdateAsync` 20× → 20 |
| `AdvisoryLock_Serializes_And_TimesOut` | 20 | same key: critical sections never overlap (max concurrency 1); different keys overlap; timeout → `GEN.Busy` |
| `Version_ConvertsToXmin_ForEveryAggregate` (ArchitectureTests) | — | every `AggregateRoot<>` entity in every module DbContext model (Accounts, NotificationCenter, Audit) has `Version` as row version mapped to `xmin`; reflection check that no aggregate is left out of a model |
| `TptChildOnlyChange_StillConflicts` (Identity.Infrastructure.Tests) | 20 | parallel edits of an `Individual`-only column conflict through the `users` row |
| `ParallelWrongPasswords_LockExactlyOnce` (Api.IntegrationTests) | 20 | 20 wrong logins at once → no 409/500, account locked, exactly one `identity.login.locked_out` audit row, then the right password is refused (`ID.User.LockedOut`) |
| `CorrectPassword_RacingALockout_IsRefused` | 20 | 4 prior failures, then 19 wrong + 1 right at once → the right one never ends with a session if the lockout committed first (asserted from audit order) and never resets the lockout |
| `ParallelOtpSends_IssueOneCode` (M4) | 20 | 20 sends to one destination → exactly 1 code row, 19 `OTP.TooSoon` |
| `ParallelWrongGuesses_AreAllCounted` | 20 | 20 wrong codes at once → failed attempts recorded = 20 (budget exact), code dead after `MaxAttempts` |
| `ParallelResets_WithOneCode_OneWins` (M3) | 20 | exactly 1 success, code consumed once, password = the winner's, other sessions revoked once |
| `ResetFailure_DoesNotBurnTheCode` (M3) | — | second step fails (forced) → code still usable, password unchanged |
| `ParallelSessionRevoke_IsIdempotent` | 20 | 20 DELETE of one session → all 204, no 409 |
| `ParallelMarkRead_IsIdempotent` | 20 | 20 marks → all 204, read once |
| `DuplicateRegistration_Maps_WithoutModuleCatch` | 20 | existing parallel test still passes through the shared mapping |

API tests use a factory with high rate limits (like `OtpLimitsApiFactory`) so the limiter does not hide races. Existing `UserConcurrencyTests.cs` and `RegistrationTests.cs:117` are updated to the new tools.

## Time and dependencies
- Every time-dependent step uses `IClock`; backoff delays use `Task.Delay` with the injected `TimeProvider`-based clock abstraction only for waiting (no wall-clock reads). Lock timeouts are database settings (`SET LOCAL lock_timeout`).
- No new packages (EF Core 11, Npgsql 11 already referenced). External services: none.

## Documentation plan
- New: `SouqSharm-BackEnd/SouqSharm/docs/build/12-concurrency-and-transactions.md` (decision table, one example per tool, retry rules, post-commit rule, TPT note, what not to do).
- New ADR: `SouqSharm-BackEnd/SouqSharm/docs/build/adr/0011-concurrency-and-transactions.md`.
- Update: `SouqSharm-BackEnd/SouqSharm/docs/ArchitectureDesigns/03-persistence-and-events.md`, `SouqSharm-BackEnd/SouqSharm/docs/build/09-otp-and-passwords.md` (M3/M4 behavior), `SouqSharm-BackEnd/SouqSharm/docs/build/08-authentication.md` (C2 lockout), `SouqSharm-BackEnd/SouqSharm/docs/reviews/2026-11-30-full-review.md` (C2, M3, M4 status + new OTP-guess finding, C1 names), `SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md`.

## Rollout and rollback
- One branch, merged to develop after Rebuild + full test run in Visual Studio (Docker up). `Persistence:MaxRetries` (default 3) is the only new setting; no feature flag needed because the public behavior only gets stricter.
- No database change to deploy. **Initial migrations (C1) run only after this feature is merged into develop** (Karim's decision), so the first migration is built on the final model (xmin convention, old tokens removed); factories are ready for that.
- The parallel tests need Docker Desktop running (Testcontainers); check it before the Visual Studio test run.
- Rollback: revert the merge commit; nothing to undo in data.
- Order of implementation (each step builds and tests before the next): shared contracts + errors → convention + mapping + retry → lock/atomic/advisory helpers + their parallel tests → architecture test → Identity fixes (#1–#11) → NotificationCenter (#13) → docs.

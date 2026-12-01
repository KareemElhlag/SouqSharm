# Request 20261201-1251-feature-concurrency-control-and-transact  (create-feature)

## R0 Intake (verbatim)
> Feature: concurrency control and transactions as a shared platform capability, then apply it to the existing code (row versioning via xmin convention, single exception->Result mapping, ExecuteInTransactionAsync isolation+retry, FOR UPDATE helper, atomic update helper, advisory lock helper, guide; fix C2, M3, M4; review read-then-write handlers; architecture test; parallel Testcontainers tests >=20 concurrent; migrations; docs). Plan first, wait for approval.

### R1 Classify - 2026-12-01 12:56:07
class=FEATURE: new shared platform capability + security fixes C2/M3/M4 across modules

### R2 Blast radius - 2026-12-01 12:56:11
scope=6 entries; layers=['kernel', 'infrastructure', 'application', 'api', 'domain']

### R3 Baseline - 2026-12-01 12:56:40
baseline recorded: PASS errors=0 warnings=1 (delta reference)

### R4 Plan - 2026-12-01 12:58:44
plan complete and approved by the user: Karim: row lock for C2 convincing (rule/event/audit stay in User.RecordFailedLogin); PBKDF2 before the lock and re-read after taking it; 503 for lock timeout OK, record victim-503 risk in ADR; run C1 migrations only after merge; Docker must be running for tests

### R5 Implement - 2026-12-01 12:58:51
implementation started at 5a7520572e233424f30fd9b6d9f377ebf6f84640

### R6 Verify - 2026-12-01 13:32:30
verify ATTESTED (full) tree=cd838ad61757052d warnings=1 (baseline 1)
review scaffold: .kmg/requests/20261201-1251-feature-concurrency-control-and-transact/review.md (review the diff against plan.md, fill every section)

### R7 Review - 2026-12-01 13:33:20
review: review.md complete
security: Lockout and OTP budgets race-proof (parallel tests); victim-503 risk accepted in ADR-0011; lock SQL quoted identifiers + parameters; no PII logged

### R8 Document - 2026-12-01 13:35:57
docs: SouqSharm-BackEnd/SouqSharm/docs/ArchitectureDesigns/03-persistence-and-events.md, SouqSharm-BackEnd/SouqSharm/docs/build/08-authentication.md, SouqSharm-BackEnd/SouqSharm/docs/build/09-otp-and-passwords.md, SouqSharm-BackEnd/SouqSharm/docs/build/12-concurrency-and-transactions.md, SouqSharm-BackEnd/SouqSharm/docs/build/adr/0011-concurrency-and-transactions.md, SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md, SouqSharm-BackEnd/SouqSharm/docs/reviews/2026-11-30-full-review.md

### R9 Certify - 2026-12-01 13:46:40
decision=CERTIFIED_WITH_RESIDUE

### R10 Close - 2026-12-01 13:46:55
تم إنجازه: Shared concurrency platform (Version->xmin convention, one exception->Result mapping, TransactionOptions retry, row/advisory locks, atomic update, unique mapping); C2 row lock, M3+ConfirmEmail one transaction, M4 + OTP guesses advisory lock; 390/390
تم تحسينه: parallel OTP guesses now counted; rollback after failed commit no longer hides the error
المتبقي: C1 migrations after merge (Karim's machine); dotnet format + vulnerable scan not run; victim-503 risk accepted (ADR-0011)

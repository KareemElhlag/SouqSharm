# Request 20261130-1539-critical-review-fixes  (fix)

## R0 Intake (verbatim)
> يلا اشتغل فيهم بالتفاصيل واستخدم الاسكيلز (إصلاح الملاحظات الحرجة من المراجعة: C2 عداد الدخول، C3 forwarded headers، C4 حدود OTP، H1 fallback authorization)

### R1 Classify - 2026-11-30 15:39:39
class=FEATURE: Touches authentication/authorization, the users table concurrency mapping and OTP security limits (auth + schema): FEATURE minimum

### R2 Blast radius - 2026-11-30 15:39:39
scope=3 entries; layers=['host', 'api', 'application', 'infrastructure', 'domain']

### R3 Baseline - 2026-11-30 15:40:00
baseline recorded: PASS errors=0 warnings=1 (delta reference)

### R4 Plan - 2026-11-30 15:41:27
1) SharedKernel: GEN.Conflict (409) code+catalog; GlobalExceptionHandler maps ConcurrencyConflictException to 409. 2) C2: users row version = PostgreSQL xmin (shadow uint, IsRowVersion); IUserRepository.ReloadAsync; FailedLogins helper retries a conflicting failed-login save after reload (login + change password). 3) C3: Platform:ForwardedHeaders (KnownProxies/KnownNetworks, ForwardLimit) + UseForwardedHeaders first; HTTPS redirection outside Development; rate-limit partition by user id when signed in (M8). 4) C4: Otp MaxCodesPerDay=10 and MaxFailedVerificationsPerDay=10 per user+purpose (same Invalid answer when blocked). 5) H1: authorization FallbackPolicy = authenticated user; explicit AllowAnonymous on root, health, openapi, diagnostics; architecture test: every controller action declares Authorize or AllowAnonymous. 6) Tests: xmin conflict on real PostgreSQL, OTP daily limits, fallback 401, anonymous endpoints still open. 7) Docs + build log.

### R5 Implement - 2026-11-30 15:41:31
implementation started at 1542a39d31c4a978dc26f582c8f4b930be577208

### R6 Verify - 2026-11-30 15:54:31
verify PASS (full) tree=5cbfc34bb0d62714 warnings=1 (baseline 1)

### R5 Implement - 2026-11-30 15:55:02
reopened to R5

### R6 Verify - 2026-11-30 15:57:58
verify ATTESTED (full) tree=0afaa9a98ab9768c warnings=1 (baseline 1)

### R7 Review - 2026-11-30 15:58:07
review: Self-review of the diff against the plan: (1) xmin row version verified on real PostgreSQL by UserConcurrencyTests (stale save conflicts; 5 stale readers still lock). (2) FailedLogins retries 5 times, then 409 GEN.Conflict: no answer to the caller. (3) Fallback policy also covers unmatched routes: anonymous unknown route is now 401 (test updated, intentional: hides which routes exist); signed-in callers still get 404. (4) ForwardedHeaders config now validated at startup (found in review, fixed, re-tested). (5) HTTPS redirection outside Development: behind a TLS-terminating proxy the proxy must be listed in KnownProxies/KnownNetworks, documented. (6) OTP budget returns the same ID.Otp.Invalid (no account hint). Decision: TPT derived-table-only updates (stores/individuals columns) may not bump users.xmin - not relied on, residue.
security: Authorization fail-closed (fallback policy + arch test on every action); lockout race closed (row version); OTP guess budget 10/day and codes 10/day per account; rate limit per user when signed in, IP from trusted proxies only; no secrets added to config; 409 body is generic (no data).

### R8 Document - 2026-11-30 15:59:35
docs: SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md, SouqSharm-BackEnd/SouqSharm/docs/build/08-authentication.md, SouqSharm-BackEnd/SouqSharm/docs/build/09-otp-and-passwords.md, SouqSharm-BackEnd/SouqSharm/docs/build/adr/0009-store-ownership-and-staff.md, SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md, SouqSharm-BackEnd/SouqSharm/docs/reviews/2026-11-30-full-review.md

### R7 Review - 2026-11-30 16:00:31
reopened to R7

### R8 Document - 2026-11-30 16:01:13
docs: SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md, SouqSharm-BackEnd/SouqSharm/docs/build/08-authentication.md, SouqSharm-BackEnd/SouqSharm/docs/build/09-otp-and-passwords.md, SouqSharm-BackEnd/SouqSharm/docs/build/adr/0009-store-ownership-and-staff.md, SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md, SouqSharm-BackEnd/SouqSharm/docs/reviews/2026-11-30-full-review.md

### R9 Certify - 2026-11-30 16:01:32
decision=CERTIFIED_WITH_RESIDUE

### R10 Close - 2026-11-30 16:01:50
تم إنجازه: C2 users row version + FailedLogins retry; C3 trusted forwarded headers + HTTPS redirection + per-user rate limit; C4 OTP daily code cap and guess budget; H1 fallback authorization + arch test; GEN.Conflict 409; ADR-0009 store ownership; docs + build log
تم تحسينه: kmg: attestation for toolchain runs outside the VM, git quotepath fix, ASCII request ids, primary-constructor DbContext detection, docs glob fix
المتبقي: C1 migrations (needs dotnet ef on Karim's machine); dotnet format + vulnerable-package scan not run; H3 outbox, H4 cleanup jobs, M1-M9, L1-L7

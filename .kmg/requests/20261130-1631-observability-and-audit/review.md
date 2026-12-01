<!-- Created By: Karim-(KaReem Elhlag)-Abdelhady -->
<!-- FEATURE REVIEW. Review the diff against the approved plan. Fill every section; write "none found" only after checking. -->
# Review: محتاجين نعمل اللوجز في الشيرد: Structured logging + Audit trail + Tracing/metrics + Provider logs، والتخزين في Seq

## Plan conformance
- All four approved parts are in place: structured logging (Serilog → console + Seq), audit trail (`audit.audit_entries`, interceptor for `[Audited]` entities + `IAuditLog` for events), tracing/metrics (OpenTelemetry → OTLP, Seq for traces), and provider logs (outbox send span + `souqsharm.provider.calls` / `.duration`).
- Package versions are the ones Karim approved for .NET 11 (Serilog.AspNetCore 11.0.0, Serilog.Sinks.Seq 9.2.0, OpenTelemetry 1.21.0).
- Changed from the plan, with a reason: Npgsql tracing uses `AddSource("Npgsql")` instead of the Npgsql.OpenTelemetry package (one package fewer, same spans). Metrics are not exported in Development because Seq does not ingest OTLP metrics; the endpoint stays configurable.

## Architecture and layering
- Contracts (`IAuditLog`, `IRequestContext`, `AuditedAttribute`, `SensitiveData`, `SouqTelemetry`) live in SharedKernel. The PostgreSQL implementation lives in SharedKernel.Infrastructure, and the HTTP/Serilog/OTel wiring lives in Api.Shared. Modules depend only on the abstractions.
- `audit_entries` belongs to `AuditDbContext` (schema audit). Every other ModuleDbContext maps it with ExcludeFromMigrations, so module migrations never create or alter it.
- Interceptors are scoped and resolve `ICurrentUser` / `IRequestContext` from the request scope (no root-provider capture).

## Correctness and invariants
- Entity changes and their audit rows are written in the same SaveChanges/transaction: a rollback leaves no audit row (`AuditTrailTests`).
- Event audits (login failed/succeeded, password, sessions) use `AuditLog`, which saves right away in its own small transaction. This is intended: a failed login must stay recorded even when the business operation fails (`ObservabilityTests.SignIns_AreAudited...`).
- Value objects are recorded with their provider value (converter), not their CLR `ToString()`.
- Updates with no real change (only RowVersion/ModifiedAt) do not create rows.

## Security and isolation
- Secrets (password, token, hash, pepper, code/otp/pin …) are replaced with `***` in both the audit trail and logs. Contact data (email/phone/identifier) is partly hidden.
- Review finding, fixed: the log enricher originally masked only top-level properties, so `{@Command}` would leak a nested password. It now walks structures, dictionaries and lists (depth-limited); the test covers a nested `NewPassword` and `Identifier`.
- No secrets in committed config: Seq ApiKey and OTLP headers are empty in appsettings and come from the secret store. Seq in docker-compose binds to 127.0.0.1 only and is for Development.
- An audit row carries the IP, User-Agent and TraceId from `IRequestContext`, and the IP respects the trusted-proxy ForwardedHeaders from the critical fixes.

## Contracts and errors
- No public API change and no new error codes. Response shapes are unchanged, and requests now emit one Serilog request log line instead of HttpLogging.

## Time, performance and reliability
- Audit timestamps come from IClock; no direct DateTime/TimeProvider use (verify PASS).
- The interceptor adds rows only for `[Audited]` entities (currently User). Reflection runs per changed entry, which is acceptable at this volume; caching per type is noted for later.
- Seq/OTLP exporters are asynchronous and batched, so an exporter outage does not fail requests. `/health` is excluded from tracing and logged at Verbose.

## Tests
- New: `SensitiveDataTests` (unit), `AuditTrailTests` (created/updated masked, rollback), `ObservabilityTests` (login audit rows with a masked identifier and no password; enricher masking including nested values).
- Run: Visual Studio Rebuild 21/21, Test Explorer 367 passed, 0 failed, 0 skipped.
- Not tested: actual delivery to Seq/OTLP (external process; checked manually with docker compose).

## Findings and decisions
1. Defect, fixed: nested values were not masked in logs.
2. Defect, fixed in tests: `Contains` on the jsonb `details` column failed (42883). The test now filters in memory. Searching JSON in SQL needs `jsonb` operators later.
3. Decision: event audits commit independently of the business transaction (see Correctness).
4. Gap, deferred: there is no retention/cleanup job for `audit_entries` yet (with H4 cleanup). Owner: Karim, next cleanup request.
5. Gap, deferred: the migrations for AuditDbContext are part of C1 (pending `dotnet ef`).

# Request 20261202-1447-prepare-a-complete-docker-based-local-en  (chore)

## R0 Intake (verbatim)
> Prepare a complete Docker-based local environment for Souq Sharm (compose PostgreSQL + .NET SDK tools container, scripts for migrations and tests, docs). Write the files only; do not run anything; do not change domain or feature code. Wait for confirmation before merge.

### R1 Classify - 2026-12-02 14:50:42
class=MAJOR: no local dotnet/ef/postgres for the agent: Docker-based environment to generate and verify migrations and run tests

### R2 Blast radius - 2026-12-02 14:50:43
scope=7 entries; layers=['ci', 'docs']

### R3 Baseline - 2026-12-02 14:51:16
baseline recorded: PASS errors=0 warnings=1 (delta reference)

### R4 Plan - 2026-12-02 14:51:16
Root compose (postgres 18 alpine on 127.0.0.1:5434 from .env, tools service from dotnet/sdk:<global.json> with nuget volume and docker socket), tools.sh as the single source of steps, thin PowerShell wrappers, docs; old untracked verify-local removed. Karim runs; no merge before confirmation.

### R5 Implement - 2026-12-02 14:51:22
implementation started at e1c90ca5f11834680c20837aee414c54ef311531

### R6 Verify - 2026-12-02 15:18:59
verify ATTESTED (full) tree=15462b6b1abd4dd2 warnings=0 (baseline 1)

### R7 Review - 2026-12-02 15:19:05
review: self-review; logging gap fixed
security: localhost-bound port, temp DB name guard, .env ignored, socket documented

### R8 Document - 2026-12-02 15:20:05
docs: SouqSharm-BackEnd/SouqSharm/docs/SouqSharm — خطة نواة التجارة (المتاجر، الكتالوج، السلة، الطلبات، لوحات التحكم).md, SouqSharm-BackEnd/SouqSharm/docs/build/docker-environment.md

### R9 Certify - 2026-12-02 15:20:26
decision=CERTIFIED_WITH_RESIDUE

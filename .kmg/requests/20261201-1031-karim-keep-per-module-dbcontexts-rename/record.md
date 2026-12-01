# Request 20261201-1031-karim-keep-per-module-dbcontexts-rename  (chore)

## R0 Intake (verbatim)
> Karim: ممكن الاسم المقترح عادى عشان يحصل فصل... احنا موناليتيك. اختيار: Keep per-module DbContexts, rename IdentityDbContext to AccountsDbContext

### R1 Classify - 2026-12-01 10:31:56
class=PATCH: pure rename of a class and file, no behaviour or schema change

### R2 Blast radius - 2026-12-01 10:31:56
scope=3 entries; layers=['infrastructure']

### R3 Baseline - 2026-12-01 10:32:28
baseline recorded: PASS errors=0 warnings=1 (delta reference)

### R4 Plan - 2026-12-01 10:32:28
Rename IdentityDbContext -> AccountsDbContext and IdentityDbContextFactory -> AccountsDbContextFactory (git mv), update all references in Identity.Infrastructure and tests, csproj description, .kmg/architecture.md, current docs (06-identity-module, ADR-0011 note). Schema 'identity', table names, IIdentityUnitOfWork and module name stay. No migrations exist yet, so no migration rename. Approved by Karim (option: Keep per-module, name AccountsDbContext).

### R5 Implement - 2026-12-01 10:32:33
implementation started at 4b143fef7a182cb094549da905807061d274614d

### R6 Verify - 2026-12-01 10:39:02
verify ATTESTED (full) tree=a3d6177659df6172 warnings=1 (baseline 1)

### R7 Review - 2026-12-01 10:39:11
review: pure rename; no IdentityDbContext left in src/tests; schema/tables unchanged
security: n/a

### R8 Document - 2026-12-01 10:40:00
docs: SouqSharm-BackEnd/SouqSharm/docs/build/06-identity-module.md, SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md

### R9 Certify - 2026-12-01 10:41:06
decision=CERTIFIED_WITH_RESIDUE

### R10 Close - 2026-12-01 10:41:21
تم إنجازه: IdentityDbContext renamed to AccountsDbContext (+factory), docs updated; 367/367
تم تحسينه: no confusion with ASP.NET Core Identity
المتبقي: C1 migrations will be generated with the new name

# Request 20261205-1551-docs-plans-activities-courses-services-m  (create-feature)

## R0 Intake (verbatim)
> يلا نفذ كله بالترتيب (خطة docs/plans/activities-courses-services.md: موديول Bookables للأنشطة والكورسات والخدمات، Capabilities، الحجز، التقييم؛ القرارات باختيار Claude، الـ migration مؤجلة، kmg كامل + tests)

### R1 Classify - 2026-12-05 15:51:10
class=MAJOR: new module Bookables (domain..api), new capability flag, contract changes in Stores and Reviews

### R2 Blast radius - 2026-12-05 15:51:10
scope=10 entries; layers=['domain', 'application', 'infrastructure', 'api', 'tests']

### R3 Baseline - 2026-12-05 15:51:42
baseline recorded: PASS errors=0 warnings=1 (delta reference)

### R4 Plan - 2026-12-05 15:52:15
plan complete and approved by the user: يلا نفذ كله بالترتيب + AskUserQuestion: القرارات كلها باختيارك، الـ migration تتأجل، kmg كامل + tests، الاسم Bookables (اختيار Claude لما سأل: bookables ولا Experiences)

### R5 Implement - 2026-12-05 15:52:21
implementation started at fed758ee7c4979e99a9031146b768c5c8fca1ac4

### R6 Verify - 2026-12-06 18:28:26
verify ATTESTED (full) tree=c27bb2e45b852dd6 warnings=1 (baseline 1)
review scaffold: .kmg/requests/20261205-1551-docs-plans-activities-courses-services-m/review.md (review the diff against plan.md, fill every section)

### R7 Review - 2026-12-06 18:29:22
review: review.md complete
security: JWT-only identity; merchant scoped to own store and kind (404 otherwise); create needs the kind capability on an Active store; booking needs individual+verified with Idempotency-Key; customer sees/cancels own requests only; admin endpoints behind catalog.manage / orders.manage; strict JSON details (unknown fields refused, platform languages only)

### R8 Document - 2026-12-06 18:32:01
docs: SouqSharm-BackEnd/SouqSharm/docs/build/19-system-overview.md, SouqSharm-BackEnd/SouqSharm/docs/build/20-bookables.md, SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md, SouqSharm-BackEnd/SouqSharm/docs/plans/activities-courses-services.md

### R9 Certify - 2026-12-06 18:32:43
decision=CERTIFIED_WITH_RESIDUE

### R10 Close - 2026-12-06 18:33:08
تم إنجازه: Capabilities (Courses, StoreInfo.CanPublish, publishing index); SharedKernel Translations; Bookables module (domain, versioned jsonb details, application, infrastructure, 28 endpoints); booking requests with WhatsApp, statuses, expiry, notifications; ReviewTarget.Bookable; 62 new tests; docs 20-bookables
تم تحسينه: Product content now uses the shared Translations helper; catalog exclusion generalized to any capability
المتبقي: Migration for schema bookables (with the initial migrations on develop) + persistence/HTTP tests; platform time zone for booking dates; custom 409 for concurrent same-key bookings

# Request 20261205-1210-endpoints-abstraction-object-storage-end  (create-feature)

## R0 Intake (verbatim)
> اعمل كل الـ endpoints بتاعة المتجر والمنتجات بالترتيب (الموجودة والمقترحة)، وابني abstraction لـ object storage للصور والـ endpoints بتاعتها، ونفّذ كله وارجع بتقرير التنفيذ واللي موجود عند الاتنين

### R1 Classify - 2026-12-05 12:10:40
class=MAJOR: new HTTP surface for 4 modules, new storage service with its own schema, public contract change (IFileStorage replaced)

### R2 Blast radius - 2026-12-05 12:10:41
scope=5 entries; layers=['domain', 'application', 'infrastructure', 'api', 'tests', 'docs']

### R3 Baseline - 2026-12-05 12:11:07
baseline recorded: PASS errors=0 warnings=3 (delta reference)

### R4 Plan - 2026-12-05 12:14:38
plan complete and approved by the user: موافق على الخطة؛ الموقع: التاجر والفريق من غير موافقة؛ المؤرشف: أيوه ويرجع Pending؛ الحجم: 10 ميجا

### R5 Implement - 2026-12-05 12:14:47
implementation started at 04dd605fd9a597ded1d93606ae17c65b7c5ae7fa

### R6 Verify - 2026-12-05 13:39:09
verify ATTESTED (full) tree=4e8386fe0de4562f warnings=3 (baseline 3)
review scaffold: .kmg/requests/20261205-1210-endpoints-abstraction-object-storage-end/review.md (review the diff against plan.md, fill every section)

### R7 Review - 2026-12-05 13:40:06
review: review.md complete
security: Merchant identity only from JWT; api/admin behind staff permissions (architecture-tested); uploads: size counted while reading, type from bytes, server keys, path checks; HMAC read links with expiry; claim checks owner and purpose. Accepted: global rate limit only on uploads.

### R8 Document - 2026-12-05 13:43:20
docs: SouqSharm-BackEnd/SouqSharm/docs/build/04-hosting-config.md, SouqSharm-BackEnd/SouqSharm/docs/build/16-marketplace-core.md, SouqSharm-BackEnd/SouqSharm/docs/build/17-object-storage.md, SouqSharm-BackEnd/SouqSharm/docs/build/18-marketplace-endpoints.md, SouqSharm-BackEnd/SouqSharm/docs/build/build-log.md

### R9 Certify - 2026-12-05 13:44:08
decision=CERTIFIED_WITH_RESIDUE

### R10 Close - 2026-12-05 13:44:25
تم إنجازه: Storage (IObjectStorage + IStoredObjects + local provider + api/files), Stores/Listings/Reviews endpoints for merchant, team and public, host registration, docs 17/18
تم تحسينه: Approval can no longer drop the merchant's description/features; ProductHandlers split; AuthPolicies shared
المتبقي: Migrations for storage schema and search_text columns; HTTP integration tests after migrations; dotnet format + vulnerable scan; Commerce endpoints; pg_trgm search; split Product.cs/Store.cs

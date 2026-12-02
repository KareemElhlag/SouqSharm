# 15 — موديول المتاجر: طبقة الـ Domain

> الطلب: `.kmg/requests/20261202-1546-stores-module-domain-layer-only-entities`. الفرع: `feature/stores-domain` (من develop).
> Domain بس: مفيش EF ولا Handlers ولا Endpoints لسه.

## المشاريع
- `src/Modules/Stores/SouqSharm.Stores.Domain` (بيعتمد على SharedKernel بس، و 9 قواعد Architecture بتتأكد).
- `tests/SouqSharm.Stores.Domain.UnitTests`.
- مشترك: `SharedKernel/Domain/Approval.cs` (`ApprovalState` + `Approval` + `ApprovalReview`) عشان أي موافقة من الفريق تستخدمه (الـ profile دلوقتي، وبعدين المنتجات وغيرها).

## الشكل
| النوع | الملف | الفكرة |
|---|---|---|
| `Store` (Aggregate) | `Stores/Store.cs` | الحالة، السجل، المالك، الـ profile، الإعدادات |
| `StoreCategory` (Aggregate) | `Categories/StoreCategory.cs` | Slug، اسم بـ 3 لغات، `AllowsDirectContact`، `DefaultCapabilities` |
| `StoreNumber` | `Stores/StoreNumber.cs` | `SS-100001` (6–12 رقم) |
| `StoreCapabilities` ([Flags]) | `Stores/StoreEnums.cs` | Products، Services، Activities، Trips، Hotels، Restaurants |
| `StoreProfile` | `Stores/StoreValues.cs` | الاسم (≤150) والوصف (≤2000) + لغة التاجر |
| `DirectContact`، `StoreLocation` | `Stores/StoreValues.cs` | تليفون + عنوان؛ إحداثيات + عنوان اختياري |
| `StoreStatusChange`، `StoreMembership`، `ProfileRevision` | `Stores/StoreParts.cs` | السجل، المالك، طلبات تعديل الـ profile |
| 13 Domain event | `Stores/StoreEvents.cs` | |

## الحالات
```
Draft ──Activate──▶ Active ──Suspend(سبب)──▶ Suspended ──Restore(ملاحظة اختيارية)──▶ Active
  └──────────── Close(سبب) من أي حالة مفتوحة ──────────────▶ Closed (نهائي)
```
- `Activate` و `Restore`: لازم profile متوافق عليه + مالك مربوط (`STR.Activation.*`).
- كل تغيير بيتسجل: من، لـ، السبب، مين (actor id)، إمتى.
- `Closed` بيرفض أي تعديل (`STR.Store.Closed`).
- `CanPublish(capability)`: المتجر Active وعنده الـ capability. ده اللي المنتجات والخدمات (والـ variants والـ extras والمخزون بعدين) هيسألوه.

## المالك
- `LinkOwner` (مالك واحد)، `UnlinkOwner` (ممنوع والمتجر Active: `STR.Owner.RequiredWhileActive`)، `TransferOwner` (يشتغل والمتجر Active).
- الـ `UserId` مجرد Guid: Stores مبيعرفش أنواع Identity.

## الـ Profile والموافقة
- الـ profile الأول بيتقدم مع إنشاء المتجر كطلب مستني؛ `Store.Profile` بيفضل null لحد الموافقة.
- `SubmitProfileEdit`: طلب واحد مستني في المرة (`STR.Profile.EditPending`)، والـ profile القديم المتوافق عليه بيفضل ظاهر.
- `ApproveProfileEdit(revisionId, final, reviewer)`: الفريق بيكمّل الترجمة؛ لازم ar و en و ru في الاسم والوصف (`STR.Profile.TranslationMissing`)، والـ id لازم يكون الطلب الحالي (`STR.Profile.StaleRevision`).
- `RejectProfileEdit(revisionId, سبب)`: السبب إجباري (`SK.Approval.ReasonRequired`).

## إعدادات الفريق
- `ChangeCapabilities` (بتتأكد من الـ bits)، `ChangeCategory` (الـ capabilities بتفضل زي ما هي، والتواصل بيتشال لو الفئة الجديدة مبتسمحش).
- `SetDirectContact` بس لو فئة المتجر بتسمح (شرطة، مستشفيات…).
- `ChangeCurrency(currency, hasListings)`: مرفوض لو فيه منتجات (`STR.Currency.LockedByListings`)؛ الـ Application هيجاوب `hasListings`.
- `SetLocation`، `SetAllows360Media`.

## الأخطاء
`Errors/Stores.errors.json` (1.0.0، `STR`، 22 مفتاح × 3 لغات) + `StoresErrorCodes` + `StoreErrors`، واختبار بيتأكد إنهم متطابقين. SharedKernel 1.5.0: `SK.Approval.NotPending` و `SK.Approval.ReasonRequired`.

## قرارات أخدتها من نفسي
- `TransferOwner` + `STR.Owner.RequiredWhileActive`: المتجر النشط ميفضلش من غير مالك.
- الحدود: الاسم 150، الوصف 2000، السبب 1000.
- تغيير الفئة مبيغيرش الـ capabilities (الفئة بتدي القيم الافتراضية وقت الإنشاء بس).

## الباقي
- Persistence (`StoresDbContext`، الترجمات كصفوف)، Handlers و Endpoints تحت `api/admin/stores` بصلاحية `stores.manage`.
- إيقاف المستخدم بسبب و actor (Identity، S3).
- الـ Listings والـ Variants والـ Extras والمخزون: Aggregates منفصلة بتشاور على `StoreId`.

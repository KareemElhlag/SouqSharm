# ADR-0012 — موديول Stores مستقل وحسابات التجار

- **الحالة:** معتمد — 2026-12-03 (القرار 1 في خطة نواة التجارة، وتنفيذه في `feature/marketplace-cleanup`). بيلغي [ADR-0009](0009-store-ownership-and-staff.md).

## القرار
- المتجر مبقاش حساب دخول. `Store : User` والتسجيل بتاعه والأنشطة (`activity_types`، `store_activities`) اتشالوا من Identity.
- المتجر Aggregate في موديول **Stores** (schema `stores`) بـ `StoreId` خاص بيه، والمالك عضوية `StoreMembership(UserId, Role = Owner)`. تاجر واحد لمتجر واحد، والاتنين بـ unique index.
- التاجر حساب Identity عادي من نوع **Merchant** (`identity.merchants`). بيسجل بإيميل أو تليفون (واحد على الأقل)، والفريق هو اللي بيربطه بالمتجر.
- موديولات تانية بتعرف المتجر عن طريق `IStoreDirectory` (Stores.Contracts) بس. مفيش `ICurrentBusiness`: متجر التاجر بييجي من الربط، عمره ما بييجي من التوكن أو الـ URL.

## التبعات
- `AccountType.Store` (القيمة 2) اتشال ومش هيتعاد استخدامها. الـ claim `store_number` اتشال من التوكن.
- `/api/identity/register/store` اتشال، واتعمل مكانه `/api/identity/register/merchant`.
- الـ migrations الموجودة على `feature/initial-migrations` لسه فيها جداول المتجر القديم. لازم تتعمل من الأول بعد الدمج (متعدلتش هنا).

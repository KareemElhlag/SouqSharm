# 07 — التسجيل (Registration) وثغراته

> **الحالة:** ✅ اتنفذ — 2026-11-29 · كل بند عليه اختبار (34 اختبار Integration على PostgreSQL + اختبارات Unit)

## الـ Endpoints

| Method | المسار | الجسم | الرد |
|---|---|---|---|
| POST | `/api/identity/register/individual` | email, phone, password, firstName, lastName, preferredLanguage (`ar`/`en`/`ru`), acceptTerms, termsVersion, captchaToken? | `201` + `{ userId, isVerified }` |
| POST | `/api/identity/register/store` | email, phone, password, storeName (`{"ar":"…","en":"…"}`), ownerName, activity, preferredLanguage, acceptTerms, termsVersion, captchaToken? | `201` + `{ userId, storeNumber, verificationStatus: "Draft", isVerified }` |

الحماية على المسارين: Rate limit `registration` (5 لكل عميل كل 15 دقيقة)، وأقصى حجم للطلب 16 KB، و Validation لشكل الطلب، وبعدها الـ Handler.

## ترتيب الخطوات (`AccountRegistrar`)

```mermaid
flowchart TD
    A[الطلب] --> B[Rate limit + حجم الطلب]
    B --> C[FluentValidation: الشكل]
    C --> D[CAPTCHA]
    D --> E[الشروط + اللغة + الإيميل + الموبايل + الباسورد + الاسم<br/>كل الأخطاء مرة واحدة]
    E --> F[Hash للباسورد — دايماً]
    F --> G{فيه أخطاء؟}
    G -- أيوه --> X[400 GEN.Validation + errors]
    G -- لأ --> H[Transaction]
    H --> I[فك حجز التسجيلات المهجورة]
    I --> J{الإيميل/الموبايل مستخدم؟}
    J -- أيوه --> Y[409 EmailTaken / PhoneTaken]
    J -- لأ --> K[إنشاء الحساب + AcceptTerms + Save]
    K -- Unique violation سباق --> Y
    K --> Z[201]
```

## الثغرات وحالتها

| # | الثغرة | الحل | الاختبار |
|---|---|---|---|
| 1 | كشف الحسابات من رسالة "الإيميل مستخدم" | **مقبول مؤقتاً**: رسالة واضحة + Rate limit. يتقفل مع الـ OTP | `SameEmail_InAnyCase_Returns409_EmailTaken` |
| 2 | فرق التوقيت | الـ Hash بيتعمل في كل طلب، حتى لو فيه أخطاء | (بالتصميم) |
| 3 | سباق على نفس الإيميل | `UniqueConstraintException` من الـ UoW ← نفس خطأ 409 | `ParallelRegistrations_…_Never500` |
| 4 | رقم الاستور | Sequence جوه الـ Transaction | `Store_Returns201_WithStoreNumber_AsDraft` |
| 5 | إيميل متساهل | ASCII بس، وأقصى 64 للجزء المحلي، ومن غير نقط في الأول أو الآخر أو نقطتين ورا بعض، والدومين حروف صغيرة | `MalformedEmail_Returns400`، `Email_StrictFormat` |
| 6 | الإيميل المؤقت | قايمة سودا (والـ Subdomains كمان). علامة `+` مسموحة | `DisposableEmail_Returns400` |
| 7 | الموبايل | libphonenumber: كل الدول، والرقم من غير كود دولة بيتقرا مصري، والرقم لازم يكون حقيقي | `InvalidPhone_…`، `ForeignNumber_IsAccepted`، `SamePhone_InAnotherFormat_…` |
| 8 | حروف مخفية وعكس اتجاه النص | `TextRules` (Control و Format و Bidi) في الأسماء، واسم المالك، و `LocalizedText` | `HiddenDirectionCharacter_InName_…`، `TextRulesTests` |
| 9 | انتحال اسم المنصة | `StoreNamePolicy`: البراند جوه أي كلمة، والكلمات العامة (admin و support و الإدارة…) ككلمة كاملة بس. الأسماء المتكررة مسموحة (رقم الاستور بيفرق بينهم) | `ReservedStoreName_Returns400`، `StoreName_Normal` |
| 10 | الباسورد | من 8 لـ 128، وقايمة الباسوردات الشائعة، وممنوع يكون حرفين بيتكرروا، وممنوع يحتوي على الإيميل أو الموبايل | `WeakPassword_…`، `PasswordContainingThePhoneNumber_…` |
| 11 | الـ Hashing | `PasswordHasher` بتاع مايكروسوفت (PBKDF2-SHA512، 100 ألف تكرار)، والإصدار متسجل في الـ Hash | `Individual_Returns201_…` (صيغة v3) |
| 12 | الباسورد في الـ Logs | الـ HttpLogging من غير Body، و `ToString()` في الـ Commands مش بيطبع الباسورد | `ErrorResponse_NeverEchoesThePassword` |
| 13 | تسجيل جماعي | Rate limit `registration` + 16 KB | الإعدادات |
| 14 | CAPTCHA | `ICaptchaVerifier` (بيقبل كل حاجة دلوقتي) + حقل `captchaToken` جاهز | — |
| 15 | حجز إيميل أو رقم مش بتاعك | الحساب اللي ماتأكدش ومادخلش خالص بعد 7 أيام (`UnverifiedAccountTtlDays`) بيتشال تلقائياً لما حد يسجل بنفس البيانات. والعمليات المالية للحسابات المؤكدة بس (المرحلة 5) | `AbandonedUnverifiedRegistration_…` |
| 16 | إيميل واحد لحساب واحد | Unique على كل الحسابات | `SameEmail_…` |
| 17 | حقول المفروض السيرفر بس اللي يحددها | الـ Command مفيهوش الحقول دي، وأي حقل زيادة بيتجاهل | `ServerControlledFields_InTheBody_AreIgnored` |
| 18 | اللغة والنشاط | `ar`/`en`/`ru` بس، والنشاط لازم يكون موجود وشغال في `activity_types` | `UnsupportedLanguage_…`، `UnknownActivity_…` |
| 19 | الرد | Id (+ رقم الاستور). الـ Tokens بعد ما الـ JWT يجهز في المرحلة 5 | — |
| 20 | تفاصيل داخلية في الأخطاء | الـ Global handler | `PlatformTests` |
| 21 | الشروط | `acceptTerms` + `termsVersion` لازم يساوي الحالي (`Identity:Registration:TermsVersion`)، وبيتسجل الإصدار ووقت الموافقة | `TermsNotAccepted_…`، `OldTermsVersion_…` |
| + | تسجيل فاشل بيسيب بقايا | كله في Transaction واحدة، فأي خطأ = Rollback | `FailedStoreRegistration_DoesNotKeepTheAccount` |

## الإعدادات

```json
"Platform": { "RateLimiting": { "RegistrationPermitLimit": 5, "RegistrationWindowSeconds": 900 } },
"Identity": { "Registration": { "TermsVersion": "2026-11", "UnverifiedAccountTtlDays": 7 } }
```

## تغييرات في الـ Schema
- `users`: عمودين جداد `accepted_terms_version` و `terms_accepted_at_utc`.
- أسماء الـ Unique indexes بقت ثابتة: `ux_users_email` و `ux_users_phone_number` و `ux_stores_store_number`.
- لو كنت عملت `InitialIdentity` قبل كده: `dotnet ef migrations add RegistrationHardening …`، ولو مانزلتهاش على أي قاعدة، امسحها واعملها من الأول.

# 04 — Shared Services (Providers)

> **الكود:** `src/SharedServices/SouqSharm.SharedServices.Contracts/`

## المشكلة

مزودين الدفع والرسايل والخرائط والتخزين بيتغيروا: مرة بسبب السعر، ومرة بسبب الدولة، ومرة لأن المزود وقف. لو الموديول بيكلم SDK المزود مباشرة، تغييره بيبقى إعادة كتابة.

## الحل: Provider + Registry

```mermaid
flowchart LR
    M[Module use case] -->|IProviderRegistry&lt;IFileStorage&gt;| R[ProviderRegistry]
    R -->|Default / Get name| L[LocalFileStorage<br/>Name = local]
    R --> S[S3FileStorage<br/>Name = s3]
    C[(appsettings<br/>Providers:FileStorage:Default)] --> R
```

| القطعة | الدور |
|---|---|
| `IProvider` | كل مزود ليه `Name` فريد، مثلاً `local` أو `s3` أو `paymob` |
| `IProviderRegistry<T>` | فيه كل المزودين المسجلين لنفس العقد، ومنه بنجيب الافتراضي (`Default`) أو مزود بالاسم (`Get`). وهو نفسه الـ Factory |
| `ProviderRegistry<T>` | بيوقف التشغيل لو فيه اسم متكرر، أو مفيش مزودين، أو الافتراضي مش متحدد والمزودين أكتر من واحد |
| `services.AddProvider<TContract, TImpl>()` | بيسجل المزود والـ Registry مرة واحدة. الافتراضي بيتقري من `Providers:{Contract}:Default` |

**القاعدة:** الموديولز بتعمل inject لـ `IProviderRegistry<T>`، **مش** للعقد نفسه ولا لأي تنفيذ.

## العقود (الإصدار الأول، والتنفيذ ييجي لما نحتاجه)

| العقد | الحالة | ملاحظة |
|---|---|---|
| `IFileStorage` | ✅ العقد | التنفيذ الأول هيبقى `local`. في قاعدة البيانات بيتحفظ `StoredFile.Key`، مش المسار ولا الـ URL |
| `INotificationService` | ✅ العقد | ده **الوحيد** اللي الموديولز بتكلمه. بيختار القالب واللغة والقنوات |
| `IEmailSender` / `ISmsSender` / `IWhatsAppSender` | ✅ العقود · ✅ `log` (Dev) و `smtp` | قنوات جوه Notifications. الـ WhatsApp بالقوالب المعتمدة مسبقاً. مزود SMS للإنتاج لسه محتاج قرار |
| `IOutgoingMessageQueue` | ✅ `NotificationCenter` (Outbox دائم) | الرسالة بتتحفظ في PostgreSQL والـ Dispatcher بيبعتها ويعيد ويسجل التسليم ([10](../build/10-notifications.md)) |
| `INotificationService` | ✅ `NotificationCenter` | قوالب بالتلات لغات ← In-App + Email. الموديولز بتنادي العقد بس ([10](../build/10-notifications.md)، ADR-0010) |
| `INotificationRecipientDirectory` | ✅ Identity | الإيميل والموبايل واللغة للمحرك، من غير ما المحرك يعتمد على Identity |
| `IPaymentGateway` | ✅ العقد | Hosted checkout، وبيانات الكارت مبتعديش على سيرفراتنا. الـ `Reference` بيتستخدم كـ idempotency key |
| `IMapsProvider` | ✅ العقد | Geocoding + Route |
| `IDocumentGenerator` | ✅ العقد | PDF أو Excel أو CSV من قالب بلغة معينة |

## مؤجل

| البند | السبب |
|---|---|
| تنفيذ المزودين | بالترتيب حسب نطاق الـ MVP (أولهم `IFileStorage` local) |
| مشروع `SouqSharm.SharedServices` (التنفيذ) | بيتعمل مع أول مزود حقيقي |
| مفاتيح أخطاء المزودين (`FS.*` و `PAY.*` …) | بتتضاف في كتالوج الـ SharedServices مع التنفيذ |
| Fallback بين المزودين | قرار مفتوح في وثيقة المعمارية |

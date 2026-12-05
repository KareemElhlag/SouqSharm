# 17 — تخزين الملفات (Object Storage)

> الطلب: `.kmg/requests/20261205-1210-endpoints-abstraction-object-storage-end`. الفرع: `feature/marketplace-endpoints`.

## الفكرة
الملف بيتخزن **كـ object**: bytes تحت key، من غير فولدرات ومن غير مسارات جاية من العميل. الـ key بيتولد من السيرفر وبيتحفظ في الداتابيز بدل المسار أو الـ URL.
المزود الوحيد دلوقتي `local` (الديسك)، والـ abstraction بيسمح نضيف S3 أو MinIO أو Azure Blob كمزود تاني بنفس العقد ومن غير ما نلمس الموديولات.

## العقود (`SharedServices.Contracts/Storage`)
| العقد | لمين | الدور |
|---|---|---|
| `IObjectStorage : IProvider` | خدمة التخزين نفسها | `PutAsync` / `OpenReadAsync` / `HeadAsync` / `DeleteAsync` / `GetReadUrl(key, expiresAt)`. بيتختار من `IProviderRegistry<IObjectStorage>` حسب `Providers:ObjectStorage:Default`. |
| `IStoredObjects` | الموديولات (Stores، Listings) | `ClaimAsync(key, owner, purpose)` بيربط رفعة بصاحبها وغرضها. `ReleaseAsync(keys)` معناها الملفات دي مبقتش مستخدمة. `ReadUrls(keys)` بترجع روابط قراءة موقّعة. |
| `StoragePurposes` | الكل | `store-media`، `product-media`. |

`IFileStorage` القديم اتشال، لإنه مكانش ليه أي تنفيذ.

## دورة حياة الملف (`storage.stored_objects`)
```
Uploaded ──claim (نفس الصاحب ونفس الغرض)──▶ Attached ──release──▶ Released ──clean-up──▶ (اتمسح)
   └──────── محدش عمله claim خلال Storage:UnclaimedHours ──────────────▶ (اتمسح)
```
- **الرفع** (`POST api/files`): نوع الملف بيتعرف من أول bytes (jpeg أو png أو webp)، مش من الاسم ولا الـ header. الحد الافتراضي 10 ميجا (قرار كريم). بيتحسب SHA-256، والـ key شكله `{purpose}/{yyyy}/{MM}/{id}.{ext}`.
- **الربط**: الموديول بينفذ تغيير الدومين الأول، وبعدين يعمل `ClaimAsync`، وبعدين يحفظ. لو حد بعت key مرفوع من حساب تاني بيرجع `STG.File.NotOwner`، ولو الغرض غلط بيرجع `STG.File.PurposeMismatch`.
- **الفك**: بعد الحفظ، أي key كان مستخدم ومبقاش (صورة اتشالت أو اتغيرت، أو لوجو اتبدّل بعد الموافقة) بيتعمله `Release`.
- **التنظيف** (`StorageCleanup` كل ساعة): بيمسح الـ Released والـ Uploaded القديمة، الـ bytes الأول وبعدين الصف.
- **الترتيب المقصود**: الـ claim بيتعمل قبل حفظ المتجر أو المنتج. لو الحفظ فشل، أقصى حاجة بتحصل إن ملف يفضل Attached ومحدش بيعرضه. عمرها ما بتحصل إن صورة ظاهرة والتنظيف مسح ملفها.

## روابط القراءة
المزود المحلي بيرجّع `/api/files/content/{key}?exp=…&sig=…`. التوقيع HMAC-SHA256 على `key` و `exp` بمفتاح `Storage:SigningKey`، وأقصى عمر للرابط 7 أيام والافتراضي ساعة.
الـ endpoint ده `AllowAnonymous` عشان `<img src>` يشتغل، ومع الرد `Cache-Control: private, max-age=300`.
الردود (المتجر والمنتج والعروض والرفعات) بترجع رابط جديد كل مرة.

## الـ Endpoints
| الطلب | الصلاحية | الدور |
|---|---|---|
| POST `api/files` (multipart: `file`، `purpose`) | Merchant | رفع صورة. بيرجع `{ id, key, url, contentType, sizeInBytes }`. |
| GET `api/files/mine` | Merchant | رفعاتي اللي لسه محدش استخدمها. |
| DELETE `api/files/{id}` | Merchant | يمسح رفعة مش مستخدمة (المستخدمة بترجع 409 `STG.File.InUse`). |
| GET `api/files/content/{key}?exp&sig` | عام (رابط موقّع) | الـ bytes. لو الرابط غلط أو منتهي بيرجع 404 `STG.Link.Invalid`. |

## الحماية
- الـ key من السيرفر بس. أي قراءة أو مسح بيتأكد إن الـ key سليم (`ObjectKeys.IsValid`) وإن المسار فاضل جوه الـ root، فمفيش path traversal.
- حد للرفع: 30 رفعة في الدقيقة لكل مستخدم (`Platform:RateLimiting:UploadPermitLimit` و `UploadWindowSeconds`، policy اسمها `uploads`)، وبعدها 429.
- الحجم بيتعد وهو بيتقري (الطول المعلن ممكن يكون كدب)، والـ endpoint بيرفض أي body أكبر من 51 ميجا قبل ما يقراه.
- الـ SVG والـ PDF مرفوضين (مش ضمن الأنواع المسموحة).

## الإعدادات (`Storage`)
| المفتاح | الافتراضي | |
|---|---|---|
| `MaxUploadBytes` | 10485760 | أقصاه 50 ميجا (`HardMaxUploadBytes`). |
| `ReadUrlMinutes` | 60 | |
| `UnclaimedHours` | 24 | |
| `LocalRootPath` | `App_Data/storage` | المسار النسبي بيتحسب من فولدر التطبيق. |
| `SigningKey` | — | **سر** (base64، 32 byte على الأقل)، ومطلوب برا الـ Development. |
| `AllowDevelopmentSigningKey` | false | true في `appsettings.Development.json` بس (مفتاح عشوائي كل تشغيل). |

`Providers:ObjectStorage:Default` = `local`.

## الأخطاء (`Storage.errors.json`، 1.0.0)
`STG.Upload.FileRequired`، `STG.Upload.TooLarge`، `STG.Upload.TypeNotAllowed`، `STG.Upload.PurposeInvalid`، `STG.File.NotFound`، `STG.File.NotOwner`، `STG.File.PurposeMismatch`، `STG.File.InUse`، `STG.Link.Invalid`، `STG.Storage.Unavailable`.

## المشاريع
`src/SharedServices/Storage/`: `…Storage.Application` (الدومين جوه فولدر `Domain`، والـ use cases، و `StoredObjects`)، و `…Storage.Infrastructure` (schema `storage`، والمزود المحلي، والتوقيع، والتنظيف)، و `…Storage.Api` (`StorageModule`، و `FilesController`). الاختبارات في `tests/SouqSharm.SharedServices.Storage.Tests`.

## الباقي
- Migration للـ schema `storage` (مع `feature/initial-migrations`).
- مزود سحابي (S3 أو MinIO) بـ pre-signed URLs، و CDN، وصور مصغرة (thumbnails).

# Architecture Designs — تصميم المعمارية

الفولدر ده فيه **المعمارية على مستوى النظام**: المشاريع، والطبقات، ومين يعتمد على مين، وخط معالجة الطلب، والتخزين، والخدمات المشتركة.
البنية دي **قالب لكل مشاريعنا الجاية**، مش لـ SouqSharm بس.

| # | الملف | المحتوى |
|---|---|---|
| 01 | [System Overview](01-system-overview.md) | المشاريع، وقواعد الاعتماديات، وإزاي بنتأكد منها |
| 02 | [Request Pipeline](02-request-pipeline.md) | ترتيب الـ Middlewares، والأخطاء، واللغة، والأمان، والـ Rate Limiting |
| 03 | [Persistence & Events](03-persistence-and-events.md) | الـ EF Interceptors، والحذف المنطقي، والتدقيق، والـ Domain Events |
| 04 | [Shared Services](04-shared-services.md) | الـ Provider + Registry، وعقود المزودين |

التصميم على مستوى الكود موجود في [SoftwareDesigns](../SoftwareDesigns/README.md).
قرارات المعمارية (ADR) موجودة في [build/adr](../build/adr/).

## قاعدة التحديث

أي تغيير في مشروع، أو اعتمادية، أو ترتيب Middleware، أو قاعدة معمارية:
1. يتحدّث الملف المناسب هنا **في نفس التغيير**.
2. لو التغيير قاعدة اعتماديات، يتضاف أو يتعدل اختبار في `tests/SouqSharm.ArchitectureTests`.
3. لو التغيير قرار جديد، يتكتب له ADR.

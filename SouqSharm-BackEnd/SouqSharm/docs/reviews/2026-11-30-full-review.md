# مراجعة شاملة: كود وأركتيكتشر SouqSharm (2026-11-30)

**النطاق:** الـ backend كله (16 مشروع، ~10,000 سطر كود + ~4,000 سطر اختبارات)، والتوثيق تحت `docs/`.
**الطريقة:** قراءة يدوية للأجزاء الحساسة (المصادقة، الجلسات، OTP، الباسورد، الـ persistence، الـ platform) + `kmg.py verify` (طبقات، قواعد كود، أسرار، migrations).
**اللي ماتعملش:** `dotnet build` و `dotnet test` (مفيش `dotnet` في بيئة المراجعة)، ومفيش اختبار اختراق فعلي.
**نتيجة `kmg.py verify`:** 0 أخطاء، تحذير واحد (مفيش migrations).

التصنيف: **حرج** = لازم قبل أي تشغيل حقيقي · **عالي** = قبل الميزات الجاية · **متوسط** · **منخفض**.
كل ملاحظة: النوع (عيب / فجوة / قرار)، المكان، والحل المقترح.

## نقاط قوة (تفضل زي ما هي)
- تصميم المصادقة قوي: ES256 + JWKS + تغيير المفاتيح، refresh tokens بتتخزن hash وبتتغير كل مرة مع كشف إعادة الاستخدام، security stamp، كوكيز `__Host-`/`__Secure-` و CSRF double-submit، رفض الجلسة فورًا عند الخروج.
- الـ Result pattern + كتالوج أخطاء بثلاث لغات، وترجمة أخطاء Postgres (unique / concurrency) لاستثناءات واضحة، والـ unique indexes مفلترة على `is_deleted`.
- `ExecuteInTransactionAsync` مع execution strategy و post-commit actions، والـ interceptors بترتيب ثابت.
- الوقت كله من `IClock`، والطبقات مطابقة للقواعد (اختبارات معمارية + `kmg verify`).
- التوثيق متزامن مع الكود (Controllers / بدون MediatR / IClock).

## حرج

### C1. مفيش EF migrations خالص (فجوة)
`IdentityDbContext` موجود بس مفيش أي migration أو model snapshot، والاختبارات كلها بتستخدم `EnsureCreated`. معناها: مفيش طريقة نشغّل قاعدة إنتاج، ومحدش بيختبر إن الـ migrations نفسها صح.
**الحل:** `InitialIdentity` migration (+ الـ sequence بتاعة رقم المتجر)، واختبار migration smoke: قاعدة جديدة ← `MigrateAsync` ← صفر pending، والاختبارات تستخدم `MigrateAsync` بدل `EnsureCreated`.

### C2. سباق في عداد محاولات الدخول = تخطي الـ lockout (عيب أمني)
`users` ملهاش concurrency token. `LoginHandler` بيقرا `FailedLoginCount` ويزوده ويحفظ: 50 طلب متوازي كلهم بيقروا 0 ويكتبوا 1، فالقفل بعد 5 محاولات مابيحصلش. ونفس المشكلة lost updates لأي تعديل على المستخدم.
**الحل:** `xmin` كـ concurrency token على `users` (Npgsql) مع إعادة المحاولة مرة في الـ login، أو زيادة ذرّية بـ `ExecuteUpdate` (`failed_login_count = failed_login_count + 1`).

### C3. مفيش Forwarded Headers ورا الـ reverse proxy (عيب تشغيل/أمان)
الـ rate limiting والـ IP بتاع الجلسة معتمدين على `RemoteIpAddress`. ورا Nginx أو load balancer كل المستخدمين هيبقوا IP واحد: حد الدخول (5 في الدقيقة) هيتقسم على الناس كلها، فمستخدم واحد يقدر يقفل الدخول على الكل، وسجل الأجهزة هيبقى غلط. ومفيش `UseHttpsRedirection`.
**الحل:** `ForwardedHeadersOptions` بـ `KnownProxies/KnownNetworks` من الإعدادات، و `UseForwardedHeaders()` أول الـ pipeline (قبل الـ rate limiter).

### C4. ميزانية تخمين OTP إعادة تعيين الباسورد مفتوحة (عيب أمني)
5 محاولات لكل كود × 5 أكواد في الساعة لكل حساب، من غير حد يومي ولا قفل تراكمي، والـ rate limit بالـ IP بس. مهاجم موزّع ياخد ~600 تخمين في اليوم لكل حساب، وعلى آلاف الحسابات ده استيلاء فعلي على حسابات.
**الحل:** حد يومي للأكواد لكل حساب/وجهة (مثلًا 10)، وقفل الـ reset بعد 10 محاولات غلط في 24 ساعة مع إيميل تنبيه، وحد rate limit على `reset` و `email/confirm` بالحساب مش بالـ IP بس.

## عالي

### H1. مفيش fallback authorization policy (فجوة، fail-open)
أي Controller جديد من غير `[Authorize]` أو `[AllowAnonymous]` بيبقى مفتوح لأي حد. ده عكس مبدأ fail-closed.
**الحل:** `FallbackPolicy = RequireAuthenticatedUser()`، وكل endpoint عام يتعلّم `[AllowAnonymous]` صراحةً، واختبار معماري يتأكد إن كل action عليه واحد من الاتنين.

### H2. موديول Identity شايل دومينات تجارية (قرار أركتيكتشر)
`Store : User` (سجل تجاري، ضريبي، موقع، لوجو، أنشطة، اعتماد) و `JobSeekerProfile` و عناوين الأفراد كلهم جوه Identity. النتيجة:
- المتجر **هو** حساب الدخول: مينفعش صاحب واحد يمتلك أكتر من متجر، ولا موظفين للمتجر بصلاحيات.
- Identity هيكبر لـ "god module"، وأي تعديل في المتجر يلمس المصادقة.

وده كمان مرتبط بقرارك إن العزل بالـ user id والـ store id.
**الاقتراح (محتاج قرارك قبل ميزات المتاجر):** Identity = حسابات ودخول بس. موديول `Stores` (المتجر + الأعضاء: مالك/موظف + الاعتماد والأنشطة)، وموديول `Jobs` لملف الباحث عن عمل. الربط بالـ `UserId` و `StoreId` عن طريق Contracts.

### H3. طابور الإشعارات في الذاكرة (فجوة)
`ChannelOutgoingMessageQueue` بيضيع الرسائل (أكواد OTP، تنبيه تغيير الباسورد) لو السيرفر وقع أو اتعمله restart. وفيه reader واحد بيعمل retry بتأخير، فرسالة SMTP فاشلة بتعطّل كل اللي وراها.
**الحل:** outbox table في نفس الـ transaction + background worker، مع retry لكل رسالة لوحدها ومن غير ما يوقف الباقي.

### H4. مفيش تنظيف للجداول (فجوة)
`one_time_codes` و `refresh_tokens` و `user_sessions` بتكبر للأبد، والتسجيلات المهجورة بتتمسح بس لو حد حاول يسجل بنفس الإيميل.
**الحل:** hosted job يومي يمسح المنتهي (مثلًا أقدم من 30 يوم) ويقفل التسجيلات المهجورة.

### H5. كاش الجلسات في ذاكرة كل instance (قرار للتوسع)
`CachedSessionValidator` بيكاش 30 ثانية في `IMemoryCache`، و `Forget` بيمسح من الـ instance اللي عليها الطلب بس. مع أكتر من instance، الجلسة الملغاة تفضل شغالة لحد 30 ثانية على الباقي. مقبول دلوقتي، بس لازم يتغير قبل التوسع الأفقي (Redis + pub/sub أو تقصير المدة).

## متوسط
- **M1. الـ lockout بيكشف وجود الحساب وبيسمح بقفله:** رسالة "مقفول" بتظهر للحسابات الموجودة بس، وأي حد يعرف إيميلك يقفلك 15 دقيقة كل شوية. اقتراح: نفس الرسالة للكل + إيميل للمالك، أو تأخير متزايد/CAPTCHA بعد عدد محاولات بدل القفل الصريح.
- **M2. إرسال كود التسجيل بعد الـ commit مش محمي:** لو `OtpService.SendAsync` رمى استثناء، المستخدم بياخد 500 مع إن الحساب اتعمل. الحل: try/catch + log (المستخدم يطلب كود جديد).
- **M3. إعادة تعيين الباسورد في عمليتين حفظ منفصلتين:** التحقق من الكود بيتحفظ، وبعدين تغيير الباسورد. لو الحفظ التاني فشل، الكود اتحرق. الحل: الاتنين جوه `ExecuteInTransactionAsync`.
- **M4. شروط إرسال OTP مش ذرّية:** طلبات متوازية تقدر تتخطى الـ cooldown والحد بالساعة. الحل: advisory lock على الوجهة أو قيد في قاعدة البيانات.
- **M5. أخطاء الـ post-commit actions:** بتطلع للعميل كأن العملية فشلت مع إنها اتحفظت. الحل: تتسجل في log وماتكسرش الرد (أو تتنقل للـ outbox).
- **M6. مفيش حد عام لحجم الطلب:** الـ endpoints اللي من غير `[RequestSizeLimit]` بتاخد لحد 30MB (افتراضي Kestrel). الحل: حد عام صغير (مثلًا 1MB) ويتعلّى في endpoints الرفع بس.
- **M7. `AllowedHosts: "*"`:** لازم يبقى دومين حقيقي في الإنتاج (أي لينك في إيميل بيتبني من الـ Host).
- **M8. الـ rate limit بالـ IP حتى للمستخدم الداخل:** التعليق نفسه بيقول المفروض الـ user id. الحل: partition بالـ `sub` لو موجود.
- **M9. `refresh` عليه الحد العام بس:** يستاهل policy خاصة.

## منخفض
- **L1. الاختبارات المعمارية 3 بس (قواعد الاعتماديات):** زوّد: handlers `internal sealed`، الدومين من غير public setters، الـ controllers مابتلمسش DbContext/Repositories، وكل action عليه `[Authorize]` أو `[AllowAnonymous]`.
- **L2. مفيش CI:** `.github` فيه `copilot-instructions.md` بس (وتعليماته عن Azure مش مرتبطة بالمشروع). الحل: workflow فيه build و test (Testcontainers) و `kmg verify --full`.
- **L3. مفيش observability:** OpenTelemetry (traces + metrics) و sink للـ logs قبل الإنتاج.
- **L4. عقد الـ API:** OpenAPI متاح في Development بس. صدّر ملف OpenAPI وقت البناء عشان الـ Web والموبايل يولّدوا منه الـ clients (الفولدرات لسه فاضية).
- **L5. Login CSRF:** صفحة خارجية تقدر تعمل POST للـ login (من غير كوكيز) وتدخّل الضحية في حساب المهاجم. أثره محدود؛ ممكن رفض الطلبات اللي `Origin` بتاعها مش من القائمة.
- **L6. `/_diag/messages` بيعرض أكواد OTP في Development:** اتأكد إن أي بيئة staging مش شغالة بـ Development.
- **L7. رقم المتجر متسلسل (`SS-104382`):** سهل التخمين؛ تمام طالما مفيش صلاحية بتعتمد عليه.

## حالة التنفيذ (تتحدث مع كل طلب)
| البند | الحالة |
|---|---|
| L2، H4 | 🟡 اتنفذوا 2026-12-02 (فرع `feature/s0-ci-and-cleanup`، [13-maintenance-jobs](../build/13-maintenance-jobs.md)) — Build 21/21 و 392/392 اختبار؛ مستنيين أول تشغيل للـ CI |
| C2، C3، C4، H1، M8 | ✅ اتصلحوا 2026-11-30 (فرع `feature/critical-review-fixes`، 311/311 اختبار) |
| H2 | ✅ قرار: [ADR-0009](../build/adr/0009-store-ownership-and-staff.md) (متجر واحد للمالك دلوقتي، موظفين بعدين) |
| H3 | ✅ اتقفل 2026-11-30 بالـ Outbox الدائم (فرع `feature/notifications-engine`، [10-notifications](../build/10-notifications.md)) |
| H4 | ◐ جزئياً: تنظيف الإشعارات والـ Outbox اتعمل؛ `one_time_codes` و `refresh_tokens` و `user_sessions` لسه |
| C2 (تكملة)، M3، M4 | ✅ 2026-12-01 (فرع `feature/concurrency-platform`، [ADR-0011](../build/adr/0011-concurrency-and-transactions.md)، 390/390): C2 بقى Row lock + إعادة قراءة (الطريقة القديمة كانت بتضيّع عدات تحت هجوم متوازي)؛ M3 Transaction واحدة (ونفس الإصلاح لتأكيد الإيميل)؛ M4 Advisory lock. **ملاحظة جديدة اتصلحت:** التخمين المتوازي لرمز OTP مكانش بيتعد |
| L3 | ✅ 2026-12-01: Serilog + OpenTelemetry + Seq + Audit trail ([11](../build/11-observability-and-audit.md)) |
| C1 | ⏳ بعد دمج `feature/concurrency-platform` (قرار Karim): `dotnet ef migrations add` على جهاز Karim لـ `AccountsDbContext` و `NotificationCenterDbContext` و `AuditDbContext` (الـ Design-time factories جاهزة) |
| الباقي | ⏳ |

## ترتيب التنفيذ المقترح
1. C1 (migrations + smoke test) و C2 (concurrency على users) و C3 (forwarded headers) و H1 (fallback policy): كلهم صغيرين وبيقفلوا مخاطر كبيرة.
2. C4 (حدود OTP) و M2/M3/M4.
3. قرار H2 (فصل Stores/Jobs عن Identity) قبل أي ميزة متاجر جديدة.
4. H3 (outbox) و H4 (cleanup jobs) و L2 (CI) و L1.
5. H5 و L3 قبل التوسع والإنتاج.

كل بند يتنفّذ كـ request منفصل بالسكيل (`fix` أو `update-feature`)، بخطة وموافقة قبل التنفيذ.

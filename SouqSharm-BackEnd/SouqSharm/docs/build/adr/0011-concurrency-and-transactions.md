# ADR-0011 — التزامن والـ Transactions كأداة مشتركة

- **الحالة:** معتمد — 2026-12-01 (Karim: "اختيار الـ row lock بدل +1 مقنع… الـ PBKDF2 قبل القفل… يعيد قراءة المستخدم بعد ما ياخد القفل… الـ 503 للـ lock timeout مناسب… خلّيه في الـ ADR كمخاطرة معروفة… ماتشغلش الـ migrations إلا بعد ما الـ feature ده يتدمج")

## السياق
كل موديول كان بيتعامل مع السباقات بطريقته: Concurrency token يدوي على `users` و `one_time_codes`، و `catch` لاستثناءات التزامن في 4 أماكن، وعدّ المحاولات الغلط كان بيضيع تحت الضغط (C2)، والـ Reset كان على حفظتين (M3)، وحدود الـ OTP مش ذرّية (M4)، والتخمين المتوازي للـ OTP مكانش بيتعد.

## القرار
| الموضوع | الاختيار | السبب |
|---|---|---|
| الافتراضي | Row version على كل Aggregate (`Version` ← `xmin`) من Convention واحدة | مفيش عمود ولا Migration، ومفيش Aggregate ينسى |
| الأخطاء | تحويل واحد في `ModuleDbContext` ← `Result` (GEN.Conflict/Duplicate/Busy أو خطأ الموديول المسجل) | مفيش موديول بيلمس EF exceptions |
| الـ Transaction | `TransactionOptions` (Isolation، Retry محدود بـ Jitter، ConflictError، RollbackOnFailure) | Retry آمن بشرط القراءة جوه الـ delegate، و Side effects بعد الـ Commit بس |
| Row lock | `LockForUpdateAsync(entity)`: `FOR UPDATE` + إعادة قراءة، Timeout 2 ث | لعدّاد الدخول (C2): القاعدة والـ Event والـ Audit تفضل في `User.RecordFailedLogin` |
| Advisory lock | `AcquireAdvisoryLockAsync(key)` على نفس الاتصال والـ Transaction | شرط-ثم-إضافة من غير صف واحد (M4، تخمين الـ OTP) |
| Atomic update | `AtomicUpdateAsync` في الـ Infrastructure | عدادات من غير قواعد Domain |
| Lock timeout | `GEN.Busy` 503 + `Retry-After: 1`، من غير Retry | الطلب يرجع بسرعة بدل ما يستنى |

## مخاطرة معروفة (مقبولة)
مهاجم بيبعت باسوردات غلط كتير على حساب ضحية ممكن يخلي دخول الضحية نفسها يستنى أو ياخد `GEN.Busy` (503) لحظات، لأن الطلبات الغلط على نفس الحساب بتتسلسل على قفل الصف. مقبول دلوقتي لأن الـ Rate limit (بالـ IP/المستخدم) بيحد معدل المهاجم والقفل قصير (2 ث). نراجعه لو ظهر استغلال (مثلاً: حد لكل حساب قبل القفل، أو تقليل مدة الانتظار).

## البدائل اللي اترفضت
- **SQL `+1` لعداد الدخول:** أسرع، بس بيكرر قاعدة القفل في SQL ويعدي على الـ Event والـ Audit.
- **Optimistic + Retry لعداد الدخول (القديم):** تحت هجوم المحاولات بتخلص والعدات بتضيع.
- **Serializable في كل حاجة:** Retries كتير ومفيش داعي للعمليات العادية.
- **Distributed lock (Redis):** مش محتاجينه وإحنا على داتابيز واحدة.

## النتايج
- الـ Migrations الأولى (C1) بتتعمل **بعد** الدمج، على الموديل النهائي؛ الـ Design-time factories جاهزة للـ 3 Contexts.
- الدليل: `docs/build/12-concurrency-and-transactions.md`.

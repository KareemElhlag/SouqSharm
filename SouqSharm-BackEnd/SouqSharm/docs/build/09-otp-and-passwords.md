# 09 — رموز التحقق (OTP) والباسورد

> **الحالة:** ✅ اتنفذ — 2026-11-29 · 11 اختبار Integration على PostgreSQL
>
> **قرار (Karim، 2026-11-29): تأكيد الموبايل مؤجل.** الرقم حالياً بيانات متسجلة في الحساب وبس (ولسه بيتعمل عليه Validation، ولازم يكون Unique، وينفع تعمل بيه Login). مفيش SMS خالص في الوقت الحالي، وكل الرموز بتروح على الإيميل.

## الـ Endpoints

| Method | المسار | الحماية | الوظيفة |
|---|---|---|---|
| POST | `/api/identity/verification/email/send` | `[Authorize]` + `strict` | رمز على **إيميل الحساب** (العميل ميقدرش يختار عنوان تاني) |
| POST | `/api/identity/verification/email/confirm` | `[Authorize]` + `strict` | `{code}` ← `EmailConfirmed` |
| POST | `/api/identity/password/forgot` | Anonymous + `strict` | `{identifier}` (إيميل أو رقم) ← الرمز **على إيميل الحساب**، و**دايماً 202 بنفس الرد** |
| POST | `/api/identity/password/reset` | Anonymous + `strict` | `{identifier, code, newPassword}` ← 204 |
| POST | `/api/identity/password/change` | `[Authorize]` + `strict` | `{currentPassword, newPassword}` ← 204 |
| GET | `/_diag/messages?to=` | Development بس | الرسايل اللي "اتبعتت" (ومعاها الرموز) للفرونت والاختبارات |

**أول ما الحساب يتعمل، رمز تأكيد الإيميل بيتبعت لوحده** (بعد الـ Commit، في الخلفية). الـ `email/send` بيتستخدم بس لإعادة الإرسال، وبيلتزم بفترة الانتظار (60 ثانية من رمز التسجيل).

بعد تأكيد الإيميل، اعمل Refresh للتوكن عشان `verified` تبقى `true`، وده بيفتح `AuthPolicies.Verified`.

## الرمز (`OneTimeCode`)

| القاعدة | القيمة |
|---|---|
| الطول | 6 أرقام، بـ `RandomNumberGenerator` |
| الصلاحية | 10 دقايق، ويتستخدم مرة واحدة |
| التخزين | HMAC-SHA256(pepper, `purpose\|destination\|code`). الـ pepper سر في السيرفر، فتسريب قاعدة البيانات ميكشفش الرموز (المليون احتمال يتجربوا في ثانية لو الـ Hash عادي) |
| الغرض | الرمز مربوط بغرضه (تأكيد إيميل، تأكيد رقم، استرجاع باسورد) وبالعنوان. رمز التأكيد مينفعش لاسترجاع الباسورد |
| رمز واحد شغال | لما يطلع رمز جديد، اللي قبله بيتلغي |
| المحاولات | 5 محاولات غلط والرمز بيموت (`ID.Otp.TooManyAttempts`)، وبعد كده لازم رمز جديد |
| محاولات في نفس اللحظة | التحقق تحت **Advisory lock** لكل حساب وغرض: التخمينات بتمشي واحدة واحدة، فكل تخمين بيتعد (قبل كده التخمين اللي بيخسر السباق مكانش بيتعد) والرمز بيموت بعد 5 بالظبط |
| إرسال في نفس اللحظة (M4) | الـ cooldown والحدود والإضافة تحت **Advisory lock** لكل عنوان وغرض: 20 طلب في نفس اللحظة ← رمز واحد. الرسالة بتتحط في الطابور بعد الـ Commit |
| إعادة الإرسال | 60 ثانية بين كل رمز ورمز لنفس العنوان (`ID.Otp.TooSoon {seconds}`)، وأقصى 5 في الساعة و **10 في اليوم** لنفس العنوان والغرض (`ID.Otp.LimitReached`؛ في الـ Forgot الرد بيفضل 202) |
| ميزانية التخمين | أقصى **10 محاولات غلط في 24 ساعة** لكل حساب وغرض (على كل الرموز). بعدها أي رمز، حتى الصح، بياخد نفس الرد `ID.Otp.Invalid`. قبل كده كان المهاجم يقدر ~600 تخمين في اليوم |
| الأخطاء | رمز غلط أو منتهي أو مستخدم أو مش موجود ← نفس الرد: `ID.Otp.Invalid` |

## استرجاع الباسورد

```mermaid
sequenceDiagram
    participant U as User
    participant A as API
    participant Q as Message queue
    U->>A: forgot {identifier}
    A->>A: الحساب موجود وشغال؟ (الرد ثابت في الحالتين)
    A->>Q: الرمز ← إيميل الحساب (سواء كتب الإيميل أو الرقم)
    A-->>U: 202 "لو فيه حساب، اتبعتله رمز"
    U->>A: reset {identifier, code, newPassword}
    A->>A: سياسة الباسورد أولاً (من غير ما الرمز يتحرق)
    A->>A: Transaction واحدة (M3): التحقق من الرمز + باسورد جديد + SecurityStamp جديد + فك القفل + الإيميل بقى متأكد + كل الـ Sessions بتتقفل
    A->>Q: إيميل "تم تغيير كلمة المرور"
    A-->>U: 204
```
- **مفيش كشف للحسابات:** forgot بيرجع نفس الرد لأي حاجة، ولو الحساب في فترة الانتظار برضه مبيبانش. و reset لحساب مش موجود بيرجع نفس رد الرمز الغلط.
- الرمز بيروح **لإيميل الحساب المتسجل** بس، والعميل ميقدرش يحدد عنوان، حتى لو كتب رقم الموبايل.
- لو الحساب كان مقفول (Lockout) بسبب حد بيخمن الباسورد، الـ Reset بيفك القفل عشان صاحب الحساب الحقيقي ميفضلش محبوس.
- **M3:** الرمز والباسورد والـ Sessions بيتعملهم Commit مع بعض؛ لو أي خطوة بعد التحقق فشلت، الرمز بيفضل صالح والباسورد القديم زي ما هو. الرمز الغلط بيتعد ويتحفظ حتى والرد فشل (`RollbackOnFailure = false`). نفس الشيء في تأكيد الإيميل.

## تغيير الباسورد (للمستخدم المسجل)
- الباسورد الحالي لو غلط بيتحسب في الـ Lockout، فلو حد سرق Session ميقدرش يخمن الباسورد.
- الجديد لازم يختلف عن الحالي (`ID.Password.SameAsCurrent`) ويعدي `PasswordPolicy`.
- **الجهاز ده بيفضل مسجل** (`AdoptSecurityStamp`)، و**كل الأجهزة التانية بتخرج** فوراً.
- بيتبعت إيميل "تم تغيير كلمة المرور".

## الرسايل
- النصوص بلغة المستخدم (ar/en/ru)، والإيميل HTML بالاتجاه الصح (RTL للعربي) + نسخة Text.
- (جاهز للمستقبل) قالب الـ SMS بالـ 3 لغات، وآخر سطر فيه `@souqsharm.com #123456` عشان الملء التلقائي (WebOTP). مش بيتبعت دلوقتي.
- الإرسال **في الخلفية** من خلال الـ Outbox الدائم (`IOutgoingMessageQueue` ← `OutboxDispatcher`، [10](10-notifications.md)): الرسالة متعلّمة إنها سر (الكود بيتمسح من الجدول بعد الإرسال) ولها وقت انتهاء = مدة الكود. الطلب مبيستناش الـ Provider ولا بيفشل بسببه.
- رسالة "تم تغيير كلمة المرور" بقت قالب `ID.Password.Changed` (In-App + Email) من خلال `INotificationService`.
- الـ Logs مفيهاش نص الرسالة، والمستلم متخبي جزء منه (`mo***@example.com` و `+2010*****567`).

## الـ Providers (`SouqSharm.SharedServices.Notifications`)

| الإعداد | الـ Provider |
|---|---|
| `Notifications:UseDevelopmentSenders: true` (Development) | `log` للإيميل والـ SMS: بيكتب في الـ Console وفي `/_diag/messages` |
| `Notifications:Smtp:Host` موجود | `smtp` للإيميل (أي SMTP: Microsoft 365 أو Google Workspace أو Amazon SES أو Mailgun) |
| SMS | **اختياري دلوقتي** (تأكيد الموبايل مؤجل). لما نشغله: Class بتطبق `ISmsSender` + `AddProvider<ISmsSender, …>()` |

**لو مفيش Provider للإيميل، التشغيل بيوقف** (`OutboxDispatcher`)، أحسن من إن الرموز تضيع من غير ما حد ياخد باله. ولو اتبعتت رسالة SMS ومفيش Provider، بتفشل لحد ما تبقى `Dead` في الـ Outbox.

## الإعدادات

```json
"Identity": { "Otp": { "CodeLength": 6, "LifetimeMinutes": 10, "MaxAttempts": 5, "ResendCooldownSeconds": 60,
                        "MaxCodesPerHour": 5, "MaxCodesPerDay": 10, "MaxFailedVerificationsPerDay": 10, "WebOtpDomain": "souqsharm.com", "Pepper": "<base64 ≥ 32 bytes من الـ Secrets>" } },
"Notifications": { "UseDevelopmentSenders": false,
                   "Smtp": { "Host": "smtp.example.com", "Port": 587, "EnableSsl": true, "UserName": "…", "Password": "<secret>",
                             "FromAddress": "no-reply@souqsharm.com", "FromName": "SouqSharm" } }
```
- **الـ Pepper:** `openssl rand -base64 32`. في الـ Development لو مش موجود، بيتعمل واحد مؤقت. في الإنتاج لو مش موجود أو أقل من 32 bytes، **التشغيل بيوقف**.

## الجدول `one_time_codes`
id، و user_id، و purpose، و channel، و destination، و code_hash، و created_at_utc، و expires_at_utc، و failed_attempts (concurrency)، و consumed_at_utc (concurrency)، و invalidated_at_utc.
**Migration:** `dotnet ef migrations add OneTimeCodes --project src/Modules/Identity/SouqSharm.Identity.Infrastructure --output-dir Persistence/Migrations`

## مؤجل
- **تأكيد الموبايل بالـ SMS.** الدومين جاهز (`OtpPurpose.PhoneVerification`، و `ConfirmPhone`، وقوالب الـ SMS)، والناقص: Endpoints + Provider + الـ Reset بالـ SMS.
- تغيير الإيميل أو الرقم (رمز على العنوان الجديد + إشعار على القديم).
- WhatsApp كقناة للرموز (أرخص من SMS في مصر)، والعقد `IWhatsAppSender` جاهز.
- Outbox دائم للرسايل بدل الذاكرة.
- Job لتنظيف الرموز القديمة.

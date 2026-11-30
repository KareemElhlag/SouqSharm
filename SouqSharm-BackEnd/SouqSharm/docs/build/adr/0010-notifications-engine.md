# ADR-0010 — محرك الإشعارات المشترك (NotificationCenter)

- **الحالة:** معتمد — 2026-11-30 (Karim: "موافق بس تحت src/SharedServices"؛ القنوات: In-App؛ القوالب: ملفات مع الكود)

## السياق
الإيميلات كانت بتتبعت من طابور في الذاكرة (بتضيع لو السيرفر وقع، ورسالة فاشلة بتعطّل اللي وراها: ملاحظة H3)، ومفيش إشعارات داخل التطبيق، وكل موديول كان هيكتب رسايله بنفسه.

## القرار
| الموضوع | الاختيار | السبب |
|---|---|---|
| المكان | `src/SharedServices/NotificationCenter` بأربع طبقات (Domain/Application/Infrastructure/Api) | خدمة مشتركة، وبنفس شكل الموديولز؛ ومشروع `SharedServices.Notifications` ممنوع عليه EF فيفضل للمزودين |
| العقد | `INotificationService` و `IOutgoingMessageQueue` و `INotificationRecipientDirectory` في `SharedServices.Contracts` | الموديولز مبتعرفش المحرك ولا المزودين؛ والمحرك مبيعرفش Identity |
| الطابور | Outbox في PostgreSQL + Dispatcher بـ `FOR UPDATE SKIP LOCKED` | دائم، وآمن مع أكتر من نسخة، ومن غير Message broker دلوقتي |
| الأسرار | تتمسح من الـ Outbox في أي حالة نهائية، ولها وقت انتهاء | كود OTP ميتخزنش أكتر من اللازم ولا يتبعت بعد ما يموت |
| القوالب | ملفات `*.notifications.json` بالتلات لغات، بتتراجع وقت التشغيل | بسيط ومتراجع في الـ Review؛ قاعدة البيانات بعدين |
| التسليم | at-least-once | أحسن من الضياع؛ التكرار نادر (crash بين الإرسال والحفظ) |

## البدائل اللي اترفضت
- موديول تحت `src/Modules`: نفس التصميم، بس Karim فضّل مكانه تحت SharedServices.
- RabbitMQ/Hangfire دلوقتي: تشغيل إضافي من غير حاجة؛ الـ Outbox يكفي للحجم الحالي.
- الإرسال جوه نفس transaction الموديول: كل موديول ليه DbContext؛ المحرك بيتنادى بعد الحفظ.

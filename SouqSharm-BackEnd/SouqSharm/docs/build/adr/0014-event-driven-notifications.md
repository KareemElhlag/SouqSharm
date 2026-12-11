# ADR-0014 — إشعارات البيزنس عبر Domain Events

- **الحالة:** معتمد — 2026-12-11 (KaRim: المرحلة 1 من مهمة إشعارات SouqSharm بالإيفنتس + SignalR؛ SignalR اتنفذت في المرحلة 2 — ADR-0015)

## السياق
بعد ADR-0013 (Transactional Outbox موثوق، At-Least-Once، `domain_event_processed` للـ Idempotency) كان صفر مستهلكي بيزنس، وكل الإشعارات نداءات صريحة من الـ Command Handlers جوه ترانزاكشن القرار (أو بعد الـ Commit في تنبيه تغيير كلمة السر). الجرد من الكود: 21 قالبًا (18 InApp بس، و3 ‏InApp+Email: `BKB.Booking.Requested` و`BKB.Booking.StatusChanged` و`ID.Password.Changed`)، و45 نوع Domain Event. 16 إيفنت منهم ليهم سلوك إشعار موجود فعلًا، ورفض العرض (`ProductOffer.Reject`) كان بيبعت إشعار صريح من غير ما يرفع إيفنت أصلًا، وباقي 29 إيفنت مالوش قالب ولا سلوك إشعار.

## القرار
| الموضوع | الاختيار | السبب |
|---|---|---|
| مكان المستهلك | `IDomainEventHandler<T>` في Application بتاع موديول صاحب الإيفنت، واحد لكل إيفنت بيبلّغ (17 مستهلك) | NotificationCenter ممنوع يعتمد على موديول بيزنس (Architecture Tests)؛ التسجيل تلقائي بالـ Assembly Scanning الموجود |
| الـ Idempotency | `INotificationService.NotifyOnceAsync(request, consumer, eventId)`: الإشعار وصف `domain_event_processed` بيتحفظوا في SaveChanges واحد من سياق NotificationCenter | الـ Dispatcher شغال جوه ترانزاكشن Platform ويمتلك الـ Ambient؛ حفظ NotificationCenter بينضم لها، فالإشعار وسجل المعالجة وعلامة التسليم بيـ Commitوا أو يتراجعوا معًا. `MarkProcessed` من UoW الموديول كان هيعمل Commit منفصل ويفتح نافذة فقدان. إعادة التسليم = لا إشعار مكرر |
| النقل | كل النداءات الصريحة اتشالت من الـ Handlers؛ المستهلك بيبعت نفس القالب والباراميترز والقناة لنفس المستلم | مفيش إشعار مزدوج؛ القرار بيـ Commit من غير ما يستنى الإشعار، والإشعار بيوصله الـ Worker (Poll ثانيتين) |
| بيانات ناقصة | المستلم/الباراميترز بتتجاب وقت التسليم من الـ Aggregate أو Contracts (`IStoreDirectory`)؛ السبب/الرقم/الحالة من الإيفنت نفسه | مفيش كسر حدود موديولز. الاستثناءات اللي الحالة الحالية ما تميّزهاش اتوسعت في الإيفنت: `StoreOwnerUnlinked.ReplacedByTransfer` (النقل يبلّغ المالك السابق، فك الارتباط العادي صامت)، `BookingStatusChanged.ActorId` (حركة الفريق تبلّغ، إلغاء العميل وانتهاء المهلة صامتين)، وإيفنت جديد `ProductOfferRejected` |
| اللي فضل صريح | أكواد OTP (تأكيد إيميل، إعادة تعيين كلمة سر) عبر `IOutgoingMessageQueue` بعد الـ Commit زي ما هي | أسرار قصيرة العمر ومعاملة مباشرة؛ ما ينفعش تبقى Domain Event محفوظ في Outbox. تنبيه «اتغيرت كلمة السر» نفسه (من غير سر) اتنقل لإيفنت `PasswordChanged` |
| إيفنتس من غير إشعار | 29 إيفنت فضلوا من غير مستهلك | مالهمش قالب ولا سلوك موجود؛ اختراع إشعارات جديدة قرار بيزنس منفصل (أبرز فجوة: `BookableApproved/Rejected` على عكس المنتج/العرض/المتجر) |

## جدول الجرد (Event ← المستلم ← القناة ← مصدر القرار من الكود)
القنوات من ملفات `*.notifications.json`: الكل InApp، و`BookingRequested` و`BookingStatusChanged` و`PasswordChanged` عليهم Email كمان (`BookingHeld`/`BookingResumed` InApp بس).

| الإيفنت | المستلم | القالب | مصدر القرار |
|---|---|---|---|
| `StoreOwnerLinked` | المالك الجديد (`UserId` في الإيفنت) | `STR.Store.OwnerLinked` | `StoreNotices.OwnerLinkedAsync` في Link/Transfer |
| `StoreOwnerUnlinked` | المالك السابق، عند النقل فقط | `STR.Store.OwnerRemoved` | `OwnerRemovedAsync` في Transfer بس؛ Unlink صامت |
| `StoreSuspended` | مالك المتجر | `STR.Store.Suspended` ‏{number, reason} | `SuspendedAsync` في Suspend وSuspend-with-owner |
| `StoreRestored` | مالك المتجر | `STR.Store.Restored` | `RestoredAsync` في Restore وRestore-with-owner |
| `StoreProfileEditApproved` | مالك المتجر | `STR.Profile.Approved` | ApproveStoreProfileHandler |
| `StoreProfileEditRejected` | مالك المتجر | `STR.Profile.Rejected` ‏{reason} | RejectStoreProfileHandler |
| `StoreMediaApproved` | مالك المتجر | `STR.Media.Approved` ‏{role} | ApproveStoreMediaHandler |
| `StoreMediaRejected` | مالك المتجر | `STR.Media.Rejected` ‏{role, reason} | RejectStoreMediaHandler |
| `ProductApproved` | مالك متجر المنتج (Contracts) | `LST.Product.Approved` ‏{name} | ApproveProductHandler |
| `ProductRejected` | مالك متجر المنتج | `LST.Product.Rejected` ‏{name, reason} | RejectProductHandler |
| `ProductOfferApproved` | مالك متجر العرض | `LST.Offer.Approved` ‏{name} | ApproveOfferHandler |
| `ProductOfferRejected` (جديد) | مالك متجر العرض | `LST.Offer.Rejected` ‏{name, reason} | RejectOfferHandler كان بيبعت من غير إيفنت |
| `PasswordChanged` | صاحب الحساب | `ID.Password.Changed` ‏{time}، InApp+Email | `OtpService.NotifyPasswordChangedAsync` بعد Change/Reset |
| `OrderRequested` | مالك المتجر (Contracts) | `COM.Order.Requested` ‏{number} | CheckoutHandler لكل طلب |
| `OrderStatusChanged` | العميل | `COM.Order.StatusChanged`، و`OrderHeld` عند `To=OnHold`، و`OrderResumed` عند `From=OnHold` | ChangeOrderStatus + ExpireStaleOrders + OrderHolds |
| `BookingRequested` | مالك المتجر (Contracts) | `BKB.Booking.Requested` ‏{number, name}، InApp+Email | RequestBookingHandler |
| `BookingStatusChanged` | العميل، لحركة الفريق بس | `BKB.Booking.StatusChanged`، و`BookingHeld`/`BookingResumed` للتعليق/الإفراج | ChangeBookingStatus + BookingHolds؛ إلغاء العميل والانتهاء صامتين |

من غير إشعار (29): Identity ‏`UserLockedOut, UserSuspended, UserReactivated, UserClosed, SessionStarted, SessionRevoked, MerchantRegistered, IndividualRegistered, JobSeekerProfileCreated`؛ Stores ‏`StoreCreated, StoreActivated, StoreClosed, StoreCapabilitiesChanged, StoreCategoryChanged, StoreCurrencyChanged, StoreAddressVisibilityChanged, StoreProfileEditSubmitted`؛ Listings ‏`ProductCreated, ProductSubmittedForReview, ProductArchived, ProductStockChanged, ProductOfferCancelled`؛ Bookables ‏`BookableSubmittedForReview, BookableApproved, BookableRejected, BookableArchived`؛ Reviews ‏`ReviewWritten, ReviewEdited, ReviewRemoved`. السبب واحد: مفيش قالب ولا نداء صريح في الكود الحالي (`SessionRevoked` لسه من غير إشعار، لكن بقى له مستهلك إنفاذ بيقطع اتصالات SignalR الحية بتاعة الجلسة الملغية — ADR-0015)؛ إشعارات «للفريق» (SubmittedForReview) مالهاش مستلم أصلًا في النموذج الحالي.

## حدود الضمان (مقصودة وموثقة)
- الإشعار بيظهر بعد الـ Commit بزمن Poll الـ Worker (ثانيتين افتراضيًا) بدل فوري جوه الـ Request؛ ده تمن فك الارتباط والموثوقية.
- المستلم والباراميترز الوصفية (اسم منتج/حجز، مالك حالي) بتتقرا وقت التسليم؛ لو المالك اتغير بين القرار والتسليم (نافذة ثواني) الإشعار بيروح للمالك الحالي، وهو صاحب المصلحة في حالة المتجر. الأرقام والأسباب والحالات من الإيفنت نفسه وما بتتغيرش.
- **النشر:** لازم صفوف `domain_event_outbox` الـ Pending تتصفى قبل نشر الكود ده؛ إيفنت قديم اتبلّغ صريح قبل النشر ولسه Pending هيتبلّغ تاني من المستهلك الجديد. في التشغيل الطبيعي الـ Worker بيصفّي كل ثانيتين.
- فشل المستلم (حساب محذوف) بيتم تخطيه زي السلوك الصريح، والـ Dispatcher بيسجل التسليم؛ قالب غير معروف Exception وبيعاد لحد `Dead`.
- الرجوع بالكود بس آمن: مفيش Migration جديدة؛ صفوف `domain_event_processed` بتاعة المستهلكين دول بتبقى بلا أثر.

## بدائل مرفوضة
- **المستهلكون في NotificationCenter:** بيكسر قاعدة «المحرك ما يعتمدش على موديول بيزنس» وبيجمع معرفة كل الموديولز في مكان واحد.
- **`MarkProcessed` من UoW كل موديول:** Commit منفصل عن حفظ الإشعار (اللي بينضم لترانزاكشن الـ Dispatcher) = نافذة فقدان صامت.
- **إشعارات جديدة للإيفنتس الصامتة:** تغيير سلوك بيزنس مش نقل؛ محتاج قرار وقوالب وترجمات لوحده.

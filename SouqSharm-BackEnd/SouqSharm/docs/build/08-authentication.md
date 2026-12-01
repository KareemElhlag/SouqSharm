# 08 — تسجيل الدخول والتوكنز والـ Sessions

> **الحالة:** ✅ اتنفذ — 2026-11-29 · 19 اختبار Integration على PostgreSQL · القرار: [ADR-0008](adr/0008-tokens-and-sessions.md)

## الـ Endpoints (Controllers)

| Method | المسار | الحماية | الوظيفة |
|---|---|---|---|
| POST | `/api/identity/auth/login` | Anonymous، و `strict` (5 في الدقيقة لكل عميل) | `{identifier, password, clientType: "web"\|"mobile", deviceName?}` |
| POST | `/api/identity/auth/refresh` | Anonymous (التوكن هو الإثبات) | الموبايل `{refreshToken}`، والويب من غير Body (بالكوكي + CSRF) |
| POST | `/api/identity/auth/logout` | `[Authorize]` | ينهي الـ Session دي |
| POST | `/api/identity/auth/logout-all` | `[Authorize]` | ينهي كل الأجهزة |
| GET | `/api/identity/sessions` | `[Authorize]` | الأجهزة اللي فاتحة، ومعاها `isCurrent` |
| DELETE | `/api/identity/sessions/{id}` | `[Authorize]` | ينهي جهاز معين (جهاز مستخدم تاني بيرجع 404) |
| GET | `/api/identity/me` | `[Authorize]` | الحساب الحالي |
| GET | `/.well-known/jwks.json` | عام، Cache ساعة | المفاتيح العامة |
| GET | `/.well-known/openid-configuration` | عام | issuer و jwks_uri والـ Claims |

## الـ Access token (JWT)

```
Header:  { "alg": "ES256", "typ": "at+jwt", "kid": "2026-11-a" }
Payload: { "iss", "aud", "sub": userId, "sid": sessionId, "jti", "iat", "nbf", "exp" (+15 min),
           "auth_time", "amr": ["pwd"], "account_type": "individual"|"store", "store_number"?, "verified", "lang" }
```
- مفيش إيميل ولا موبايل جوه التوكن، لأن أي حد معاه التوكن يقدر يقراه.
- **التحقق:** ES256 بس، و `typ` لازم يكون `at+jwt`، و `kid` لازم يكون معروف، والـ iss والـ aud والمدة بفرق 30 ثانية، والتوقيع إلزامي، و `MapInboundClaims=false`، وبعد كده **الـ Session لازم تكون شغالة** (`ISessionValidator` مع Cache لمدة 30 ثانية).
- التوكن بييجي من هيدر `Authorization: Bearer` (وده ليه الأولوية) أو من كوكي `__Host-ss_at`.

## الـ Refresh token والـ Session

```mermaid
sequenceDiagram
    participant C as Client
    participant A as AuthController
    participant DB as identity.*
    C->>A: login
    A->>DB: user_sessions (sid, security_stamp, expires=+90d) + refresh_tokens (sha256, +30d)
    A-->>C: access (15m) + refresh
    C->>A: refresh(R1)
    A->>DB: R1.used_at = now (WHERE used_at IS NULL) + R2
    A-->>C: access + R2
    C->>A: refresh(R1) مرة تانية
    A->>DB: session.revoked (RefreshTokenReused)
    A-->>C: 401 ID.Auth.RefreshTokenReused (و R2 كمان بقى ميت)
```

| الحالة | الرد |
|---|---|
| توكن مش معروف | 401 `ID.Auth.InvalidRefreshToken` |
| توكن اتستخدم من أقل من 30 ثانية (تابين مع بعض) | 409 `ID.Auth.RefreshTokenAlreadyUsed`، ومفيش حاجة بتتلغي |
| توكن اتستخدم من بدري (مسروق) | الـ Session بتتلغي + 401 `ID.Auth.RefreshTokenReused` |
| طلبين في نفس اللحظة بتوكن لسه مااتستخدمش | الـ Concurrency token على `used_at` بيخلي واحد بس يكسب، والتاني ياخد 409 |
| الـ Session خلصت (90 يوم) / الـ Refresh انتهى (30 يوم من غير استخدام) / الباسورد اتغير / الحساب اتوقف | الـ Session بتتلغي + 401 `ID.Auth.SessionExpired` |
| أكتر من 10 أجهزة | أقدم Session (آخر استخدام) بتتقفل |

## Login

1. `identifier` فيه `@` يبقى إيميل، وغير كده رقم موبايل (أي صيغة، والافتراضي مصر).
2. حساب مش موجود **أو** باسورد غلط: نفس الرد `401 ID.User.InvalidCredentials` وفي نفس الوقت تقريباً (فيه Hash وهمي).
3. حساب مقفول: `403 ID.User.LockedOut` **قبل** ما الباسورد يتراجع. القفل بيحصل بعد 5 محاولات غلط ولمدة 15 دقيقة.
   العداد محمي من الطلبات المتوازية (C2، [12](12-concurrency-and-transactions.md)): الـ PBKDF2 بيتحسب الأول من غير قفل، وبعدين `FailedLogins` بياخد **Row lock** على صف المستخدم ويعيد قراءته؛ لو اتقفل من طلب موازي مبيعدّش تاني (`identity.login.refused_locked`). كل محاولة غلط بتتعد مرة واحدة والقفل بيحصل مرة واحدة. لو القفل ماتاخدش في ثانيتين: `503 GEN.Busy` (مخاطرة معروفة في ADR-0011).
   نجاح الدخول عليه Row version: لو طلب موازي قفل الحساب بعد ما قريناه، الحفظ بيتعارض والـ Retry بيعيد القراءة ويرفض، فالباسورد الصح عمره ما يلغي قفل حصل.
4. موقوف أو مقفول نهائي: بيبان بس بعد باسورد صح.
5. لو الـ Hash قديم بيتحدث (`UpgradePasswordHash`) من غير ما الـ SecurityStamp يتغير.

## الويب: الكوكيز و CSRF

| الكوكي | الخصائص | المحتوى |
|---|---|---|
| `__Host-ss_at` | HttpOnly، و Secure، و SameSite=Strict، و Path=/ | Access token |
| `__Secure-ss_rt` | HttpOnly، و Secure، و SameSite=Strict، و Path=/api/identity/auth | Refresh token |
| `__Host-ss_csrf` | Secure، و SameSite=Strict، و Path=/ (**مش** HttpOnly) | CSRF token |

- رد الويب **مفيهوش توكنز خالص**، ومعاه `Cache-Control: no-store`.
- أي طلب POST أو PUT أو PATCH أو DELETE جاي بكوكيزنا ومن غير Bearer، لازم يبعت `X-CSRF-Token` بنفس قيمة كوكي الـ csrf (`CsrfFilter`، والمقارنة Constant-time). غير كده بيرجع 403 `ID.Auth.CsrfTokenInvalid`.
- Logout بيمسح الكوكيز. ولو الـ Refresh فشل من الكوكي، بيمسحهم برضه.
- **الفرونت:** `fetch(url, { credentials: "include", headers: { "X-CSRF-Token": readCookie("__Host-ss_csrf") } })`. الفرونت والـ API لازم يبقوا same-site (مثلاً `app.souqsharm.com` و `api.souqsharm.com`) والـ Origin لازم يكون متسجل في `Platform:Cors:AllowedOrigins` (الـ CORS بقى بيسمح بالـ Credentials).

## Policies و ICurrentUser
- **Fail-closed:** فيه `FallbackPolicy` = مستخدم داخل. أي Endpoint من غير `[Authorize]` أو `[AllowAnonymous]` بيطلب تسجيل دخول، والاختبار المعماري `ControllerSecurityTests` بيتأكد إن كل Action كاتب واحدة منهم صراحة. الـ Health و الجذر `/` و OpenAPI (Development) و الـ Diagnostics مفتوحين صراحة. طلب مجهول لمسار مش موجود بيرجع 401 (مايبانش إيه المسارات الموجودة)، والمستخدم الداخل بياخد 404.
- **Rate limiting:** المستخدم الداخل له حصته (`user:<sub>`)، والمجهول بالـ IP (اللي بييجي صح من البروكسي الموثوق، شوف `04-hosting-config.md`).
- `[Authorize(Policy = AuthPolicies.Individual)]` و `AuthPolicies.Store` و `AuthPolicies.Verified` (لأي حاجة فيها فلوس).
- `ICurrentUser` (UserId و PreferredLanguage) و `ICurrentBusiness` (الاستور = الحساب) بيقروا من الـ Claims (`ClaimsCurrentUser` في Api.Shared). رسايل الأخطاء بتطلع بلغة المستخدم المسجل.

## الإعدادات

```json
"Identity": {
  "Auth": { "Issuer": "https://api.souqsharm.com", "Audience": "souqsharm-api", "AccessTokenMinutes": 15,
            "RefreshTokenDays": 30, "SessionMaxDays": 90, "RefreshReuseGraceSeconds": 30, "MaxActiveSessions": 10 },
  "Jwt":  { "SigningKeys": [ { "KeyId": "2026-11-a", "Active": true, "PrivateKeyPem": "<من الـ Secrets>" } ],
            "AllowDevelopmentKey": false }
}
```
- **في الـ Development:** `AllowDevelopmentKey: true`، يعني مفتاح مؤقت بيتعمل مع كل تشغيل (التوكنز بتقع لما تعمل Restart).
- **في الإنتاج:** المفتاح الخاص بييجي من Environment variable أو Secret store، وعمره ما يتحط في appsettings. ولو مفيش مفتاح، **التشغيل بيوقف**.
- **عمل مفتاح:** `openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out key.pem`
- **تغيير المفتاح:** ضيف المفتاح الجديد `Active: true`، وخلّي القديم `Active: false` (و `PublicKeyPem` بيكفي) لمدة ربع ساعة على الأقل، وبعدين شيله.
- **ورا Proxy:** فعّل `ForwardedHeaders` عشان IP الجهاز اللي بيتسجل في الـ Session يبقى صح.

## الجداول
- `user_sessions`: id، و user_id، و client_type، و device_name، و user_agent، و ip_address، و security_stamp، و authenticated_at_utc، و last_seen_at_utc، و expires_at_utc، و revoked_at_utc، و revoke_reason
- `refresh_tokens`: id، و session_id، و token_hash (unique)، و issued_at_utc، و expires_at_utc، و used_at_utc (concurrency)، و replaced_by_token_id
- **Migration:** `dotnet ef migrations add Authentication --project src/Modules/Identity/SouqSharm.Identity.Infrastructure --output-dir Persistence/Migrations`

## مؤجل
- OTP لتأكيد الإيميل والموبايل (بعده `verified` بقى بيتغير) ونسيت الباسورد.
- Job بيمسح الـ refresh_tokens القديمة (لما الـ Session تتلغي أو تخلص).
- Redis بدل الـ Memory cache لما يبقى عندنا أكتر من سيرفر.
- 2FA، و `amr: ["pwd","otp"]`.

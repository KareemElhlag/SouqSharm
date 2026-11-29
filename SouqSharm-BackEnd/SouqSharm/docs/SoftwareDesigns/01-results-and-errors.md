# 01 — Results & Errors

> القرار: [ADR-0003](../build/adr/0003-result-pattern.md) · التصميم الكامل للكتالوج: [05-error-catalog](../build/05-error-catalog.md)

## القاعدة

| الحالة | الأداة |
|---|---|
| فشل **متوقع** (Validation، مش موجود، تعارض، صلاحية) | `Result` / `Result<T>` بـ `Error` |
| غلط برمجي أو مشكلة في البنية التحتية | Exception، والـ Global handler بيرجّع `GEN.Unexpected` |

## `Error` = مفتاح، مش رسالة

```csharp
new Error(SharedKernelErrorCodes.Money.Negative)                              // من غير متغيرات
new Error(SharedKernelErrorCodes.Currency.NotSupported, ("code", "XYZ"))      // بمتغيرات
MoneyErrors.Negative.ForField("price.amount")                                 // مربوط بحقل
```

- **ممنوع** يتكتب نص رسالة في الكود. الرسايل بالتلات لغات موجودة في `*.errors.json`.
- كل موديول عنده كلاس مفاتيح واحد (`<Module>ErrorCodes`)، وكلاس أخطاء لكل كيان (`MoneyErrors`) بيبني الـ `Error`.
- الاختبارات بتتأكد إن الكود والكتالوج متطابقين في الاتجاهين.

## تركيب العمليات (Railway)

| الدالة | الاستخدام |
|---|---|
| `Map` | تحويل القيمة لو النتيجة ناجحة |
| `Bind` / `BindAsync` | خطوة تانية ممكن هي كمان تفشل |
| `Tap` | تأثير جانبي (Log أو Event) من غير ما القيمة تتغير |
| `Ensure` | شرط إضافي، ولو مش متحقق يرجع `Error` |
| `Result.Combine(...)` | يجمع نتايج كتير: خطأ واحد، أو `ValidationError` فيه كل الأخطاء |

```csharp
var price = Currency.FromCode(request.Currency)
    .Bind(currency => Money.Create(request.Amount, currency))
    .Ensure(money => money.Amount <= 1_000_000, PriceErrors.TooHigh);

return FromResult(price, money => Ok(PriceResponse.From(money)));   // داخل Controller
```
أول فشل بيعدي لآخر السلسلة من غير ما الخطوات اللي بعده تتنفذ.

## إضافة خطأ جديد

1. في `<Module>.errors.json`: المفتاح، والنوع، والـ HTTP Status، والتلات لغات، والـ `parameters`.
2. في `<Module>ErrorCodes`: ثابت بنفس المفتاح.
3. في `<Entity>Errors`: دالة بتبني الـ `Error` بالمتغيرات.
4. الاختبارات تنجح، وإلا الكتالوج مش مطابق.

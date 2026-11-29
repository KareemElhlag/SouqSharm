# ADR-0003 — Result Pattern للأخطاء المتوقعة

- **الحالة:** مقبول · **التاريخ:** 2026-11-27

## القرار
- الأخطاء **المتوقعة** (Validation، NotFound، Conflict، صلاحيات) ترجع كـ `Result` / `Result<T>` مع `Error` له `Code` ثابت.
- الـ **Exceptions** للأخطاء البرمجية ومشاكل البنية التحتية بس.
- الكود بيرجّع **مفتاح** بس؛ النص والنوع والـ HTTP في **Error Catalog** لكل موديول — راجع [05-error-catalog](../05-error-catalog.md) (تحديث 2026-11-28).

## النتائج
- ➕ الفشل واضح في توقيع الدالة، وأداء أفضل من الـ Exceptions.
- ➕ الـ Hosting يحوّل `ErrorType` لـ HTTP Status و Problem Details بشكل موحد.
- ➖ كود أطول شوية؛ التحويلات الضمنية بتخففه.

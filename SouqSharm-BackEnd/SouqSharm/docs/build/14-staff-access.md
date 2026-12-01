# 14 — حسابات الفريق والصلاحيات (S1)

> الطلب: `.kmg/requests/20261201-2326-s1-staff`. الخطة المعتمدة: شريحة S1، قسم (د) `/api/admin`.

## الشكل
- نوع حساب جديد **Staff** (`AccountType.Staff = 3`): `StaffMember : User` في جدول `identity.staff_members` (TPT) فيه الاسم وعمود `permissions text[]`. الإيميل بيتحسب مؤكد لأن الفريق هو اللي بيعمل الحساب.
- الصلاحيات ثابتة في مكان واحد: `SharedKernel/Abstractions/StaffPermissions.cs` — `users.manage`، `staff.manage`، `catalog.manage`، `stores.manage`، `moderation`، `stock.manage`، `orders.manage`، `settings.manage`.
- التوكن: `account_type = "staff"`، ومفيش صلاحيات جوه التوكن.

## إزاي endpoint يطلب صلاحية
```csharp
[Route("api/admin/stores")]
[RequirePermission(StaffPermissions.StoresManage)]   // SouqSharm.Api.Shared.Security
public sealed class StoresAdminController : ...
```
- `[RequirePermission(x)]` = Policy `perm:x` = لازم claim الـ staff (أي حساب تاني بيترفض من غير ما نسأل الداتابيز) + فحص حي للصلاحية من `IStaffPermissionReader` (Cache 30 ثانية، وبيتمسح لحظة تغيير الصلاحيات على نفس السيرفر). سحب الصلاحية بيشتغل من غير ما الموظف يخرج.
- `[Authorize(Policy = AuthPolicies.Staff)]` لأي موظف (زي `/api/admin/me`).
- Architecture test (`ControllerSecurityTests.EveryAdminAction_RequiresStaff`): أي Controller تحت `api/admin` لازم عليه واحدة من الاتنين.

## Endpoints
| Endpoint | الصلاحية |
|---|---|
| `GET /api/admin/me` | أي staff |
| `GET /api/admin/staff` | staff.manage |
| `POST /api/admin/staff` {email, phone, password, firstName, lastName, preferredLanguage, permissions[]} → 201 | staff.manage |
| `PUT /api/admin/staff/{id}/permissions` {permissions[]} → 204 | staff.manage |

أخطاء جديدة: `ID.Staff.UnknownPermission` (400)، `ID.Staff.NotFound` (404). الإيميل أو الرقم المستخدم: `ID.User.EmailTaken`/`PhoneTaken` (409).

## أول Admin
`Identity:Staff:Bootstrap` (`Email`، `Phone` دولي، `Password`، `FirstName`، `LastName`، `Language`). عند التشغيل: لو مفيش ولا موظف والإيميل موجود، بيتعمل Admin بكل الصلاحيات، ولو فيه موظف بالفعل مابيعملش حاجة. الباسورد من user-secrets أو Environment بس، وبعد أول تشغيل شيله. لو الداتابيز لسه مالهاش جداول بيتخطى ويحاول في التشغيل الجاي.

## الاختبارات
- `tests/SouqSharm.Identity.Domain.UnitTests/StaffMemberTests.cs` (4).
- `tests/SouqSharm.Api.IntegrationTests/StaffAccessTests.cs` (4): الـ Admin بيدخل كـ staff وبكل الصلاحيات والـ Bootstrap مابيكررش؛ موظف من غير صلاحية 403 وبعد المنح 200 بنفس التوكن وبعد السحب 403؛ العميل 403 والمجهول 401؛ صلاحية مش معروفة 400.

## المتبقي
MFA للفريق، وحدود محاولات خاصة بالفريق (حالياً نفس حدود الدخول العامة).

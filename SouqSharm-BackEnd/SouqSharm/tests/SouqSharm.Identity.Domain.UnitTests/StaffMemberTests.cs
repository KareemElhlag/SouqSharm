using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Staff;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.UnitTests;

public sealed class StaffMemberTests
{
    [Fact]
    public void Create_IsAStaffAccount_WithAConfirmedEmail_AndSortedUniquePermissions()
    {
        var staff = New([StaffPermissions.Moderation, StaffPermissions.CatalogManage, StaffPermissions.Moderation]).Value;

        Assert.Equal(AccountType.Staff, staff.AccountType);
        Assert.True(staff.EmailConfirmed);
        Assert.Equal("Mona Hassan", staff.DisplayName);
        Assert.Equal(new[] { StaffPermissions.CatalogManage, StaffPermissions.Moderation }, staff.Permissions);
        Assert.True(staff.Has(StaffPermissions.Moderation));
        Assert.False(staff.Has(StaffPermissions.StaffManage));
    }

    [Fact]
    public void Create_WithAnUnknownPermission_Fails()
    {
        var result = New(["everything"]);

        Assert.True(result.IsFailure);
        Assert.Equal(IdentityErrorCodes.Staff.UnknownPermission, result.Error.Code);
    }

    [Fact]
    public void SetPermissions_ReplacesTheList_AndRejectsUnknownWithoutChangingIt()
    {
        var staff = New([StaffPermissions.Moderation]).Value;

        Assert.True(staff.SetPermissions([StaffPermissions.OrdersManage]).IsSuccess);
        Assert.Equal(new[] { StaffPermissions.OrdersManage }, staff.Permissions);

        Assert.True(staff.SetPermissions([StaffPermissions.StaffManage, "root"]).IsFailure);
        Assert.Equal(new[] { StaffPermissions.OrdersManage }, staff.Permissions);
    }

    [Fact]
    public void EveryPermission_IsKnown_AndUnique()
    {
        Assert.Equal(StaffPermissions.All.Count, StaffPermissions.All.Distinct(StringComparer.Ordinal).Count());
        Assert.All(StaffPermissions.All, p => Assert.True(StaffPermissions.IsKnown(p)));
        Assert.False(StaffPermissions.IsKnown("Moderation"));
    }

    private static Result<StaffMember> New(string[] permissions) =>
        StaffMember.Create(
            Email.Create("mona.staff@example.com").Value,
            PhoneNumber.Create("+201001234567").Value,
            "hash",
            PersonName.Create("Mona", "Hassan").Value,
            LanguageCode.Arabic,
            permissions);
}

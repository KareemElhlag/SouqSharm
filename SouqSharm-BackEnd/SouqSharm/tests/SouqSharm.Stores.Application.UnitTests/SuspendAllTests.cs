using SouqSharm.Identity.Contracts;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Domain.Errors;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

public sealed class SuspendAllTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeAccounts _accounts = new();
    private readonly FakeUnitOfWork _unitOfWork = new();

    private SuspendStoreAndOwnerHandler Suspend() => new(_stores, _accounts, _accounts, _unitOfWork, new FakeClock());

    private RestoreStoreAndOwnerHandler Restore() => new(_stores, _accounts, _accounts, _unitOfWork, new FakeClock());

    [Fact]
    public async Task SuspendAll_SuspendsTheStoreAndTheOwnerAccount()
    {
        var owner = _accounts.AddMerchant();
        var store = Data.Active(owner);
        _stores.Add(store);

        var result = await Suspend().HandleAsync(new SuspendStoreAndOwnerCommand(store.Id.Value, "fraud", Data.Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(StoreStatus.Suspended, store.Status);
        Assert.Equal(AccountState.Suspended, _accounts.Items[owner].State);
        Assert.Equal("fraud", store.StatusHistory[^1].Reason);
    }

    [Fact]
    public async Task SuspendAll_AccountStepFails_ReturnsItsError_AndNothingIsUndoneTwice()
    {
        var owner = _accounts.AddMerchant();
        var store = Data.Active(owner);
        _stores.Add(store);
        _accounts.SuspendFails = new Error("ID.User.InvalidTransition");

        var result = await Suspend().HandleAsync(new SuspendStoreAndOwnerCommand(store.Id.Value, "fraud", Data.Staff), CancellationToken.None);

        Assert.Equal("ID.User.InvalidTransition", result.Error.Code);
        Assert.DoesNotContain(_accounts.Calls, c => c.StartsWith("reactivate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SuspendAll_StoreCommitFails_ReactivatesTheAccountAgain()
    {
        var owner = _accounts.AddMerchant();
        var store = Data.Active(owner);
        _stores.Add(store);
        _unitOfWork.FailCommit = true;

        var result = await Suspend().HandleAsync(new SuspendStoreAndOwnerCommand(store.Id.Value, "fraud", Data.Staff), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(new[] { $"suspend:{owner}", $"reactivate:{owner}" }, _accounts.Calls);
        Assert.Equal(AccountState.Active, _accounts.Items[owner].State);
    }

    [Fact]
    public async Task SuspendAll_AlreadySuspendedAccount_OnlySuspendsTheStore()
    {
        var owner = _accounts.AddMerchant();
        var store = Data.Active(owner);
        _stores.Add(store);
        _accounts.Items[owner] = _accounts.Items[owner] with { State = AccountState.Suspended };

        var result = await Suspend().HandleAsync(new SuspendStoreAndOwnerCommand(store.Id.Value, "fraud", Data.Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(_accounts.Calls);
    }

    [Fact]
    public async Task SuspendAll_NeedsAnOwner()
    {
        var store = Data.Draft();
        _stores.Add(store);

        var result = await Suspend().HandleAsync(new SuspendStoreAndOwnerCommand(store.Id.Value, "x", Data.Staff), CancellationToken.None);

        Assert.Equal(StoresErrorCodes.Owner.NotLinked, result.Error.Code);
    }

    [Fact]
    public async Task RestoreAll_RestoresBoth()
    {
        var owner = _accounts.AddMerchant();
        var store = Data.Active(owner);
        _stores.Add(store);
        await Suspend().HandleAsync(new SuspendStoreAndOwnerCommand(store.Id.Value, "fraud", Data.Staff), CancellationToken.None);

        var result = await Restore().HandleAsync(new RestoreStoreAndOwnerCommand(store.Id.Value, "cleared", Data.Staff), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(StoreStatus.Active, store.Status);
        Assert.Equal(AccountState.Active, _accounts.Items[owner].State);
    }
}

using SouqSharm.Stores.Application.Stores;
using SouqSharm.Stores.Contracts;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Application.UnitTests;

/// <summary>The contract mirror of the capabilities and what other modules read from it (Bookables plan, step 1).</summary>
public sealed class StoreCapabilitiesContractTests
{
    [Fact]
    public void ContractFlags_MirrorTheDomainFlags()
    {
        var domain = Enum.GetValues<StoreCapabilities>().ToDictionary(f => f.ToString(), f => (int)f);
        var contract = Enum.GetValues<PublishCapabilities>().ToDictionary(f => f.ToString(), f => (int)f);

        Assert.Equal(domain.OrderBy(p => p.Key), contract.OrderBy(p => p.Key));
        Assert.True(StoreCapabilities.Courses.IsValid());
        Assert.Equal(64, (int)StoreCapabilities.Courses);
    }

    [Fact]
    public async Task StoreInfo_CarriesTheCapabilities_AndCanPublishNeedsAnActiveStore()
    {
        var owner = Guid.CreateVersion7();
        var store = Data.Active(owner);
        Assert.True(store.ChangeCapabilities(StoreCapabilities.Activities | StoreCapabilities.Courses, Data.Staff, new FakeClock().UtcNow).IsSuccess);
        var stores = new FakeStores();
        stores.Add(store);

        var info = await new StoreDirectory(stores).GetByOwnerAsync(owner, TestContext.Current.CancellationToken);

        Assert.Equal(PublishCapabilities.Activities | PublishCapabilities.Courses, info!.Capabilities);
        Assert.True(info.CanPublish(PublishCapabilities.Activities));
        Assert.True(info.CanPublish(PublishCapabilities.Courses));
        Assert.False(info.CanPublish(PublishCapabilities.Services));
        Assert.False(info.CanPublish(PublishCapabilities.None));
        Assert.False(info.CanSellProducts);
        Assert.False((info with { State = StoreState.Suspended }).CanPublish(PublishCapabilities.Activities));
    }
}
